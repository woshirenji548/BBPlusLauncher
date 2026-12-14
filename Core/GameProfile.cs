using System.Collections.Generic;
using System.Linq;

namespace BBPlusLauncher.Core
{
    /// <summary>
    /// 一个可启动的游戏条目。群里提到的 BB+ / 测试版 / BBC / BBCR 都在这里登记，
    /// 目录名、主程序名、存档目录各自独立，切游戏时不会互相干扰。
    /// </summary>
    public class GameProfile
    {
        public string Key { get; set; }
        public string ShortName { get; set; }
        public string Name { get; set; }
        /// <summary>Steam 里的安装文件夹名候选。</summary>
        public string[] FolderNames { get; set; }
        /// <summary>主程序名候选（不带 .exe）。</summary>
        public string ExeName { get; set; }
        /// <summary>LocalLow\Basically Games 下的存档文件夹名。</summary>
        public string SaveFolder { get; set; }
        /// <summary>Steam AppID，没有就留空。</summary>
        public string SteamAppId { get; set; }
        /// <summary>Windows depot。</summary>
        public string SteamDepot { get; set; }
        /// <summary>是否支持 Steam 控制台切版本。</summary>
        public bool DepotSupported => !string.IsNullOrEmpty(SteamAppId) && !string.IsNullOrEmpty(SteamDepot);
    }

    public static class GameCatalog
    {
        public static readonly GameProfile[] All =
        {
            new GameProfile
            {
                Key = "bbplus",
                ShortName = "BB+",
                Name = "Baldi's Basics Plus",
                FolderNames = new[] { "Baldi's Basics Plus" },
                ExeName = "Baldi's Basics Plus",
                SaveFolder = "Baldi's Basics Plus",
                SteamAppId = "1275890",
                SteamDepot = "1275891"
            },
            new GameProfile
            {
                Key = "bbdemo",
                ShortName = "BB+ 测试版",
                Name = "Baldi's Basics Plus 测试版 / Demo",
                FolderNames = new[]
                {
                    "Baldi's Basics Plus Demo",
                    "Baldi's Basics Plus - Demo",
                    "Baldi's Basics Plus Playtest"
                },
                ExeName = "Baldi's Basics Plus",
                SaveFolder = "Baldi's Basics Plus Demo"
            },
            new GameProfile
            {
                Key = "bbc",
                ShortName = "BBC",
                Name = "Baldi's Basics Classic",
                FolderNames = new[]
                {
                    "Baldi's Basics Classic",
                    "Baldi's Basics in Education and Learning"
                },
                ExeName = "Baldi's Basics Classic",
                SaveFolder = "Baldi's Basics Classic"
            },
            new GameProfile
            {
                Key = "bbcr",
                ShortName = "BBCR",
                Name = "Baldi's Basics Classic Remastered",
                FolderNames = new[] { "Baldi's Basics Classic Remastered" },
                ExeName = "Baldi's Basics Classic Remastered",
                SaveFolder = "Baldi's Basics Classic Remastered",
                SteamAppId = "1712830",
                SteamDepot = "1712831"
            },
            new GameProfile
            {
                Key = "demo",
                ShortName = "试玩版",
                Name = "Baldi's Basics 演示 / 试玩",
                FolderNames = new[]
                {
                    "Baldi's Basics Full Game Demo",
                    "Baldi's Basics Plus Demo",
                    "Baldi's Basics - Field Trip Demo Camping",
                    "Baldi's Basics Challenges Demo"
                },
                ExeName = "Baldi's Basics Plus",
                SaveFolder = "Baldi's Basics Plus Demo"
            },
            new GameProfile
            {
                Key = "bbbb",
                ShortName = "生日版",
                Name = "Baldi's Basics Birthday Bash",
                FolderNames = new[] { "Baldi's Basics Birthday Bash" },
                ExeName = "Baldi's Basics Birthday Bash",
                SaveFolder = "Baldi's Basics Birthday Bash"
            }
        };

        public static GameProfile Get(string key)
        {
            var hit = All.FirstOrDefault(p => p.Key == key);
            return hit ?? All[0];
        }
    }
}
