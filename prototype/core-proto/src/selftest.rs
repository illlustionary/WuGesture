//! Automated verification (`--self-test`).
//!
//! Phases:
//!   1. STATE_A dwell: overlay hidden, hook installed, no gesture; frame delta must be 0.
//!      (Also the external memory probe's "background idle" window.)
//!   2. Two synthetic right-button drags: 200 px right, 200 px down, 200 px up-left in
//!      2 px steps (300 moves each, 600 latency samples total).  Each drag must yield
//!      R -> D -> UL and at least one overlay frame before the button is released.
//!   3. STATE_B dwell: overlay visible and continuously redrawn while synthetic drag
//!      input keeps arriving for `hold_ms` (external probe's "active" window).
//!   4. Final idle window: overlay hidden again; frame delta must be 0.
//!
//! Latency definitions (QPC, reported in microseconds):
//!   * E2E: sender's QPC immediately before SendInput -> hook callback entry QPC.
//!   * CALLBACK: hook callback entry QPC -> QPC after ring push + PostMessageW,
//!     immediately before the callback returns (CallNextHookEx is not included;
//!     synthetic events are swallowed).
//!   Percentiles use the nearest-rank method on the sorted samples.

use std::io::Write;
use std::mem::size_of;
use std::sync::atomic::Ordering;
use std::thread;
use std::time::{Duration, Instant};

use windows::Win32::Foundation::POINT;
use windows::Win32::System::ProcessStatus::{
    GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS, PROCESS_MEMORY_COUNTERS_EX,
};
use windows::Win32::System::Threading::GetCurrentProcess;
use windows::Win32::UI::Input::KeyboardAndMouse::{
    SendInput, INPUT, INPUT_0, INPUT_MOUSE, MOUSEEVENTF_ABSOLUTE, MOUSEEVENTF_LEFTDOWN,
    MOUSEEVENTF_LEFTUP, MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP, MOUSEEVENTF_MOVE,
    MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP, MOUSEEVENTF_VIRTUALDESK, MOUSEINPUT,
};
use windows::Win32::UI::WindowsAndMessaging::{GetCursorPos, SetCursorPos};

use crate::config::{Button, Config};
use crate::gesture::{format_dirs, Dir};
use crate::overlay::virtual_screen_bounds;
use crate::shared::{qpc_now, shared, Shared, MAGIC};

const MAX_WAIT_MS: u64 = 2_000;

fn flush() {
    let _ = std::io::stdout().flush();
}

fn wait_until<F: FnMut() -> bool>(timeout_ms: u64, mut cond: F) -> bool {
    let start = Instant::now();
    let mut spins: u32 = 0;
    loop {
        if cond() {
            return true;
        }
        if start.elapsed().as_millis() as u64 >= timeout_ms {
            return false;
        }
        spins = spins.saturating_add(1);
        if spins < 200 {
            std::hint::spin_loop();
        } else if spins < 600 {
            thread::yield_now();
        } else {
            thread::sleep(Duration::from_millis(1));
        }
    }
}

struct CursorGuard {
    orig: POINT,
}

impl Drop for CursorGuard {
    fn drop(&mut self) {
        unsafe {
            let _ = SetCursorPos(self.orig.x, self.orig.y);
        }
    }
}

fn norm_abs(bounds: &crate::overlay::ScreenBounds, x: i32, y: i32) -> (i32, i32) {
    let nx = (((x - bounds.x) as i64 * 65536 + bounds.w as i64 / 2) / bounds.w as i64)
        .clamp(0, 65535) as i32;
    let ny = (((y - bounds.y) as i64 * 65536 + bounds.h as i64 / 2) / bounds.h as i64)
        .clamp(0, 65535) as i32;
    (nx, ny)
}

