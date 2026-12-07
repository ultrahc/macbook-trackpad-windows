# -*- coding: utf-8 -*-
r"""
PTP 触摸数据实测 v6

直接读 AmtPtp 驱动暴露的 HID 报告，确认 PTP 协议生效。
驱动用私有 VID 0x8910 暴露 COL01/COL02/COL03。

同时检查：
  - HidP_GetCaps 返回码
  - 报告描述符里的 Digitizers usage
  - 实际抓取输入报告看是否有多指数据
"""
import ctypes
from ctypes import wintypes
import sys
import time
import struct

hid = ctypes.WinDLL("hid.dll")
setupapi = ctypes.WinDLL("setupapi.dll")
kernel32 = ctypes.WinDLL("kernel32")

GENERIC_READ = 0x80000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
FILE_FLAG_OVERLAPPED = 0x40000000
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value
ERROR_IO_PENDING = 997
WAIT_OBJECT_0 = 0
WAIT_TIMEOUT = 258
HIDP_STATUS_SUCCESS = 0x00110000


class GUID(ctypes.Structure):
    _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD),
                ("Data3", wintypes.WORD), ("Data4", ctypes.c_ubyte * 8)]


class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("InterfaceClassGuid", GUID),
                ("Flags", wintypes.DWORD),
                ("Reserved", ctypes.POINTER(wintypes.ULONG))]


class SP_DEVINFO_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("ClassGuid", GUID),
                ("DevInst", wintypes.DWORD),
                ("Reserved", ctypes.POINTER(wintypes.ULONG))]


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


class OVERLAPPED(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_void_p), ("InternalHigh", ctypes.c_void_p),
                ("Offset", wintypes.DWORD), ("OffsetHigh", wintypes.DWORD),
                ("hEvent", wintypes.HANDLE)]


hid.HidD_GetHidGuid.argtypes = [ctypes.POINTER(GUID)]
hid.HidD_GetAttributes.argtypes = [wintypes.HANDLE, ctypes.POINTER(HIDD_ATTRIBUTES)]
hid.HidD_GetAttributes.restype = wintypes.BOOLEAN
hid.HidD_GetPreparsedData.argtypes = [wintypes.HANDLE, ctypes.POINTER(ctypes.c_void_p)]
hid.HidD_GetPreparsedData.restype = wintypes.BOOLEAN
hid.HidD_FreePreparsedData.argtypes = [ctypes.c_void_p]
hid.HidP_GetCaps.argtypes = [ctypes.c_void_p, ctypes.POINTER(HIDP_CAPS)]
hid.HidP_GetCaps.restype = ctypes.c_ulong
hid.HidD_GetProductString.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetProductString.restype = wintypes.BOOLEAN
hid.HidD_GetSerialNumberString.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetSerialNumberString.restype = wintypes.BOOLEAN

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
kernel32.CloseHandle.restype = wintypes.BOOLEAN
kernel32.CreateEventW.argtypes = [
    ctypes.c_void_p, wintypes.BOOL, wintypes.BOOL, wintypes.LPCWSTR]
kernel32.CreateEventW.restype = wintypes.HANDLE
kernel32.ResetEvent.argtypes = [wintypes.HANDLE]
kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
kernel32.WaitForSingleObject.restype = wintypes.DWORD
kernel32.ReadFile.argtypes = [
    wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD,
    ctypes.POINTER(wintypes.DWORD), ctypes.c_void_p]
kernel32.ReadFile.restype = wintypes.BOOLEAN
kernel32.GetOverlappedResult.argtypes = [
    wintypes.HANDLE, ctypes.c_void_p, ctypes.POINTER(wintypes.DWORD), wintypes.BOOL]
kernel32.GetOverlappedResult.restype = wintypes.BOOLEAN
kernel32.CancelIoEx.argtypes = [wintypes.HANDLE, ctypes.c_void_p]
kernel32.GetLastError.argtypes = []
kernel32.GetLastError.restype = wintypes.DWORD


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


