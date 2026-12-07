# -*- coding: utf-8 -*-
r"""
Apple SPI Trackpad 握手实测 v4

已知（来自 mac-precision-touchpad/src/AmtPtpDeviceSpiKm）：
  SPI_TRACKPAD_FINGER (30 bytes, 15 x SHORT):
     0 OriginalX   1 OriginalY   2 X   3 Y
     4 HorizAccel  5 VertAccel
     6 ToolMajor   7 ToolMinor   8 Orientation
     9 TouchMajor 10 TouchMinor 11 Rsvd1 12 Rsvd2
    13 Pressure   14 Rsvd3
  SPI_TRACKPAD_PACKET:
     0  PacketType
     1  ClickOccurred
     2-6  Reserved0[5]
     7  IsFinger
     8-23 Reserved1[16]
     24 FingerDataLength
     25-29 Reserved2[5]
     30 NumOfFingers
     31 ClickOccurred2
     32 State1
     33 State2
     34 State3
     35 Padding
     36-45 Reserved3[10]
     46 Fingers[10]
  握手：SET_FEATURE reportId=2, payload = { BusLocation=2, Status=1 }
  目标：COL01 (mouse collection)
  MacBookPro14,3 (PID 0x0278) 坐标范围: X[-7456,7976] Y[-163,9283]

本脚本：
  1) 尝试以各种方式打开 COL01 并发送握手
  2) 若成功，在 COL02 上读取数据并按上述结构解析
"""
import ctypes
from ctypes import wintypes
import sys
import time
import struct

kernel32 = ctypes.WinDLL("kernel32")
hid = ctypes.WinDLL("hid.dll")

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
FILE_SHARE_READ = 0x1
FILE_SHARE_WRITE = 0x2
OPEN_EXISTING = 3
FILE_FLAG_OVERLAPPED = 0x40000000
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value
ERROR_IO_PENDING = 997
WAIT_OBJECT_0 = 0
WAIT_TIMEOUT = 258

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
kernel32.CancelIoEx.restype = wintypes.BOOLEAN
kernel32.GetLastError.argtypes = []
kernel32.GetLastError.restype = wintypes.DWORD

hid.HidD_SetFeature.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_SetFeature.restype = wintypes.BOOLEAN
hid.HidD_GetFeature.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.ULONG]
hid.HidD_GetFeature.restype = wintypes.BOOLEAN


class OVERLAPPED(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_void_p), ("InternalHigh", ctypes.c_void_p),
                ("Offset", wintypes.DWORD), ("OffsetHigh", wintypes.DWORD),
                ("hEvent", wintypes.HANDLE)]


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


# ============ 协议常量（来自驱动源码） ============
HEADER_LEN = 46
FINGER_LEN = 30
HID_REPORTID_MOUSE = 2
XMIN, XMAX, YMIN, YMAX = -7456, 7976, -163, 9283


def parse_spi_packet(data):
    """按 SPI_TRACKPAD_PACKET 结构精确解析"""
    if len(data) < HEADER_LEN:
        return None, []

    p = {
        "packet_type": data[0],
        "click": data[1],
        "is_finger": data[7],
        "finger_data_len": data[24],
        "num_fingers": data[30],
        "click2": data[31],
        "state1": data[32],
        "state2": data[33],
        "state3": data[34],
    }
    n = min(p["num_fingers"], 10)
    fingers = []
    for i in range(n):
        off = HEADER_LEN + i * FINGER_LEN
        if off + FINGER_LEN > len(data):
            break
        s = struct.unpack_from("<15h", data, off)
        fingers.append({
            "orig_x": s[0], "orig_y": s[1], "x": s[2], "y": s[3],
            "h_accel": s[4], "v_accel": s[5],
            "tool_major": s[6], "tool_minor": s[7],
            "orientation": s[8],
            "touch_major": s[9], "touch_minor": s[10],
            "pressure": s[13],
            "raw": s,
        })
    p["parsed_n"] = len(fingers)
    return p, fingers


def try_handshake(col01_path):
    """尝试所有方式打开 COL01 并发送 SET_FEATURE 握手"""
    print()
    print("=" * 78)
    print(" [握手] 向 COL01 (mouse collection) 发送 SET_FEATURE")
    print("=" * 78)
    print(" 目标: %s" % col01_path[:70])
    print(" 报文: reportId=0x%02X  payload=[BusLocation=2, Status=1]" %
          HID_REPORTID_MOUSE)
    print()

    # 尝试多种访问方式
    attempts = [
        ("READ|WRITE  no-share", GENERIC_READ | GENERIC_WRITE, 0),
        ("READ|WRITE  share-RW", GENERIC_READ | GENERIC_WRITE,
         FILE_SHARE_READ | FILE_SHARE_WRITE),
        ("WRITE-only  no-share", GENERIC_WRITE, 0),
        ("WRITE-only  share-RW", GENERIC_WRITE,
         FILE_SHARE_READ | FILE_SHARE_WRITE),
        ("READ-only   share-RW", GENERIC_READ,
         FILE_SHARE_READ | FILE_SHARE_WRITE),
        ("0-access    share-RW", 0, FILE_SHARE_READ | FILE_SHARE_WRITE),
    ]

    for name, access, share in attempts:
        h = kernel32.CreateFileW(col01_path, access, share, None,
                                 OPEN_EXISTING, 0, None)
        if h == INVALID_HANDLE_VALUE or h == 0:
            err = kernel32.GetLastError()
            print("  ✗ %-22s 打开失败 err=%d%s" % (
                name, err, " (拒绝访问)" if err == 5 else
                " (共享冲突)" if err == 32 else ""))
            continue

        print("  ✓ %-22s 打开成功" % name)

        # 发送握手：reportId + 2 字节 payload
        try:
            for size in (3, 255, 8):
                buf = ctypes.create_string_buffer(size)
                buf[0] = HID_REPORTID_MOUSE
                buf[1] = 2   # BusLocation
                buf[2] = 1   # Status = enable
                ok = hid.HidD_SetFeature(h, buf, size)
                if ok:
                    print("      ★ SetFeature 成功! size=%d" % size)
                    return True, h
                else:
                    err = kernel32.GetLastError()
                    print("      · size=%-4d 失败 err=%d" % (size, err))
        finally:
            pass

        kernel32.CloseHandle(h)

    return False, None


