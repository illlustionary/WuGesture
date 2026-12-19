// Milestone 0.2a: Slint capability and footprint evaluation sample.
//
// Modes:
//   (no args)        interactive showcase
//   --self-test      auto show -> STATE_B (8 s) -> hide -> STATE_A (8 s) -> quit
//   --scroll-bench   auto show, drive the 1000-row ListView, report render timings
//   --rows N         number of rows in the model (default 1000)
//   --show-dialog    open the modal overlay at startup (for screenshots)
//   --help

use std::cell::{Cell, RefCell};
use std::io::Write;
use std::rc::Rc;
use std::time::{Duration, Instant};

use slint::{ComponentHandle, ModelRc, SharedString, Timer, TimerMode, VecModel};
slint::include_modules!();

const WINDOW_TITLE: &str = "WuGesture Slint Eval";

#[derive(Clone)]
struct Args {
    self_test: bool,
    scroll_bench: bool,
    show_dialog: bool,
    rows: usize,
    hold_b_ms: u64,
    hold_a_ms: u64,
    bench_ms: u64,
}

impl Default for Args {
    fn default() -> Self {
        Self {
            self_test: false,
            scroll_bench: false,
            show_dialog: false,
            rows: 1000,
            hold_b_ms: 8000,
            hold_a_ms: 8000,
            bench_ms: 6000,
        }
    }
}

impl Args {
    fn parse() -> Self {
        let mut args = Args::default();
        let mut it = std::env::args().skip(1);
        while let Some(arg) = it.next() {
            match arg.as_str() {
                "--self-test" => args.self_test = true,
                "--scroll-bench" => args.scroll_bench = true,
                "--show-dialog" => args.show_dialog = true,
                "--rows" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<usize>().ok()) {
                        args.rows = v.max(1);
                    }
                }
                "--hold-b-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.hold_b_ms = v;
                    }
                }
                "--hold-a-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.hold_a_ms = v;
                    }
                }
                "--bench-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.bench_ms = v;
                    }
                }
                "--help" | "-h" => {
                    println!(
                        "Usage: slint-eval [--self-test] [--scroll-bench] [--rows N] [--show-dialog]\n\
                         \x20     [--hold-b-ms MS] [--hold-a-ms MS] [--bench-ms MS]"
                    );
                    std::process::exit(0);
                }
                other => eprintln!("slint-eval: ignoring unknown argument {other}"),
            }
        }
        args
    }
}

fn emit(line: String) {
    println!("{line}");
    let _ = std::io::stdout().flush();
}

fn make_rows(count: usize) -> Vec<RowData> {
    let names = ["三指下滑", "三指上滑", "四指横滑", "双指轻点", "捏合缩放", "长按拖拽"];
    let bindings = [
        "Win+Ctrl+Alt+G",
        "Win+Ctrl+Alt+H",
        "Win+Ctrl+Alt+J",
        "Win+Ctrl+Alt+K",
        "Win+Ctrl+Alt+L",
        "Win+Ctrl+Alt+M",
    ];
    let scopes = ["全部应用", "仅 WuGesture 窗口", "指定进程"];
    let categories = ["导航", "窗口管理", "媒体控制", "系统"];

    let mut rows = Vec::with_capacity(count);
    for i in 0..count {
        let label: SharedString = format!("{:04} · {}", i + 1, names[i % names.len()]).into();
        rows.push(RowData {
            index: i as i32,
            name: label,
            binding: bindings[i % bindings.len()].into(),
            scope: scopes[i % scopes.len()].into(),
            enabled: i % 5 != 0,
            category: categories[i % categories.len()].into(),
        });
    }
    rows
}

fn wire_callbacks(app: &AppWindow) {
    let weak = app.as_weak();
    app.on_minimize_window(move || {
        if let Some(app) = weak.upgrade() {
            let _ = app.window().set_minimized(true);
        }
    });

    let weak = app.as_weak();
    app.on_maximize_window(move || {
        if let Some(app) = weak.upgrade() {
            let win = app.window();
            win.set_maximized(!win.is_maximized());
        }
    });

    let weak = app.as_weak();
    app.on_close_window(move || {
        if let Some(app) = weak.upgrade() {
            let _ = app.window().hide();
        }
        let _ = slint::quit_event_loop();
    });

    let weak = app.as_weak();
    app.on_reset_requested(move || {
        if let Some(app) = weak.upgrade() {
            app.set_gesture_name("三指下滑".into());
            app.set_note("在此输入中文备注，验证 IME 组词与候选窗。".into());
            app.set_scope_index(0);
            app.set_global_enabled(true);
            app.set_show_toast(true);
            app.set_dialog_note("".into());
            app.set_selected_row(0);
            app.set_scroll_pos(0.0);
        }
    });
}

