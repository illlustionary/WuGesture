// Stage 0 T0.2-2: Slint software-backend window lifecycle / tray keep-alive /
// destroy-and-rebuild harness.
//
// Derived from profile/variants/crate/src/main.rs (W6 lifecycle modes) plus the
// non-activating / PrintWindow helpers from profile/t02-1/crate/src/main.rs.
// Only `--lifecycle <mode>` is implemented here (plus `--help`):
//
//   default-hide      show -> hide() under slint::run_event_loop(); measures how
//                     fast the default loop returns (the "default loop pitfall")
//   until-quit-hide   show -> hide() -> show() under run_event_loop_until_quit()
//   until-quit-drop   show -> hide()+drop component -> recreate+show under
//                     run_event_loop_until_quit()
//   tray-hide         window + SystemTrayIcon (default run_event_loop): show ->
//                     hide -> programmatic tray callback message -> show
//   tray-drop         window + SystemTrayIcon (default run_event_loop): show ->
//                     hide+drop window -> recreate+show
//   minimize-restore  show -> minimize -> restore (default run_event_loop)
//
// Non-activating display (AGENTS.md rule 11): vendored i-slint-backend-winit
// (single line `.with_active(false)`), a thread-local WH_CBT hook adding
// WS_EX_NOACTIVATE to every window created on this thread, and no topmost /
// foreground / cursor / input-injection API calls in this harness.
//
// Instrumentation per mode: 1 Hz HEARTBEAT lines (event-loop liveness), state
// markers STATE_<NAME> for the external probe, WIN_STATE lines (exstyle /
// topmost / foreground / occlusion), PROC_WINDOWS lines, and PrintWindow client
// captures (shot_B, shot_R) written to --shot-dir.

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
    lifecycle: Option<String>,
    rows: usize,
    hold_ms: u64,
    heartbeat_ms: u64,
    shot_dir: Option<String>,
}

impl Default for Args {
    fn default() -> Self {
        Self {
            lifecycle: None,
            rows: 1000,
            // 6800 ms after each STATE_ marker: the probe samples the stable
            // window +1.0..+6.5 s; visible time stays below 8 s per showing
            // (B: 0.4 s + 6.8 s = 7.2 s; R: 0.8 s + 6.8 s = 7.6 s).
            hold_ms: 6800,
            heartbeat_ms: 1000,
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
                "--hold-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.hold_ms = v;
                    }
                }
                "--heartbeat-ms" => {
                    if let Some(v) = it.next().and_then(|s| s.parse::<u64>().ok()) {
                        args.heartbeat_ms = v.max(100);
                    }
                }
                "--shot-dir" => {
                    if let Some(v) = it.next() {
                        args.shot_dir = Some(v);
                    }
                }
                "--help" | "-h" => {
                    println!(
                        "Usage: slint-variant --lifecycle MODE [--rows N] [--hold-ms MS] [--heartbeat-ms MS] [--shot-dir DIR]\n\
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

fn build_app(rows: usize) -> Result<AppWindow, slint::PlatformError> {
    let app = AppWindow::new()?;
    app.set_rows(ModelRc::new(VecModel::from(make_rows(rows))));
    app.set_selected_row(3);
    app.set_dialog_open(false);
    wire_callbacks(&app);
    // Same bottom-right sample position as T0.2-1 (physical 445,90 for the
    // 1475x950 window on 1920x1080@125%), non-topmost, away from top-left.
    app.window().set_position(slint::LogicalPosition::new(356.0, 72.0));
    Ok(app)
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

/// 1 Hz heartbeat printed from a Slint Timer: proves the event loop keeps
/// processing timers while the window is hidden or dropped. A Slint Timer does
/// not take a window keep-alive, so it does not by itself keep the default
/// `run_event_loop()` alive after the last window is hidden.
fn start_heartbeat(t0: Instant, ms: u64) -> Rc<Cell<u32>> {
    let ticks = Rc::new(Cell::new(0u32));
    let t = ticks.clone();
    let timer: &'static Timer = Box::leak(Box::new(Timer::default()));
    timer.start(TimerMode::Repeated, Duration::from_millis(ms), move || {
        let n = t.get() + 1;
        t.set(n);
        emit(format!("HEARTBEAT t_ms={} ticks={}", t0.elapsed().as_millis(), n));
    });
    ticks
}

fn emit_state_app(
    t0: Instant,
    name: &str,
    frames: &Rc<Cell<u32>>,
    hb: &Rc<Cell<u32>>,
    app: &AppWindow,
    note: &str,
) {
    let win = app.window();
    emit(format!(
        "STATE_{name} t_ms={} frames_total={} hb_ticks={} visible={} minimized={} maximized={} scale_factor={:.3}{}{}",
        t0.elapsed().as_millis(),
        frames.get(),
        hb.get(),
        win.is_visible(),
        win.is_minimized(),
        win.is_maximized(),
        win.scale_factor(),
        if note.is_empty() { String::new() } else { format!(" {note}") },
        ""
    ));
    print_process_windows(name);
}

fn emit_state_bare(
    t0: Instant,
    name: &str,
    frames: &Rc<Cell<u32>>,
    hb: &Rc<Cell<u32>>,
    note: &str,
) {
    emit(format!(
        "STATE_{name} t_ms={} frames_total={} hb_ticks={}{}",
        t0.elapsed().as_millis(),
        frames.get(),
        hb.get(),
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

fn shot_for(tag: &str, shot_dir: &Option<String>) {
    #[cfg(windows)]
    match (shot_dir, find_main_hwnd()) {
        (Some(dir), Some(h)) => capture_and_report(h, dir, tag),
        (Some(_), None) => emit(format!("SHOT tag={tag} hwnd=missing")),
        (None, _) => {}
    }
    #[cfg(not(windows))]
    {
        let _ = (tag, shot_dir);
    }
}

// ---------------------------------------------------------------------------
// Lifecycle modes
// ---------------------------------------------------------------------------

/// Show -> hide() while the event loop was started with slint::run_event_loop()
/// (same loop as ComponentHandle::run()). Expect the loop to return promptly.
fn lifecycle_default_hide(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);
    let weak = app.as_weak();
    app.show()?;
    schedule_noactivate(t0, weak.clone(), 100, "AFTER_SHOW");
    emit(format!(
        "LIFECYCLE mode=default-hide pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err")
    ));

    let hide_at_ms = Rc::new(Cell::new(0u128));
    let hide_at_b = hide_at_ms.clone();
    let frames_b = frames.clone();
    let hb_b = hb.clone();
    let weak_b = weak.clone();
    let shot_b = shot_dir.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &hb_b, &app, "t0=shown");
        apply_main_noactivate("B", t0);
        let hwnd = find_main_hwnd();
        log_win_state("B", hwnd, t0.elapsed().as_millis());
        shot_for("B", &shot_b);

        let weak_h = weak_b.clone();
        let hb_h = hb_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            let Some(app) = weak_h.upgrade() else { return };
            let _ = app.window().hide();
            hide_at_b.set(t0.elapsed().as_millis());
            emit(format!(
                "MARK hide_called t_ms={} is_visible={} hb_ticks={}",
                t0.elapsed().as_millis(),
                app.window().is_visible(),
                hb_h.get()
            ));
            log_win_state("JUST_HIDDEN", find_main_hwnd(), t0.elapsed().as_millis());
            print_process_windows("JUST_HIDDEN");
        });
    });

