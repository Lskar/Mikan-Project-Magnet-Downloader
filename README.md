# 蜜柑磁链助手 (Mikan Magnet Studio)

一个原生 Windows 桌面应用（`.NET 8 WPF`），采用 **Kazumi 风格 Material 3 Expressive 鼠尾草绿无边框界面**，无需打开浏览器即可直连 [蜜柑计划 (Mikan Project)](https://mikanani.me/) 按季度选番、搜索番剧海报、多维条件筛选并批量整理磁力链接，支持收藏追番状态管理与 **PikPak 客户端自动化下载**。

---

## 目录

- [下载与安装](#下载与安装)
- [界面与五大核心页面](#界面与五大核心页面)
- [核心功能特性](#核心功能特性)
- [PikPak 自动云下载与设备下载流程](#pikpak-自动云下载与设备下载流程)
- [配置与数据存储说明](#配置与数据存储说明)
- [项目结构](#项目结构)
- [从源码构建、测试与打包](#从源码构建测试与打包)
- [更新日志 (v2.1.1)](#更新日志-v211)
- [更新日志 (v2.1.0)](#更新日志-v210)
- [更新日志 (v2.0.0)](#更新日志-v200)

---

## 下载与安装

前往本仓库的 [Releases 页面](https://github.com/Lskar/Mikan-Project-Magnet-Downloader/releases) 下载对应版本：

1. **标准安装版（推荐）**：`MikanMagnetStudio-Setup-2.1.1.exe`
   - 基于 Inno Setup 6 构建的 Windows x64 安装包（自包含 `.NET 8` 运行时），无需额外安装任何运行环境，双击即可完成安装并生成桌面/开始菜单快捷方式。
2. **绿色便携单文件版**：`MikanMagnetStudio-Portable-2.1.1.exe`
   - 体积轻巧，解压/下载后双击 `蜜柑磁链助手.exe` 即可使用（本机需已安装 `.NET 8 Desktop Runtime x64`）。

> 如网络访问蜜柑主站较慢，可在软件内 **设置 -> 网络与镜像源** 中切换镜像站点（如 `https://mikanime.tv`）或调整代理模式（默认自动跟随系统代理，内置 Clash / Clash Verge / v2rayN 一键预设）。

---

## 界面与五大核心页面

软件采用无边框 `WindowChrome` 集成顶栏与左侧导航栏（`NavigationRail`），搭配 Material 3 展开指示药丸、水波纹点击反馈与平滑转场动画：

1. **推荐（按季度选番）** — *默认启动页*
   - 自动定位当前番剧季度，支持从 `2012` 年至今的年份下拉与 `冬 (1月) / 春 (4月) / 夏 (7月) / 秋 (10月)` 药丸快速切换。
   - 自动合并蜜柑星期排表并按番剧去重展示竖版海报网格，支持关键词实时筛名、悬停卡片上浮、红心一键追番，滚动后右下角提供「回到顶部」悬浮按钮。
   - 当下载队列已有任务时，右上角会显示 `队列 (N)` 快捷入口。
2. **番剧搜索** — *点击左上角浅绿搜索按钮进入*
   - 全宽居中胶囊搜索框，支持 `智能 (网页+RSS)`、`仅网页搜索`、`仅 RSS 搜索` 三种抓取模式。
   - 未输入时展示「最近搜索」历史列表（支持一键回填搜索与清空）；搜索完成后先展示匹配到的番剧海报网格，**点击任意海报**再进入该番剧的磁链筛选与整理页面。
3. **磁链筛选与整理详情页** — *点击任意海报后进入*
   - 顶部栏展示返回来源页按钮、番剧封面、抓取总数、追番开关及状态切换（`在看 / 想看 / 看过 / 搁置 / 抛弃`）、蜜柑原网页直达链接。
   - **左侧工作区**：多维条件筛选面板 + 斑马纹资源列表（支持全选、智能按集去重选、反选、清空、直接加入队列、复制单条磁链、调用本地下载器直接打开、保存 `.torrent` 种子文件、查看发布详情页）。
   - **右侧吸顶双卡片**：磁链整理箱（支持滚动跟随居中吸顶、左右拖拽调宽）+ PikPak 下载队列。
4. **追番** — *左下角心形导航入口*
   - 支持按观看状态分类筛选：`全部`、`在看`、`想看`、`看过`、`搁置`、`抛弃`（兼容旧版收藏数据，默认归为「在看」）。
   - 支持名称关键词过滤、「最近添加 / 按名称」排序切换、网格/列表分段视图切换，以及右上角一键刷新封面。
5. **设置（Bento 卡片工作台）** — *左下角齿轮导航入口*
   - 首页直观呈现追番数与队列任务数统计，通过 Bento 卡片直达：
     - **网络与镜像源**：内联配置主站/镜像地址、系统/自定义/直连代理、请求超时与实时连接测试。
     - **PikPak 自动化**：内联配置 `PikPak.exe` 路径（支持注册表自动检测与自动识别模式重启）、目标云盘文件夹与自动化等待时间。
     - **下载队列与日志**：直接查看 `pikpak-auto.log` 最近日志、打开配置目录或清空队列。
     - **数据备份与恢复**：导出追番、搜索历史与全部设置到 `.json` 备份文件，支持换机/重装后「完整恢复」或「仅合并追番与搜索记录」。
     - **偏好与缓存**：一键切换浅色/深色主题、快速测试连接、清空搜索记录、清理季度缓存。

---

## 核心功能特性

- **零 Emoji 纯矢量图标体系**：全部界面图标采用 `StreamGeometry` 矢量路径（由单元测试自动校验几何解析与零 Emoji 规范），高 DPI 下锐利清晰；支持浅色与深色两套主题（含 Windows 原生标题栏暗色属性与圆角窗口属性）。
- **多维智能解析与筛选**：
  - 分辨率：`2160p`、`1080p`、`720p`、`480p`
  - 封装格式：`MKV`、`MP4`（支持从「内封 / 外挂 / ASS」自动推断 MKV 并标注 `(推)`）
  - 字幕语言：`简中`、`繁中`、`简繁`、`无字/生肉`
  - 字幕类型：`内封`、`内嵌`、`外挂`
  - 视频编码：`HEVC`、`AVC`、`AV1`
  - 片源类型：`BDRip`、`WEB-DL`、`WebRip`、`TVRip`
  - 集数类型：`单集`、`合集`；支持字幕组动态统计展开、包含/排除关键词过滤与 4 种常用一键预设。
- **蜜柑间隔色列表与清晰选中态**：
  - 列表采用蜜柑计划经典的 **浅青 / 纯白斑马纹**（深色模式下为深青灰交替），勾选后切换为 Kazumi 薄荷绿高亮与高对比度浅底徽章，避免条目密集时看花眼。
- **磁链整理箱**：
  - 支持 **纯磁链**、**带集数标题**、**按字幕组整理** 3 种输出格式。
  - 支持「精简磁链 (仅保留 BTIH)」、「附加公共 Tracker (加速寻源)」、一键复制及导出 `.txt` / `.csv` / `.json`。

---

## PikPak 自动云下载与设备下载流程

在列表勾选资源并点击「加入下载」或「将已勾选加入下载器」后，点击右下角 **推送到 PikPak 并自动下载**，程序将自动执行以下步骤（全程通过 Windows UI Automation 与后台消息，不污染系统剪贴板）：

1. 自动唤起或定位本地 PikPak 客户端，点击左侧「云下载」按钮。
2. 如已设置云下载保存文件夹（默认为「全部文件 / 番剧下载」），自动点击「修改」并切换至目标文件夹后确认保存位置。
3. 批量写入队列中勾选的磁力链接，并在设定的确认延迟后自动点击「立即创建」（`PikPakAutoConfirm`）。
4. 等待云盘解析完成（`PikPakCloudWaitSeconds`）后，自动进入目标文件夹识别本次新建的番剧条目，依次触发「下载到设备」（`PikPakAutoDownloadToDevice`）。
5. 轮询本地下载中列表直至全部设备下载完成，若开启 `PikPakCleanupCloudAfterDownload`，自动将本次提交到网盘的临时文件移入 PikPak 回收站（绝不执行永久删除）。

> 若本地 PikPak 启动时未开启无障碍 UI 识别树，软件会提示一键「以自动识别模式重启 PikPak」并无缝接续完成设备下载。

---

## 配置与数据存储说明

程序通过 `ConfigService.ResolveDataDirectory()` 自动选择数据目录（存放 `config.json` 与 `pikpak-auto.log`）：

- **绿色便携目录**（如桌面或任意可写自定义目录）：配置文件直接保存在程序同级目录下，便于随身携带。
- **系统安装目录**（如 `C:\Program Files\蜜柑磁链助手` 等受权限保护路径）：自动重定向至 `%LocalAppData%\MikanMagnetStudio`，确保无需管理员权限即可正常保存追番记录与配置。

---

## 项目结构

```text
├── desktop/                              # .NET 8 WPF 桌面端工程
│   ├── Assets/
│   │   └── app.ico                       # 多尺寸抗锯齿圆角应用图标 (16~256px)
│   ├── Models/
│   │   ├── AppBackupPackage.cs           # 备份导出与跨机恢复数据封装模型
│   │   ├── AppConfig.cs                  # 应用配置与布局/PikPak/追番持久化模型
│   │   ├── BangumiCard.cs                # 番剧海报卡片与 WatchStatus 状态模型
│   │   ├── DownloadTaskItem.cs           # PikPak 下载队列任务模型
│   │   ├── FavoriteBangumi.cs            # 追番持久化条目模型
│   │   └── TorrentItem.cs                # 磁链条目与元数据模型
│   ├── Resources/
│   │   ├── DarkTheme.xaml                # 深色鼠尾草暗绿主题画刷
│   │   ├── Icons.xaml                    # 矢量图标 StreamGeometry 资源库
│   │   ├── LightTheme.xaml               # 浅色 Kazumi 鼠尾草绿 + 蜜柑斑马纹画刷
│   │   └── Themes.xaml                   # M3 药丸按钮、导航栏动效与控件样式
│   ├── Services/
│   │   ├── ConfigService.cs              # 原子化读写配置与数据目录解析
│   │   ├── MikanParser.cs                # 蜜柑搜索/详情/季度/RSS HTML/XML 解析
│   │   ├── MikanService.cs               # HTTP 请求、镜像与代理管理、封面抓取
│   │   ├── PikPakService.cs              # PikPak UIA 自动化与后台下载控制
│   │   └── TorrentMetadataParser.cs      # 字幕组标题元数据解析与磁链拼装
│   ├── MikanMagnetApp.Tests/
│   │   └── Program.cs                    # 元数据解析、配置、UI 数学、图标与零 Emoji 测试
│   ├── App.xaml / App.xaml.cs            # 主题切换、DWM 暗色/圆角、异常保护
│   ├── MainWindow.xaml / .cs             # Kazumi 5 页主界面、自定义 WindowChrome、核心逻辑
│   ├── MainWindow.Settings.cs            # Bento 设置页与内联子面板逻辑
│   ├── SettingsWindow.xaml / .cs         # 保留的独立设置窗口代码
│   └── MikanMagnetApp.csproj
├── installer/
│   └── setup.iss                         # Inno Setup 6 安装包打包脚本
└── README.md
```

---

## 从源码构建、测试与打包

### 环境要求
- Windows 10 / 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php)（仅构建安装向导 `.exe` 时需要）

### 常用命令

```powershell
# 1. 运行单元测试（含元数据解析、配置持久化、矢量图标几何校验与零 Emoji 审计）
dotnet run --project desktop/MikanMagnetApp.Tests/MikanMagnetApp.Tests.csproj

# 2. 发布绿色单文件版到当前目录（需本机安装 .NET 8 Desktop Runtime）
dotnet publish desktop/MikanMagnetApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o .

# 3. 构建自包含发布目录并使用 Inno Setup 6 生成安装包（输出至 release/）
dotnet publish desktop/MikanMagnetApp.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o installer/publish
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" "installer/setup.iss"
```

---

## 更新日志 (v2.1.1)

- **PikPak 后台静默提交与目录校验**：优先通过 UIA `InvokePattern` 打开云下载与提交、`ValuePattern.SetValue` 静默填入磁链，彻底移除运行过程中的前台窗口/焦点抢占；增加目标文件夹切换失败防呆，避免误存至默认目录。
- **云端保存稳定等待与防重复下载**：新增 `WaitForCloudSavesCompleteAsync` 阶段，待全部条目云端保存完成且网格布局连续两轮稳定后再触发设备下载；单集下载改为两阶段精确匹配并拦截集数冲突与跨任务抢占，每次右键前实时重算卡片坐标，杜绝错位与重复下载。
- **下载队列空状态与自动回收修复**：忽略 PikPak「下载中」界面独立数字/加号角标（如 `0`、`1`、`265`、`99+`），修复下载完成后误判 `uncertain` 而不触发回收的问题；补全目标文件夹双击进入校验与 `小时前` 时间戳解析。

---

## 更新日志 (v2.1.0)

- **数据备份与恢复**：新增设置页 Bento 备份卡片与内联子面板，支持一键导出可读 UTF-8 `.json` 备份、完整恢复或仅合并追番/搜索历史、自动保留恢复前快照（`config.pre-restore.bak.json`）、跨电脑自动适配 `PikPak.exe` 路径与窗口坐标，并兼容导入旧版 `config.json`。
- **PikPak 合集下载与队列检测加固**：修复合集展开多集时因界面文本增多或未识别 `暂无下载中的任务` 导致的误删与中止清理问题；合集优先定位外层文件夹一次触发下载，并支持无外层文件夹散落多集时的滚轮翻页遍历；移除盲点蓝色按钮风险，加固下载确认弹窗与目标文件夹导航。
- **UI 细节与交互打磨**：左侧导航栏与悬浮按钮长按改为真圆角胶囊中性灰高亮并在按住期间持续显示；设置页「工作区统计」扩展对齐后两列并加深中性卡片表面层次；设置页反馈横幅支持自动定时淡出隐藏；移除导航与卡片按钮默认虚线焦点框。

---

## 更新日志 (v2.0.0)

- **全新 Kazumi Material 3 Expressive 界面**：采用左侧边栏导航 + 无边框集成顶栏 + 鼠尾草绿配色体系，补充水波纹、药丸展开、卡片上浮与页面平滑转场动效。
- **优化浏览与搜索动线**：默认启动即展示季度选番推荐；点击左上角搜索悬浮按钮进入居中全屏搜索页，搜索后展示居中对齐的番剧海报网格，点击海报再进入磁链筛选与下载页面。
- **追番页面升级**：新增 `在看 / 想看 / 看过 / 搁置 / 抛弃` 状态分类、排序切换与网格/列表双视图。
- **设置面板重构**：升级为 Bento 卡片式个人工作台，网络镜像源、PikPak 自动化与日志预览全部改为内联子页面。
- **视觉细节打磨**：列表恢复蜜柑计划浅青/纯白斑马纹并优化勾选高亮与对勾居中；生成多尺寸抗锯齿圆角应用图标。
