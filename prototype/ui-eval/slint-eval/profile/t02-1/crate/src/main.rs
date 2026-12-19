// Stage 0 T0.1 (W5-W7): Slint variant test harness.
//
// Derived from prototype/ui-eval/slint-eval/src/main.rs (unchanged files there),
// adding:
//   --lifecycle <mode>   window lifecycle / tray-residency experiments (W6)
//     default-hide      show -> hide() under slint::run_event_loop() (expect loop exit)
//     minimize-restore  show -> minimize -> restore (default run_event_loop)
//     until-quit-hide   show -> hide() under run_event_loop_until_quit() -> show() again
//     until-quit-drop   show -> hide()+drop component under run_event_loop_until_quit() -> recreate+show
//     tray-hide         window + SystemTrayIcon shown -> hide window -> tray click callback -> show
//     tray-drop         window + SystemTrayIcon shown -> hide+drop window -> recreate+show
//   --self-test          same protocol as slint-eval: B (shown) -> A (minimized) -> exit
//   --scroll-bench       same protocol as slint-eval: 1000-row ListView scroll render timings
//   --rows N, --hold-ms MS, --hold-b-ms MS, --hold-a-ms MS, --bench-ms MS

use std::cell::{Cell, RefCell};
use std::collections::VecDeque;
use std::io::Write;
use std::rc::Rc;
use std::time::{Duration, Instant};

use slint::{
    ComponentHandle, Image, ModelRc, Rgba8Pixel, SharedPixelBuffer, SharedString, Timer, TimerMode,
    VecModel,
};
slint::include_modules!();

const WINDOW_TITLE: &str = "WuGesture Slint Eval";

#[derive(Clone)]
struct Args {
    self_test: bool,
    scroll_bench: bool,
    scroll_test: bool,
    scroll_demo: bool,
    lifecycle: Option<String>,
    show_dialog: bool,
    rows: usize,
    hold_b_ms: u64,
    hold_a_ms: u64,
    hold_ms: u64,
    bench_ms: u64,
    // T0.2-1 real-scroll experiment options
    step_ms: u64,
    steps: u32,
    scroll_ms: u64,
    settle_ms: u64,
    warmup_ms: u64,
    shot_dir: Option<String>,
}

impl Default for Args {
    fn default() -> Self {
        Self {
            self_test: false,
            scroll_bench: false,
            scroll_test: false,
            scroll_demo: false,
            lifecycle: None,
            show_dialog: false,
            rows: 1000,
            hold_b_ms: 8000,
            hold_a_ms: 8000,
            hold_ms: 7600,
            bench_ms: 6000,
            step_ms: 16,
            steps: 375,
            scroll_ms: 6000,
            settle_ms: 600,
            warmup_ms: 250,
            shot_dir: None,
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
                "--scroll-test" => args.scroll_test = true,
                "--scroll-demo" => args.scroll_demo = true,
                "--show-dialog" => args.show_dialog = true,
                "--step-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.step_ms = v.max(1);
                    }
                }
                "--steps" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u32>().ok()) {
                        args.steps = v.max(1);
                    }
                }
                "--scroll-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.scroll_ms = v.max(100);
                    }
                }
                "--settle-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.settle_ms = v;
                    }
                }
                "--warmup-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.warmup_ms = v;
                    }
                }
                "--shot-dir" => {
                    if let Some(v) = it.next() {
                        args.shot_dir = Some(v);
                    }
                }
                "--lifecycle" => {
                    if let Some(v) = it.next() {
                        args.lifecycle = Some(v);
                    }
                }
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
                "--hold-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.hold_ms = v;
                    }
                }
                "--bench-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.bench_ms = v;
                    }
                }
                "--help" | "-h" => {
                    println!(
                        "Usage: slint-variant [--self-test] [--scroll-bench] [--scroll-test] [--scroll-demo]\n\
                         \x20     [--lifecycle MODE] [--rows N] [--step-ms MS] [--steps N] [--scroll-ms MS]\n\
                         \x20     [--settle-ms MS] [--warmup-ms MS] [--shot-dir DIR]\n\
                         \x20     [--show-dialog] [--hold-b-ms MS] [--hold-a-ms MS] [--hold-ms MS] [--bench-ms MS]\n\
                         \x20     lifecycle modes: default-hide | minimize-restore | until-quit-hide | until-quit-drop | tray-hide | tray-drop\n\
                         \x20     T0.2-1 modes: --scroll-test (perf) | --scroll-demo (screenshots before/mid/after)"
                    );
                    std::process::exit(0);
                }
                other => eprintln!("slint-variant: ignoring unknown argument {other}"),
            }
        }
        args
    }
}

fn emit(line: String) {
    println!("{line}");
    let _ = std::io::stdout().flush();
}

fn backend_env() -> String {
    std::env::var("SLINT_BACKEND").unwrap_or_else(|_| "<default>".into())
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

fn build_app(rows: usize, show_dialog: bool) -> Result<AppWindow, slint::PlatformError> {
    let app = AppWindow::new()?;
    app.set_rows(ModelRc::new(VecModel::from(make_rows(rows))));
    app.set_selected_row(3);
    app.set_dialog_open(show_dialog);
    wire_callbacks(&app);
    // T0.2-1: keep the 1180x760 logical window in the bottom-right corner of the
    // 1920x1080@125% work area, non-topmost, away from the common top-left area.
    app.window().set_position(slint::LogicalPosition::new(356.0, 72.0));
    Ok(app)
}

fn start_watchdog() {
    start_watchdog_secs(90);
}

fn start_watchdog_secs(secs: u64) {
    std::thread::spawn(move || {
        std::thread::sleep(Duration::from_secs(secs));
        emit(format!("WATCHDOG_TIMEOUT exceeded {secs} s"));
        std::process::exit(124);
    });
}

fn install_frame_counter(app: &AppWindow) -> (Rc<Cell<u32>>, String) {
    let frames = Rc::new(Cell::new(0u32));
    let f = frames.clone();
    let status = match app.window().set_rendering_notifier(move |state, _api| {
        if matches!(state, slint::RenderingState::AfterRendering) {
            f.set(f.get() + 1);
        }
    }) {
        Ok(()) => "ok".to_string(),
        Err(err) => format!("err:{err}"),
    };
    (frames, status)
}

fn emit_state_app(t0: Instant, name: &str, frames: &Rc<Cell<u32>>, app: &AppWindow, note: &str) {
    let win = app.window();
    emit(format!(
        "STATE_{name} t_ms={} frames_total={} visible={} minimized={} maximized={} scale_factor={:.3}{}{}",
        t0.elapsed().as_millis(),
        frames.get(),
        win.is_visible(),
        win.is_minimized(),
        win.is_maximized(),
        win.scale_factor(),
        if note.is_empty() { String::new() } else { format!(" {note}") },
        ""
    ));
    print_process_windows(name);
}

fn emit_state_bare(t0: Instant, name: &str, frames: &Rc<Cell<u32>>, note: &str) {
    emit(format!(
        "STATE_{name} t_ms={} frames_total={}{}",
        t0.elapsed().as_millis(),
        frames.get(),
        if note.is_empty() { String::new() } else { format!(" {note}") }
    ));
    print_process_windows(name);
}

fn make_tray_icon() -> Image {
    let mut buf = SharedPixelBuffer::<Rgba8Pixel>::new(16, 16);
    for (i, p) in buf.make_mut_slice().iter_mut().enumerate() {
        let x = i % 16;
        let y = i / 16;
        let inside = (2..14).contains(&x) && (2..14).contains(&y);
        // Blue rounded-ish square with a lighter "W"-like diagonal accent.
        if !inside {
            *p = Rgba8Pixel { r: 0, g: 0, b: 0, a: 0 };
        } else if (x == y) || (x + y == 15) || (y > 9 && (x == 5 || x == 10)) {
            *p = Rgba8Pixel { r: 245, g: 247, b: 250, a: 255 };
        } else {
            *p = Rgba8Pixel { r: 37, g: 99, b: 235, a: 255 };
        }
    }
    Image::from_rgba8(buf)
}

// ---------------------------------------------------------------------------
// W5 baseline self-test (identical protocol to slint-eval --self-test)
// ---------------------------------------------------------------------------

fn run_self_test(app: AppWindow, args: Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();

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
        backend_env(),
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
            app.window().set_minimized(true);
            phase_hide.set(2);
            emit(format!("SELFTEST minimize_requested t_ms={}", t0.elapsed().as_millis()));

            let weak_a = weak_hide.clone();
            let fb_a = fb_hide.clone();
            let fa_a = fa_hide.clone();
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

// ---------------------------------------------------------------------------
// W5 scroll bench (identical protocol to slint-eval --scroll-bench)
// ---------------------------------------------------------------------------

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
        backend_env(),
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
            pos += 2.0;
            if pos > rows - 16.0 {
                pos = 0.0;
            }
            app.set_scroll_pos(pos);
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

// ---------------------------------------------------------------------------
// W6 lifecycle tests
// ---------------------------------------------------------------------------

/// Show -> hide() while the event loop was started with slint::run_event_loop()
/// (the same loop that ComponentHandle::run()/app.run() uses). Expect the loop
/// to return as soon as the last window is hidden.
fn lifecycle_default_hide(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let weak = app.as_weak();
    app.show()?;
    emit(format!(
        "LIFECYCLE mode=default-hide pid={} rows={} hold_ms={} backend_env={} notifier={}",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    let weak_b = weak.clone();
    let frames_b = frames.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &app, "");
        let weak_h = weak_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            let Some(app) = weak_h.upgrade() else { return };
            let _ = app.window().hide();
            emit(format!(
                "MARK hide_called t_ms={} is_visible={}",
                t0.elapsed().as_millis(),
                app.window().is_visible()
            ));
            print_process_windows("JUST_HIDDEN");
        });
    });

    slint::run_event_loop()?;
    emit(format!(
        "MARK event_loop_returned t_ms={} (default run_event_loop returned after hide)",
        t0.elapsed().as_millis()
    ));
    Ok(())
}

