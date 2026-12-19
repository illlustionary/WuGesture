//! WuGesture low-footprint refactor — Milestone 0.1 core prototype.
//!
//! Thread layout:
//!   * main / UI thread: overlay window, layered surface, on-demand frame timer, message loop;
//!   * "wu-hook": WH_MOUSE_LL installed and pumped here (never on the UI thread);
//!   * "wu-selftest" (only with --self-test): synthetic input + measurement;
//!   * "wu-watchdog": hard 75 s budget; asks the UI thread to quit cleanly, force-exits after grace.

mod config;
mod gesture;
mod hook;
mod overlay;
mod selftest;
mod shared;

use std::ffi::c_void;
use std::sync::atomic::Ordering;
use std::thread;
use std::time::Duration;

use windows::Win32::Foundation::{HWND, LPARAM, WPARAM};
use windows::Win32::Media::{timeBeginPeriod, timeEndPeriod};
use windows::Win32::UI::HiDpi::{
    SetProcessDpiAwarenessContext, DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2,
};
use windows::Win32::UI::WindowsAndMessaging::{
    DestroyWindow, DispatchMessageW, GetMessageW, IsWindow, PostMessageW, SetTimer,
    TranslateMessage, MSG,
};

use config::{Config, Mode, FRAME_INTERVAL_MS, WATCHDOG_MS};
use overlay::UiState;
use shared::{qpc_now, shared};

fn main() {
    let cfg = match config::parse_args() {
        Ok(Some(c)) => c,
        Ok(None) => return,
        Err(e) => {
            eprintln!("ERROR: {e}");
            std::process::exit(2);
        }
    };
    let code = run(cfg);
    std::process::exit(code);
}

