using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageLaunch : UserControl, IRefreshable
    {
        private const int MaxLogLines = 300;
        private bool _autoDetectTried;
        private readonly Dictionary<string, Controls.MyButton> _chips = new Dictionary<string, Controls.MyButton>();

        public PageLaunch()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Logger.Message += OnLogMessage;
            Logger.Write("欢迎使用 BB+ 启动器。祝你在 Baldi 的学校里活下来。");
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            BuildGameChips();
            SyncFromConfig();
            Refresh();
        }

        /// <summary>顶部四个游戏切换按钮（BB+ / 测试版 / BBC / BBCR）。</summary>
        private void BuildGameChips()
        {
            if (_chips.Count > 0) return;

            foreach (var profile in GameCatalog.All)
            {
                var chip = new Controls.MyButton
                {
                    Height = 26,
                    Width = 96,
                    TextSize = 12,
                    Margin = new Thickness(0, 0, 6, 6),
                    Text = profile.ShortName
                };
                string key = profile.Key;
                chip.Click += (s, e) => SwitchGame(key);
                _chips[key] = chip;
                PanGames.Children.Add(chip);
            }
        }

        private void UpdateGameChips()
        {
            string active = Config.Current.ActiveGame;
            foreach (var pair in _chips)
            {
                pair.Value.ColorType = pair.Key == active
                    ? Controls.MyButtonColor.Highlight
                    : Controls.MyButtonColor.Normal;
            }
        }

        private void SwitchGame(string key)
        {
            var cfg = Config.Current;
            if (cfg.ActiveGame == key) return;

            if (!string.IsNullOrWhiteSpace(cfg.GamePath)) cfg.GamePaths[cfg.ActiveGame] = cfg.GamePath;

            cfg.ActiveGame = key;
            string stored;
            cfg.GamePath = cfg.GamePaths.TryGetValue(key, out stored) ? stored : "";
            cfg.Save();

            _autoDetectTried = false;
            Logger.Write("切换游戏：" + GameService.Profile.Name);
            Refresh();
        }

        public void Refresh()
        {
            var cfg = Config.Current;
            var profile = GameService.Profile;
            UpdateGameChips();

            if (string.IsNullOrWhiteSpace(cfg.GamePath) && !_autoDetectTried)
            {
                _autoDetectTried = true;
                string found = GameService.AutoDetect();
                if (found != null)
                {
                    cfg.GamePath = found;
                    cfg.Save();
                    Logger.Write("自动检测到游戏目录：" + found);
                }
            }

            string exe = GameService.FindExe(cfg.GamePath);
            if (exe != null)
            {
                TxtName.Text = profile.Name;
                TxtMeta.Text = GameService.DisplayVersion(cfg.GamePath, exe) + "  ·  已就绪";
                TxtPath.Text = cfg.GamePath;
                TxtHint.Text = "已找到游戏。点「启动游戏」直接开打，画面模式与分辨率会通过 Unity 启动参数生效。";
                BtnLaunch.IsEnabled = true;
                BtnPick.Text = "更换游戏目录";
            }
            else
            {
                TxtName.Text = profile.Name;
                TxtMeta.Text = "未检测到游戏 · 还没有指定安装位置";
                TxtPath.Text = string.IsNullOrWhiteSpace(cfg.GamePath) ? " " : "已记录但无效：" + cfg.GamePath;
                TxtHint.Text = "没有在常见的 Steam 库中找到游戏。点下面的「选择游戏目录」，选中包含主程序的文件夹即可。";
                BtnLaunch.IsEnabled = false;
                BtnPick.Text = "选择游戏目录";
            }
        }

        private void SyncFromConfig()
        {
            var cfg = Config.Current;

            RadioButton mode = cfg.ScreenMode == "window" ? SegWindow
                             : cfg.ScreenMode == "borderless" ? SegBorderless
                             : SegFull;
            if (mode != null) mode.IsChecked = true;

            RadioButton res;
            if (cfg.ScreenWidth == 1280 && cfg.ScreenHeight == 720) res = Seg720;
            else if (cfg.ScreenWidth == 1600 && cfg.ScreenHeight == 900) res = Seg900;
            else if (cfg.ScreenWidth == 2560 && cfg.ScreenHeight == 1440) res = Seg1440;
            else res = Seg1080;
            if (res != null) res.IsChecked = true;
        }

        private void OnLogMessage(string line)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    TxtLog.AppendText(line + Environment.NewLine);
                    if (TxtLog.LineCount > MaxLogLines)
                    {
                        string text = TxtLog.Text;
                        int cut = text.IndexOf('\n');
                        if (cut > 0 && cut < text.Length - 1) TxtLog.Text = text.Substring(cut + 1);
                    }
                    TxtLog.ScrollToEnd();
                });
            }
            catch
            {
                // 窗口已关闭或正在退出时忽略
            }
        }

        private void BtnPick_Click(object sender, EventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "选择游戏安装目录（含主程序的文件夹）",
                Multiselect = false
            };
            if (dialog.ShowDialog() != true) return;

            if (!GameService.IsGameDir(dialog.FolderName))
            {
                MessageBox.Show("这个文件夹里没有找到游戏主程序。\n请选择包含主程序的目录（Baldi's Basics Plus.exe，或汉化/整合包改过名的 BALDI.exe 之类）。",
                    "目录无效", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Config.Current.GamePath = dialog.FolderName;
            Config.Current.Save();
            Logger.Write("游戏目录已设置：" + dialog.FolderName);
            Refresh();
        }

        private void SegMode_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            var rb = sender as RadioButton;
            if (rb == null || !(rb.Tag is string)) return;
            Config.Current.ScreenMode = (string)rb.Tag;
            Config.Current.Save();
        }

        private void SegRes_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            var rb = sender as RadioButton;
            if (rb == null || !(rb.Tag is string)) return;
            string[] parts = ((string)rb.Tag).Split('x');
            int w, h;
            if (parts.Length == 2 && int.TryParse(parts[0], out w) && int.TryParse(parts[1], out h))
            {
                Config.Current.ScreenWidth = w;
                Config.Current.ScreenHeight = h;
                Config.Current.Save();
            }
        }

        private void BtnLaunch_Click(object sender, EventArgs e)
        {
            var cfg = Config.Current;
            string exe = GameService.FindExe(cfg.GamePath);
            if (exe == null)
            {
                Logger.Write("启动失败：尚未指定有效的游戏目录。");
                MessageBox.Show("还没有指定游戏目录，先点「选择游戏目录」。",
                    "无法启动", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string args = GameService.BuildArgs(cfg);
            try
            {
                Logger.Write("正在启动：" + exe);
                Logger.Write("启动参数：" + args);
                // 装了 BepInEx 就顺手把记录插件装上（游戏内也开始记一份）
                RecordPluginInstaller.EnsureInstalled();

                var process = GameService.Start(exe, cfg.GamePath, args);

                // 开一条游玩记录：退出时自动结算时长
                PlayRecords.Begin(Config.Current.ActiveGame, exe);
                if (process != null)
                {
                    Logger.Write("已启动游戏（PID " + process.Id + "），可以最小化启动器了。");
                    process.EnableRaisingEvents = true;
                    process.Exited += (s2, e2) =>
                    {
                        var rec = PlayRecords.End();
                        PlayRecords.ImportAuto();
                        if (rec != null)
                            Logger.Write("游玩记录已结算：" + rec.StartText + "，" + rec.DurationText);
                        Dispatcher.Invoke(() =>
                        {
                            var page = PageHostOwner();
                            if (page != null) page.Refresh();
                        });
                    };
                }
                else Logger.Write("已发出启动请求。");
            }
            catch (Exception ex)
            {
                Logger.Write("启动失败：" + ex.Message);
                MessageBox.Show("启动游戏时出错：\n" + ex.Message, "启动失败",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>找到外面那个页面宿主，用来刷新记录页。</summary>
        private static IRefreshable PageHostOwner()
        {
            try
            {
                var win = Application.Current.MainWindow as MainWindow;
                return win == null ? null : win.CurrentPage as IRefreshable;
            }
            catch
            {
                return null;
            }
        }

        private void BtnOpenDir_Click(object sender, EventArgs e)
        {
            try
            {
                string exe = GameService.FindExe(Config.Current.GamePath);
                if (exe == null)
                {
                    MessageBox.Show("还没有指定游戏目录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + exe + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Logger.Write("打开目录失败：" + ex.Message);
            }
        }

        private void BtnQuickBackup_Click(object sender, EventArgs e)
        {
            try
            {
                var entry = GameService.CreateBackup();
                MessageBox.Show("已备份存档：\n" + entry.Name + "\n\n可以在「存档」页还原或删除。",
                    "存档备份", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("备份失败：\n" + ex.Message, "存档备份", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnOpenCfg_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(Config.DataDir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }
    }
}
