# 触控板手势控制台

让 MacBook 触控板在 Windows（含 WinToGo）上获得 macOS 风格手势 —— **四指左右滑切换虚拟桌面**。

---

## 一分钟上手

> 首次使用需先准备驱动与程序（仓库不含第三方驱动和编译产物）：
> 双击 `fetch-driver.bat` 下载驱动 → 编译或下载 `TrackpadGUI.exe` → 再运行 `Install.bat`

```
双击 fetch-driver.bat  →  准备 TrackpadGUI.exe  →  双击 Install.bat
→  重启电脑  →  双击桌面「触控板手势控制台」  →  点「应用 macOS 手势」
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
| `TrackpadGUI/` | WPF 控制台源码（.NET 10，编译后约 59MB 单文件）|
| `install.ps1` / `rollback.ps1` | 脚本版（PowerShell，供进阶用户）|
| `probe/` | 6 个诊断探针（技术验证用）|
| `THIRD_PARTY_LICENSES.md` | 第三方组件与授权说明 |

### 编译控制台

仓库不含编译产物，需自行编译（需 [.NET 10 SDK](https://dotnet.microsoft.com/download)）：

```powershell
cd TrackpadGUI
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

产物位于 `TrackpadGUI/publish/TrackpadGUI.exe`。

### 仓库不包含什么

| 不含 | 原因 |
|---|---|
| `driver_pkg/`（第三方驱动） | 版权属上游项目（MIT/GPLv2），由 `fetch-driver.bat` 下载 |
| `TrackpadGUI/publish/`（59MB exe） | 编译产物，可重新生成；成品见 Release 页面 |
| `backup/`（Apple 官方驱动备份） | Apple 版权文件，且含本机指纹 |

---

## 控制台功能

- **三个快捷预设** —— macOS 手势 / Windows 默认 / 极简防误触
- **多指手势** —— 三指、四指滑动模式
- **指针与滚动** —— 指针速度（1–20）、自然滚动开关、防误触强度
- **轻点与区域** —— 轻点点击、双指右键、轻点拖动、右下角右键区
- **双指功能** —— 滚动、缩放、边缘手势、鼠标共存
- **状态检测** —— 顶部徽章实时显示驱动状态（就绪 / 需重启 / 未安装）
- **配置导出** —— 一键导出当前配置到 txt
- **深浅色自适应** —— 跟随系统主题

所有配置写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad`，**即时生效**。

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

### 装完控制台显示「⚠ 需要重启」

正常。Windows 的精确式触控板设置项要重启后才生成。重启后徽章会变成「● 精确式触控板已就绪」。

### 触控板有死区 / 坐标偏移

官方 README 明确标注 2016 款 SPI 驱动为 work-in-progress，可能存在此问题。处理顺序：

1. 控制台里把「防误触」调低
2. 调「指针速度」到 12–14
3. 仍不行 → 运行 `rollback.bat` 回滚到官方驱动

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
