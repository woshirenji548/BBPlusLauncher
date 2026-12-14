using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace BBPlusLauncher.Core
{
    /// <summary>
    /// 游玩记录插件（BBRecordPlugin.dll）：exe 里内嵌一份，
    /// 游戏目录里一旦有 BepInEx（模组加载器）就自动装进 BepInEx\plugins，装好就能自动记录。
    /// </summary>
    public static class RecordPluginInstaller
    {
        public const string DllName = "BBRecordPlugin.dll";

        private static string _lastMessage = "";

        public static string LastMessage => _lastMessage;

        /// <summary>游戏目录（跟着当前选中的游戏走）。</summary>
        public static string GameDir
        {
            get
            {
                var cfg = Config.Current;
                string path = cfg.GamePath;
                if (string.IsNullOrWhiteSpace(path) && cfg.GamePaths != null)
                    cfg.GamePaths.TryGetValue(cfg.ActiveGame, out path);
                return path ?? "";
            }
        }

        public static string BepInExDir => Path.Combine(GameDir, "BepInEx");
        public static string PluginsDir => Path.Combine(BepInExDir, "plugins");
        public static string PluginTarget => Path.Combine(PluginsDir, DllName);

        /// <summary>有没有装 BepInEx：认 BepInEx 目录 + winhttp.dll 两个特征，有一个就算。</summary>
        public static bool HasLoader
        {
            get
            {
                if (string.IsNullOrEmpty(GameDir) || !Directory.Exists(GameDir)) return false;
                bool folder = Directory.Exists(BepInExDir);
                bool doorstop = File.Exists(Path.Combine(GameDir, "winhttp.dll"))
                                || File.Exists(Path.Combine(GameDir, "doorstop_config.ini"));
                return folder || doorstop;
            }
        }

        public static bool IsInstalled => File.Exists(PluginTarget);

        /// <summary>把内嵌的插件 dll 写出来。程序里没打包时返回 false。</summary>
        private static bool ExtractDll()
        {
            var asm = Assembly.GetExecutingAssembly();
            string resName = null;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (name.EndsWith(DllName, StringComparison.OrdinalIgnoreCase))
                {
                    resName = name;
                    break;
                }
            }
            if (resName == null)
            {
                _lastMessage = "这一版启动器里没有打包记录插件。";
                return false;
            }

            Directory.CreateDirectory(PluginsDir);
            using (var stream = asm.GetManifestResourceStream(resName))
            using (var fs = File.Create(PluginTarget))
            {
                stream.CopyTo(fs);
            }
            return true;
        }

        /// <summary>
        /// 检查并自动安装。返回给界面直接显示的一句话。
        /// force=false 时已经装好的不会覆盖（除非版本不同大小）。
        /// </summary>
        public static string EnsureInstalled(bool force = false)
        {
            if (string.IsNullOrEmpty(GameDir) || !Directory.Exists(GameDir))
            {
                _lastMessage = "还没设置游戏目录，去「设置」里选一下游戏本体文件夹。";
                return _lastMessage;
            }

            if (!HasLoader)
            {
                _lastMessage = "游戏目录里没有 BepInEx（模组加载器），装了加载器后才能自动记录。";
                return _lastMessage;
            }

            try
            {
                if (IsInstalled && !force)
                {
                    _lastMessage = "记录插件已就绪：" + PluginTarget;
                    return _lastMessage;
                }

                if (!ExtractDll())
                {
                    return _lastMessage;
                }
                _lastMessage = "已自动安装记录插件：" + PluginTarget;
                Logger.Write(_lastMessage);
                return _lastMessage;
            }
            catch (Exception ex)
            {
                _lastMessage = "安装记录插件失败：" + ex.Message;
                Logger.Write(_lastMessage);
                return _lastMessage;
            }
        }

        /// <summary>卸载：只删我们自己那一个 dll。</summary>
        public static string Uninstall()
        {
            try
            {
                if (File.Exists(PluginTarget)) File.Delete(PluginTarget);
                _lastMessage = "已移除记录插件。";
            }
            catch (Exception ex)
            {
                _lastMessage = "移除记录插件失败：" + ex.Message;
            }
            return _lastMessage;
        }

        /// <summary>插件写的自动记录目录。</summary>
        public static string AutoDir => Path.Combine(Config.DataDir, "records", "auto");
    }
}
