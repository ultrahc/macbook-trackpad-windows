# -*- coding: utf-8 -*-
"""
HID 探针：枚举 Apple SPI Trackpad 的所有 HID collection，
dump UsagePage/Usage/报告长度，判断是否存在可读的多指原始数据通道。

纯 ctypes，无需第三方依赖。
"""
import ctypes
from ctypes import wintypes
import sys

hid = ctypes.WinDLL("hid.dll")
setupapi = ctypes.WinDLL("setupapi.dll")
kernel32 = ctypes.WinDLL("kernel32.dll")

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
FILE_FLAG_OVERLAPPED = 0x40000000
DIGCF_PRESENT = 0x2
DIGCF_DEVICEINTERFACE = 0x10

INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value


class GUID(ctypes.Structure):
    _fields_ = [
        ("Data1", wintypes.DWORD),
        ("Data2", wintypes.WORD),
        ("Data3", wintypes.WORD),
        ("Data4", ctypes.c_ubyte * 8),
    ]


class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.DWORD),
        ("InterfaceClassGuid", GUID),
        ("Flags", wintypes.DWORD),
        ("Reserved", ctypes.POINTER(wintypes.ULONG)),
    ]


class SP_DEVINFO_DATA(ctypes.Structure):
    _fields_ = [
        ("cbSize", wintypes.DWORD),
        ("ClassGuid", GUID),
        ("DevInst", wintypes.DWORD),
        ("Reserved", ctypes.POINTER(wintypes.ULONG)),
    ]


class HIDD_ATTRIBUTES(ctypes.Structure):
    _fields_ = [
        ("Size", wintypes.ULONG),
        ("VendorID", wintypes.USHORT),
        ("ProductID", wintypes.USHORT),
        ("VersionNumber", wintypes.USHORT),
    ]


class HIDP_CAPS(ctypes.Structure):
    _fields_ = [
        ("Usage", wintypes.USHORT),
        ("UsagePage", wintypes.USHORT),
        ("InputReportByteLength", wintypes.USHORT),
        ("OutputReportByteLength", wintypes.USHORT),
        ("FeatureReportByteLength", wintypes.USHORT),
        ("Reserved", wintypes.USHORT * 17),
        ("NumberLinkCollectionNodes", wintypes.USHORT),
        ("NumberInputButtonCaps", wintypes.USHORT),
        ("NumberInputValueCaps", wintypes.USHORT),
        ("NumberInputDataIndices", wintypes.USHORT),
        ("NumberOutputButtonCaps", wintypes.USHORT),
        ("NumberOutputValueCaps", wintypes.USHORT),
        ("NumberOutputDataIndices", wintypes.USHORT),
        ("NumberFeatureButtonCaps", wintypes.USHORT),
        ("NumberFeatureValueCaps", wintypes.USHORT),
        ("NumberFeatureDataIndices", wintypes.USHORT),
    ]


hid.HidD_GetHidGuid.argtypes = [ctypes.POINTER(GUID)]
hid.HidD_GetHidGuid.restype = None

hid.HidD_GetAttributes.argtypes = [wintypes.HANDLE, ctypes.POINTER(HIDD_ATTRIBUTES)]
hid.HidD_GetAttributes.restype = wintypes.BOOLEAN

hid.HidD_GetPreparsedData.argtypes = [
    wintypes.HANDLE,
    ctypes.POINTER(ctypes.c_void_p),
]
hid.HidD_GetPreparsedData.restype = wintypes.BOOLEAN

hid.HidD_FreePreparsedData.argtypes = [ctypes.c_void_p]
hid.HidD_FreePreparsedData.restype = wintypes.BOOLEAN

hid.HidP_GetCaps.argtypes = [ctypes.c_void_p, ctypes.POINTER(HIDP_CAPS)]
hid.HidP_GetCaps.restype = wintypes.LONG  # NTSTATUS

hid.HidD_GetProductString.argtypes = [
    wintypes.HANDLE,
    ctypes.c_void_p,
    wintypes.ULONG,
]
hid.HidD_GetProductString.restype = wintypes.BOOLEAN

