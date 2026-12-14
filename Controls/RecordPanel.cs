using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    /// <summary>按 F9 弹出的记录面板（游戏里也能用，窗口置顶）。</summary>
    public class RecordPanel : Window
    {
        private readonly StackPanel _list;
        private readonly TextBlock _live;
        private readonly DispatcherTimer _timer;

        public RecordPanel()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            Width = 360;
            Height = 366;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var shell = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x1B, 0x1E, 0x24)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 12, 16, 14)
            };

            var root = new StackPanel();

            var head = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(new TextBlock
            {
                Text = "游玩记录",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            });
            var close = new TextBlock
            {
                Text = "F9 关闭",
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(close, 1);
            head.Children.Add(close);

            _live = new TextBlock
            {
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 0x9F, 0xD8, 0xFF)),
                Margin = new Thickness(0, 0, 0, 8),
                TextWrapping = TextWrapping.Wrap
            };

            _list = new StackPanel();

            root.Children.Add(head);
            root.Children.Add(_live);
            root.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF)),
                Margin = new Thickness(0, 0, 0, 8)
            });
            root.Children.Add(_list);
            shell.Child = root;
            Content = shell;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => RenderLive();
            Loaded += (s, e) =>
            {
                Reload();
                _timer.Start();
            };
            Closed += (s, e) => _timer.Stop();
        }

        public void Reload()
        {
            _list.Children.Clear();
            var items = PlayRecords.Load(8);
            if (items.Count == 0)
            {
                _list.Children.Add(Tip("还没有记录，玩一局就有了。"));
            }
            else
            {
                foreach (var r in items)
                {
                    var row = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
                    row.Children.Add(new TextBlock
                    {
                        Text = r.StartText + "　" + r.GameName,
                        FontSize = 12,
                        Foreground = Brushes.White
                    });
                    var bits = new List<string> { r.DurationText };
                    if (!string.IsNullOrEmpty(r.Seed)) bits.Add("种子 " + r.Seed);
                    if (!string.IsNullOrEmpty(r.Difficulty)) bits.Add(r.Difficulty);
                    if (r.Deaths > 0) bits.Add("死亡 " + r.Deaths);
                    row.Children.Add(new TextBlock
                    {
                        Text = string.Join("　·　", bits),
                        FontSize = 10.5,
                        Foreground = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                    _list.Children.Add(row);
                }
            }
            RenderLive();
        }

        private void RenderLive()
        {
            var cur = PlayRecords.Current;
            if (cur == null)
            {
                _live.Text = "当前没有在玩。记录自动存到 records 文件夹。";
                return;
            }
            var span = DateTime.Now - cur.Start;
            _live.Text = string.Format("这一局：{0:HH:mm} 开始，已经玩了 {1:hh\\:mm\\:ss}（退出游戏后自动结算）",
                cur.Start, span);
        }

        private static TextBlock Tip(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
                TextWrapping = TextWrapping.Wrap
            };
        }
    }
}
