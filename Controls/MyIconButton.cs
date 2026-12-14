using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    public enum MyIconTheme
    {
        Color = 0,
        White = 1,
        Black = 2,
        Red = 3
    }

    /// <summary>
    /// 移植自 PCL 的 MyIconButton（Controls/MyIconButton.xaml + .vb）：
    /// 圆形热区 + Path 图标，White 主题用于标题栏的两个窗口按钮。
    /// </summary>
    public class MyIconButton : Border
    {
        private readonly Path PathIcon;

        public event EventHandler Click;

        private MyIconTheme _theme = MyIconTheme.Color;
        public MyIconTheme Theme
        {
            get { return _theme; }
            set { _theme = value; Refresh(); }
        }

        public string Logo
        {
            get { return PathIcon.Data == null ? null : PathIcon.Data.ToString(); }
            set
            {
                try { PathIcon.Data = value == null ? null : Geometry.Parse(value); }
                catch { /* 非法路径忽略 */ }
            }
        }

        private double _logoScale = 1;
        public double LogoScale
        {
            get { return _logoScale; }
            set
            {
                _logoScale = value;
                PathIcon.RenderTransform = new ScaleTransform(value, value);
            }
        }

        public MyIconButton()
        {
            CornerRadius = new CornerRadius(1000);
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;
            Child = PathIcon = new Path
            {
                Stretch = Stretch.Uniform,
                Margin = new Thickness(5),
                Fill = Brushes.White,
                IsHitTestVisible = false
            };

            MouseEnter += (s, e) => Refresh();
            MouseLeave += (s, e) => Refresh();
            MouseLeftButtonUp += (s, e) =>
            {
                var handler = Click;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
            };
        }

        private void Refresh()
        {
            bool hover = IsMouseOver;
            switch (Theme)
            {
                case MyIconTheme.White:
                    Background = hover ? new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent;
                    PathIcon.Fill = Brushes.White;
                    break;
                case MyIconTheme.Black:
                    Background = hover ? new SolidColorBrush(Color.FromArgb(0x22, 0, 0, 0)) : Brushes.Transparent;
                    PathIcon.Fill = Brushes.Black;
                    break;
                case MyIconTheme.Red:
                    Background = hover ? new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0, 0)) : Brushes.Transparent;
                    PathIcon.Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x4C, 0x4C));
                    break;
                default:
                    Background = hover ? new SolidColorBrush(Color.FromArgb(0x18, 0, 0, 0)) : Brushes.Transparent;
                    PathIcon.Fill = BBPlusLauncher.Core.Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray;
                    break;
            }
        }
    }
}
