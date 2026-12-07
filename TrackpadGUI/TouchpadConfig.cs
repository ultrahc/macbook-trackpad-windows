using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.Versioning;

namespace TrackpadGUI;

/// <summary>
/// 触控板配置读写层。
///
/// Win10 19045 的真实注册表结构（实测 + 官方文档交叉验证）：
///   HKCU\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad
///     ThreeFingerSlideEnabled : 0=无 1=切换应用+显示桌面 2=切换桌面+显示桌面 3=音频音量
///     FourFingerSlideEnabled  : 同上
///     CursorSpeed             : 1-20
///     ScrollDirection         : 0=向上滚动(Windows传统) 1=向下滚动(macOS自然)
///     TapsEnabled             : 0/1
///     TwoFingerTapEnabled     : 0/1
///     TapAndDrag              : 0/1
///     ZoomEnabled             : 0/1
///     PanEnabled              : 0/1
///     LeaveOnWithMouse        : 0/1
///     RightClickZoneEnabled   : 0/1
///     AAPThreshold            : 0=关 1=低 2=中 3=高  (防误触)
///     EnableEdgy              : 0/1 (边缘手势)
///
/// ⚠️ ScrollDirection 语义已实测确认（2026-12-07）：
///   值 0 → 双指下滑，内容【往上】走 = Windows 传统（滚动条方向）
///   值 1 → 双指下滑，滑块【往下】走 = 拖动滑块（用户需求）
///   注意 Win10 设置页的选项文字是「向下滚动」/「向上滚动」，
///   指的是【内容】移动方向，不是手指方向 —— 极易误读。
///
/// ⚠️ 鼠标滚轮方向是【完全独立的另一套机制】，不在本键下：
///   HKLM\SYSTEM\CurrentControlSet\Enum\HID\<设备>\Device Parameters
///     FlipFlopWheel   : 0=滚轮向下滚页面向下(Windows默认) 1=页面向下(macOS自然)
///     FlipFlopHScroll : 水平方向同理
///   需要管理员权限，且改后需重启设备或重新插拔鼠标才生效。
///
/// 注意：Win11 才有 ThreeFingerSwipeUp/Down/Left/Right 分方向独立键，
/// Win10 19045 只能整体选择模式，这是系统限制不是本工具的限制。
/// </summary>
[SupportedOSPlatform("windows")]
public static class TouchpadConfig
{
    public const string UserKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";

    public const string SettingsKeyPath =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Settings\HID\PrecisionTouchPad";

    // ---- 双指滚动方向（触控板） ----
    /// <summary>
    /// ⚠️ 语义经用户实测 + 官方文档双向确认（2026-12-08 修正）：
    ///
    ///   0 = "Down motion scrolls up"（Windows 默认）
    ///       双指下滑 → 页面上滚 → 右侧滑块【往上】走
    ///   1 = "Down motion scrolls down"
    ///       双指下滑 → 页面下滚 → 右侧滑块【往下】走
    ///
    /// 用户要的「拖动滑块」= 手指下滑滑块跟着下滑 = 值 1。
    /// 注意与 macOS「自然滚动」的心智模型不同：
    ///   macOS 自然滚动 = 内容跟手（手指下滑，内容往下走，滑块往上）
    ///   本工具把「拖动滑块」作为默认，macOS 自然滚动作为可切换项。
    /// </summary>
    public enum ScrollMode
    {
        /// <summary>双指下滑 → 滑块往上（Windows 出厂默认，macOS 自然滚动手感）</summary>
        ScrollUpOnSwipeDown = 0,

        /// <summary>双指下滑 → 滑块往下（用户需求：拖动滑块）</summary>
        ScrollDownOnSwipeDown = 1
    }

    // ---- 三指/四指滑动模式枚举 ----
    public enum SlideMode
    {
        None = 0,               // 无
        SwitchAppAndDesktop = 1, // 切换应用 + 显示桌面
        SwitchDesktopAndDesktop = 2, // 切换桌面 + 显示桌面
        AudioAndVolume = 3      // 音频和音量
    }

    // ---- 灵敏度 ----
    public enum AapLevel
    {
        Off = 0,
        Low = 1,
        Medium = 2,
        High = 3
    }

