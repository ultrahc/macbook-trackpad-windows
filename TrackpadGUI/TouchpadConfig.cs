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
///     ScrollDirection         : 0=向下滚动(自然) 1=反向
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

    /// <summary>0 = 自然滚动（手指往下推，内容往下走，macOS 默认）</summary>
    public static int ScrollDirection
    {
        get => GetInt("ScrollDirection", 0);
        set => SetInt("ScrollDirection", value != 0 ? 1 : 0);
    }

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

    /// <summary>macOS 风格：四指切桌面、三指任务视图、自然滚动</summary>
    public static void ApplyMacPreset()
    {
        // 四指 = 切换桌面（用户核心诉求）
        FourFinger = SlideMode.SwitchDesktopAndDesktop;
        // 三指 = 切换应用 + 显示桌面（macOS Mission Control 近似）
        ThreeFinger = SlideMode.SwitchAppAndDesktop;

        ScrollDirection = 0;          // 自然滚动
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
    }

    /// <summary>Windows 默认</summary>
    public static void ApplyWindowsPreset()
    {
        FourFinger = SlideMode.SwitchDesktopAndDesktop;
        ThreeFinger = SlideMode.SwitchAppAndDesktop;
        ScrollDirection = 1;          // Windows 默认反向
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

    /// <summary>导出当前配置为文本</summary>
    public static string ExportToText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== 触控板配置 ===");
        sb.AppendLine($"三指滑动      : {ThreeFinger}");
        sb.AppendLine($"四指滑动      : {FourFinger}");
        sb.AppendLine($"指针速度      : {CursorSpeed}");
        sb.AppendLine($"滚动方向      : {(ScrollDirection == 0 ? "自然滚动(macOS)" : "反向(Windows)")}");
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
