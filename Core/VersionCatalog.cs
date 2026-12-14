using System.Collections.Generic;
using System.Linq;

namespace BBPlusLauncher.Core
{
    /// <summary>版本的获取方式：Steam depot 命令，或者官方下载页。</summary>
    public enum VersionKind
    {
        Depot,
        Page
    }

    /// <summary>可下载的一个版本条目。</summary>
    public class VersionEntry
    {
        public string Version { get; set; }
        /// <summary>Steam manifest，只有 Depot 方式才有。</summary>
        public string Manifest { get; set; }
        /// <summary>官方下载页，只有 Page 方式才有。</summary>
        public string Url { get; set; }
        public string Note { get; set; }
        public bool IsInstalled { get; set; }
        public bool IsMajor { get; set; }
        public VersionKind Kind { get; set; }

        public string Display
        {
            get
            {
                if (IsInstalled) return Version + "  ·  当前安装";
                return Version;
            }
        }

        public string Sub
        {
            get
            {
                if (!string.IsNullOrEmpty(Manifest)) return "manifest " + Manifest;
                return Note;
            }
        }
    }

    /// <summary>
    /// 每个游戏各自的版本表。BB+ / BBCR 走 Steam depot，BBC / 生日版是免费版走官方下载页。
    /// </summary>
    public static class DownloadCatalog
    {
        const string ItchClassic = "https://basically-games.itch.io/baldis-basics";
        const string ItchBash = "https://basically-games.itch.io/baldis-basics-birthday-bash";
        /// <summary>官方 itch.io 的 BBC 远古版归档页，老构建都在这里。</summary>
        const string ItchArchive = "https://basically-games.itch.io/baldis-basics-classic-archives";
        // 两个 demo 页在 itch.io 上已经下架，只能走 Wayback 快照
        const string ArcCamping = "https://web.archive.org/web/20201109023955/https://basically-games.itch.io/baldis-basics-camping";
        const string ArcChallenges = "https://web.archive.org/web/20220326181449/https://basically-games.itch.io/baldis-basics-challenges-demo";
        const string ArcFullDemo = "https://web.archive.org/web/20201107224334/https://basically-games.itch.io/baldis-basics-full-game-demo";

        /// <summary>BB+ Windows depot 1275891 全部有效版本（v0.1 ~ v0.14.5）。</summary>
        static readonly VersionEntry[] BbPlus =
        {
            D("0.14.5", "6761812723407193713"),
            D("0.14.4", "4901412823858700836", true),
            D("0.14.3", "2877091918721134473"),
            D("0.14.2", "5088806657957875149"),
            D("0.14.1", "7313190949403619564"),
            D("0.14", "3899773374327212063", true),
            D("0.13.1", "1237197580206907945"),
            D("0.13", "8390830667697165317", true),
            D("0.12.2a", "4295089941683109285"),
            D("0.12.1", "8489189035241927614"),
            D("0.12", "3622701526377712387", true),
            D("0.11", "1879844573517131127", true),
            D("0.10.2", "6070854241132318699"),
            D("0.10.1", "4254521986775377552"),
            D("0.10", "6368088596351250866", true),
            D("0.9a", "3929660481667158970", true),
            D("0.9", "3482933670786943783", true),
            D("0.8.1", "4863310512319557029"),
            D("0.8", "7397781933613525464", true),
            D("0.7.1", "7595855141731690414"),
            D("0.7", "777806547567658135", true, "0.7，社区模组生态最全，想装模组优先选它。"),
            D("0.6.2", "4959504722151480947"),
            D("0.6.1", "6164272620033770147"),
            D("0.6", "4122771586271884297", true),
            D("0.5.2", "1411861935410119656"),
            D("0.5.1", "5626939858054999601"),
            D("0.5", "8022986218377141719", true),
            D("0.4.2", "8969010261071858811"),
            D("0.4.1", "4979759820695079433"),
            D("0.4", "82583483561437898", true),
            D("0.3.8", "3896461111609442251"),
            D("0.3.7", "7921946848400970194"),
            D("0.3.6", "336538888043464782"),
            D("0.3.5", "9075826358660843249"),
            D("0.3.4", "6680004671852231648"),
            D("0.3.3", "8189536730731408826"),
            D("0.3.2", "232011210734546532"),
            D("0.3.1", "6167499320583999187"),
            D("0.3", "5913474695573033451", true),
            D("0.2.2", "8407846454104297363"),
            D("0.2.1", "4115829935433948633"),
            D("0.2", "7048575075269655161", true),
            D("0.1.5", "2552485690794546086"),
            D("0.1.4", "1592448224262506597"),
            D("0.1.3", "63284062294257426"),
            D("0.1.2", "8749281709506864835"),
            D("0.1.1", "6418694825534610169"),
            D("0.1", "3848191460033720185", true)
        };

        /// <summary>BBCR（AppID 1712830 / Windows depot 1712831）能在控制台拉到的旧版本。</summary>
        static readonly VersionEntry[] Bbcr =
        {
            D("1.1a", "3797046228218076722"),
            D("1.1", "6808060182288340032", true),
            D("1.0.2", "5553558916816296348"),
            D("1.0.1a", "9170707912826652736"),
            D("1.0.1", "5848861151040824948"),
            D("1.0", "1369436332594756492", true)
        };

