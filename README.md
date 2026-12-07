# 触控板手势控制台

让 MacBook 触控板在 Windows（含 WinToGo）上获得 macOS 风格手势 —— **四指左右滑切换虚拟桌面**。

[![Release](https://img.shields.io/github/v/release/ultrahc/macbook-trackpad-windows?style=flat-square&label=Release)](https://github.com/ultrahc/macbook-trackpad-windows/releases/latest)
[![License](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-0078D6?style=flat-square)]()
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square)]()

---

## 📦 下载

**[⬇️ 下载最新版 TrackpadGUI.exe（v2.9.0，67 MB）](https://github.com/ultrahc/macbook-trackpad-windows/releases/latest)**

单文件，自带 .NET 运行时，**无需安装任何依赖**，双击即用。

| 版本 | 日期 | 说明 |
|---|---|---|
| [v2.9.0](https://github.com/ultrahc/macbook-trackpad-windows/releases/tag/v2.9.0) | 2026-12-08 | 液态玻璃界面 + macOS 风格设置面板 |

---

## 一分钟上手

> 首次使用需先准备驱动（第三方版权，不随仓库分发）：
> 双击 `fetch-driver.bat` 下载驱动 → 再运行 `Install.bat`

```
1. 下载 TrackpadGUI.exe（上方链接）→ 放到 TrackpadGUI\publish\ 目录
2. 双击 fetch-driver.bat            → 下载驱动（需联网）
3. 双击 Install.bat                 → 装驱动 + 控制台 + 快捷方式
4. 重启电脑
5. 双击桌面「触控板手势控制台」     → 点「macOS」预设
```

装完你就有：

| 手势 | 效果 |
|---|---|
| 四指左右滑 | **切换虚拟桌面**（核心需求）|
| 四指上滑 / 下滑 | 显示桌面 |
| 三指上滑 | 任务视图（所有窗口总览）|
| 三指下滑 | 显示桌面 |
| 三指左右滑 | 切换窗口（Alt+Tab）|
| 双指滚动 | 自然滚动（手指往下推，内容往下走）|
| 双指捏合 | 缩放 |
| 双指轻点 | 鼠标右键 |

---

## 交付文件

| 文件 | 说明 |
|---|---|
| `fetch-driver.bat` | **第一步**：从官方 Release 下载驱动（需联网） |
| `Install.bat` | **一键安装**（驱动 + 控制台 + 快捷方式 + 自启）|
| `Uninstall.bat` | 卸载控制台（保留驱动）|
| `rollback.bat` | **驱动回滚**到 Boot Camp 官方驱动 |
| `TrackpadGUI/` | WPF 控制台源码（.NET 10）|
| `install.ps1` / `rollback.ps1` | 脚本版（PowerShell，供进阶用户）|
| `probe/` | 6 个诊断探针（技术验证用）|
| `tools/` | 截图验证工具（开发用）|
| `THIRD_PARTY_LICENSES.md` | 第三方组件与授权说明 |
| `RELEASE_NOTES_v2.9.0.md` | v2.9.0 发布说明 |

### 编译控制台

不想用 Release 成品，可自行编译（需 [.NET 10 SDK](https://dotnet.microsoft.com/download)）：

```powershell
cd TrackpadGUI
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none
```

产物位于 `TrackpadGUI/publish_release/TrackpadGUI.exe`（约 67MB）。

> ⚠️ **必须带 `-p:EnableCompressionInSingleFile=true`**，否则单文件会膨胀到 148MB。
> 不能用 `PublishTrimmed` —— WinForms 依赖反射，裁剪会报 `NETSDK1175`。

### 仓库不包含什么

| 不含 | 原因 |
|---|---|
| `driver_pkg/`（第三方驱动） | 版权属上游项目（MIT/GPLv2），由 `fetch-driver.bat` 下载 |
| `TrackpadGUI/publish*/`（67MB exe） | 编译产物，可重新生成；成品见 [Release](https://github.com/ultrahc/macbook-trackpad-windows/releases/latest) |
| `backup/`（Apple 官方驱动备份） | Apple 版权文件，且含本机指纹 |

---

## 控制台功能

**macOS 风格设置面板** —— 一行一件事，左边一句大白话，右边一个控件。

- **视效切换** —— 标题栏分段器切换 **毛玻璃 | 液态玻璃**（Apple WWDC25 Liquid Glass 三层模型）
- **快捷预设** —— macOS 手势 / Windows 默认 / 极简防误触
- **滚动与缩放** —— 自然滚动开关、双指滚动、缩放
- **多指手势** —— 三指 / 四指各 4 段分段器（无 / 切换应用 / 切换桌面 / 音量）
- **轻点** —— 轻点点击、双指右键、轻点拖动、右下角右键区
- **指针** —— 指针速度（1–20）、防误触强度
- **改动自动生效** —— 写注册表后后台重启触控板 HID 节点（450ms 防抖），底部弹轻提示
- **窗口高度自适应** —— 内容多少窗口就多高，小屏靠细滚动条兜底
- **深浅色自适应** —— 跟随系统主题

所有配置写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad`。

---

## 重要：关于 Win10 的系统限制

Win10 19045 的三指/四指手势**只能整体选择模式**，不能像 Win11 那样给每个方向单独指定动作。这是系统层面的限制，不是本工具的限制。

Win10 可选的四指模式：

| 模式 | 左右滑 | 上下滑 |
|---|---|---|
| 切换桌面 + 显示桌面 | 切换虚拟桌面 | 显示桌面 |
| 切换应用 + 显示桌面 | 切换窗口 | 显示桌面 |
| 音频和音量 | 音量调节 | 播放控制 |
| 无 | 关闭 | 关闭 |

想要「四指切桌面 + 三指切窗口」这种 macOS 组合，选 **四指=切换桌面、三指=切换应用** 即可，本工具默认就是这样配的。

---

## 故障排查

### 装完还没手势效果

装完**必须重启电脑** —— Windows 的精确式触控板设置项要重启后才生成。
重启后打开控制台，点顶部「macOS」预设即可。

> v2.9 已修掉旧版「误报需要重启」的 bug（原来查 HKLM 设置键，
> 本机该键不存在但触控板完全正常）。现在改判 HKCU `PrecisionTouchPad` 键是否存在。

### 触控板有死区 / 坐标偏移

官方 README 明确标注 2016 款 SPI 驱动为 work-in-progress，可能存在此问题。处理顺序：

1. 控制台里把「防误触」调低
2. 调「指针速度」到 12–14
3. 仍不行 → 运行 `rollback.bat` 回滚到官方驱动

### 鼠标滚轮方向开关弹回

该设置需要管理员权限。非管理员运行时开关会自动弹回并提示 —— 以管理员身份运行控制台即可。

### 卸载驱动后触控板失灵

外接鼠标仍可用。用 `rollback.bat`，或系统还原点「Before mac-precision-touchpad install」。

### 快捷键切换桌面（不依赖触控板）

`Ctrl + Win + ←/→` 切换虚拟桌面，`Ctrl + Win + D` 新建桌面。

---

## 技术背景（为什么必须装驱动）

### 适用范围

| 项 | 要求 |
|---|---|
| 硬件 | MacBook **内置 SPI 触控板**（2016 款及以后，硬件 ID 含 `SPI\VID_05AC&PID_*&MI_02`） |
| 系统 | Windows 10 / 11（含 WinToGo、外置盘安装） |
| 已在测 | MacBookPro14,3（2016 MBP 15"）+ Windows 10 19045 + 外置 NVMe |
| 不适用 | 2015 款及更早（USB 触控板）、非 Apple 触控板 |

安装脚本会自动枚举你的 SPI 触控板，**不写死任何机器专属 ID**，其他机型可直接尝试。

### 本机实测情况

- MacBookPro14,3 + Windows 10 19045，系统装在外置 NVMe（WinToGo）
- 触控板 = `Apple SPI Trackpad`，Boot Camp 驱动 6.1.6700.0
- **原始状态**：`Settings\HID\PrecisionTouchPad` 注册表键不存在 → 系统不认它是精确式触控板 → Win10 设置里**根本没有「触摸板」手势页** → 原生多指手势彻底不可用

因此 GlideShell（要 Win11 + PTP）、GestureSign V2（要 Win11）、ThreeFingerDragOnWindows（要 PTP）全部无法使用。

**免驱方案已实测否决**：尝试从 `MI_02&COL02`（1024 字节 vendor collection）直接读多指原始数据，结果：
- ReadFile 162 次全部 IO pending 超时，0 报文
- Feature/Input report 扫 0x00–0x20 全空
- 握手 `SET_FEATURE reportId=2, payload=[BusLocation=2, Status=1]` 在用户态返回 `err=1`

该握手走驱动内部 IOCTL 路径，用户态 API 无法穿透。**必须装内核驱动。**

装完后实测验证：

```
COL01: UsagePage=0x000D (Digitizers)  Usage=0x0005 (Touch Pad)
       IN Report 30 字节, InputCaps = Button:11 Value:17
设备名: HID-compliant mouse → 符合 HID 标准的触摸板
```

`0x0D/0x05` 是 Windows 识别精确式触控板的唯一标志。

### 驱动来源

[imbushuo/mac-precision-touchpad](https://github.com/imbushuo/mac-precision-touchpad) Release 2105-3979
- 签名：Microsoft Windows Hardware Compatibility Publisher（WHQL，Status=Valid）→ 无需开启测试模式
- SPI 驱动 MIT 协议 / USB 驱动 GPLv2
- 下载量 45.8 万

---

## 卸载

| 需求 | 命令 |
|---|---|
| 只删控制台 | `Uninstall.bat` |
| 回滚驱动到 Boot Camp | `rollback.bat` |
| 完全清理 | 先 `Uninstall.bat` 再 `rollback.bat` |

---

## 踩坑记录

- **PowerShell 5.1 读 UTF-8 无 BOM 的 `.ps1` 会按 GBK 解析**，中文乱码导致语法错误 → `.ps1` 必须存 UTF-8 with BOM；`.bat` 反而不能有 BOM（配合 `chcp 65001`）
- `SP_DEVICE_INTERFACE_DETAIL_DATA_W` 的 DevicePath 字段**偏移恒为 4**，与 `cbSize`（x64=8）无关
- OVERLAPPED ReadFile 必须 `CreateEvent` + `WaitForSingleObject` + `GetOverlappedResult` 三步齐全
- Win10 键名是 `ThreeFingerSlideEnabled`（组合枚举），Win11 才有 `ThreeFingerSwipeUp/Down/Left/Right` 分方向键 —— 别照 Win11 教程改
