using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageMods : UserControl, IRefreshable
    {
        private static readonly string[,] Games = { { "bbplus", "Baldi's Basics Plus" }, { "bbc", "Classic / BBCR" } };
        private static readonly string[,] Sorts =
        {
            { "default", "默认排序" }, { "new", "最新发布" },
            { "popular", "最热门" }, { "updated", "最近更新" }
        };

        private readonly Dictionary<string, Controls.MyButton> _chips = new Dictionary<string, Controls.MyButton>();
        private string _game = "bbplus";
        private string _sort = "default";
        private int _detailId;
        private bool _loadedOnce;
        private bool _busy;

        public PageMods()
        {
            InitializeComponent();
            BuildGameChips();
            CmbSort.Items.Add(Sorts[0, 1]);
            CmbSort.Items.Add(Sorts[1, 1]);
            CmbSort.Items.Add(Sorts[2, 1]);
            CmbSort.Items.Add(Sorts[3, 1]);
            CmbSort.SelectedIndex = 0;
            string active = Config.Current.ActiveGame;
            if (active == "bbc" || active == "bbcr") _game = "bbc";
            HighlightGame();
            Loaded += async (s, e) =>
            {
                Refresh();
                if (!_loadedOnce) await LoadListAsync();
            };
        }

        // ---------------------------------------------------------------- 环境

        public void Refresh()
        {
            string gameDir = Config.Current.GamePath;
            bool hasGame = GameService.FindExe(gameDir) != null;
            if (!hasGame)
            {
                TxtState.Text = "尚未指定游戏目录";
                TxtStateDetail.Text = "先到「启动」页设置游戏位置；模组列表照样能看能下，只是不会自动装。";
                TxtPluginPath.Text = "";
                RefreshPython();
                RefreshPlugins();
                return;
            }

            if (GameService.BepInExInstalled(gameDir))
            {
                TxtState.Text = "BepInEx 已安装";
                TxtStateDetail.Text = "游戏启动时会自动加载 plugins 里的插件；下载的模组解压进去就行。";
            }
            else
            {
                TxtState.Text = "未安装 BepInEx";
                TxtStateDetail.Text = "没检测到 winhttp.dll 或 BepInEx 文件夹，当前游戏加载不了模组。";
            }
            TxtPluginPath.Text = "插件目录：" + GameService.PluginsDir(gameDir);
            RefreshPython();
            RefreshPlugins();
            RefreshWatch(gameDir);
        }

        /// <summary>
        /// Python 那一行：没装模组接口就起不来，这里直接给装。
        /// 探测放到后台线程做——Windows 上 python.exe 可能是商店占位程序，
        /// 同步探测会卡死界面（旧版就是这个原因在模组页「直接卡死」）。
        /// </summary>
        private async void RefreshPython()
        {
            if (TxtPython == null) return;
            if (!ModBrowser.HasPython) TxtPython.Text = "Python：正在检测…";
            bool ok = await ModBrowser.HasPythonAsync();
            if (TxtPython == null) return;
            TxtPython.Text = ok
                ? "Python：已安装，香蕉网模组页能正常加载。"
                : "Python：没检测到。模组页靠 Python 脚本抓香蕉网，不装会打不开。点右边按钮会自动从 GitHub 下载安装包（安装时保持默认下一步即可）。";
        }

        private async void BtnInstallPython_Click(object sender, EventArgs e)
        {
            try
            {
                var progress = new Progress<string>(msg => { if (TxtPython != null) TxtPython.Text = "Python：" + msg; });
                string path = await ModBrowser.InstallPythonAsync(progress);
                if (path == null)
                {
                    MessageBox.Show(ModBrowser.LastError, "安装 Python", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                ModBrowser.ResetPythonCache();
                TxtPython.Text = "Python：安装程序已启动，装完点「重新检测」或「检查环境」。";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "安装 Python", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ---------------------------------------------------------------- 已安装模组

        private string _pluginFilter = "all";
        private readonly Dictionary<string, Controls.MyButton> _pluginChips = new Dictionary<string, Controls.MyButton>();

        private void BuildPluginChips()
        {
            if (_pluginChips.Count > 0) return;
            var defs = new[]
            {
                new[] { "all", "全部" }, new[] { "enabled", "已启用" },
                new[] { "disabled", "已禁用" }, new[] { "error", "有报错" },
            };
            foreach (var d in defs)
            {
                var chip = new Controls.MyButton
                {
                    Height = 24,
                    Width = 74,
                    TextSize = 11.5,
                    Margin = new Thickness(0, 0, 8, 6),
                    Text = d[1]
                };
                string key = d[0];
                chip.Click += (s, e) =>
                {
                    _pluginFilter = key;
                    HighlightPluginChips();
                    RefreshPlugins();
                };
                _pluginChips[key] = chip;
                PanPluginFilter.Children.Add(chip);
            }
            HighlightPluginChips();
        }

        private void HighlightPluginChips()
        {
            foreach (var pair in _pluginChips)
                pair.Value.ColorType = pair.Key == _pluginFilter
                    ? Controls.MyButtonColor.Highlight
                    : Controls.MyButtonColor.Normal;
        }

        /// <summary>扫一遍 plugins 目录，列出来。</summary>
        private void RefreshPlugins()
        {
            BuildPluginChips();
            PanPlugins.Children.Clear();

            if (!PluginManager.HasGame)
            {
                TxtPluginCount.Text = "还没设置游戏目录";
                return;
            }

            var all = PluginManager.Scan();
            if (all.Count == 0)
            {
                TxtPluginCount.Text = "plugins 里还没有模组";
                return;
            }

            var shown = all.Where(p =>
                _pluginFilter == "all" ||
                (_pluginFilter == "enabled" && p.Enabled) ||
                (_pluginFilter == "disabled" && !p.Enabled) ||
                (_pluginFilter == "error" && p.ErrorCount > 0)).ToList();

            int errors = all.Count(p => p.ErrorCount > 0);
            int off = all.Count(p => !p.Enabled);
            TxtPluginCount.Text = "共 " + all.Count + " 个模组"
                                  + (off > 0 ? "，停用 " + off + " 个" : "")
                                  + (errors > 0 ? "，有 " + errors + " 个在日志里报错" : "");

            if (shown.Count == 0)
            {
                PanPlugins.Children.Add(new TextBlock
                {
                    Text = "这个筛选下没有模组。",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x8C)),
                    Margin = new Thickness(0, 4, 0, 4)
                });
                return;
            }

            foreach (var p in shown) PanPlugins.Children.Add(BuildPluginRow(p));
        }

        private UIElement BuildPluginRow(PluginEntry p)
        {
            bool bad = p.ErrorCount > 0;
            var row = new Border
            {
                CornerRadius = new CornerRadius(4),
                Background = TryBrush("ColorBrush7"),
                BorderBrush = bad
                    ? new SolidColorBrush(Color.FromRgb(0xE2, 0x8B, 0x80))
                    : TryBrush("ColorBrush6"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7, 8, 8),
                Margin = new Thickness(0, 0, 0, 6),
                Opacity = p.Enabled ? 1.0 : 0.62
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock
            {
                Text = p.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            if (!p.Enabled)
                top.Children.Add(SmallTag("已禁用", Color.FromRgb(0x8C, 0x8C, 0x8C)));
            if (bad)
                top.Children.Add(SmallTag("日志报错 " + p.ErrorCount, Color.FromRgb(0xC0, 0x3A, 0x2B)));
            if (p.IsFolder)
                top.Children.Add(SmallTag("文件夹", Color.FromRgb(0x5B, 0x8D, 0xD6)));
            info.Children.Add(top);

            var bits = new List<string>();
            bits.Add(string.IsNullOrWhiteSpace(p.Version)
                ? "版本未知"
                : (p.Version.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? p.Version : "v" + p.Version));
            bits.Add(PluginManager.HumanSize(p.Size));
            bits.Add(p.Modified.ToString("yyyy-MM-dd"));
            info.Children.Add(new TextBlock
            {
                Text = string.Join("  ·  ", bits),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x8C)),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var toggle = new Controls.MyButton
            {
                Height = 24,
                Width = 64,
                TextSize = 11.5,
                Text = p.Enabled ? "禁用" : "启用",
                ColorType = p.Enabled ? Controls.MyButtonColor.Normal : Controls.MyButtonColor.Highlight,
                Margin = new Thickness(0, 0, 6, 0)
            };
            var captured = p;
            toggle.Click += (s, e) =>
            {
                string err = captured.Enabled ? PluginManager.Disable(captured) : PluginManager.Enable(captured);
                if (err != null)
                {
                    MessageBox.Show(err, "改不了这个模组", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                RefreshPlugins();
            };

            var infoBtn = new Controls.MyButton
            {
                Height = 24, Width = 56, TextSize = 11.5, Text = "信息",
                Margin = new Thickness(0, 0, 6, 0)
            };
            infoBtn.Click += (s, e) =>
                MessageBox.Show(PluginManager.Describe(captured), "模组信息",
                    MessageBoxButton.OK, MessageBoxImage.Information);

            var updateBtn = new Controls.MyButton
            {
                Height = 24, Width = 56, TextSize = 11.5, Text = "更新"
            };
            updateBtn.Click += async (s, e) => await CheckUpdateAsync(captured);

            buttons.Children.Add(toggle);
            buttons.Children.Add(infoBtn);
            buttons.Children.Add(updateBtn);

            Grid.SetColumn(info, 0);
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(info);
            grid.Children.Add(buttons);
            row.Child = grid;
            return row;
        }

        private static TextBlock SmallTag(string text, Color color)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(color),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        /// <summary>「更新」：按模组名去香蕉网搜一下，找到就跳到详情页看最新版本。</summary>
        private async Task CheckUpdateAsync(PluginEntry p)
        {
            string keyword = p.Name ?? "";
            if (keyword.ToLowerInvariant().EndsWith(".dll"))
                keyword = keyword.Substring(0, keyword.Length - 4);

            if (!await ModBrowser.EnsureAsync())
            {
                GameService.OpenUrl("https://gamebanana.com/search?_sSearchString="
                                    + Uri.EscapeDataString(keyword));
                MessageBox.Show("本地接口没起来（多半是没装 Python），已经在浏览器里打开香蕉网搜索页。",
                    "检查更新", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            List<ModBrowser.ModSearchHit> hits;
            try
            {
                hits = await ModBrowser.SearchAsync(keyword);
            }
            catch (Exception ex)
            {
                MessageBox.Show("搜香蕉网失败：" + ex.Message, "检查更新", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var hit = hits.FirstOrDefault(h => (h.Game ?? "").IndexOf("Baldi", StringComparison.OrdinalIgnoreCase) >= 0)
                      ?? hits.FirstOrDefault();

            if (hit == null)
            {
                GameService.OpenUrl("https://gamebanana.com/search?_sSearchString="
                                    + Uri.EscapeDataString(keyword));
                MessageBox.Show("香蕉网上没搜到「" + keyword + "」，已经打开搜索页，你可以自己翻一下。",
                    "检查更新", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool same = !string.IsNullOrWhiteSpace(hit.Version)
                        && !string.IsNullOrWhiteSpace(p.Version)
                        && hit.Version.Trim('v', 'V').Trim() == p.Version.Trim('v', 'V').Trim();

            string msg = "香蕉网匹配到：" + hit.Name + "\n"
                         + "香蕉网版本：" + (string.IsNullOrWhiteSpace(hit.Version) ? "没读到" : hit.Version) + "\n"
                         + "本地版本：" + (string.IsNullOrWhiteSpace(p.Version) ? "读不出来" : p.Version) + "\n\n"
                         + (same ? "版本一样，应该已经是最新的了。" : "版本不一样的话，直接在下面详情里点下载，再替换 plugins 里的文件。")
                         + "\n\n已经在页面下方打开它的详情。";

            MessageBox.Show(msg, "检查更新", MessageBoxButton.OK, MessageBoxImage.Information);
            await LoadDetailAsync(hit.Id);
            Scroller.ScrollToEnd();
        }

        private void BtnPluginRefresh_Click(object sender, EventArgs e)
        {
            RefreshPlugins();
        }

        private void BtnPluginEnableAll_Click(object sender, EventArgs e)
        {
            string result = PluginManager.EnableAll();
            MessageBox.Show(result, "全部启用", MessageBoxButton.OK, MessageBoxImage.Information);
            RefreshPlugins();
        }

        /// <summary>报错检测那一块的状态。</summary>
        private void RefreshWatch(string gameDir)
        {
            string logPath = gameDir == null ? null : ModLogWatcher.FindLog(gameDir);
            bool watching = ModLogWatcher.IsWatching;

            if (!watching)
            {
                TxtWatch.Text = "没有在监控";
                TxtWatchDetail.Text = Config.Current.WatchModErrors
                    ? "日志还没找到，游戏跑一次生成 BepInEx\\LogOutput.log 后再点「重新监控」。"
                    : "弹窗已被你关掉，点「开 / 关 弹窗」重新打开。";
            }
            else if (logPath == null || !File.Exists(logPath))
            {
                TxtWatch.Text = "正在等日志生成";
                TxtWatchDetail.Text = "还没看到 BepInEx\\LogOutput.log，游戏启动一次就会有。";
            }
            else
            {
                int count = ModLogWatcher.Issues.Count;
                TxtWatch.Text = count == 0 ? "正在监控，暂时没报错" : "监控中，已抓到 " + count + " 条报错";
                TxtWatchDetail.Text = "日志：" + logPath;
            }

            PanIssues.Children.Clear();
            int shown = 0;
            foreach (var issue in ModLogWatcher.Issues)
            {
                if (shown >= 5) break;
                var row = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = TryBrush("ColorBrush7"),
                    BorderBrush = TryBrush("ColorBrush6"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 6, 9, 7),
                    Margin = new Thickness(0, 0, 0, 6)
                };
                var st = new StackPanel();
                string who = string.IsNullOrEmpty(issue.ModName)
                    ? (string.IsNullOrEmpty(issue.Source) ? "未知来源" : issue.Source)
                    : issue.ModName;
                st.Children.Add(new TextBlock
                {
                    Text = issue.TimeText + "　" + issue.Level + "　" + who,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0x3A, 0x2B)),
                    TextWrapping = TextWrapping.Wrap
                });
                st.Children.Add(new TextBlock
                {
                    Text = issue.Cause,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x6F, 0xFA)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                row.Child = st;
                PanIssues.Children.Add(row);
                shown++;
            }
        }

        private void BtnExportReport_Click(object sender, EventArgs e)
        {
            try
            {
                string path = ModLogWatcher.ExportReport(Config.Current.GamePath);
                Logger.Write("已导出错误报告：" + path);
                MessageBox.Show("报告已导出：\n" + path, "导出完成",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnOpenLog_Click(object sender, EventArgs e)
        {
            string path = ModLogWatcher.FindLog(Config.Current.GamePath);
            if (path == null || !File.Exists(path))
            {
                MessageBox.Show("还没生成日志。先装 BepInEx 并运行一次游戏。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                { UseShellExecute = true });
            }
            catch (Exception ex) { Logger.Write("打开日志失败：" + ex.Message); }
        }

        private void BtnRewatch_Click(object sender, EventArgs e)
        {
            ModLogWatcher.Start(Config.Current.GamePath);
            Refresh();
        }

        private void BtnTogglePopup_Click(object sender, EventArgs e)
        {
            Config.Current.WatchModErrors = !Config.Current.WatchModErrors;
            Config.Current.Save();
            if (Config.Current.WatchModErrors) ModLogWatcher.Start(Config.Current.GamePath);
            else ModLogWatcher.Stop();
            Refresh();
        }

        private async void BtnCheckEnv_Click(object sender, EventArgs e)
        {
            ModBrowser.ResetPythonCache();
            Refresh();
            bool ok = await ModBrowser.HasPythonAsync();
            Logger.Write("已重新检测模组环境。Python：" + (ok ? "有" : "没有"));
        }

        private void BtnOpenPlugins_Click(object sender, EventArgs e)
        {
            string dir = GameService.PluginsDir(Config.Current.GamePath);
            if (!Directory.Exists(dir))
            {
                MessageBox.Show("还没有 plugins 文件夹。\n请先装 BepInEx，并运行一次游戏让它初始化。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try { GameService.OpenFolder(dir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        private void BtnBepInEx_Click(object sender, EventArgs e)
        {
            try { GameService.OpenUrl("https://github.com/BepInEx/BepInEx/releases"); }
            catch (Exception ex) { Logger.Write("打开链接失败：" + ex.Message); }
        }

        // ---------------------------------------------------------------- 列表

        private void BuildGameChips()
        {
            for (int i = 0; i < Games.GetLength(0); i++)
            {
                var chip = new Controls.MyButton
                {
                    Height = 28,
                    Width = 168,
                    TextSize = 12,
                    Margin = new Thickness(0, 0, 8, 6),
                    Text = Games[i, 1]
                };
                string key = Games[i, 0];
                chip.Click += async (s, e) =>
                {
                    if (_game == key) return;
                    _game = key;
                    HighlightGame();
                    await LoadListAsync();
                };
                _chips[key] = chip;
                PanGames.Children.Add(chip);
            }
        }

        private void HighlightGame()
        {
            foreach (var pair in _chips)
                pair.Value.ColorType = pair.Key == _game
                    ? Controls.MyButtonColor.Highlight
                    : Controls.MyButtonColor.Normal;
        }

        private async void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbSort.SelectedIndex < 0) return;
            _sort = Sorts[CmbSort.SelectedIndex, 0];
            if (IsLoaded) await LoadListAsync();
        }

        private async void BtnReload_Click(object sender, EventArgs e)
        {
            await LoadListAsync();
        }

        private void BtnOpenDownloads_Click(object sender, EventArgs e)
        {
            try
            {
                Directory.CreateDirectory(ModBrowser.DownloadDir);
                GameService.OpenFolder(ModBrowser.DownloadDir);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        private void ShowEmpty(string text)
        {
            PanEmpty.Visibility = Visibility.Visible;
            TxtEmpty.Text = text;
        }

        private async Task LoadListAsync()
        {
            if (_busy) return;
            _busy = true;
            ShowDetail(false);
            TxtStatus.Text = "连香蕉网中…";
            PanEmpty.Visibility = Visibility.Visible;
            TxtEmpty.Text = "正在从香蕉网拉列表（第一次会慢一点）……";
            PanTiles.Children.Clear();

            try
            {
                if (!await ModBrowser.EnsureAsync())
                {
                    ShowEmpty(ModBrowser.LastError ?? "本地模组接口没起来。");
                    TxtStatus.Text = "";
                    return;
                }

                string json = await ModBrowser.GetJsonAsync("/api/mods?game=" + _game + "&sort=" + _sort + "&page=1");
                using (var doc = JsonDocument.Parse(json))
                {
                    JsonElement items;
                    if (!doc.RootElement.TryGetProperty("items", out items) || items.ValueKind != JsonValueKind.Array)
                    {
                        ShowEmpty("香蕉网没返回列表，稍后点刷新试试。");
                        return;
                    }

                    int count = 0;
                    foreach (var it in items.EnumerateArray())
                    {
                        PanTiles.Children.Add(BuildTile(it));
                        count++;
                    }

                    _loadedOnce = true;
                    if (count == 0) ShowEmpty("这个分类下暂时没模组。");
                    else PanEmpty.Visibility = Visibility.Collapsed;
                    TxtStatus.Text = "共 " + count + " 个，点封面看详情";
                }
            }
            catch (Exception ex)
            {
                ShowEmpty("连不上香蕉网：" + ex.Message);
                TxtStatus.Text = "";
                Logger.Write("模组列表失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        private Border BuildTile(JsonElement it)
        {
            int id = Int(it, "id");
            string name = Str(it, "name");
            string version = Str(it, "version");
            string thumb = Str(it, "thumb_local");

            var img = new Image { Height = 104, Stretch = Stretch.UniformToFill };
            var stack = new StackPanel();
            var border = new Border
            {
                Width = 196,
                Margin = new Thickness(0, 0, 12, 12),
                CornerRadius = new CornerRadius(5),
                Background = TryBrush("ColorBrush7"),
                BorderBrush = TryBrush("ColorBrush6"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = stack
            };

            stack.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(5, 5, 0, 0),
                Background = TryBrush("ColorBrush8"),
                Child = img
            });

            var title = new TextBlock
            {
                Text = name,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 34,
                Margin = new Thickness(8, 7, 8, 0)
            };
            var meta = new TextBlock
            {
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x8C)),
                Margin = new Thickness(8, 3, 8, 8),
                TextWrapping = TextWrapping.Wrap
            };
            var bits = new List<string>();
            if (!string.IsNullOrEmpty(version)) bits.Add("v" + version);
            int downloads = Int(it, "downloads");
            if (downloads > 0) bits.Add("下载 " + downloads);
            string cat = Str(it, "category");
            if (!string.IsNullOrEmpty(cat)) bits.Add(cat);
            meta.Text = string.Join(" · ", bits);

            stack.Children.Add(title);
            stack.Children.Add(meta);
            border.MouseLeftButtonUp += async (s, e) => await LoadDetailAsync(id);

            if (!string.IsNullOrEmpty(thumb)) LoadImageAsync(img, "/img/" + thumb);

            return border;
        }

        // ---------------------------------------------------------------- 详情

        private void ShowDetail(bool on)
        {
            PanListMode.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            PanDetailMode.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) Scroller.ScrollToTop();
        }

        private void BtnBack_Click(object sender, EventArgs e)
        {
            ShowDetail(false);
        }

        private async Task LoadDetailAsync(int id)
        {
            if (_busy) return;
            _busy = true;
            _detailId = id;
            ShowDetail(true);
            TxtDetailName.Text = "读取中…";
            TxtDetailMeta.Text = "";
            TxtDetailText.Text = "";
            PanRequires.Children.Clear();
            PanFiles.Children.Clear();
            PanShots.Children.Clear();
            ImgCover.Source = null;
            TxtDownloadState.Text = "";
            TxtReqNone.Visibility = Visibility.Collapsed;
            TxtReqTitle.Text = "前置模组";

            try
            {
                string json = await ModBrowser.GetJsonAsync("/api/mod/" + id);
                using (var doc = JsonDocument.Parse(json))
                {
                    var d = doc.RootElement;
                    TxtDetailName.Text = Str(d, "name");
                    TxtDetailMeta.Text = BuildMeta(d);
                    TxtDetailText.Text = Str(d, "text");

                    string cover = null;
                    var locals = new List<string>();
                    JsonElement imgs;
                    if (d.TryGetProperty("local_images", out imgs) && imgs.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var im in imgs.EnumerateArray())
                        {
                            if (im.ValueKind != JsonValueKind.String) continue;
                            string path = im.GetString();
                            if (!string.IsNullOrEmpty(path)) locals.Add(Path.GetFileName(path));
                        }
                        if (locals.Count > 0) cover = locals[0];
                    }
                    if (cover != null) LoadImageAsync(ImgCover, "/img/" + cover);
                    for (int i = 1; i < locals.Count && i <= 3; i++) AddShot(locals[i]);

                    BuildRequires(d);
                    BuildFiles(d);
                }
            }
            catch (Exception ex)
            {
                TxtDetailName.Text = "打不开这个模组";
                TxtDetailMeta.Text = ex.Message;
                Logger.Write("模组详情失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
            }
        }

        private static string BuildMeta(JsonElement d)
        {
            var bits = new List<string>();
            string v = Str(d, "version");
            if (!string.IsNullOrEmpty(v)) bits.Add("版本 " + v);
            string cat = Str(d, "category");
            if (!string.IsNullOrEmpty(cat)) bits.Add(cat);
            string sub = Str(d, "submitter");
            if (!string.IsNullOrEmpty(sub)) bits.Add("作者 " + sub);
            int dl = Int(d, "downloads");
            if (dl > 0) bits.Add("下载 " + dl);
            int like = Int(d, "like");
            if (like > 0) bits.Add("赞 " + like);
            return string.Join("  ·  ", bits);
        }

        private void AddShot(string fileName)
        {
            var img = new Image
            {
                Width = 74,
                Height = 44,
                Stretch = Stretch.UniformToFill,
                Margin = new Thickness(0, 0, 6, 6)
            };
            var b = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderBrush = TryBrush("ColorBrush6"),
                BorderThickness = new Thickness(1),
                Child = img
            };
            PanShots.Children.Add(b);
            LoadImageAsync(img, "/img/" + fileName);
        }

        private void BuildRequires(JsonElement d)
        {
            PanRequires.Children.Clear();
            int count = 0;
            JsonElement reqs;
            if (d.TryGetProperty("requires", out reqs) && reqs.ValueKind == JsonValueKind.Array)
            {
                foreach (var r in reqs.EnumerateArray())
                {
                    string rname = Str(r, "name");
                    if (string.IsNullOrEmpty(rname)) continue;
                    string url = Str(r, "url");
                    int rid = Int(r, "id");

                    var btn = new Controls.MyButton
                    {
                        Height = 26,
                        TextSize = 11.5,
                        Margin = new Thickness(0, 0, 6, 6),
                        Text = rname,
                        Width = Math.Min(280, 52 + rname.Length * 11)
                    };
                    int capturedId = rid;
                    string capturedUrl = url;
                    btn.Click += async (s, e) =>
                    {
                        if (capturedId > 0) await LoadDetailAsync(capturedId);
                        else if (!string.IsNullOrEmpty(capturedUrl)) GameService.OpenUrl(capturedUrl);
                    };
                    PanRequires.Children.Add(btn);
                    count++;
                }
            }

            TxtReqNone.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            TxtReqTitle.Text = count == 0
                ? "前置模组"
                : "前置模组（先装这些，点一下能直接跳过去）";
        }

        private void BuildFiles(JsonElement d)
        {
            PanFiles.Children.Clear();
            JsonElement files;
            bool any = false;
            if (d.TryGetProperty("files", out files) && files.ValueKind == JsonValueKind.Array)
            {
                foreach (var f in files.EnumerateArray())
                {
                    string fname = Str(f, "name");
                    int fid = Int(f, "id");
                    long size = Long(f, "size");
                    string fver = Str(f, "version");

                    var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var bits = new List<string> { fname };
                    if (!string.IsNullOrEmpty(fver)) bits.Add("v" + fver);
                    if (size > 0) bits.Add(HumanSize(size));

                    var info = new TextBlock
                    {
                        Text = string.Join("  ·  ", bits),
                        FontSize = 11.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x76, 0x76, 0x76)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 10, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    var btn = new Controls.MyButton
                    {
                        Height = 26,
                        TextSize = 11.5,
                        Width = 84,
                        Text = "下载",
                        ColorType = Controls.MyButtonColor.Highlight
                    };
                    int capturedFid = fid;
                    btn.Click += async (s, e) => await DownloadAsync(_detailId, capturedFid, btn);

                    Grid.SetColumn(info, 0);
                    Grid.SetColumn(btn, 1);
                    row.Children.Add(info);
                    row.Children.Add(btn);
                    PanFiles.Children.Add(row);
                    any = true;
                }
            }

            if (!any)
            {
                PanFiles.Children.Add(new TextBlock
                {
                    Text = "这个模组没挂可下载文件，去香蕉网页面看看。",
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x8C)),
                    TextWrapping = TextWrapping.Wrap
                });
            }
        }

        private async Task DownloadAsync(int modId, int fileId, Controls.MyButton btn)
        {
            if (!btn.IsEnabled) return;
            btn.IsEnabled = false;
            string old = btn.Text;
            btn.Text = "下载中";
            TxtDownloadState.Text = "正在下载，网络慢的话要等一会儿……";
            try
            {
                string json = await ModBrowser.DownloadAsync(modId, fileId, msg => TxtDownloadState.Text = msg);
                using (var doc = JsonDocument.Parse(json))
                {
                    var d = doc.RootElement;
                    string path = Str(d, "path");
                    long size = Long(d, "size");
                    TxtDownloadState.Text = "已下载：" + path + "（" + HumanSize(size) + "）\n解压后把 .dll 丢进 plugins。";
                    btn.Text = "已下载";
                }
            }
            catch (Exception ex)
            {
                TxtDownloadState.Text = "下载失败：" + ex.Message;
                btn.Text = old;
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        // ---------------------------------------------------------------- 工具

        private void LoadImageAsync(Image target, string path)
        {
            Task.Run(async () =>
            {
                try
                {
                    byte[] bytes = await ModBrowser.GetBytesAsync(path);
                    if (bytes == null || bytes.Length < 100) return;
                    await Dispatcher.InvokeAsync(() =>
                    {
                        try
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = new MemoryStream(bytes);
                            bmp.EndInit();
                            target.Source = bmp;
                        }
                        catch
                        {
                            // 图坏了就先空着
                        }
                    });
                }
                catch
                {
                    // 图下不到不影响列表
                }
            });
        }

        private static Brush TryBrush(string key)
        {
            var b = Application.Current.TryFindResource(key) as Brush;
            return b ?? Brushes.Transparent;
        }

        private static string Str(JsonElement el, string name)
        {
            JsonElement v;
            if (!el.TryGetProperty(name, out v)) return null;
            if (v.ValueKind == JsonValueKind.String) return v.GetString();
            if (v.ValueKind == JsonValueKind.Number) return v.ToString();
            return null;
        }

        private static int Int(JsonElement el, string name)
        {
            long l = Long(el, name);
            return l > int.MaxValue ? int.MaxValue : (int)l;
        }

        private static long Long(JsonElement el, string name)
        {
            JsonElement v;
            if (!el.TryGetProperty(name, out v)) return 0;
            if (v.ValueKind == JsonValueKind.Number)
            {
                long l;
                if (v.TryGetInt64(out l)) return l;
                double d;
                if (v.TryGetDouble(out d)) return (long)d;
            }
            if (v.ValueKind == JsonValueKind.String)
            {
                long l;
                if (long.TryParse(v.GetString(), out l)) return l;
            }
            return 0;
        }

        private static string HumanSize(long bytes)
        {
            if (bytes <= 0) return "未知大小";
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
