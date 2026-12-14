using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace BBPlusLauncher.Core
{
    public class BackupEntry
    {
        public string FilePath { get; set; }
        public string Name { get; set; }
        public string Info { get; set; }
        public override string ToString() => Name + "  ·  " + Info;
    }

    public static class GameService
    {
        public const string GameFolderName = "Baldi's Basics Plus";

        /// <summary>当前选中的游戏条目。</summary>
        public static GameProfile Profile => GameCatalog.Get(Config.Current.ActiveGame);

        /// <summary>当前游戏的存档目录：%USERPROFILE%\AppData\LocalLow\Basically Games\&lt;存档文件夹&gt;</summary>
        public static string SaveDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Basically Games", Profile.SaveFolder);

        public static string FindExe(string dir)
        {
            return FindExe(dir, Profile);
        }

        public static string FindExe(string dir, GameProfile profile)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return null;

                // 先把崩溃报告器之类排掉，剩下的都算候选
                var files = Directory.GetFiles(dir, "*.exe", SearchOption.TopDirectoryOnly)
                    .Where(f =>
                    {
                        string n = Path.GetFileName(f).ToLowerInvariant();
                        return !n.Contains("crashhandler") && !n.Contains("unitycrash");
                    })
                    .ToArray();
                if (files.Length == 0) return null;

                // 1) 配置文件里记下的那个名字
                string preferred = profile != null ? profile.ExeName : GameFolderName;
                var exact = Path.Combine(dir, preferred + ".exe");
                if (File.Exists(exact)) return exact;

                // 2) 名字带 baldi 的：Baldi's Basics Plus.exe、BALDI.exe、Baldi.exe 全都认
                //    汉化 / 整合包经常把主程序改名成 BALDI.exe 或者干脆用别的名字
                var byName = files.FirstOrDefault(f =>
                        Path.GetFileName(f).ToLowerInvariant().Contains("baldi"));
                if (byName != null) return byName;

                // 3) 旁边有同名 `_Data` 文件夹的，这是 Unity 打包出来的最硬证据
                var byData = files.FirstOrDefault(f =>
                        Directory.Exists(Path.Combine(dir, Path.GetFileNameWithoutExtension(f) + "_Data")));
                if (byData != null) return byData;

                // 4) 兜底：目录里就一个 exe 时也认
                return files.Length == 1 ? files[0] : null;
            }
            catch
            {
                return null;
            }
        }

        public static bool IsGameDir(string dir) => FindExe(dir) != null;

        public static bool IsGameDir(string dir, GameProfile profile) => FindExe(dir, profile) != null;

        public static string GetVersion(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return "未知";
                var info = FileVersionInfo.GetVersionInfo(exe);
                if (!string.IsNullOrWhiteSpace(info.ProductVersion)) return info.ProductVersion.Trim();
                if (!string.IsNullOrWhiteSpace(info.FileVersion)) return info.FileVersion.Trim();
            }
            catch
            {
                // 忽略
            }
            return "未知";
        }

        /// <summary>
        /// 读游戏本体版本号（BB+ 一直在 0.x）：
        /// 1) 从 &lt;游戏&gt;_Data\globalgamemanagers 里的 bundleVersion 取；
        /// 2) 取不到就回落到 Steam appmanifest 的 buildid；
        /// 3) 都没有就返回 null（调用方显示「已安装」）。
        /// exe 的 FileVersion 是 Unity 打包版本，跟游戏版本无关，不能拿来显示。
        /// </summary>
        public static string GetGameVersion(string gameDir, string exe)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return null;

                string exeName = string.IsNullOrEmpty(exe) ? GameFolderName : Path.GetFileNameWithoutExtension(exe);
                string data = Path.Combine(gameDir, exeName + "_Data", "globalgamemanagers");
                if (!File.Exists(data))
                {
                    var fallbackData = Directory.Exists(Path.Combine(gameDir, exeName + "_Data"));
                    if (fallbackData) data = Path.Combine(gameDir, exeName + "_Data", "globalgamemanagers.assets");
                }

                if (File.Exists(data))
                {
                    long length = new FileInfo(data).Length;
                    int take = (int)Math.Min(length, 12 * 1024 * 1024);
                    var buffer = new byte[take];
                    using (var stream = File.OpenRead(data))
                    {
                        stream.Read(buffer, 0, take);
                    }

                    string text = System.Text.Encoding.GetEncoding("ISO-8859-1").GetString(buffer);
                    int index = text.IndexOf("bundleVersion", StringComparison.Ordinal);
                    string slice = index >= 0
                        ? text.Substring(index, Math.Min(96, text.Length - index))
                        : text;

                    var match = Regex.Match(slice, @"(?<!\d)(0\.\d{1,2}(?:\.\d{1,2})?)(?!\d)");
                    if (!match.Success && index < 0)
                        match = Regex.Match(text, @"(?<!\d)(0\.\d{1,2}(?:\.\d{1,2})?)(?!\d)");
                    if (match.Success) return match.Groups[1].Value;
                }
            }
            catch
            {
                // 读不到就算了，走 buildid
            }

            try
            {
                string steamApps = FindSteamAppsDir(gameDir);
                if (steamApps != null)
                {
                    string acf = Path.Combine(steamApps, "appmanifest_" + SteamAppId + ".acf");
                    if (File.Exists(acf))
                    {
                        var m = Regex.Match(File.ReadAllText(acf), "\"buildid\"\\s+\"(\\d+)\"");
                        if (m.Success) return "build " + m.Groups[1].Value;
                    }
                }
            }
            catch
            {
                // 忽略
            }

            return null;
        }

        /// <summary>给界面用的版本文字：读不到具体版本就写「已安装」，不猜。</summary>
        public static string DisplayVersion(string gameDir, string exe)
        {
            string version = GetGameVersion(gameDir, exe);
            return string.IsNullOrEmpty(version) ? "已安装" : version;
        }

        /// <summary>exe 的 Unity 打包版本，仅作技术信息展示。</summary>
        public static string GetEngineVersion(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null;
                var info = FileVersionInfo.GetVersionInfo(exe);
                if (!string.IsNullOrWhiteSpace(info.ProductVersion)) return info.ProductVersion.Trim();
            }
            catch
            {
                // 忽略
            }
            return null;
        }

        private static IEnumerable<string> SteamLibraries()
        {
            var roots = new List<string>();
            void Add(string p)
            {
                if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p) && !roots.Contains(p, StringComparer.OrdinalIgnoreCase))
                    roots.Add(p);
            }

            Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"));
            Add(@"C:\Steam");

            var found = new List<string>(roots);
            foreach (var root in roots)
            {
                string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                try
                {
                    string text = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string path = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (Directory.Exists(path) && !found.Contains(path, StringComparer.OrdinalIgnoreCase))
                            found.Add(path);
                    }
                }
                catch
                {
                    // 忽略单个库文件解析失败
                }
            }
            return found;
        }

        // ===== Steam 版本切换（对应社区用 download_depot 装旧版本的做法） =====

        /// <summary>Baldi's Basics Plus 的 Steam AppID。</summary>
        public const string SteamAppId = "1275890";

        /// <summary>Windows depot 编号（Linux 1275892 / macOS 1275893）。</summary>
        public const string SteamDepotWindows = "1275891";

        /// <summary>当前目录是不是 Steam 安装（路径里带 steamapps）。</summary>
        public static bool IsSteamInstall(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir)) return false;
            return gameDir.IndexOf("steamapps", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>从游戏目录往上找 steamapps 这一级，找不到回落第一个 Steam 库。</summary>
        public static string FindSteamAppsDir(string gameDir)
        {
            try
            {
                if (IsSteamInstall(gameDir))
                {
                    var dir = new DirectoryInfo(gameDir);
                    while (dir != null && !dir.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase))
                        dir = dir.Parent;
                    if (dir != null) return dir.FullName;
                }
                foreach (var lib in SteamLibraries())
                {
                    string path = Path.Combine(lib, "steamapps");
                    if (Directory.Exists(path)) return path;
                }
            }
            catch
            {
                // 忽略
            }
            return null;
        }

        /// <summary>download_depot 命令（复制到 Steam 控制台执行）。</summary>
        public static string BuildDepotCommand(string manifestId)
        {
            return "download_depot " + SteamAppId + " " + SteamDepotWindows + " " + (manifestId ?? "").Trim();
        }

        /// <summary>按作品生成 download_depot 命令，BB+ 和 BBCR 的 AppID / depot 不一样。</summary>
        public static string BuildDepotCommand(string manifestId, string gameKey)
        {
            var profile = GameCatalog.Get(gameKey);
            if (!profile.DepotSupported) return BuildDepotCommand(manifestId);
            return "download_depot " + profile.SteamAppId + " " + profile.SteamDepot + " " + (manifestId ?? "").Trim();
        }

        /// <summary>已经下载到 steamapps\content\app_1275890 的各版本目录。</summary>
        public static List<string> DownloadedDepots(string gameDir)
        {
            var result = new List<string>();
            string steamApps = FindSteamAppsDir(gameDir);
            if (steamApps == null) return result;

            string root = Path.Combine(steamApps, "content", "app_" + SteamAppId);
            if (!Directory.Exists(root)) return result;

            try
            {
                foreach (var depot in Directory.GetDirectories(root))
                {
                    if (IsGameDir(depot)) result.Add(depot);
                }
            }
            catch
            {
                // 忽略
            }
            return result;
        }

        /// <summary>打开 Steam 控制台（steam://open/console）。</summary>
        public static void OpenSteamConsole()
        {
            try { Process.Start(new ProcessStartInfo("steam://open/console") { UseShellExecute = true }); }
            catch { }
        }

        /// <summary>自动检测游戏目录，找不到返回 null。</summary>
        public static string AutoDetect()
        {
            return AutoDetect(Profile);
        }

        public static string AutoDetect(GameProfile profile)
        {
            profile = profile ?? GameCatalog.All[0];

            foreach (var lib in SteamLibraries())
            {
                foreach (var folder in profile.FolderNames)
                {
                    string dir = Path.Combine(lib, "steamapps", "common", folder);
                    if (IsGameDir(dir, profile)) return dir;
                }
            }

            // 一些常见的非 Steam 安装位置
            var extras = new List<string>();
            foreach (var folder in profile.FolderNames)
            {
                extras.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), folder));
                extras.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", folder));
                extras.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", folder));
                extras.Add(@"C:\Games\" + folder);
                extras.Add(@"D:\Games\" + folder);
            }
            foreach (var dir in extras)
            {
                if (IsGameDir(dir, profile)) return dir;
            }
            return null;
        }

        public static string BuildArgs(Config cfg)
        {
            string args;
            switch (cfg.ScreenMode)
            {
                case "window":
                    args = "-screen-fullscreen 0 -screen-width " + cfg.ScreenWidth + " -screen-height " + cfg.ScreenHeight;
                    break;
                case "borderless":
                    args = "-screen-fullscreen 0 -popupwindow -screen-width " + cfg.ScreenWidth + " -screen-height " + cfg.ScreenHeight;
                    break;
                default:
                    args = "-screen-fullscreen 1 -screen-width " + cfg.ScreenWidth + " -screen-height " + cfg.ScreenHeight;
                    break;
            }
            if (!string.IsNullOrWhiteSpace(cfg.ExtraArgs)) args += " " + cfg.ExtraArgs.Trim();
            return args;
        }

        /// <summary>启动游戏，返回进程；失败抛异常由调用方处理。</summary>
        public static Process Start(string exe, string workDir, string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = workDir,
                UseShellExecute = true
            };
            return Process.Start(psi);
        }

        // ===== 存档备份 =====

        public static BackupEntry CreateBackup()
        {
            if (!Directory.Exists(SaveDir)) throw new DirectoryNotFoundException("还没有找到 BB+ 的存档目录，先启动一次游戏吧。");
            string name = "存档_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip";
            string target = Path.Combine(Config.BackupDir, name);
            ZipFile.CreateFromDirectory(SaveDir, target, CompressionLevel.Optimal, true);
            Logger.Write("已创建存档备份：" + name);
            return ToEntry(target);
        }

        public static List<BackupEntry> ListBackups()
        {
            var list = new List<BackupEntry>();
            try
            {
                foreach (var f in Directory.GetFiles(Config.BackupDir, "*.zip"))
                    list.Add(ToEntry(f));
            }
            catch (Exception ex)
            {
                Logger.Write("读取备份列表失败：" + ex.Message);
            }
            list.Sort((a, b) => string.Compare(b.Name, a.Name, StringComparison.Ordinal));
            return list;
        }

        private static BackupEntry ToEntry(string path)
        {
            long size = 0;
            try { size = new FileInfo(path).Length; } catch { }
            return new BackupEntry
            {
                FilePath = path,
                Name = Path.GetFileNameWithoutExtension(path),
                Info = FormatSize(size) + "  ·  " +
                       File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm")
            };
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / 1024.0 / 1024.0).ToString("0.00") + " MB";
        }

        public static void Restore(string zipPath)
        {
            if (!File.Exists(zipPath)) throw new FileNotFoundException("备份文件不存在。");
            Directory.CreateDirectory(SaveDir);
            ZipFile.ExtractToDirectory(zipPath, SaveDir, true);
            Logger.Write("已从备份还原存档：" + Path.GetFileName(zipPath));
        }

        public static void OpenFolder(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                throw new DirectoryNotFoundException("目录不存在：" + dir);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
        }

        public static void OpenUrl(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        public static bool BepInExInstalled(string gameDir)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return false;
            return File.Exists(Path.Combine(gameDir, "winhttp.dll")) ||
                   Directory.Exists(Path.Combine(gameDir, "BepInEx"));
        }

        public static string PluginsDir(string gameDir) => Path.Combine(gameDir, "BepInEx", "plugins");
    }
}
