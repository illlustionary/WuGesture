//! Layered trail overlay window and on-demand frame scheduler.
//!
//! Window properties:
//!   * style (when visible): WS_POPUP | WS_VISIBLE
//!   * ex-style: WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE
//!   * shown with ShowWindow(SW_SHOWNOACTIVATE), hidden with ShowWindow(SW_HIDE)
//!   * pixels are written to a top-down 32bpp premultiplied BGRA DIB section that is
//!     lazily allocated on the first visible frame, then pushed with UpdateLayeredWindow.
//!
//! Frame scheduling:
//!   * pointer events only set `dirty` and arm a 16 ms timer;
//!   * a timer tick either renders one coalesced frame (tracking + dirty), renders a
//!     fade frame, or stops the timer when there is nothing to draw;
//!   * stationary pointer => timer stops => 0 frames; hidden overlay => 0 frames and
//!     no timer.

use std::ffi::c_void;
use std::mem::size_of;
use std::ptr;
use std::sync::atomic::Ordering;

use windows::core::PCWSTR;
use windows::Win32::Foundation::{
    COLORREF, HINSTANCE, HWND, LPARAM, LRESULT, POINT, SIZE, WPARAM,
};
use windows::Win32::Graphics::Gdi::{
    AC_SRC_ALPHA, AC_SRC_OVER, BI_RGB, BITMAPINFO, BITMAPINFOHEADER, BLENDFUNCTION, CreateCompatibleDC,
    CreateDIBSection, DeleteDC, DeleteObject, DIB_RGB_COLORS, GetDC, HBRUSH, HDC,
    HGDIOBJ, RGBQUAD, ReleaseDC, SelectObject,
};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::UI::WindowsAndMessaging::{
    CreateWindowExW, DefWindowProcW, DestroyWindow, GetForegroundWindow, GetSystemMetrics,
    GetWindowLongPtrW, HCURSOR, HICON, KillTimer, PostQuitMessage, RegisterClassExW,
    SetTimer, SetWindowLongPtrW,
    ShowWindow, UnregisterClassW, UpdateLayeredWindow, WNDCLASSEXW, WNDCLASS_STYLES,
    WS_EX_LAYERED, WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, WS_EX_TOPMOST, WS_EX_TRANSPARENT, WS_POPUP,
    WS_VISIBLE, SW_HIDE, SW_SHOWNOACTIVATE, GWLP_USERDATA, GWL_EXSTYLE, GWL_STYLE,
    SM_CXVIRTUALSCREEN, SM_CYVIRTUALSCREEN, SM_XVIRTUALSCREEN, SM_YVIRTUALSCREEN, ULW_ALPHA,
    WM_APP, WM_DESTROY, WM_TIMER,
};

use crate::config::{Config, FADE_MS, FRAME_INTERVAL_MS, WATCHDOG_MS};
use crate::gesture::{format_dirs, GestureTracker};
use crate::shared::{qpc_now, shared, HookEventKind};

pub const WM_APP_EVENT: u32 = WM_APP + 1;
pub const WM_APP_CLOSE: u32 = WM_APP + 2;
pub const WM_APP_WATCHDOG: u32 = WM_APP + 3;

pub const TIMER_FRAME: usize = 1;
pub const TIMER_QUIT: usize = 2;

const CLASS_NAME: &str = "WuGestureCoreProtoOverlay";
const WINDOW_TITLE: &str = "WuGesture Core Proto Overlay";
const MAX_TRAIL_POINTS: usize = 8192;

// Trail look: premultiplied-safe two-pass stroke (wide soft glow + thin bright core).
const GLOW_RGB: [f32; 3] = [45.0, 165.0, 255.0];
const GLOW_RADIUS: f32 = 10.0;
const GLOW_ALPHA: f32 = 0.20;
const CORE_RGB: [f32; 3] = [235.0, 250.0, 255.0];
const CORE_RADIUS: f32 = 2.6;
const CORE_ALPHA: f32 = 0.95;

#[derive(Clone, Copy, Debug)]
pub struct ScreenBounds {
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
}

