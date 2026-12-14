using System;
using System.Windows;
using BBPlusLauncher.Core;

namespace BBPlusLauncher
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += (s, args) =>
            {
                Logger.Write("程序异常：" + args.Exception.Message);
                MessageBox.Show("启动器遇到一个异常：\n" + args.Exception.Message, "BB+ 启动器",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                args.Handled = true;
            };

            // 从配置恢复全局主题参数，再统一推送到资源字典
            var cfg = Config.Current;
            Theme.Hue = cfg.Hue;
            Theme.Sat = cfg.Sat;
            Theme.Light = cfg.Light;
            Theme.Delta = cfg.Delta;
            Theme.Colorful = cfg.Colorful;
            Theme.Transparent = cfg.Transparent;
            Theme.Refresh();

            Logger.Write("BB+ 启动器已启动（界面与主题系统照 PCL 实现）。");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            ModBrowser.StopServer();
            base.OnExit(e);
        }
    }
}
