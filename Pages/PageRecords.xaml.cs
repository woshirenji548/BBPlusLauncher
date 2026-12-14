using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using BBPlusLauncher.Core;

namespace BBPlusLauncher.Pages
{
    public partial class PageRecords : UserControl, IRefreshable
    {
        private List<PlayRecord> _items = new List<PlayRecord>();
        private PlayRecord _selected;

        public PageRecords()
        {
            InitializeComponent();
            Loaded += (s, e) => Refresh();
        }

        public void Refresh()
        {
            // 记录插件写下的局先并进来，再展示
            try { PlayRecords.ImportAuto(); } catch { }

            _items = PlayRecords.Load(30);
            ListRecords.ItemsSource = null;
            ListRecords.ItemsSource = _items;
            TxtSummary.Text = PlayRecords.SummaryText();
            TxtLive.Text = PlayRecords.IsRunning
                ? "这一局还在玩：" + PlayRecords.Current.Start.ToString("HH:mm") + " 开始，退出游戏后自动结算。"
                : "当前没有正在进行的游戏。";
            if (_items.Count > 0 && _selected == null) ListRecords.SelectedIndex = 0;
            UpdatePluginStatus();
        }

        private void ListRecords_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selected = ListRecords.SelectedItem as PlayRecord;
            ShowSelected();
        }

        private void ShowSelected()
        {
            var r = _selected;
            if (r == null)
            {
                TxtDetailTitle.Text = "左边选一条记录";
                TxtDetailSub.Text = "";
                TxtSeed.Text = TxtMode.Text = TxtDifficulty.Text = TxtDeaths.Text = "";
                TxtShop.Text = TxtCamp.Text = TxtNotes.Text = TxtFloors.Text = "";
                return;
            }

            TxtDetailTitle.Text = r.StartText + "　" + r.GameName;
            TxtDetailSub.Text = "时长 " + r.DurationText +
                                (string.IsNullOrEmpty(r.GameVersion) ? "" : "　·　游戏版本 " + r.GameVersion) +
                                (string.IsNullOrEmpty(r.ExePath) ? "" : "\n" + r.ExePath);
            TxtSeed.Text = r.Seed ?? "";
            TxtMode.Text = r.Mode ?? "";
            TxtDifficulty.Text = r.Difficulty ?? "";
            TxtDeaths.Text = r.Deaths > 0 ? r.Deaths.ToString() : "";
            TxtShop.Text = r.ShopTime ?? "";
            TxtCamp.Text = r.CampTime ?? "";
            TxtNotes.Text = r.Notes ?? "";

            if (r.Floors != null && r.Floors.Count > 0)
            {
                var bits = new List<string>();
                foreach (string f in r.Floors) bits.Add(f.Replace("|", "　"));
                TxtFloors.Text = "楼层时间：" + string.Join("　/　", bits);
            }
            else
            {
                TxtFloors.Text = "";
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            var r = _selected;
            if (r == null)
            {
                MessageBox.Show("先在左边选一条记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            r.Seed = TxtSeed.Text.Trim();
            r.Mode = TxtMode.Text.Trim();
            r.Difficulty = TxtDifficulty.Text.Trim();
            r.ShopTime = TxtShop.Text.Trim();
            r.CampTime = TxtCamp.Text.Trim();
            r.Notes = TxtNotes.Text.Trim();

            int deaths;
            r.Deaths = int.TryParse(TxtDeaths.Text.Trim(), out deaths) ? deaths : 0;

            PlayRecords.Save(r);
            Logger.Write("已保存记录 " + r.Id);
            Refresh();
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var r = _selected;
            if (r == null) return;
            if (MessageBox.Show("删掉这条记录？\n" + r.StartText, "确认", MessageBoxButton.OKCancel,
                    MessageBoxImage.Question) != MessageBoxResult.OK) return;

            PlayRecords.Delete(r);
            _selected = null;
            Refresh();
            ShowSelected();
        }

        private void BtnOpenDir_Click(object sender, EventArgs e)
        {
            try { GameService.OpenFolder(PlayRecords.Dir); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        private void BtnExportCsv_Click(object sender, EventArgs e)
        {
            try
            {
                string path = PlayRecords.ExportCsv();
                Logger.Write("已导出 CSV：" + path);
                MessageBox.Show("已导出：\n" + path, "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void BtnExportMd_Click(object sender, EventArgs e)
        {
            try
            {
                string path = PlayRecords.ExportMarkdown();
                Logger.Write("已导出 Markdown：" + path);
                MessageBox.Show("已导出：\n" + path, "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            Refresh();
        }

        private void BtnPluginInstall_Click(object sender, EventArgs e)
        {
            string msg = RecordPluginInstaller.EnsureInstalled(force: true);
            UpdatePluginStatus();
            MessageBox.Show(msg, "记录插件", MessageBoxButton.OK,
                RecordPluginInstaller.IsInstalled ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        private void BtnPluginCheck_Click(object sender, EventArgs e)
        {
            UpdatePluginStatus();
        }

        /// <summary>右下那块「记录插件」状态文字。</summary>
        private void UpdatePluginStatus()
        {
            if (TxtPlugin == null) return;
            if (string.IsNullOrEmpty(RecordPluginInstaller.GameDir))
            {
                TxtPlugin.Text = "记录插件：还没设置游戏目录，先到「设置」里选游戏本体文件夹。";
                return;
            }
            if (!RecordPluginInstaller.HasLoader)
            {
                TxtPlugin.Text = "记录插件：游戏目录里没有 BepInEx（模组加载器）。装好加载器后点「安装/更新记录插件」，就会自动往 BepInEx\\plugins 里放一份，游戏内自动记录时长。";
                return;
            }
            TxtPlugin.Text = RecordPluginInstaller.IsInstalled
                ? "记录插件：已装好，游戏退出后这一局会自动出现在上面的列表里（时长自动，种子/死亡仍需手填）。"
                : "记录插件：检测到 BepInEx，还没装插件，点右边按钮一键装。";
        }
    }
}
