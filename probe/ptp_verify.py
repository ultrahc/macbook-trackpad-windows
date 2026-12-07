# -*- coding: utf-8 -*-
r"""
PTP 生效验证 v5 —— 装驱动后重跑 HID 探针

验证点：
  1. COL01 是否从 Mouse 变成 Digitizer/Touch Pad
  2. COL02 是否变成 Microsoft Input Configuration Device
  3. 是否出现 Digitizers usage page (0x0D)
  4. 触点数量 (Contact Count) 是否可读
"""
import ctypes
from ctypes import wintypes
import sys

hid = ctypes.WinDLL("hid.dll")
setupapi = ctypes.WinDLL("setupapi.dll")
kernel32 = ctypes.WinDLL("kernel32")

GENERIC_READ = 0x80000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value

class GUID(ctypes.Structure):
    _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD),
                ("Data3", wintypes.WORD), ("Data4", ctypes.c_ubyte * 8)]

class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("InterfaceClassGuid", GUID),
                ("Flags", wintypes.DWORD), ("Reserved", ctypes.POINTER(wintypes.ULONG))]

class SP_DEVINFO_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("ClassGuid", GUID),
                ("DevInst", wintypes.DWORD), ("Reserved", ctypes.POINTER(wintypes.ULONG))]

class HIDD_ATTRIBUTES(ctypes.Structure):
    _fields_ = [("Size", wintypes.ULONG), ("VendorID", wintypes.USHORT),
                ("ProductID", wintypes.USHORT), ("VersionNumber", wintypes.USHORT)]

class HIDP_CAPS(ctypes.Structure):
    _fields_ = [
        ("Usage", wintypes.USHORT), ("UsagePage", wintypes.USHORT),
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

# HIDP_VALUE_CAPS 用于读取各 usage 的范围
class HIDP_VALUE_CAPS(ctypes.Structure):
    _fields_ = [
        ("UsagePage", wintypes.USHORT),
        ("ReportID", ctypes.c_ubyte),
        ("IsAlias", ctypes.c_ubyte),
        ("BitField", wintypes.USHORT),
        ("LinkCollection", wintypes.USHORT),
        ("LinkUsage", wintypes.USHORT),
        ("LinkUsagePage", wintypes.USHORT),
        ("IsRange", ctypes.c_ubyte),
        ("IsStringRange", ctypes.c_ubyte),
        ("IsDesignatorRange", ctypes.c_ubyte),
        ("IsAbsolute", ctypes.c_ubyte),
        ("HasNull", ctypes.c_ubyte),
        ("Reserved", ctypes.c_ubyte),
        ("BitSize", wintypes.USHORT),
        ("ReportCount", wintypes.USHORT),
        ("Reserved2", wintypes.USHORT * 5),
        ("LogicalMin", ctypes.c_long),
        ("LogicalMax", ctypes.c_long),
        ("PhysicalMin", ctypes.c_long),
        ("PhysicalMax", ctypes.c_long),
        ("UsageMin", wintypes.USHORT),
        ("UsageMax", wintypes.USHORT),
        ("StringMin", wintypes.USHORT),
        ("StringMax", wintypes.USHORT),
        ("DesignatorMin", wintypes.USHORT),
        ("DesignatorMax", wintypes.USHORT),
        ("DataIndexMin", wintypes.USHORT),
        ("DataIndexMax", wintypes.USHORT),
    ]

hid.HidD_GetHidGuid.argtypes = [ctypes.POINTER(GUID)]
hid.HidD_GetAttributes.argtypes = [wintypes.HANDLE, ctypes.POINTER(HIDD_ATTRIBUTES)]
hid.HidD_GetAttributes.restype = wintypes.BOOLEAN
hid.HidD_GetPreparsedData.argtypes = [wintypes.HANDLE, ctypes.POINTER(ctypes.c_void_p)]
hid.HidD_GetPreparsedData.restype = wintypes.BOOLEAN
hid.HidD_FreePreparsedData.argtypes = [ctypes.c_void_p]
hid.HidP_GetCaps.argtypes = [ctypes.c_void_p, ctypes.POINTER(HIDP_CAPS)]
hid.HidP_GetCaps.restype = ctypes.c_long
hid.HidP_GetValueCaps.argtypes = [
    ctypes.c_int, ctypes.POINTER(HIDP_VALUE_CAPS),
    ctypes.POINTER(wintypes.USHORT), ctypes.c_void_p]
hid.HidP_GetValueCaps.restype = ctypes.c_long
hid.HidD_GetProductString.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetProductString.restype = wintypes.BOOLEAN

setupapi.SetupDiGetClassDevsW.argtypes = [
    ctypes.POINTER(GUID), wintypes.LPCWSTR, wintypes.HANDLE, wintypes.DWORD]
setupapi.SetupDiGetClassDevsW.restype = wintypes.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes = [
    wintypes.HANDLE, ctypes.POINTER(SP_DEVINFO_DATA), ctypes.POINTER(GUID),
    wintypes.DWORD, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA)]