fn run(cfg: Config) -> i32 {
    // Per-Monitor V2 DPI awareness must be set before any window/metrics query.
    let dpi_ok = unsafe {
        SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2).is_ok()
    };

    let bounds = match overlay::virtual_screen_bounds() {
        Ok(b) => b,
        Err(e) => {
            eprintln!("ERROR: {e}");
            return 2;
        }
    };
    let sh = shared::init_shared(&cfg);

    let hwnd = match unsafe { overlay::create_overlay_window(bounds) } {
        Ok(h) => h,
        Err(e) => {
            eprintln!("ERROR: {e}");
            return 2;
        }
    };
    let ui_ptr = Box::into_raw(Box::new(UiState::new(hwnd, cfg, bounds)));
    unsafe {
        overlay::attach_ui_state(hwnd, ui_ptr);
    }
    sh.ui_hwnd.store(hwnd.0 as isize, Ordering::Release);

    let (hook_handle, hook_tid) = match hook::start_hook_thread() {
        Ok(v) => v,
        Err(e) => {
            eprintln!("ERROR: {e}");
            unsafe {
                let _ = DestroyWindow(hwnd);
                drop(Box::from_raw(ui_ptr));
                overlay::unregister_overlay_class();
            }
            return 2;
        }
    };

    let hwnd_raw = hwnd.0 as isize;
    let watchdog_handle = match thread::Builder::new()
        .name("wu-watchdog".into())
        .spawn(move || watchdog_loop(hwnd_raw))
    {
        Ok(h) => h,
        Err(e) => {
            eprintln!("ERROR: failed to spawn watchdog thread: {e}");
            hook::stop_hook_thread(hook_tid, hook_handle);
            unsafe {
                let _ = DestroyWindow(hwnd);
                drop(Box::from_raw(ui_ptr));
                overlay::unregister_overlay_class();
            }
            return 2;
        }
    };

    // Request 1 ms timer resolution so SetTimer(16 ms) really renders at ~60 Hz
    // instead of rounding up to two 15.625 ms system ticks.
    let timer_period_ok = unsafe { timeBeginPeriod(1) == 0 };
    if cfg.mode == Mode::SelfTest {
        println!("DPI_AWARENESS_PER_MONITOR_V2={}", dpi_ok as u8);
        println!("TIMER_PERIOD_1MS={}", timer_period_ok as u8);
        let _ = std::io::Write::flush(&mut std::io::stdout());
    }

    let mut test_handle = None;
    if cfg.mode == Mode::SelfTest {
        let spawned = thread::Builder::new()
            .name("wu-selftest".into())
            .spawn(move || {
                let result = selftest::run_selftest(cfg);
                let code = if result.is_ok() { 0usize } else { 1usize };
                unsafe {
                    let target = HWND(hwnd_raw as *mut c_void);
                    let _ = PostMessageW(target, overlay::WM_APP_CLOSE, WPARAM(code), LPARAM(0));
                }
            });
        match spawned {
            Ok(h) => test_handle = Some(h),
            Err(e) => {
                eprintln!("ERROR: failed to spawn self-test thread: {e}");
                sh.timed_out.store(true, Ordering::Release);
                unsafe {
                    let _ = DestroyWindow(hwnd);
                }
            }
        }
    } else {
        unsafe {
            let id = SetTimer(hwnd, overlay::TIMER_QUIT, (cfg.seconds * 1000) as u32, None);
            if id == 0 {
                eprintln!("ERROR: SetTimer for interactive auto-exit failed");
                sh.timed_out.store(true, Ordering::Release);
                let _ = DestroyWindow(hwnd);
            }
        }
        println!(
            "INTERACTIVE MODE: hold {} button and drag (start={:.0}px, turn={:.0}px, frame={}ms); auto-exit in {} s, watchdog {} s",
            cfg.button.name(),
            cfg.start_px,
            cfg.turn_px,
            FRAME_INTERVAL_MS,
            cfg.seconds,
            WATCHDOG_MS / 1000
        );
        println!("DPI_AWARENESS_PER_MONITOR_V2={}", dpi_ok as u8);
        println!("SCREEN_VIRTUAL={}x{}@({},{})", bounds.w, bounds.h, bounds.x, bounds.y);
        println!("DIRECTIONS: R=right DR=down-right D=down DL=down-left L=left UL=up-left U=up UR=up-right");
        println!("Waiting for gestures... (Ctrl+C terminates immediately; normal exit uninstalls the hook)");
        let _ = std::io::Write::flush(&mut std::io::stdout());
    }

    // Main = UI thread message loop.
    unsafe {
        let mut msg = MSG::default();
        loop {
            let r = GetMessageW(&mut msg, None, 0, 0);
            if !r.as_bool() {
                break;
            }
            let _ = TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
    }

    let timed_out = sh.timed_out.load(Ordering::Acquire);
    let exit_code = sh.exit_code.load(Ordering::Acquire);

    // 1) Tear down overlay window + GDI surface while still on the UI thread.
    unsafe {
        if IsWindow(hwnd).as_bool() {
            let _ = DestroyWindow(hwnd);
        }
        drop(Box::from_raw(ui_ptr));
        sh.ui_hwnd.store(0, Ordering::Release);
        overlay::unregister_overlay_class();
    }

    // 2) Unhook and join the hook thread (WM_QUIT -> unhook -> exit).
    hook::stop_hook_thread(hook_tid, hook_handle);

    // 3) Stop the watchdog thread.
    sh.stop.store(true, Ordering::Release);
    let _ = watchdog_handle.join();

    if timer_period_ok {
        unsafe {
            let _ = timeEndPeriod(1);
        }
    }

    // 4) Collect the self-test thread (normal path; on watchdog timeout it may still run).
    if timed_out {
        return 3;
    }
    match test_handle {
        Some(h) => match h.join() {
            Ok(()) => exit_code,
            Err(_) => 1,
        },
        None => 0,
    }
}

fn watchdog_loop(hwnd_raw: isize) {
    let start = qpc_now();
    let sh = shared();
    loop {
        if sh.stop.load(Ordering::Acquire) {
            return;
        }
        let elapsed_ms = sh.ticks_to_ms(qpc_now() - start);
        if elapsed_ms >= WATCHDOG_MS as f64 {
            sh.timed_out.store(true, Ordering::Release);
            unsafe {
                let target = HWND(hwnd_raw as *mut c_void);
                let _ = PostMessageW(target, overlay::WM_APP_WATCHDOG, WPARAM(0), LPARAM(0));
            }
            // Give the UI thread time to destroy the window, unhook and join threads.
            for _ in 0..30 {
                if sh.stop.load(Ordering::Acquire) {
                    return;
                }
                thread::sleep(Duration::from_millis(100));
            }
            eprintln!("WATCHDOG FORCE EXIT (cleanup grace elapsed)");
            std::process::exit(3);
        }
        thread::sleep(Duration::from_millis(50));
    }
}