pub fn virtual_screen_bounds() -> Result<ScreenBounds, String> {
    unsafe {
        let b = ScreenBounds {
            x: GetSystemMetrics(SM_XVIRTUALSCREEN),
            y: GetSystemMetrics(SM_YVIRTUALSCREEN),
            w: GetSystemMetrics(SM_CXVIRTUALSCREEN),
            h: GetSystemMetrics(SM_CYVIRTUALSCREEN),
        };
        if b.w <= 0 || b.h <= 0 {
            return Err(format!(
                "invalid virtual screen metrics {}x{} at ({},{})",
                b.w, b.h, b.x, b.y
            ));
        }
        Ok(b)
    }
}

pub unsafe fn create_overlay_window(bounds: ScreenBounds) -> Result<HWND, String> {
    let hmod = GetModuleHandleW(None).map_err(|e| format!("GetModuleHandleW failed: {e}"))?;
    let hinst = HINSTANCE(hmod.0);
    let class_w: Vec<u16> = CLASS_NAME.encode_utf16().chain(Some(0)).collect();
    let title_w: Vec<u16> = WINDOW_TITLE.encode_utf16().chain(Some(0)).collect();

    let wc = WNDCLASSEXW {
        cbSize: size_of::<WNDCLASSEXW>() as u32,
        style: WNDCLASS_STYLES(0),
        lpfnWndProc: Some(wnd_proc),
        cbClsExtra: 0,
        cbWndExtra: 0,
        hInstance: hinst,
        hIcon: HICON::default(),
        hCursor: HCURSOR::default(),
        hbrBackground: HBRUSH::default(),
        lpszMenuName: PCWSTR::null(),
        lpszClassName: PCWSTR(class_w.as_ptr()),
        hIconSm: HICON::default(),
    };
    if RegisterClassExW(&wc) == 0 {
        return Err("RegisterClassExW failed".into());
    }

    let ex = window_ex_style_mask();
    // Created hidden (WS_POPUP); showing via ShowWindow(SW_SHOWNOACTIVATE) sets
    // WS_VISIBLE, so the visible style is exactly WS_POPUP | WS_VISIBLE.
    let hwnd = CreateWindowExW(
        ex,
        PCWSTR(class_w.as_ptr()),
        PCWSTR(title_w.as_ptr()),
        WS_POPUP,
        bounds.x,
        bounds.y,
        bounds.w,
        bounds.h,
        None,
        None,
        hinst,
        None,
    )
    .map_err(|e| format!("CreateWindowExW failed: {e}"))?;
    Ok(hwnd)
}

fn window_ex_style_mask() -> windows::Win32::UI::WindowsAndMessaging::WINDOW_EX_STYLE {
    windows::Win32::UI::WindowsAndMessaging::WINDOW_EX_STYLE(
        WS_EX_LAYERED.0
            | WS_EX_TRANSPARENT.0
            | WS_EX_TOOLWINDOW.0
            | WS_EX_TOPMOST.0
            | WS_EX_NOACTIVATE.0,
    )
}

pub unsafe fn unregister_overlay_class() {
    if let Ok(hmod) = GetModuleHandleW(None) {
        let hinst = HINSTANCE(hmod.0);
        let class_w: Vec<u16> = CLASS_NAME.encode_utf16().chain(Some(0)).collect();
        let _ = UnregisterClassW(PCWSTR(class_w.as_ptr()), hinst);
    }
}

pub unsafe fn attach_ui_state(hwnd: HWND, state: *mut UiState) {
    SetWindowLongPtrW(hwnd, GWLP_USERDATA, state as isize);
}

unsafe fn ui_state(hwnd: HWND) -> Option<&'static mut UiState> {
    let p = GetWindowLongPtrW(hwnd, GWLP_USERDATA) as *mut UiState;
    if p.is_null() {
        None
    } else {
        Some(&mut *p)
    }
}