/// Show -> minimize -> restore, using the default run_event_loop.
fn lifecycle_minimize_restore(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let weak = app.as_weak();
    app.show()?;
    emit(format!(
        "LIFECYCLE mode=minimize-restore pid={} rows={} hold_ms={} backend_env={} notifier={}",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    let weak_b = weak.clone();
    let frames_b = frames.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &app, "");
        drop(app);

        let weak_a = weak_b.clone();
        let frames_a = frames_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            {
                let Some(app) = weak_a.upgrade() else { return };
                app.window().set_minimized(true);
                emit(format!("MARK minimize_requested t_ms={}", t0.elapsed().as_millis()));
            }
            let weak_a2 = weak_a.clone();
            let frames_a2 = frames_a.clone();
            Timer::single_shot(Duration::from_millis(600), move || {
                let start_a = frames_a2.get();
                {
                    let Some(app) = weak_a2.upgrade() else { return };
                    emit_state_app(t0, "A", &frames_a2, &app, "");
                    drop(app);
                }
                let weak_r = weak_a2.clone();
                let frames_r = frames_a2.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    emit(format!(
                        "MARK frames_A rendered_in_A={}",
                        frames_r.get().saturating_sub(start_a)
                    ));
                    {
                        let Some(app) = weak_r.upgrade() else { return };
                        app.window().set_minimized(false);
                        emit(format!("MARK restore_requested t_ms={}", t0.elapsed().as_millis()));
                    }
                    let weak_r2 = weak_r.clone();
                    let frames_r2 = frames_r.clone();
                    Timer::single_shot(Duration::from_millis(800), move || {
                        let start_r = frames_r2.get();
                        {
                            let Some(app) = weak_r2.upgrade() else { return };
                            emit_state_app(t0, "R", &frames_r2, &app, "restored_from_minimized=1");
                            drop(app);
                        }
                        let weak_end = weak_r2.clone();
                        let frames_end = frames_r2.clone();
                        Timer::single_shot(Duration::from_millis(hold), move || {
                            let rendered_r = frames_end.get().saturating_sub(start_r);
                            emit(format!(
                                "MARK frames_R rendered_in_R={}",
                                rendered_r
                            ));
                            let vis = weak_end.upgrade().map(|app| {
                                (
                                    app.window().is_visible(),
                                    app.window().is_minimized(),
                                    frames_end.get(),
                                )
                            });
                            if let Some((v, m, f)) = vis {
                                emit(format!(
                                    "STATE_END t_ms={} frames_total={} visible={} minimized={} frames_R={}",
                                    t0.elapsed().as_millis(),
                                    f,
                                    v,
                                    m,
                                    rendered_r
                                ));
                            } else {
                                emit(format!("STATE_END t_ms={} frames_total={}", t0.elapsed().as_millis(), frames_end.get()));
                            }
                            let _ = slint::quit_event_loop();
                        });
                    });
                });
            });
        });
    });

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

