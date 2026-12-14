# BB+ 启动器

Baldi's Basics Plus 的第三方启动器。界面不是「照着 PCL 画一遍」，而是把 [Plain Craft Launcher](https://github.com/Meloong-Git/PCL)（龙腾猫跃）的控件源码逐个移植成 C#，页面用这些控件拼成。

## 功能

- **启动**：自动检测 Steam 库、多游戏切换（BB+ / BBC / BBCR / 生日版 / 试玩版）、Unity 启动参数、存档备份还原
- **下载**：BB+ 0.1 → 0.14.5 共 48 条 Manifest、BBCR 六个构建、BBC 1.0 → 1.4.3、试玩版 Wayback 快照，全部点选，免手输；一键复制 `download_depot` 命令并打开 Steam 控制台
- **记录**：每次启动自动开一条游玩记录，退出结算时长，一条一个 json 落到 `%APPDATA%\BBPlusLauncher\records\`；种子 / 难度 / 死亡等可补填；导出 CSV / Markdown；全局 F9 面板
- **模组**：香蕉网（GameBanana）模组浏览，封面墙 → 详情（版本、前置模组、文件）→ 一键下载
- **报错检测**：一直盯 `BepInEx\LogOutput.log`，抓到 Error / Fatal / 异常就弹窗说明「疑似哪个模组 + 可能原因」，可导出错误报告

## 构建

需要 .NET 8 SDK：

```bash
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:EnableWindowsTargeting=true -o publish
```

推送到 `main` 也会自动构建，产物在 Actions 的 Artifacts 里（`BBPlusLauncher-win-x64`）。

## 目录

```
Controls/   MyButton / MyCard / MyListItem / MyIconButton / MyHint（移植自 PCL）、RecordPanel（F9）、ErrorPopup
tools/      banana_mods.py（GameBanana 爬虫，随 exe 内嵌）、check_handlers.py（XAML 事件签名检查）
Core/       Theme / Config / GameService / GameProfile / VersionCatalog / PlayRecords / ModBrowser / ModLogWatcher
Pages/      PageLaunch / PageDownload / PageSaves / PageRecords / PageMods / PageSetup / PageAbout
```

## 署名与声明

- 控件源码与主题算法来自 [Plain Craft Launcher](https://github.com/Meloong-Git/PCL)（作者：龙腾猫跃），遵循其分发许可与合理使用指南：关于页首位署名、不使用 PCL 名称、不暗示官方、主色相保持蓝色。
- 本项目与 PCL、龙腾猫跃、Basically Games 均无隶属关系；不含 Minecraft 相关功能。
- Baldi's Basics Plus 及其素材版权归 Basically Games 所有。