unsafe extern "system" fn wnd_proc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    match msg {
        WM_APP_EVENT => {
            if let Some(state) = ui_state(hwnd) {
                state.handle_hook_events();
            }
            LRESULT(0)
        }
        WM_TIMER => {
            let id = wparam.0;
            if id == TIMER_QUIT {
                let _ = DestroyWindow(hwnd);
            } else if let Some(state) = ui_state(hwnd) {
                state.on_timer(id);
            }
            LRESULT(0)
        }
        WM_APP_CLOSE => {
            let code = wparam.0 as i32;
            shared().exit_code.store(code, Ordering::Release);
            let _ = DestroyWindow(hwnd);
            LRESULT(0)
        }
        WM_APP_WATCHDOG => {
            shared().timed_out.store(true, Ordering::Release);
            shared().exit_code.store(3, Ordering::Release);
            println!("WATCHDOG_TIMEOUT after {WATCHDOG_MS} ms");
            let _ = DestroyWindow(hwnd);
            LRESULT(0)
        }
        WM_DESTROY => {
            PostQuitMessage(0);
            LRESULT(0)
        }
        _ => DefWindowProcW(hwnd, msg, wparam, lparam),
    }
}

pub struct UiState {
    hwnd: HWND,
    cfg: Config,
    bounds: ScreenBounds,
    surface: Option<Surface>,
    tracking: bool,
    tracker: GestureTracker,
    /// Trail points in overlay-local physical pixels.
    trail: Vec<(f32, f32)>,
    overlay_visible: bool,
    dirty: bool,
    timer_running: bool,
    fade_active: bool,
    fade_start_tick: i64,
}

impl UiState {
    pub fn new(hwnd: HWND, cfg: Config, bounds: ScreenBounds) -> Self {
        Self {
            hwnd,
            cfg,
            bounds,
            surface: None,
            tracking: false,
            tracker: GestureTracker::new(cfg.start_px, cfg.turn_px),
            trail: Vec::new(),
            overlay_visible: false,
            dirty: false,
            timer_running: false,
            fade_active: false,
            fade_start_tick: 0,
        }
    }

    fn handle_hook_events(&mut self) {
        let sh = shared();
        while let Some(ev) = sh.ring.pop() {
            match ev.kind {
                HookEventKind::Down => {
                    // A new press cancels any previous fade and starts clean.
                    self.fade_active = false;
                    self.dirty = false;
                    self.stop_timer();
                    self.hide_overlay();
                    self.trail.clear();
                    self.tracking = true;
                    sh.tracking.store(true, Ordering::Release);
                    self.tracker.start(ev.x as f64, ev.y as f64);
                }
                HookEventKind::Move => {
                    if !self.tracking {
                        continue;
                    }
                    let rel = (
                        (ev.x - self.bounds.x) as f32,
                        (ev.y - self.bounds.y) as f32,
                    );
                    let duplicate = self
                        .trail
                        .last()
                        .map(|p| p.0 == rel.0 && p.1 == rel.1)
                        .unwrap_or(false);
                    if duplicate {
                        continue;
                    }
                    if self.trail.len() < MAX_TRAIL_POINTS {
                        self.trail.push(rel);
                    }
                    self.tracker.feed(ev.x as f64, ev.y as f64);

                    if !self.overlay_visible {
                        if let Err(e) = self.show_overlay() {
                            sh.draw_errors.fetch_add(1, Ordering::Relaxed);
                            eprintln!("overlay show failed: {e}");
                            continue;
                        }
                    }
                    self.dirty = true;
                    self.ensure_timer();
                }
                HookEventKind::Up => {
                    if !self.tracking {
                        continue;
                    }
                    self.tracking = false;
                    sh.tracking.store(false, Ordering::Release);
                    let dirs = self.tracker.finish();
                    if self.cfg.mode == crate::config::Mode::SelfTest {
                        // The self-test harness prints and validates the sequence itself.
                    } else {
                        println!("GESTURE: {}", format_dirs(&dirs));
                    }
                    if let Ok(mut g) = sh.gestures.lock() {
                        g.push(dirs);
                    }

                    if self.overlay_visible && !self.trail.is_empty() {
                        self.fade_active = true;
                        self.fade_start_tick = qpc_now();
                        self.dirty = false;
                        self.ensure_timer();
                    } else {
                        self.stop_timer();
                    }
                }
            }
        }
    }

