# BB+ 启动器

## 下载（免安装）

- 启动器：<https://github.com/woshirenji548/BBPlusLauncher/releases/latest/download/BBPlusLauncher.exe>
- **Python 安装包（模组页打不开就下这个）**：<https://github.com/woshirenji548/BBPlusLauncher/releases/latest/download/python-installer.exe>
- 记录插件（启动器会自动装，一般不用手动下）：<https://github.com/woshirenji548/BBPlusLauncher/releases/latest/download/BBRecordPlugin.dll>

双击 `BBPlusLauncher.exe` 就能用。**如果「模组」页一直转圈打不开**，说明本机没有 Python：去上面的链接下载 `python-installer.exe` 装上（安装时勾着 Add to PATH、其余默认下一步即可），重启启动器再点「重新检测」。启动器里也有「下载并安装 Python」按钮，效果一样，会直接从 GitHub 拉这个安装包。

Baldi's Basics Plus 的第三方启动器。界面不是「照着 PCL 画一遍」，而是**把 Plain Craft Launcher（龙腾猫跃）的控件源码逐个移植**过来，页面用这些控件拼成。

## 1.1.1 新增：模组管理

「模组」页多了一块**已安装模组**，直接对着 `BepInEx\plugins` 干活：

- **禁用 / 启用**：禁用就是把 `Xxx.dll` 改名成 `Xxx.dll.disabled`（文件夹模组同理，整个文件夹加后缀）。BepInEx 只认 `.dll`，改名之后就不再加载它 —— 排查冲突就一个一个关，不用删文件，点「启用」原样回来。
- **信息**：版本（读程序集元数据，不加载代码）、大小、修改时间、完整路径，以及日志里抓到多少条疑似属于它的报错。
- **更新**：拿模组名去香蕉网搜一次，匹配到就直接跳到下面那个模组详情页，对着香蕉网版本和本地版本比一眼；没搜到就用浏览器打开搜索页。
- 筛选：全部 / 已启用 / 已禁用 / **有报错**；有报错的模组左边描红边、名字后面标「日志报错 N」。
- 「全部启用」一键把停用的都恢复，防止排查完忘了开。

## 1.1 改了什么

- **修「点模组页直接卡死」**：Windows 上 `python.exe` 可能只是应用商店的占位程序（点了会跳商店、进程不退出），旧版在界面线程同步读它的输出，所以一整页冻住。现在探测改成后台线程 + 3 秒硬超时 + 超时杀进程，页面先出来再显示检测结果。
- **修「本地接口一直等」**：访问 `127.0.0.1:8791` 的超时从 60 秒缩短到 4 秒，且全程异步，不再 `async` 混着 `.Result`。
- **认改名的主程序**：汉化 / 整合包常常把主程序改成 `BALDI.exe`。现在按四步找：配置里记的名字 → 名字带 baldi → 旁边有同名 `_Data` 文件夹 → 目录里只有一个 exe。
- 版本号到 1.1。

## 控件移植（`Controls/`）

| 本项目 | PCL 原文件 | 移植内容 |
| --- | --- | --- |
| `MyButton.cs` | `Controls/MyButton.xaml(.vb)` | 双层 Border（外层透明底座 + 内层圆角 3、1px 描边、`ColorBrushHalfWhite` 底），文字颜色**绑定**到描边色；`ColorType` 三档：Normal = Brush1→hover Brush3，Highlight = Brush2→hover Brush3，Red = 深红↔亮红；禁用态 Gray4；100ms / 200ms 过渡 |
| `MyCard.cs` | `Controls/MyCard.vb` | 圆角 5 白色卡片（#F7FFFFFF）+ DropShadow（ColorObject1、Blur 6、Opacity 0.13），hover 时投影转 ColorObject4 / Opacity 0.4、标题转 ColorObject2；标题 13px Bold、边距 15,12 |
| `MyListItem.cs` | `Controls/MyListItem.xaml(.vb)` | 高 42；背后 RectBack = ColorBrush7 底 + ColorBrush6 描边 + 圆角 6 + 0.92→1 缩放；hover 浮出，选中转主色粗体并显示 2px 勾选条 |
| `MyIconButton.cs` | `Controls/MyIconButton.xaml(.vb)` | `CornerRadius=1000` 圆形热区、Logo 为 Path Data、`LogoScale` 缩放、White/Black/Color/Red 主题 |
| `MyHint.cs` | `Controls/MyHint.xaml(.vb)` | 左侧 3px 竖条（BorderThickness 3,0,0,0）、圆角 3；Blue #D9ECFF/#1172D4/#0F64B8、Red、Yellow 三套配色 |

