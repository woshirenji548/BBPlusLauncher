using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using BBPlusLauncher.Pages;

namespace BBPlusLauncher
{
    public partial class MainWindow : Window
    {
        private readonly PageLaunch _launch;
        private readonly PageDownload _download;
        private readonly PageSaves _saves;
        private readonly PageRecords _records;
        private readonly PageMods _mods;
        private readonly PageSetup _setup;
        private readonly PageAbout _about;

        public MainWindow()
        {
            InitializeComponent();

            _launch = new PageLaunch();
            _download = new PageDownload();
            _saves = new PageSaves();
            _records = new PageRecords();
            _mods = new PageMods();
            _setup = new PageSetup();
            _about = new PageAbout();

            BorderForm.SizeChanged += (s, e) =>
                RectForm.Rect = new Rect(0, 0, Math.Max(e.NewSize.Width, 0), Math.Max(e.NewSize.Height, 0));
            RectForm.Rect = new Rect(0, 0, BorderForm.ActualWidth, BorderForm.ActualHeight);

            Core.Theme.Changed += ApplyThemeVisuals;
            ApplyThemeVisuals();

            Navigate(0);
            InitHotkey();
            InitModLogWatch();
        }

        // ===== 模组报错监控 =====

        private Controls.ErrorPopup _errorPopup;

        private void InitModLogWatch()
        {
            if (!Core.Config.Current.WatchModErrors) return;
            try
            {
                Core.ModLogWatcher.Found += OnModIssues;
                Core.ModLogWatcher.Start(Core.Config.Current.GamePath);
            }
            catch (Exception ex)
            {
                Core.Logger.Write("启动模组日志监控失败：" + ex.Message);
            }
        }

        private void OnModIssues(System.Collections.Generic.List<Core.ModIssue> issues)
        {
            Dispatcher.Invoke(() =>
            {
                if (_errorPopup != null && _errorPopup.IsVisible)
                {
                    _errorPopup.Close();
                    _errorPopup = null;
                }
                _errorPopup = new Controls.ErrorPopup(issues) { Owner = this };
                _errorPopup.Closed += (s, e) => _errorPopup = null;
                _errorPopup.Show();
                _errorPopup.Activate();
            });
        }

        // ===== F9 记录面板（全局热键，游戏里也能按） =====

        private const int WmHotkey = 0x0312;
        private const int HotkeyF9 = 1;
        private Controls.RecordPanel _panel;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private void InitHotkey()
        {
            try
            {
                var helper = new System.Windows.Interop.WindowInteropHelper(this);
                IntPtr handle = helper.EnsureHandle();
                if (!RegisterHotKey(handle, HotkeyF9, 0, 0x78))
                {
                    Core.Logger.Write("F9 热键被别的程序占用了，记录页仍可正常使用。");
                    return;
                }
                System.Windows.Interop.HwndSource.FromHwnd(handle).AddHook(WndProc);
            }
            catch (Exception ex)
            {
                Core.Logger.Write("注册 F9 热键失败：" + ex.Message);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WmHotkey && wParam.ToInt32() == HotkeyF9)
            {
                ToggleRecordPanel();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void ToggleRecordPanel()
        {
            try
            {
                if (_panel != null && _panel.IsVisible)
                {
                    _panel.Hide();
                    return;
                }
                if (_panel == null) _panel = new Controls.RecordPanel { Owner = this };
                _panel.Reload();
                _panel.Show();
                _panel.Activate();
            }
            catch (Exception ex)
            {
                Core.Logger.Write("打开记录面板失败：" + ex.Message);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            try
            {
                UnregisterHotKey(new System.Windows.Interop.WindowInteropHelper(this).Handle, HotkeyF9);
            }
            catch
            {
                // 关窗时热键已经跟着句柄一起没了
            }
            Core.ModLogWatcher.Stop();
            base.OnClosed(e);
        }

        /// <summary>对应 PCL 的 ThemeRefreshMain：顶栏三段渐变 + 主界面彩色背景/纯色背景 + 窗口不透明度。</summary>
        private void ApplyThemeVisuals()
        {
            try
            {
                PanTitle.Background = Core.Theme.TitleBarBrush();
                BorderForm.Background = Core.Theme.FormBrush();
                Opacity = Core.Theme.WindowOpacity;
            }
            catch
            {
                // 资源尚未就绪时忽略
            }
        }

        /// <summary>当前显示的页面（外面偶尔要刷它）。</summary>
        public UserControl CurrentPage => PageHost.Content as UserControl;

        private Controls.MyListItem[] NavItems
        {
            get { return new[] { NavLaunch, NavDownload, NavSaves, NavMods, NavSetup, NavAbout }; }
        }

        private void Nav_Click(object sender, EventArgs e)
        {
            var item = sender as Controls.MyListItem;
            if (item == null || item.Tag == null) return;
            int index;
            if (!int.TryParse(item.Tag.ToString(), out index)) return;
            Navigate(index);
        }

        private void Navigate(int index)
        {
            foreach (var nav in NavItems)
            {
                int own;
                nav.IsChecked = nav.Tag != null && int.TryParse(nav.Tag.ToString(), out own) && own == index;
            }

            UserControl page;
            switch (index)
            {
                case 1: page = _download; break;
                case 2: page = _saves; break;
                case 3: page = _mods; break;
                case 4: page = _setup; break;
                case 5: page = _about; break;
                case 6: page = _records; break;
                default: page = _launch; break;
            }

            if (PageHost.Content != page) PageHost.Content = page;

            var refreshable = page as IRefreshable;
            if (refreshable != null) refreshable.Refresh();
        }

        // ===== 标题栏 =====
        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { /* 拖动时偶发的鼠标状态异常，忽略 */ }
        }

        private void BtnMin_Click(object sender, EventArgs e) => WindowState = WindowState.Minimized;

        private void BtnClose_Click(object sender, EventArgs e) => Close();

        // ===== 缩放（PCL 用自绘热区实现，这里同样处理） =====
        private double LimitW(double w) => Math.Max(MinWidth, Math.Min(w, SystemParameters.WorkArea.Width * 2));
        private double LimitH(double h) => Math.Max(MinHeight, Math.Min(h, SystemParameters.WorkArea.Height * 2));

        private void ThumbL_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (WindowState != WindowState.Normal) return;
            double w = LimitW(Width - e.HorizontalChange);
            Left += Width - w;
            Width = w;
        }

        private void ThumbR_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (WindowState != WindowState.Normal) return;
            Width = LimitW(Width + e.HorizontalChange);
        }

        private void ThumbT_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (WindowState != WindowState.Normal) return;
            double h = LimitH(Height - e.VerticalChange);
            Top += Height - h;
            Height = h;
        }

        private void ThumbB_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (WindowState != WindowState.Normal) return;
            Height = LimitH(Height + e.VerticalChange);
        }

        private void ThumbLT_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ThumbL_DragDelta(sender, e);
            ThumbT_DragDelta(sender, e);
        }

        private void ThumbRT_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ThumbR_DragDelta(sender, e);
            ThumbT_DragDelta(sender, e);
        }

        private void ThumbLB_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ThumbL_DragDelta(sender, e);
            ThumbB_DragDelta(sender, e);
        }

        private void ThumbRB_DragDelta(object sender, DragDeltaEventArgs e)
        {
            ThumbR_DragDelta(sender, e);
            ThumbB_DragDelta(sender, e);
        }
    }

    public interface IRefreshable
    {
        void Refresh();
    }
}
