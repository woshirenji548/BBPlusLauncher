using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    /// <summary>
    /// 移植自 PCL 的 MyListItem（Controls/MyListItem.xaml + .vb）：
    /// 高 42 的列表项，悬停/选中时在背后浮出 ColorBrush7 + ColorBrush6 描边的圆角 6 底板，
    /// 选中时文字转主色并显示 2px 勾选条。
    /// </summary>
    public class MyListItem : Grid
    {
        private readonly Border RectBack;
        private readonly Border RectCheck;
        private readonly ContentPresenter SlotIcon;
        private readonly TextBlock LabTitle;
        private bool _checked;
        private bool _hover;

        public event EventHandler Click;

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register("Title", typeof(string), typeof(MyListItem),
                new PropertyMetadata("", (d, e) =>
                {
                    var item = (MyListItem)d;
                    if (item.LabTitle != null) item.LabTitle.Text = e.NewValue as string ?? "";
                }));

        public string Title
        {
            get { return (string)GetValue(TitleProperty); }
            set { SetValue(TitleProperty, value); }
        }

        /// <summary>图标：任意元素（例如 Segoe MDL2 字形或 Path）。</summary>
        public FrameworkElement Icon
        {
            get { return SlotIcon.Content as FrameworkElement; }
            set { SlotIcon.Content = value; }
        }

        public bool IsChecked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                UpdateVisual(true);
            }
        }

        public MyListItem()
        {
            Height = 42;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;

            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            RectBack = new Border
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                BorderBrush = Theme.BrushOf("ColorBrush6") ?? Brushes.Transparent,
                Background = Theme.BrushOf("ColorBrush7") ?? Brushes.White,
                Opacity = 0,
                IsHitTestVisible = false,
                RenderTransform = new ScaleTransform(0.92, 0.92),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            SetColumnSpan(RectBack, 3);

            RectCheck = new Border
            {
                Width = 2,
                Height = 18,
                CornerRadius = new CornerRadius(1),
                Background = Theme.BrushOf("ColorBrush3") ?? Brushes.DodgerBlue,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };

            SlotIcon = new ContentPresenter
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            SetColumn(SlotIcon, 1);

            LabTitle = new TextBlock
            {
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Theme.BrushOf("ColorBrush1") ?? Brushes.DimGray
            };
            SetColumn(LabTitle, 2);

            Children.Add(RectBack);
            Children.Add(RectCheck);
            Children.Add(SlotIcon);
            Children.Add(LabTitle);

            Theme.Changed += OnThemeChanged;
            Unloaded += (s, e) => Theme.Changed -= OnThemeChanged;

            MouseEnter += (s, e) => { _hover = true; UpdateVisual(true); };
            MouseLeave += (s, e) => { _hover = false; UpdateVisual(true); };
            MouseLeftButtonUp += (s, e) =>
            {
                var handler = Click;
                if (handler == null) return;
                handler(this, EventArgs.Empty);
                e.Handled = true;
            };
        }

        private void OnThemeChanged()
        {
            RectBack.BorderBrush = Theme.BrushOf("ColorBrush6") ?? Brushes.Transparent;
            RectBack.Background = Theme.BrushOf("ColorBrush7") ?? Brushes.White;
            RectCheck.Background = Theme.BrushOf("ColorBrush3") ?? Brushes.DodgerBlue;
            UpdateVisual(false);
        }

        private void UpdateVisual(bool animate)
        {
            double targetOpacity = (_checked || _hover) ? 1 : 0;
            double targetScale = (_checked || _hover) ? 1 : 0.92;
            var rectBack = RectBack;

            if (animate)
            {
                rectBack.BeginAnimation(OpacityProperty, new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(120)));
                if (rectBack.RenderTransform is ScaleTransform transform)
                {
                    transform.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(160)));
                    transform.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(160)));
                }
            }
            else
            {
                rectBack.Opacity = targetOpacity;
            }

            var titleBrush = new SolidColorBrush(
                LabTitle.Foreground is SolidColorBrush brush ? brush.Color : Colors.DimGray);
            LabTitle.Foreground = titleBrush;
            titleBrush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(
                _checked ? Theme.ColorOf("ColorObject3", Color.FromRgb(19, 112, 243))
                         : Theme.ColorOf("ColorObject1", Color.FromRgb(52, 61, 74)),
                TimeSpan.FromMilliseconds(120)));

            LabTitle.FontWeight = _checked ? FontWeights.Bold : FontWeights.Normal;
            RectCheck.Visibility = _checked ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