/// Show -> hide() under slint::run_event_loop_until_quit() -> show() again.
/// Component is kept alive across hide (no drop).
fn lifecycle_until_quit_hide(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let weak = app.as_weak();
    app.show()?;
    emit(format!(
        "LIFECYCLE mode=until-quit-hide pid={} rows={} hold_ms={} backend_env={} notifier={}",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    let weak_b = weak.clone();
    let frames_b = frames.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &app, "");
        drop(app);
        let weak_h0 = weak_b.clone();
        let frames_h0 = frames_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
        {
            let Some(app) = weak_h0.upgrade() else { return };
            let _ = app.window().hide();
            emit(format!(
                "MARK hide_called t_ms={} is_visible={}",
                t0.elapsed().as_millis(),
                app.window().is_visible()
            ));
        }
        let weak_h = weak_h0.clone();
        let frames_h = frames_h0.clone();
        Timer::single_shot(Duration::from_millis(600), move || {
            let start_h = frames_h.get();
            {
                let Some(app) = weak_h.upgrade() else { return };
                emit_state_app(t0, "H", &frames_h, &app, "hidden_component_alive=1");
                drop(app);
            }
            let weak_r = weak_h.clone();
            let frames_r = frames_h.clone();
            Timer::single_shot(Duration::from_millis(hold), move || {
                emit(format!(
                    "MARK frames_H rendered_in_H={}",
                    frames_r.get().saturating_sub(start_h)
                ));
                {
                    let Some(app) = weak_r.upgrade() else { return };
                    let r = app.show();
                    emit(format!(
                        "MARK reshow_called t_ms={} result={:?} is_visible={}",
                        t0.elapsed().as_millis(),
                        r.is_ok(),
                        app.window().is_visible()
                    ));
                }
                let weak_r2 = weak_r.clone();
                let frames_r2 = frames_r.clone();
                Timer::single_shot(Duration::from_millis(800), move || {
                    let start_r = frames_r2.get();
                    {
                        let Some(app) = weak_r2.upgrade() else { return };
                        emit_state_app(t0, "R", &frames_r2, &app, "reshown=1");
                        drop(app);
                    }
                    let weak_end = weak_r2.clone();
                    let frames_end = frames_r2.clone();
                    Timer::single_shot(Duration::from_millis(hold), move || {
                        let rendered_r = frames_end.get().saturating_sub(start_r);
                        emit(format!("MARK frames_R rendered_in_R={}", rendered_r));
                        if let Some(app) = weak_end.upgrade() {
                            emit(format!(
                                "STATE_END t_ms={} frames_total={} visible={} minimized={} frames_R={}",
                                t0.elapsed().as_millis(),
                                frames_end.get(),
                                app.window().is_visible(),
                                app.window().is_minimized(),
                                rendered_r
                            ));
                        } else {
                            emit(format!("STATE_END t_ms={} frames_total={}", t0.elapsed().as_millis(), frames_end.get()));
                        }
                        let _ = slint::quit_event_loop();
                    });
                });
            });
        });
        });
    });

    slint::run_event_loop_until_quit()?;
    emit(format!("MARK event_loop_exited t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

/// Show -> hide()+drop component under run_event_loop_until_quit() -> create a
/// brand new window and show it.
fn lifecycle_until_quit_drop(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let weak = app.as_weak();
    let slot: Rc<RefCell<Option<AppWindow>>> = Rc::new(RefCell::new(Some(app)));
    if let Some(a) = slot.borrow().as_ref() {
        a.show()?;
    }
    emit(format!(
        "LIFECYCLE mode=until-quit-drop pid={} rows={} hold_ms={} backend_env={} notifier={}",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    {
        let weak_b = weak.clone();
        let frames_b = frames.clone();
        let slot_b = slot.clone();
        Timer::single_shot(Duration::from_millis(400), move || {
            {
                let Some(app) = weak_b.upgrade() else { return };
                emit_state_app(t0, "B", &frames_b, &app, "");
            }
            let weak_d = weak_b.clone();
            let frames_d = frames_b.clone();
            let slot_d = slot_b.clone();
            Timer::single_shot(Duration::from_millis(hold), move || {
                let taken = slot_d.borrow_mut().take();
                if let Some(app) = taken {
                    let _ = app.window().hide();
                    emit(format!("MARK hide_called t_ms={}", t0.elapsed().as_millis()));
                    print_process_windows("HIDDEN_BEFORE_DROP");
                    drop(app);
                    emit(format!("MARK component_dropped t_ms={}", t0.elapsed().as_millis()));
                } else {
                    emit("ERROR nothing_to_drop".into());
                }
                print_process_windows("AFTER_DROP");

                let frames_d2 = frames_d.clone();
                let slot_d2 = slot_d.clone();
                Timer::single_shot(Duration::from_millis(800), move || {
                    emit_state_bare(t0, "D", &frames_d2, "main_window_destroyed_loop_alive=1");
                    let slot_r = slot_d2.clone();
                    let rows_r = rows;
                    let hold_r = hold;
                    Timer::single_shot(Duration::from_millis(hold), move || {
                        match build_app(rows_r, false) {
                            Ok(app2) => {
                                let (frames2, notifier2) = install_frame_counter(&app2);
                                *slot_r.borrow_mut() = Some(app2);
                                if let Some(a) = slot_r.borrow().as_ref() {
                                    let _ = a.show();
                                }
                                emit(format!(
                                    "MARK recreated_shown t_ms={} notifier2={}",
                                    t0.elapsed().as_millis(),
                                    notifier2
                                ));
                                let frames_r = frames2.clone();
                                let slot_r2 = slot_r.clone();
                                Timer::single_shot(Duration::from_millis(800), move || {
                                    {
                                        let borrow = slot_r2.borrow();
                                        if let Some(a) = borrow.as_ref() {
                                            emit_state_app(t0, "R", &frames_r, a, "recreated_window=1");
                                        }
                                    }
                                    let frames_end = frames_r.clone();
                                    let slot_end = slot_r2.clone();
                                    Timer::single_shot(Duration::from_millis(hold_r), move || {
                                        {
                                            let borrow = slot_end.borrow();
                                            if let Some(a) = borrow.as_ref() {
                                                emit(format!(
                                                    "STATE_END t_ms={} frames_total={} visible={} minimized={} frames_R={}",
                                                    t0.elapsed().as_millis(),
                                                    frames_end.get(),
                                                    a.window().is_visible(),
                                                    a.window().is_minimized(),
                                                    frames_end.get()
                                                ));
                                            } else {
                                                emit(format!("STATE_END t_ms={} frames_total={}", t0.elapsed().as_millis(), frames_end.get()));
                                            }
                                        }
                                        let _ = slint::quit_event_loop();
                                    });
                                });
                            }
                            Err(err) => {
                                emit(format!(
                                    "ERROR recreate_failed t_ms={} err={err}",
                                    t0.elapsed().as_millis()
                                ));
                                let _ = slint::quit_event_loop();
                            }
                        }
                    });
                });
            });
        });
    }

    slint::run_event_loop_until_quit()?;
    emit(format!("MARK event_loop_exited t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

/// Window + SystemTrayIcon shown; hide window; default run_event_loop() must stay
/// alive because the tray icon is visible; invoke the tray `clicked` callback and
/// expect it to re-show the window.
fn lifecycle_tray_hide(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let tray = TrayIcon::new()?;
    tray.set_tray_icon(make_tray_icon());
    tray.set_tip("WuGesture Slint Variant".into());
    let app_weak = app.as_weak();
    tray.on_show_window(move || {
        if let Some(app) = app_weak.upgrade() {
            let r = app.show();
            emit(format!(
                "MARK tray_click_reshow t_ms={} result={:?} visible={}",
                t0.elapsed().as_millis(),
                r.is_ok(),
                app.window().is_visible()
            ));
        }
    });
    app.show()?;
    tray.show()?;
    emit(format!(
        "LIFECYCLE mode=tray-hide pid={} rows={} hold_ms={} backend_env={} notifier={} tray_shown=1",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    let tray_cb = tray.clone_strong();
    let weak_b = app.as_weak();
    let frames_b = frames.clone();
    Timer::single_shot(Duration::from_millis(500), move || {
        let tray_cb2 = tray_cb;
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &app, "tray_shown=1");
        drop(app);
        let weak_h0 = weak_b.clone();
        let frames_h0 = frames_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
        {
            let Some(app) = weak_h0.upgrade() else { return };
            let _ = app.window().hide();
            emit(format!(
                "MARK hide_called t_ms={} is_visible={}",
                t0.elapsed().as_millis(),
                app.window().is_visible()
            ));
        }
        let weak_h = weak_h0.clone();
        let frames_h = frames_h0.clone();
        Timer::single_shot(Duration::from_millis(700), move || {
            let start_h = frames_h.get();
            {
                let Some(app) = weak_h.upgrade() else { return };
                emit_state_app(t0, "H", &frames_h, &app, "hidden_tray_visible=1");
                drop(app);
            }
            let weak_r = weak_h.clone();
            let frames_r = frames_h.clone();
            let tray_cb3 = tray_cb2;
            Timer::single_shot(Duration::from_millis(hold), move || {
                emit(format!(
                    "MARK frames_H rendered_in_H={}",
                    frames_r.get().saturating_sub(start_h)
                ));
                // Exercise the tray `clicked` callback (same path a real left-click takes).
                emit(format!("MARK tray_click_invoked t_ms={}", t0.elapsed().as_millis()));
                tray_cb3.invoke_show_window();
                let weak_r2 = weak_r.clone();
                let frames_r2 = frames_r.clone();
                Timer::single_shot(Duration::from_millis(800), move || {
                    let start_r = frames_r2.get();
                    {
                        let Some(app) = weak_r2.upgrade() else { return };
                        emit_state_app(t0, "R", &frames_r2, &app, "reshown_after_tray=1");
                        drop(app);
                    }
                    let weak_end = weak_r2.clone();
                    let frames_end = frames_r2.clone();
                    Timer::single_shot(Duration::from_millis(hold), move || {
                        let rendered_r = frames_end.get().saturating_sub(start_r);
                        emit(format!("MARK frames_R rendered_in_R={}", rendered_r));
                        if let Some(app) = weak_end.upgrade() {
                            emit(format!(
                                "STATE_END t_ms={} frames_total={} visible={} minimized={} frames_R={}",
                                t0.elapsed().as_millis(),
                                frames_end.get(),
                                app.window().is_visible(),
                                app.window().is_minimized(),
                                rendered_r
                            ));
                        } else {
                            emit(format!("STATE_END t_ms={} frames_total={}", t0.elapsed().as_millis(), frames_end.get()));
                        }
                        let _ = slint::quit_event_loop();
                    });
                });
            });
        });
        });
    });

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    let _ = tray.hide();
    Ok(())
}

/// Window + SystemTrayIcon shown; hide and DROP the window component; the tray
/// keeps the default run_event_loop() alive; then create a brand new window.
fn lifecycle_tray_drop(rows: usize, hold: u64) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let app = build_app(rows, false)?;
    let (frames, notifier) = install_frame_counter(&app);
    let tray = TrayIcon::new()?;
    tray.set_tray_icon(make_tray_icon());
    tray.set_tip("WuGesture Slint Variant".into());
    let slot: Rc<RefCell<Option<AppWindow>>> = Rc::new(RefCell::new(Some(app)));
    if let Some(a) = slot.borrow().as_ref() {
        a.show()?;
    }
    tray.show()?;
    emit(format!(
        "LIFECYCLE mode=tray-drop pid={} rows={} hold_ms={} backend_env={} notifier={} tray_shown=1",
        std::process::id(),
        rows,
        hold,
        backend_env(),
        notifier
    ));

    {
        let slot_b = slot.clone();
        let frames_b = frames.clone();
        Timer::single_shot(Duration::from_millis(500), move || {
            {
                let borrow = slot_b.borrow();
                if let Some(app) = borrow.as_ref() {
                    emit_state_app(t0, "B", &frames_b, app, "tray_shown=1");
                }
            }
            let slot_d = slot_b.clone();
            let frames_d = frames_b.clone();
            Timer::single_shot(Duration::from_millis(hold), move || {
                let taken = slot_d.borrow_mut().take();
                if let Some(app) = taken {
                    let _ = app.window().hide();
                    emit(format!("MARK hide_called t_ms={}", t0.elapsed().as_millis()));
                    print_process_windows("HIDDEN_BEFORE_DROP");
                    drop(app);
                    emit(format!("MARK component_dropped t_ms={}", t0.elapsed().as_millis()));
                } else {
                    emit("ERROR nothing_to_drop".into());
                }
                print_process_windows("AFTER_DROP");

                let frames_d2 = frames_d.clone();
                let slot_d2 = slot_d.clone();
                Timer::single_shot(Duration::from_millis(800), move || {
                    emit_state_bare(t0, "D", &frames_d2, "main_window_destroyed_tray_alive=1");
                    let slot_r = slot_d2.clone();
                    let rows_r = rows;
                    let hold_r = hold;
                    Timer::single_shot(Duration::from_millis(hold), move || {
                        match build_app(rows_r, false) {
                            Ok(app2) => {
                                let (frames2, notifier2) = install_frame_counter(&app2);
                                *slot_r.borrow_mut() = Some(app2);
                                if let Some(a) = slot_r.borrow().as_ref() {
                                    let _ = a.show();
                                }
                                emit(format!(
                                    "MARK recreated_shown t_ms={} notifier2={}",
                                    t0.elapsed().as_millis(),
                                    notifier2
                                ));
                                let frames_r = frames2.clone();
                                let slot_r2 = slot_r.clone();
                                Timer::single_shot(Duration::from_millis(800), move || {
                                    {
                                        let borrow = slot_r2.borrow();
                                        if let Some(a) = borrow.as_ref() {
                                            emit_state_app(t0, "R", &frames_r, a, "recreated_window=1");
                                        }
                                    }
                                    let frames_end = frames_r.clone();
                                    let slot_end = slot_r2.clone();
                                    Timer::single_shot(Duration::from_millis(hold_r), move || {
                                        {
                                            let borrow = slot_end.borrow();
                                            if let Some(a) = borrow.as_ref() {
                                                emit(format!(
                                                    "STATE_END t_ms={} frames_total={} visible={} minimized={} frames_R={}",
                                                    t0.elapsed().as_millis(),
                                                    frames_end.get(),
                                                    a.window().is_visible(),
                                                    a.window().is_minimized(),
                                                    frames_end.get()
                                                ));
                                            } else {
                                                emit(format!("STATE_END t_ms={} frames_total={}", t0.elapsed().as_millis(), frames_end.get()));
                                            }
                                        }
                                        let _ = slint::quit_event_loop();
                                    });
                                });
                            }
                            Err(err) => {
                                emit(format!(
                                    "ERROR recreate_failed t_ms={} err={err}",
                                    t0.elapsed().as_millis()
                                ));
                                let _ = slint::quit_event_loop();
                            }
                        }
                    });
                });
            });
        });
    }

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    let _ = tray.hide();
    Ok(())
}

fn main() -> Result<(), slint::PlatformError> {
    let args = Args::parse();
    if args.scroll_test || args.scroll_demo {
        // T0.2-1 runs are short (<= 8 s visible); keep a strict watchdog.
        start_watchdog_secs(45);
    } else if args.self_test || args.scroll_bench || args.lifecycle.is_some() {
        start_watchdog();
    }

    #[cfg(windows)]
    if args.scroll_test || args.scroll_demo {
        let app = build_app(args.rows, false)?;
        let demo = args.scroll_demo && !args.scroll_test;
        return run_scroll_mode(app, args, demo);
    }

    if let Some(mode) = args.lifecycle.clone() {
        return match mode.as_str() {
            "default-hide" => lifecycle_default_hide(args.rows, args.hold_ms),
            "minimize-restore" => lifecycle_minimize_restore(args.rows, args.hold_ms),
            "until-quit-hide" => lifecycle_until_quit_hide(args.rows, args.hold_ms),
            "until-quit-drop" => lifecycle_until_quit_drop(args.rows, args.hold_ms),
            "tray-hide" => lifecycle_tray_hide(args.rows, args.hold_ms),
            "tray-drop" => lifecycle_tray_drop(args.rows, args.hold_ms),
            other => {
                eprintln!("slint-variant: unknown lifecycle mode {other}");
                std::process::exit(2);
            }
        };
    }

    let app = build_app(args.rows, args.show_dialog)?;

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
// Win32 diagnostics
// ---------------------------------------------------------------------------

fn schedule_window_diagnostics(tag: &'static str, delay_ms: u64) {
    Timer::single_shot(Duration::from_millis(delay_ms), move || {
        print_window_diagnostics(tag);
    });
}

#[cfg(windows)]
fn print_process_windows(tag: &str) {
    use windows::core::BOOL;
    use windows::Win32::Foundation::{HWND, LPARAM};
    use windows::Win32::UI::WindowsAndMessaging::{
        EnumWindows, GetClassNameW, GetWindowTextW, GetWindowThreadProcessId, IsWindowVisible,
    };

    struct Collector {
        pid: u32,
        entries: Vec<(String, String, bool)>,
    }

    unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
        let c = &mut *(lparam.0 as *mut Collector);
        let mut pid = 0u32;
        let _ = GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == c.pid {
            let mut cbuf = [0u16; 256];
            let clen = GetClassNameW(hwnd, &mut cbuf);
            let class = String::from_utf16_lossy(&cbuf[..clen.max(0) as usize]);
            let mut tbuf = [0u16; 256];
            let tlen = GetWindowTextW(hwnd, &mut tbuf);
            let title = String::from_utf16_lossy(&tbuf[..tlen.max(0) as usize]);
            let visible = IsWindowVisible(hwnd).as_bool();
            c.entries.push((class, title, visible));
        }
        BOOL(1)
    }

    let mut collector = Collector { pid: std::process::id(), entries: Vec::new() };
    unsafe {
        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut collector as *mut _ as isize));
    }
    let total = collector.entries.len();
    let visible = collector.entries.iter().filter(|e| e.2).count();
    let tray_helper = collector.entries.iter().filter(|e| e.0 == "SlintSystemTrayWindow").count();
    let main_visible = collector
        .entries
        .iter()
        .filter(|e| e.1 == WINDOW_TITLE && e.2)
        .count();
    let main_present = collector.entries.iter().filter(|e| e.1 == WINDOW_TITLE).count();
    let detail: Vec<String> = collector
        .entries
        .iter()
        .map(|(c, t, v)| format!("{c}:{t}:{}", if *v { "vis" } else { "hid" }))
        .collect();
    emit(format!(
        "PROC_WINDOWS tag={tag} pid={} top_windows={} visible={} main_present={} main_visible={} tray_helper_windows={} detail=[{}]",
        std::process::id(),
        total,
        visible,
        main_present,
        main_visible,
        tray_helper,
        detail.join(",")
    ));
}

#[cfg(not(windows))]
fn print_process_windows(tag: &str) {
    emit(format!("PROC_WINDOWS tag={tag} unsupported_platform=true"));
}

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

// ===========================================================================
// T0.2-1: real wheel-scroll measurement.
//
// The tester posts real WM_MOUSEMOVE + WM_MOUSEWHEEL messages to the Slint
// winit window with PostMessageW (no physical cursor movement, no focus
// stealing, no topmost, no SetForegroundWindow). The window is created with
// WS_EX_NOACTIVATE injected by a thread-local CBT hook and shown with
// SW_SHOWNOACTIVATE. Scrolling follows the normal winit -> Slint backend ->
// Flickable wheel-animation path and produces real layout + dirty-region
// repaints.
// ===========================================================================

#[derive(Default)]
struct ScrollStats {
    /// Timestamp of each successfully posted WM_MOUSEWHEEL.
    posts: Vec<Instant>,
    /// Indices into `posts` not yet paired with an observable content-y change.
    pending: VecDeque<usize>,
    /// Per-post latency (post -> first content-y change at/after the post).
    responses_ms: Vec<f64>,
    content_times: Vec<Instant>,
    content_values: Vec<f32>,
    step_fires: Vec<Instant>,
    step_lags_ms: Vec<f64>,
    step_intervals_ms: Vec<f64>,
    pulse_fires: Vec<Instant>,
    pulse_lags_ms: Vec<f64>,
    pulse_intervals_ms: Vec<f64>,
    render_ms: Vec<f64>,
    before: Option<Instant>,
    post_fail: u32,
}

fn signed_ms(now: Instant, expected: Instant) -> f64 {
    if now >= expected {
        now.duration_since(expected).as_secs_f64() * 1000.0
    } else {
        -(expected.duration_since(now).as_secs_f64() * 1000.0)
    }
}

/// (mean, p50, p95, p99, max)
fn dist_ms(v: &[f64]) -> (f64, f64, f64, f64, f64) {
    if v.is_empty() {
        return (0.0, 0.0, 0.0, 0.0, 0.0);
    }
    let mut s = v.to_vec();
    s.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
    let mean = s.iter().sum::<f64>() / s.len() as f64;
    (
        mean,
        percentile(&s, 0.50),
        percentile(&s, 0.95),
        percentile(&s, 0.99),
        *s.last().unwrap(),
    )
}

fn intervals_ms(times: &[Instant]) -> Vec<f64> {
    times
        .windows(2)
        .map(|w| w[1].duration_since(w[0]).as_secs_f64() * 1000.0)
        .collect()
}

#[allow(clippy::too_many_arguments)]
fn summarize_scroll(
    stats: &Rc<RefCell<ScrollStats>>,
    frames_after_active: u32,
    content_n0: usize,
    frames0: u32,
    cpu_ms: f64,
    phase_span_ms: f64,
    rows: usize,
    steps_target: u32,
    step_ms: u64,
    scroll_ms: u64,
    start_content_y: f32,
    end_content_y: f32,
) -> String {
    let s = stats.borrow();
    let steps_posted = s.posts.len();
    let post_fail = s.post_fail;
    let pending_left = s.pending.len();

    let (resp_mean, resp_p50, resp_p95, resp_p99, resp_max) = dist_ms(&s.responses_ms);
    let resp_n = s.responses_ms.len();

    let content_slice = if s.content_times.len() > content_n0 {
        &s.content_times[content_n0..]
    } else {
        &[][..]
    };
    let content_n = content_slice.len();
    let content_vals = if s.content_values.len() > content_n0 {
        &s.content_values[content_n0..]
    } else {
        &[][..]
    };
    let c_y_min = content_vals.iter().cloned().fold(f32::INFINITY, f32::min);
    let c_y_max = content_vals.iter().cloned().fold(f32::NEG_INFINITY, f32::max);
    let (c_y_min, c_y_max) = if content_vals.is_empty() { (0.0, 0.0) } else { (c_y_min, c_y_max) };
    let content_intervals = intervals_ms(content_slice);
    let (ci_mean, ci_p50, ci_p95, ci_p99, ci_max) = dist_ms(&content_intervals);
    let content_hz = if content_n >= 2 {
        let span = content_slice
            .last()
            .unwrap()
            .duration_since(*content_slice.first().unwrap())
            .as_secs_f64();
        if span > 0.0 { (content_n - 1) as f64 / span } else { 0.0 }
    } else {
        0.0
    };
    // Burst metric: Slint can update content-y several times inside one event-loop
    // iteration before a single repaint. Group content changes separated by <= 1.5 ms
    // into one burst; the number of bursts is the closest available proxy for the
    // number of rendered frames when the backend has no RenderingNotifier (software).
    const BURST_GAP_MS: f64 = 1.5;
    let mut burst_starts: Vec<Instant> = Vec::new();
    if content_n > 0 {
        burst_starts.push(content_slice[0]);
        for (i, iv) in content_intervals.iter().enumerate() {
            if *iv > BURST_GAP_MS {
                burst_starts.push(content_slice[i + 1]);
            }
        }
    }
    let burst_n = burst_starts.len();
    let burst_intervals = intervals_ms(&burst_starts);
    let (bi_mean, bi_p50, bi_p95, bi_p99, bi_max) = dist_ms(&burst_intervals);
    let burst_hz = if burst_n >= 2 {
        let span = burst_starts.last().unwrap().duration_since(burst_starts[0]).as_secs_f64();
        if span > 0.0 { (burst_n - 1) as f64 / span } else { 0.0 }
    } else {
        0.0
    };

    let (sl_mean, sl_p50, sl_p95, sl_p99, sl_max) = dist_ms(&s.step_lags_ms);
    let (si_mean, si_p50, si_p95, si_p99, si_max) = dist_ms(&s.step_intervals_ms);
    let step_hz = if s.step_fires.len() >= 2 {
        let span = s
            .step_fires
            .last()
            .unwrap()
            .duration_since(*s.step_fires.first().unwrap())
            .as_secs_f64();
        if span > 0.0 { (s.step_fires.len() - 1) as f64 / span } else { 0.0 }
    } else {
        0.0
    };

    let (pl_mean, pl_p50, pl_p95, pl_p99, pl_max) = dist_ms(&s.pulse_lags_ms);
    let (pi_mean, pi_p50, pi_p95, pi_p99, pi_max) = dist_ms(&s.pulse_intervals_ms);
    let pulse_n = s.pulse_fires.len();
    let pulse_hz = if s.pulse_fires.len() >= 2 {
        let span = s
            .pulse_fires
            .last()
            .unwrap()
            .duration_since(*s.pulse_fires.first().unwrap())
            .as_secs_f64();
        if span > 0.0 { (s.pulse_fires.len() - 1) as f64 / span } else { 0.0 }
    } else {
        0.0
    };

    let (rm_mean, rm_p50, rm_p95, rm_p99, rm_max) = dist_ms(&s.render_ms);
    let render_n = s.render_ms.len();
    let frames_after = frames_after_active.saturating_sub(frames0);

    let cpu_per_step = if steps_posted > 0 { cpu_ms / steps_posted as f64 } else { 0.0 };
    let cpu_per_content = if content_n > 0 { cpu_ms / content_n as f64 } else { 0.0 };
    let cpu_per_frame = if frames_after > 0 { cpu_ms / frames_after as f64 } else { 0.0 };
    let cpu_pct = if phase_span_ms > 0.0 { cpu_ms / phase_span_ms * 100.0 } else { 0.0 };

    let mut parts: Vec<String> = Vec::new();
    parts.push("SCROLL_TEST result".into());
    parts.push(format!("rows={rows}"));
    parts.push(format!("step_ms={step_ms}"));
    parts.push(format!("steps_target={steps_target}"));
    parts.push(format!("steps_posted={steps_posted}"));
    parts.push(format!("post_fail={post_fail}"));
    parts.push(format!("scroll_ms={scroll_ms}"));
    parts.push(format!("phase_span_ms={phase_span_ms:.1}"));
    parts.push(format!("step_timer_hz={step_hz:.2}"));
    parts.push(format!("step_timer_lag_ms_mean={sl_mean:.3}"));
    parts.push(format!("step_timer_lag_ms_p50={sl_p50:.3}"));
    parts.push(format!("step_timer_lag_ms_p95={sl_p95:.3}"));
    parts.push(format!("step_timer_lag_ms_p99={sl_p99:.3}"));
    parts.push(format!("step_timer_lag_ms_max={sl_max:.3}"));
    parts.push(format!("step_interval_ms_mean={si_mean:.3}"));
    parts.push(format!("step_interval_ms_p50={si_p50:.3}"));
    parts.push(format!("step_interval_ms_p95={si_p95:.3}"));
    parts.push(format!("step_interval_ms_p99={si_p99:.3}"));
    parts.push(format!("step_interval_ms_max={si_max:.3}"));
    parts.push(format!("pulse_count={pulse_n}"));
    parts.push(format!("pulse_timer_hz={pulse_hz:.2}"));
    parts.push(format!("pulse_lag_ms_mean={pl_mean:.3}"));
    parts.push(format!("pulse_lag_ms_p50={pl_p50:.3}"));
    parts.push(format!("pulse_lag_ms_p95={pl_p95:.3}"));
    parts.push(format!("pulse_lag_ms_p99={pl_p99:.3}"));
    parts.push(format!("pulse_lag_ms_max={pl_max:.3}"));
    parts.push(format!("pulse_interval_ms_mean={pi_mean:.3}"));
    parts.push(format!("pulse_interval_ms_p50={pi_p50:.3}"));
    parts.push(format!("pulse_interval_ms_p95={pi_p95:.3}"));
    parts.push(format!("pulse_interval_ms_p99={pi_p99:.3}"));
    parts.push(format!("pulse_interval_ms_max={pi_max:.3}"));
    parts.push(format!("content_y_start={start_content_y:.2}"));
    parts.push(format!("content_y_end={end_content_y:.2}"));
    parts.push(format!("content_y_min={c_y_min:.2}"));
    parts.push(format!("content_y_max={c_y_max:.2}"));
    parts.push(format!("content_changes={content_n}"));
    parts.push(format!("content_hz={content_hz:.2}"));
    parts.push(format!("content_interval_ms_mean={ci_mean:.3}"));
    parts.push(format!("content_interval_ms_p50={ci_p50:.3}"));
    parts.push(format!("content_interval_ms_p95={ci_p95:.3}"));
    parts.push(format!("content_interval_ms_p99={ci_p99:.3}"));
    parts.push(format!("content_interval_ms_max={ci_max:.3}"));
    parts.push(format!("content_bursts={burst_n}"));
    parts.push(format!("content_burst_hz={burst_hz:.2}"));
    parts.push(format!("content_burst_interval_ms_mean={bi_mean:.3}"));
    parts.push(format!("content_burst_interval_ms_p50={bi_p50:.3}"));
    parts.push(format!("content_burst_interval_ms_p95={bi_p95:.3}"));
    parts.push(format!("content_burst_interval_ms_p99={bi_p99:.3}"));
    parts.push(format!("content_burst_interval_ms_max={bi_max:.3}"));
    parts.push(format!("response_n={resp_n}"));
    parts.push(format!("response_unresolved={pending_left}"));
    parts.push(format!("response_ms_mean={resp_mean:.3}"));
    parts.push(format!("response_ms_p50={resp_p50:.3}"));
    parts.push(format!("response_ms_p95={resp_p95:.3}"));
    parts.push(format!("response_ms_p99={resp_p99:.3}"));
    parts.push(format!("response_ms_max={resp_max:.3}"));
    parts.push(format!("frames_after={frames_after}"));
    parts.push(format!("render_count={render_n}"));
    parts.push(format!("render_ms_mean={rm_mean:.3}"));
    parts.push(format!("render_ms_p50={rm_p50:.3}"));
    parts.push(format!("render_ms_p95={rm_p95:.3}"));
    parts.push(format!("render_ms_p99={rm_p99:.3}"));
    parts.push(format!("render_ms_max={rm_max:.3}"));
    parts.push(format!("cpu_ms={cpu_ms:.3}"));
    parts.push(format!("cpu_ms_per_step={cpu_per_step:.4}"));
    parts.push(format!("cpu_ms_per_content_change={cpu_per_content:.4}"));
    parts.push(format!("cpu_ms_per_frame={cpu_per_frame:.4}"));
    parts.push(format!("cpu_pct_one_core={cpu_pct:.2}"));
    parts.join(" ")
}

#[cfg(windows)]
fn raw_to_hwnd(raw: usize) -> Option<windows::Win32::Foundation::HWND> {
    if raw == 0 {
        None
    } else {
        Some(windows::Win32::Foundation::HWND(raw as *mut core::ffi::c_void))
    }
}

#[cfg(windows)]
fn find_main_hwnd() -> Option<windows::Win32::Foundation::HWND> {
    use windows::core::BOOL;
    use windows::Win32::Foundation::{HWND, LPARAM};
    use windows::Win32::UI::WindowsAndMessaging::{
        EnumWindows, GetWindowTextW, GetWindowThreadProcessId, IsWindowVisible,
    };

    struct Search {
        pid: u32,
        found: Option<isize>,
        visible: bool,
    }
    unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
        let s = &mut *(lparam.0 as *mut Search);
        let mut pid = 0u32;
        let _ = GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == s.pid {
            let mut buf = [0u16; 256];
            let len = GetWindowTextW(hwnd, &mut buf);
            if len > 0 && String::from_utf16_lossy(&buf[..len as usize]) == WINDOW_TITLE {
                s.visible = IsWindowVisible(hwnd).as_bool();
                s.found = Some(hwnd.0 as isize);
                return BOOL(0);
            }
        }
        BOOL(1)
    }
    let mut search = Search { pid: std::process::id(), found: None, visible: false };
    unsafe {
        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut search as *mut _ as isize));
    }
    search.found.map(|raw| windows::Win32::Foundation::HWND(raw as *mut core::ffi::c_void))
}