    slint::run_event_loop()?;
    let ret_ms = t0.elapsed().as_millis();
    let hide_ms = hide_at_ms.get();
    emit(format!(
        "MARK event_loop_returned t_ms={ret_ms} hide_to_return_ms={} hb_ticks={}",
        ret_ms.saturating_sub(hide_ms),
        hb.get()
    ));
    emit(format!("STATE_END t_ms={ret_ms} exit_reason=default_loop_returned"));
    unhook_hook(hook);
    Ok(())
}

/// Show -> minimize -> restore, default run_event_loop (A/R control state).
fn lifecycle_minimize_restore(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);
    let weak = app.as_weak();
    app.show()?;
    schedule_noactivate(t0, weak.clone(), 100, "AFTER_SHOW");
    emit(format!(
        "LIFECYCLE mode=minimize-restore pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err")
    ));

    let frames_b = frames.clone();
    let hb_b = hb.clone();
    let weak_b = weak.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        {
            let Some(app) = weak_b.upgrade() else { return };
            emit_state_app(t0, "B", &frames_b, &hb_b, &app, "t0=shown");
            apply_main_noactivate("B", t0);
        log_win_state("B", find_main_hwnd(), t0.elapsed().as_millis());
        }

        let weak_a = weak_b.clone();
        let frames_a = frames_b.clone();
        let hb_a = hb_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            {
                let Some(app) = weak_a.upgrade() else { return };
                app.window().set_minimized(true);
                emit(format!("MARK minimize_requested t_ms={}", t0.elapsed().as_millis()));
            }
            let weak_a2 = weak_a.clone();
            let frames_a2 = frames_a.clone();
            let hb_a2 = hb_a.clone();
            Timer::single_shot(Duration::from_millis(700), move || {
                {
                    let Some(app) = weak_a2.upgrade() else { return };
                    emit_state_app(t0, "A", &frames_a2, &hb_a2, &app, "minimized=1");
                    apply_main_noactivate("A", t0);
                    log_win_state("A", find_main_hwnd(), t0.elapsed().as_millis());
                }
                let weak_r = weak_a2.clone();
                let frames_r = frames_a2.clone();
                let hb_r = hb_a2.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    {
                        let Some(app) = weak_r.upgrade() else { return };
                        app.window().set_minimized(false);
                        emit(format!(
                            "MARK restore_requested t_ms={} is_minimized={}",
                            t0.elapsed().as_millis(),
                            app.window().is_minimized()
                        ));
                    }
                    let weak_r2 = weak_r.clone();
                    let frames_r2 = frames_r.clone();
                    let hb_r2 = hb_r.clone();
                    let shot_r = shot_dir.clone();
                    Timer::single_shot(Duration::from_millis(800), move || {
                        {
                            let Some(app) = weak_r2.upgrade() else { return };
                            emit_state_app(t0, "R", &frames_r2, &hb_r2, &app, "restored_from_minimized=1");
                            apply_main_noactivate("R", t0);
                        log_win_state("R", find_main_hwnd(), t0.elapsed().as_millis());
                            shot_for("R", &shot_r);
                        }
                        let weak_e = weak_r2.clone();
                        let frames_e = frames_r2.clone();
                        let hb_e = hb_r2.clone();
                        Timer::single_shot(Duration::from_millis(hold), move || {
                            let (v, m) = weak_e
                                .upgrade()
                                .map(|a| (a.window().is_visible(), a.window().is_minimized()))
                                .unwrap_or((false, false));
                            emit(format!(
                                "STATE_END t_ms={} visible={} minimized={} frames_total={} hb_ticks={} exit_reason=restore_complete",
                                t0.elapsed().as_millis(),
                                v,
                                m,
                                frames_e.get(),
                                hb_e.get()
                            ));
                            let _ = slint::quit_event_loop();
                        });
                    });
                });
            });
        });
    });

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    unhook_hook(hook);
    Ok(())
}

