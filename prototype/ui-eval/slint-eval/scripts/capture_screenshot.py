"""Capture the WuGesture Slint sample window to a BMP file (stdlib only).

This is only a local visual-inspection helper for the evaluation. It uses Win32
GDI via ctypes so that no third-party Python packages are required.
"""
import ctypes
import ctypes.wintypes as wt
import struct
import subprocess
import sys
import time
import zlib

user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
try:
    user32.SetProcessDPIAware()
except Exception:
    pass


class RECT(ctypes.Structure):
    _fields_ = [("left", ctypes.c_long), ("top", ctypes.c_long),
                ("right", ctypes.c_long), ("bottom", ctypes.c_long)]


def find_window(title):
    hwnd = user32.FindWindowW(None, title)
    return hwnd


def write_png(path, w, h, bgra):
    stride = w * 4
    rows = bytearray()
    for y in range(h):
        row = bgra[y * stride:(y + 1) * stride]
        rgb = bytearray(w * 3)
        rgb[0::3] = row[2::4]
        rgb[1::3] = row[1::4]
        rgb[2::3] = row[0::4]
        rows.append(0)  # filter type: None
        rows.extend(rgb)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(rows), 6))
    png += chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(png)


def capture_region(x, y, w, h, out_path):
    hdc = user32.GetDC(0)
    memdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(memdc, bmp)
    SRCCOPY = 0x00CC0020
    CAPTUREBLT = 0x40000000
    gdi32.BitBlt(memdc, 0, 0, w, h, hdc, x, y, SRCCOPY | CAPTUREBLT)

    bi = struct.pack("<IiiHHIIiiII", 40, w, -h, 1, 32, 0, w * h * 4, 0, 0, 0, 0)
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(memdc, bmp, 0, h, buf, bi, 0)
    if out_path.lower().endswith(".png"):
        write_png(out_path, w, h, buf.raw)
    else:
        with open(out_path, "wb") as f:
            f.write(struct.pack("<2sIHHI", b"BM", 54 + len(buf.raw), 0, 0, 54))
            f.write(bi)
            f.write(buf.raw)

    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(memdc)
    user32.ReleaseDC(0, hdc)


def main():
    if len(sys.argv) < 3:
        print("usage: capture_screenshot.py <exe> <out.bmp> [delay_ms] [extra args...]")
        return 2
    exe, out = sys.argv[1], sys.argv[2]
    delay_ms = int(sys.argv[3]) if len(sys.argv) > 3 else 2500
    extra = sys.argv[4:]
    proc = subprocess.Popen([exe] + extra, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    try:
        time.sleep(delay_ms / 1000.0)
        hwnd = find_window("WuGesture Slint Eval")
        if hwnd:
            rect = RECT()
            user32.GetWindowRect(hwnd, ctypes.byref(rect))
            x, y = rect.left, rect.top
            w, h = rect.right - rect.left, rect.bottom - rect.top
            print(f"window hwnd=0x{hwnd:X} rect=({x},{y},{w},{h})")
        else:
            x = y = 0
            w = user32.GetSystemMetrics(0)
            h = user32.GetSystemMetrics(1)
            print(f"window not found; capturing primary screen {w}x{h}")
        capture_region(x, y, w, h, out)
        print(f"saved {out}")
    finally:
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=3)
            except subprocess.TimeoutExpired:
                proc.kill()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
