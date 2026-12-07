# -*- coding: utf-8 -*-
"""
Apple SPI Trackpad 原始报文抓取器 v2
修正：正确的 OVERLAPPED 读取（CreateEvent + WaitForSingleObject + GetOverlappedResult）

目标：HID\VID_05AC&PID_0278&MI_02&COL02 (vendor-defined, IN report 1024 bytes)
"""
import ctypes
from ctypes import wintypes
import sys
import time
import struct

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

TARGET_SUBSTR = "vid_05ac&pid_0278&mi_02&col02"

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
kernel32.ResetEvent.restype = wintypes.BOOL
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
kernel32.CancelIoEx.restype = wintypes.BOOLEAN
kernel32.GetLastError.argtypes = []
kernel32.GetLastError.restype = wintypes.DWORD


class OVERLAPPED(ctypes.Structure):
    _fields_ = [
        ("Internal", ctypes.c_void_p),
        ("InternalHigh", ctypes.c_void_p),
        ("Offset", wintypes.DWORD),
        ("OffsetHigh", wintypes.DWORD),
        ("hEvent", wintypes.HANDLE),
    ]


def find_target_path():
    hid = ctypes.WinDLL("hid.dll")
    setupapi = ctypes.WinDLL("setupapi.dll")

    class GUID(ctypes.Structure):
        _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD),
                    ("Data3", wintypes.WORD), ("Data4", ctypes.c_ubyte * 8)]

    class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
        _fields_ = [("cbSize", wintypes.DWORD),
                    ("InterfaceClassGuid", GUID),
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

    idx = 0
    found = None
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
        path = ctypes.wstring_at(ctypes.addressof(buf) + 4)
        if TARGET_SUBSTR in path.lower():
            found = path
            break

    setupapi.SetupDiDestroyDeviceInfoList(devinfo)
    return found


HEADER_LEN = 46
FINGER_LEN = 30


def parse_packet(data):
    if len(data) < 12:
        return None, []
    info = {
        "type": data[0], "clicked": data[1], "b2": data[2],
        "is_finger": data[3], "b4": data[4], "b5": data[5],
        "finger_data_len": data[6], "b7": data[7],
        "finger_number": data[8], "clicked2": data[9],
        "state": data[10], "state2": data[11],
    }
    n = info["finger_data_len"] // FINGER_LEN
    if n == 0:
        n = info["finger_number"]
    n = min(n, 10)

    fingers = []
    for i in range(n):
        off = HEADER_LEN + i * FINGER_LEN
        if off + FINGER_LEN > len(data):
            break
        u16 = struct.unpack_from("<16H", data, off)
        fingers.append({
            "raw": u16,
            "orig_x": u16[0], "orig_y": u16[1],
            "x": u16[2], "y": u16[3],
            "h_accel": u16[4], "v_accel": u16[5],
            "tool_major": u16[6], "tool_minor": u16[7],
            "orientation": u16[8],
            "touch_major": u16[9], "touch_minor": u16[10],
            "pressure": u16[11],
        })
    info["parsed_n"] = len(fingers)
    return info, fingers


def main():
    duration = 30
    raw_dump = False
    for a in sys.argv[1:]:
        if a == "raw":
            raw_dump = True
        else:
            try:
                duration = int(a)
            except ValueError:
                pass

    path = find_target_path()
    if not path:
        print("!! 找不到目标设备")
        return 1

    print("=" * 78)
    print(" Apple SPI Trackpad 原始报文抓取 v2")
    print("=" * 78)
    print("路径: %s" % path)
    print("时长: %d 秒   raw: %s" % (duration, raw_dump))
    print()
    print(">>> 现在请在触控板上滑动：单指 / 双指 / 三指上下左右 / 四指左右 <<<")
    print()

    h = kernel32.CreateFileW(
        path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, None,
        OPEN_EXISTING, FILE_FLAG_OVERLAPPED, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        err = kernel32.GetLastError()
        print("!! CreateFile 失败 err=%d %s" % (
            err, "(访问被拒绝，需管理员权限)" if err == 5 else ""))
        return 1
    print("句柄已打开 OK")

    ev = kernel32.CreateEventW(None, True, False, None)
    if not ev:
        print("!! CreateEvent 失败")
        kernel32.CloseHandle(h)
        return 1

    BUF = 8192
    buf = ctypes.create_string_buffer(BUF)
    nread = wintypes.DWORD(0)

    t_end = time.time() + duration
    pkt_count = 0
    max_fingers = 0
    seen = {}
    sizes = {}
    pending_n = 0
    errs = {}
    printed_raw = 0
    last_print = 0.0

    try:
        while time.time() < t_end:
            kernel32.ResetEvent(ev)
            ov = OVERLAPPED()
            ov.hEvent = ev
            nread.value = 0

            ok = kernel32.ReadFile(h, buf, BUF, ctypes.byref(nread), ctypes.byref(ov))
            if not ok:
                err = kernel32.GetLastError()
                if err != ERROR_IO_PENDING:
                    errs[err] = errs.get(err, 0) + 1
                    if err == 6:
                        print("!! 句柄失效，停止")
                        break
                    time.sleep(0.01)
                    continue

                w = kernel32.WaitForSingleObject(ev, 200)
                if w == WAIT_TIMEOUT:
                    pending_n += 1
                    continue
                if w != WAIT_OBJECT_0:
                    errs["wait_%d" % w] = errs.get("wait_%d" % w, 0) + 1
                    continue

                if not kernel32.GetOverlappedResult(h, ctypes.byref(ov),
                                                    ctypes.byref(nread), False):
                    err = kernel32.GetLastError()
                    errs["ovr_%d" % err] = errs.get("ovr_%d" % err, 0) + 1
                    continue

            size = nread.value
            if size == 0:
                time.sleep(0.002)
                continue

            data = buf.raw[:size]
            pkt_count += 1
            sizes[size] = sizes.get(size, 0) + 1

            info, fingers = parse_packet(data)
            if info is None:
                continue

            nf = info["parsed_n"]
            seen[nf] = seen.get(nf, 0) + 1
            if nf > max_fingers:
                max_fingers = nf
                print("  ★ %d 根手指  size=%d  hdr: type=%d clk=%d isFinger=%d "
                      "fdl=%d fnum=%d state=0x%02X" % (
                          nf, size, info["type"], info["clicked"],
                          info["is_finger"], info["finger_data_len"],
                          info["finger_number"], info["state"]))

            if raw_dump and printed_raw < 40:
                printed_raw += 1
                print("--- pkt #%d size=%d ---" % (pkt_count, size))
                print("  hdr[0:12]  : " + " ".join("%02X" % b for b in data[:12]))
                print("  hdr[12:46] : " + " ".join("%02X" % b for b in data[12:46]))
                for i, f in enumerate(fingers):
                    print("  f%d raw : %s" % (i, " ".join("%04X" % v for v in f["raw"])))
                    print("      x=%-6d y=%-6d press=%-5d tmaj=%-6d tmin=%-6d" % (
                        f["x"], f["y"], f["pressure"], f["touch_major"], f["touch_minor"]))
            elif not raw_dump:
                now = time.time()
                if now - last_print > 0.5 and fingers:
                    last_print = now
                    s = "  [%d指] " % nf
                    for i, f in enumerate(fingers[:5]):
                        s += "(%d,%d p=%d) " % (f["x"], f["y"], f["pressure"])
                    print(s)

    except KeyboardInterrupt:
        print("\n中断")
    finally:
        kernel32.CancelIoEx(h, None)
        kernel32.CloseHandle(ev)
        kernel32.CloseHandle(h)

    print()
    print("=" * 78)
    print(" 统计")
    print("=" * 78)
    print("  成功报文数 : %d" % pkt_count)
    print("  IO pending 超时次数 : %d" % pending_n)
    print("  错误分布   : %s" % errs)
    print("  报文长度分布 : %s" % dict(sorted(sizes.items())))
    print("  手指数分布   : %s" % dict(sorted(seen.items())))
    print("  最大手指数   : %d" % max_fingers)
    print()

    if max_fingers >= 3:
        print("  ✅ 读到多指原始数据 → 免驱方案可行")
    elif pkt_count > 0:
        print("  ⚠️  读到数据但最多 %d 指" % max_fingers)
    else:
        print("  ❌ 未抓到报文")
        if pending_n > 0 and pkt_count == 0:
            print("     (全部 pending 超时 → 该 collection 可能不发数据，"
                  "或需要先 SET_FEATURE 激活)")

    return 0


if __name__ == "__main__":
    sys.exit(main())
