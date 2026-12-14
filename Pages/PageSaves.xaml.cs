using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageSaves : UserControl, IRefreshable
    {
        public PageSaves()
        {
            InitializeComponent();
            Loaded += (s, e) => Refresh();
        }

        public void Refresh()
        {
            TxtSavePath.Text = "存档目录：" + GameService.SaveDir;
            var list = GameService.ListBackups();
            ListBackups.ItemsSource = list;
            TxtEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnBackup.IsEnabled = Directory.Exists(GameService.SaveDir);
        }

        private void BtnBackup_Click(object sender, EventArgs e)
        {
            try
            {
                var entry = GameService.CreateBackup();
                Refresh();
                MessageBox.Show("备份完成：\n" + entry.Name, "存档备份", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("备份失败：\n" + ex.Message, "存档备份", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnOpenSave_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(GameService.SaveDir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        private void BtnOpenBackup_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(Config.BackupDir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        private void BtnRestore_Click(object sender, EventArgs e)
        {
            var entry = ListBackups.SelectedItem as BackupEntry;
            if (entry == null)
            {
                MessageBox.Show("先在列表里选中一个备份。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var result = MessageBox.Show("确定用备份「" + entry.Name + "」覆盖当前存档吗？\n当前存档中未备份的进度会丢失。",
                "还原存档", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            if (result != MessageBoxResult.OK) return;

            try
            {
                GameService.Restore(entry.FilePath);
                MessageBox.Show("还原完成。", "还原存档", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("还原失败：\n" + ex.Message, "还原存档", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var entry = ListBackups.SelectedItem as BackupEntry;
            if (entry == null)
            {
                MessageBox.Show("先在列表里选中一个备份。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show("删除备份「" + entry.Name + "」？", "删除备份",
                    MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
            try
            {
                File.Delete(entry.FilePath);
                Logger.Write("已删除备份：" + entry.Name);
                Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：\n" + ex.Message, "删除备份", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
