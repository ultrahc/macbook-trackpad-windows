# -*- coding: utf-8 -*-
r"""
Apple SPI Trackpad 多通道探测 v3

同时验证三条读取路径：
  A) HidD_GetFeature / HidD_SetFeature  —— 探测 feature report，尝试激活数据流
  B) ReadFile (overlapped)              —— 已确认全 pending
  C) RawInput (WM_INPUT)                —— 系统级 HID 输入通道，不受独占影响

用法：
  python tp_probe3.py            # 默认 25 秒
  python tp_probe3.py 40
"""
import ctypes
from ctypes import wintypes
import sys
import time
import struct
import threading

kernel32 = ctypes.WinDLL("kernel32")
user32 = ctypes.WinDLL("user32")
hid = ctypes.WinDLL("hid.dll")

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value

kernel32.CreateFileW.argtypes = [
    wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p,
    wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
kernel32.CreateFileW.restype = wintypes.HANDLE
kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
kernel32.CloseHandle.restype = wintypes.BOOLEAN
kernel32.GetLastError.argtypes = []
kernel32.GetLastError.restype = wintypes.DWORD

hid.HidD_GetFeature.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetFeature.restype = wintypes.BOOLEAN
hid.HidD_SetFeature.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_SetFeature.restype = wintypes.BOOLEAN
hid.HidD_GetInputReport.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetInputReport.restype = wintypes.BOOLEAN

TARGETS = {
    "COL01_mouse": "vid_05ac&pid_0278&mi_02&col01",
    "COL02_vendor": "vid_05ac&pid_0278&mi_02&col02",
    "COL03_vendor_kbd": "vid_05ac&pid_0278&mi_01&col03",
    "COL04_vendor_kbd": "vid_05ac&pid_0278&mi_01&col04",
}


def enum_hid_paths():
    setupapi = ctypes.WinDLL("setupapi.dll")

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

    hid.HidD_GetHidGuid.argtypes = [ctypes.POINTER(GUID)]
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


# ============== 路径 A: Feature Report 探测 ==============
def probe_feature(path, label):
    print("\n" + "-" * 78)
    print(" [A] Feature/Input Report 探测: %s" % label)
    print("-" * 78)

    h = kernel32.CreateFileW(
        path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
        None, OPEN_EXISTING, 0, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        err = kernel32.GetLastError()
        # 退化为只读
        h = kernel32.CreateFileW(
            path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE,
            None, OPEN_EXISTING, 0, None)
        if h == INVALID_HANDLE_VALUE or h == 0:
            print("   CreateFile 失败 err=%d" % err)
            return
        print("   (只读方式打开，err=%d 为读写失败)" % err)
    else:
        print("   读写方式打开 OK")

    try:
        # 扫 report id 0x00-0x20 的 feature report
        hits = []
        for rid in range(0x00, 0x21):
            for size in (1024, 512, 256, 128, 64, 32, 16, 8, 4):
                buf = ctypes.create_string_buffer(size)
                buf[0] = rid
                if hid.HidD_GetFeature(h, buf, size):
                    data = buf.raw
                    # 找非全零
                    if any(b != 0 for b in data[1:20]):
                        hits.append((rid, size, data))
                        print("   ✓ GetFeature rid=0x%02X size=%d :" % (rid, size))
                        print("       " + " ".join("%02X" % b for b in data[:32]))
                        break
        if not hits:
            print("   ✗ 所有 report id (0x00-0x20) 的 GetFeature 均无有效数据")

        # 扫 input report
        print("   --- Input Report 轮询 ---")
        ihits = 0
        for rid in range(0x00, 0x21):
            buf = ctypes.create_string_buffer(1024)
            buf[0] = rid
            if hid.HidD_GetInputReport(h, buf, 1024):
                data = buf.raw
                if any(b != 0 for b in data[1:20]):
                    ihits += 1
                    print("   ✓ GetInputReport rid=0x%02X :" % rid)
                    print("       " + " ".join("%02X" % b for b in data[:32]))
                    if ihits >= 5:
                        break
        if ihits == 0:
            print("   ✗ 所有 report id 的 GetInputReport 无有效数据")

    finally:
        kernel32.CloseHandle(h)


# ============== 路径 C: RawInput ==============
WM_INPUT = 0x00FF
RIDEV_INPUTSINK = 0x00000100
RID_INPUT = 0x10000003


class RAWINPUTDEVICE(ctypes.Structure):
    _fields_ = [("usUsagePage", wintypes.USHORT),
                ("usUsage", wintypes.USHORT),
                ("dwFlags", wintypes.DWORD),
                ("hwndTarget", wintypes.HWND)]


class RAWINPUTHEADER(ctypes.Structure):
    _fields_ = [("dwType", wintypes.DWORD),
                ("dwSize", wintypes.DWORD),
                ("hDevice", wintypes.HANDLE),
                ("wParam", wintypes.WPARAM)]


class RAWMOUSE(ctypes.Structure):
    _fields_ = [("usFlags", wintypes.USHORT),
                ("usButtonFlags", wintypes.USHORT),
                ("usButtonData", wintypes.USHORT),
                ("ulRawButtons", wintypes.ULONG),
                ("lLastX", wintypes.LONG),
                ("lLastY", wintypes.LONG),
                ("ulExtraInformation", wintypes.ULONG)]


class RAWHID(ctypes.Structure):
    _fields_ = [("dwSizeHid", wintypes.DWORD),
                ("dwCount", wintypes.DWORD)]


user32.RegisterRawInputDevices.argtypes = [
    ctypes.POINTER(RAWINPUTDEVICE), wintypes.UINT, wintypes.UINT]
user32.RegisterRawInputDevices.restype = wintypes.BOOL
user32.CreateWindowExW.argtypes = [
    wintypes.DWORD, wintypes.LPCWSTR, wintypes.LPCWSTR, wintypes.DWORD,
    ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int,
    wintypes.HWND, wintypes.HMENU, wintypes.HINSTANCE, ctypes.c_void_p]
user32.CreateWindowExW.restype = wintypes.HWND
user32.DefWindowProcW.argtypes = [
    wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
user32.DefWindowProcW.restype = ctypes.c_longlong
user32.RegisterClassW.argtypes = [ctypes.c_void_p]
user32.RegisterClassW.restype = wintypes.ATOM
user32.GetRawInputData.argtypes = [
    wintypes.HANDLE, wintypes.UINT, ctypes.c_void_p,
    ctypes.POINTER(wintypes.UINT), wintypes.UINT]
user32.GetRawInputData.restype = wintypes.UINT
user32.GetMessageW.argtypes = [
    ctypes.POINTER(wintypes.MSG), wintypes.HWND, wintypes.UINT, wintypes.UINT]
user32.GetMessageW.restype = wintypes.BOOL


class WNDCLASS(ctypes.Structure):
    _fields_ = [("style", wintypes.UINT),
                ("lpfnWndProc", ctypes.WINFUNCTYPE(
                    ctypes.c_longlong, wintypes.HWND, wintypes.UINT,
                    wintypes.WPARAM, wintypes.LPARAM)),
                ("cbClsExtra", ctypes.c_int),
                ("cbWndExtra", ctypes.c_int),
                ("hInstance", wintypes.HINSTANCE),
                ("hIcon", wintypes.HANDLE),
                ("hCursor", wintypes.HANDLE),
                ("hbrBackground", wintypes.HANDLE),
                ("lpszMenuName", wintypes.LPCWSTR),
                ("lpszClassName", wintypes.LPCWSTR)]


rawinput_stats = {"total": 0, "by_size": {}, "samples": []}


def rawinput_thread(duration):
    """注册 RawInput 监听所有 HID 设备，统计收到的报文"""
    hinst = kernel32.GetModuleHandleW(None)

    def wndproc(hwnd, msg, wparam, lparam):
        if msg == WM_INPUT:
            try:
                header = RAWINPUTHEADER()
                sz = wintypes.UINT(ctypes.sizeof(header))
                user32.GetRawInputData(
                    ctypes.cast(lparam, wintypes.HANDLE), RID_INPUT,
                    ctypes.byref(header), ctypes.byref(sz),
                    ctypes.sizeof(RAWINPUTHEADER))
                if header.dwType == 2:  # RIM_TYPEHID
                    raw = ctypes.create_string_buffer(header.dwSize)
                    sz2 = wintypes.UINT(header.dwSize)
                    user32.GetRawInputData(
                        ctypes.cast(lparam, wintypes.HANDLE), RID_INPUT,
                        raw, ctypes.byref(sz2), ctypes.sizeof(RAWINPUTHEADER))
                    hid_hdr = RAWHID.from_buffer(raw, ctypes.sizeof(RAWINPUTHEADER))
                    total = hid_hdr.dwSizeHid * hid_hdr.dwCount
                    payload_off = ctypes.sizeof(RAWINPUTHEADER) + ctypes.sizeof(RAWHID)
                    payload = raw.raw[payload_off:payload_off + total]

                    rawinput_stats["total"] += 1
                    key = (hid_hdr.dwSizeHid, hid_hdr.dwCount)
                    rawinput_stats["by_size"][key] = \
                        rawinput_stats["by_size"].get(key, 0) + 1
                    if len(rawinput_stats["samples"]) < 30:
                        rawinput_stats["samples"].append(payload[:64])
            except Exception as e:
                pass
            return 0
        return user32.DefWindowProcW(hwnd, msg, wparam, lparam)

    WNDPROC = ctypes.WINFUNCTYPE(
        ctypes.c_longlong, wintypes.HWND, wintypes.UINT,
        wintypes.WPARAM, wintypes.LPARAM)
    proc = WNDPROC(wndproc)

    wc = WNDCLASS()
    wc.lpfnWndProc = proc
    wc.hInstance = hinst
    wc.lpszClassName = "TpProbeRawInput"
    user32.RegisterClassW(ctypes.byref(wc))

    hwnd = user32.CreateWindowExW(
        0, "TpProbeRawInput", "probe", 0, 0, 0, 0, 0,
        None, None, hinst, None)
    if not hwnd:
        print("   !! 创建窗口失败 err=%d" % kernel32.GetLastError())
        return

    # 注册：usagePage=0 usage=0 表示所有 HID 设备
    rid = RAWINPUTDEVICE()
    rid.usUsagePage = 0x01
    rid.usUsage = 0x02  # mouse
    rid.dwFlags = RIDEV_INPUTSINK
    rid.hwndTarget = hwnd
    ok = user32.RegisterRawInputDevices(ctypes.byref(rid), 1, ctypes.sizeof(rid))
    print("   注册 mouse RawInput: %s" % ("OK" if ok else
          "失败 err=%d" % kernel32.GetLastError()))

    # vendor-defined 0xFF00
    rid2 = RAWINPUTDEVICE()
    rid2.usUsagePage = 0xFF00
    rid2.usUsage = 0x01
    rid2.dwFlags = RIDEV_INPUTSINK
    rid2.hwndTarget = hwnd
    ok2 = user32.RegisterRawInputDevices(ctypes.byref(rid2), 1, ctypes.sizeof(rid2))
    print("   注册 0xFF00 RawInput: %s" % ("OK" if ok2 else
          "失败 err=%d" % kernel32.GetLastError()))

    t_end = time.time() + duration
    msg = wintypes.MSG()
    while time.time() < t_end:
        # PM_REMOVE = 1
        if user32.PeekMessageW(ctypes.byref(msg), hwnd, 0, 0, 1):
            user32.TranslateMessage(ctypes.byref(msg))
            user32.DispatchMessageW(ctypes.byref(msg))
        else:
            time.sleep(0.005)


user32.PeekMessageW.argtypes = [
    ctypes.POINTER(wintypes.MSG), wintypes.HWND, wintypes.UINT, wintypes.UINT,
    wintypes.UINT]
user32.PeekMessageW.restype = wintypes.BOOL
user32.TranslateMessage.argtypes = [ctypes.POINTER(wintypes.MSG)]
user32.DispatchMessageW.argtypes = [ctypes.POINTER(wintypes.MSG)]
user32.DispatchMessageW.restype = ctypes.c_longlong
kernel32.GetModuleHandleW.argtypes = [wintypes.LPCWSTR]
kernel32.GetModuleHandleW.restype = wintypes.HMODULE


def main():
    duration = 25
    if len(sys.argv) > 1:
        try:
            duration = int(sys.argv[1])
        except ValueError:
            pass

    print("=" * 78)
    print(" Apple SPI Trackpad 多通道探测 v3")
    print("=" * 78)

    paths = enum_hid_paths()
    print("枚举到 %d 个 HID 接口" % len(paths))

    matched = {}
    for label, sub in TARGETS.items():
        for p in paths:
            if sub in p.lower():
                matched[label] = p
                break

    print()
    for label, p in matched.items():
        print("  %-20s -> %s" % (label, p[:60] + "..."))

    # A: feature probe
    for label in ("COL02_vendor", "COL01_mouse"):
        if label in matched:
            probe_feature(matched[label], label)

    # C: rawinput
    print()
    print("=" * 78)
    print(" [C] RawInput 监听  (%d 秒，请同时在触控板上滑动)" % duration)
    print("=" * 78)

    t = threading.Thread(target=rawinput_thread, args=(duration,))
    t.daemon = True
    t.start()

    # 进度提示
    for i in range(duration):
        time.sleep(1)
        if i % 5 == 4:
            print("   ... %d 秒，收到的 HID 报文: %d" % (i + 1, rawinput_stats["total"]))

    t.join(timeout=3)

    print()
    print("   RawInput 总报文: %d" % rawinput_stats["total"])
    print("   按 (dwSizeHid, dwCount) 分布: %s" % rawinput_stats["by_size"])
    print("   样本 (前 30 条, 各 64 字节):")
    for i, s in enumerate(rawinput_stats["samples"][:30]):
        print("     #%-3d %s" % (i, " ".join("%02X" % b for b in s[:40])))

    print()
    print("=" * 78)
    print(" 结论")
    print("=" * 78)
    big = [k for k in rawinput_stats["by_size"] if k[0] >= 40]
    if big:
        print("  ✅ RawInput 收到大报文 %s → 存在多指数据通道" % big)
    elif rawinput_stats["total"] > 0:
        print("  ⚠️  只收到小报文 %s" % list(rawinput_stats["by_size"].keys()))
    else:
        print("  ❌ RawInput 无任何 HID 报文")


if __name__ == "__main__":
    main()