setupapi.SetupDiGetClassDevsW.argtypes = [
    ctypes.POINTER(GUID),
    wintypes.LPCWSTR,
    wintypes.HANDLE,
    wintypes.DWORD,
]
setupapi.SetupDiGetClassDevsW.restype = wintypes.HANDLE

setupapi.SetupDiEnumDeviceInterfaces.argtypes = [
    wintypes.HANDLE,
    ctypes.POINTER(SP_DEVINFO_DATA),
    ctypes.POINTER(GUID),
    wintypes.DWORD,
    ctypes.POINTER(SP_DEVICE_INTERFACE_DATA),
]
setupapi.SetupDiEnumDeviceInterfaces.restype = wintypes.BOOLEAN

setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes = [
    wintypes.HANDLE,
    ctypes.POINTER(SP_DEVICE_INTERFACE_DATA),
    ctypes.c_void_p,
    wintypes.DWORD,
    ctypes.POINTER(wintypes.DWORD),
    ctypes.POINTER(SP_DEVINFO_DATA),
]
setupapi.SetupDiGetDeviceInterfaceDetailW.restype = wintypes.BOOLEAN

setupapi.SetupDiDestroyDeviceInfoList.argtypes = [wintypes.HANDLE]
setupapi.SetupDiDestroyDeviceInfoList.restype = wintypes.BOOLEAN

kernel32.CreateFileW.argtypes = [
    wintypes.LPCWSTR,
    wintypes.DWORD,
    wintypes.DWORD,
    ctypes.c_void_p,
    wintypes.DWORD,
    wintypes.DWORD,
    wintypes.HANDLE,
]
kernel32.CreateFileW.restype = wintypes.HANDLE

kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
kernel32.CloseHandle.restype = wintypes.BOOLEAN


# 常见 UsagePage 名称表
USAGE_PAGE_NAMES = {
    0x01: "Generic Desktop",
    0x02: "Simulation",
    0x05: "Game Controls",
    0x06: "Generic Device Controls",
    0x09: "Button",
    0x0A: "Ordinal",
    0x0C: "Consumer",
    0x0D: "Digitizers",
    0x0F: "PID (Force Feedback)",
    0xFF00: "Vendor Defined (0xFF00)",
    0xFF01: "Vendor Defined (0xFF01)",
    0xFF02: "Vendor Defined (0xFF02)",
}

DIGITIZER_USAGES = {
    0x01: "Digitizer",
    0x02: "Pen",
    0x03: "Light Pen",
    0x04: "Touch Screen",
    0x05: "Touch Pad",
    0x20: "Stylus",
    0x21: "Eraser",
    0x22: "Barrel Switch",
    0x30: "In Range",
    0x31: "Touch",
    0x32: "Untouch",
    0x33: "Tap",
    0x39: "Tablet PC Control",
    0x42: "Tip Switch",
    0x47: "Confidence",
    0x48: "Width",
    0x49: "Height",
    0x4B: "Contact ID",
    0x4D: "Contact Count",
    0x51: "Contact Identifier",
    0x54: "Scan Time",
    0x55: "Contact Count (max)",
    0x56: "Button Press Threshold",
}

GENERIC_DESKTOP_USAGES = {
    0x01: "Pointer",
    0x02: "Mouse",
    0x04: "Joystick",
    0x05: "Game Pad",
    0x06: "Keyboard",
    0x30: "X",
    0x31: "Y",
    0x32: "Z",
    0x33: "Rx",
    0x34: "Ry",
    0x35: "Rz",
    0x36: "Slider",
    0x37: "Dial",
    0x38: "Wheel",
    0x80: "System Control",
}


def usage_name(page, usage):
    if page == 0x0D:
        return DIGITIZER_USAGES.get(usage, "Unknown Digitizer usage")
    if page == 0x01:
        return GENERIC_DESKTOP_USAGES.get(usage, "Unknown GD usage")
    if page == 0x09:
        return "Button %d" % usage
    return ""


