# v2.9.0 — 液态玻璃界面

让 MacBook 触控板在 Windows 10/11（含 WinToGo）上获得 macOS 风格手势。

---

## 📦 下载

| 文件 | 说明 |
|---|---|
| **TrackpadGUI.exe** | 控制台程序，67 MB 单文件，**自带 .NET 运行时**，双击即用 |

> ⚠️ 首次使用需先运行仓库里的 `fetch-driver.bat` 下载驱动（第三方版权，不随仓库分发）。

---

## ✨ 本版亮点

### 界面重做 —— macOS 风格设置面板

从「20+ 行长解释」压缩到「13 行短句」，**一行一件事**：左边一句大白话，右边一个控件。

5 张分组卡片：滚动与缩放 / 多指手势 / 轻点 / 指针 / 其他

- 滚动方向只留一个「自然滚动」开关，用滑块作参照物说明（关 = 双指下滑，滑块往下走）
- 三指/四指从下拉框改成 **4 段分段器**（无 / 切换应用 / 切换桌面 / 音量）
- 预设从三张大卡改成顶部一个分段器
- **改动自动生效** —— 写注册表后后台重启触控板 HID 节点（450ms 防抖），底部弹轻提示
- 窗口高度自适应内容，小屏靠 9px 细滚动条兜底

### 液态玻璃（Apple WWDC25 "Meet Liquid Glass"）

标题栏分段器可切换 **毛玻璃 | 液态玻璃**，选择会记住。

三层模型实现：
- **Lensing** 透镜折射 —— 圆角矩形 SDF → 解析法线 → smoothstep 衰减 → 双线性采样
- **Highlights** 不对称镜面高光 + 边缘内发光 + 135° 斜向光泽
- **Adaptive** 自适应 —— 几乎无奶白罩层，改为提饱和度

> 技术细节：WPF `ShaderEffect` 在透明分层窗口里会把整窗内容卷进输入纹理，导致整屏重影（实测复现）。
> 最终方案是 **CPU 逐像素烘焙折射**，拖动窗口时 70ms 节流。

### 修复

| 问题 | 原因 | 修复 |
|---|---|---|
| 窗口四角是方的 | WPF `Border` 只画自己的背景成圆角，**不裁剪 Child** | 新增 `RoundedBorder`，在 `ArrangeOverride` 里生成 `RectangleGeometry` 当 Clip |
| 浅色主题文字发灰 | 次要文字 60% 不透明度太低 | 提到 78%，行标签加 Medium 字重，分段器轨道加深 |
| 误报「需要重启电脑」 | 查 HKLM 设置键，本机该键不存在但触控板正常 | 改判 HKCU `PrecisionTouchPad` 键是否存在 |
| 整屏出现自己界面的重影 | 残留旧窗口被拍进桌面快照 | 启动前 `KillOtherInstances()` |

---

## 🖐️ 装完你就有

| 手势 | 效果 |
|---|---|
| **四指左右滑** | **切换虚拟桌面**（核心功能）|
| 四指上滑 / 下滑 | 显示桌面 |
| 三指上滑 | 任务视图 |
| 三指下滑 | 显示桌面 |
| 三指左右滑 | 切换窗口（Alt+Tab）|
| 双指滚动 | 自然滚动 |
| 双指捏合 | 缩放 |
| 双指轻点 | 鼠标右键 |

---

## 🚀 安装步骤

```
1. 下载 TrackpadGUI.exe
2. 克隆或下载本仓库，运行 fetch-driver.bat（下载驱动，需联网）
3. 把 TrackpadGUI.exe 放到 TrackpadGUI\publish\ 目录
4. 双击 Install.bat → 重启电脑
5. 双击桌面「触控板手势控制台」→ 点「macOS」预设
```

> 也可以跳过第 3 步：直接运行 `install.ps1`（管理员 PowerShell），它会自动找 exe。

---

## ⚙️ 系统要求

| 项 | 要求 |
|---|---|
| 硬件 | MacBook **内置 SPI 触控板**（2016 款及以后，硬件 ID 含 `SPI\VID_05AC&PID_*&MI_02`）|
| 系统 | Windows 10 / 11（含 WinToGo、外置盘安装）|
| 已在测 | MacBookPro14,3（2016 MBP 15"）+ Windows 10 19045 + 外置 NVMe |
| 不适用 | 2015 款及更早（USB 触控板）、非 Apple 触控板 |

安装脚本会**自动枚举**你的 SPI 触控板，不写死任何机器专属 ID。

---

## ⚠️ 已知限制

- **Win10 三指/四指只能整体选模式**，不能像 Win11 那样每个方向单独指定动作 —— 这是系统限制。
  想要「四指切桌面 + 三指切窗口」，选 **四指=切换桌面、三指=切换应用** 即可（默认配置）。
- 桌面快照只在启动时拍一次，之后桌面变化不会刷新（低频模糊背景，肉眼基本看不出）。
- 鼠标滚轮方向需管理员权限（非管理员时开关自动弹回并提示）。
- 2016 款 SPI 驱动在上游标注为 work-in-progress，可能有死区 / 坐标偏移。
  处理顺序：调低「防误触」→ 调「指针速度」到 12–14 → 仍不行运行 `rollback.bat`。

---

## 🔧 卸载

| 需求 | 操作 |
|---|---|
| 只删控制台 | `Uninstall.bat` |
| 回滚驱动到 Boot Camp | `rollback.bat` |
| 完全清理 | 先 `Uninstall.bat` 再 `rollback.bat` |

---

## 📄 许可

本项目自有代码：**MIT License**

驱动来自 [imbushuo/mac-precision-touchpad](https://github.com/imbushuo/mac-precision-touchpad)
Release 2105-3979（WHQL 签名），SPI 部分 MIT / USB 部分 GPL-2.0。
详见 [`THIRD_PARTY_LICENSES.md`](https://github.com/ultrahc/macbook-trackpad-windows/blob/main/THIRD_PARTY_LICENSES.md)。