原项目是 VB.NET，控件还依赖未公开的 `MeloongCore` 动画框架（`AniStart` / `AaColor` / `AaScaleTransform`），整仓库无法直接编译。因此控件逐个翻译为 C#，动画改为等效的 WPF `ColorAnimation` / `DoubleAnimation`（时长沿用原版 100/120/180/200ms），端点颜色、圆角、尺寸、层级完全一致。

## 主题引擎（`Core/Theme.cs`）

逐行移植 `Modules/ModSecret.vb` 的 `ThemeRefresh` / `ThemeRefreshMain`：

- 8 级色阶由 `Hue / Sat / Light` 经 HSL 推导，L 阶梯 25+adj·0.3、45+adj、55+adj、65+adj、80+adj·0.4、91+adj·0.1、95、97（Color1 的 S 取 `sat*0.2`）
- 顶栏三段渐变（`Hue-Delta` / `Hue` / `Hue+Delta`，L = 48/54/48）
- 主界面彩色背景（`Hue±15`、S×0.8、L=91，StartPoint 0.9,0 → EndPoint 0.1,1），关闭 `Colorful` 则用 #F5F5F5
- 窗口不透明度 = `0.4 + Transparent/1000`
- 结果写入 `Application.Resources` 的 `ColorObject1..8 / ColorBrush1..8 / ColorBrushBg0/1`，控件在 `Theme.Changed` 时重新取色

设置页提供 8 套预设（默认蓝 218/96、甜柠青、小草绿、菠萝黄、橡木棕、铁杆粉、神秘紫、活跃橙）与色相 / 饱和度 / 亮度 / 顶栏色相差 / 彩色背景 / 不透明度滑条，改动实时生效并 400ms 防抖存盘。

## 窗口骨架

对应 `FormMain.xaml`：`AllowsTransparency` + 10px 阴影留白 + `BorderForm` 用 `RectangleGeometry RadiusX/Y=6` 裁切、48px 标题栏、最小化 / 关闭两个 28px 圆形图标按钮、8 个 Thumb 自绘缩放热区、`ResizeMode=CanMinimize`。

## 支持的游戏（按群友建议）

启动页顶部一排切换，每个游戏各自记住自己的目录与存档路径：

| 条目 | 安装文件夹 | 存档目录（LocalLow\Basically Games） |
| --- | --- | --- |
| BB+ | Baldi's Basics Plus | Baldi's Basics Plus |
| BB+ 测试版 / Demo | Baldi's Basics Plus Demo、Playtest 等 | Baldi's Basics Plus Demo |
| BBC | Baldi's Basics Classic / Baldi's Basics in Education and Learning | Baldi's Basics Classic |
| BBCR | Baldi's Basics Classic Remastered | Baldi's Basics Classic Remastered |

没检测到就点「选择游戏目录」单独指定，各游戏互不影响；存档备份页会跟着当前条目切换存档目录。

## 下载页

「下载」页把四部作品的版本下载和模组 API 整合在一起，全部点选，不需要手填编号。顶部五个 chip 切作品：**BB+ / BBCR / BBC / 生日版 / 试玩版**，列表和详情跟着换。