def probe_device(path):
    """打开设备并读取 caps"""
    info = {"path": path}
    # 先试只读，再试读写
    h = kernel32.CreateFileW(
        path,
        GENERIC_READ,
        FILE_SHARE_READ | FILE_SHARE_WRITE,
        None,
        OPEN_EXISTING,
        0,
        None,
    )
    if h == INVALID_HANDLE_VALUE or h == 0:
        h = kernel32.CreateFileW(
            path,
            0,  # 0 访问权限：只要 metadata
            FILE_SHARE_READ | FILE_SHARE_WRITE,
            None,
            OPEN_EXISTING,
            0,
            None,
        )
        info["access"] = "metadata-only"
    else:
        info["access"] = "read"

    if h == INVALID_HANDLE_VALUE or h == 0:
        err = ctypes.get_last_error()
        info["error"] = "CreateFile failed, err=%d" % err
        return info

    try:
        attr = HIDD_ATTRIBUTES()
        attr.Size = ctypes.sizeof(HIDD_ATTRIBUTES)
        if hid.HidD_GetAttributes(h, ctypes.byref(attr)):
            info["vid"] = attr.VendorID
            info["pid"] = attr.ProductID
            info["ver"] = attr.VersionNumber

        buf = ctypes.create_unicode_buffer(256)
        if hid.HidD_GetProductString(h, buf, 512):
            s = buf.value
            if s:
                info["product"] = s

        prep = ctypes.c_void_p()
        if hid.HidD_GetPreparsedData(h, ctypes.byref(prep)):
            try:
                caps = HIDP_CAPS()
                status = hid.HidP_GetCaps(prep, ctypes.byref(caps))
                info["caps_status"] = status
                if status == 0x00110000 or status == 0:  # HIDP_STATUS_SUCCESS
                    info["usage_page"] = caps.UsagePage
                    info["usage"] = caps.Usage
                    info["in_len"] = caps.InputReportByteLength
                    info["out_len"] = caps.OutputReportByteLength
                    info["feat_len"] = caps.FeatureReportByteLength
                    info["n_link_nodes"] = caps.NumberLinkCollectionNodes
                    info["n_in_btn"] = caps.NumberInputButtonCaps
                    info["n_in_val"] = caps.NumberInputValueCaps
                    info["n_out_btn"] = caps.NumberOutputButtonCaps
                    info["n_out_val"] = caps.NumberOutputValueCaps
                    info["n_feat_btn"] = caps.NumberFeatureButtonCaps
                    info["n_feat_val"] = caps.NumberFeatureValueCaps
            finally:
                hid.HidD_FreePreparsedData(prep)
        else:
            info["error"] = "HidD_GetPreparsedData failed, err=%d" % ctypes.get_last_error()
    finally:
        kernel32.CloseHandle(h)
    return info


def enumerate_hid(filter_vid_pid=True):
    guid = GUID()
    hid.HidD_GetHidGuid(ctypes.byref(guid))

    devinfo = setupapi.SetupDiGetClassDevsW(
        ctypes.byref(guid), None, None, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
    )
    if devinfo == INVALID_HANDLE_VALUE:
        print("SetupDiGetClassDevs failed")
        return []

    results = []
    idx = 0
    while True:
        if_data = SP_DEVICE_INTERFACE_DATA()
        if_data.cbSize = ctypes.sizeof(SP_DEVICE_INTERFACE_DATA)
        ok = setupapi.SetupDiEnumDeviceInterfaces(
            devinfo, None, ctypes.byref(guid), idx, ctypes.byref(if_data)
        )
        if not ok:
            break
        idx += 1

        required = wintypes.DWORD(0)
        setupapi.SetupDiGetDeviceInterfaceDetailW(
            devinfo, ctypes.byref(if_data), None, 0, ctypes.byref(required), None
        )
        if required.value == 0:
            continue

        detail_size = required.value
        detail_buf = ctypes.create_string_buffer(detail_size)
        # SP_DEVICE_INTERFACE_DETAIL_DATA_W = { DWORD cbSize; WCHAR DevicePath[]; }
        # x64 下 cbSize 需填 8(按指针对齐)，但 DevicePath 字段实际偏移恒为 4
        cb = 8 if ctypes.sizeof(ctypes.c_void_p) == 8 else 6
        ctypes.cast(detail_buf, ctypes.POINTER(wintypes.DWORD))[0] = cb

        devinfo_data = SP_DEVINFO_DATA()
        devinfo_data.cbSize = ctypes.sizeof(SP_DEVINFO_DATA)

        ok = setupapi.SetupDiGetDeviceInterfaceDetailW(
            devinfo,
            ctypes.byref(if_data),
            detail_buf,
            detail_size,
            ctypes.byref(required),
            ctypes.byref(devinfo_data),
        )
        if not ok:
            continue

        # 路径字符串从 DevicePath 字段偏移开始（恒为 4，与 cbSize 无关）
        path = ctypes.wstring_at(ctypes.addressof(detail_buf) + 4)
        results.append(path)

    setupapi.SetupDiDestroyDeviceInfoList(devinfo)
    return results