fn mouse_input(flags: windows::Win32::UI::Input::KeyboardAndMouse::MOUSE_EVENT_FLAGS, dx: i32, dy: i32) -> INPUT {
    INPUT {
        r#type: INPUT_MOUSE,
        Anonymous: INPUT_0 {
            mi: MOUSEINPUT {
                dx,
                dy,
                mouseData: 0,
                dwFlags: flags,
                time: 0,
                dwExtraInfo: MAGIC,
            },
        },
    }
}

fn send_one(input: &INPUT) -> Result<(), String> {
    let sent = unsafe { SendInput(std::slice::from_ref(input), size_of::<INPUT>() as i32) };
    if sent != 1 {
        return Err(format!(
            "SendInput returned {sent} (expected 1), GetLastError={:?}",
            unsafe { windows::Win32::Foundation::GetLastError() }
        ));
    }
    Ok(())
}

fn button_flag(button: Button, down: bool) -> windows::Win32::UI::Input::KeyboardAndMouse::MOUSE_EVENT_FLAGS {
    match (button, down) {
        (Button::Right, true) => MOUSEEVENTF_RIGHTDOWN,
        (Button::Right, false) => MOUSEEVENTF_RIGHTUP,
        (Button::Left, true) => MOUSEEVENTF_LEFTDOWN,
        (Button::Left, false) => MOUSEEVENTF_LEFTUP,
        (Button::Middle, true) => MOUSEEVENTF_MIDDLEDOWN,
        (Button::Middle, false) => MOUSEEVENTF_MIDDLEUP,
    }
}

fn inject_button(sh: &Shared, button: Button, down: bool) -> Result<(), String> {
    let inp = mouse_input(button_flag(button, down), 0, 0);
    let before = sh.synth_event_count.load(Ordering::Acquire);
    send_one(&inp)?;
    if !wait_until(MAX_WAIT_MS, || {
        sh.synth_event_count.load(Ordering::Acquire) > before
    }) {
        return Err(format!(
            "timeout waiting for hook callback of synthetic button {}",
            if down { "down" } else { "up" }
        ));
    }
    Ok(())
}

fn inject_move_plain(
    sh: &Shared,
    bounds: &crate::overlay::ScreenBounds,
    x: i32,
    y: i32,
) -> Result<(), String> {
    let (nx, ny) = norm_abs(bounds, x, y);
    let inp = mouse_input(
        MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK,
        nx,
        ny,
    );
    let before = sh.synth_event_count.load(Ordering::Acquire);
    send_one(&inp)?;
    if !wait_until(MAX_WAIT_MS, || {
        sh.synth_event_count.load(Ordering::Acquire) > before
    }) {
        return Err(format!(
            "timeout waiting for hook callback of synthetic move to ({x},{y})"
        ));
    }
    Ok(())
}

/// Physically moves the cursor before a synthetic button-down.  Synthetic moves are
/// swallowed by our hook (so their raw coordinates never move the real cursor), therefore
/// the press point must be positioned explicitly with SetCursorPos.
fn position_cursor(x: i32, y: i32) -> Result<(), String> {
    unsafe {
        let ok = SetCursorPos(x, y).is_ok();
        if !ok {
            return Err(format!(
                "SetCursorPos({x},{y}) failed, GetLastError={:?}",
                windows::Win32::Foundation::GetLastError()
            ));
        }
        let mut p = POINT::default();
        let _ = GetCursorPos(&mut p);
        if (p.x - x).abs() > 2 || (p.y - y).abs() > 2 {
            return Err(format!(
                "SetCursorPos({x},{y}) landed at ({},{})",
                p.x, p.y
            ));
        }
    }
    Ok(())
}