- BB+：`当前安装 0.x.y` + 完整旧版本表 **v0.1 → v0.14.5 共 48 个**（按新→旧排列，主要版本加粗）
- BBCR：Steam depot `1712830 / 1712831`，收录 1.0 → 1.1a 六个构建
- BBC（Classic）：官方免费版，**1.0 → 1.4.3 全部在列表里**；1.4.3 / 1.3.2 / 1.2.2 指向官方正式页，更早的指向官方「远古版归档页」`basically-games.itch.io/baldis-basics-classic-archives`
- 试玩版：BB+ 早期试玩（full game demo）、Field Trip: Camping 演示、Challenges 演示，itch.io 上已下架，统一指向 Wayback 网页存档快照
- 生日版（Birthday Bash）：免费，官方 itch.io 直接下
- 左侧版本列表点一下就选中
- 版本号读的是游戏本体：从 `<游戏>_Data\globalgamemanagers` 里的 bundleVersion 取，取不到就显示 Steam appmanifest 的 `build 数字`；exe 的 `1.x` 是 Unity 打包版本，只在详情里注明，不当成游戏版本
- 右侧版本详情：Steam 作品按「下载此版本」复制对应的 `download_depot` 命令（BB+ 走 1275890/1275891，BBCR 走 1712830/1712831），按钮自动变成「打开官方下载页」给免费版用；「打开 Steam 控制台」一键开 `steam://open/console`
- 模组 API 三选一：BepInEx 5（x64）/ BepInEx 6（BleedingEdge）/ 不装；「版本 + 模组一起下载」会同时复制命令、打开控制台并打开 API 官方下载页（只有 BB+ 显示这张卡）
- 本地版本照旧红提示「当前是本地版本，无法降级 / 升级，请用 Steam 版本 xxx。」

Manifest 数据为用户提供的 BB+ Windows ManifestID 全表（v0.1 ~ v0.14.5，共 48 条，如 0.14.5 = 6761812723407193713、0.7 = 777806547567658135）；不是 Steam 安装时整页按本地版处理，直接提示「当前是本地版本，无法降级 / 升级，请用 Steam 版本 BB+。」

## 游玩记录（`Core/PlayRecords.cs` + `Pages/PageRecords`）

按群里说的「近 30 次游戏记录、单独开一个文件夹、像 rbx 一样 F9」做的：

