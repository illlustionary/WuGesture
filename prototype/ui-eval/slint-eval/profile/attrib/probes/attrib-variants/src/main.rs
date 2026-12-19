// T0.1 W3/W4 attribution probe (single binary, multiple runtime modes).
//
// Modes / arguments:
//   --variant=empty|ascii|chinese|form|list   cumulative content variant (default: list)
//   --font-mode=system|minimal                system: default Slint fontique collection (system fonts)
//                                             minimal: supply a system_fonts:false collection containing
//                                                      only --font-file (W4)
//   --font-file=<path>                        font file for --font-mode=minimal (default C:\Windows\Fonts\msyh.ttc)
//   --self-test                               auto: show -> STATE_B (8 s) -> set_minimized(true) -> STATE_A (8 s) -> quit
//   --rows N                                  rows for --variant=list (default 1000)
//   --hold-b-ms MS / --hold-a-ms MS           hold durations (default 8000 / 8000)

use std::cell::Cell;
use std::io::Write;
use std::rc::Rc;
use std::time::{Duration, Instant};

use slint::{ComponentHandle, ModelRc, SharedString, Timer, VecModel};
slint::include_modules!();

#[derive(Clone)]
struct Args {
    variant: String,
    font_mode: String,
    font_file: String,
    self_test: bool,
    rows: usize,
    hold_b_ms: u64,
    hold_a_ms: u64,
}

impl Default for Args {
    fn default() -> Self {
        Self {
            variant: "list".into(),
            font_mode: "system".into(),
            font_file: r"C:\Windows\Fonts\msyh.ttc".into(),
            self_test: false,
            rows: 1000,
            hold_b_ms: 8000,
            hold_a_ms: 8000,
        }
    }
}

fn variant_index(name: &str) -> Option<i32> {
    match name {
        "empty" => Some(0),
        "ascii" => Some(1),
        "chinese" => Some(2),
        "form" => Some(3),
        "list" => Some(4),
        _ => None,
    }
}

impl Args {
    fn parse() -> Self {
        let mut args = Args::default();
        let mut it = std::env::args().skip(1);
        while let Some(arg) = it.next() {
            if let Some(v) = arg.strip_prefix("--variant=") {
                args.variant = v.to_string();
            } else if let Some(v) = arg.strip_prefix("--font-mode=") {
                args.font_mode = v.to_string();
            } else if let Some(v) = arg.strip_prefix("--font-file=") {
                args.font_file = v.to_string();
            } else if let Some(v) = arg.strip_prefix("--rows=") {
                if let Ok(n) = v.parse::<usize>() {
                    args.rows = n.max(1);
                }
            } else {
                match arg.as_str() {
                    "--self-test" => args.self_test = true,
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
                    "--help" | "-h" => {
                        println!(
                            "Usage: attrib-variants [--variant=empty|ascii|chinese|form|list] \
                             [--font-mode=system|minimal] [--font-file=PATH] [--self-test] \
                             [--rows N] [--hold-b-ms MS] [--hold-a-ms MS]"
                        );
                        std::process::exit(0);
                    }
                    other => eprintln!("attrib-variants: ignoring unknown argument {other}"),
                }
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

struct MappedBytes(memmap2::Mmap);
impl AsRef<[u8]> for MappedBytes {
    fn as_ref(&self) -> &[u8] {
        &self.0
    }
}

/// W4: replace Slint's default font collection (system fonts enumerated via DirectWrite by
/// fontique) with a minimal one that has `system_fonts: false` and only the given font file
/// registered (memory-mapped, like fontique's own file loader). Must run before the Slint
/// platform/context is initialized (i.e. before creating the component).
fn setup_minimal_font(path: &str) -> Result<(), Box<dyn std::error::Error>> {
    use slint::fontique_012::{fontique, set_shared_collection};
    let file = std::fs::File::open(path)?;
    let mmap = unsafe { memmap2::Mmap::map(&file)? };
    let mut collection = fontique::Collection::new(fontique::CollectionOptions {
        shared: true,
        system_fonts: false,
    });
    let blob = fontique::Blob::new(std::sync::Arc::new(MappedBytes(mmap)));
    let fonts = collection.register_fonts(blob, None);
    let ids: Vec<fontique::FamilyId> = fonts.iter().map(|(id, _)| *id).collect();
    let family_names: Vec<String> = collection.family_names().take(12).map(|s| s.to_string()).collect();
    emit(format!(
        "FONT_MINIMAL file={} families={} family_names={:?}",
        path,
        ids.len(),
        family_names
    ));
    for gf in [
        fontique::GenericFamily::SansSerif,
        fontique::GenericFamily::SystemUi,
        fontique::GenericFamily::UiSansSerif,
    ] {
        collection.set_generic_families(gf, ids.iter().copied());
    }
    set_shared_collection(collection)?;
    Ok(())
}

fn start_watchdog() {
    std::thread::spawn(|| {
        std::thread::sleep(Duration::from_secs(90));
        emit("WATCHDOG_TIMEOUT self-test exceeded 90 s".into());
        std::process::exit(124);
    });
}

fn run_self_test(app: VariantWindow, args: Args) -> Result<(), slint::PlatformError> {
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
        "SELFTEST start pid={} variant={} font_mode={} font_file={} rows={} hold_b_ms={} hold_a_ms={} state_a=minimized backend_env={} notifier={}",
        std::process::id(),
        args.variant,
        args.font_mode,
        args.font_file,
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
            // Same definition as slint-eval: A = minimized (Slint 1.19 hide() of the last window
            // ends the desktop event loop, so minimizing is used for the background state).
            app.window().set_minimized(true);
            phase_hide.set(2);
            emit(format!("SELFTEST minimize_requested t_ms={}", t0.elapsed().as_millis()));

            let weak_a = weak_hide.clone();
            let fb_a = fb_hide.clone();
            let fa_a = fa_hide.clone();
            Timer::single_shot(Duration::from_millis(500), move || {
                let Some(app) = weak_a.upgrade() else { return };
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

fn main() -> Result<(), Box<dyn std::error::Error>> {
    let args = Args::parse();
    let Some(vidx) = variant_index(&args.variant) else {
        eprintln!("attrib-variants: unknown --variant={} (expected empty|ascii|chinese|form|list)", args.variant);
        std::process::exit(2);
    };
    if args.self_test {
        start_watchdog();
    }
    match args.font_mode.as_str() {
        "system" => {}
        "minimal" => setup_minimal_font(&args.font_file)?,
        other => {
            eprintln!("attrib-variants: unknown --font-mode={other} (expected system|minimal)");
            std::process::exit(2);
        }
    }

    let app = VariantWindow::new()?;
    app.set_variant(vidx);
    // Rows model is only populated for the list variant so the model allocation is counted in
    // the list increment rather than in every variant.
    if vidx >= 4 {
        app.set_rows(ModelRc::new(VecModel::from(make_rows(args.rows))));
    }
    app.window().set_position(slint::LogicalPosition::new(60.0, 24.0));

    if args.self_test {
        run_self_test(app, args)?;
    } else {
        app.show()?;
        app.run()?;
    }
    Ok(())
}