/// Show -> hide() under run_event_loop_until_quit() -> show() again.
/// Component is kept alive across hide (no drop).
fn lifecycle_until_quit_hide(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);
    let weak = app.as_weak();
    app.show()?;
    schedule_noactivate(t0, weak.clone(), 100, "AFTER_SHOW");
    emit(format!(
        "LIFECYCLE mode=until-quit-hide pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err")
    ));

    let frames_b = frames.clone();
    let hb_b = hb.clone();
    let weak_b = weak.clone();
    let shot_b = shot_dir.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &hb_b, &app, "t0=shown");
        apply_main_noactivate("B", t0);
        log_win_state("B", find_main_hwnd(), t0.elapsed().as_millis());
        shot_for("B", &shot_b);
        drop(app);

        let weak_h0 = weak_b.clone();
        let frames_h0 = frames_b.clone();
        let hb_h0 = hb_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            let hide_at = t0.elapsed().as_millis();
            {
                let Some(app) = weak_h0.upgrade() else { return };
                let _ = app.window().hide();
                emit(format!(
                    "MARK hide_called t_ms={hide_at} is_visible={} hb_ticks={}",
                    app.window().is_visible(),
                    hb_h0.get()
                ));
                log_win_state("HIDDEN", find_main_hwnd(), hide_at);
                print_process_windows("HIDDEN_BEFORE_H");
            }
            // winit rewrites GWL_EXSTYLE on the hide transition; re-add
            // WS_EX_NOACTIVATE while the window is hidden so the later
            // ShowWindow(SW_SHOW) of show() cannot activate it.
            let weak_na = weak_h0.clone();
            Timer::single_shot(Duration::from_millis(120), move || {
                if weak_na.upgrade().is_some() {
                    apply_main_noactivate("HIDDEN_AFTER_HIDE", t0);
                }
            });
            let weak_h = weak_h0.clone();
            let frames_h = frames_h0.clone();
            let hb_h = hb_h0.clone();
            Timer::single_shot(Duration::from_millis(700), move || {
                let _h_marker_at = t0.elapsed().as_millis();
                let frames_at_h = frames_h.get();
                {
                    let Some(app) = weak_h.upgrade() else { return };
                    emit_state_app(t0, "H", &frames_h, &hb_h, &app, "hidden_component_alive=1");
                    log_win_state("H", find_main_hwnd(), t0.elapsed().as_millis());
                    drop(app);
                }
                let weak_r = weak_h.clone();
                let frames_r = frames_h.clone();
                let hb_r = hb_h.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    emit(format!(
                        "MARK state_H_end t_ms={} frames_in_H={} hb_ticks={}",
                        t0.elapsed().as_millis(),
                        frames_r.get().saturating_sub(frames_at_h),
                        hb_r.get()
                    ));
                    let reshow_at = t0.elapsed().as_millis();
                    apply_main_noactivate("PRE_RESHOW", t0);
                    log_win_state("PRE_RESHOW", find_main_hwnd(), reshow_at);
                    {
                        let Some(app) = weak_r.upgrade() else { return };
                        let r = app.show();
                        emit(format!(
                            "MARK reshow_called t_ms={reshow_at} result_ok={} is_visible={}",
                            r.is_ok(),
                            app.window().is_visible()
                        ));
                        log_win_state("RESHOWN_AT_CALL", find_main_hwnd(), reshow_at);
                    }
                    schedule_noactivate(t0, weak_r.clone(), 80, "AFTER_RESHOW");
                    let weak_r2 = weak_r.clone();
                    let frames_r2 = frames_r.clone();
                    let hb_r2 = hb_r.clone();
                    let shot_r = shot_dir.clone();
                    Timer::single_shot(Duration::from_millis(800), move || {
                        let Some(app) = weak_r2.upgrade() else { return };
                        emit_state_app(t0, "R", &frames_r2, &hb_r2, &app, "hidden_ms_ago_reshown=1");
                        apply_main_noactivate("R", t0);
                        log_win_state("R", find_main_hwnd(), t0.elapsed().as_millis());
                        shot_for("R", &shot_r);
                        drop(app);
                        let weak_end = weak_r2.clone();
                        let frames_end = frames_r2.clone();
                        let hb_end = hb_r2.clone();
                        let frames_at_r = frames_r2.get();
                        Timer::single_shot(Duration::from_millis(hold), move || {
                            let vis = weak_end
                                .upgrade()
                                .map(|a| (a.window().is_visible(), a.window().is_minimized()));
                            let (v, m) = vis.unwrap_or((false, false));
                            emit(format!(
                                "MARK state_R_end t_ms={} frames_in_R={} visible={} minimized={} hb_ticks={}",
                                t0.elapsed().as_millis(),
                                frames_end.get().saturating_sub(frames_at_r),
                                v,
                                m,
                                hb_end.get()
                            ));
                            emit(format!(
                                "STATE_END t_ms={} visible={} minimized={} frames_in_R={} hb_ticks={} exit_reason=until_quit_hide_done",
                                t0.elapsed().as_millis(),
                                v,
                                m,
                                frames_end.get().saturating_sub(frames_at_r),
                                hb_end.get()
                            ));
                            let _ = slint::quit_event_loop();
                        });
                    });
                });
            });
        });
    });

    slint::run_event_loop_until_quit()?;
    emit(format!("MARK event_loop_exited t_ms={}", t0.elapsed().as_millis()));
    unhook_hook(hook);
    Ok(())
}

