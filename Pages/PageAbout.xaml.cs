using System;
using System.Windows;
using System.Windows.Controls;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageAbout : UserControl, IRefreshable
    {
        public PageAbout()
        {
            InitializeComponent();
        }

        public void Refresh()
        {
            // 静态页面，无需刷新
        }

        private void BtnRepo_Click(object sender, EventArgs e)
        {
            try { GameService.OpenUrl("https://github.com/Meloong-Git/PCL"); }
            catch (Exception ex) { Logger.Write("打开链接失败：" + ex.Message); }
        }

        private void BtnSponsor_Click(object sender, EventArgs e)
        {
            try { GameService.OpenUrl("https://afdian.com/a/LTCat"); }
            catch (Exception ex) { Logger.Write("打开链接失败：" + ex.Message); }
        }

        private void BtnOpenCfg_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(Config.DataDir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }
    }
}