def read_col02(path, duration, handshake_ok):
    print()
    print("=" * 78)
    print(" [读取] COL02 数据流  (%d 秒)" % duration)
    print("=" * 78)
    if not handshake_ok:
        print(" ⚠️  握手未成功，仍尝试读取（可能无数据）")
    print()
    print(" >>> 请现在在触控板上滑动：单指 / 双指 / 三指上下左右 / 四指左右 <<<")
    print()

    h = kernel32.CreateFileW(path, GENERIC_READ,
                             FILE_SHARE_READ | FILE_SHARE_WRITE, None,
                             OPEN_EXISTING, FILE_FLAG_OVERLAPPED, None)
    if h == INVALID_HANDLE_VALUE or h == 0:
        print(" !! 打开 COL02 失败 err=%d" % kernel32.GetLastError())
        return

    ev = kernel32.CreateEventW(None, True, False, None)
    BUF = 8192
    buf = ctypes.create_string_buffer(BUF)
    nread = wintypes.DWORD(0)

    t_end = time.time() + duration
    pkt = 0
    maxf = 0
    seen = {}
    sizes = {}
    pending = 0
    printed = 0
    last = 0.0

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
                        print(" !! 句柄失效")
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
            pkt += 1
            sizes[size] = sizes.get(size, 0) + 1
            info, fingers = parse_spi_packet(data)
            if info is None:
                continue

            nf = info["parsed_n"]
            seen[nf] = seen.get(nf, 0) + 1
            if nf > maxf:
                maxf = nf
                print("  ★ %d 指  size=%d  type=%d click=%d isFinger=%d "
                      "fdl=%d numF=%d state1=0x%02X state2=0x%02X state3=0x%02X" % (
                          nf, size, info["packet_type"], info["click"],
                          info["is_finger"], info["finger_data_len"],
                          info["num_fingers"], info["state1"], info["state2"],
                          info["state3"]))

            if printed < 25:
                printed += 1
                print("  --- pkt#%d size=%d ---" % (pkt, size))
                print("     hdr: " + " ".join("%02X" % b for b in data[:HEADER_LEN]))
                for i, f in enumerate(fingers):
                    print("     f%d: x=%-7d y=%-7d press=%-5d tMaj=%-6d tMin=%-6d "
                          "toolMaj=%-5d ori=%-6d" % (
                              i, f["x"], f["y"], f["pressure"], f["touch_major"],
                              f["touch_minor"], f["tool_major"], f["orientation"]))
            else:
                now = time.time()
                if now - last > 0.4 and fingers:
                    last = now
                    s = "  [%d指] " % nf
                    for f in fingers[:4]:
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
    print(" 结果")
    print("=" * 78)
    print("  报文数       : %d" % pkt)
    print("  pending 超时 : %d" % pending)
    print("  长度分布     : %s" % dict(sorted(sizes.items())))
    print("  手指数分布   : %s" % dict(sorted(seen.items())))
    print("  最大手指数   : %d" % maxf)
    print()
    if maxf >= 3:
        print("  ✅✅ 多指原始数据可读！免驱方案成立")
    elif pkt > 0:
        print("  ⚠️  有数据但最多 %d 指" % maxf)
    else:
        print("  ❌ 无数据")


def main():
    duration = 25
    if len(sys.argv) > 1:
        try:
            duration = int(sys.argv[1])
        except ValueError:
            pass

    print("=" * 78)
    print(" Apple SPI Trackpad 握手实测 v4")
    print("=" * 78)
    print(" 本机: MacBookPro14,3  PID=0x0278  (Family 3b)")
    print(" 坐标范围: X[%d, %d]  Y[%d, %d]" % (XMIN, XMAX, YMIN, YMAX))
    print()

    paths = enum_hid_paths()
    col01 = col02 = None
    for p in paths:
        low = p.lower()
        if "vid_05ac&pid_0278&mi_02&col01" in low:
            col01 = p
        elif "vid_05ac&pid_0278&mi_02&col02" in low:
            col02 = p

    if not col01 or not col02:
        print("!! 找不到目标设备")
        return 1

    print(" COL01: %s" % col01[:70])
    print(" COL02: %s" % col02[:70])

    ok, h = try_handshake(col01)
    if ok and h:
        # 保持句柄打开一小会儿
        time.sleep(0.3)
        kernel32.CloseHandle(h)

    read_col02(col02, duration, ok)
    return 0


if __name__ == "__main__":
    sys.exit(main())
