using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BBPlusLauncher.Core
{
    /// <summary>
    /// plugins 目录里的一个模组（可能是一个 dll，也可能是一个带 dll 的文件夹）。
    /// </summary>
    public class PluginEntry
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public bool IsFolder { get; set; }
        public bool Enabled { get; set; }
        public string Version { get; set; }
        public string DllName { get; set; }
        public long Size { get; set; }
        public DateTime Modified { get; set; }

        /// <summary>日志里抓到的、疑似属于这个模组的报错条数。</summary>
        public int ErrorCount { get; set; }
        public string LastError { get; set; }
    }

    /// <summary>
    /// 已装模组的启用 / 禁用 / 版本 / 报错关联。
    /// 禁用就是改名加 .disabled —— BepInEx 只加载 .dll，改名之后它就不会被链进来，
    /// 想恢复把后缀去掉就行，不动文件内容，也不会丢东西。
    /// </summary>
    public static class PluginManager
    {
        public const string DisabledSuffix = ".disabled";

        public static string PluginsDir => GameService.PluginsDir(Config.Current.GamePath);

        public static bool HasGame => GameService.FindExe(Config.Current.GamePath) != null;

        public static List<PluginEntry> Scan()
        {
            var list = new List<PluginEntry>();
            string dir = PluginsDir;
            if (!Directory.Exists(dir)) return list;

            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly))
                {
                    string name = System.IO.Path.GetFileName(file);
                    string lower = name.ToLowerInvariant();
                    if (!lower.Contains(".dll")) continue;
                    if (lower.EndsWith(".pdb") || lower.EndsWith(".xml")) continue;
                    list.Add(Build(file, false));
                }

                foreach (string folder in Directory.GetDirectories(dir))
                {
                    // 只把「里面真的有 dll」的文件夹当模组，其余（缓存、配置）忽略
                    bool hasDll;
                    try
                    {
                        hasDll = Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories).Length > 0;
                    }
                    catch
                    {
                        continue;
                    }
                    if (!hasDll) continue;
                    list.Add(Build(folder, true));
                }
            }
            catch
            {
                // 目录被占用之类，返回已经扫到的部分
            }

            MatchLogIssues(list);

            return list
                .OrderByDescending(p => p.ErrorCount > 0)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static PluginEntry Build(string path, bool folder)
        {
            string raw = System.IO.Path.GetFileName(path);
            bool enabled = !raw.ToLowerInvariant().EndsWith(DisabledSuffix);
            string clean = enabled ? raw : raw.Substring(0, raw.Length - DisabledSuffix.Length);

            var entry = new PluginEntry
            {
                Name = folder ? clean : System.IO.Path.GetFileNameWithoutExtension(clean),
                Path = path,
                IsFolder = folder,
                Enabled = enabled,
            };

            try
            {
                if (folder)
                {
                    var info = new DirectoryInfo(path);
                    entry.Modified = info.LastWriteTime;
                    var dll = Directory.GetFiles(path, "*.dll", SearchOption.AllDirectories)
                        .OrderByDescending(f => new FileInfo(f).Length)
                        .FirstOrDefault();
                    if (dll != null)
                    {
                        entry.DllName = System.IO.Path.GetFileName(dll);
                        entry.Size = new FileInfo(dll).Length;
                        entry.Version = ReadVersion(dll);
                    }
                }
                else
                {
                    var info = new FileInfo(path);
                    entry.Modified = info.LastWriteTime;
                    entry.Size = info.Length;
                    entry.DllName = clean;
                    entry.Version = ReadVersion(path);
                }
            }
            catch
            {
                // 读不到就算了，不影响列出与开关
            }

            return entry;
        }

        /// <summary>只读元数据，不 Load 程序集（免得触发它的静态构造）。</summary>
        private static string ReadVersion(string dll)
        {
            try
            {
                var asm = AssemblyName.GetAssemblyName(dll);
                if (asm.Version != null)
                {
                    string v = asm.Version.ToString();
                    if (v != "0.0.0.0") return v;
                }
            }
            catch
            {
                // 不是 .NET 程序集或者被锁住，退回文件版本
            }

            try
            {
                var fv = FileVersionInfo.GetVersionInfo(dll);
                if (!string.IsNullOrWhiteSpace(fv.ProductVersion)) return fv.ProductVersion.Trim();
                if (!string.IsNullOrWhiteSpace(fv.FileVersion)) return fv.FileVersion.Trim();
                return fv.FileVersion;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>把日志里抓到的报错和插件对上号：这是「快速看出谁出错」的关键。</summary>
        private static void MatchLogIssues(List<PluginEntry> list)
        {
            var issues = ModLogWatcher.Issues;
            if (issues == null || issues.Count == 0) return;

            foreach (var p in list)
            {
                string dll = (p.DllName ?? "").ToLowerInvariant();
                string baseName = dll.EndsWith(".dll") ? dll.Substring(0, dll.Length - 4) : dll;
                string entryName = (p.Name ?? "").ToLowerInvariant();
                if (baseName.Length < 3) continue;

                foreach (var issue in issues)
                {
                    string mod = (issue.ModName ?? "").ToLowerInvariant();
                    string src = (issue.Source ?? "").ToLowerInvariant();
                    string msg = (issue.Message ?? "").ToLowerInvariant();
                    bool hit = (mod.Length > 0 && (mod.Contains(baseName) || baseName.Contains(mod)))
                               || (src.Length > 0 && src.Contains(baseName))
                               || (entryName.Length > 3 && msg.Contains(entryName));
                    if (!hit) continue;
                    p.ErrorCount++;
                    if (p.LastError == null) p.LastError = issue.Level + " · " + issue.Cause;
                }
            }
        }

        public static string Disable(PluginEntry entry)
        {
            try
            {
                if (!entry.Enabled) return null;
                string target = entry.Path + DisabledSuffix;
                if (entry.IsFolder) Directory.Move(entry.Path, target);
                else File.Move(entry.Path, target);
                Logger.Write("已禁用模组：" + entry.Name);
                return null;
            }
            catch (Exception ex)
            {
                return "禁用失败：" + ex.Message + "\n（游戏还开着的话先把游戏关掉再试）";
            }
        }

        public static string Enable(PluginEntry entry)
        {
            try
            {
                if (entry.Enabled) return null;
                string raw = entry.Path;
                string target = raw.Substring(0, raw.Length - DisabledSuffix.Length);
                if (entry.IsFolder) Directory.Move(raw, target);
                else File.Move(raw, target);
                Logger.Write("已启用模组：" + entry.Name);
                return null;
            }
            catch (Exception ex)
            {
                return "启用失败：" + ex.Message + "\n（游戏还开着的话先把游戏关掉再试）";
            }
        }

        public static string EnableAll()
        {
            var list = Scan().Where(p => !p.Enabled).ToList();
            int ok = 0;
            string last = null;
            foreach (var p in list)
            {
                string err = Enable(p);
                if (err == null) ok++;
                else last = err;
            }
            return ok + " 个已启用" + (last == null ? "" : "\n最后一条错误：" + last);
        }

        public static string Describe(PluginEntry entry)
        {
            string kind = entry.IsFolder ? "文件夹模组" : "单个 dll";
            return "名称：" + entry.Name + "\n"
                 + "类型：" + kind + "\n"
                 + "状态：" + (entry.Enabled ? "已启用" : "已禁用（文件名带 .disabled）") + "\n"
                 + "版本：" + (string.IsNullOrWhiteSpace(entry.Version) ? "读不出来" : entry.Version) + "\n"
                 + "大小：" + HumanSize(entry.Size) + "\n"
                 + "改动时间：" + entry.Modified.ToString("yyyy-MM-dd HH:mm") + "\n"
                 + "路径：" + entry.Path + "\n\n"
                 + (entry.ErrorCount > 0
                        ? "日志里抓到 " + entry.ErrorCount + " 条疑似属于它的报错：\n" + entry.LastError
                        : "日志里暂时没抓到它的报错。");
        }

        public static string HumanSize(long bytes)
        {
            if (bytes <= 0) return "未知";
            string[] units = { "B", "KB", "MB", "GB" };
            double v = bytes;
            int u = 0;
            while (v >= 1024 && u < units.Length - 1)
            {
                v /= 1024;
                u++;
            }
            return (u == 0 ? v.ToString("0") : v.ToString("0.0")) + " " + units[u];
        }
    }
}