#[cfg(windows)]
unsafe extern "system" fn noactivate_cbt_proc(
    code: i32,
    wparam: windows::Win32::Foundation::WPARAM,
    lparam: windows::Win32::Foundation::LPARAM,
) -> windows::Win32::Foundation::LRESULT {
    use windows::Win32::Foundation::HWND;
    use windows::Win32::UI::WindowsAndMessaging::{
        CallNextHookEx, GetWindowLongPtrW, SetWindowLongPtrW, GWL_EXSTYLE, HCBT_CREATEWND,
        WS_EX_NOACTIVATE,
    };
    if code == HCBT_CREATEWND as i32 {
        let hwnd = HWND(wparam.0 as *mut core::ffi::c_void);
        let ex = GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
        SetWindowLongPtrW(hwnd, GWL_EXSTYLE, ex | (WS_EX_NOACTIVATE.0 as isize));
    }
    CallNextHookEx(None, code, wparam, lparam)
}

#[cfg(windows)]
fn install_noactivate_hook() -> Result<windows::Win32::UI::WindowsAndMessaging::HHOOK, String> {
    use windows::Win32::System::Threading::GetCurrentThreadId;
    use windows::Win32::UI::WindowsAndMessaging::{SetWindowsHookExW, WH_CBT};
    unsafe {
        let tid = GetCurrentThreadId();
        SetWindowsHookExW(WH_CBT, Some(noactivate_cbt_proc), None, tid)
            .map_err(|e| format!("{e}"))
    }
}

