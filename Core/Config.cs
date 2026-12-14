using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;

namespace BBPlusLauncher.Core
{
    public class Config
    {
        /// <summary>当前选中的游戏（bbplus / bbdemo / bbc / bbcr）。</summary>
        public string ActiveGame { get; set; } = "bbplus";

        /// <summary>各游戏各自记住的安装目录。</summary>
        public Dictionary<string, string> GamePaths { get; set; } = new Dictionary<string, string>();

        /// <summary>当前游戏的安装目录（旧配置里只有一个 GamePath，也能读进来）。</summary>
        public string GamePath { get; set; } = "";
        public string ExtraArgs { get; set; } = "";
        /// <summary>fullscreen / window / borderless</summary>
        public string ScreenMode { get; set; } = "fullscreen";
        public int ScreenWidth { get; set; } = 1920;
        public int ScreenHeight { get; set; } = 1080;

        // ===== 全局主题（对应 PCL 的 UiLauncher* 设置项） =====
        public int Hue { get; set; } = 218;
        public int Sat { get; set; } = 96;
        public int Light { get; set; } = 0;
        public int Delta { get; set; } = 0;
        public bool Colorful { get; set; } = true;
        public int Transparent { get; set; } = 600;

        /// <summary>一直盯 BepInEx 日志，发现模组报错就弹窗。</summary>
        public bool WatchModErrors { get; set; } = true;

        private static Config _current;

        public static Config Current
        {
            get
            {
                if (_current == null) _current = Load();
                return _current;
            }
        }

        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "BBPlusLauncher");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string ConfigFile => Path.Combine(DataDir, "config.json");
        public static string BackupDir
        {
            get
            {
                string dir = Path.Combine(DataDir, "backups");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static Config Load()
        {
            try
            {
                if (File.Exists(ConfigFile))
                {
                    var json = File.ReadAllText(ConfigFile);
                    var cfg = JsonSerializer.Deserialize<Config>(json);
                    if (cfg != null) return cfg;
                }
            }
            catch (Exception ex)
            {
                Logger.Write("读取配置失败：" + ex.Message);
            }
            return new Config();
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(ConfigFile,
                    JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                Logger.Write("保存配置失败：" + ex.Message);
            }
        }
    }
}
