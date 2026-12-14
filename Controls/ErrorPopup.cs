using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Controls
{
    /// <summary>模组报错弹窗：说清是什么导致的，能导出报告。</summary>
    public class ErrorPopup : Window
    {
        public ErrorPopup(List<ModIssue> issues)
        {
            Title = "模组报错";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            Width = 520;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            var shell = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromRgb(0xF7, 0xF7, 0xF7)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(12)
            };
            shell.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = System.Windows.Media.Colors.Black,
                BlurRadius = 16,
                ShadowDepth = 2,
                Opacity = 0.22
            };

            var root = new StackPanel();

            // 标题条
            var bar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xC0, 0x3A, 0x2B)),
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Padding = new Thickness(16, 10, 12, 10)
            };
            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barGrid.Children.Add(new TextBlock
            {
                Text = "模组报错了（" + issues.Count + " 条）",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            });
            var close = new TextBlock
            {
                Text = "✕",
                FontSize = 13,
                Foreground = Brushes.White,
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            close.MouseLeftButtonUp += (s, e) => Close();
            Grid.SetColumn(close, 1);
            barGrid.Children.Add(close);
            bar.Child = barGrid;
            root.Children.Add(bar);

            var body = new StackPanel { Margin = new Thickness(16, 12, 16, 8) };

            foreach (var issue in issues)
            {
                var card = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = new SolidColorBrush(Color.FromRgb(0xEC, 0xEC, 0xEC)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 8, 10, 9),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                var inner = new StackPanel();

                string who = string.IsNullOrEmpty(issue.ModName)
                    ? (string.IsNullOrEmpty(issue.Source) ? "未知来源" : issue.Source)
                    : issue.ModName;

                inner.Children.Add(new TextBlock
                {
                    Text = issue.TimeText + "　" + issue.Level + "　" + who,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0x3A, 0x2B)),
                    TextWrapping = TextWrapping.Wrap
                });

                if (!string.IsNullOrEmpty(issue.Message))
                {
                    inner.Children.Add(new TextBlock
                    {
                        Text = (string.IsNullOrEmpty(issue.ExceptionType) ? "" : issue.ExceptionType + "：") + issue.Message,
                        FontSize = 11.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60)),
                        TextWrapping = TextWrapping.Wrap,
                        MaxHeight = 54,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }

                inner.Children.Add(new TextBlock
                {
                    Text = "可能原因：" + issue.Cause,
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x6F, 0xFA)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 5, 0, 0)
                });

                card.Child = inner;
                body.Children.Add(card);
            }

            body.Children.Add(new TextBlock
            {
                Text = "日志：" + (ModLogWatcher.LogPath ?? "（还没找到）"),
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(0xA6, 0xA6, 0xA6)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(MakeButton("导出错误报告", true, (s, e) =>
            {
                try
                {
                    string path = ModLogWatcher.ExportReport();
                    MessageBox.Show("报告已导出：\n" + path, "导出完成", MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }));
            buttons.Children.Add(MakeButton("打开日志", false, (s, e) =>
            {
                try
                {
                    string path = ModLogWatcher.LogPath;
                    if (!string.IsNullOrEmpty(path) && System.IO.File.Exists(path))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                        { UseShellExecute = true });
                }
                catch (Exception ex) { Logger.Write("打开日志失败：" + ex.Message); }
            }));
            buttons.Children.Add(MakeButton("知道了", false, (s, e) => Close()));
            body.Children.Add(buttons);

            root.Children.Add(body);

            var scroll = new ScrollViewer
            {
                Content = root,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 520
            };
            shell.Child = scroll;
            Content = shell;

            MouseLeftButtonDown += (s, e) =>
            {
                try { DragMove(); } catch { }
            };
        }

        private static Button MakeButton(string text, bool primary, RoutedEventHandler click)
        {
            var btn = new Button
            {
                Content = text,
                Height = 28,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                FontSize = 11.5,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            if (primary)
            {
                btn.Background = new SolidColorBrush(Color.FromRgb(0x05, 0x55, 0xE1));
                btn.Foreground = Brushes.White;
                btn.BorderBrush = new SolidColorBrush(Color.FromRgb(0x05, 0x55, 0xE1));
            }
            else
            {
                btn.Background = Brushes.White;
                btn.Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x6F, 0xFA));
                btn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xC9, 0xDD, 0xF7));
            }
            btn.Click += click;
            return btn;
        }
    }
}
