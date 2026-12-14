using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageSetup : UserControl, IRefreshable
    {
        private bool _loading;
        private readonly DispatcherTimer _saveTimer;

        public PageSetup()
        {
            InitializeComponent();

            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _saveTimer.Tick += (s, e) => { _saveTimer.Stop(); SaveTheme(); };

            BuildPresets();
            Loaded += (s, e) => Refresh();
        }

        /// <summary>主题预设（对应 PCL 设置页的主题列表）。</summary>
        private void BuildPresets()
        {
            foreach (var preset in Theme.Presets)
            {
                var chip = new Border
                {
                    Width = 12,
                    Height = 12,
                    CornerRadius = new CornerRadius(2),
                    Background = new SolidColorBrush(Theme.FromHsl(preset.Hue, preset.Sat, 55 + preset.Light)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var label = new TextBlock
                {
                    Text = preset.Name,
                    Margin = new Thickness(6, 0, 0, 0),
                    FontSize = 12,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray
                };
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(chip);
                content.Children.Add(label);

                var button = new Controls.MyButton
                {
                    Height = 28,
                    Width = 88,
                    Margin = new Thickness(0, 0, 6, 6)
                };
                button.Content = content;
                var current = preset;
                button.Click += (s, e) => ApplyPreset(current);
                PanPresets.Children.Add(button);
            }
        }

        private void ApplyPreset((string Name, int Hue, int Sat, int Light, int Delta) preset)
        {
            Theme.Hue = preset.Hue;
            Theme.Sat = preset.Sat;
            Theme.Light = preset.Light;
            Theme.Delta = preset.Delta;
            Theme.Refresh();
            SyncSliders();
            SaveTheme();
            Logger.Write("已切换主题预设：" + preset.Name);
        }

        public void Refresh()
        {
            _loading = true;

            var cfg = Config.Current;
            TxtPath.Text = string.IsNullOrWhiteSpace(cfg.GamePath) ? "（尚未设置）" : cfg.GamePath;
            TxtArgs.Text = cfg.ExtraArgs ?? "";

            if (cfg.ScreenMode == "window") SegWindow.IsChecked = true;
            else if (cfg.ScreenMode == "borderless") SegBorderless.IsChecked = true;
            else SegFull.IsChecked = true;

            if (cfg.ScreenWidth == 1280 && cfg.ScreenHeight == 720) Seg720.IsChecked = true;
            else if (cfg.ScreenWidth == 1600 && cfg.ScreenHeight == 900) Seg900.IsChecked = true;
            else if (cfg.ScreenWidth == 2560 && cfg.ScreenHeight == 1440) Seg1440.IsChecked = true;
            else Seg1080.IsChecked = true;

            SyncSlidersCore();
            _loading = false;
        }

        private void SyncSliders() 
        {
            bool raw = _loading;
            _loading = true;
            SyncSlidersCore();
            _loading = raw;
        }

        private void SyncSlidersCore()
        {
            SliderHue.Value = Theme.Hue;
            SliderSat.Value = Theme.Sat;
            SliderDelta.Value = Theme.Delta + 90;
            SliderLight.Value = Theme.Light + 20;
            SliderTransparent.Value = Theme.Transparent;
            CheckColorful.IsChecked = Theme.Colorful;

            LabHue.Text = Theme.Hue + "°";
            LabSat.Text = Theme.Sat + "%";
            LabDelta.Text = Theme.Delta == 0 ? "0" : (Theme.Delta > 0 ? "+" + Theme.Delta : Theme.Delta.ToString());
            LabLight.Text = Theme.Light == 0 ? "0" : (Theme.Light > 0 ? "+" + Theme.Light : Theme.Light.ToString());
            LabTransparent.Text = Math.Round(Theme.WindowOpacity * 100) + "%";
        }

        private void SaveTheme()
        {
            var cfg = Config.Current;
            cfg.Hue = Theme.Hue;
            cfg.Sat = Theme.Sat;
            cfg.Light = Theme.Light;
            cfg.Delta = Theme.Delta;
            cfg.Colorful = Theme.Colorful;
            cfg.Transparent = Theme.Transparent;
            cfg.Save();
        }

        private void ScheduleSave()
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        // ===== 滑条 =====
        private void SliderHue_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            Theme.Hue = (int)Math.Round(SliderHue.Value);
            LabHue.Text = Theme.Hue + "°";
            Theme.Refresh();
            ScheduleSave();
        }

        private void SliderSat_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            Theme.Sat = (int)Math.Round(SliderSat.Value);
            LabSat.Text = Theme.Sat + "%";
            Theme.Refresh();
            ScheduleSave();
        }

        private void SliderLight_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            Theme.Light = (int)Math.Round(SliderLight.Value) - 20;
            LabLight.Text = Theme.Light == 0 ? "0" : (Theme.Light > 0 ? "+" + Theme.Light : Theme.Light.ToString());
            Theme.Refresh();
            ScheduleSave();
        }

        private void SliderDelta_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            Theme.Delta = (int)Math.Round(SliderDelta.Value) - 90;
            LabDelta.Text = Theme.Delta == 0 ? "0" : (Theme.Delta > 0 ? "+" + Theme.Delta : Theme.Delta.ToString());
            Theme.Refresh();
            ScheduleSave();
        }

        private void SliderTransparent_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_loading) return;
            Theme.Transparent = (int)Math.Round(SliderTransparent.Value);
            LabTransparent.Text = Math.Round(Theme.WindowOpacity * 100) + "%";
            Theme.Refresh();
            ScheduleSave();
        }

        private void CheckColorful_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            Theme.Colorful = CheckColorful.IsChecked == true;
            Theme.Refresh();
            SaveTheme();
        }

        // ===== 游戏路径 =====
        private void BtnBrowse_Click(object sender, EventArgs e)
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
            Refresh();
        }

        private void BtnDetect_Click(object sender, EventArgs e)
        {
            string dir = GameService.AutoDetect();
            if (dir == null)
            {
                MessageBox.Show("没在常见的 Steam 库和默认位置找到游戏，请手动浏览选择。",
                    "自动检测", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Config.Current.GamePath = dir;
            Config.Current.Save();
            Refresh();
            Logger.Write("自动检测到游戏目录：" + dir);
        }

        private void BtnOpenCfg_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(Config.DataDir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        // ===== 启动方式 =====
        private void SegMode_Checked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
            var rb = sender as RadioButton;
            if (rb == null || !(rb.Tag is string)) return;
            Config.Current.ScreenMode = (string)rb.Tag;
            Config.Current.Save();
        }

        private void SegRes_Checked(object sender, RoutedEventArgs e)
        {
            if (_loading) return;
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

        private void BtnSave_Click(object sender, EventArgs e)
        {
            Config.Current.ExtraArgs = (TxtArgs.Text ?? "").Trim();
            Config.Current.Save();
            SaveTheme();

            TxtSaved.Visibility = Visibility.Visible;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            timer.Tick += (s, args) => { timer.Stop(); TxtSaved.Visibility = Visibility.Collapsed; };
            timer.Start();
            Logger.Write("设置已保存。");
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("恢复默认设置？（游戏路径会保留）", "恢复默认",
                    MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;

            var cfg = Config.Current;
            string keep = cfg.GamePath;
            var defaults = new Config { GamePath = keep };
            cfg.ScreenMode = defaults.ScreenMode;
            cfg.ScreenWidth = defaults.ScreenWidth;
            cfg.ScreenHeight = defaults.ScreenHeight;
            cfg.ExtraArgs = "";
            cfg.Hue = defaults.Hue;
            cfg.Sat = defaults.Sat;
            cfg.Light = defaults.Light;
            cfg.Delta = defaults.Delta;
            cfg.Colorful = defaults.Colorful;
            cfg.Transparent = defaults.Transparent;
            cfg.Save();

            Theme.Hue = cfg.Hue;
            Theme.Sat = cfg.Sat;
            Theme.Light = cfg.Light;
            Theme.Delta = cfg.Delta;
            Theme.Colorful = cfg.Colorful;
            Theme.Transparent = cfg.Transparent;
            Theme.Refresh();

            Refresh();
            Logger.Write("已恢复默认设置。");
        }
    }
}
