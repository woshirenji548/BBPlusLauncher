using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    public enum MyHintTheme
    {
        Blue = 0,
        Red = 1,
        Yellow = 2
    }

    /// <summary>
    /// 移植自 PCL 的 MyHint（Controls/MyHint.xaml + .vb）：
    /// 左侧 3px 竖条 + 浅色底 + 深色文字的提示条。
    /// </summary>
    [ContentProperty("Text")]
    public class MyHint : Border
    {
        private readonly TextBlock LabText;
        private MyHintTheme _theme = MyHintTheme.Blue;

        public string Text
        {
            get { return LabText.Text; }
            set { LabText.Text = value ?? ""; }
        }

        public MyHintTheme Theme
        {
            get { return _theme; }
            set { _theme = value; UpdateUi(); }
        }

        public MyHint()
        {
            CornerRadius = new CornerRadius(3);
            BorderThickness = new Thickness(3, 0, 0, 0);
            Padding = new Thickness(12, 9, 12, 9);

            Child = LabText = new TextBlock
            {
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            };

            UpdateUi();
        }

        private void UpdateUi()
        {
            switch (Theme)
            {
                case MyHintTheme.Red:
                    Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xDD, 0xDF));
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xD8, 0x29, 0x29));
                    LabText.Foreground = new SolidColorBrush(Color.FromRgb(0xBF, 0x0B, 0x0B));
                    break;
                case MyHintTheme.Yellow:
                    Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xEB, 0xD7));
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0x7A, 0x00));
                    LabText.Foreground = new SolidColorBrush(Color.FromRgb(0xD8, 0x6C, 0x00));
                    break;
                default:
                    Background = new SolidColorBrush(Color.FromRgb(0xD9, 0xEC, 0xFF));
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0x11, 0x72, 0xD4));
                    LabText.Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x64, 0xB8));
                    break;
            }
        }
    }
}