        /// <summary>BBC（Classic）是免费游戏；1.4.3 / 1.3.2 / 1.2.2 在正式页，更早的都在官方远古版归档页。</summary>
        static readonly VersionEntry[] Bbc =
        {
            P("1.4.3", ItchClassic, true, "最后一个版本，官方 itch.io 正式页还在提供（Win 64/32、Mac、Linux、安卓）。"),
            P("1.4.2", ItchArchive, false, "官方远古版归档页里选 1.4.2 的包。"),
            P("1.4.1", ItchArchive, false, "官方远古版归档页里选 1.4.1 的包。"),
            P("1.4", ItchArchive, true, "重建菜单、手柄支持、遮挡剔除。归档页里有。"),
            P("1.3.2", ItchClassic, false, "官方 itch.io 正式页还在提供（Win / Mac / Linux）。"),
            P("1.3.1", ItchArchive, false, "官方远古版归档页里选 1.3.1 的包。"),
            P("1.3", ItchArchive, true, "加入美工剪刀等道具。归档页里有。"),
            P("1.2.2", ItchClassic, false, "官方 itch.io 正式页还在提供（Win / Mac）。"),
            P("1.2.1", ItchArchive, false, "官方远古版归档页里选 1.2.1 的包。"),
            P("1.2", ItchArchive, true, "官方远古版归档页里有。"),
            P("1.1", ItchArchive, true, "官方远古版归档页里有。"),
            P("1.0", ItchArchive, true, "2018-03-31 的 jam 初版。官方远古版归档页里有。")
        };

        /// <summary>试玩 / 演示版，itch.io 上已经下架，统一走 Wayback 快照。</summary>
        static readonly VersionEntry[] Demos =
        {
            P("BB+ 早期试玩版", ArcFullDemo, true, "众筹期的 full game demo，就是 BB+ 最早的公开试玩。页面已下架，走 2020-11-07 的网页存档。"),
            P("实地考察：露营 演示", ArcCamping, true, "Field Trip: Camping 演示，2018 年众筹宣传用。走 2020-11-09 的网页存档。"),
            P("挑战 演示", ArcChallenges, true, "Challenges Demo，BB+ 挑战模式的早期演示。走 2022-03-26 的网页存档。")
        };

        /// <summary>生日版（Birthday Bash），免费，只有 itch.io 上的正式构建。</summary>
        static readonly VersionEntry[] Bash =
        {
            P("1.1", ItchBash, true, "2019-04-01 一周年版，之后只是性能补丁，版本号没再动。官方 itch.io 免费下载。")
        };

        static VersionEntry D(string version, string manifest, bool major = false, string note = null)
        {
            return new VersionEntry
            {
                Version = version,
                Manifest = manifest,
                Kind = VersionKind.Depot,
                IsMajor = major,
                Note = note ?? (major ? "主要版本" : "补丁版本")
            };
        }

        static VersionEntry P(string version, string url, bool major = false, string note = null)
        {
            return new VersionEntry
            {
                Version = version,
                Url = url,
                Kind = VersionKind.Page,
                IsMajor = major,
                Note = note ?? (major ? "主要版本" : "补丁版本")
            };
        }

        public static VersionEntry[] Entries(string gameKey)
        {
            switch (gameKey)
            {
                case "bbcr": return Bbcr;
                case "bbc": return Bbc;
                case "bbbb": return Bash;
                case "demo": return Demos;
                default: return BbPlus;
            }
        }

        /// <summary>某个游戏能不能用 Steam 控制台拉旧版本。</summary>
        public static bool SupportsDepot(string gameKey)
        {
            return gameKey == "bbplus" || gameKey == "bbcr";
        }

        public static List<VersionEntry> Build(string gameKey, string installedVersion)
        {
            var profile = GameCatalog.Get(gameKey);
            var list = new List<VersionEntry>();

            list.Add(new VersionEntry
            {
                Version = string.IsNullOrWhiteSpace(installedVersion)
                    ? "当前安装（官方最新）"
                    : "当前安装 " + installedVersion,
                Manifest = null,
                Kind = SupportsDepot(gameKey) ? VersionKind.Depot : VersionKind.Page,
                Note = profile.Name + " 正常更新的版本，不需要额外下载。",
                IsInstalled = true
            });

            list.AddRange(Entries(gameKey).Select(v => new VersionEntry
            {
                Version = v.Version,
                Manifest = v.Manifest,
                Url = v.Url,
                Note = v.Note,
                Kind = v.Kind,
                IsMajor = v.IsMajor
            }));
            return list;
        }
    }

    /// <summary>可选的模组 API。</summary>
    public class ModApiEntry
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Url { get; set; }
        public string Note { get; set; }

        public static readonly ModApiEntry None = new ModApiEntry
        {
            Key = "none",
            Name = "不装模组 API",
            Note = "只下载游戏本体。"
        };

        public static readonly ModApiEntry[] All =
        {
            new ModApiEntry
            {
                Key = "bepinex5",
                Name = "BepInEx 5（x64）",
                Url = "https://github.com/BepInEx/BepInEx/releases",
                Note = "最稳的一档，BB+ 社区模组大多按它写。解压到游戏根目录后先跑一次游戏。"
            },
            new ModApiEntry
            {
                Key = "bepinex6",
                Name = "BepInEx 6（BleedingEdge）",
                Url = "https://builds.bepinex.dev/projects/bepinex_be",
                Note = "新一些，部分新模组只支持它，但兼容性不如 5。"
            },
            None
        };
    }
}