#[cfg(windows)]
fn logical_list_point() -> (f32, f32) {
    // Inside the ListView area of the 1180x760 logical layout:
    // list card x 392..1162, y 64..712; ListView roughly y 154..698.
    (700.0, 400.0)
}

#[cfg(windows)]
fn client_point_for_list(scale: f32) -> (i32, i32) {
    let (lx, ly) = logical_list_point();
    ((lx * scale).round() as i32, (ly * scale).round() as i32)
}

#[cfg(windows)]
fn post_cursor_move_at(hwnd: windows::Win32::Foundation::HWND, scale: f32, toggle: u32) {
    use windows::Win32::Foundation::{LPARAM, WPARAM};
    use windows::Win32::UI::WindowsAndMessaging::{PostMessageW, WM_MOUSEMOVE};
    let (cx, cy) = client_point_for_list(scale);
    let cx = cx + (toggle & 1) as i32; // alternate by 1px so winit emits CursorMoved each time
    let lparam = ((cx & 0xFFFF) as isize) | (((cy & 0xFFFF) as isize) << 16);
    unsafe {
        let _ = PostMessageW(Some(hwnd), WM_MOUSEMOVE, WPARAM(0), LPARAM(lparam));
    }
}

#[cfg(windows)]
fn post_wheel_down(hwnd: windows::Win32::Foundation::HWND, scale: f32) -> bool {
    use windows::Win32::Foundation::{LPARAM, POINT, WPARAM};
    use windows::Win32::Graphics::Gdi::ClientToScreen;
    use windows::Win32::UI::WindowsAndMessaging::{PostMessageW, WM_MOUSEWHEEL};
    let (cx, cy) = client_point_for_list(scale);
    let mut pt = POINT { x: cx, y: cy };
    let mut screen_x = cx;
    let mut screen_y = cy;
    unsafe {
        if ClientToScreen(hwnd, &mut pt).as_bool() {
            screen_x = pt.x;
            screen_y = pt.y;
        }
        // One notch down: high word of wParam = -120 (WHEEL_DELTA), low word = key state (0).
        let wparam: usize = (-120i16 as u16 as usize) << 16;
        let lparam = ((screen_x & 0xFFFF) as isize) | (((screen_y & 0xFFFF) as isize) << 16);
        PostMessageW(Some(hwnd), WM_MOUSEWHEEL, WPARAM(wparam), LPARAM(lparam)).is_ok()
    }
}