/// Arms `expected_t0`, injects one absolute synthetic move, and returns
/// (end-to-end latency us, hook callback duration us) for that event.
fn sample_move(
    sh: &Shared,
    bounds: &crate::overlay::ScreenBounds,
    x: i32,
    y: i32,
) -> Result<(f64, f64), String> {
    let (nx, ny) = norm_abs(bounds, x, y);
    let inp = mouse_input(
        MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK,
        nx,
        ny,
    );
    let before = sh.synth_move_done.load(Ordering::Acquire);
    let t0 = qpc_now();
    sh.expected_t0.store(t0, Ordering::Release);
    let sent = unsafe { SendInput(std::slice::from_ref(&inp), size_of::<INPUT>() as i32) };
    if sent != 1 {
        sh.expected_t0.store(0, Ordering::Release);
        return Err(format!(
            "SendInput returned {sent} (expected 1), GetLastError={:?}",
            unsafe { windows::Win32::Foundation::GetLastError() }
        ));
    }
    let ok = wait_until(MAX_WAIT_MS, || {
        sh.synth_move_done.load(Ordering::Acquire) > before
    });
    sh.expected_t0.store(0, Ordering::Release);
    if !ok {
        return Err(format!(
            "timeout waiting for hook callback of synthetic move to ({x},{y}) \
             (was the MAGIC extra-info tag preserved?)"
        ));
    }
    let lat_ticks = sh.last_latency_ticks.load(Ordering::Acquire);
    let cb_ticks = sh.last_cb_ticks.load(Ordering::Acquire);
    if lat_ticks <= 0 {
        return Err(format!("non-positive latency sample: {lat_ticks} ticks"));
    }
    if cb_ticks <= 0 {
        return Err(format!("non-positive callback sample: {cb_ticks} ticks"));
    }
    Ok((sh.ticks_to_us(lat_ticks), sh.ticks_to_us(cb_ticks)))
}

fn self_mem(tag: &str) {
    unsafe {
        let mut pmc = PROCESS_MEMORY_COUNTERS_EX::default();
        pmc.cb = size_of::<PROCESS_MEMORY_COUNTERS_EX>() as u32;
        let res = GetProcessMemoryInfo(
            GetCurrentProcess(),
            &mut pmc as *mut PROCESS_MEMORY_COUNTERS_EX as *mut PROCESS_MEMORY_COUNTERS,
            size_of::<PROCESS_MEMORY_COUNTERS_EX>() as u32,
        );
        if res.is_ok() {
            let mb = 1024.0 * 1024.0;
            println!(
                "{tag}: GetProcessMemoryInfo ws={:.2}MB private_usage={:.2}MB commit_pagefile={:.2}MB",
                pmc.WorkingSetSize as f64 / mb,
                pmc.PrivateUsage as f64 / mb,
                pmc.PagefileUsage as f64 / mb
            );
        } else {
            println!("{tag}: GetProcessMemoryInfo failed: {:?}", res);
        }
    }
}

fn percentile(sorted: &[f64], p: f64) -> f64 {
    if sorted.is_empty() {
        return 0.0;
    }
    let rank = ((p / 100.0) * sorted.len() as f64).ceil() as usize;
    sorted[rank.clamp(1, sorted.len()) - 1]
}

fn print_stats(label: &str, values: &mut [f64]) -> (f64, f64, f64, f64) {
    values.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
    let p50 = percentile(values, 50.0);
    let p95 = percentile(values, 95.0);
    let p99 = percentile(values, 99.0);
    let max = *values.last().unwrap_or(&0.0);
    println!(
        "{label}: n={} p50={p50:.1}us p95={p95:.1}us p99={p99:.1}us max={max:.1}us",
        values.len()
    );
    (p50, p95, p99, max)
}

pub fn run_selftest(cfg: Config) -> Result<(), String> {
    let result = run_selftest_inner(cfg);
    flush();
    match &result {
        Ok(()) => println!("SELF-TEST DONE"),
        Err(e) => println!("SELF-TEST FAIL: {e}"),
    }
    flush();
    result
}