    fn show_overlay(&mut self) -> Result<(), String> {
        if self.overlay_visible {
            return Ok(());
        }
        if self.surface.is_none() {
            self.surface = Some(unsafe { Surface::new(self.bounds.w, self.bounds.h)? });
        }
        unsafe {
            let fg_before = GetForegroundWindow();
            let _ = ShowWindow(self.hwnd, SW_SHOWNOACTIVATE);

            let style = GetWindowLongPtrW(self.hwnd, GWL_STYLE) as u32;
            let ex = GetWindowLongPtrW(self.hwnd, GWL_EXSTYLE) as u32;
            let req_ex = window_ex_style_mask().0;
            let style_ok = (style & WS_VISIBLE.0) != 0
                && (style & WS_POPUP.0) != 0
                && (ex & req_ex) == req_ex;

            let fg_after = GetForegroundWindow();
            let sh = shared();
            sh.style_checks_total.fetch_add(1, Ordering::Relaxed);
            if style_ok {
                sh.style_checks_ok.fetch_add(1, Ordering::Relaxed);
            }
            if !fg_before.0.is_null() {
                sh.fg_checks_total.fetch_add(1, Ordering::Relaxed);
                if fg_before.0 == fg_after.0 {
                    sh.fg_checks_ok.fetch_add(1, Ordering::Relaxed);
                }
            }
        }
        self.overlay_visible = true;
        shared().overlay_visible.store(true, Ordering::Release);
        shared().visible_seen.store(true, Ordering::Release);
        Ok(())
    }

    fn hide_overlay(&mut self) {
        if !self.overlay_visible {
            return;
        }
        unsafe {
            let _ = ShowWindow(self.hwnd, SW_HIDE);
            let style = GetWindowLongPtrW(self.hwnd, GWL_STYLE) as u32;
            let sh = shared();
            sh.style_checks_total.fetch_add(1, Ordering::Relaxed);
            if (style & WS_VISIBLE.0) == 0 {
                sh.style_checks_ok.fetch_add(1, Ordering::Relaxed);
            }
        }
        self.overlay_visible = false;
        shared()
            .overlay_visible
            .store(false, Ordering::Release);
    }

    fn ensure_timer(&mut self) {
        if self.timer_running {
            return;
        }
        unsafe {
            let id = SetTimer(self.hwnd, TIMER_FRAME, FRAME_INTERVAL_MS, None);
            if id != 0 {
                self.timer_running = true;
                shared().timer_active.store(true, Ordering::Release);
            } else {
                shared().draw_errors.fetch_add(1, Ordering::Relaxed);
                eprintln!("SetTimer failed");
            }
        }
    }

    fn stop_timer(&mut self) {
        if !self.timer_running {
            return;
        }
        unsafe {
            let _ = KillTimer(self.hwnd, TIMER_FRAME);
        }
        self.timer_running = false;
        shared().timer_active.store(false, Ordering::Release);
    }

    fn on_timer(&mut self, id: usize) {
        if id != TIMER_FRAME {
            return;
        }
        let sh = shared();
        let now = qpc_now();
        if self.tracking {
            if self.dirty {
                self.dirty = false;
                if self.overlay_visible && !self.trail.is_empty() {
                    self.draw_and_count(1.0);
                }
            } else {
                // Pointer stationary: no pending visual change -> stop the clock.
                self.stop_timer();
            }
        } else if self.fade_active {
            let elapsed_ms = sh.ticks_to_ms(now - self.fade_start_tick);
            if elapsed_ms >= FADE_MS {
                self.fade_active = false;
                self.stop_timer();
                self.hide_overlay();
                self.trail.clear();
            } else {
                let t = (elapsed_ms / FADE_MS) as f32;
                let f = 1.0 - t;
                let alpha = f * f * (3.0 - 2.0 * f);
                if self.overlay_visible && !self.trail.is_empty() {
                    self.draw_and_count(alpha);
                }
            }
        } else {
            self.stop_timer();
        }
    }