    // ---- 读取 ----
    public static int GetInt(string name, int fallback)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(UserKeyPath, writable: false);
            if (k == null) return fallback;
            var v = k.GetValue(name);
            if (v == null) return fallback;
            return Convert.ToInt32(v);
        }
        catch
        {
            return fallback;
        }
    }

    // ---- 写入 ----
    public static bool SetInt(string name, int value)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(UserKeyPath, writable: true);
            if (k == null) return false;
            k.SetValue(name, value, RegistryValueKind.DWord);
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SetInt({name}) failed: {ex.Message}");
            return false;
        }
    }

    // ---- 便捷属性 ----
    public static SlideMode ThreeFinger
    {
        get => (SlideMode)GetInt("ThreeFingerSlideEnabled", 1);
        set => SetInt("ThreeFingerSlideEnabled", (int)value);
    }

    public static SlideMode FourFinger
    {
        get => (SlideMode)GetInt("FourFingerSlideEnabled", 2);
        set => SetInt("FourFingerSlideEnabled", (int)value);
    }

    public static int CursorSpeed
    {
        get => GetInt("CursorSpeed", 10);
        set => SetInt("CursorSpeed", Math.Clamp(value, 1, 20));
    }

    /// <summary>
    /// 触控板双指滚动方向。
    /// 已实测确认：0 = Windows 传统（双指下滑 → 内容往上走），1 = macOS 自然（内容跟手）
    /// </summary>
    public static ScrollMode TouchpadScroll
    {
        get => (ScrollMode)GetInt("ScrollDirection", 0);
        set => SetInt("ScrollDirection", (int)value);
    }

    /// <summary>是否已是 macOS 自然滚动</summary>
    /// <summary>是否已启用 macOS 自然滚动（内容跟手 = 双指下滑滑块往上）</summary>
    public static bool IsMacNaturalScroll => TouchpadScroll == ScrollMode.ScrollUpOnSwipeDown;

    public static bool TapsEnabled
    {
        get => GetInt("TapsEnabled", 1) != 0;
        set => SetInt("TapsEnabled", value ? 1 : 0);
    }

    public static bool TwoFingerTapEnabled
    {
        get => GetInt("TwoFingerTapEnabled", 1) != 0;
        set => SetInt("TwoFingerTapEnabled", value ? 1 : 0);
    }

    public static bool TapAndDrag
    {
        get => GetInt("TapAndDrag", 1) != 0;
        set => SetInt("TapAndDrag", value ? 1 : 0);
    }

    public static bool ZoomEnabled
    {
        get => GetInt("ZoomEnabled", 1) != 0;
        set => SetInt("ZoomEnabled", value ? 1 : 0);
    }

    public static bool PanEnabled
    {
        get => GetInt("PanEnabled", 1) != 0;
        set => SetInt("PanEnabled", value ? 1 : 0);
    }

    public static bool LeaveOnWithMouse
    {
        get => GetInt("LeaveOnWithMouse", 1) != 0;
        set => SetInt("LeaveOnWithMouse", value ? 1 : 0);
    }

    public static bool RightClickZoneEnabled
    {
        get => GetInt("RightClickZoneEnabled", 1) != 0;
        set => SetInt("RightClickZoneEnabled", value ? 1 : 0);
    }

    public static AapLevel AapThreshold
    {
        get => (AapLevel)GetInt("AAPThreshold", 2);
        set => SetInt("AAPThreshold", (int)value);
    }

    public static bool EnableEdgy
    {
        get => GetInt("EnableEdgy", 1) != 0;
        set => SetInt("EnableEdgy", value ? 1 : 0);
    }

    // ---- 预设 ----

    /// <summary>
    /// macOS 风格手势：四指切桌面、三指任务视图。
    /// ⚠️ 滚动方向保持 Windows 传统（双指下滑 = 页面向下滚），与鼠标滚轮一致。
    /// macOS 自然滚动保留为 GUI 里的可切换选项，不在预设里强推。
    /// syncMouseWheel=true 时才同步改鼠标滚轮（需管理员权限）。
    /// </summary>
    public static void ApplyMacPreset(bool syncMouseWheel = false)
    {
        // 四指 = 切换桌面（用户核心诉求）
        FourFinger = SlideMode.SwitchDesktopAndDesktop;
        // 三指 = 切换应用 + 显示桌面（macOS Mission Control 近似）
        ThreeFinger = SlideMode.SwitchAppAndDesktop;

        TouchpadScroll = ScrollMode.ScrollDownOnSwipeDown;   // 1 = 拖动滑块（手指下滑滑块跟着下滑）
        TapsEnabled = true;
        TwoFingerTapEnabled = true;
        TapAndDrag = true;
        ZoomEnabled = true;
        PanEnabled = true;
        LeaveOnWithMouse = true;
        RightClickZoneEnabled = true;
        EnableEdgy = true;
        AapThreshold = AapLevel.Medium;
        CursorSpeed = 12;

        if (syncMouseWheel) MouseWheelConfig.SetNatural(true);
    }

    /// <summary>Windows 默认</summary>
    public static void ApplyWindowsPreset(bool syncMouseWheel = false)
    {
        FourFinger = SlideMode.SwitchDesktopAndDesktop;
        ThreeFinger = SlideMode.SwitchAppAndDesktop;
        TouchpadScroll = ScrollMode.ScrollDownOnSwipeDown;   // 1 = 拖动滑块
        TapsEnabled = true;
        TwoFingerTapEnabled = true;
        TapAndDrag = true;
        ZoomEnabled = true;
        PanEnabled = true;
        LeaveOnWithMouse = true;
        RightClickZoneEnabled = true;
        EnableEdgy = true;
        AapThreshold = AapLevel.Medium;
        CursorSpeed = 10;

        if (syncMouseWheel) MouseWheelConfig.SetNatural(false);
    }

    /// <summary>禁用所有多指手势（防误触）</summary>
    public static void ApplyMinimalPreset()
    {
        FourFinger = SlideMode.None;
        ThreeFinger = SlideMode.None;
        ZoomEnabled = false;
        EnableEdgy = false;
        AapThreshold = AapLevel.High;
    }

    // ---- 状态检测 ----

    public class DriverStatus
    {
        public bool DriverInstalled { get; set; }
        public bool IsPrecisionTouchpad { get; set; }
        public string DriverName { get; set; } = "";
        public string DriverVersion { get; set; } = "";
        public string InfName { get; set; } = "";
        public string DeviceName { get; set; } = "";
        public bool NeedsReboot { get; set; }
        public List<string> Notes { get; set; } = new();
    }

    /// <summary>检测驱动与精确式触控板状态</summary>
    public static DriverStatus GetStatus()
    {
        var st = new DriverStatus();

        // 1. 设置键是否存在（精确式触控板真正被系统识别的标志）
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(SettingsKeyPath);
            st.IsPrecisionTouchpad = k != null;
        }
        catch
        {
            st.IsPrecisionTouchpad = false;
        }

        // 2. 查设备
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -Command \"Get-PnpDevice -PresentOnly | " +
                            "Where-Object { $_.FriendlyName -like '*Touchpad*' -or " +
                            "$_.FriendlyName -like '*触摸板*' -or " +
                            "$_.FriendlyName -like '*Precision Touch*' } | " +
                            "Select-Object -ExpandProperty FriendlyName\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                var outp = p.StandardOutput.ReadToEnd();
                p.WaitForExit(8000);
                var lines = outp.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                .Select(l => l.Trim())
                                .Where(l => l.Length > 0)
                                .ToList();
                if (lines.Count > 0)
                {
                    st.DeviceName = string.Join(" / ", lines);
                    st.DriverInstalled = lines.Any(l =>
                        l.Contains("Precision Touchpad", StringComparison.OrdinalIgnoreCase) ||
                        l.Contains("触摸板"));
                }
            }
        }
        catch { /* 忽略 */ }

        // 3. 查 AmtPtp 驱动版本（自动枚举 Apple SPI 触控板，不写死本机 InstanceId）
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -Command \"" +
                            "$id = (Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | " +
                            "Where-Object { $_.InstanceId -like 'SPI\\VID_05AC&PID_*&MI_02*' } | " +
                            "Select-Object -First 1).InstanceId; " +
                            "if ($id) { Get-PnpDeviceProperty -InstanceId $id " +
                            "-KeyName 'DEVPKEY_Device_DriverVersion','DEVPKEY_Device_DriverDesc'," +
                            "'DEVPKEY_Device_DriverInfPath' -ErrorAction SilentlyContinue | " +
                            "ForEach-Object { $_.KeyName + '=' + $_.Data } }\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p != null)
            {
                var outp = p.StandardOutput.ReadToEnd();
                p.WaitForExit(8000);
                foreach (var line in outp.Split('\n'))
                {
                    var t = line.Trim();
                    if (t.StartsWith("DEVPKEY_Device_DriverVersion="))
                        st.DriverVersion = t.Split('=', 2)[1];
                    else if (t.StartsWith("DEVPKEY_Device_DriverDesc="))
                        st.DriverName = t.Split('=', 2)[1];
                    else if (t.StartsWith("DEVPKEY_Device_DriverInfPath="))
                        st.InfName = t.Split('=', 2)[1];
                }
            }
        }
        catch { /* 忽略 */ }

        // 4. 判断是否需要重启
        if (st.DriverInstalled && !st.IsPrecisionTouchpad)
        {
            st.NeedsReboot = true;
            st.Notes.Add("驱动已安装，但系统尚未生成精确式触控板设置项 —— 需要重启电脑。");
        }

        if (!st.DriverInstalled)
        {
            st.Notes.Add("未检测到精确式触控板驱动。请先运行安装程序。");
        }

        return st;
    }

    // ---- 强制引擎重读配置 ----

    /// <summary>
    /// 重启触控板 HID 设备节点，强制 PTP 手势引擎重新读取注册表配置。
    ///
    /// ⚠️ 关键原理：Windows 设置 APP 改 ScrollDirection 等值时，除了写注册表还会
    /// 内部通知 PTP 引擎刷新；本工具是裸写注册表，**没有任何通知机制**，
    /// 所以引擎内存里仍是旧值 —— 必须重启设备节点（或重启电脑）才生效。
    /// 2026-12-07 实测确认：重启 HID 子节点后 ScrollDirection 立即生效。
    ///
    /// 实例 ID 自动探测，不写死本机路径。
    /// </summary>
    public static (bool Success, string Message) RestartTouchpadDevice()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -Command \"" +
                            "$ids = @(Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | " +
                            "Where-Object { $_.InstanceId -like 'HID\\VID_05AC&PID_*&MI_02&COL01*' } | " +
                            "Select-Object -ExpandProperty InstanceId); " +
                            "if ($ids.Count -eq 0) { Write-Output 'NO_DEVICE'; exit 1 }; " +
                            "foreach ($i in $ids) { " +
                            "Disable-PnpDevice -InstanceId $i -Confirm:$false -ErrorAction SilentlyContinue; " +
                            "Start-Sleep -Milliseconds 900; " +
                            "Enable-PnpDevice -InstanceId $i -Confirm:$false -ErrorAction SilentlyContinue }; " +
                            "Start-Sleep -Milliseconds 1500; " +
                            "Write-Output ('OK:' + $ids.Count)\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p == null) return (false, "无法启动 PowerShell。");

            var outp = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(15000);

            if (outp.StartsWith("OK:"))
                return (true, $"已重启触控板设备（{outp[3..]} 个节点），新配置应已生效。\n\n" +
                              "如果仍然没变化，请重启电脑。");

            if (outp.Contains("NO_DEVICE"))
                return (false, "未找到触控板 HID 设备节点。请确认驱动已安装。");

            return (false, "设备重启未确认成功，请重启电脑使配置生效。");
        }
        catch (Exception ex)
        {
            return (false, $"重启失败：{ex.Message}");
        }
    }

    /// <summary>导出当前配置为文本</summary>
    public static string ExportToText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 触控板配置 ===");
        sb.AppendLine($"三指滑动      : {ThreeFinger}");
        sb.AppendLine($"四指滑动      : {FourFinger}");
        sb.AppendLine($"指针速度      : {CursorSpeed}");
        sb.AppendLine($"触控板滚动    : {(IsMacNaturalScroll ? "自然滚动(macOS, 内容跟手)" : "拖动滑块(手指下滑滑块跟着下滑)")}");
        try
        {
            sb.AppendLine($"鼠标滚轮      : {MouseWheelConfig.Describe()}");
        }
        catch { /* 无管理员权限或枚举失败时跳过 */ }
        sb.AppendLine($"轻点          : {TapsEnabled}");
        sb.AppendLine($"双指轻点右键  : {TwoFingerTapEnabled}");
        sb.AppendLine($"轻点并拖动    : {TapAndDrag}");
        sb.AppendLine($"双指缩放      : {ZoomEnabled}");
        sb.AppendLine($"双指滚动      : {PanEnabled}");
        sb.AppendLine($"鼠标连接时保持: {LeaveOnWithMouse}");
        sb.AppendLine($"右下角右键区  : {RightClickZoneEnabled}");
        sb.AppendLine($"防误触        : {AapThreshold}");
        sb.AppendLine($"边缘手势      : {EnableEdgy}");
        return sb.ToString();
    }
}