#[cfg(windows)]
fn log_win_state(tag: &str, hwnd: Option<windows::Win32::Foundation::HWND>, t_ms: u128) {
    use windows::Win32::Foundation::{POINT, RECT};
    use windows::Win32::Graphics::Gdi::ClientToScreen;
    use windows::Win32::UI::WindowsAndMessaging::{
        GetAncestor, GetClientRect, GetForegroundWindow, GetWindowLongPtrW, GetWindowRect, IsWindowVisible,
        WindowFromPoint, GA_ROOT, GWL_EXSTYLE, WS_EX_NOACTIVATE, WS_EX_TOPMOST,
    };
    let Some(h) = hwnd else {
        emit(format!("SCROLL_WIN tag={tag} t_ms={t_ms} hwnd=missing"));
        return;
    };
    unsafe {
        let mut wr = RECT::default();
        let mut cr = RECT::default();
        let _ = GetWindowRect(h, &mut wr);
        let _ = GetClientRect(h, &mut cr);
        let ex = GetWindowLongPtrW(h, GWL_EXSTYLE) as u32;
        let fg = GetForegroundWindow();
        let visible = IsWindowVisible(h).as_bool();
        // Is the ListView center (logical 700,400) top-most at its screen point?
        // (Detects occlusion by other windows without topmost/foreground tricks.)
        let client_w = (cr.right - cr.left).max(1) as f32;
        let sf = client_w / 1180.0;
        let mut pt = POINT { x: (700.0 * sf) as i32, y: (400.0 * sf) as i32 };
        let _ = ClientToScreen(h, &mut pt);
        let hit = WindowFromPoint(pt);
        let hit_root = if hit.0.is_null() { hit } else { GetAncestor(hit, GA_ROOT) };
        let covered_at_list_center = if hit_root.0.is_null() { true } else { hit_root != h };
        // Coarse occlusion map: sample a 24x16 grid over the client area and count
        // how many sample points have another window's root above ours.
        let mut covered_pts = 0u32;
        let mut total_pts = 0u32;
        for gy in 0..16i32 {
            for gx in 0..24i32 {
                let px = cr.left + (cr.right - cr.left) * (2 * gx + 1) / 48;
                let py = cr.top + (cr.bottom - cr.top) * (2 * gy + 1) / 32;
                let mut gpt = POINT { x: px, y: py };
                let _ = ClientToScreen(h, &mut gpt);
                let gh = WindowFromPoint(gpt);
                let groot = if gh.0.is_null() { gh } else { GetAncestor(gh, GA_ROOT) };
                total_pts += 1;
                if groot.0.is_null() || groot != h {
                    covered_pts += 1;
                }
            }
        }
        let covered_pct = covered_pts as f64 * 100.0 / total_pts.max(1) as f64;
        // Which desktop is currently receiving input ("Default" = unlocked session,
        // "Winlogon" = lock screen / secure desktop)?
        let input_desktop = {
            use windows::Win32::System::StationsAndDesktops::{
                CloseDesktop, GetUserObjectInformationW, OpenInputDesktop, DESKTOP_CONTROL_FLAGS,
                DESKTOP_READOBJECTS, UOI_NAME,
            };
            match OpenInputDesktop(DESKTOP_CONTROL_FLAGS(0), false, DESKTOP_READOBJECTS) {
                Ok(hd) => {
                    let mut buf = [0u16; 64];
                    let mut needed = 0u32;
                    let name = if GetUserObjectInformationW(
                        windows::Win32::Foundation::HANDLE(hd.0),
                        UOI_NAME,
                        Some(buf.as_mut_ptr() as *mut core::ffi::c_void),
                        (buf.len() * 2) as u32,
                        Some(&mut needed),
                    ).is_ok() {
                        let len = (needed as usize / 2).saturating_sub(1).min(buf.len());
                        String::from_utf16_lossy(&buf[..len])
                    } else {
                        "?".to_string()
                    };
                    let _ = CloseDesktop(hd);
                    name
                }
                Err(e) => format!("err:{e}"),
            }
        };
        emit(format!(
            "SCROLL_WIN tag={tag} t_ms={t_ms} hwnd=0x{:X} window_px={}x{}@({},{}) client_px={}x{} exstyle=0x{:08X} noactivate={} topmost={} visible={} foreground_is_ours={} covered_at_list_center={} covered_grid_pct={:.1} input_desktop={}",
            h.0 as usize,
            wr.right - wr.left,
            wr.bottom - wr.top,
            wr.left,
            wr.top,
            cr.right - cr.left,
            cr.bottom - cr.top,
            ex,
            (ex & WS_EX_NOACTIVATE.0 as u32) != 0,
            (ex & WS_EX_TOPMOST.0 as u32) != 0,
            visible,
            fg == h,
            covered_at_list_center,
            covered_pct,
            input_desktop,
        ));
    }
}

#[cfg(windows)]
fn process_cpu_ms() -> f64 {
    use windows::Win32::Foundation::FILETIME;
    use windows::Win32::System::Threading::{GetCurrentProcess, GetProcessTimes};
    let to_u64 = |ft: FILETIME| ((ft.dwHighDateTime as u64) << 32) | ft.dwLowDateTime as u64;
    unsafe {
        let mut c = FILETIME::default();
        let mut e = FILETIME::default();
        let mut k = FILETIME::default();
        let mut u = FILETIME::default();
        let _ = GetProcessTimes(GetCurrentProcess(), &mut c, &mut e, &mut k, &mut u);
        (to_u64(k) + to_u64(u)) as f64 / 10_000.0
    }
}

/// (working set MiB, commit/pagefile MiB, private bytes MiB)
#[cfg(windows)]
fn process_mem_mib() -> (f64, f64, f64) {
    use windows::Win32::System::ProcessStatus::{
        GetProcessMemoryInfo, PROCESS_MEMORY_COUNTERS, PROCESS_MEMORY_COUNTERS_EX,
    };
    use windows::Win32::System::Threading::GetCurrentProcess;
    let mut pmc = PROCESS_MEMORY_COUNTERS_EX::default();
    pmc.cb = std::mem::size_of::<PROCESS_MEMORY_COUNTERS_EX>() as u32;
    unsafe {
        let _ = GetProcessMemoryInfo(
            GetCurrentProcess(),
            &mut pmc as *mut PROCESS_MEMORY_COUNTERS_EX as *mut PROCESS_MEMORY_COUNTERS,
            pmc.cb,
        );
    }
    let mib = 1048576.0;
    (pmc.WorkingSetSize as f64 / mib, pmc.PagefileUsage as f64 / mib, pmc.PrivateUsage as f64 / mib)
}

#[cfg(windows)]
unsafe fn dib_stats(bits: *const u8, n: usize) -> (f64, f64) {
    let src = core::slice::from_raw_parts(bits, n * 4);
    let mut nonblack = 0usize;
    let mut luma_sum = 0f64;
    for i in 0..n {
        let b = src[i * 4] as f64;
        let g = src[i * 4 + 1] as f64;
        let r = src[i * 4 + 2] as f64;
        let l = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        luma_sum += l;
        if l > 8.0 {
            nonblack += 1;
        }
    }
    (nonblack as f64 / n as f64 * 100.0, luma_sum / n as f64)
}