    fn draw_and_count(&mut self, alpha: f32) {
        let sh = shared();
        let t0 = qpc_now();
        if self.draw_frame(alpha) {
            let t1 = qpc_now();
            sh.frames.fetch_add(1, Ordering::Release);
            sh.draw_ticks_total
                .fetch_add(t1.wrapping_sub(t0).max(0) as u64, Ordering::Relaxed);
            let prev = sh.last_frame_tick.swap(t1, Ordering::Relaxed);
            if prev != 0 {
                sh.frame_gap_ticks_total
                    .fetch_add(t1.wrapping_sub(prev).max(0) as u64, Ordering::Relaxed);
                sh.frame_gap_count.fetch_add(1, Ordering::Relaxed);
            }
        }
    }

    fn draw_frame(&mut self, alpha: f32) -> bool {
        let Some(surface) = self.surface.as_mut() else {
            return false;
        };
        render_trail(surface, &self.trail, alpha);
        unsafe { surface.present(self.hwnd, &self.bounds) }
    }
}

struct Surface {
    mem_dc: HDC,
    bitmap: windows::Win32::Graphics::Gdi::HBITMAP,
    old: HGDIOBJ,
    bits: *mut u32,
    w: i32,
    h: i32,
}

impl Surface {
    unsafe fn new(w: i32, h: i32) -> Result<Self, String> {
        let mem_dc = CreateCompatibleDC(HDC::default());
        if mem_dc.0.is_null() {
            return Err("CreateCompatibleDC failed".into());
        }
        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: w,
                biHeight: -h, // top-down
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                biSizeImage: 0,
                biXPelsPerMeter: 0,
                biYPelsPerMeter: 0,
                biClrUsed: 0,
                biClrImportant: 0,
            },
            bmiColors: [RGBQUAD::default()],
        };
        let mut raw_bits: *mut c_void = ptr::null_mut();
        let bitmap = match CreateDIBSection(mem_dc, &bmi, DIB_RGB_COLORS, &mut raw_bits, None, 0) {
            Ok(b) => b,
            Err(e) => {
                let _ = DeleteDC(mem_dc);
                return Err(format!("CreateDIBSection {w}x{h} failed: {e}"));
            }
        };
        if raw_bits.is_null() {
            let _ = DeleteObject(HGDIOBJ(bitmap.0));
            let _ = DeleteDC(mem_dc);
            return Err("CreateDIBSection returned null bits".into());
        }
        let old = SelectObject(mem_dc, HGDIOBJ(bitmap.0));
        Ok(Self {
            mem_dc,
            bitmap,
            old,
            bits: raw_bits as *mut u32,
            w,
            h,
        })
    }

    fn clear(&mut self) {
        unsafe {
            ptr::write_bytes(self.bits, 0u8, (self.w as usize) * (self.h as usize));
        }
    }

    unsafe fn present(&self, hwnd: HWND, bounds: &ScreenBounds) -> bool {
        let screen_dc = GetDC(None);
        if screen_dc.0.is_null() {
            return false;
        }
        let dst = POINT {
            x: bounds.x,
            y: bounds.y,
        };
        let size = SIZE {
            cx: bounds.w,
            cy: bounds.h,
        };
        let src = POINT { x: 0, y: 0 };
        let blend = BLENDFUNCTION {
            BlendOp: AC_SRC_OVER as u8,
            BlendFlags: 0,
            SourceConstantAlpha: 255,
            AlphaFormat: AC_SRC_ALPHA as u8,
        };
        let res = UpdateLayeredWindow(
            hwnd,
            screen_dc,
            Some(&dst),
            Some(&size),
            self.mem_dc,
            Some(&src),
            COLORREF(0),
            Some(&blend),
            ULW_ALPHA,
        );
        let _ = ReleaseDC(None, screen_dc);
        res.is_ok()
    }
}

impl Drop for Surface {
    fn drop(&mut self) {
        unsafe {
            if !self.old.0.is_null() {
                SelectObject(self.mem_dc, self.old);
            }
            let _ = DeleteObject(HGDIOBJ(self.bitmap.0));
            let _ = DeleteDC(self.mem_dc);
        }
    }
}