- **自动**：每次点「启动」开一条记录，游戏进程退出就把时长结算好，一条一个 json 落在 `%APPDATA%\BBPlusLauncher\records\`（文件名就是开始时间，例如 `20261213_235012.json`）。同时记下游戏版本、exe 路径。
- **半自动**：楼层时间走 `records\_floors.json` 协议（`{"floors":[{"name":"F1","seconds":492}]}`），游戏内插件写这个文件，退出时自动并进记录。
- **手动**：种子、模式（探索 / 街机 / 无尽）、难度、死亡次数、商店用时、露营用时、物品与备注都在记录页右边补填，改完点保存。
- 记录页左侧是最近 30 次列表，右侧是这一局的表单；顶部有总览（局数 / 累计时长 / 最近一次）、打开记录文件夹、导出 CSV、导出 Markdown。
- **F9 面板**：启动器注册了全局热键 F9，游戏里也能按出来，显示最近 8 条记录和本局已玩时长，再按一次关掉。
- 游戏里的种子、死亡、商店用时这些不会自己冒出来——BB+ 没开放接口，要全自动得写 BepInEx 插件 hook 游戏内部逻辑（`_floors.json` 这套就是给插件留的位置）。

## 模组报错检测（`Core/ModLogWatcher.cs` + `Controls/ErrorPopup`）

- 启动器一开就盯着 `BepInEx\LogOutput.log`（2 秒一轮，只读增量，日志被重置会自动从头来），发现 `[Error : ...]`、`[Fatal : ...]` 和裸的 `XXXException: ...` 行就抓出来。
- 每条错误会拼出三样东西：来源（日志里的 `Unity Log` 或模组 GUID）、**疑似是哪个模组**（拿 plugins 里所有 dll 名回查日志和堆栈）、**可能原因**（按异常类型给结论：NullReference 多半是版本不匹配、MissingMethod / TypeLoad 是游戏更新改接口、FileNotFound 是漏前置、Harmony patch 失败是两个模组抢方法……）。
- 抓到就弹窗（红标题，一条一卡），按钮：**导出错误报告 / 打开日志 / 知道了**。同样的错误 10 分钟内只弹一次；启动时读到的历史错误只收着不弹，避免一开就炸一屏。
- 模组页有「报错检测」卡：状态、最近 5 条错误、导出报告、打开日志、重新监控、开/关弹窗（开关存进 config 的 `WatchModErrors`）。
- 报告写到 `%APPDATA%\BBPlusLauncher\reports\模组错误报告_时间.txt`：启动器与游戏版本、BepInEx 状态、已装插件清单、每条错误的原文与结论、日志末尾 200 行。

## 香蕉网（GameBanana）模组爬虫 `tools/banana_mods.py`

纯标准库，直接打 GameBanana 官方 `apiv11`，不需要申请 Key。BB+ 游戏 ID `26199`，BBC / BBCR 都是 `6476`。

```bash
python banana_mods.py list bbplus            # 列表：名字 / 版本 / 作者 / 下载量 / 图片
python banana_mods.py detail 741206          # 详情：封面向量、版本、前置模组、文件与下载链接
python banana_mods.py download 741206        # 下文件到 tools/mods/downloads/
python banana_mods.py serve --port 8791      # 起本地接口给启动器用
python banana_mods.py selftest               # 自检
```

拿到的字段：`name / version / authors / likes / views / category`、封面图（`_aPreviewMedia` 原图 + 220/530 缩略，自动落盘到 `mods/images/`）、`_aFiles[]._sVersion / _nFilesize / _sDownloadUrl`、历史版本 `_aArchivedFiles`、**前置模组** `_aRequirements`（名字 + 模组链接）。

启动器里已经接好（`Core/ModBrowser.cs` + `Pages/PageMods`）：脚本以嵌入资源打进 exe，第一次点「模组」页时自动释放到 `%APPDATA%\BBPlusLauncher\tools\banana_mods.py` 并拉起本地接口，退出时自动关掉。界面不显示任何命令行——列表是封面墙，点封面进详情，前置模组是一个一个按钮（点了直接跳到那个前置），文件后面就是「下载」，下完显示落地路径。

需要本机装 **Python 3**（安装时勾 Add to PATH）。没有就提示一句，其他功能照常用。

给界面用的本地接口（都已实测通）：

- `GET /api/mods?game=bbplus&page=1&sort=new` → 列表（15–20 条/页，带图片本地路径）
- `GET /api/mod/<modId>` → 详情（图、版本、前置、文件列表、总文件大小）
- `GET /api/download/<modId>[?file=<fileId>]` → 直接吐文件，断点续传
- `GET /img/<文件名>` → 本地缓存的封面图

下载走 `curl`（香蕉网 filecache 对 Python 的 TLS 握手指纹会卡死握手，标准库基本连不上），断了就用 `-C -` 续传，最多 8 次；服务器不支持 Range（退出码 33）时清空整包重下。实测 6.2MB 的 `storepackchalkupdate.zip` 能完整落地（字节数与 API 的 `_nFilesize` 一致，zip 内 59 个条目）。

## 功能

- 自动检测 Steam 库（解析 `libraryfolders.vdf`）或手动选目录
- Unity 参数启动：全屏 / 窗口 / 无边框 + 4 档分辨率 + 附加参数
- 存档 zip 备份 / 还原 / 删除（`%USERPROFILE%\AppData\LocalLow\Basically Games\Baldi's Basics Plus`）
- BepInEx 模组状态检测与 plugins 目录快捷入口
- 启动日志、配置目录入口

## 编译

```bash
dotnet build
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:EnableWindowsTargeting=true -o publish
```

## 目录

```
Controls/   MyButton / MyCard / MyListItem / MyIconButton / MyHint（移植自 PCL）/ RecordPanel（F9 面板）
Core/       Theme（主题引擎）/ Config / GameService / Logger
Pages/      PageLaunch / PageDownload / PageSaves / PageRecords / PageMods / PageSetup / PageAbout
tools/      banana_mods.py（GameBanana 模组爬虫 / 本地接口）
BBRecordPlugin/  配套 BepInEx 记录插件源码（构建时打进 exe，检测到 BepInEx 就自动装进 BepInEx\plugins）
Styles.xaml 色板与页面级样式
```

## 署名与声明

- 控件源码与主题算法来自 [Plain Craft Launcher](https://github.com/Meloong-Git/PCL)（作者：龙腾猫跃），遵循其分发许可与合理使用指南：关于页首位署名、不使用 PCL 名称、不暗示官方、主色相保持蓝色。
- 本项目与 PCL、龙腾猫跃、Basically Games 均无隶属关系；不含 Minecraft 相关功能。
- Baldi's Basics Plus 及其素材版权归 Basically Games 所有。