def main():
    print("=" * 78)
    print(" HID 设备枚举探针  (filter: VID_05AC Apple)")
    print("=" * 78)

    paths = enumerate_hid()
    print("共枚举到 %d 个 HID 接口\n" % len(paths))

    apple = []
    for p in paths:
        if "VID_05AC" in p.upper() or "vid_05ac" in p.lower():
            apple.append(p)

    print("Apple 相关 HID 接口: %d 个\n" % len(apple))

    for p in apple:
        info = probe_device(p)
        print("-" * 78)
        # 压缩路径显示
        short = p
        if len(short) > 100:
            short = short[:55] + " ... " + short[-42:]
        print("PATH : %s" % short)
        if "error" in info:
            print("  !! %s" % info["error"])
            continue
        print("  VID:PID      = %04X:%04X (ver %04X)" % (
            info.get("vid", 0), info.get("pid", 0), info.get("ver", 0)))
        if "product" in info:
            print("  Product      = %s" % info["product"])
        print("  Access       = %s" % info.get("access", "?"))

        up = info.get("usage_page")
        u = info.get("usage")
        if up is not None:
            pname = USAGE_PAGE_NAMES.get(up, "0x%04X" % up)
            uname = usage_name(up, u)
            print("  UsagePage    = 0x%04X  %s" % (up, pname))
            print("  Usage        = 0x%04X  %s" % (u, uname))
            print("  ReportLen    = IN:%d  OUT:%d  FEATURE:%d" % (
                info.get("in_len", 0), info.get("out_len", 0), info.get("feat_len", 0)))
            print("  LinkNodes    = %d" % info.get("n_link_nodes", 0))
            print("  InCaps       = Button:%d  Value:%d" % (
                info.get("n_in_btn", 0), info.get("n_in_val", 0)))
            print("  OutCaps      = Button:%d  Value:%d" % (
                info.get("n_out_btn", 0), info.get("n_out_val", 0)))
            print("  FeatureCaps  = Button:%d  Value:%d" % (
                info.get("n_feat_btn", 0), info.get("n_feat_val", 0)))

            # 重点标记
            flags = []
            if up == 0x0D and u == 0x05:
                flags.append("*** TOUCH PAD (PTP 顶层) ***")
            if up == 0x0D and u == 0x04:
                flags.append("*** TOUCH SCREEN ***")
            if up >= 0xFF00:
                flags.append(">>> VENDOR DEFINED <<<")
            if info.get("n_in_val", 0) >= 4:
                flags.append("多 Value 输入 (可能含多指坐标)")
            if flags:
                for f in flags:
                    print("  " + f)

    print("\n" + "=" * 78)
    print(" 关键判定")
    print("=" * 78)
    # 汇总
    has_ptp = False
    has_vendor = False
    for p in apple:
        info = probe_device(p)
        up = info.get("usage_page")
        u = info.get("usage")
        if up == 0x0D and u == 0x05:
            has_ptp = True
        if up is not None and up >= 0xFF00:
            has_vendor = True

    print("  存在 Precision Touchpad 顶层 collection : %s" % ("是" if has_ptp else "否"))
    print("  存在 Vendor-Defined collection          : %s" % ("是" if has_vendor else "否"))
    print()


if __name__ == "__main__":
    main()
