using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace BBPlusLauncher.Core
{
    /// <summary>日志里扒出来的一条模组报错。</summary>
    public class ModIssue
    {
        public DateTime Time { get; set; } = DateTime.Now;
        /// <summary>Error / Fatal</summary>
        public string Level { get; set; } = "Error";
        /// <summary>日志里中括号那截，可能是 Unity Log，也可能是模组 GUID。</summary>
        public string Source { get; set; } = "";
        /// <summary>猜出来的模组（dll 名），猜不出就空。</summary>
        public string ModName { get; set; } = "";
        public string ExceptionType { get; set; } = "";
        public string Message { get; set; } = "";
        /// <summary>为什么 + 怎么办，给用户看的一句话。</summary>
        public string Cause { get; set; } = "";
        public string Detail { get; set; } = "";
        public string Key { get; set; } = "";

        public string TimeText => Time.ToString("HH:mm:ss");
    }

    /// <summary>一直盯着 BepInEx 日志，冒出 Error / 异常就报出来。</summary>
    public static class ModLogWatcher
    {
        private static readonly Regex Head = new Regex(
            @"^\[(?<lv>Error|Fatal|Warning)\s*:\s*(?<src>[^\]]*)\]\s*(?<msg>.*)$",
            RegexOptions.Compiled);

        private static readonly Regex ExceptionLine = new Regex(
            @"^(?<type>[A-Za-z_][A-Za-z0-9_.]*(Exception|Error))(\s*:\s*(?<msg>.*))?$",
            RegexOptions.Compiled);

        private static DispatcherTimer _timer;
        private static string _logPath;
        private static long _pos;
        private static string _tail = "";
        private static readonly List<string> _buffer = new List<string>();
        private static readonly Dictionary<string, DateTime> _seen = new Dictionary<string, DateTime>();
        private static readonly List<ModIssue> _issues = new List<ModIssue>();
        /// <summary>启动后第一次读旧日志时先把历史错误收着，不挨个弹窗。</summary>
        private static bool _suppress;

        public static bool IsWatching => _timer != null && _timer.IsEnabled;
        public static string LogPath => _logPath;
        public static IReadOnlyList<ModIssue> Issues => _issues;

        /// <summary>新错误（已按时间窗口去重）。</summary>
        public static event Action<List<ModIssue>> Found;

        public static string ReportsDir
        {
            get
            {
                string dir = Path.Combine(Config.DataDir, "reports");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string FindLog(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir)) return null;
            var candidates = new[]
            {
                Path.Combine(gameDir, "BepInEx", "LogOutput.log"),
                Path.Combine(gameDir, "BepInEx", "LogOutput.log.1"),
                Path.Combine(gameDir, "output_log.txt"),
            };
            foreach (string c in candidates)
                if (File.Exists(c) && c.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) return c;
            foreach (string c in candidates)
                if (File.Exists(c)) return c;
            return candidates[0];
        }

        public static void Start(string gameDir)
        {
            Stop();
            _logPath = FindLog(gameDir);
            _issues.Clear();
            _seen.Clear();
            _buffer.Clear();
            _tail = "";
            _pos = 0;
            _suppress = true;

            if (_logPath == null || !File.Exists(_logPath))
            {
                // 文件还没生成（游戏没跑过），也照样挂上定时器，等它出现
                Logger.Write("模组日志还没生成，先盯着：" + (_logPath ?? "（没有游戏目录）"));
            }
            else
            {
                // 从头读，等于把历史错误也捡起来
                _pos = 0;
            }

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += (s, e) => Poll();
            _timer.Start();
            Poll();
        }

        public static void Stop()
        {
            if (_timer != null)
            {
                _timer.Stop();
                _timer = null;
            }
        }

        private static void Poll()
        {
            try
            {
                if (string.IsNullOrEmpty(_logPath)) return;
                if (!File.Exists(_logPath))
                {
                    string dir = Path.GetDirectoryName(_logPath);
                    if (dir != null && Directory.Exists(dir))
                    {
                        string alt = Path.Combine(dir, "LogOutput.log");
                        if (File.Exists(alt)) _logPath = alt;
                    }
                    return;
                }

                long len = new FileInfo(_logPath).Length;
                if (len < _pos)
                {
                    // 日志被重置（重开游戏），从头再来
                    _pos = 0;
                    _tail = "";
                }
                if (len == _pos) return;

                string chunk;
                using (var fs = new FileStream(_logPath, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    fs.Seek(_pos, SeekOrigin.Begin);
                    using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                        chunk = reader.ReadToEnd();
                    _pos = fs.Position;
                }

                if (string.IsNullOrEmpty(chunk)) return;

                string text = _tail + chunk;
                var lines = text.Split('\n');
                _tail = lines[lines.Length - 1];   // 最后一行可能只写了一半
                for (int i = 0; i < lines.Length - 1; i++) Feed(lines[i].TrimEnd('\r'));
                _suppress = false;     // 第一轮历史读完，之后的新行才弹窗
            }
            catch (Exception ex)
            {
                Logger.Write("读模组日志出错：" + ex.Message);
            }
        }

        private static void Feed(string line)
        {
            if (string.IsNullOrEmpty(line)) return;

            var head = Head.Match(line);
            if (head.Success)
            {
                string lv = head.Groups["lv"].Value;
                if (lv == "Warning")
                {
                    // Warning 不当错误弹，只记一下上下文
                    _buffer.Clear();
                    return;
                }

                var issue = new ModIssue
                {
                    Level = lv,
                    Source = head.Groups["src"].Value.Trim(),
                    Message = head.Groups["msg"].Value.Trim(),
                    Time = DateTime.Now
                };

                // 紧跟的几行可能是异常类型与堆栈
                _buffer.Clear();
                _buffer.Add(lv + " " + issue.Source + " " + issue.Message);
                Finish(issue);
                return;
            }

            var ex = ExceptionLine.Match(line);
            if (ex.Success)
            {
                var issue = new ModIssue
                {
                    Level = "Error",
                    Source = "Unity Log",
                    ExceptionType = ex.Groups["type"].Value,
                    Message = (ex.Groups["msg"].Success ? ex.Groups["msg"].Value : "").Trim(),
                    Time = DateTime.Now
                };
                _buffer.Clear();
                _buffer.Add(line);
                Finish(issue);
                return;
            }

            // 堆栈行挂在最近一条后面
            if (_buffer.Count > 0 && _buffer.Count < 12) _buffer.Add(line);
        }

        private static void Finish(ModIssue issue)
        {
            issue.Detail = string.Join(Environment.NewLine, _buffer);
            if (string.IsNullOrEmpty(issue.ExceptionType)) issue.ExceptionType = GuessException(issue.Message);
            issue.ModName = GuessMod(issue.Source, issue.Detail);
            issue.Cause = Explain(issue);
            issue.Key = (issue.ExceptionType + "|" + issue.Source + "|" + issue.ModName + "|" +
                         (issue.Message ?? "").Split('\n')[0]).ToLowerInvariant();

            DateTime last;
            if (_seen.TryGetValue(issue.Key, out last) && (DateTime.Now - last).TotalMinutes < 10)
                return;    // 十分钟内同样的错只报一次

            _seen[issue.Key] = DateTime.Now;
            _issues.Insert(0, issue);
            if (_issues.Count > 200) _issues.RemoveAt(_issues.Count - 1);
            Logger.Write("检测到模组报错：" + issue.Level + "  " + issue.Message);

            if (_suppress) return;     // 历史错误只收着，不弹窗

            var handler = Found;
            if (handler != null) handler(new List<ModIssue> { issue });
        }

        private static string GuessException(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            var m = Regex.Match(message, @"\b([A-Za-z_][A-Za-z0-9_.]*(Exception|Error))\b");
            return m.Success ? m.Groups[1].Value : "";
        }

        /// <summary>把日志里的来源对应到 plugins 里的 dll，对不上就返回空。</summary>
        private static string GuessMod(string source, string detail)
        {
            try
            {
                string dir = GameService.PluginsDir(Config.Current.GamePath);
                if (!Directory.Exists(dir)) return "";
                var dlls = Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories);
                string hay = ((source ?? "") + " " + (detail ?? "")).ToLowerInvariant();

                foreach (string dll in dlls)
                {
                    string name = Path.GetFileNameWithoutExtension(dll);
                    if (string.IsNullOrEmpty(name) || name.Length < 3) continue;
                    if (hay.Contains(name.ToLowerInvariant())) return Path.GetFileName(dll);
                }

                // 从堆栈里的文件路径倒推
                foreach (string dll in dlls)
                {
                    string name = Path.GetFileName(dll);
                    if (hay.Contains(name.ToLowerInvariant())) return name;
                }
            }
            catch
            {
                // 猜不出来也没关系
            }
            return "";
        }

        private static string Explain(ModIssue issue)
        {
            string all = (issue.Detail ?? "") + " " + (issue.Message ?? "");
            string t = issue.ExceptionType ?? "";

            if (all.IndexOf("Harmony", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (all.IndexOf("patch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 all.IndexOf("Prefix", StringComparison.OrdinalIgnoreCase) >= 0))
                return "Harmony 补丁打不上。多半是这个模组和当前游戏版本对不上，或者两个模组抢了同一个方法——把最近更新的那个先移出去试试。";

            if (t.Contains("MissingMethodException") || t.Contains("MissingFieldException"))
                return "模组调用的游戏方法不存在了。游戏更新改过接口，这个模组得等作者跟进。";

            if (t.Contains("TypeLoadException") || t.Contains("BadImageFormatException"))
                return "模组加载不了：要么是 32/64 位不对，要么是给别的游戏版本编译的。换成对应版本的 dll。";

            if (t.Contains("FileNotFoundException") || t.Contains("DirectoryNotFoundException"))
                return "缺文件。大概率漏装了前置模组，或者压缩包没解压完整。";

            if (t.Contains("NullReferenceException"))
                return "模组读了一个不存在的对象。常见于游戏版本更新后模组没跟上，也可能是前置模组没装或加载顺序不对。";

            if (t.Contains("UnauthorizedAccessException"))
                return "没权限访问文件。看看游戏目录是不是装在 Program Files 下，或者被杀软拦了。";

            if (t.Contains("OutOfMemoryException"))
                return "内存不够。关掉别的程序，或者少装点吃资源的模组。";

            if (t.Contains("IndexOutOfRangeException") || t.Contains("ArgumentOutOfRangeException"))
                return "模组取数据越界了，通常和当前关卡的配置不匹配（比如种子或楼层 ID 变了）。";

            if (all.IndexOf("failed to load", StringComparison.OrdinalIgnoreCase) >= 0)
                return "BepInEx 加载这个模组失败。看下面原文，一般是缺依赖或 dll 版本不对。";

            if (issue.Source.IndexOf("Unity Log", StringComparison.OrdinalIgnoreCase) < 0 &&
                !string.IsNullOrEmpty(issue.Source))
                return "模组「" + issue.Source + "」自己报了错。先看原文，再考虑换版本或去掉这个模组。";

            return "游戏里抛了异常。如果不是原版就有的问题，逐个移出最近装的模组来定位。";
        }

        /// <summary>导出错误报告，返回文件路径。</summary>
        public static string ExportReport(string gameDir = null)
        {
            gameDir = gameDir ?? Config.Current.GamePath;
            var sb = new StringBuilder();
            sb.AppendLine("BB+ 启动器 · 模组错误报告");
            sb.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("游戏目录：" + (gameDir ?? "（未设置）"));

            try
            {
                string exe = GameService.FindExe(gameDir);
                if (exe != null) sb.AppendLine("游戏版本：" + GameService.DisplayVersion(gameDir, exe));
            }
            catch { }

            sb.AppendLine("BepInEx：" + (GameService.BepInExInstalled(gameDir ?? "") ? "已安装" : "未检测到"));
            sb.AppendLine("日志文件：" + (_logPath ?? "（还没有）"));
            sb.AppendLine();

            sb.AppendLine("== 已装插件 ==");
            try
            {
                string dir = GameService.PluginsDir(gameDir ?? "");
                if (Directory.Exists(dir))
                {
                    foreach (string f in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
                        sb.AppendLine("  " + f.Substring(dir.Length).TrimStart('\\'));
                }
                else sb.AppendLine("  （没有 plugins 目录）");
            }
            catch (Exception ex) { sb.AppendLine("  读取失败：" + ex.Message); }
            sb.AppendLine();

            sb.AppendLine("== 检测到的错误（" + _issues.Count + " 条）==");
            if (_issues.Count == 0) sb.AppendLine("  暂无。");
            foreach (var issue in _issues)
            {
                sb.AppendLine();
                sb.AppendLine("[" + issue.Time.ToString("yyyy-MM-dd HH:mm:ss") + "] " + issue.Level +
                              "  来源：" + (string.IsNullOrEmpty(issue.Source) ? "未知" : issue.Source) +
                              (string.IsNullOrEmpty(issue.ModName) ? "" : "  疑似模组：" + issue.ModName));
                if (!string.IsNullOrEmpty(issue.Cause)) sb.AppendLine("可能原因：" + issue.Cause);
                sb.AppendLine("原文：");
                sb.AppendLine(issue.Detail);
            }

            sb.AppendLine();
            sb.AppendLine("== 日志末尾 200 行 ==");
            try
            {
                if (!string.IsNullOrEmpty(_logPath) && File.Exists(_logPath))
                {
                    using (var fs = new FileStream(_logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var reader = new StreamReader(fs, Encoding.UTF8, true))
                    {
                        var all = reader.ReadToEnd().Split('\n');
                        int from = Math.Max(0, all.Length - 200);
                        for (int i = from; i < all.Length; i++) sb.AppendLine(all[i].TrimEnd('\r'));
                    }
                }
                else sb.AppendLine("（没有日志文件）");
            }
            catch (Exception ex) { sb.AppendLine("读取失败：" + ex.Message); }

            string path = Path.Combine(ReportsDir, "模组错误报告_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Logger.Write("已导出错误报告：" + path);
            return path;
        }
    }
}
