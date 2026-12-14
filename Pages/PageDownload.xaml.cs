using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageDownload : UserControl, IRefreshable
    {
        private readonly Dictionary<string, Controls.MyButton> _apiChips = new Dictionary<string, Controls.MyButton>();
        private readonly Dictionary<string, Controls.MyButton> _targetChips = new Dictionary<string, Controls.MyButton>();
        private string _apiKey = "bepinex5";
        private string _target = "bbplus";
        private bool _canDepot;

        /// <summary>下载页里可选的作品，顺序就是 chip 顺序。</summary>
        private static readonly string[] Targets = { "bbplus", "bbcr", "bbc", "bbbb", "demo" };

        public PageDownload()
        {
            InitializeComponent();
            BuildApiChips();
            BuildTargetChips();
            string active = Config.Current.ActiveGame;
            if (Array.IndexOf(Targets, active) >= 0) _target = active;
            HighlightTarget();
            Loaded += (s, e) => Refresh();
        }

        private void BuildTargetChips()
        {
            foreach (string key in Targets)
            {
                var profile = GameCatalog.Get(key);
                var chip = new Controls.MyButton
                {
                    Height = 30,
                    Width = 118,
                    TextSize = 12,
                    Margin = new Thickness(0, 0, 8, 0),
                    Text = profile.ShortName
                };
                string captured = key;
                chip.Click += (s, e) => SwitchTarget(captured);
                _targetChips[key] = chip;
                PanTargets.Children.Add(chip);
            }
        }

        private void BuildApiChips()
        {
            foreach (var api in ModApiEntry.All)
            {
                var chip = new Controls.MyButton
                {
                    Height = 28,
                    Width = 148,
                    TextSize = 12,
                    Margin = new Thickness(0, 0, 6, 6),
                    Text = api.Name
                };
                string key = api.Key;
                chip.Click += (s, e) => SelectApi(key);
                _apiChips[key] = chip;
                PanApis.Children.Add(chip);
            }
        }

        private void SwitchTarget(string key)
        {
            _target = key;
            HighlightTarget();
            Refresh();
        }

        private void HighlightTarget()
        {
            foreach (var pair in _targetChips)
            {
                pair.Value.ColorType = pair.Key == _target
                    ? Controls.MyButtonColor.Highlight
                    : Controls.MyButtonColor.Normal;
            }
        }

        private void SelectApi(string key)
        {
            _apiKey = key;
            foreach (var pair in _apiChips)
            {
                pair.Value.ColorType = pair.Key == key
                    ? Controls.MyButtonColor.Highlight
                    : Controls.MyButtonColor.Normal;
            }

            var api = KeyToApi(key);
            TxtApiNote.Text = api.Note;
        }

        private static ModApiEntry KeyToApi(string key)
        {
            foreach (var api in ModApiEntry.All)
            {
                if (api.Key == key) return api;
            }
            return ModApiEntry.None;
        }

        /// <summary>某个作品当前登记的安装目录。</summary>
        private static string PathOf(string key)
        {
            string path;
            if (Config.Current.GamePaths != null && Config.Current.GamePaths.TryGetValue(key, out path))
                return path;
            return null;
        }

        public void Refresh()
        {
            var profile = GameCatalog.Get(_target);
            string dir = PathOf(_target);
            string exe = dir != null ? GameService.FindExe(dir, profile) : null;
            bool hasGame = exe != null;
            bool steam = hasGame && profile.DepotSupported && GameService.IsSteamInstall(dir);
            bool depotGame = DownloadCatalog.SupportsDepot(_target);

            TxtVersion.Text = hasGame ? GameService.DisplayVersion(dir, exe) : "未检测到游戏";
            TxtSource.Text = !hasGame
                ? profile.ShortName
                : (steam ? "Steam 安装" : (depotGame ? "本地副本" : "本地 / 免费版"));

            string engine = hasGame ? GameService.GetEngineVersion(exe) : null;
            TxtPath.Text = hasGame
                ? "游戏目录：" + dir + (engine == null ? "" : "\nUnity 打包版本 " + engine + "（不是游戏版本）")
                : "";

            if (!hasGame)
            {
                HintState.Theme = Controls.MyHintTheme.Yellow;
                HintState.Text = "还没设置「" + profile.ShortName + "」的目录，先去「启动」页切到它再选一下路径。";
            }
            else if (!depotGame)
            {
                HintState.Theme = Controls.MyHintTheme.Blue;
                HintState.Text = profile.ShortName + " 是官方免费版，换版本直接下官方安装包，选好解压覆盖就行。";
            }
            else if (!steam)
            {
                HintState.Theme = Controls.MyHintTheme.Red;
                HintState.Text = "当前是本地版本，无法降级 / 升级，请用 Steam 版本 " + profile.ShortName + "。";
            }
            else
            {
                HintState.Theme = Controls.MyHintTheme.Blue;
                HintState.Text = "Steam 版本，可以直接下载下面列出的旧版本，装好后单独启动，不动你现在的游戏目录。";
            }

            _canDepot = depotGame && steam;

            string installed = hasGame ? GameService.DisplayVersion(dir, exe) : null;
            var items = DownloadCatalog.Build(_target, installed);
            ListVersions.ItemsSource = items;
            ListVersions.SelectedIndex = items.Count > 1 ? 1 : 0;

            PanMods.Visibility = _target == "bbplus" ? Visibility.Visible : Visibility.Collapsed;
            BtnConsole.Visibility = depotGame ? Visibility.Visible : Visibility.Collapsed;

            SelectApi(_apiKey);

            if (!depotGame)
            {
                TxtInstallPath.Text = "下载来源：" + (DownloadCatalog.Entries(_target).FirstUrl() ?? "官方下载页");
            }
            else
            {
                string steamApps = hasGame ? GameService.FindSteamAppsDir(dir) : null;
                TxtInstallPath.Text = steamApps == null
                    ? "下载位置：<Steam>\\steamapps\\content\\app_" + profile.SteamAppId + "\\depot_" + profile.SteamDepot
                    : "下载位置：" + Path.Combine(steamApps, "content", "app_" + profile.SteamAppId);
            }
        }

        private void ListVersions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = ListVersions.SelectedItem as VersionEntry;
            if (item == null) return;

            var profile = GameCatalog.Get(_target);
            TxtSelName.Text = item.IsInstalled ? item.Version : profile.ShortName + " " + item.Version;
            TxtSelNote.Text = item.Note;

            bool isPage = item.Kind == VersionKind.Page;
            bool downloadable = !item.IsInstalled && (isPage || (_canDepot && !string.IsNullOrEmpty(item.Manifest)));

            BtnDownload.Text = isPage ? "打开官方下载页" : "下载此版本";
            BtnDownload.IsEnabled = downloadable;
            BtnAll.IsEnabled = !isPage && downloadable;

            if (item.IsInstalled)
            {
                TxtDownloadTip.Text = "这就是你当前装的版本，要换版本的话选下面任意一个。";
            }
            else if (isPage)
            {
                TxtDownloadTip.Text = "免费版没有 Steam depot，点按钮直接开官方下载页，选对应系统那个包就行。";
            }
            else if (!_canDepot)
            {
                TxtDownloadTip.Text = "本地版本没有 depot 下载权限，请用 Steam 版本 " + profile.ShortName + "。";
            }
            else
            {
                TxtDownloadTip.Text = "点「下载此版本」会复制 download_depot 命令，粘到 Steam 控制台回车即可。";
            }
        }

        private void BtnDownload_Click(object sender, EventArgs e)
        {
            var item = ListVersions.SelectedItem as VersionEntry;
            if (item == null) return;

            if (item.Kind == VersionKind.Page)
            {
                if (string.IsNullOrEmpty(item.Url)) return;
                GameService.OpenUrl(item.Url);
                TxtDownloadTip.Text = "已打开官方下载页：" + item.Url;
                Logger.Write("打开下载页：" + _target + " " + item.Version);
                return;
            }

            if (string.IsNullOrEmpty(item.Manifest)) return;

            string command = GameService.BuildDepotCommand(item.Manifest, _target);
            try
            {
                Clipboard.SetText(command);
                ShowDone();
                TxtDownloadTip.Text = "已复制：" + command + "　粘到 Steam 控制台回车，等它显示 Depot download complete 就下好了。";
                Logger.Write("已复制下载命令：" + command);
            }
            catch
            {
                TxtDownloadTip.Text = "复制失败，手动输入：" + command;
            }
        }

        private void BtnConsole_Click(object sender, EventArgs e)
        {
            GameService.OpenSteamConsole();
            Logger.Write("已请求打开 Steam 控制台");
        }

        private void BtnAll_Click(object sender, EventArgs e)
        {
            var item = ListVersions.SelectedItem as VersionEntry;
            if (item == null || string.IsNullOrEmpty(item.Manifest)) return;

            string command = GameService.BuildDepotCommand(item.Manifest, _target);
            try { Clipboard.SetText(command); } catch { }

            GameService.OpenSteamConsole();
            ShowDone();
            TxtDownloadTip.Text = "已复制：" + command + "　控制台已打开，粘贴回车；下完再装模组 API。";

            var api = KeyToApi(_apiKey);
            if (api.Url != null) GameService.OpenUrl(api.Url);

            Logger.Write("一起下载：" + _target + " " + item.Version + " + " + api.Name);
        }

        private void ShowDone()
        {
            TxtDone.Visibility = Visibility.Visible;
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            timer.Tick += (s, e) => { timer.Stop(); TxtDone.Visibility = Visibility.Collapsed; };
            timer.Start();
        }
    }

    static class VersionEntryExtensions
    {
        public static string FirstUrl(this VersionEntry[] entries)
        {
            foreach (var entry in entries)
            {
                if (!string.IsNullOrEmpty(entry.Url)) return entry.Url;
            }
            return null;
        }
    }
}