#[cfg(windows)]
fn capture_client_bmp(
    hwnd: windows::Win32::Foundation::HWND,
    path: &std::path::Path,
) -> Result<(bool, u32, u32, f64, f64, &'static str), String> {
    use windows::Win32::Foundation::{POINT, RECT};
    use windows::Win32::Graphics::Gdi::{
        BitBlt, ClientToScreen, CreateCompatibleDC, CreateDIBSection, DeleteDC, DeleteObject, GetDC,
        ReleaseDC, SelectObject, BITMAPINFO, BITMAPINFOHEADER, BI_RGB, DIB_RGB_COLORS, HGDIOBJ,
        RGBQUAD, SRCCOPY,
    };
    use windows::Win32::Storage::Xps::{PrintWindow, PRINT_WINDOW_FLAGS};
    use windows::Win32::UI::WindowsAndMessaging::GetClientRect;
    unsafe {
        let mut rc = RECT::default();
        GetClientRect(hwnd, &mut rc).map_err(|e| format!("GetClientRect: {e}"))?;
        let w = (rc.right - rc.left).max(1);
        let h = (rc.bottom - rc.top).max(1);
        let screen_dc = GetDC(None);
        let mem_dc = CreateCompatibleDC(Some(screen_dc));
        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: w,
                biHeight: h,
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
        let mut bits: *mut core::ffi::c_void = core::ptr::null_mut();
        let bitmap = CreateDIBSection(Some(screen_dc), &bmi, DIB_RGB_COLORS, &mut bits, None, 0)
            .map_err(|e| format!("CreateDIBSection: {e}"))?;
        let old = SelectObject(mem_dc, HGDIOBJ(bitmap.0));
        let n = (w as usize) * (h as usize);

        // Capture attempts in order. PrintWindow works for GDI/software windows; OpenGL
        // (femtovg) windows usually return a blank client area, so fall back to BitBlt
        // from the window DC, then to BitBlt from the screen DC at the client origin
        // (the latter only shows our own pixels where the window is not covered).
        let mut screen_origin = POINT { x: 0, y: 0 };
        let _ = ClientToScreen(hwnd, &mut screen_origin);
        let mut do_capture = |method: &str| -> bool {
            match method {
                "printwindow3" => PrintWindow(hwnd, mem_dc, PRINT_WINDOW_FLAGS(3)).as_bool(),
                "printwindow1" => PrintWindow(hwnd, mem_dc, PRINT_WINDOW_FLAGS(1)).as_bool(),
                "windowdc-bitblt" => {
                    let wdc = GetDC(Some(hwnd));
                    let ok = BitBlt(mem_dc, 0, 0, w, h, Some(wdc), 0, 0, SRCCOPY).is_ok();
                    ReleaseDC(Some(hwnd), wdc);
                    ok
                }
                "screendc-bitblt" => {
                    let sdc = GetDC(None);
                    let ok = BitBlt(mem_dc, 0, 0, w, h, Some(sdc), screen_origin.x, screen_origin.y, SRCCOPY)
                        .is_ok();
                    ReleaseDC(None, sdc);
                    ok
                }
                _ => false,
            }
        };
        let methods = ["printwindow3", "printwindow1", "windowdc-bitblt", "screendc-bitblt"];
        let mut best_method = methods[0];
        let mut best_nb = -1.0f64;
        for m in methods {
            let ok = do_capture(m);
            let st = dib_stats(bits as *const u8, n);
            if std::env::var_os("SLINT_T02_1_DEBUG_CAPTURE").is_some() {
                emit(format!("SCROLL_CAPTURE_ATTEMPT method={m} ok={ok} nonblack_pct={:.2} mean_luma={:.2}", st.0, st.1));
            }
            if st.0 > best_nb {
                best_nb = st.0;
                best_method = m;
            }
            if st.0 >= 30.0 {
                best_method = m;
                break;
            }
        }
        // Re-run the winning method so `bits` is guaranteed to hold its pixels.
        let ok = do_capture(best_method);
        let stats = dib_stats(bits as *const u8, n);

        // Copy pixels into a 32bpp BI_RGB BMP with opaque alpha.
        let src = core::slice::from_raw_parts(bits as *const u8, n * 4);
        let mut pixel = src.to_vec();
        for i in 0..n {
            pixel[i * 4 + 3] = 255;
        }
        SelectObject(mem_dc, old);
        let _ = DeleteObject(HGDIOBJ(bitmap.0));
        let _ = DeleteDC(mem_dc);
        ReleaseDC(None, screen_dc);

        let data_size = (n * 4) as u32;
        let file_size = 54 + data_size;
        let mut out = Vec::with_capacity(file_size as usize);
        out.extend_from_slice(b"BM");
        out.extend_from_slice(&file_size.to_le_bytes());
        out.extend_from_slice(&0u16.to_le_bytes());
        out.extend_from_slice(&0u16.to_le_bytes());
        out.extend_from_slice(&54u32.to_le_bytes());
        out.extend_from_slice(&40u32.to_le_bytes());
        out.extend_from_slice(&w.to_le_bytes());
        out.extend_from_slice(&h.to_le_bytes());
        out.extend_from_slice(&1u16.to_le_bytes());
        out.extend_from_slice(&32u16.to_le_bytes());
        out.extend_from_slice(&0u32.to_le_bytes());
        out.extend_from_slice(&data_size.to_le_bytes());
        out.extend_from_slice(&0i32.to_le_bytes());
        out.extend_from_slice(&0i32.to_le_bytes());
        out.extend_from_slice(&0u32.to_le_bytes());
        out.extend_from_slice(&0u32.to_le_bytes());
        out.extend_from_slice(&pixel);
        std::fs::write(path, &out).map_err(|e| format!("write: {e}"))?;
        Ok((ok, w as u32, h as u32, stats.0, stats.1, best_method))
    }
}

#[cfg(windows)]
fn capture_and_report(hwnd: windows::Win32::Foundation::HWND, dir: &str, tag: &str) {
    let dir_path = std::path::Path::new(dir);
    if let Err(e) = std::fs::create_dir_all(dir_path) {
        emit(format!("SCROLL_SHOT tag={tag} error=create_dir:{e}"));
        return;
    }
    let file = dir_path.join(format!("shot_{tag}.bmp"));
    match capture_client_bmp(hwnd, &file) {
        Ok((ok, w, h, nonblack, luma, method)) => emit(format!(
            "SCROLL_SHOT tag={tag} path={} w={w} h={h} ok={ok} method={method} nonblack_pct={nonblack:.2} mean_luma={luma:.2}",
            file.display()
        )),
        Err(e) => emit(format!("SCROLL_SHOT tag={tag} error={e}")),
    }
}

