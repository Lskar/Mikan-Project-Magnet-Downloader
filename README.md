# 蜜柑磁链助手 (Mikan Magnet Studio)

一个原生 Windows 桌面应用（`.NET 8 WPF`，无需打开浏览器），直接对接 [蜜柑计划 (Mikan Project)](https://mikanani.me/) 检索番剧、抓取真实番剧封面、按多维条件筛选并整理磁力链接。

## 使用方法

- 直接双击根目录下的 **`蜜柑磁链助手.exe`** 启动桌面端软件。
- 如当前网络访问主站较慢，可点击界面右上角 **网络设置**，切换镜像站点（如 `https://mikanime.tv`）或设置代理（默认自动跟随系统代理，支持 Clash / v2rayN 一键填入）。

## 核心功能

- **原生桌面软件（无浏览器 / 无 Emoji，全套阿里矢量图标）**：界面图标全部采用阿里巴巴矢量图标库（iconfont / Ant Design 1024x1024 矢量路径），支持深色/浅色主题与 Windows 原生暗色标题栏切换。
- **番剧封面与剧集抓取**：搜索番剧后直接抓取并展示官方番剧封面卡片；点击任意番剧卡片即可自动展开该季全部字幕组与完整剧集列表。
- **多维条件筛选**：
  - 分辨率：`2160p`、`1080p`、`720p`、`480p`
  - 封装格式：`MKV`、`MP4`（支持从「内封/外挂/ASS」自动推断 MKV）
  - 字幕语言与类型：`简中`、`繁中`、`简繁`、`无字/生肉`；`内封`、`内嵌`、`外挂`
  - 视频编码与片源：`HEVC`、`AVC`、`AV1`；`BDRip`、`WEB-DL`、`WebRip`、`TVRip`
  - 集数类型与字幕组：单集/合集、字幕组多选、包含/排除关键词过滤、一键预设筛选
- **磁链整理箱**：
  - 支持 **纯磁链**（直接复制进 qBittorrent / 迅雷 / 115 / 夸克 / Aria2）、**带集数标题**、**按字幕组整理**
  - 支持「智能按集去重选 (每集1条)」、「精简磁链 (仅保留 BTIH)」、「附加公共 Tracker」
  - 支持一键复制与原生保存为 `.txt` / `.csv` / `.json`，并可直接下载 `.torrent` 种子文件

## 从源码构建与测试

```powershell
# 运行单元测试与矢量图标/零 Emoji 检查
dotnet run --project desktop/MikanMagnetApp.Tests/MikanMagnetApp.Tests.csproj

# 发布单文件桌面可执行程序到当前目录
dotnet publish desktop/MikanMagnetApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o .
```
