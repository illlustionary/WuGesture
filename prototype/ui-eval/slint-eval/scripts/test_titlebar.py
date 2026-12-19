"""Functional smoke test for the custom title bar buttons (minimize/maximize/close).

Clicks the Slint-drawn title bar buttons by posting WM_LBUTTONDOWN/WM_LBUTTONUP to
the sample window at physical client coordinates and checks Win32 window state.
This does NOT test drag/resize or native system-menu behavior.
"""
import ctypes
import ctypes.wintypes as wt
import subprocess
import sys
import time

user32 = ctypes.windll.user32
user32.SetProcessDPIAware()
WM_LBUTTONDOWN = 0x0201
WM_LBUTTONUP = 0x0202
MK_LBUTTON = 0x0001


MOUSEEVENTF_LEFTDOWN = 0x0002
MOUSEEVENTF_LEFTUP = 0x0004


def click(hwnd, sx, sy):
    """Real mouse click at physical screen coordinates (moves the cursor briefly)."""
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.15)
    user32.SetCursorPos(int(sx), int(sy))
    time.sleep(0.08)
    user32.mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0)
    time.sleep(0.08)
    user32.mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0)
    time.sleep(0.08)


def rect_of(hwnd):
    """Return client area (screen origin x, y, width, height) in physical pixels."""
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    pt = wt.POINT(0, 0)
    user32.ClientToScreen(hwnd, ctypes.byref(pt))
    return pt.x, pt.y, r.right - r.left, r.bottom - r.top


def main():
    exe = sys.argv[1]
    proc = subprocess.Popen([exe], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        time.sleep(2.0)
        hwnd = user32.FindWindowW(None, "WuGesture Slint Eval")
        if not hwnd:
            print("FAIL: window not found")
            return 1
        ox, oy, w, h = rect_of(hwnd)
        scale = 1.25  # this host: 96 DPI * 1.25
        y = int(23 * scale)
        x_min = int((w / scale - 120) * scale)
        x_max = int((w / scale - 74) * scale)
        x_close = int((w / scale - 28) * scale)
        print(f"hwnd=0x{hwnd:X} client=({ox},{oy},{w},{h}) clicks: min=({x_min},{y}) max=({x_max},{y}) close=({x_close},{y})")

        # 1) Drag the empty title-bar area using WindowMoveArea.
        drag_x, drag_y = ox + int(420 * scale), oy + y
        user32.SetForegroundWindow(hwnd)
        time.sleep(0.15)
        user32.SetCursorPos(int(drag_x), int(drag_y))
        time.sleep(0.08)
        user32.mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0)
        time.sleep(0.10)
        for step in range(1, 11):
            user32.SetCursorPos(int(drag_x + 12 * step), int(drag_y + 5 * step))
            time.sleep(0.02)
        time.sleep(0.08)
        user32.mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0)
        time.sleep(0.4)
        ox2, oy2, w2, h2 = rect_of(hwnd)
        moved = abs(ox2 - ox) >= 60 or abs(oy2 - oy) >= 25
        print(f"after title-bar drag: client origin moved from ({ox},{oy}) to ({ox2},{oy2}); moved={moved}")
        ox, oy, w, h = rect_of(hwnd)

        # 2) Minimize button.
        click(hwnd, ox + x_min, oy + y)
        time.sleep(0.6)
        minimized = bool(user32.IsIconic(hwnd))
        print(f"after minimize click: IsIconic={minimized}")
        user32.ShowWindow(hwnd, 9)  # SW_RESTORE
        time.sleep(0.7)
        ox, oy, w, h = rect_of(hwnd)

        click(hwnd, ox + x_max, oy + y)
        time.sleep(0.7)
        maximized = bool(user32.IsZoomed(hwnd))
        r2 = rect_of(hwnd)
        print(f"after maximize click: IsZoomed={maximized} client=({r2[0]},{r2[1]},{r2[2]},{r2[3]})")

        ox2, oy2, w2, h2 = r2
        x_max2 = int((w2 / scale - 74) * scale)
        click(hwnd, ox2 + x_max2, oy2 + y)
        time.sleep(0.7)
        restored = not bool(user32.IsZoomed(hwnd))
        print(f"after second maximize click (restore): IsZoomed={not restored}")

        # Close button position relative to the restored client width.
        ox3, oy3, w3, h3 = rect_of(hwnd)
        click(hwnd, ox3 + int((w3 / scale - 28) * scale), oy3 + y)
        try:
            code = proc.wait(timeout=4)
            print(f"after close click: process exited code={code}")
            closed = True
        except subprocess.TimeoutExpired:
            print("after close click: process still running")
            closed = False

        ok = moved and minimized and maximized and restored and closed
        print("RESULT", "PASS" if ok else "FAIL")
        return 0 if ok else 1
    finally:
        user32.mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0)
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=2)
            except subprocess.TimeoutExpired:
                proc.kill()


if __name__ == "__main__":
    raise SystemExit(main())
