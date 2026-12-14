using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    /// <summary>
    /// 移植自 PCL 的 MyCard（Controls/MyCard.vb）：
    /// 圆角 5 的白色半透明卡片 + 柔和投影 + 13px 粗体标题，鼠标进入时投影变主色、标题变深主色。
    /// </summary>
    [ContentProperty("Content")]
    public class MyCard : Grid
    {
        private readonly Border ShadowBack;
        private readonly Border MainBorder;
        private readonly TextBlock MainTitle;
        private readonly ContentPresenter Host;
        private object _content;

        public string Title
        {
            get { return MainTitle.Text; }
            set { MainTitle.Text = value ?? ""; }
        }

        public object Content
        {
            get { return _content; }
            set { _content = value; Host.Content = value; }
        }

        public MyCard()
        {
            Margin = new Thickness(0, 0, 0, 15);
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(40) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            ShadowBack = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = Brushes.White,
                Margin = new Thickness(-1.5, -1.5, -1.5, -2.5),
                Effect = new DropShadowEffect
                {
                    Color = Theme.ColorOf("ColorObject1", Color.FromRgb(52, 61, 74)),
                    BlurRadius = 6,
                    ShadowDepth = 1,
                    Direction = 270,
                    Opacity = 0.13
                }
            };

            MainBorder = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(Color.FromArgb(247, 255, 255, 255))
            };
            SetRowSpan(MainBorder, 2);

            MainTitle = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(15, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Foreground = Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray,
                IsHitTestVisible = false
            };

            Host = new ContentPresenter { Margin = new Thickness(15, 0, 15, 14) };
            SetRow(Host, 1);

            Children.Add(ShadowBack);
            Children.Add(MainBorder);
            Children.Add(MainTitle);
            Children.Add(Host);

            Theme.Changed += OnThemeChanged;
            Unloaded += (s, e) => Theme.Changed -= OnThemeChanged;

            MouseEnter += (s, e) => Animate(true);
            MouseLeave += (s, e) => Animate(false);
        }

        private void OnThemeChanged()
        {
            MainTitle.Foreground = Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray;
            Animate(IsMouseOver);
        }

        private void Animate(bool hover)
        {
            var effect = ShadowBack.Effect as DropShadowEffect;
            if (effect != null)
            {
                var colorTo = hover
                    ? Theme.ColorOf("ColorObject4", Color.FromRgb(72, 144, 245))
                    : Theme.ColorOf("ColorObject1", Color.FromRgb(52, 61, 74));
                var colorAnimation = new ColorAnimation(colorTo, TimeSpan.FromMilliseconds(90));
                effect.BeginAnimation(DropShadowEffect.ColorProperty, colorAnimation);

                var opacityAnimation = new DoubleAnimation(hover ? 0.4 : 0.13, TimeSpan.FromMilliseconds(90));
                effect.BeginAnimation(DropShadowEffect.OpacityProperty, opacityAnimation);
            }

            var titleBrush = new SolidColorBrush(
                (MainTitle.Foreground as SolidColorBrush) != null
                    ? ((SolidColorBrush)MainTitle.Foreground).Color
                    : Colors.DimGray);
            MainTitle.Foreground = titleBrush;
            titleBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(
                hover ? Theme.ColorOf("ColorObject2", Color.FromRgb(11, 91, 203))
                      : Theme.ColorOf("ColorObject1", Color.FromRgb(52, 61, 74)),
                TimeSpan.FromMilliseconds(90)));
        }
    }
}