fn render_trail(surface: &mut Surface, trail: &[(f32, f32)], alpha: f32) {
    surface.clear();
    if trail.is_empty() || alpha <= 0.0 {
        return;
    }
    let w = surface.w;
    let h = surface.h;
    let bits = surface.bits;
    if trail.len() == 1 {
        draw_segment(
            bits,
            w,
            h,
            trail[0],
            trail[0],
            GLOW_RADIUS,
            GLOW_RGB,
            GLOW_ALPHA * alpha,
        );
        draw_segment(
            bits,
            w,
            h,
            trail[0],
            trail[0],
            CORE_RADIUS,
            CORE_RGB,
            CORE_ALPHA * alpha,
        );
        return;
    }
    // Two passes so the glow of later segments never dims the core of earlier ones.
    for pair in trail.windows(2) {
        draw_segment(
            bits,
            w,
            h,
            pair[0],
            pair[1],
            GLOW_RADIUS,
            GLOW_RGB,
            GLOW_ALPHA * alpha,
        );
    }
    for pair in trail.windows(2) {
        draw_segment(
            bits,
            w,
            h,
            pair[0],
            pair[1],
            CORE_RADIUS,
            CORE_RGB,
            CORE_ALPHA * alpha,
        );
    }
}

#[allow(clippy::too_many_arguments)]
fn draw_segment(
    bits: *mut u32,
    w: i32,
    h: i32,
    p0: (f32, f32),
    p1: (f32, f32),
    radius: f32,
    rgb: [f32; 3],
    alpha: f32,
) {
    let pad = radius + 1.0;
    let min_x = ((p0.0.min(p1.0) - pad).floor() as i32).max(0);
    let max_x = ((p0.0.max(p1.0) + pad).ceil() as i32).min(w - 1);
    let min_y = ((p0.1.min(p1.1) - pad).floor() as i32).max(0);
    let max_y = ((p0.1.max(p1.1) + pad).ceil() as i32).min(h - 1);
    if min_x > max_x || min_y > max_y {
        return;
    }
    let vx = p1.0 - p0.0;
    let vy = p1.1 - p0.1;
    let len2 = vx * vx + vy * vy;
    let rmax = radius + 0.5;
    let rmax2 = rmax * rmax;

    for y in min_y..=max_y {
        let py = y as f32 + 0.5;
        for x in min_x..=max_x {
            let px = x as f32 + 0.5;
            let t = if len2 > 1e-6 {
                (((px - p0.0) * vx + (py - p0.1) * vy) / len2).clamp(0.0, 1.0)
            } else {
                0.0
            };
            let dx = px - (p0.0 + vx * t);
            let dy = py - (p0.1 + vy * t);
            let d2 = dx * dx + dy * dy;
            if d2 < rmax2 {
                let cov = ((radius + 0.5) - d2.sqrt()).clamp(0.0, 1.0) * alpha;
                let idx = (y as usize) * (w as usize) + x as usize;
                unsafe {
                    blend_premultiplied(&mut *bits.add(idx), rgb, cov);
                }
            }
        }
    }
}

#[inline]
fn blend_premultiplied(dst: &mut u32, rgb: [f32; 3], cov: f32) {
    let d = *dst;
    let dr = ((d >> 16) & 0xff) as f32;
    let dg = ((d >> 8) & 0xff) as f32;
    let db = (d & 0xff) as f32;
    let da = ((d >> 24) & 0xff) as f32;

    let inv = 1.0 - cov;
    let nr = rgb[0] * cov + dr * inv;
    let ng = rgb[1] * cov + dg * inv;
    let nb = rgb[2] * cov + db * inv;
    let na = 255.0 * cov + da * inv;

    let r = nr.clamp(0.0, 255.0) as u32;
    let g = ng.clamp(0.0, 255.0) as u32;
    let b = nb.clamp(0.0, 255.0) as u32;
    let a = na.clamp(0.0, 255.0) as u32;
    *dst = (a << 24) | (r << 16) | (g << 8) | b;
}
