using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace TrackpadGUI;

/// <summary>
/// 鼠标滚轮方向控制（FlipFlopWheel）。
///
/// 与触控板 ScrollDirection 是【完全独立的两套机制】：
///   触控板 → HKCU\...\PrecisionTouchPad\ScrollDirection（HKCU，即时生效）
///   鼠标   → HKLM\SYSTEM\CurrentControlSet\Enum\HID\<dev>\Device Parameters\FlipFlopWheel
///            （HKLM，需管理员权限，改后需重启设备或重新插拔才生效）
///
/// 已实测（2026-12-07）：本机 45 个 HID 设备 FlipFlopWheel 全为 0，
/// 即鼠标滚轮始终是 Windows 默认方向（滚轮向下滚 → 页面向下走）。
///
/// ⚠️ 触控板 COL01 设备节点【也有】FlipFlopWheel，两个机制会叠加。
///    本类默认【跳过】触控板设备节点，避免双重翻转互相抵消。
/// </summary>
[SupportedOSPlatform("windows")]
public static class MouseWheelConfig
{
    private const string EnumRoot = @"SYSTEM\CurrentControlSet\Enum";

    /// <summary>触控板设备节点特征，跳过以避免与 ScrollDirection 叠加</summary>
    private static readonly string[] TouchpadMarkers =
    {
        "VID_05AC&PID_0278",     // Apple SPI 触控板
        "VID_05AC&PID_0265",     // Magic Trackpad 2
        "VID_05AC&PID_0278&MI_02"
    };

    public class Result
    {
        public bool Success { get; set; }
        public int DeviceCount { get; set; }
        public int Changed { get; set; }
        public int Failed { get; set; }
        public bool NeedsAdmin { get; set; }
        public bool NeedsReplug { get; set; }
        public string Message { get; set; } = "";
    }

    public static bool IsAdmin
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    private static bool IsTouchpadNode(string path)
    {
        var up = path.ToUpperInvariant();
        foreach (var m in TouchpadMarkers)
            if (up.Contains(m)) return true;
        return false;
    }

    /// <summary>枚举所有含 Device Parameters 的 HID 设备节点（跳过触控板）</summary>
    private static List<(string Path, string InstanceId)> EnumerateDeviceParams()
    {
        var list = new List<(string, string)>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(EnumRoot, writable: false);
            if (root == null) return list;

            foreach (var busName in root.GetSubKeyNames())
            {
                using var bus = root.OpenSubKey(busName, false);
                if (bus == null) continue;

                foreach (var devName in bus.GetSubKeyNames())
                {
                    using var dev = bus.OpenSubKey(devName, false);
                    if (dev == null) continue;

                    foreach (var instName in dev.GetSubKeyNames())
                    {
                        var full = $@"{EnumRoot}\{busName}\{devName}\{instName}";
                        if (IsTouchpadNode(full)) continue;

                        using var dp = dev.OpenSubKey(instName + @"\Device Parameters", false);
                        if (dp == null) continue;
                        if (dp.GetValue("FlipFlopWheel") == null) continue;

                        list.Add((full + @"\Device Parameters", $@"{busName}\{devName}\{instName}"));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"EnumerateDeviceParams failed: {ex.Message}");
        }
        return list;
    }

    /// <summary>当前是否已是自然滚动（任一设备为 1 即视为开启）</summary>
    public static bool IsNatural()
    {
        var devs = EnumerateDeviceParams();
        if (devs.Count == 0) return false;
        int ones = 0;
        foreach (var (path, _) in devs)
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(path, false);
                if (k?.GetValue("FlipFlopWheel") is int v && v == 1) ones++;
            }
            catch { }
        }
        return ones > devs.Count / 2;
    }

    /// <summary>读取状态摘要</summary>
    public static string Describe()
    {
        var devs = EnumerateDeviceParams();
        if (devs.Count == 0) return "未找到可配置的鼠标设备";
        int ones = 0;
        foreach (var (path, _) in devs)
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(path, false);
                if (k?.GetValue("FlipFlopWheel") is int v && v == 1) ones++;
            }
            catch { }
        }
        var mode = ones > devs.Count / 2 ? "自然滚动(macOS)" : "Windows 默认";
        return $"{mode}  ·  {ones}/{devs.Count} 个设备已反转";
    }

    /// <summary>设置所有鼠标滚轮方向</summary>
    public static Result SetNatural(bool natural)
    {
        var r = new Result();
        var value = natural ? 1 : 0;
        var devs = EnumerateDeviceParams();
        r.DeviceCount = devs.Count;

        if (devs.Count == 0)
        {
            r.Message = "未找到可配置的鼠标设备";
            return r;
        }

        if (!IsAdmin)
        {
            r.NeedsAdmin = true;
            r.Message = "写入鼠标滚轮方向需要管理员权限。请以管理员身份重新运行本程序。";
            return r;
        }

        foreach (var (path, _) in devs)
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(path, writable: true);
                if (k == null) { r.Failed++; continue; }
                k.SetValue("FlipFlopWheel", value, RegistryValueKind.DWord);
                k.SetValue("FlipFlopHScroll", value, RegistryValueKind.DWord);
                r.Changed++;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"set {path} failed: {ex.Message}");
                r.Failed++;
            }
        }

        r.Success = r.Changed > 0;
        r.NeedsReplug = true;
        r.Message = r.Success
            ? $"已写入 {r.Changed}/{r.DeviceCount} 个设备。需重新插拔鼠标或重启电脑后生效。"
            : "写入失败，请确认以管理员身份运行。";
        return r;
    }

    /// <summary>重启鼠标设备节点使其立即生效（免重启电脑）</summary>
    public static Result RestartDevices()
    {
        var r = new Result();
        if (!IsAdmin)
        {
            r.NeedsAdmin = true;
            r.Message = "重启设备需要管理员权限。";
            return r;
        }

        var devs = EnumerateDeviceParams();
        var instanceIds = devs.Select(d => d.InstanceId).Distinct().ToList();
        int ok = 0;

        foreach (var id in instanceIds)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -Command \"Disable-PnpDevice -InstanceId '{id}' " +
                                $"-Confirm:$false -ErrorAction SilentlyContinue; " +
                                $"Start-Sleep -Milliseconds 700; " +
                                $"Enable-PnpDevice -InstanceId '{id}' -Confirm:$false -ErrorAction SilentlyContinue\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var p = Process.Start(psi);
                if (p != null)
                {
                    p.WaitForExit(6000);
                    if (p.ExitCode == 0) ok++;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"restart {id} failed: {ex.Message}");
            }
        }

        r.Success = ok > 0;
        r.DeviceCount = instanceIds.Count;
        r.Changed = ok;
        r.Message = r.Success
            ? $"已重启 {ok}/{instanceIds.Count} 个设备，滚轮方向应已生效。"
            : "设备重启失败，请手动重新插拔鼠标或重启电脑。";
        return r;
    }
}