#[cfg(windows)]
fn run_scroll_mode(app: AppWindow, args: Args, demo: bool) -> Result<(), slint::PlatformError> {
    use windows::Win32::UI::WindowsAndMessaging::{
        GetWindowLongPtrW, SetWindowLongPtrW, ShowWindow, UnhookWindowsHookEx, GWL_EXSTYLE,
        SW_HIDE, SW_SHOWNOACTIVATE, WS_EX_NOACTIVATE,
    };

    let t0 = Instant::now();
    let weak = app.as_weak();
    let stats = Rc::new(RefCell::new(ScrollStats::default()));
    let active = Rc::new(Cell::new(false));
    let step_on = Rc::new(Cell::new(false));
    let pulse_on = Rc::new(Cell::new(false));
    let frames_total = Rc::new(Cell::new(0u32));

    let notifier_status = {
        let active = active.clone();
        let stats = stats.clone();
        let frames_total = frames_total.clone();
        match app.window().set_rendering_notifier(move |state, _api| match state {
            slint::RenderingState::BeforeRendering => {
                if active.get() {
                    stats.borrow_mut().before = Some(Instant::now());
                }
            }
            slint::RenderingState::AfterRendering => {
                frames_total.set(frames_total.get() + 1);
                if active.get() {
                    let mut s = stats.borrow_mut();
                    if let Some(b) = s.before.take() {
                        s.render_ms.push(b.elapsed().as_secs_f64() * 1000.0);
                    }
                }
            }
            _ => {}
        }) {
            Ok(()) => "ok".to_string(),
            Err(err) => format!("err:{err}"),
        }
    };

    {
        let stats = stats.clone();
        let active = active.clone();
        app.on_content_changed(move |y: f32| {
            let now = Instant::now();
            let mut s = stats.borrow_mut();
            s.content_times.push(now);
            s.content_values.push(y);
            if active.get() {
                loop {
                    let Some(&idx) = s.pending.front() else { break };
                    if s.posts[idx] <= now {
                        let lat = (now - s.posts[idx]).as_secs_f64() * 1000.0;
                        s.pending.pop_front();
                        s.responses_ms.push(lat);
                    } else {
                        break;
                    }
                }
            }
        });
    }

    let hook = install_noactivate_hook();
    let hook_status = match &hook {
        Ok(_) => "installed".to_string(),
        Err(e) => format!("err:{e}"),
    };
    emit(format!(
        "SCROLL_MODE mode={} pid={} rows={} step_ms={} steps_target={} scroll_ms={} backend_env={} notifier={} cbt_hook={}",
        if demo { "demo" } else { "test" },
        std::process::id(),
        args.rows,
        args.step_ms,
        args.steps,
        args.scroll_ms,
        backend_env(),
        notifier_status,
        hook_status
    ));
    let hook_guard = hook.ok();

    app.show()?;
    let shown_at = Instant::now();
    emit(format!("SCROLL_MODE shown t_ms={} since_start_ms={}", t0.elapsed().as_millis(), shown_at.duration_since(t0).as_millis()));

    let settle_ms = args.settle_ms;
    let warmup_ms = args.warmup_ms;
    let step_ms = args.step_ms;
    let steps_target = args.steps;
    let scroll_ms = args.scroll_ms;
    let shot_dir = args.shot_dir.clone();
    let demo_flag = demo;
    let rows_count = args.rows;

    let weak_ready = weak.clone();
    let stats_ready = stats.clone();
    let active_ready = active.clone();
    let step_on_ready = step_on.clone();
    let pulse_on_ready = pulse_on.clone();
    let frames_ready = frames_total.clone();

    Timer::single_shot(Duration::from_millis(settle_ms), move || {
        let Some(app_ready) = weak_ready.upgrade() else { return };
        let hwnd_opt = find_main_hwnd();
        if let Some(h) = hwnd_opt {
            unsafe {
                let ex = GetWindowLongPtrW(h, GWL_EXSTYLE);
                let want = ex | WS_EX_NOACTIVATE.0 as isize;
                if ex != want {
                    SetWindowLongPtrW(h, GWL_EXSTYLE, want);
                }
                let _ = ShowWindow(h, SW_SHOWNOACTIVATE);
            }
            post_cursor_move_at(h, app_ready.window().scale_factor(), 0);
        }
        log_win_state("ready", hwnd_opt, t0.elapsed().as_millis());
        if demo_flag {
            if let (Some(dir), Some(h)) = (shot_dir.clone(), hwnd_opt) {
                capture_and_report(h, &dir, "before");
            }
        }
        let hwnd_raw = hwnd_opt.map(|h| h.0 as isize as usize).unwrap_or(0);

        let weak_start = weak_ready.clone();
        let stats_start = stats_ready.clone();
        let active_start = active_ready.clone();
        let step_on_start = step_on_ready.clone();
        let pulse_on_start = pulse_on_ready.clone();
        let frames_start = frames_ready.clone();
        let shot_start = shot_dir.clone();

        Timer::single_shot(Duration::from_millis(warmup_ms.max(1)), move || {
            let Some(app_start) = weak_start.upgrade() else { return };
            let scale = app_start.window().scale_factor();
            if let Some(h) = raw_to_hwnd(hwnd_raw) {
                post_cursor_move_at(h, scale, 0);
            }
            let cpu0 = process_cpu_ms();
            let mem0 = process_mem_mib();
            let content_y_start = app_start.get_content_y_value();
            let content_n0 = stats_start.borrow().content_times.len();
            let frames0 = frames_start.get();
            let phase_start = Instant::now();
            active_start.set(true);
            step_on_start.set(true);
            pulse_on_start.set(true);
            emit(format!(
                "SCROLL_TEST active_start t_ms={} cpu_ms={:.3} ws_mib={:.2} commit_mib={:.2} private_mib={:.2} content_y={:.2} content_changes_before={} frames_before={}",
                t0.elapsed().as_millis(), cpu0, mem0.0, mem0.1, mem0.2, content_y_start, content_n0, frames0
            ));

            // 8 ms event-loop wakeup probe
            let pulse_timer: &'static Timer = Box::leak(Box::new(Timer::default()));
            {
                let pulse_on = pulse_on_start.clone();
                let stats_p = stats_start.clone();
                let mut pn: u32 = 0;
                let mut pexp = phase_start + Duration::from_millis(8);
                pulse_timer.start(TimerMode::Repeated, Duration::from_millis(8), move || {
                    if !pulse_on.get() {
                        return;
                    }
                    let now = Instant::now();
                    let lag = signed_ms(now, pexp);
                    {
                        let mut s = stats_p.borrow_mut();
                        if let Some(prev) = s.pulse_fires.last().copied() {
                            s.pulse_intervals_ms.push((now - prev).as_secs_f64() * 1000.0);
                        }
                        s.pulse_fires.push(now);
                        s.pulse_lags_ms.push(lag);
                    }
                    pexp += Duration::from_millis(8);
                    pn += 1;
                    if pn == 1 {
                        emit(format!("SCROLL_TEST first_pulse t_ms={}", t0.elapsed().as_millis()));
                    }
                });
            }

            // 16 ms step driver: post one WM_MOUSEMOVE + WM_MOUSEWHEEL notch per tick
            let step_timer: &'static Timer = Box::leak(Box::new(Timer::default()));
            {
                let step_on = step_on_start.clone();
                let stats_s = stats_start.clone();
                let weak_s = weak_start.clone();
                let mut sn: u32 = 0;
                let mut sexp = phase_start + Duration::from_millis(step_ms);
                step_timer.start(TimerMode::Repeated, Duration::from_millis(step_ms), move || {
                    if !step_on.get() {
                        return;
                    }
                    let now = Instant::now();
                    let Some(app_tick) = weak_s.upgrade() else { return };
                    let lag = signed_ms(now, sexp);
                    {
                        let mut s = stats_s.borrow_mut();
                        if let Some(prev) = s.step_fires.last().copied() {
                            s.step_intervals_ms.push((now - prev).as_secs_f64() * 1000.0);
                        }
                        s.step_fires.push(now);
                        s.step_lags_ms.push(lag);
                    }
                    sexp += Duration::from_millis(step_ms);
                    let ok = match raw_to_hwnd(hwnd_raw) {
                        Some(h) => {
                            let scale = app_tick.window().scale_factor();
                            post_cursor_move_at(h, scale, sn);
                            post_wheel_down(h, scale)
                        }
                        None => false,
                    };
                    {
                        let mut s = stats_s.borrow_mut();
                        if ok {
                            s.posts.push(now);
                            let idx = s.posts.len() - 1;
                            s.pending.push_back(idx);
                        } else {
                            s.post_fail += 1;
                        }
                    }
                    sn += 1;
                    if sn == 1 {
                        emit(format!("SCROLL_TEST first_post t_ms={}", t0.elapsed().as_millis()));
                    }
                    if sn >= steps_target {
                        step_on.set(false);
                    }
                });
            }

            // demo: mid-scroll screenshot
            if demo_flag {
                if let Some(dir) = shot_start.clone() {
                    if let Some(h) = raw_to_hwnd(hwnd_raw) {
                        Timer::single_shot(Duration::from_millis((scroll_ms / 2).max(50)), move || {
                            capture_and_report(h, &dir, "mid");
                        });
                    }
                }
            }

            // Stop posting + snapshot at scroll_ms
            let weak_stop = weak_start.clone();
            let stats_f = stats_start.clone();
            let active_f = active_start.clone();
            let step_on_f = step_on_start.clone();
            let pulse_on_f = pulse_on_start.clone();
            let frames_f = frames_start.clone();
            let shot_end = shot_start.clone();
            let hook_end = hook_guard;
            Timer::single_shot(Duration::from_millis(scroll_ms), move || {
                step_on_f.set(false);
                pulse_on_f.set(false);
                let phase_span_ms = phase_start.elapsed().as_secs_f64() * 1000.0;
                let cpu1 = process_cpu_ms();
                let mem1 = process_mem_mib();
                let content_y_end = weak_stop.upgrade().map(|a| a.get_content_y_value()).unwrap_or(f32::NAN);
                let frames_now = frames_f.get();
                let result = summarize_scroll(
                    &stats_f,
                    frames_now,
                    content_n0,
                    frames0,
                    cpu1 - cpu0,
                    phase_span_ms,
                    rows_count,
                    steps_target,
                    step_ms,
                    scroll_ms,
                    content_y_start,
                    content_y_end,
                );
                active_f.set(false);
                emit(format!(
                    "SCROLL_TEST active_end t_ms={} phase_span_ms={:.1} cpu_ms_total={:.3} delta_cpu_ms={:.3} ws_mib={:.2} commit_mib={:.2} private_mib={:.2} content_y_end={:.2} frames_after_total={}",
                    t0.elapsed().as_millis(), phase_span_ms, cpu1, cpu1 - cpu0, mem1.0, mem1.1, mem1.2, content_y_end, frames_now
                ));
                emit(result);

                let weak_hide = weak_stop.clone();
                let hwnd_raw_end = hwnd_raw;
                Timer::single_shot(Duration::from_millis(350), move || {
                    if demo_flag {
                        if let (Some(dir), Some(h)) = (shot_end.clone(), raw_to_hwnd(hwnd_raw_end)) {
                            capture_and_report(h, &dir, "after");
                        }
                    }
                    let content_y_final = weak_hide
                        .upgrade()
                        .map(|a| a.get_content_y_value())
                        .unwrap_or(f32::NAN);
                    if let Some(h) = raw_to_hwnd(hwnd_raw_end) {
                        unsafe {
                            let _ = ShowWindow(h, SW_HIDE);
                        }
                    }
                    if let Some(a) = weak_hide.upgrade() {
                        let _ = a.window().hide();
                    }
                    let visible_ms = shown_at.elapsed().as_millis();
                    emit(format!(
                        "SCROLL_TEST exit t_ms={} visible_ms={visible_ms} content_y_final={:.2}",
                        t0.elapsed().as_millis(), content_y_final
                    ));
                    if let Some(hk) = hook_end {
                        unsafe {
                            let _ = UnhookWindowsHookEx(hk);
                        }
                    }
                    let _ = slint::quit_event_loop();
                });
            });
        });
    });

    app.run()?;
    emit(format!("SCROLL_MODE event_loop_exit t_ms={}", t0.elapsed().as_millis()));
    Ok(())
}

#[cfg(not(windows))]
fn run_scroll_mode(_app: AppWindow, _args: Args, _demo: bool) -> Result<(), slint::PlatformError> {
    Err(slint::PlatformError::NoPlatform)
}
