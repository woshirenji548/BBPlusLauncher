using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BBPlusLauncher.Core
{
    /// <summary>一次游玩记录：一条一文件，全放在 %APPDATA%\BBPlusLauncher\records\。</summary>
    public class PlayRecord
    {
        public string Id { get; set; } = "";
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public double Minutes { get; set; }
        public string GameKey { get; set; } = "bbplus";
        public string GameName { get; set; } = "";
        public string GameVersion { get; set; } = "";
        public string ExePath { get; set; } = "";

        /// <summary>种子：游戏不会写出来，插件回写或手动填。</summary>
        public string Seed { get; set; } = "";
        /// <summary>模式：探索 / 街机 / 无尽 …</summary>
        public string Mode { get; set; } = "";
        /// <summary>难度：普通 / 困难 …</summary>
        public string Difficulty { get; set; } = "";
        public int Deaths { get; set; }
        public string Items { get; set; } = "";
        public string ShopTime { get; set; } = "";
        public string CampTime { get; set; } = "";
        public string Notes { get; set; } = "";

        /// <summary>楼层时间：插件逐层回写，格式 楼层名|秒。</summary>
        public List<string> Floors { get; set; } = new List<string>();

        [JsonIgnore]
        public string StartText => Start.ToString("yyyy-MM-dd HH:mm");

        [JsonIgnore]
        public string DurationText
        {
            get
            {
                if (Minutes <= 0) return "—";
                if (Minutes < 60) return ((int)Math.Round(Minutes)) + " 分钟";
                return string.Format("{0} 小时 {1} 分", (int)(Minutes / 60), (int)Math.Round(Minutes % 60));
            }
        }

        [JsonIgnore]
        public string TitleText => StartText + "　" + GameName + "　" + DurationText;
    }

    /// <summary>游玩记录：开始/结束自动记，其余字段能自动就自动、不能就让用户点着填。</summary>
    public static class PlayRecords
    {
        public static string Dir
        {
            get
            {
                string dir = Path.Combine(Config.DataDir, "records");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string LiveFile => Path.Combine(Dir, "_current.json");

        private static readonly JsonSerializerOptions JsonOpt = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        /// <summary>正在进行的这一局。</summary>
        public static PlayRecord Current { get; private set; }

        public static bool IsRunning => Current != null;

        /// <summary>点了启动按钮：先把「这一局开始了」记下来，崩溃也能留下痕迹。</summary>
        public static PlayRecord Begin(string gameKey, string exe)
        {
            var profile = GameCatalog.Get(gameKey);
            var rec = new PlayRecord
            {
                Id = DateTime.Now.ToString("yyyyMMdd_HHmmss"),
                Start = DateTime.Now,
                GameKey = gameKey,
                GameName = profile == null ? gameKey : profile.ShortName,
                ExePath = exe ?? ""
            };
            try
            {
                if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                    rec.GameVersion = GameService.DisplayVersion(Path.GetDirectoryName(exe), exe) ?? "";
            }
            catch
            {
                // 版本读不到就算了
            }

            Current = rec;
            try { File.WriteAllText(LiveFile, JsonSerializer.Serialize(rec, JsonOpt), new UTF8Encoding(false)); }
            catch (Exception ex) { Logger.Write("写当前记录失败：" + ex.Message); }
            return rec;
        }

        /// <summary>游戏退出了：补时长，合并插件回写的楼层，落盘成一条正式记录。</summary>
        public static PlayRecord End()
        {
            var rec = Current;
            if (rec == null) return null;

            rec.End = DateTime.Now;
            rec.Minutes = Math.Round((rec.End - rec.Start).TotalMinutes, 1);

            try
            {
                string live = Path.Combine(Dir, "_floors.json");
                if (File.Exists(live)) MergeFloors(rec, live);
            }
            catch (Exception ex) { Logger.Write("合并楼层记录失败：" + ex.Message); }

            Save(rec);
            Current = null;
            try { if (File.Exists(LiveFile)) File.Delete(LiveFile); } catch { }
            return rec;
        }

        private static void MergeFloors(PlayRecord rec, string file)
        {
            using (var doc = JsonDocument.Parse(File.ReadAllText(file)))
            {
                JsonElement arr;
                if (!doc.RootElement.TryGetProperty("floors", out arr) || arr.ValueKind != JsonValueKind.Array) return;
                rec.Floors.Clear();
                foreach (var f in arr.EnumerateArray())
                {
                    string name = null;
                    double sec = 0;
                    JsonElement v;
                    if (f.TryGetProperty("name", out v) && v.ValueKind == JsonValueKind.String) name = v.GetString();
                    if (f.TryGetProperty("seconds", out v) && v.ValueKind == JsonValueKind.Number) sec = v.GetDouble();
                    if (name == null) continue;
                    rec.Floors.Add(name + "|" + Math.Round(sec, 1).ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        public static void Save(PlayRecord rec)
        {
            try
            {
                string path = Path.Combine(Dir, rec.Id + ".json");
                File.WriteAllText(path, JsonSerializer.Serialize(rec, JsonOpt), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Logger.Write("保存记录失败：" + ex.Message);
            }
        }

        /// <summary>新→旧。</summary>
        public static List<PlayRecord> Load(int limit = 0)
        {
            var list = new List<PlayRecord>();
            try
            {
                foreach (string path in Directory.GetFiles(Dir, "*.json"))
                {
                    string name = Path.GetFileName(path);
                    if (name.StartsWith("_", StringComparison.Ordinal)) continue;
                    try
                    {
                        var rec = JsonSerializer.Deserialize<PlayRecord>(File.ReadAllText(path));
                        if (rec != null && !string.IsNullOrEmpty(rec.Id)) list.Add(rec);
                    }
                    catch
                    {
                        // 单条坏了不影响别的
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Write("读取记录失败：" + ex.Message);
            }

            list.Sort((a, b) => b.Start.CompareTo(a.Start));
            if (limit > 0 && list.Count > limit) list = list.Take(limit).ToList();
            return list;
        }

        /// <summary>
        /// 把记录插件（BBRecordPlugin）写在 records\auto 下的局记录并进来。
        /// 只补启动器自己没有的：同一局（id 相同）只算一次。
        /// </summary>
        public static int ImportAuto()
        {
            string dir = RecordPluginInstaller.AutoDir;
            if (!Directory.Exists(dir)) return 0;

            int added = 0;
            var cfg = Config.Current;
            foreach (string path in Directory.GetFiles(dir, "s_*.json"))
            {
                try
                {
                    using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                    {
                        var root = doc.RootElement;
                        string pid = Str(root, "id");
                        if (string.IsNullOrEmpty(pid)) continue;

                        string rid = "auto_" + pid;
                        if (File.Exists(Path.Combine(Dir, rid + ".json"))) continue;

                        DateTime start = ParseTime(Str(root, "start"));
                        if (start == default(DateTime)) continue;

                        DateTime end = ParseTime(Str(root, "end"));
                        double sec = 0;
                        JsonElement v;
                        if (root.TryGetProperty("seconds", out v) && v.ValueKind == JsonValueKind.Number) sec = v.GetDouble();

                        // 还在玩（没有 end）的这局不并进来，等游戏退出后再导
                        if (end == default(DateTime)) continue;

                        var profile = GameCatalog.Get(cfg.ActiveGame);
                        var rec = new PlayRecord
                        {
                            Id = rid,
                            Start = start,
                            End = end,
                            Minutes = Math.Round(sec / 60.0, 1),
                            GameKey = cfg.ActiveGame,
                            GameName = profile == null ? cfg.ActiveGame : profile.ShortName,
                            Notes = "记录插件自动记录"
                        };
                        Save(rec);
                        added++;
                    }
                }
                catch
                {
                    // 单条坏掉不影响别的
                }
            }

            if (added > 0) Logger.Write("从记录插件并进来 " + added + " 局。");
            return added;
        }

        private static string Str(JsonElement root, string name)
        {
            JsonElement v;
            if (root.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.String) return v.GetString();
            return null;
        }

        private static DateTime ParseTime(string text)
        {
            if (string.IsNullOrEmpty(text)) return default(DateTime);
            try
            {
                return DateTime.ParseExact(text, "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            }
            catch
            {
                try { return DateTime.Parse(text, CultureInfo.InvariantCulture); }
                catch { return default(DateTime); }
            }
        }

        public static void Delete(PlayRecord rec)
        {
            try
            {
                string path = Path.Combine(Dir, rec.Id + ".json");
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Logger.Write("删除记录失败：" + ex.Message);
            }
        }

        public static string SummaryText()
        {
            var all = Load();
            if (all.Count == 0) return "还没有记录，点「启动」玩一局就会自动记下来。";
            double total = all.Sum(r => r.Minutes);
            return string.Format("共 {0} 局 · 累计 {1} 小时 {2} 分 · 最近一次 {3}",
                all.Count, (int)(total / 60), (int)Math.Round(total % 60), all[0].StartText);
        }

        public static string ExportCsv()
        {
            var all = Load();
            var sb = new StringBuilder();
            sb.AppendLine("开始时间,游戏,版本,时长(分),种子,模式,难度,死亡,物品,商店用时,露营用时,楼层,备注");
            foreach (var r in all)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    Csv(r.StartText), Csv(r.GameName), Csv(r.GameVersion),
                    r.Minutes.ToString(CultureInfo.InvariantCulture),
                    Csv(r.Seed), Csv(r.Mode), Csv(r.Difficulty), r.Deaths.ToString(),
                    Csv(r.Items), Csv(r.ShopTime), Csv(r.CampTime),
                    Csv(string.Join(" / ", r.Floors)), Csv(r.Notes)
                }));
            }
            string path = Path.Combine(Dir, "游玩记录_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            return path;
        }

        public static string ExportMarkdown()
        {
            var all = Load();
            var sb = new StringBuilder();
            sb.AppendLine("# BB+ 游玩记录");
            sb.AppendLine();
            sb.AppendLine(SummaryText());
            sb.AppendLine();
            sb.AppendLine("| 开始 | 游戏 | 时长 | 种子 | 模式 | 难度 | 死亡 | 备注 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var r in all)
            {
                sb.AppendLine("| " + r.StartText + " | " + r.GameName + " | " + r.DurationText + " | " +
                              Md(r.Seed) + " | " + Md(r.Mode) + " | " + Md(r.Difficulty) + " | " +
                              (r.Deaths > 0 ? r.Deaths.ToString() : "—") + " | " + Md(r.Notes) + " |");
            }
            string path = Path.Combine(Dir, "游玩记录_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".md");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            return path;
        }

        private static string Csv(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }

        private static string Md(string v)
        {
            if (string.IsNullOrEmpty(v)) return "—";
            return v.Replace("|", "\\|");
        }
    }
}
