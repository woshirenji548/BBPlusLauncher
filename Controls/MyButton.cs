using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    public enum MyButtonColor
    {
        Normal = 0,
        Highlight = 1,
        Red = 2
    }

    /// <summary>
    /// 移植自 PCL 的 MyButton（Controls/MyButton.xaml + .vb）：
    /// 外层透明边框 + 内层圆角 3、1px 描边、半透明白底的 Border，文字颜色绑定到描边色。
    /// 配色档位与悬停变色逻辑与原版一致：Normal = ColorBrush1 → 3，Highlight = ColorBrush2 → 3。
    /// </summary>
    public class MyButton : Border
    {
        private readonly Border PanFore;
        private readonly TextBlock LabText;

        public event EventHandler Click;

        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(MyButton),
                new PropertyMetadata("", (d, e) => ((MyButton)d).LabText.Text = e.NewValue as string ?? ""));

        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        /// <summary>自定义内容（用于带色块的预设按钮），会替换内部文字。</summary>
        public object Content
        {
            get { return PanFore.Child; }
            set { PanFore.Child = value as UIElement; }
        }

        public double TextSize
        {
            get { return LabText.FontSize; }
            set { LabText.FontSize = value; }
        }

        private MyButtonColor _colorType = MyButtonColor.Normal;
        public MyButtonColor ColorType
        {
            get { return _colorType; }
            set { _colorType = value; Refresh(false); }
        }

        public MyButton()
        {
            Background = Theme.BrushOf("ColorBrushSemiTransparent") ?? Brushes.Transparent;

            PanFore = new Border
            {
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray,
                Background = Theme.BrushOf("ColorBrushHalfWhite") ?? Brushes.White
            };

            LabText = new TextBlock
            {
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            BindingOperations.SetBinding(LabText, TextBlock.ForegroundProperty,
                new Binding("BorderBrush") { Source = PanFore });

            PanFore.Child = LabText;
            Child = PanFore;

            Cursor = Cursors.Hand;
            Theme.Changed += OnThemeChanged;
            Unloaded += (s, e) => Theme.Changed -= OnThemeChanged;
            MouseEnter += (s, e) => Refresh(true);
            MouseLeave += (s, e) => Refresh(false);
            IsEnabledChanged += (s, e) => Refresh(false);
            MouseLeftButtonUp += OnMouseUp;
        }

        private void OnThemeChanged()
        {
            Background = Theme.BrushOf("ColorBrushSemiTransparent") ?? Brushes.Transparent;
            if (!(PanFore.Child is TextBlock))
            {
                PanFore.Background = Theme.BrushOf("ColorBrushHalfWhite") ?? Brushes.White;
            }
            Refresh(IsMouseOver);
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!IsEnabled) return;
            var handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
            e.Handled = true;
        }

        /// <summary>对应 PCL 的 RefreshColor：按 ColorType 与悬停状态切换描边色。</summary>
        private void Refresh(bool isMouseOver)
        {
            Color target;

            if (!IsEnabled)
            {
                target = Theme.ColorOf("ColorObjectGray4", Color.FromRgb(166, 166, 166));
            }
            else if (ColorType == MyButtonColor.Highlight)
            {
                target = isMouseOver
                    ? Theme.ColorOf("ColorObject3", Color.FromRgb(19, 112, 243))
                    : Theme.ColorOf("ColorObject2", Color.FromRgb(11, 91, 203));
            }
            else if (ColorType == MyButtonColor.Red)
            {
                target = isMouseOver ? Color.FromRgb(0xFF, 0x4C, 0x4C) : Color.FromRgb(0xCE, 0x21, 0x11);
            }
            else
            {
                target = isMouseOver
                    ? Theme.ColorOf("ColorObject3", Color.FromRgb(19, 112, 243))
                    : Theme.ColorOf("ColorObject1", Color.FromRgb(52, 61, 74));
            }

            int duration = isMouseOver ? 100 : 200;
            AnimateBorder(target, duration);
        }

        private void AnimateBorder(Color to, int milliseconds)
        {
            var current = PanFore.BorderBrush as SolidColorBrush;
            var brush = new SolidColorBrush(current != null ? current.Color : to);
            PanFore.BorderBrush = brush;

            var animation = new ColorAnimation(to, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            brush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
        }
    }
}