fn run_selftest_inner(cfg: Config) -> Result<(), String> {
    let sh = shared();
    let bounds = virtual_screen_bounds()?;
    let mut orig = POINT::default();
    unsafe {
        let _ = GetCursorPos(&mut orig);
    }
    let _cursor_guard = CursorGuard { orig };

    println!(
        "SELF-TEST START: button={} start_px={:.1} turn_px={:.1} hold_ms={} idle_ms={} screen={}x{}@({},{}) qpc_freq={}Hz",
        cfg.button.name(),
        cfg.start_px,
        cfg.turn_px,
        cfg.hold_ms,
        cfg.idle_ms,
        bounds.w,
        bounds.h,
        bounds.x,
        bounds.y,
        sh.qpc_freq
    );
    flush();

    // Let process startup allocations settle before the first memory window.
    thread::sleep(Duration::from_millis(300));

    // ------------------------------------------------------------------
    // STATE_A: background idle (overlay hidden, hook installed, no gesture)
    // ------------------------------------------------------------------
    let frames_a0 = sh.frames.load(Ordering::Acquire);
    if sh.overlay_visible.load(Ordering::Acquire) || sh.visible_seen.load(Ordering::Acquire) {
        return Err("overlay unexpectedly visible before STATE_A".into());
    }
    println!("STATE_A");
    self_mem("SELF_MEM_A");
    flush();
    thread::sleep(Duration::from_millis(cfg.hold_ms));
    let frames_state_a = sh.frames.load(Ordering::Acquire) - frames_a0;
    let timer_a = sh.timer_active.load(Ordering::Acquire);
    let visible_a = sh.overlay_visible.load(Ordering::Acquire);
    println!(
        "STATE_A_END: frames={frames_state_a} timer_active={} overlay_visible={}",
        timer_a as u8, visible_a as u8
    );
    self_mem("SELF_MEM_A_END");
    flush();
    if frames_state_a != 0 {
        return Err(format!(
            "STATE_A idle frames = {frames_state_a}, expected 0"
        ));
    }
    if timer_a || visible_a {
        return Err("frame timer active or overlay visible during STATE_A".into());
    }

    // ------------------------------------------------------------------
    // Functional synthetic drags + latency sampling
    // ------------------------------------------------------------------
    let sx = bounds.x + (bounds.w as f64 * 0.35).round() as i32;
    let sy = bounds.y + (bounds.h as f64 * 0.35).round() as i32;
    let expected = vec![Dir::R, Dir::D, Dir::UL];
    let mut e2e_us: Vec<f64> = Vec::with_capacity(600);
    let mut cb_us: Vec<f64> = Vec::with_capacity(600);
    let mut drag_frames: Vec<u64> = Vec::new();

    // Position the real cursor at the gesture origin; the synthetic moves below are
    // swallowed by our hook (raw coordinates only), so the cursor stays put.
    position_cursor(sx, sy)?;

    const DRAGS: usize = 2;
    const STEPS_PER_SEG: usize = 100; // 2 px per step => 200 px per segment
    for drag_idx in 1..=DRAGS {
        let frames_before = sh.frames.load(Ordering::Acquire);
        inject_button(sh, cfg.button, true)?;

        let segments: [((i32, i32), (i32, i32)); 3] = [
            ((sx, sy), (sx + 200, sy)),
            ((sx + 200, sy), (sx + 200, sy + 200)),
            ((sx + 200, sy + 200), (sx, sy)),
        ];
        for (from, to) in segments {
            for step in 1..=STEPS_PER_SEG {
                let x = from.0 + (to.0 - from.0) * step as i32 / STEPS_PER_SEG as i32;
                let y = from.1 + (to.1 - from.1) * step as i32 / STEPS_PER_SEG as i32;
                let (lat, cb) = sample_move(sh, &bounds, x, y)?;
                e2e_us.push(lat);
                cb_us.push(cb);
            }
        }

        // Make sure the overlay has actually presented at least one frame while the
        // button is still held (drag window, before release/fade).
        if !wait_until(1_000, || {
            sh.frames.load(Ordering::Acquire) > frames_before
        }) {
            return Err(format!(
                "drag {drag_idx}: no overlay frame was drawn while dragging"
            ));
        }
        let frames_at_release = sh.frames.load(Ordering::Acquire) - frames_before;
        drag_frames.push(frames_at_release);

        inject_button(sh, cfg.button, false)?;

        let mut got: Option<Vec<Dir>> = None;
        let delivered = wait_until(2_000, || {
            if let Ok(g) = sh.gestures.lock() {
                if g.len() >= drag_idx {
                    got = Some(g[drag_idx - 1].clone());
                    return true;
                }
            }
            false
        });
        if !delivered {
            return Err(format!("drag {drag_idx}: gesture result not delivered"));
        }
        let dirs = got.unwrap_or_default();
        let seq = format_dirs(&dirs);
        let exp = format_dirs(&expected);
        println!(
            "GESTURE_{drag_idx}: {seq} (expected {exp}; samples_so_far={})",
            e2e_us.len()
        );
        println!("DRAG_{drag_idx}_FRAMES={frames_at_release}");
        flush();
        if dirs != expected {
            return Err(format!(
                "gesture {drag_idx} mismatch: got {seq}, expected {exp}"
            ));
        }
        if frames_at_release == 0 {
            return Err(format!("drag {drag_idx}: frames during drag = 0"));
        }

        // Wait for fade-out, timer stop and hide before the next drag.
        if !wait_until(1_500, || {
            !sh.overlay_visible.load(Ordering::Acquire)
                && !sh.timer_active.load(Ordering::Acquire)
        }) {
            return Err(format!(
                "drag {drag_idx}: overlay did not hide after fade-out"
            ));
        }

        if drag_idx < DRAGS {
            // Re-center on the gesture origin (UL should already have returned near it).
            position_cursor(sx, sy)?;
            thread::sleep(Duration::from_millis(60));
        }
    }

    let checks = |name: &str, total: u32, ok: u32| -> Result<(), String> {
        if total == 0 {
            return Err(format!("{name}: no checks were performed"));
        }
        if ok != total {
            return Err(format!("{name}: {ok}/{total} checks passed"));
        }
        Ok(())
    };
    checks(
        "overlay style checks",
        sh.style_checks_total.load(Ordering::Acquire),
        sh.style_checks_ok.load(Ordering::Acquire),
    )?;
    let fg_total = sh.fg_checks_total.load(Ordering::Acquire);
    let fg_ok = sh.fg_checks_ok.load(Ordering::Acquire);
    if fg_total > 0 && fg_ok != fg_total {
        return Err(format!(
            "foreground window changed on overlay show ({fg_ok}/{fg_total} preserved)"
        ));
    }
    if !sh.visible_seen.load(Ordering::Acquire) {
        return Err("overlay was never shown".into());
    }
    if e2e_us.len() < 300 || cb_us.len() < 300 {
        return Err(format!(
            "insufficient latency samples: {} (need >= 300)",
            e2e_us.len()
        ));
    }
    let dropped = sh.ring_dropped.load(Ordering::Acquire);
    if dropped != 0 {
        return Err(format!("hook event ring dropped {dropped} events"));
    }
    let post_fail = sh.post_failures.load(Ordering::Acquire);
    if post_fail != 0 {
        return Err(format!("hook PostMessage failed {post_fail} times"));
    }
    let draw_err = sh.draw_errors.load(Ordering::Acquire);
    if draw_err != 0 {
        return Err(format!("overlay drawing reported {draw_err} errors"));
    }

    println!("LATENCY_SAMPLES={} (QPC {} Hz; nearest-rank percentiles; unit=us)", e2e_us.len(), sh.qpc_freq);
    println!("LATENCY_E2E_DEF: QPC immediately before SendInput -> hook callback entry");
    println!("LATENCY_CALLBACK_DEF: hook callback entry -> after ring push + PostMessageW, before return");
    print_stats("E2E_US", &mut e2e_us);
    let (_, _, _, cb_maximum) = print_stats("CALLBACK_US", &mut cb_us);
    // E2E max is informational; callback body > 10 ms is treated as abnormal.
    flush();
    if cb_maximum > 10_000.0 {
        return Err(format!(
            "hook callback max {:.1}us exceeds the 10 ms health threshold",
            cb_maximum
        ));
    }

    // ------------------------------------------------------------------
    // STATE_B: overlay visible and continuously redrawn during synthetic drag
    // ------------------------------------------------------------------
    let frames_before_preroll = sh.frames.load(Ordering::Acquire);
    let cx = bounds.x + bounds.w / 2;
    let cy = bounds.y + bounds.h / 2;
    let rx = (bounds.w as f64 * 0.135).min(260.0);
    let ry = (bounds.h as f64 * 0.14).min(150.0);
    position_cursor(cx, cy)?;
    inject_button(sh, cfg.button, true)?;
    let path_start = Instant::now();
    let lissajous = |t: f64| -> (i32, i32) {
        let x = cx + (rx * (t * 2.4).sin()) as i32;
        let y = cy + (ry * (t * 5.0).sin()) as i32;
        (x, y)
    };

    // Pre-roll until the overlay is visible and has drawn at least one frame.
    let mut preroll = 0u32;
    loop {
        let t = path_start.elapsed().as_secs_f64();
        let (x, y) = lissajous(t);
        inject_move_plain(sh, &bounds, x, y)?;
        if sh.overlay_visible.load(Ordering::Acquire)
            && sh.frames.load(Ordering::Acquire) > frames_before_preroll
        {
            break;
        }
        preroll += 1;
        if preroll > 200 {
            return Err("STATE_B: overlay did not become visible/draw during pre-roll".into());
        }
        thread::sleep(Duration::from_millis(5));
    }

    println!("STATE_B");
    self_mem("SELF_MEM_B");
    flush();
    let frames_b0 = sh.frames.load(Ordering::Acquire);
    let draw_ticks_b0 = sh.draw_ticks_total.load(Ordering::Acquire);
    let gap_ticks_b0 = sh.frame_gap_ticks_total.load(Ordering::Acquire);
    let gap_count_b0 = sh.frame_gap_count.load(Ordering::Acquire);
    let hold_start = Instant::now();
    let hold_len = Duration::from_millis(cfg.hold_ms);
    loop {
        let t = path_start.elapsed().as_secs_f64();
        let (x, y) = lissajous(t);
        inject_move_plain(sh, &bounds, x, y)?;
        if hold_start.elapsed() >= hold_len {
            break;
        }
        thread::sleep(Duration::from_millis(4));
    }
    let frames_state_b = sh.frames.load(Ordering::Acquire) - frames_b0;
    let draw_ticks_b = sh.draw_ticks_total.load(Ordering::Acquire) - draw_ticks_b0;
    let gap_ticks_b = sh.frame_gap_ticks_total.load(Ordering::Acquire) - gap_ticks_b0;
    let gap_count_b = sh.frame_gap_count.load(Ordering::Acquire) - gap_count_b0;
    let avg_draw_us = if frames_state_b > 0 {
        sh.ticks_to_us(draw_ticks_b as i64) / frames_state_b as f64
    } else {
        0.0
    };
    let avg_gap_us = if gap_count_b > 0 {
        sh.ticks_to_us(gap_ticks_b as i64) / gap_count_b as f64
    } else {
        0.0
    };
    let visible_b = sh.overlay_visible.load(Ordering::Acquire);
    let timer_b = sh.timer_active.load(Ordering::Acquire);
    println!(
        "STATE_B_END: frames={frames_state_b} overlay_visible={} timer_active={} avg_frame_cost_us={avg_draw_us:.1} avg_frame_gap_us={avg_gap_us:.1}",
        visible_b as u8, timer_b as u8
    );
    self_mem("SELF_MEM_B_END");
    flush();

    inject_button(sh, cfg.button, false)?;
    if !wait_until(2_000, || {
        !sh.overlay_visible.load(Ordering::Acquire)
            && !sh.timer_active.load(Ordering::Acquire)
    }) {
        return Err("STATE_B: overlay did not hide after fade-out".into());
    }
    if !visible_b || !timer_b {
        return Err(format!(
            "STATE_B was not active: overlay_visible={visible_b} timer_active={timer_b}"
        ));
    }
    if frames_state_b == 0 {
        return Err("STATE_B: frames during hold = 0".into());
    }

    // ------------------------------------------------------------------
    // Final idle window: hidden overlay must draw nothing.
    // ------------------------------------------------------------------
    let frames_idle0 = sh.frames.load(Ordering::Acquire);
    thread::sleep(Duration::from_millis(cfg.idle_ms));
    let frames_final_idle = sh.frames.load(Ordering::Acquire) - frames_idle0;
    let timer_idle = sh.timer_active.load(Ordering::Acquire);
    let visible_idle = sh.overlay_visible.load(Ordering::Acquire);
    if frames_final_idle != 0 {
        return Err(format!(
            "final idle frames = {frames_final_idle}, expected 0 (overlay hidden)"
        ));
    }
    if timer_idle || visible_idle {
        return Err("final idle window: timer active or overlay visible".into());
    }

    let style_total = sh.style_checks_total.load(Ordering::Acquire);
    let style_ok = sh.style_checks_ok.load(Ordering::Acquire);
    checks("overlay style checks", style_total, style_ok)?;
    let fg_total = sh.fg_checks_total.load(Ordering::Acquire);
    let fg_ok = sh.fg_checks_ok.load(Ordering::Acquire);
    if fg_total > 0 && fg_ok != fg_total {
        return Err(format!(
            "foreground window changed on overlay show ({fg_ok}/{fg_total} preserved)"
        ));
    }
    let dropped = sh.ring_dropped.load(Ordering::Acquire);
    let post_fail = sh.post_failures.load(Ordering::Acquire);
    let draw_err = sh.draw_errors.load(Ordering::Acquire);
    if dropped != 0 || post_fail != 0 || draw_err != 0 {
        return Err(format!(
            "counters not clean: ring_dropped={dropped} post_failures={post_fail} draw_errors={draw_err}"
        ));
    }
    let gesture_total = sh.gestures.lock().map(|g| g.len()).unwrap_or(0);
    if gesture_total < DRAGS + 1 {
        return Err(format!(
            "expected at least {} completed gestures, got {gesture_total}",
            DRAGS + 1
        ));
    }

    println!(
        "FRAMES_IDLE_STATE_A={frames_state_a} (window={}ms)",
        cfg.hold_ms
    );
    let drag_frame_sum: u64 = drag_frames.iter().sum();
    println!(
        "FRAMES_DURING_DRAGS={drag_frame_sum} (drag1={}, drag2={}; button held)",
        drag_frames[0], drag_frames[1]
    );
    println!(
        "FRAMES_ACTIVE_STATE_B={frames_state_b} (window={}ms, avg_frame_cost_us={avg_draw_us:.1})",
        cfg.hold_ms
    );
    println!(
        "FRAMES_FINAL_IDLE={frames_final_idle} (window={}ms)",
        cfg.idle_ms
    );
    println!(
        "OVERLAY_STYLE_CHECKS={style_ok}/{style_total} (PASS)",
    );
    println!(
        "FOREGROUND_CHECKS={fg_ok}/{fg_total} preserved{}",
        if fg_total == 0 { " (no foreground window to compare)" } else { "" }
    );
    println!("OVERLAY_VISIBLE_AT_STATE_B={}", visible_b as u8);
    println!("TIMER_ACTIVE_AT_STATE_B={}", timer_b as u8);
    println!("GESTURE_COUNT={gesture_total}");
    println!("RING_DROPPED={dropped} POST_FAILURES={post_fail} DRAW_ERRORS={draw_err}");
    println!("SELF-TEST PASS");
    flush();
    Ok(())
}