fn start_watchdog() {
    std::thread::spawn(|| {
        std::thread::sleep(Duration::from_secs(90));
        emit("WATCHDOG_TIMEOUT self-test exceeded 90 s".into());
        std::process::exit(124);
    });
}

fn schedule_window_diagnostics(tag: &'static str, delay_ms: u64) {
    Timer::single_shot(Duration::from_millis(delay_ms), move || {
        print_window_diagnostics(tag);
    });
}

fn run_self_test(app: AppWindow, args: Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();

    // Count completed Slint renders during STATE_B (phase 1) and STATE_A (phase 2) to correlate
    // with the probe's idle CPU samples.
    let phase = Rc::new(Cell::new(0u8));
    let frames_b = Rc::new(Cell::new(0u32));
    let frames_a = Rc::new(Cell::new(0u32));
    let notifier_status = {
        let phase = phase.clone();
        let fb = frames_b.clone();
        let fa = frames_a.clone();
        match app.window().set_rendering_notifier(move |state, _api| {
            if matches!(state, slint::RenderingState::AfterRendering) {
                match phase.get() {
                    1 => fb.set(fb.get() + 1),
                    2 => fa.set(fa.get() + 1),
                    _ => {}
                }
            }
        }) {
            Ok(()) => "ok",
            Err(_) => "unavailable",
        }
    };

    let weak = app.as_weak();
    app.show()?;
    emit(format!(
        "SELFTEST start pid={} rows={} hold_b_ms={} hold_a_ms={} state_a=minimized backend_env={} notifier={}",
        std::process::id(),
        args.rows,
        args.hold_b_ms,
        args.hold_a_ms,
        std::env::var("SLINT_BACKEND").unwrap_or_else(|_| "<default>".into()),
        notifier_status
    ));

    let weak_b = weak.clone();
    let phase_b = phase.clone();
    let fb_b = frames_b.clone();
    let fa_b = frames_a.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        phase_b.set(1);
        print_window_diagnostics("STATE_B");
        let win = app.window();
        let size = win.size();
        emit(format!(
            "STATE_B t_ms={} visible={} minimized={} maximized={} scale_factor={:.3} physical_size={}x{}",
            t0.elapsed().as_millis(),
            win.is_visible(),
            win.is_minimized(),
            win.is_maximized(),
            win.scale_factor(),
            size.width,
            size.height
        ));

        let weak_hide = weak_b.clone();
        let phase_hide = phase_b.clone();
        let fb_hide = fb_b.clone();
        let fa_hide = fa_b.clone();
        let hold_b = args.hold_b_ms;
        Timer::single_shot(Duration::from_millis(hold_b), move || {
            let Some(app) = weak_hide.upgrade() else { return };
            // NOTE: window.hide() is not used here: in Slint 1.19 hiding the last window ends
            // the desktop event loop, so STATE_A could never be reached. Minimizing keeps the
            // process and its event loop alive, matching the "background idle" state.
            app.window().set_minimized(true);
            phase_hide.set(2);
            emit(format!("SELFTEST minimize_requested t_ms={}", t0.elapsed().as_millis()));

            let weak_a = weak_hide.clone();
            let fb_a = fb_hide.clone();
            let fa_a = fa_hide.clone();
            // Give the windowing system a moment to settle in the minimized state before STATE_A.
            Timer::single_shot(Duration::from_millis(500), move || {
                let Some(app) = weak_a.upgrade() else { return };
                print_window_diagnostics("STATE_A");
                let win = app.window();
                emit(format!(
                    "STATE_A t_ms={} visible={} minimized={} maximized={} frames_b={} frames_a={}",
                    t0.elapsed().as_millis(),
                    win.is_visible(),
                    win.is_minimized(),
                    win.is_maximized(),
                    fb_a.get(),
                    fa_a.get()
                ));

                let fb_end = fb_a.clone();
                let fa_end = fa_a.clone();
                let hold_a = args.hold_a_ms;
                Timer::single_shot(Duration::from_millis(hold_a), move || {
                    emit(format!(
                        "STATE_END t_ms={} frames_b={} frames_a={}",
                        t0.elapsed().as_millis(),
                        fb_end.get(),
                        fa_end.get()
                    ));
                    let _ = slint::quit_event_loop();
                });
            });
        });
    });

    app.run()?;
    emit(format!("SELFTEST exit t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

#[derive(Default)]
struct FrameStats {
    before: Option<Instant>,
    durations_ms: Vec<f64>,
    tick_times: Vec<Instant>,
}

fn percentile(sorted: &[f64], p: f64) -> f64 {
    if sorted.is_empty() {
        return 0.0;
    }
    let idx = ((sorted.len() - 1) as f64 * p).round() as usize;
    sorted[idx.min(sorted.len() - 1)]
}

fn run_scroll_bench(app: AppWindow, args: Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let weak = app.as_weak();
    let stats = Rc::new(RefCell::new(FrameStats::default()));
    let active = Rc::new(Cell::new(false));
    let running = Rc::new(Cell::new(true));

    let stats_cb = stats.clone();
    let active_cb = active.clone();
    let notifier_res = app.window().set_rendering_notifier(move |state, _api| {
        if !active_cb.get() {
            return;
        }
        match state {
            slint::RenderingState::BeforeRendering => {
                stats_cb.borrow_mut().before = Some(Instant::now());
            }
            slint::RenderingState::AfterRendering => {
                let mut s = stats_cb.borrow_mut();
                if let Some(before) = s.before.take() {
                    s.durations_ms.push(before.elapsed().as_secs_f64() * 1000.0);
                }
            }
            _ => {}
        }
    });

    app.show()?;
    emit(format!(
        "SCROLL_BENCH start pid={} rows={} duration_ms={} row_height=38 backend_env={} notifier={}",
        std::process::id(),
        args.rows,
        args.bench_ms,
        std::env::var("SLINT_BACKEND").unwrap_or_else(|_| "<default>".into()),
        match &notifier_res {
            Ok(()) => "ok".to_string(),
            Err(err) => format!("err:{err}"),
        }
    ));

    let weak_start = weak.clone();
    let stats_start = stats.clone();
    let active_start = active.clone();
    let running_start = running.clone();
    let bench_ms = args.bench_ms;
    let rows = args.rows as f32;
    // Slint's Timer stops when dropped, so keep the repeating timer alive for the process lifetime.
    let scroll_timer: &'static Timer = Box::leak(Box::new(Timer::default()));
    Timer::single_shot(Duration::from_millis(700), move || {
        let Some(_app) = weak_start.upgrade() else { return };
        active_start.set(true);
        emit(format!("SCROLL_BENCH active t_ms={}", t0.elapsed().as_millis()));

        let weak_tick = weak_start.clone();
        let stats_tick = stats_start.clone();
        let running_tick = running_start.clone();
        let mut tick_count: u32 = 0;
        let mut pos: f32 = 0.0;

        scroll_timer.start(TimerMode::Repeated, Duration::from_millis(16), move || {
            if !running_tick.get() {
                return;
            }
            let Some(app) = weak_tick.upgrade() else { return };
            stats_tick.borrow_mut().tick_times.push(Instant::now());
            tick_count += 1;
            // 2 rows per tick = 76 logical px per tick, ~4750 px/s at 60 Hz.
            pos += 2.0;
            if pos > rows - 16.0 {
                pos = 0.0;
            }
            app.set_scroll_pos(pos);
            // content-y is bound to scroll-pos, but the ListView does not always schedule a
            // redraw for host-driven viewport changes; request one explicitly per step.
            app.window().request_redraw();
            if tick_count == 1 {
                emit(format!("SCROLL_BENCH first_tick t_ms={}", t0.elapsed().as_millis()));
            }
        });

        let stats_finish = stats_start.clone();
        let active_finish = active_start.clone();
        let running_finish = running_start.clone();
        Timer::single_shot(Duration::from_millis(bench_ms), move || {
            running_finish.set(false);
            active_finish.set(false);
            let s = stats_finish.borrow();
            let mut durations = s.durations_ms.clone();
            durations.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
            let n = durations.len();
            let mean = if n > 0 { durations.iter().sum::<f64>() / n as f64 } else { 0.0 };
            let tick_span_s = if s.tick_times.len() >= 2 {
                s.tick_times
                    .last()
                    .unwrap()
                    .duration_since(*s.tick_times.first().unwrap())
                    .as_secs_f64()
            } else {
                0.0
            };
            let tick_hz = if tick_span_s > 0.0 {
                (s.tick_times.len() - 1) as f64 / tick_span_s
            } else {
                0.0
            };
            emit(format!(
                "SCROLL_BENCH result frames={} duration_s={:.2} render_ms_mean={:.3} render_ms_p50={:.3} render_ms_p95={:.3} render_ms_p99={:.3} render_ms_max={:.3} timer_ticks={} timer_hz={:.1}",
                n,
                bench_ms as f64 / 1000.0,
                mean,
                percentile(&durations, 0.50),
                percentile(&durations, 0.95),
                percentile(&durations, 0.99),
                durations.last().copied().unwrap_or(0.0),
                s.tick_times.len(),
                tick_hz,
            ));
            Timer::single_shot(Duration::from_millis(150), || {
                let _ = slint::quit_event_loop();
            });
        });
    });

    app.run()?;
    emit(format!("SCROLL_BENCH exit t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

fn main() -> Result<(), slint::PlatformError> {
    let args = Args::parse();
    if args.self_test || args.scroll_bench {
        start_watchdog();
    }

    let app = AppWindow::new()?;
    app.set_rows(ModelRc::new(VecModel::from(make_rows(args.rows))));
    app.set_selected_row(3);
    app.set_dialog_open(args.show_dialog);
    wire_callbacks(&app);
    // Keep the 1180x760 logical sample inside the 125% scaled 1920x1080 work area (winit defaults to 256,256).
    app.window().set_position(slint::LogicalPosition::new(60.0, 24.0));

    if args.self_test {
        run_self_test(app, args)
    } else if args.scroll_bench {
        run_scroll_bench(app, args)
    } else {
        app.show()?;
        schedule_window_diagnostics("INTERACTIVE", 600);
        app.run()
    }
}

// ---------------------------------------------------------------------------
// Win32 diagnostics: confirm actual window style and DPI awareness context.
// ---------------------------------------------------------------------------

#[cfg(windows)]
fn print_window_diagnostics(tag: &str) {
    use windows::core::BOOL;
    use windows::Win32::Foundation::{HWND, LPARAM, RECT};
    use windows::Win32::UI::HiDpi::{
        AreDpiAwarenessContextsEqual, GetAwarenessFromDpiAwarenessContext, GetDpiForWindow,
        GetWindowDpiAwarenessContext, DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2,
    };
    use windows::Win32::UI::WindowsAndMessaging::{
        EnumWindows, GetWindowLongPtrW, GetWindowRect, GetWindowTextW, GetWindowThreadProcessId,
        IsWindowVisible, GWL_STYLE, WS_CAPTION, WS_MAXIMIZEBOX, WS_MINIMIZEBOX, WS_POPUP,
        WS_SYSMENU, WS_THICKFRAME,
    };

    struct Search {
        pid: u32,
        expected: &'static str,
        found: Option<HWND>,
    }

    unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
        let search = &mut *(lparam.0 as *mut Search);
        let mut pid = 0u32;
        let _ = GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == search.pid {
            let mut buf = [0u16; 256];
            let len = GetWindowTextW(hwnd, &mut buf);
            if len > 0 {
                let title = String::from_utf16_lossy(&buf[..len as usize]);
                if title == search.expected {
                    search.found = Some(hwnd);
                    return BOOL(0);
                }
            }
        }
        BOOL(1)
    }

    let mut search = Search { pid: std::process::id(), expected: WINDOW_TITLE, found: None };
    unsafe {
        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut search as *mut _ as isize));
    }
    let Some(hwnd) = search.found else {
        emit(format!("WINDOW_DIAG tag={tag} found=false pid={}", std::process::id()));
        return;
    };

    unsafe {
        let style = GetWindowLongPtrW(hwnd, GWL_STYLE) as u32;
        let visible = IsWindowVisible(hwnd).as_bool();
        let mut rect = RECT::default();
        let _ = GetWindowRect(hwnd, &mut rect);
        let ctx = GetWindowDpiAwarenessContext(hwnd);
        let awareness = GetAwarenessFromDpiAwarenessContext(ctx).0;
        let pmv2 = AreDpiAwarenessContextsEqual(ctx, DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2).as_bool();
        let dpi = GetDpiForWindow(hwnd);
        emit(format!(
            "WINDOW_DIAG tag={tag} found=true hwnd=0x{:X} visible={} style=0x{:08X} caption={} thickframe={} sysmenu={} minbox={} maxbox={} popup={} dpi_awareness={} pmv2={} dpi={} window_px={}x{}",
            hwnd.0 as usize,
            visible,
            style,
            (style & WS_CAPTION.0) == WS_CAPTION.0,
            (style & WS_THICKFRAME.0) != 0,
            (style & WS_SYSMENU.0) != 0,
            (style & WS_MINIMIZEBOX.0) != 0,
            (style & WS_MAXIMIZEBOX.0) != 0,
            (style & WS_POPUP.0) != 0,
            awareness,
            pmv2,
            dpi,
            rect.right - rect.left,
            rect.bottom - rect.top,
        ));
    }
}

#[cfg(not(windows))]
fn print_window_diagnostics(tag: &str) {
    emit(format!("WINDOW_DIAG tag={tag} unsupported_platform=true"));
}