def probe(path, label):
    print("-" * 78)
    print("接口: %s" % label)
    info = {}
    h = kernel32.CreateFileW(path, GENERIC_READ,
                             FILE_SHARE_READ | FILE_SHARE_WRITE,
                             None, OPEN_EXISTING, 0, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        e1 = kernel32.GetLastError()
        h = kernel32.CreateFileW(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                 None, OPEN_EXISTING, 0, None)
        if h == INVALID_HANDLE_VALUE or h == 0:
            print("   !! CreateFile 失败 err=%d / %d" % (e1, kernel32.GetLastError()))
            return None
        print("   打开方式: 仅元数据 (读写被拒 err=%d)" % e1)
    else:
        print("   打开方式: 读")

    try:
        attr = HIDD_ATTRIBUTES()
        attr.Size = ctypes.sizeof(HIDD_ATTRIBUTES)
        if hid.HidD_GetAttributes(h, ctypes.byref(attr)):
            print("   VID:PID = %04X:%04X ver=%04X" % (
                attr.VendorID, attr.ProductID, attr.VersionNumber))
            info["vid"] = attr.VendorID

        buf = ctypes.create_unicode_buffer(256)
        if hid.HidD_GetProductString(h, buf, 512) and buf.value:
            print("   Product = %s" % buf.value)

        prep = ctypes.c_void_p()
        ok = hid.HidD_GetPreparsedData(h, ctypes.byref(prep))
        if not ok:
            print("   !! GetPreparsedData 失败 err=%d" % kernel32.GetLastError())
            return info
        try:
            caps = HIDP_CAPS()
            st = hid.HidP_GetCaps(prep, ctypes.byref(caps))
            print("   HidP_GetCaps 状态 = 0x%08X %s" % (
                st, "(SUCCESS)" if st == HIDP_STATUS_SUCCESS else ""))
            if st != HIDP_STATUS_SUCCESS:
                return info
            print("   UsagePage = 0x%04X   Usage = 0x%04X" % (caps.UsagePage, caps.Usage))
            print("   ReportLen = IN:%d  OUT:%d  FEAT:%d" % (
                caps.InputReportByteLength, caps.OutputReportByteLength,
                caps.FeatureReportByteLength))
            print("   InputCaps = Btn:%d Val:%d" % (
                caps.NumberInputButtonCaps, caps.NumberInputValueCaps))
            print("   FeatCaps  = Btn:%d Val:%d" % (
                caps.NumberFeatureButtonCaps, caps.NumberFeatureValueCaps))
            print("   LinkNodes = %d" % caps.NumberLinkCollectionNodes)
            info["up"] = caps.UsagePage
            info["u"] = caps.Usage
            info["in_len"] = caps.InputReportByteLength
            info["feat_len"] = caps.FeatureReportByteLength
        finally:
            hid.HidD_FreePreparsedData(prep)
    finally:
        kernel32.CloseHandle(h)
    return info


def sniff(path, label, duration):
    print()
    print("=" * 78)
    print(" 抓取输入报告: %s  (%d 秒)" % (label, duration))
    print("=" * 78)
    print(" >>> 请在触控板上滑动：单指 / 双指 / 三指上下左右 / 四指左右 <<<")
    print()

    h = kernel32.CreateFileW(path, GENERIC_READ,
                             FILE_SHARE_READ | FILE_SHARE_WRITE, None,
                             OPEN_EXISTING, FILE_FLAG_OVERLAPPED, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        print(" !! 打开失败 err=%d" % kernel32.GetLastError())
        return

    ev = kernel32.CreateEventW(None, True, False, None)
    BUF = 4096
    buf = ctypes.create_string_buffer(BUF)
    nread = wintypes.DWORD(0)

    t_end = time.time() + duration
    cnt = 0
    sizes = {}
    pending = 0
    samples = []

    try:
        while time.time() < t_end:
            kernel32.ResetEvent(ev)
            ov = OVERLAPPED()
            ov.hEvent = ev
            nread.value = 0
            ok = kernel32.ReadFile(h, buf, BUF, ctypes.byref(nread),
                                   ctypes.byref(ov))
            if not ok:
                err = kernel32.GetLastError()
                if err != ERROR_IO_PENDING:
                    if err == 6:
                        break
                    time.sleep(0.01)
                    continue
                w = kernel32.WaitForSingleObject(ev, 150)
                if w == WAIT_TIMEOUT:
                    pending += 1
                    continue
                if w != WAIT_OBJECT_0:
                    continue
                if not kernel32.GetOverlappedResult(h, ctypes.byref(ov),
                                                    ctypes.byref(nread), False):
                    continue
            size = nread.value
            if size == 0:
                time.sleep(0.002)
                continue
            data = buf.raw[:size]
            cnt += 1
            sizes[size] = sizes.get(size, 0) + 1
            if len(samples) < 40:
                samples.append(data)
    except KeyboardInterrupt:
        pass
    finally:
        kernel32.CancelIoEx(h, None)
        kernel32.CloseHandle(ev)
        kernel32.CloseHandle(h)

    print(" 报文数: %d   pending 超时: %d" % (cnt, pending))
    print(" 长度分布: %s" % dict(sorted(sizes.items())))
    if samples:
        print(" 样本:")
        for i, s in enumerate(samples[:25]):
            print("   #%-3d len=%-4d %s" % (
                i, len(s), " ".join("%02X" % b for b in s[:40])))
    return cnt


def main():
    print("=" * 78)
    print(" PTP 触摸数据实测 v6")
    print("=" * 78)

    allp = enum_paths()
    targets = [p for p in allp if "vid_8910" in p.lower() or
               ("vid_05ac&pid_0278&mi_02" in p.lower())]
    print("目标接口: %d 个\n" % len(targets))

    infos = {}
    for p in targets:
        label = p.split("#")[1] if "#" in p else p[:50]
        info = probe(p, label)
        if info:
            infos[label] = (p, info)

    print()
    print("=" * 78)
    print(" 结论")
    print("=" * 78)
    for label, (p, info) in infos.items():
        up = info.get("up")
        u = info.get("u")
        if up == 0x0D:
            print("  ✓ %s → Digitizers page (0x0D), Usage 0x%04X" % (label, u))
            if u == 0x05:
                print("      ★★★ Touch Pad 顶层 collection → PTP 生效！")
        elif up is not None:
            print("  · %s → UsagePage 0x%04X Usage 0x%04X" % (label, up, u))

    # 抓数据
    duration = 15
    if len(sys.argv) > 1:
        try:
            duration = int(sys.argv[1])
        except ValueError:
            pass

    for label, (p, info) in infos.items():
        if info.get("in_len", 0) > 0:
            sniff(p, label, duration)
            break


if __name__ == "__main__":
    main()
