//! Dedicated WH_MOUSE_LL hook thread.
//!
//! The hook is installed and pumped on its own thread (`GetMessageW` loop), never on
//! the overlay/UI thread.  The callback performs only:
//!   * QPC timestamping,
//!   * filter to the configured button's down/up plus WM_MOUSEMOVE,
//!   * a copy into the lock-free SPSC ring + `PostMessageW` wake-up,
//!   * latency bookkeeping for synthetic (`MAGIC`) moves,
//!   * `CallNextHookEx` for real events; synthetic events are swallowed (return 1)
//!     so automated drags cannot open context menus or drag application content.

use std::ffi::c_void;
use std::sync::atomic::Ordering;
use std::sync::mpsc;
use std::thread::{self, JoinHandle};
use std::time::Duration;

use windows::Win32::Foundation::{HINSTANCE, HWND, LPARAM, LRESULT, WPARAM};
use windows::Win32::System::LibraryLoader::GetModuleHandleW;
use windows::Win32::System::Threading::GetCurrentThreadId;
use windows::Win32::UI::WindowsAndMessaging::{
    CallNextHookEx, DispatchMessageW, GetMessageW, MSLLHOOKSTRUCT, MSG, PostMessageW,
    SetWindowsHookExW, TranslateMessage, UnhookWindowsHookEx, WH_MOUSE_LL, WM_LBUTTONDOWN,
    WM_LBUTTONUP, WM_MBUTTONDOWN, WM_MBUTTONUP, WM_MOUSEMOVE, WM_QUIT, WM_RBUTTONDOWN,
    WM_RBUTTONUP,
};

use crate::overlay::WM_APP_EVENT;
use crate::shared::{qpc_now, shared, HookEvent, HookEventKind, MAGIC};

const BTN_LEFT: u8 = 2;
const BTN_MIDDLE: u8 = 3;

unsafe extern "system" fn mouse_hook_proc(code: i32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
    if code < 0 {
        return CallNextHookEx(None, code, wparam, lparam);
    }

    let t0 = qpc_now();
    let sh = shared();
    let msg = wparam.0 as u32;

    let (down_msg, up_msg) = match sh.button_code {
        BTN_LEFT => (WM_LBUTTONDOWN, WM_LBUTTONUP),
        BTN_MIDDLE => (WM_MBUTTONDOWN, WM_MBUTTONUP),
        _ => (WM_RBUTTONDOWN, WM_RBUTTONUP),
    };

    let kind = if msg == WM_MOUSEMOVE {
        Some(HookEventKind::Move)
    } else if msg == down_msg {
        Some(HookEventKind::Down)
    } else if msg == up_msg {
        Some(HookEventKind::Up)
    } else {
        None
    };

    let mut magic = false;
    let mut sampled_move = false;

    if let Some(kind) = kind {
        let info = &*(lparam.0 as *const MSLLHOOKSTRUCT);
        magic = info.dwExtraInfo == MAGIC;

        if magic && kind == HookEventKind::Move {
            let expected = sh.expected_t0.load(Ordering::Acquire);
            if expected != 0 {
                sh.last_latency_ticks
                    .store(t0.wrapping_sub(expected), Ordering::Relaxed);
                sampled_move = true;
            }
        }

        let ev = HookEvent {
            kind,
            x: info.pt.x,
            y: info.pt.y,
        };
        if !sh.ring.push(ev) {
            sh.ring_dropped.fetch_add(1, Ordering::Relaxed);
        }

        let hwnd_raw = sh.ui_hwnd.load(Ordering::Acquire);
        if hwnd_raw != 0 {
            let hwnd = HWND(hwnd_raw as *mut c_void);
            if PostMessageW(hwnd, WM_APP_EVENT, WPARAM(0), LPARAM(0)).is_err() {
                sh.post_failures.fetch_add(1, Ordering::Relaxed);
            }
        }
    }

    let t1 = qpc_now();
    if magic {
        if sampled_move {
            sh.last_cb_ticks.store(t1 - t0, Ordering::Relaxed);
        }
        // Publish the sample before bumping the counters read by the self-test thread.
        sh.synth_event_count.fetch_add(1, Ordering::Release);
        if sampled_move {
            sh.synth_move_done.fetch_add(1, Ordering::Release);
        }
        // Swallow synthetic events so they do not reach apps under the cursor.
        return LRESULT(1);
    }

    CallNextHookEx(None, code, wparam, lparam)
}

/// Spawns the hook thread, installs WH_MOUSE_LL there, and returns its thread id.
pub fn start_hook_thread() -> Result<(JoinHandle<()>, u32), String> {
    let (tx, rx) = mpsc::channel::<Result<u32, String>>();
    let handle = thread::Builder::new()
        .name("wu-hook".into())
        .spawn(move || unsafe {
            let hmod = match GetModuleHandleW(None) {
                Ok(h) => h,
                Err(e) => {
                    let _ = tx.send(Err(format!("GetModuleHandleW failed: {e}")));
                    return;
                }
            };
            let hook = match SetWindowsHookExW(WH_MOUSE_LL, Some(mouse_hook_proc), HINSTANCE(hmod.0), 0)
            {
                Ok(h) => h,
                Err(e) => {
                    let _ = tx.send(Err(format!(
                        "SetWindowsHookExW(WH_MOUSE_LL) failed: {e}"
                    )));
                    return;
                }
            };
            let tid = GetCurrentThreadId();
            let _ = tx.send(Ok(tid));

            let mut msg = MSG::default();
            loop {
                let r = GetMessageW(&mut msg, None, 0, 0);
                if !r.as_bool() {
                    // 0 = WM_QUIT (or -1 = error); either way leave and unhook.
                    break;
                }
                let _ = TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }
            let _ = UnhookWindowsHookEx(hook);
        })
        .map_err(|e| format!("failed to spawn hook thread: {e}"))?;

    let tid = rx
        .recv_timeout(Duration::from_secs(5))
        .map_err(|_| "hook thread did not start within 5 s".to_string())??;
    Ok((handle, tid))
}

/// Posts WM_QUIT to the hook thread and joins it (it unhooks before returning).
pub fn stop_hook_thread(thread_id: u32, handle: JoinHandle<()>) {
    unsafe {
        let _ = windows::Win32::UI::WindowsAndMessaging::PostThreadMessageW(
            thread_id,
            WM_QUIT,
            WPARAM(0),
            LPARAM(0),
        );
    }
    let _ = handle.join();
}
