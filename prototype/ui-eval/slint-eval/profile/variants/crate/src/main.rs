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
    lifecycle: Option<String>,
    show_dialog: bool,
    rows: usize,
    hold_b_ms: u64,
    hold_a_ms: u64,
    hold_ms: u64,
    bench_ms: u64,
}

impl Default for Args {
    fn default() -> Self {
        Self {
            self_test: false,
            scroll_bench: false,
            lifecycle: None,
            show_dialog: false,
            rows: 1000,
            hold_b_ms: 8000,
            hold_a_ms: 8000,
            hold_ms: 7600,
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
                        "Usage: slint-variant [--self-test] [--scroll-bench] [--lifecycle MODE] [--rows N]\n\
                         \x20     [--show-dialog] [--hold-b-ms MS] [--hold-a-ms MS] [--hold-ms MS] [--bench-ms MS]\n\
                         \x20     lifecycle modes: default-hide | minimize-restore | until-quit-hide | until-quit-drop | tray-hide | tray-drop"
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
    // Keep the 1180x760 logical sample inside the 125% scaled 1920x1080 work area.
    app.window().set_position(slint::LogicalPosition::new(60.0, 24.0));
    Ok(app)
}

fn start_watchdog() {
    std::thread::spawn(|| {
        std::thread::sleep(Duration::from_secs(90));
        emit("WATCHDOG_TIMEOUT exceeded 90 s".into());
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
    if args.self_test || args.scroll_bench || args.lifecycle.is_some() {
        start_watchdog();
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
        // T0.2-3 manual verification: interactive software window with a
        // SystemTrayIcon. Close hides to tray; left-click tray restores.
        // 90 s watchdog auto-exits so no process/tray icon is left behind.
        start_watchdog();
        let tray = TrayIcon::new()?;
        tray.set_tray_icon(make_tray_icon());
        tray.set_tip("WuGesture Slint Variant".into());
        let weak_show = app.as_weak();
        tray.on_show_window(move || {
            if let Some(a) = weak_show.upgrade() {
                let _ = a.window().set_minimized(false);
                let _ = a.show();
            }
        });
        let weak_close = app.as_weak();
        app.on_close_window(move || {
            if let Some(a) = weak_close.upgrade() {
                let _ = a.window().hide();
            }
        });
        app.show()?;
        tray.show()?;
        schedule_window_diagnostics("INTERACTIVE_TRAY", 600);
        let result = app.run();
        let _ = tray.hide();
        result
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