/// Show -> hide()+drop component under run_event_loop_until_quit() -> create a
/// brand new window and show it.
fn lifecycle_until_quit_drop(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);
    let weak = app.as_weak();
    let slot: Rc<RefCell<Option<AppWindow>>> = Rc::new(RefCell::new(Some(app)));
    if let Some(a) = slot.borrow().as_ref() {
        a.show()?;
    }
    schedule_noactivate(t0, weak.clone(), 100, "AFTER_SHOW");
    emit(format!(
        "LIFECYCLE mode=until-quit-drop pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err")
    ));

    let weak_b = weak.clone();
    let frames_b = frames.clone();
    let hb_b = hb.clone();
    let slot_b = slot.clone();
    Timer::single_shot(Duration::from_millis(400), move || {
        {
            let Some(app) = weak_b.upgrade() else { return };
            emit_state_app(t0, "B", &frames_b, &hb_b, &app, "t0=shown");
            apply_main_noactivate("B", t0);
        log_win_state("B", find_main_hwnd(), t0.elapsed().as_millis());
            shot_for("B", &shot_dir);
        }
        let weak_d = weak_b.clone();
        let frames_d = frames_b.clone();
        let hb_d = hb_b.clone();
        let slot_d = slot_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            let taken = slot_d.borrow_mut().take();
            if let Some(app) = taken {
                let _ = app.window().hide();
                let hide_at = t0.elapsed().as_millis();
                emit(format!("MARK hide_called t_ms={hide_at} is_visible={}", app.window().is_visible()));
                log_win_state("HIDDEN_BEFORE_DROP", find_main_hwnd(), hide_at);
                print_process_windows("HIDDEN_BEFORE_DROP");
                drop(app);
                emit(format!("MARK component_dropped t_ms={}", t0.elapsed().as_millis()));
            } else {
                emit("ERROR nothing_to_drop".into());
            }
            print_process_windows("AFTER_DROP");

            let frames_d2 = frames_d.clone();
            let hb_d2 = hb_d.clone();
            let slot_d2 = slot_d.clone();
            Timer::single_shot(Duration::from_millis(800), move || {
                let d_marker_at = t0.elapsed().as_millis();
                emit_state_bare(t0, "D", &frames_d2, &hb_d2, "main_window_destroyed_loop_alive=1");
                emit(format!(
                    "MARK state_D_start t_ms={d_marker_at} main_hwnd_present={}",
                    find_main_hwnd().is_some()
                ));
                let frames_d3 = frames_d2.clone();
                let hb_d3 = hb_d2.clone();
                let slot_r = slot_d2.clone();
                let shot_r = shot_dir.clone();
                let weak_d2 = weak_d.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    emit(format!(
                        "MARK state_D_end t_ms={} hb_ticks={} main_hwnd_present={}",
                        t0.elapsed().as_millis(),
                        hb_d3.get(),
                        find_main_hwnd().is_some()
                    ));
                    let frames_in_D = frames_d3.get();
                    match build_app(rows) {
                        Ok(app2) => {
                            let (frames2, notifier2) = install_frame_counter(&app2);
                            let weak2 = app2.as_weak();
                            *slot_r.borrow_mut() = Some(app2);
                            if let Some(a) = slot_r.borrow().as_ref() {
                                let _ = a.show();
                            }
                            schedule_noactivate(t0, weak2, 120, "AFTER_RECREATE_SHOW");
                            emit(format!(
                                "MARK recreated_shown t_ms={} notifier2={}",
                                t0.elapsed().as_millis(),
                                notifier2
                            ));
                            let frames_r = frames2.clone();
                            let hb_r = hb_d3.clone();
                            let slot_r2 = slot_r.clone();
                            let shot_r2 = shot_r.clone();
                            Timer::single_shot(Duration::from_millis(800), move || {
                                {
                                    let borrow = slot_r2.borrow();
                                    if let Some(a) = borrow.as_ref() {
                                        emit_state_app(t0, "R", &frames_r, &hb_r, a, "recreated_window=1");
                                        apply_main_noactivate("R", t0);
                        log_win_state("R", find_main_hwnd(), t0.elapsed().as_millis());
                                        shot_for("R", &shot_r2);
                                    }
                                }
                                let frames_end = frames_r.clone();
                                let hb_end = hb_r.clone();
                                let slot_end = slot_r2.clone();
                                Timer::single_shot(Duration::from_millis(hold), move || {
                                    let frames_at_r = frames_end.get();
                                    let (v, m) = {
                                        let borrow = slot_end.borrow();
                                        match borrow.as_ref() {
                                            Some(a) => (a.window().is_visible(), a.window().is_minimized()),
                                            None => (false, false),
                                        }
                                    };
                                    emit(format!(
                                        "MARK state_R_end t_ms={} frames_in_D={} frames_in_R={} visible={} minimized={} hb_ticks={}",
                                        t0.elapsed().as_millis(),
                                        frames_in_D,
                                        frames_at_r,
                                        v,
                                        m,
                                        hb_end.get()
                                    ));
                                    emit(format!(
                                        "STATE_END t_ms={} visible={} minimized={} frames_in_R={} hb_ticks={} exit_reason=until_quit_drop_done",
                                        t0.elapsed().as_millis(),
                                        v,
                                        m,
                                        frames_end.get(),
                                        hb_end.get()
                                    ));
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

    slint::run_event_loop_until_quit()?;
    emit(format!("MARK event_loop_exited t_ms={}", t0.elapsed().as_millis()));
    unhook_hook(hook);
    Ok(())
}

/// Window + SystemTrayIcon shown (default run_event_loop); hide window; the
/// visible tray keeps the loop alive; trigger the tray's real window procedure
/// by PostMessageW(WM_APP+1, uID=1, WM_LBUTTONUP) to the SlintSystemTrayWindow
/// helper (same message the shell sends on a left click; no physical click and
/// no foreground/topmost). Fallback: invoke the Slint callback directly.
fn lifecycle_tray_hide(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);

    let tray = TrayIcon::new()?;
    tray.set_tray_icon(make_tray_icon());
    tray.set_tip("WuGesture Slint Variant".into());
    let app_weak = app.as_weak();
    tray.on_show_window(move || {
        emit(format!("MARK tray_show_window_cb t_ms={}", t0.elapsed().as_millis()));
        if let Some(app) = app_weak.upgrade() {
            apply_main_noactivate("PRE_TRAY_CB_SHOW", t0);
            log_win_state("PRE_TRAY_CB_SHOW", find_main_hwnd(), t0.elapsed().as_millis());
            let r = app.show();
            emit(format!(
                "MARK tray_cb_reshow t_ms={} result_ok={} is_visible={}",
                t0.elapsed().as_millis(),
                r.is_ok(),
                app.window().is_visible()
            ));
            schedule_noactivate(t0, app.as_weak(), 80, "AFTER_TRAY_RESHOW");
        }
    });

    app.show()?;
    schedule_noactivate(t0, app.as_weak(), 100, "AFTER_SHOW");
    let tray_show_res = tray.show();
    emit(format!(
        "LIFECYCLE mode=tray-hide pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={} tray_shown={} tray_hwnd_present={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err"),
        tray_show_res.is_ok(),
        find_tray_hwnd().is_some()
    ));

    let tray_cb = tray.clone_strong();
    let weak_b = app.as_weak();
    let frames_b = frames.clone();
    let hb_b = hb.clone();
    Timer::single_shot(Duration::from_millis(500), move || {
        let Some(app) = weak_b.upgrade() else { return };
        emit_state_app(t0, "B", &frames_b, &hb_b, &app, "t0=shown tray_shown=1");
        apply_main_noactivate("B", t0);
        log_win_state("B", find_main_hwnd(), t0.elapsed().as_millis());
        shot_for("B", &shot_dir);
        drop(app);

        let weak_h0 = weak_b.clone();
        let frames_h0 = frames_b.clone();
        let hb_h0 = hb_b.clone();
        let tray_cb2 = tray_cb;
        Timer::single_shot(Duration::from_millis(hold), move || {
            let hide_at = t0.elapsed().as_millis();
            {
                let Some(app) = weak_h0.upgrade() else { return };
                let _ = app.window().hide();
                emit(format!(
                    "MARK hide_called t_ms={hide_at} is_visible={}",
                    app.window().is_visible()
                ));
                log_win_state("HIDDEN", find_main_hwnd(), hide_at);
                print_process_windows("HIDDEN_BEFORE_H");
            }
            // winit rewrites GWL_EXSTYLE on the hide transition; re-add
            // WS_EX_NOACTIVATE while the window is hidden so the later
            // ShowWindow(SW_SHOW) of show() cannot activate it.
            let weak_na = weak_h0.clone();
            Timer::single_shot(Duration::from_millis(120), move || {
                if weak_na.upgrade().is_some() {
                    apply_main_noactivate("HIDDEN_AFTER_HIDE", t0);
                }
            });
            let weak_h = weak_h0.clone();
            let frames_h = frames_h0.clone();
            let hb_h = hb_h0.clone();
            let tray_cb3 = tray_cb2;
            Timer::single_shot(Duration::from_millis(700), move || {
                let _h_marker_at = t0.elapsed().as_millis();
                let frames_at_h = frames_h.get();
                {
                    let Some(app) = weak_h.upgrade() else { return };
                    emit_state_app(t0, "H", &frames_h, &hb_h, &app, "hidden_tray_visible=1");
                    log_win_state("H", find_main_hwnd(), t0.elapsed().as_millis());
                    drop(app);
                }
                let weak_r = weak_h.clone();
                let frames_r = frames_h.clone();
                let hb_r = hb_h.clone();
                let tray_cb4 = tray_cb3;
                let shot_r = shot_dir.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    emit(format!(
                        "MARK state_H_end t_ms={} frames_in_H={} hb_ticks={}",
                        t0.elapsed().as_millis(),
                        frames_r.get().saturating_sub(frames_at_h),
                        hb_r.get()
                    ));
                    apply_main_noactivate("PRE_TRAY_POST", t0);
                    log_win_state("PRE_TRAY_POST", find_main_hwnd(), t0.elapsed().as_millis());
                    let tray_hwnd = find_tray_hwnd();
                    let posted = post_tray_left_click(tray_hwnd);
                    emit(format!(
                        "MARK tray_event_post t_ms={} hwnd={} ok={} msg=0x8001 uid=1 event=WM_LBUTTONUP",
                        t0.elapsed().as_millis(),
                        tray_hwnd.map(|h| format!("0x{:X}", h.0 as usize)).unwrap_or_else(|| "missing".into()),
                        posted
                    ));
                    let source = Rc::new(Cell::new(0u8));
                    let source_chk = source.clone();
                    let weak_r_chk = weak_r.clone();
                    let tray_cb_chk = tray_cb4.clone_strong();
                    Timer::single_shot(Duration::from_millis(350), move || {
                        let vis = weak_r_chk
                            .upgrade()
                            .map(|a| a.window().is_visible())
                            .unwrap_or(false);
                        emit(format!(
                            "MARK tray_event_check t_ms={} visible_350ms_after_post={}",
                            t0.elapsed().as_millis(),
                            vis
                        ));
                        if vis {
                            source_chk.set(1);
                        } else {
                            source_chk.set(2);
                            emit(format!(
                                "MARK tray_cb_fallback_invoked t_ms={} reason=post_message_did_not_show",
                                t0.elapsed().as_millis()
                            ));
                            tray_cb_chk.invoke_show_window();
                        }
                        let source_r = source_chk.clone();
                        let weak_r2 = weak_r_chk.clone();
                        let frames_r2 = frames_r.clone();
                        let hb_r2 = hb_r.clone();
                        let shot_r2 = shot_r.clone();
                        Timer::single_shot(Duration::from_millis(450), move || {
                            let src = match source_r.get() {
                                1 => "tray_wndproc_message",
                                2 => "tray_callback_fallback",
                                _ => "none",
                            };
                            {
                                let Some(app) = weak_r2.upgrade() else { return };
                                emit_state_app(
                                    t0,
                                    "R",
                                    &frames_r2,
                                    &hb_r2,
                                    &app,
                                    &format!("reshown_after_tray=1 reshow_source={src}"),
                                );
                                apply_main_noactivate("R", t0);
                        log_win_state("R", find_main_hwnd(), t0.elapsed().as_millis());
                                shot_for("R", &shot_r2);
                                drop(app);
                            }
                            let weak_end = weak_r2.clone();
                            let frames_end = frames_r2.clone();
                            let hb_end = hb_r2.clone();
                            let frames_at_r = frames_r2.get();
                            Timer::single_shot(Duration::from_millis(hold), move || {
                                let (v, m) = weak_end
                                    .upgrade()
                                    .map(|a| (a.window().is_visible(), a.window().is_minimized()))
                                    .unwrap_or((false, false));
                                emit(format!(
                                    "MARK state_R_end t_ms={} frames_in_R={} visible={} minimized={} hb_ticks={}",
                                    t0.elapsed().as_millis(),
                                    frames_end.get().saturating_sub(frames_at_r),
                                    v,
                                    m,
                                    hb_end.get()
                                ));
                                emit(format!(
                                    "STATE_END t_ms={} visible={} minimized={} frames_in_R={} hb_ticks={} exit_reason=tray_hide_done",
                                    t0.elapsed().as_millis(),
                                    v,
                                    m,
                                    frames_end.get().saturating_sub(frames_at_r),
                                    hb_end.get()
                                ));
                                let _ = slint::quit_event_loop();
                            });
                        });
                    });
                });
            });
        });
    });

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    let _ = tray.hide();
    emit(format!(
        "MARK tray_hidden t_ms={} tray_hwnd_present={}",
        t0.elapsed().as_millis(),
        find_tray_hwnd().is_some()
    ));
    print_process_windows("AFTER_TRAY_HIDE");
    unhook_hook(hook);
    Ok(())
}

/// Window + SystemTrayIcon shown (default run_event_loop); hide and DROP the
/// window component; the tray keeps the loop alive; then create/show a new window.
fn lifecycle_tray_drop(args: &Args) -> Result<(), slint::PlatformError> {
    let t0 = Instant::now();
    let rows = args.rows;
    let hold = args.hold_ms;
    let shot_dir = args.shot_dir.clone();

    let hook = install_noactivate_hook();
    let app = build_app(rows)?;
    let (frames, notifier) = install_frame_counter(&app);
    let hb = start_heartbeat(t0, args.heartbeat_ms);
    let tray = TrayIcon::new()?;
    tray.set_tray_icon(make_tray_icon());
    tray.set_tip("WuGesture Slint Variant".into());
    let weak0 = app.as_weak();
    let slot: Rc<RefCell<Option<AppWindow>>> = Rc::new(RefCell::new(Some(app)));
    if let Some(a) = slot.borrow().as_ref() {
        a.show()?;
    }
    schedule_noactivate(t0, weak0, 100, "AFTER_SHOW");
    let tray_show_res = tray.show();
    emit(format!(
        "LIFECYCLE mode=tray-drop pid={} rows={} hold_ms={} heartbeat_ms={} backend_env={} notifier={} cbt_hook={} tray_shown={} tray_hwnd_present={}",
        std::process::id(),
        rows,
        hold,
        args.heartbeat_ms,
        backend_env(),
        notifier,
        hook.as_ref().map(|_| "installed").unwrap_or("err"),
        tray_show_res.is_ok(),
        find_tray_hwnd().is_some()
    ));

    let slot_b = slot.clone();
    let frames_b = frames.clone();
    let hb_b = hb.clone();
    Timer::single_shot(Duration::from_millis(500), move || {
        {
            let borrow = slot_b.borrow();
            if let Some(app) = borrow.as_ref() {
                emit_state_app(t0, "B", &frames_b, &hb_b, app, "t0=shown tray_shown=1");
                apply_main_noactivate("B", t0);
        log_win_state("B", find_main_hwnd(), t0.elapsed().as_millis());
                shot_for("B", &shot_dir);
            }
        }
        let frames_d = frames_b.clone();
        let hb_d = hb_b.clone();
        let slot_d = slot_b.clone();
        Timer::single_shot(Duration::from_millis(hold), move || {
            let taken = slot_d.borrow_mut().take();
            if let Some(app) = taken {
                let _ = app.window().hide();
                let hide_at = t0.elapsed().as_millis();
                emit(format!("MARK hide_called t_ms={hide_at} is_visible={}", app.window().is_visible()));
                log_win_state("HIDDEN_BEFORE_DROP", find_main_hwnd(), hide_at);
                print_process_windows("HIDDEN_BEFORE_DROP");
                drop(app);
                emit(format!("MARK component_dropped t_ms={}", t0.elapsed().as_millis()));
            } else {
                emit("ERROR nothing_to_drop".into());
            }
            print_process_windows("AFTER_DROP");

            let frames_d2 = frames_d.clone();
            let hb_d2 = hb_d.clone();
            let slot_d2 = slot_d.clone();
            Timer::single_shot(Duration::from_millis(800), move || {
                let d_marker_at = t0.elapsed().as_millis();
                emit_state_bare(t0, "D", &frames_d2, &hb_d2, "main_window_destroyed_tray_alive=1");
                emit(format!(
                    "MARK state_D_start t_ms={d_marker_at} main_hwnd_present={} tray_hwnd_present={}",
                    find_main_hwnd().is_some(),
                    find_tray_hwnd().is_some()
                ));
                let frames_d3 = frames_d2.clone();
                let hb_d3 = hb_d2.clone();
                let slot_r = slot_d2.clone();
                let shot_r = shot_dir.clone();
                Timer::single_shot(Duration::from_millis(hold), move || {
                    emit(format!(
                        "MARK state_D_end t_ms={} hb_ticks={} main_hwnd_present={} tray_hwnd_present={}",
                        t0.elapsed().as_millis(),
                        hb_d3.get(),
                        find_main_hwnd().is_some(),
                        find_tray_hwnd().is_some()
                    ));
                    let frames_in_D = frames_d3.get();
                    match build_app(rows) {
                        Ok(app2) => {
                            let (frames2, notifier2) = install_frame_counter(&app2);
                            let weak2 = app2.as_weak();
                            *slot_r.borrow_mut() = Some(app2);
                            if let Some(a) = slot_r.borrow().as_ref() {
                                let _ = a.show();
                            }
                            schedule_noactivate(t0, weak2, 120, "AFTER_RECREATE_SHOW");
                            emit(format!(
                                "MARK recreated_shown t_ms={} notifier2={}",
                                t0.elapsed().as_millis(),
                                notifier2
                            ));
                            let frames_r = frames2.clone();
                            let hb_r = hb_d3.clone();
                            let slot_r2 = slot_r.clone();
                            let shot_r2 = shot_r.clone();
                            Timer::single_shot(Duration::from_millis(800), move || {
                                {
                                    let borrow = slot_r2.borrow();
                                    if let Some(a) = borrow.as_ref() {
                                        emit_state_app(
                                            t0,
                                            "R",
                                            &frames_r,
                                            &hb_r,
                                            a,
                                            "recreated_window_tray_alive=1",
                                        );
                                        apply_main_noactivate("R", t0);
                        log_win_state("R", find_main_hwnd(), t0.elapsed().as_millis());
                                        shot_for("R", &shot_r2);
                                    }
                                }
                                let frames_end = frames_r.clone();
                                let hb_end = hb_r.clone();
                                let slot_end = slot_r2.clone();
                                Timer::single_shot(Duration::from_millis(hold), move || {
                                    let frames_at_r = frames_end.get();
                                    let (v, m) = {
                                        let borrow = slot_end.borrow();
                                        match borrow.as_ref() {
                                            Some(a) => (a.window().is_visible(), a.window().is_minimized()),
                                            None => (false, false),
                                        }
                                    };
                                    emit(format!(
                                        "MARK state_R_end t_ms={} frames_in_D={} frames_in_R={} visible={} minimized={} hb_ticks={}",
                                        t0.elapsed().as_millis(),
                                        frames_in_D,
                                        frames_at_r,
                                        v,
                                        m,
                                        hb_end.get()
                                    ));
                                    emit(format!(
                                        "STATE_END t_ms={} visible={} minimized={} frames_in_R={} hb_ticks={} exit_reason=tray_drop_done",
                                        t0.elapsed().as_millis(),
                                        v,
                                        m,
                                        frames_end.get(),
                                        hb_end.get()
                                    ));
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

    slint::run_event_loop()?;
    emit(format!("MARK event_loop_returned t_ms={}", t0.elapsed().as_millis()));
    let _ = tray.hide();
    emit(format!(
        "MARK tray_hidden t_ms={} tray_hwnd_present={}",
        t0.elapsed().as_millis(),
        find_tray_hwnd().is_some()
    ));
    print_process_windows("AFTER_TRAY_HIDE");
    unhook_hook(hook);
    Ok(())
}

fn main() -> Result<(), slint::PlatformError> {
    let args = Args::parse();
    let Some(mode) = args.lifecycle.clone() else {
        eprintln!("slint-variant (T0.2-2): only --lifecycle MODE is implemented; see --help");
        std::process::exit(2);
    };
    start_watchdog_secs(90);
    match mode.as_str() {
        "default-hide" => lifecycle_default_hide(&args),
        "minimize-restore" => lifecycle_minimize_restore(&args),
        "until-quit-hide" => lifecycle_until_quit_hide(&args),
        "until-quit-drop" => lifecycle_until_quit_drop(&args),
        "tray-hide" => lifecycle_tray_hide(&args),
        "tray-drop" => lifecycle_tray_drop(&args),
        other => {
            eprintln!("slint-variant: unknown lifecycle mode {other}");
            std::process::exit(2);
        }
    }
}

// ---------------------------------------------------------------------------
// Win32 diagnostics / helpers
// ---------------------------------------------------------------------------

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
fn find_main_hwnd() -> Option<windows::Win32::Foundation::HWND> {
    use windows::core::BOOL;
    use windows::Win32::Foundation::{HWND, LPARAM};
    use windows::Win32::UI::WindowsAndMessaging::{
        EnumWindows, GetWindowTextW, GetWindowThreadProcessId,
    };

    struct Search {
        pid: u32,
        found: Option<isize>,
    }
    unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
        let s = &mut *(lparam.0 as *mut Search);
        let mut pid = 0u32;
        let _ = GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == s.pid {
            let mut buf = [0u16; 256];
            let len = GetWindowTextW(hwnd, &mut buf);
            if len > 0 && String::from_utf16_lossy(&buf[..len as usize]) == WINDOW_TITLE {
                s.found = Some(hwnd.0 as isize);
                return BOOL(0);
            }
        }
        BOOL(1)
    }
    let mut search = Search { pid: std::process::id(), found: None };
    unsafe {
        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut search as *mut _ as isize));
    }
    search
        .found
        .map(|raw| windows::Win32::Foundation::HWND(raw as *mut core::ffi::c_void))
}

#[cfg(not(windows))]
fn find_main_hwnd() -> Option<()> {
    None
}

/// Locate Slint's hidden tray helper window (`SlintSystemTrayWindow`) in our
/// process, the receiver of Shell_NotifyIcon callbacks.
#[cfg(windows)]
fn find_tray_hwnd() -> Option<windows::Win32::Foundation::HWND> {
    use windows::core::BOOL;
    use windows::Win32::Foundation::{HWND, LPARAM};
    use windows::Win32::UI::WindowsAndMessaging::{
        EnumWindows, GetClassNameW, GetWindowThreadProcessId,
    };

    struct Search {
        pid: u32,
        found: Option<isize>,
    }
    unsafe extern "system" fn enum_proc(hwnd: HWND, lparam: LPARAM) -> BOOL {
        let s = &mut *(lparam.0 as *mut Search);
        let mut pid = 0u32;
        let _ = GetWindowThreadProcessId(hwnd, Some(&mut pid));
        if pid == s.pid {
            let mut buf = [0u16; 128];
            let len = GetClassNameW(hwnd, &mut buf);
            if len > 0 && String::from_utf16_lossy(&buf[..len as usize]) == "SlintSystemTrayWindow" {
                s.found = Some(hwnd.0 as isize);
                return BOOL(0);
            }
        }
        BOOL(1)
    }
    let mut search = Search { pid: std::process::id(), found: None };
    unsafe {
        let _ = EnumWindows(Some(enum_proc), LPARAM(&mut search as *mut _ as isize));
    }
    search
        .found
        .map(|raw| windows::Win32::Foundation::HWND(raw as *mut core::ffi::c_void))
}

/// Programmatically deliver the same callback message the Windows shell sends
/// to Slint's tray helper window on a left click:
///   WM_APP+1 (WM_TRAYICON) with wParam = uID (1), lParam = WM_LBUTTONUP.
/// No physical click, no cursor movement, no foreground activation.
#[cfg(windows)]
fn post_tray_left_click(hwnd: Option<windows::Win32::Foundation::HWND>) -> bool {
    use windows::Win32::Foundation::{LPARAM, WPARAM};
    use windows::Win32::UI::WindowsAndMessaging::PostMessageW;
    const WM_TRAYICON: u32 = 0x8000 + 1; // WM_APP + 1 (i-slint-core items/system_tray/windows.rs)
    const WM_LBUTTONUP_U32: u32 = 0x0202;
    let Some(h) = hwnd else { return false };
    unsafe {
        PostMessageW(
            Some(h),
            WM_TRAYICON,
            WPARAM(1),
            LPARAM(WM_LBUTTONUP_U32 as isize),
        )
        .is_ok()
    }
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
        SetWindowsHookExW(WH_CBT, Some(noactivate_cbt_proc), None, tid).map_err(|e| format!("{e}"))
    }
}

#[cfg(not(windows))]
fn install_noactivate_hook() -> Result<(), String> {
    Ok(())
}

/// Add WS_EX_NOACTIVATE to the main window (if present) and log when it was
/// actually (re)applied. winit rebuilds GWL_EXSTYLE from its own flag set on
/// every show/hide transition (`WindowState::apply_diff`), which drops any
/// extra ex-style bit; the harness therefore re-applies the bit after each
/// show and while the window is hidden (before any re-show), and logs the
/// exstyle at every state marker.
#[cfg(windows)]
fn apply_main_noactivate(tag: &str, t0: Instant) -> bool {
    use windows::Win32::UI::WindowsAndMessaging::{
        GetWindowLongPtrW, SetWindowLongPtrW, GWL_EXSTYLE, WS_EX_NOACTIVATE,
    };
    let Some(h) = find_main_hwnd() else {
        emit(format!("MARK noactivate_missing tag={tag} t_ms={}", t0.elapsed().as_millis()));
        return false;
    };
    unsafe {
        let ex = GetWindowLongPtrW(h, GWL_EXSTYLE);
        if (ex as u32 & WS_EX_NOACTIVATE.0 as u32) == 0 {
            SetWindowLongPtrW(h, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE.0 as isize);
            let after = GetWindowLongPtrW(h, GWL_EXSTYLE);
            emit(format!(
                "MARK noactivate_applied tag={tag} t_ms={} prev_exstyle=0x{:08X} new_exstyle=0x{:08X}",
                t0.elapsed().as_millis(),
                ex as u32,
                after as u32
            ));
            return (after as u32 & WS_EX_NOACTIVATE.0 as u32) != 0;
        }
    }
    true
}

#[cfg(not(windows))]
fn apply_main_noactivate(_tag: &str, _t0: Instant) -> bool {
    true
}

fn schedule_noactivate(t0: Instant, weak: slint::Weak<AppWindow>, delay_ms: u64, tag: &'static str) {
    Timer::single_shot(Duration::from_millis(delay_ms), move || {
        if weak.upgrade().is_some() {
            apply_main_noactivate(tag, t0);
        }
    });
}

#[cfg(windows)]
fn unhook_hook(hook: Result<windows::Win32::UI::WindowsAndMessaging::HHOOK, String>) {
    use windows::Win32::UI::WindowsAndMessaging::UnhookWindowsHookEx;
    if let Ok(h) = hook {
        unsafe {
            let _ = UnhookWindowsHookEx(h);
        }
    }
}

#[cfg(not(windows))]
fn unhook_hook(_hook: Result<(), String>) {}

/// Log exstyle / topmost / foreground / occlusion for a window (read-only checks,
/// no SetWindowPos/SetForegroundWindow).
#[cfg(windows)]
fn log_win_state(tag: &str, hwnd: Option<windows::Win32::Foundation::HWND>, t_ms: u128) {
    use windows::Win32::Foundation::{POINT, RECT};
    use windows::Win32::Graphics::Gdi::ClientToScreen;
    use windows::Win32::UI::WindowsAndMessaging::{
        GetAncestor, GetClientRect, GetForegroundWindow, GetWindowLongPtrW, GetWindowRect,
        IsWindowVisible, WindowFromPoint, GA_ROOT, GWL_EXSTYLE, WS_EX_NOACTIVATE, WS_EX_TOPMOST,
    };
    let Some(h) = hwnd else {
        emit(format!("WIN_STATE tag={tag} t_ms={t_ms} hwnd=missing"));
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
        let mut covered_pts = 0u32;
        let mut total_pts = 0u32;
        if !cr.right.is_negative() && cr.right > 0 && cr.bottom > 0 {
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
        }
        let covered_pct = if total_pts > 0 {
            covered_pts as f64 * 100.0 / total_pts as f64
        } else {
            f64::NAN
        };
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
                    )
                    .is_ok()
                    {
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
            "WIN_STATE tag={tag} t_ms={t_ms} hwnd=0x{:X} window_px={}x{}@({},{}) client_px={}x{} exstyle=0x{:08X} noactivate={} topmost={} visible={} foreground_is_ours={} covered_grid_pct={:.1} input_desktop={}",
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
            covered_pct,
            input_desktop,
        ));
    }
}

#[cfg(not(windows))]
fn log_win_state(_tag: &str, _hwnd: Option<()>, _t_ms: u128) {}

#[cfg(not(windows))]
fn find_tray_hwnd() -> Option<()> {
    None
}

#[cfg(not(windows))]
fn post_tray_left_click(_hwnd: Option<()>) -> bool {
    false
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

/// Capture the client area to a 32bpp BMP. Methods tried in order:
/// PrintWindow(PW_CLIENTONLY|PW_RENDERFULLCONTENT=3), PrintWindow(flags=1),
/// BitBlt from the window DC. (No screen-DC fallback, to avoid capturing
/// occluding windows on the shared desktop.)
#[cfg(windows)]
fn capture_client_bmp(
    hwnd: windows::Win32::Foundation::HWND,
    path: &std::path::Path,
) -> Result<(bool, u32, u32, f64, f64, &'static str), String> {
    use windows::Win32::Graphics::Gdi::{
        BitBlt, CreateCompatibleDC, CreateDIBSection, DeleteDC, DeleteObject, GetDC, ReleaseDC,
        SelectObject, BITMAPINFO, BITMAPINFOHEADER, BI_RGB, DIB_RGB_COLORS, HGDIOBJ, RGBQUAD,
        SRCCOPY,
    };
    use windows::Win32::Storage::Xps::{PrintWindow, PRINT_WINDOW_FLAGS};
    use windows::Win32::UI::WindowsAndMessaging::GetClientRect;
    unsafe {
        let mut rc = windows::Win32::Foundation::RECT::default();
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

        let do_capture = |method: &str| -> bool {
            match method {
                "printwindow3" => PrintWindow(hwnd, mem_dc, PRINT_WINDOW_FLAGS(3)).as_bool(),
                "printwindow1" => PrintWindow(hwnd, mem_dc, PRINT_WINDOW_FLAGS(1)).as_bool(),
                "windowdc-bitblt" => {
                    let wdc = GetDC(Some(hwnd));
                    let ok = BitBlt(mem_dc, 0, 0, w, h, Some(wdc), 0, 0, SRCCOPY).is_ok();
                    ReleaseDC(Some(hwnd), wdc);
                    ok
                }
                _ => false,
            }
        };
        let methods = ["printwindow3", "printwindow1", "windowdc-bitblt"];
        let mut best_method = methods[0];
        let mut best_nb = -1.0f64;
        for m in methods {
            let _ok = do_capture(m);
            let st = dib_stats(bits as *const u8, n);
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
        emit(format!("SHOT tag={tag} error=create_dir:{e}"));
        return;
    }
    let file = dir_path.join(format!("shot_{tag}.bmp"));
    match capture_client_bmp(hwnd, &file) {
        Ok((ok, w, h, nonblack, luma, method)) => emit(format!(
            "SHOT tag={tag} path={} w={w} h={h} ok={ok} method={method} nonblack_pct={nonblack:.2} mean_luma={luma:.2}",
            file.display()
        )),
        Err(e) => emit(format!("SHOT tag={tag} error={e}")),
    }
}