setupapi.SetupDiEnumDeviceInterfaces.restype = wintypes.BOOLEAN
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes = [
    wintypes.HANDLE, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA), ctypes.c_void_p,
    wintypes.DWORD, ctypes.POINTER(wintypes.DWORD), ctypes.POINTER(SP_DEVINFO_DATA)]
setupapi.SetupDiGetDeviceInterfaceDetailW.restype = wintypes.BOOLEAN
setupapi.SetupDiDestroyDeviceInfoList.argtypes = [wintypes.HANDLE]

kernel32.CreateFileW.argtypes = [
    wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p,
    wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
kernel32.CreateFileW.restype = wintypes.HANDLE
kernel32.CloseHandle.argtypes = [wintypes.HANDLE]

HIDP_INPUT = 0

USAGE_PAGE_NAMES = {
    0x01: "Generic Desktop", 0x09: "Button", 0x0C: "Consumer",
    0x0D: "Digitizers", 0xFF00: "Vendor 0xFF00", 0xFF12: "Vendor 0xFF12",
}
DIGITIZER_USAGES = {
    0x01: "Digitizer", 0x02: "Pen", 0x04: "Touch Screen", 0x05: "Touch Pad",
    0x30: "In Range", 0x31: "Touch", 0x33: "Tap", 0x42: "Tip Switch",
    0x47: "Confidence", 0x48: "Width", 0x49: "Height", 0x4B: "Contact ID",
    0x4D: "Contact Count", 0x51: "Contact Identifier", 0x54: "Scan Time",
    0x55: "Contact Count Max", 0x56: "Button Press Threshold",
}


def enum_paths():
    guid = GUID()
    hid.HidD_GetHidGuid(ctypes.byref(guid))
    devinfo = setupapi.SetupDiGetClassDevsW(ctypes.byref(guid), None, None, 0x12)
    paths = []
    idx = 0
    while True:
        ifd = SP_DEVICE_INTERFACE_DATA()
        ifd.cbSize = ctypes.sizeof(SP_DEVICE_INTERFACE_DATA)
        if not setupapi.SetupDiEnumDeviceInterfaces(
                devinfo, None, ctypes.byref(guid), idx, ctypes.byref(ifd)):
            break
        idx += 1
        req = wintypes.DWORD(0)
        setupapi.SetupDiGetDeviceInterfaceDetailW(
            devinfo, ctypes.byref(ifd), None, 0, ctypes.byref(req), None)
        if req.value == 0:
            continue
        buf = ctypes.create_string_buffer(req.value)
        ctypes.cast(buf, ctypes.POINTER(wintypes.DWORD))[0] = 8
        did = SP_DEVINFO_DATA()
        did.cbSize = ctypes.sizeof(SP_DEVINFO_DATA)
        if not setupapi.SetupDiGetDeviceInterfaceDetailW(
                devinfo, ctypes.byref(ifd), buf, req.value, ctypes.byref(req),
                ctypes.byref(did)):
            continue
        paths.append(ctypes.wstring_at(ctypes.addressof(buf) + 4))
    setupapi.SetupDiDestroyDeviceInfoList(devinfo)
    return paths


def probe(path):
    info = {"path": path}
    h = kernel32.CreateFileW(path, GENERIC_READ,
                             FILE_SHARE_READ | FILE_SHARE_WRITE,
                             None, OPEN_EXISTING, 0, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        h = kernel32.CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                 None, OPEN_EXISTING, 0, None)
        info["access"] = "meta-only"
    else:
        info["access"] = "read"

    if h == INVALID_HANDLE_VALUE or h == 0:
        info["error"] = "CreateFile err=%d" % kernel32.GetLastError()
        return info

    try:
        attr = HIDD_ATTRIBUTES()
        attr.Size = ctypes.sizeof(HIDD_ATTRIBUTES)
        if hid.HidD_GetAttributes(h, ctypes.byref(attr)):
            info["vid"] = attr.VendorID
            info["pid"] = attr.ProductID

        buf = ctypes.create_unicode_buffer(256)
        if hid.HidD_GetProductString(h, buf, 512) and buf.value:
            info["product"] = buf.value

        prep = ctypes.c_void_p()
        if hid.HidD_GetPreparsedData(h, ctypes.byref(prep)):
            try:
                caps = HIDP_CAPS()
                if hid.HidP_GetCaps(prep, ctypes.byref(caps)) == 0:
                    info["up"] = caps.UsagePage
                    info["u"] = caps.Usage
                    info["in_len"] = caps.InputReportByteLength
                    info["feat_len"] = caps.FeatureReportByteLength
                    info["n_btn"] = caps.NumberInputButtonCaps
                    info["n_val"] = caps.NumberInputValueCaps
                    info["n_feat_val"] = caps.NumberFeatureValueCaps
                    info["n_feat_btn"] = caps.NumberFeatureButtonCaps

                    # 读所有 input value caps
                    n = caps.NumberInputValueCaps
                    if n > 0:
                        vcaps = (HIDP_VALUE_CAPS * n)()
                        cn = wintypes.USHORT(n)
                        if hid.HidP_GetValueCaps(HIDP_INPUT, vcaps, ctypes.byref(cn),
                                                 prep) == 0:
                            items = []
                            for i in range(cn.value):
                                vc = vcaps[i]
                                items.append({
                                    "page": vc.UsagePage,
                                    "usage": vc.UsageMin,
                                    "usage_max": vc.UsageMax,
                                    "bits": vc.BitSize,
                                    "count": vc.ReportCount,
                                    "lmin": vc.LogicalMin,
                                    "lmax": vc.LogicalMax,
                                    "rid": vc.ReportID,
                                })
                            info["value_caps"] = items
            finally:
                hid.HidD_FreePreparsedData(prep)
    finally:
        kernel32.CloseHandle(h)
    return info


def main():
    print("=" * 78)
    print(" PTP 生效验证 v5")
    print("=" * 78)

    paths = [p for p in enum_paths() if "vid_05ac&pid_0278&mi_02" in p.lower()]
    print("MI_02 相关接口: %d 个\n" % len(paths))

    found_ptp = False
    for p in paths:
        info = probe(p)
        short = p.split("#")[1] if "#" in p else p
        print("-" * 78)
        print("接口: %s" % short)
        if "error" in info:
            print("   !! %s" % info["error"])
            continue
        print("   VID:PID  = %04X:%04X   access=%s" % (
            info.get("vid", 0), info.get("pid", 0), info.get("access")))
        if "product" in info:
            print("   Product  = %s" % info["product"])
        up = info.get("up")
        u = info.get("u")
        if up is None:
            print("   (无法读取 caps)")
            continue
        pn = USAGE_PAGE_NAMES.get(up, "0x%04X" % up)
        un = DIGITIZER_USAGES.get(u, "") if up == 0x0D else ""
        print("   UsagePage= 0x%04X %s" % (up, pn))
        print("   Usage    = 0x%04X %s" % (u, un))
        print("   ReportLen= IN:%d  FEATURE:%d" % (
            info.get("in_len", 0), info.get("feat_len", 0)))
        print("   InputCaps= Button:%d Value:%d" % (
            info.get("n_btn", 0), info.get("n_val", 0)))
        print("   FeatCaps = Button:%d Value:%d" % (
            info.get("n_feat_btn", 0), info.get("n_feat_val", 0)))

        if up == 0x0D and u == 0x05:
            found_ptp = True
            print("   *** ★★★ Precision Touchpad 顶层 collection！★★★ ***")

        if "value_caps" in info:
            # 只打印 Digitizers 的
            digs = [v for v in info["value_caps"] if v["page"] == 0x0D]
            if digs:
                print("   Digitizers Value Caps (%d 项):" % len(digs))
                for v in digs[:40]:
                    nm = DIGITIZER_USAGES.get(v["usage"], "0x%04X" % v["usage"])
                    print("      usage=0x%02X %-22s bits=%-3d count=%-2d "
                          "range=[%d..%d] rid=%d" % (
                              v["usage"], nm, v["bits"], v["count"],
                              v["lmin"], v["lmax"], v["rid"]))
                # 找 Contact Count Max
                ccm = [v for v in digs if v["usage"] == 0x55]
                if ccm:
                    print("   >>> 最大触点数 = %d" % ccm[0]["lmax"])
            others = [v for v in info["value_caps"] if v["page"] != 0x0D]
            if others:
                print("   其他 Value Caps (%d 项):" % len(others))
                for v in others[:12]:
                    pn2 = USAGE_PAGE_NAMES.get(v["page"], "0x%04X" % v["page"])
                    print("      page=0x%04X %-16s usage=0x%02X bits=%-3d "
                          "range=[%d..%d]" % (v["page"], pn2, v["usage"],
                                              v["bits"], v["lmin"], v["lmax"]))

    print()
    print("=" * 78)
    print(" 结论")
    print("=" * 78)
    if found_ptp:
        print("  ✅✅✅ 已识别为 Precision Touchpad！原生多指手势应已可用")
        print("  请到 设置 -> 设备 -> 触摸板 检查并配置四指手势")
    else:
        print("  ⚠️  未发现 Touch Pad 顶层 collection (0x0D/0x05)")
        print("  可能需要重启系统后生效")


if __name__ == "__main__":
    main()
