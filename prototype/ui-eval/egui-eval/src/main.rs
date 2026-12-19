//! WuGesture low-footprint refactor - egui capability and footprint evaluation sample.
//!
//! Modes:
//!   (default)         interactive sample window
//!   --self-test       automated A/B footprint run with STATE_B / STATE_A markers, auto exits
//!   --scroll-bench    automated continuous virtualized-list scroll benchmark, auto exits
//!
//! Built against eframe / egui / egui_extras 0.38.1 with default eframe features
//! (wgpu renderer, AccessKit, system font fallback).

use std::io::Write as _;
use std::time::{Duration, Instant};

use eframe::egui::{
    self, Align, Align2, Button, Color32, ComboBox, CursorIcon, FontId, Frame, Id, Label, Layout,
    Margin, Modal, PointerButton, Rect, ResizeDirection, RichText, Sense, Slider,
    Stroke, StrokeKind, TextEdit, TextStyle, Ui, UiBuilder, ViewportCommand, WidgetInfo, pos2, vec2,
};
use egui::scroll_area::ScrollBarVisibility;
use egui_extras::{Column, TableBuilder};

// ---------------------------------------------------------------------------
// Constants / palette
// ---------------------------------------------------------------------------

const TOTAL_ROWS: usize = 1000;
const TITLE_BAR_HEIGHT: f32 = 44.0;
const RESIZE_GRIP: f32 = 5.0;

const BG: Color32 = Color32::from_rgb(15, 17, 22);
const TITLE_BG: Color32 = Color32::from_rgb(20, 23, 30);
const CARD_BG: Color32 = Color32::from_rgb(25, 28, 36);
const CARD_BORDER: Color32 = Color32::from_rgb(44, 48, 61);
const INPUT_BG: Color32 = Color32::from_rgb(17, 20, 27);
const TEXT: Color32 = Color32::from_rgb(231, 235, 242);
const MUTED: Color32 = Color32::from_rgb(148, 157, 176);
const ACCENT: Color32 = Color32::from_rgb(112, 135, 255);
const ACCENT_TEXT: Color32 = Color32::from_rgb(255, 255, 255);
const SUCCESS: Color32 = Color32::from_rgb(80, 196, 148);
const DANGER: Color32 = Color32::from_rgb(205, 66, 58);
const DIM: Color32 = Color32::from_rgb(96, 104, 122);

const GESTURES: [&str; 8] = [
    "向下", "向上", "向左", "向右", "左下", "右下", "左上", "右上",
];
const ACTIONS: [&str; 6] = [
    "最小化窗口",
    "切换最大化",
    "关闭窗口",
    "播放 / 暂停",
    "下一曲",
    "音量 +5%",
];

const PHASE_B_VISIBLE_SECS: f64 = 8.0;
const PHASE_A_MINIMIZED_SECS: f64 = 8.0;
const STABLE_WINDOW_START_SECS: f64 = 2.0;
const STABLE_WINDOW_END_SECS: f64 = 7.0;

const BENCH_WARMUP_FRAMES: u64 = 30;
const BENCH_FRAMES: u64 = 300;
const BENCH_SCROLL_STEP_ROWS: usize = 23;

// ---------------------------------------------------------------------------
// stdout helpers (flushed so an external probe sees markers immediately)
// ---------------------------------------------------------------------------

/// Next 1 Hz harness tick, phase-shifted by 0.25 s (0.75, 1.75, 2.75, ...).
fn next_tick(t: f64) -> f64 {
    ((t + 0.25).floor() + 1.0) - 0.25
}

fn emit_line(line: &str) {
    let mut out = std::io::stdout().lock();
    let _ = writeln!(out, "{line}");
    let _ = out.flush();
}

macro_rules! event {
    ($($arg:tt)*) => {
        emit_line(&format!($($arg)*))
    };
}

// ---------------------------------------------------------------------------
// Windows runtime diagnostics (no external crate needed)
// ---------------------------------------------------------------------------

#[cfg(windows)]
mod win_diag {
    #[link(name = "user32")]
    unsafe extern "system" {
        fn GetThreadDpiAwarenessContext() -> isize;
        fn AreDpiAwarenessContextsEqual(context: isize, other: isize) -> i32;
        fn GetAwarenessFromDpiAwarenessContext(context: isize) -> i32;
        fn GetSystemMetrics(index: i32) -> i32;
        fn GetKeyboardLayoutList(n_buff: i32, list: *mut isize) -> i32;
        fn SetCursorPos(x: i32, y: i32) -> i32;
    }

    /// Park the mouse pointer in the top-left screen corner so that automated runs are not
    /// perturbed by hover-driven repaints (tooltips, floating scroll-bar hover highlight).
    /// The sample window is centred and never covers (0, 0).
    pub fn park_cursor() -> bool {
        unsafe { SetCursorPos(0, 0) != 0 }
    }

    pub fn report() -> String {
        // DPI_AWARENESS_CONTEXT_* pseudo handles: UNAWARE=-1, SYSTEM=-2, PMV1=-3, PMV2=-4
        // SM_IMMENABLED = 82
        unsafe {
            let context = GetThreadDpiAwarenessContext();
            let pmv2 = AreDpiAwarenessContextsEqual(context, -4) != 0;
            let pmv1 = AreDpiAwarenessContextsEqual(context, -3) != 0;
            let system_aware = AreDpiAwarenessContextsEqual(context, -2) != 0;
            let unaware = AreDpiAwarenessContextsEqual(context, -1) != 0;
            let awareness_level = GetAwarenessFromDpiAwarenessContext(context);
            let imm_enabled = GetSystemMetrics(82) != 0;
            let keyboard_layouts = GetKeyboardLayoutList(0, std::ptr::null_mut());
            format!(
                "DPI_AWARENESS pmv2={pmv2} pmv1={pmv1} system_aware={system_aware} unaware={unaware} \
                 awareness_level={awareness_level} thread_dpi_ctx=0x{:X}",
                context as usize
            ) + &format!(
                "\nIME_ENV imm_enabled={imm_enabled} keyboard_layouts={keyboard_layouts}"
            )
        }
    }
}

#[cfg(not(windows))]
mod win_diag {
    pub fn report() -> String {
        "DPI_AWARENESS (non-windows build, no diagnostic)".to_owned()
    }

    pub fn park_cursor() -> bool {
        false
    }
}

// ---------------------------------------------------------------------------
// App data
// ---------------------------------------------------------------------------

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum RunMode {
    Interactive,
    SelfTest,
    ScrollBench,
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Phase {
    B,
    MinimizeRequested,
    A,
    Exiting,
}

struct FormState {
    name: String,
    note: String,
    gesture_idx: usize,
    action_idx: usize,
    enabled: bool,
    swallow: bool,
    threshold_px: f32,
    modal_open: bool,
    saved_once: bool,
}

impl FormState {
    fn new() -> Self {
        Self {
            name: "向下拖动 → 最小化窗口".to_owned(),
            note: "用于验证中文输入、多行编辑与虚拟化列表的组合表单。\n可在此试用系统输入法组词。".to_owned(),
            gesture_idx: 0,
            action_idx: 0,
            enabled: true,
            swallow: true,
            threshold_px: 24.0,
            modal_open: false,
            saved_once: false,
        }
    }

    fn reset(&mut self) {
        let saved = self.saved_once;
        *self = Self::new();
        self.saved_once = saved;
    }
}

struct RuleRow {
    id: usize,
    name: String,
    gesture: &'static str,
    action: &'static str,
    enabled: bool,
    scope: &'static str,
}

impl RuleRow {
    fn make(index: usize) -> Self {
        let enabled = index % 4 != 2;
        let scope = if index % 5 == 0 { "全局" } else { "应用" };
        Self {
            id: index + 1,
            name: format!("规则 {:04} · {}手势", index + 1, GESTURES[index % GESTURES.len()]),
            gesture: GESTURES[index % GESTURES.len()],
            action: ACTIONS[index % ACTIONS.len()],
            enabled,
            scope,
        }
    }
}

struct EguiEvalApp {
    mode: RunMode,
    form: FormState,
    rows: Vec<RuleRow>,

    // lifecycle / self-test state
    phase: Phase,
    started: bool,
    t_b: Instant,
    t_a: Option<Instant>,
    ui_frames: u64,
    logic_calls: u64,
    b_stable_ui_frames: u32,
    a_ui_frames: u32,
    a_stable_logic_calls: u32,
    modal_auto_opened: bool,
    modal_auto_closed: bool,
    minimize_requested_at: Option<Instant>,
    /// Self-test diagnostics: which egui/winit callsites requested the repaints that woke
    /// each UI pass during phase B (counted from `Context::repaint_causes()`).
    b_repaint_causes: std::collections::BTreeMap<String, u32>,
    first_frame_logged: bool,

    // virtualization counters
    rows_built_this_frame: usize,
    rows_built_last: usize,
    rows_built_min: usize,
    rows_built_max: usize,

    // scroll benchmark state
    bench_mode_frames: u64,
    bench_started: bool,
    bench_done: bool,
    bench_started_at: Option<Instant>,
    bench_last_ui_start: Option<Instant>,
    bench_target_row: usize,
    bench_durations_ms: Vec<f64>,
    bench_intervals_ms: Vec<f64>,
    bench_built_sum: u64,
    bench_built_max: usize,
    bench_measured_frames: u64,
}

impl EguiEvalApp {
    fn new(cc: &eframe::CreationContext<'_>, mode: RunMode) -> Self {
        configure_style(&cc.egui_ctx);
        let rows = (0..TOTAL_ROWS).map(RuleRow::make).collect();
        Self {
            mode,
            form: FormState::new(),
            rows,
            phase: Phase::B,
            started: false,
            t_b: Instant::now(),
            t_a: None,
            ui_frames: 0,
            logic_calls: 0,
            b_stable_ui_frames: 0,
            a_ui_frames: 0,
            a_stable_logic_calls: 0,
            modal_auto_opened: false,
            modal_auto_closed: false,
            minimize_requested_at: None,
            b_repaint_causes: std::collections::BTreeMap::new(),
            first_frame_logged: false,
            rows_built_this_frame: 0,
            rows_built_last: 0,
            rows_built_min: usize::MAX,
            rows_built_max: 0,
            bench_mode_frames: 0,
            bench_started: false,
            bench_done: false,
            bench_started_at: None,
            bench_last_ui_start: None,
            bench_target_row: 0,
            bench_durations_ms: Vec::with_capacity(BENCH_FRAMES as usize + 2),
            bench_intervals_ms: Vec::with_capacity(BENCH_FRAMES as usize + 2),
            bench_built_sum: 0,
            bench_built_max: 0,
            bench_measured_frames: 0,
        }
    }

    fn note_rows_built(&mut self, built: usize) {
        self.rows_built_last = built;
        if built > 0 {
            self.rows_built_min = self.rows_built_min.min(built);
            self.rows_built_max = self.rows_built_max.max(built);
        }
    }

    /// Called at the top of a UI pass in scroll-bench mode. Returns whether this
    /// frame should request continuous repaint.
    fn begin_bench_frame(&mut self, ui_start: Instant, ctx: &egui::Context) -> bool {
        if self.mode != RunMode::ScrollBench || self.bench_done {
            return false;
        }
        let frame_idx = self.bench_mode_frames;
        self.bench_mode_frames += 1;

        if !self.bench_started {
            if frame_idx >= BENCH_WARMUP_FRAMES {
                self.bench_started = true;
                self.bench_started_at = Some(ui_start);
                self.bench_last_ui_start = Some(ui_start);
                self.bench_target_row = 37;
                event!(
                    "BENCH_START total_rows={} warmup_frames={} target_frames={}",
                    TOTAL_ROWS,
                    BENCH_WARMUP_FRAMES,
                    BENCH_FRAMES
                );
            } else {
                self.bench_target_row = 0;
            }
        } else {
            if let Some(last) = self.bench_last_ui_start {
                self.bench_intervals_ms
                    .push((ui_start - last).as_secs_f64() * 1000.0);
            }
            self.bench_last_ui_start = Some(ui_start);
            let step = self.bench_measured_frames as usize + 1;
            self.bench_target_row =
                (37 + step * BENCH_SCROLL_STEP_ROWS) % (TOTAL_ROWS - 24);
        }

        ctx.request_repaint();
        true
    }

    /// Called at the end of a UI pass in scroll-bench mode, before closing at the limit.
    fn end_bench_frame(&mut self, ui_start: Instant, ctx: &egui::Context) {
        if self.mode != RunMode::ScrollBench || !self.bench_started || self.bench_done {
            return;
        }
        let update_ms = ui_start.elapsed().as_secs_f64() * 1000.0;
        self.bench_durations_ms.push(update_ms);
        self.bench_built_sum += self.rows_built_this_frame as u64;
        self.bench_built_max = self.bench_built_max.max(self.rows_built_this_frame);
        self.bench_measured_frames += 1;

        if self.bench_measured_frames >= BENCH_FRAMES {
            self.bench_done = true;
            let elapsed_ms = self
                .bench_started_at
                .map(|t| ui_start.duration_since(t).as_secs_f64() * 1000.0)
                .unwrap_or(0.0);
            let mut sorted = self.bench_durations_ms.clone();
            sorted.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
            let median = percentile(&sorted, 0.50);
            let p95 = percentile(&sorted, 0.95);
            let max = sorted.last().copied().unwrap_or(0.0);
            let mut intervals = self.bench_intervals_ms.clone();
            intervals.sort_by(|a, b| a.partial_cmp(b).unwrap_or(std::cmp::Ordering::Equal));
            let interval_median = percentile(&intervals, 0.50);
            let interval_p95 = percentile(&intervals, 0.95);
            let frames = self.bench_measured_frames.max(1) as f64;
            event!(
                "BENCH_END frames={} elapsed_ms={:.1} avg_period_ms={:.2} \
                 ui_update_median_ms={:.3} ui_update_p95_ms={:.3} ui_update_max_ms={:.3} \
                 ui_interval_median_ms={:.2} ui_interval_p95_ms={:.2} \
                 built_rows_avg={:.2} built_rows_max={} total_rows={}",
                self.bench_measured_frames,
                elapsed_ms,
                elapsed_ms / frames,
                median,
                p95,
                max,
                interval_median,
                interval_p95,
                self.bench_built_sum as f64 / frames,
                self.bench_built_max,
                TOTAL_ROWS
            );
            ctx.send_viewport_cmd(ViewportCommand::Close);
        }
    }
}

fn percentile(sorted: &[f64], p: f64) -> f64 {
    if sorted.is_empty() {
        return 0.0;
    }
    let idx = ((sorted.len() - 1) as f64 * p).round() as usize;
    sorted[idx.min(sorted.len() - 1)]
}

fn configure_style(ctx: &egui::Context) {
    let mut visuals = egui::Visuals::dark();
    visuals.override_text_color = Some(TEXT);
    visuals.panel_fill = BG;
    visuals.window_fill = CARD_BG;
    visuals.window_stroke = Stroke::new(1.0, CARD_BORDER);
    visuals.extreme_bg_color = INPUT_BG;
    visuals.faint_bg_color = Color32::from_rgb(30, 34, 44);
    visuals.selection.bg_fill = Color32::from_rgb(62, 76, 150);
    visuals.selection.stroke = Stroke::new(1.0, Color32::from_rgb(200, 210, 255));
    visuals.hyperlink_color = ACCENT;
    visuals.widgets.inactive.bg_fill = Color32::from_rgb(33, 37, 48);
    visuals.widgets.inactive.weak_bg_fill = Color32::from_rgb(33, 37, 48);
    visuals.widgets.inactive.bg_stroke = Stroke::new(1.0, Color32::from_rgb(54, 59, 75));
    visuals.widgets.hovered.bg_fill = Color32::from_rgb(42, 47, 62);
    visuals.widgets.hovered.weak_bg_fill = Color32::from_rgb(42, 47, 62);
    visuals.widgets.hovered.bg_stroke = Stroke::new(1.0, Color32::from_rgb(82, 92, 122));
    visuals.widgets.active.bg_fill = Color32::from_rgb(50, 57, 80);
    visuals.widgets.active.weak_bg_fill = Color32::from_rgb(50, 57, 80);
    visuals.widgets.active.bg_stroke = Stroke::new(1.0, ACCENT);
    visuals.widgets.open.bg_fill = Color32::from_rgb(42, 47, 62);
    visuals.widgets.noninteractive.bg_stroke = Stroke::new(1.0, CARD_BORDER);
    visuals.widgets.noninteractive.fg_stroke = Stroke::new(1.0, MUTED);
    ctx.set_visuals(visuals);

    ctx.all_styles_mut(|style| {
        style.spacing.item_spacing = vec2(8.0, 8.0);
        style.spacing.button_padding = vec2(12.0, 6.0);
        style.spacing.interact_size.y = 28.0;
        style.spacing.scroll.bar_width = 10.0;
        style.text_styles.insert(TextStyle::Heading, FontId::proportional(22.0));
        style.text_styles.insert(TextStyle::Body, FontId::proportional(14.0));
        style.text_styles.insert(TextStyle::Button, FontId::proportional(14.0));
        style.text_styles.insert(TextStyle::Small, FontId::proportional(12.0));
        style.text_styles.insert(TextStyle::Monospace, FontId::monospace(13.0));
    });
}

// ---------------------------------------------------------------------------
// eframe::App
// ---------------------------------------------------------------------------

impl eframe::App for EguiEvalApp {
    fn clear_color(&self, _visuals: &egui::Visuals) -> [f32; 4] {
        BG.to_normalized_gamma_f32()
    }

    fn logic(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        self.logic_calls += 1;

        if self.mode != RunMode::SelfTest {
            return;
        }

        match self.phase {
            Phase::MinimizeRequested => {
                // eframe 0.38: while minimized/invisible only App::logic runs; no egui pass, no paint.
                let viewport = ctx.input(|i| i.viewport().clone());
                let hidden = viewport.minimized == Some(true) || viewport.visible() == Some(false);
                if hidden {
                    self.phase = Phase::A;
                    let t_a = Instant::now();
                    self.t_a = Some(t_a);
                    let since_b = self
                        .minimize_requested_at
                        .map(|t| t.elapsed().as_secs_f64() * 1000.0)
                        .unwrap_or(-1.0);
                    event!(
                        "STATE_A t_ms_since_minimize_request={:.1} logic_calls_total={} ui_frames_total={} minimized={:?} visible={:?}",
                        since_b,
                        self.logic_calls,
                        self.ui_frames,
                        viewport.minimized,
                        viewport.visible()
                    );
                    // 1 Hz harness heartbeat: with egui's on-demand repaint nothing runs while
                    // the window is minimized unless a timer (ours) or an event wakes the loop.
                    // Ticks land at 0.75, 1.75, 2.75 ... so the 2..7 s stable window never
                    // depends on an exact integer-boundary wake-up.
                    ctx.request_repaint_after(Duration::from_millis(750));
                } else {
                    ctx.request_repaint_after(Duration::from_millis(60));
                }
            }
            Phase::A => {
                let elapsed = self.t_a.map(|t| t.elapsed()).unwrap_or_default();
                let secs = elapsed.as_secs_f64();
                if secs >= STABLE_WINDOW_START_SECS && secs <= STABLE_WINDOW_END_SECS {
                    self.a_stable_logic_calls += 1;
                }
                if secs >= PHASE_A_MINIMIZED_SECS - 0.1 {
                    event!(
                        "A_END a_duration_ms={:.1} ui_frames_in_A={} logic_calls_total={} a_stable_logic_calls_2s_7s={} rows_built_min={} rows_built_max={} rows_built_last={}",
                        secs * 1000.0,
                        self.a_ui_frames,
                        self.logic_calls,
                        self.a_stable_logic_calls,
                        if self.rows_built_min == usize::MAX { 0 } else { self.rows_built_min },
                        self.rows_built_max,
                        self.rows_built_last
                    );
                    event!(
                        "SELF_TEST_DONE total_ui_frames={} total_logic_calls={} b_stable_ui_frames_2s_7s={} a_stable_logic_calls_2s_7s={} a_ui_frames={}",
                        self.ui_frames,
                        self.logic_calls,
                        self.b_stable_ui_frames,
                        self.a_stable_logic_calls,
                        self.a_ui_frames
                    );
                    self.phase = Phase::Exiting;
                    ctx.send_viewport_cmd(ViewportCommand::Close);
                } else {
                    // Next 1 Hz heartbeat (each heartbeat is one App::logic call; no egui pass).
                    let next = next_tick(secs);
                    let target = if next > PHASE_A_MINIMIZED_SECS - 0.1 {
                        PHASE_A_MINIMIZED_SECS - 0.1
                    } else {
                        next
                    };
                    ctx.request_repaint_after(Duration::from_secs_f64(
                        (target - secs).max(0.05),
                    ));
                }
            }
            Phase::B | Phase::Exiting => {}
        }
    }

    fn ui(&mut self, ui: &mut egui::Ui, _frame: &mut eframe::Frame) {
        let ui_start = Instant::now();
        let ctx = ui.ctx().clone();
        self.ui_frames += 1;
        if self.mode == RunMode::SelfTest && self.started && self.phase == Phase::B {
            for c in ctx.repaint_causes() {
                let file = c.file.rsplit(['/', '\\']).next().unwrap_or(c.file);
                let key = format!("{}:{} {}", file, c.line, c.reason);
                *self.b_repaint_causes.entry(key).or_default() += 1;
            }
        }

        if !self.started {
            self.started = true;
            self.t_b = ui_start;
            event!(
                "STATE_B mode={:?} pid={} eframe=0.38.1 egui=0.38.1 egui_extras=0.38.1 renderer=wgpu",
                self.mode,
                std::process::id()
            );
            event!("{}", win_diag::report());
            if self.mode != RunMode::Interactive {
                event!(
                    "INPUT_CONDITIONS cursor_parked_to=0,0 ok={} window_centered=true",
                    win_diag::park_cursor()
                );
            }
            let native_ppp = ctx.input(|i| i.viewport().native_pixels_per_point);
            let zoom = ctx.zoom_factor();
            let rect = ui.max_rect();
            event!(
                "DISPLAY native_pixels_per_point={:?} egui_pixels_per_point={:.3} zoom_factor={:.3} logical_rect={:.1}x{:.1}",
                native_ppp,
                ctx.pixels_per_point(),
                zoom,
                rect.width(),
                rect.height()
            );

            if self.mode == RunMode::SelfTest {
                // Schedule the first wake-up; egui itself is on-demand, so without this
                // timer the UI would sleep indefinitely in an automated run.
                ctx.request_repaint_after(Duration::from_millis(350));
            } else if self.mode == RunMode::ScrollBench {
                event!("BENCH_WARMUP");
            }
        }

        // --- self-test timeline (all values relative to first UI frame) ---
        if self.mode == RunMode::SelfTest {
            let t = self.t_b.elapsed().as_secs_f64();
            if self.phase == Phase::B
                && (STABLE_WINDOW_START_SECS..=STABLE_WINDOW_END_SECS).contains(&t)
            {
                self.b_stable_ui_frames += 1;
            }
            if self.phase == Phase::A {
                self.a_ui_frames += 1;
            }

            if !self.modal_auto_opened {
                if t >= 0.35 {
                    self.form.modal_open = true;
                    self.modal_auto_opened = true;
                    event!("MODAL_OPENED t_ms={:.0}", t * 1000.0);
                    ctx.request_repaint_after(Duration::from_millis(750));
                } else {
                    ctx.request_repaint_after(Duration::from_secs_f64((0.35 - t).max(0.01)));
                }
            } else if !self.modal_auto_closed {
                if t >= 1.10 {
                    self.form.modal_open = false;
                    self.modal_auto_closed = true;
                    event!("MODAL_CLOSED t_ms={:.0}", t * 1000.0);
                    // 1 Hz harness heartbeat until minimize (keeps the automated run alive;
                    // the app itself never calls request_repaint / request_repaint_after).
                    let next = next_tick(t).min(PHASE_B_VISIBLE_SECS);
                    ctx.request_repaint_after(Duration::from_secs_f64(
                        (next - t).max(0.02),
                    ));
                } else {
                    ctx.request_repaint_after(Duration::from_millis(20));
                }
            } else if self.phase == Phase::B {
                if t >= PHASE_B_VISIBLE_SECS {
                    let t_ms = t * 1000.0;
                    self.minimize_requested_at = Some(Instant::now());
                    let mut causes: Vec<_> = self.b_repaint_causes.iter().collect();
                    causes.sort_by(|a, b| b.1.cmp(a.1).then(a.0.cmp(b.0)));
                    let cause_summary = causes
                        .iter()
                        .take(8)
                        .map(|(k, v)| format!("{k} x{v}"))
                        .collect::<Vec<_>>()
                        .join(" | ");
                    event!(
                        "MINIMIZE_REQUEST t_ms={:.0} ui_frames_total={} b_stable_ui_frames_2s_7s={} rows_built_min={} rows_built_max={} rows_built_last={}",
                        t_ms,
                        self.ui_frames,
                        self.b_stable_ui_frames,
                        if self.rows_built_min == usize::MAX { 0 } else { self.rows_built_min },
                        self.rows_built_max,
                        self.rows_built_last
                    );
                    event!("B_PHASE_REPAINT_CAUSES [{}]", cause_summary);
                    let (has_pointer, hover_pos) =
                        ctx.input(|i| (i.pointer.has_pointer(), i.pointer.hover_pos()));
                    event!(
                        "POINTER_STATE has_pointer={} hover_pos={:?}",
                        has_pointer,
                        hover_pos
                    );
                    ctx.send_viewport_cmd(ViewportCommand::Minimized(true));
                    self.phase = Phase::MinimizeRequested;
                    ctx.request_repaint_after(Duration::from_millis(60));
                } else {
                    let next = next_tick(t).min(PHASE_B_VISIBLE_SECS);
                    ctx.request_repaint_after(Duration::from_secs_f64(
                        (next - t).max(0.01),
                    ));
                }
            }
        }

        // --- scroll benchmark frame setup ---
        let bench_repaint = self.begin_bench_frame(ui_start, &ctx);

        // --- draw main custom-frame UI ---
        self.rows_built_this_frame = 0;
        draw_app(ui, self);
        let built = self.rows_built_this_frame;
        self.note_rows_built(built);

        if !self.first_frame_logged {
            self.first_frame_logged = true;
            event!(
                "FIRST_FRAME_OK built_rows={} total_rows={} ui_frames={}",
                built,
                TOTAL_ROWS,
                self.ui_frames
            );
        }

        if bench_repaint {
            self.end_bench_frame(ui_start, &ctx);
        }
    }
}

// ---------------------------------------------------------------------------
// Custom frame + title bar + resize grips
// ---------------------------------------------------------------------------

fn draw_app(ui: &mut Ui, app: &mut EguiEvalApp) {
    let panel_frame = Frame::new().fill(BG).inner_margin(0);
    panel_frame.show(ui, |ui| {
        let app_rect = ui.max_rect();
        ui.expand_to_include_rect(app_rect);

        let title_rect = Rect::from_min_max(
            app_rect.min,
            pos2(app_rect.max.x, app_rect.min.y + TITLE_BAR_HEIGHT),
        );
        let body_rect = Rect::from_min_max(pos2(app_rect.min.x, title_rect.max.y), app_rect.max);

        title_bar_ui(ui, title_rect);

        if body_rect.width() > 240.0 && body_rect.height() > 120.0 {
            let body_inner = body_rect.shrink2(vec2(16.0, 14.0));
            let left_w = 356.0_f32.min(body_inner.width() * 0.42).max(300.0);
            let gap = 14.0;
            let left_rect = Rect::from_min_size(body_inner.min, vec2(left_w, body_inner.height()));
            let right_rect = Rect::from_min_max(
                pos2(left_rect.max.x + gap, body_inner.min.y),
                body_inner.max,
            );

            ui.scope_builder(
                UiBuilder::new()
                    .max_rect(left_rect)
                    .layout(Layout::top_down(Align::Min)),
                |ui| form_panel(ui, app),
            );
            ui.scope_builder(
                UiBuilder::new()
                    .max_rect(right_rect)
                    .layout(Layout::top_down(Align::Min)),
                |ui| list_panel(ui, app),
            );
        }

        // Edge resize grips must be registered after the content so they win hit-testing.
        resize_grips(ui, app_rect);
    });

    show_modal_if_open(ui, app);
}

fn title_bar_ui(ui: &mut Ui, title_rect: Rect) {
    let painter = ui.painter();
    painter.rect_filled(title_rect, 0.0, TITLE_BG);
    painter.line_segment(
        [
            pos2(title_rect.min.x, title_rect.max.y - 0.5),
            pos2(title_rect.max.x, title_rect.max.y - 0.5),
        ],
        Stroke::new(1.0, CARD_BORDER),
    );

    // App mark + title
    let mark_rect = Rect::from_center_size(
        pos2(title_rect.min.x + 28.0, title_rect.center().y),
        vec2(26.0, 26.0),
    );
    painter.rect_filled(mark_rect, 7.0, ACCENT);
    painter.text(
        mark_rect.center(),
        Align2::CENTER_CENTER,
        "W",
        FontId::proportional(16.0),
        ACCENT_TEXT,
    );

    let title_pos = pos2(title_rect.min.x + 50.0, title_rect.center().y);
    painter.text(
        title_pos,
        Align2::LEFT_CENTER,
        "WuGesture · egui 评估样例",
        FontId::proportional(14.5),
        TEXT,
    );
    painter.text(
        pos2(title_rect.min.x + 224.0, title_rect.center().y + 0.5),
        Align2::LEFT_CENTER,
        "0.38.1 / wgpu / AccessKit",
        FontId::proportional(11.5),
        MUTED,
    );

    let buttons_w = 46.0 * 3.0;
    let buttons_rect = Rect::from_min_size(
        pos2(title_rect.max.x - 6.0 - buttons_w, title_rect.center().y - 16.0),
        vec2(buttons_w, 32.0),
    );

    // Drag region: everything in the title bar left of the caption buttons, minus the
    // top resize strip. Double click toggles maximize; primary drag starts an OS move.
    let drag_rect = Rect::from_min_max(
        pos2(title_rect.min.x, title_rect.min.y + RESIZE_GRIP),
        pos2(buttons_rect.min.x - 4.0, title_rect.max.y),
    );
    let drag_response = ui.interact(
        drag_rect,
        Id::unique("egui_eval_title_drag_region"),
        Sense::click_and_drag(),
    );
    if drag_response.double_clicked() {
        let is_maximized = ui.input(|i| i.viewport().maximized.unwrap_or(false));
        ui.send_viewport_cmd(ViewportCommand::Maximized(!is_maximized));
    }
    if drag_response.drag_started_by(PointerButton::Primary) {
        ui.send_viewport_cmd(ViewportCommand::StartDrag);
    }

    ui.scope_builder(
        UiBuilder::new()
            .max_rect(buttons_rect)
            .layout(Layout::right_to_left(Align::Center)),
        |ui| {
            ui.spacing_mut().item_spacing.x = 0.0;
            let is_maximized = ui.input(|i| i.viewport().maximized.unwrap_or(false));

            // In right-to-left layout the first added button is the rightmost one.
            if caption_button(ui, CaptionKind::Close, "关闭").clicked() {
                ui.send_viewport_cmd(ViewportCommand::Close);
            }
            let max_kind = if is_maximized {
                CaptionKind::Restore
            } else {
                CaptionKind::Maximize
            };
            let max_label = if is_maximized { "还原" } else { "最大化" };
            if caption_button(ui, max_kind, max_label).clicked() {
                ui.send_viewport_cmd(ViewportCommand::Maximized(!is_maximized));
            }
            if caption_button(ui, CaptionKind::Minimize, "最小化").clicked() {
                ui.send_viewport_cmd(ViewportCommand::Minimized(true));
            }
        },
    );
}

#[derive(Clone, Copy, PartialEq, Eq)]
enum CaptionKind {
    Minimize,
    Maximize,
    Restore,
    Close,
}

fn caption_button(ui: &mut Ui, kind: CaptionKind, label: &str) -> egui::Response {
    let (rect, response) = ui.allocate_exact_size(vec2(46.0, 32.0), Sense::click());
    let hovered = response.hovered();
    let danger_hover = hovered && kind == CaptionKind::Close;
    let bg = if danger_hover {
        DANGER
    } else if hovered {
        Color32::from_rgb(44, 49, 64)
    } else {
        Color32::TRANSPARENT
    };
    let fg = if danger_hover { Color32::WHITE } else { TEXT };

    let painter = ui.painter();
    painter.rect_filled(rect.shrink(1.0), 6.0, bg);
    let c = rect.center();
    let stroke = Stroke::new(1.4, fg);
    let ink = Stroke::new(1.6, fg);
    match kind {
        CaptionKind::Minimize => {
            painter.line_segment([pos2(c.x - 5.0, c.y + 0.5), pos2(c.x + 5.0, c.y + 0.5)], ink);
        }
        CaptionKind::Maximize => {
            let r = Rect::from_center_size(c, vec2(9.5, 9.5));
            painter.rect_stroke(r, 1.0, stroke, StrokeKind::Inside);
        }
        CaptionKind::Restore => {
            let front = Rect::from_center_size(c + vec2(1.5, 1.5), vec2(8.0, 8.0));
            painter.rect_stroke(front, 1.0, stroke, StrokeKind::Inside);
            let back = Rect::from_min_size(c + vec2(-4.8, -4.8), vec2(8.0, 8.0));
            // Only the top/left edges of the back window are visible behind `front`.
            painter.line_segment([back.left_top(), back.left_bottom()], stroke);
            painter.line_segment([back.left_top(), back.right_top()], stroke);
        }
        CaptionKind::Close => {
            painter.line_segment(
                [pos2(c.x - 4.5, c.y - 4.5), pos2(c.x + 4.5, c.y + 4.5)],
                ink,
            );
            painter.line_segment(
                [pos2(c.x + 4.5, c.y - 4.5), pos2(c.x - 4.5, c.y + 4.5)],
                ink,
            );
        }
    }

    response.widget_info(|| WidgetInfo::labeled(egui::Role::Button, ui.is_enabled(), label));
    response.on_hover_text(label)
}

/// Borderless windows have no OS hit-testing for resize. Register 5px edge strips and
/// 10px corner squares that call `ViewportCommand::BeginResize` on primary drag.
fn resize_grips(ui: &mut Ui, rect: Rect) {
    let maximized = ui.input(|i| i.viewport().maximized.unwrap_or(false));
    if maximized || rect.width() < 240.0 || rect.height() < 180.0 {
        return;
    }
    let g = RESIZE_GRIP;
    let c = 10.0_f32.min(rect.width() / 4.0).min(rect.height() / 4.0);

    let edges: [(Rect, ResizeDirection, CursorIcon, &str); 4] = [
        (
            Rect::from_min_max(rect.min, pos2(rect.max.x, rect.min.y + g)),
            ResizeDirection::North,
            CursorIcon::ResizeVertical,
            "edge_n",
        ),
        (
            Rect::from_min_max(pos2(rect.min.x, rect.max.y - g), rect.max),
            ResizeDirection::South,
            CursorIcon::ResizeVertical,
            "edge_s",
        ),
        (
            Rect::from_min_max(rect.min, pos2(rect.min.x + g, rect.max.y)),
            ResizeDirection::West,
            CursorIcon::ResizeHorizontal,
            "edge_w",
        ),
        (
            Rect::from_min_max(pos2(rect.max.x - g, rect.min.y), rect.max),
            ResizeDirection::East,
            CursorIcon::ResizeHorizontal,
            "edge_e",
        ),
    ];
    let corners: [(Rect, ResizeDirection, CursorIcon, &str); 4] = [
        (
            Rect::from_min_size(rect.min, vec2(c, c)),
            ResizeDirection::NorthWest,
            CursorIcon::ResizeNwSe,
            "corner_nw",
        ),
        (
            Rect::from_min_max(pos2(rect.max.x - c, rect.min.y), pos2(rect.max.x, rect.min.y + c)),
            ResizeDirection::NorthEast,
            CursorIcon::ResizeNeSw,
            "corner_ne",
        ),
        (
            Rect::from_min_max(pos2(rect.min.x, rect.max.y - c), pos2(rect.min.x + c, rect.max.y)),
            ResizeDirection::SouthWest,
            CursorIcon::ResizeNeSw,
            "corner_sw",
        ),
        (
            Rect::from_min_max(pos2(rect.max.x - c, rect.max.y - c), rect.max),
            ResizeDirection::SouthEast,
            CursorIcon::ResizeNwSe,
            "corner_se",
        ),
    ];

    for (r, dir, cursor, name) in edges.into_iter().chain(corners.into_iter()) {
        let response = ui
            .interact(r, Id::unique(name), Sense::click_and_drag())
            .on_hover_cursor(cursor);
        if response.drag_started_by(PointerButton::Primary) {
            ui.send_viewport_cmd(ViewportCommand::BeginResize(dir));
        }
    }

    // Subtle non-interactive 1px border so the frameless window reads as a window.
    ui.painter().rect_stroke(
        rect.shrink(0.5),
        0.0,
        Stroke::new(1.0, Color32::from_rgb(50, 55, 70)),
        StrokeKind::Inside,
    );
}

// ---------------------------------------------------------------------------
// Left card: forms (TextEdit / ComboBox / custom switch / slider / buttons)
// ---------------------------------------------------------------------------

fn field_label(ui: &mut Ui, text: &str) {
    ui.label(RichText::new(text).size(12.0).color(MUTED));
    ui.add_space(-2.0);
}

fn form_panel(ui: &mut Ui, app: &mut EguiEvalApp) {
    let card_size = ui.available_size();
    Frame::new()
        .fill(CARD_BG)
        .stroke(Stroke::new(1.0, CARD_BORDER))
        .corner_radius(12)
        .inner_margin(Margin::same(16))
        .show(ui, |ui| {
            ui.set_min_size((card_size - vec2(2.0, 2.0)).max(vec2(0.0, 0.0)));
            ui.set_width(ui.available_width());

            ui.label(RichText::new("规则属性").size(19.0).strong().color(TEXT));
            ui.label(
                RichText::new("表单控件 · 中文系统字体回退 · 输入法")
                    .size(12.0)
                    .color(MUTED),
            );
            ui.add_space(8.0);

            field_label(ui, "规则名称（单行 TextEdit）");
            let name_edit = TextEdit::singleline(&mut app.form.name)
                .hint_text("输入中文规则名称…")
                .desired_width(f32::INFINITY)
                .margin(Margin::symmetric(10, 8));
            ui.add(name_edit);
            ui.add_space(6.0);

            field_label(ui, "备注（多行 TextEdit，可试用系统输入法组词）");
            let note_edit = TextEdit::multiline(&mut app.form.note)
                .hint_text("输入备注…")
                .desired_rows(3)
                .desired_width(f32::INFINITY)
                .margin(Margin::symmetric(10, 8));
            ui.add(note_edit);
            ui.add_space(6.0);

            field_label(ui, "触发手势（ComboBox）");
            ComboBox::from_id_salt("egui_eval_gesture_combo")
                .selected_text(GESTURES[app.form.gesture_idx])
                .width(ui.available_width())
                .show_ui(ui, |ui| {
                    for (idx, gesture) in GESTURES.iter().enumerate() {
                        ui.selectable_value(&mut app.form.gesture_idx, idx, *gesture);
                    }
                });
            ui.add_space(6.0);

            field_label(ui, "动作类型（ComboBox）");
            ComboBox::from_id_salt("egui_eval_action_combo")
                .selected_text(ACTIONS[app.form.action_idx])
                .width(ui.available_width())
                .show_ui(ui, |ui| {
                    for (idx, action) in ACTIONS.iter().enumerate() {
                        ui.selectable_value(&mut app.form.action_idx, idx, *action);
                    }
                });
            ui.add_space(8.0);

            ui.horizontal(|ui| {
                toggle_switch(ui, &mut app.form.enabled, "启用规则");
                ui.add_space(2.0);
                ui.label(RichText::new("启用规则").color(TEXT));
            });
            ui.horizontal(|ui| {
                toggle_switch(ui, &mut app.form.swallow, "阻止事件穿透");
                ui.add_space(2.0);
                ui.label(RichText::new("阻止事件穿透（吞键）").color(TEXT));
            });
            ui.add_space(6.0);

            ui.horizontal(|ui| {
                ui.label(RichText::new("触发阈值").size(12.0).color(MUTED));
                ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                    ui.add(
                        Slider::new(&mut app.form.threshold_px, 8.0..=80.0)
                            .suffix(" px")
                            .fixed_decimals(0),
                    );
                });
            });
            ui.add_space(4.0);

            let summary = format!(
                "预览：{}手势 → {} · 阈值 {:.0} px",
                GESTURES[app.form.gesture_idx],
                ACTIONS[app.form.action_idx],
                app.form.threshold_px
            );
            ui.label(RichText::new(summary).size(12.0).color(MUTED));
            ui.add_space(8.0);

            ui.horizontal(|ui| {
                let save_btn = Button::new(RichText::new("保存规则").color(ACCENT_TEXT).strong())
                    .fill(ACCENT)
                    .corner_radius(8)
                    .min_size(vec2(116.0, 36.0));
                if ui.add(save_btn).clicked() {
                    app.form.saved_once = true;
                }

                let preview_btn = Button::new(RichText::new("打开弹窗").color(TEXT))
                    .fill(Color32::from_rgb(38, 43, 57))
                    .stroke(Stroke::new(1.0, Color32::from_rgb(62, 69, 90)))
                    .corner_radius(8)
                    .min_size(vec2(96.0, 36.0));
                if ui.add(preview_btn).clicked() {
                    app.form.modal_open = true;
                }

                let reset_btn = Button::new(RichText::new("重置").color(MUTED))
                    .frame(false)
                    .min_size(vec2(56.0, 36.0));
                if ui.add(reset_btn).clicked() {
                    app.form.reset();
                }
            });

            if app.form.saved_once {
                ui.add_space(2.0);
                ui.label(
                    RichText::new("已保存（样例仅做界面反馈，不写配置文件）")
                        .size(12.0)
                        .color(SUCCESS),
                );
            }
        });
}

/// Visual toggle switch built from primitives. Uses `WidgetInfo` so AccessKit gets a
/// CheckBox role (custom widgets must expose their own accessible info).
fn toggle_switch(ui: &mut Ui, on: &mut bool, label: &str) -> egui::Response {
    let desired = vec2(42.0, 24.0);
    let (rect, mut response) = ui.allocate_exact_size(desired, Sense::click());
    if response.clicked() {
        *on = !*on;
        response.mark_changed();
    }
    let enabled_visual = if *on { ACCENT } else { Color32::from_rgb(55, 61, 78) };
    let hover_boost = if response.hovered() { 12 } else { 0 };
    let track_fill = if *on {
        Color32::from_rgb(
            enabled_visual.r().saturating_add(hover_boost),
            enabled_visual.g().saturating_add(hover_boost),
            enabled_visual.b().saturating_add(hover_boost),
        )
    } else {
        enabled_visual
    };
    let track = Rect::from_center_size(rect.center(), vec2(40.0, 22.0));
    let painter = ui.painter();
    if response.has_focus() {
        painter.rect_stroke(
            track.expand(2.0),
            13.0,
            Stroke::new(1.0, Color32::from_rgb(180, 195, 255)),
            StrokeKind::Outside,
        );
    }
    painter.rect_filled(track, 11.0, track_fill);
    let knob_x = if *on {
        track.max.x - 11.0
    } else {
        track.min.x + 11.0
    };
    painter.circle_filled(pos2(knob_x, track.center().y), 8.0, Color32::from_rgb(245, 247, 252));

    response.widget_info(|| {
        WidgetInfo::selected(egui::Role::CheckBox, ui.is_enabled(), *on, label)
    });
    response
}

// ---------------------------------------------------------------------------
// Right card: 1000-row virtualized table (egui_extras::TableBody::rows)
// ---------------------------------------------------------------------------

fn list_panel(ui: &mut Ui, app: &mut EguiEvalApp) {
    let card_size = ui.available_size();
    Frame::new()
        .fill(CARD_BG)
        .stroke(Stroke::new(1.0, CARD_BORDER))
        .corner_radius(12)
        .inner_margin(Margin::same(16))
        .show(ui, |ui| {
            ui.set_min_size((card_size - vec2(2.0, 2.0)).max(vec2(0.0, 0.0)));
            ui.set_width(ui.available_width());

            ui.horizontal(|ui| {
                ui.label(RichText::new("规则列表").size(19.0).strong().color(TEXT));
                ui.add_space(2.0);
                ui.label(
                    RichText::new(format!("{TOTAL_ROWS} 行 · 虚拟化"))
                        .size(12.0)
                        .color(MUTED),
                );
                ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                    ui.label(
                        RichText::new(format!("本帧仅构建 {} 行", app.rows_built_last))
                            .size(12.0)
                            .color(SUCCESS),
                    );
                });
            });
            ui.label(
                RichText::new("egui_extras::TableBody::rows 只对可见区间构建控件；不可见行只保留虚拟高度")
                    .size(12.0)
                    .color(MUTED),
            );
            ui.add_space(8.0);

            let scroll_to = if app.mode == RunMode::ScrollBench && app.bench_started && !app.bench_done {
                Some(app.bench_target_row)
            } else {
                None
            };
            let rules = &app.rows;
            let built = &mut app.rows_built_this_frame;
            let max_scroll_h = (ui.available_height() - 2.0).max(100.0);

            let mut builder = TableBuilder::new(ui)
                .id_salt("egui_eval_rules_table")
                .striped(true)
                .resizable(false)
                .cell_layout(Layout::left_to_right(Align::Center))
                .scroll_bar_visibility(ScrollBarVisibility::AlwaysVisible)
                .min_scrolled_height(100.0)
                .max_scroll_height(max_scroll_h)
                .animate_scrolling(false)
                .column(Column::exact(42.0))
                .column(Column::remainder().at_least(168.0))
                .column(Column::exact(74.0))
                .column(Column::exact(104.0))
                .column(Column::exact(58.0))
                .column(Column::exact(52.0));

            if let Some(row) = scroll_to {
                builder = builder.scroll_to_row(row, None);
            }

            builder
                .header(28.0, |mut header| {
                    for title in ["#", "规则名称", "触发手势", "动作", "状态", "作用域"] {
                        header.col(|ui| {
                            ui.label(RichText::new(title).size(12.0).color(MUTED).strong());
                        });
                    }
                })
                .body(|body| {
                    body.rows(25.0, TOTAL_ROWS, |mut row| {
                        *built += 1;
                        let idx = row.index();
                        let rule = &rules[idx];
                        row.col(|ui| {
                            ui.label(
                                RichText::new(format!("{:04}", rule.id))
                                    .monospace()
                                    .size(12.0)
                                    .color(DIM),
                            );
                        });
                        row.col(|ui| {
                            ui.label(RichText::new(&rule.name).size(13.0).color(TEXT));
                        });
                        row.col(|ui| {
                            ui.label(RichText::new(rule.gesture).size(13.0).color(MUTED));
                        });
                        row.col(|ui| {
                            ui.label(RichText::new(rule.action).size(13.0).color(TEXT));
                        });
                        row.col(|ui| {
                            let (dot_rect, _) =
                                ui.allocate_exact_size(vec2(8.0, 8.0), Sense::hover());
                            ui.painter().circle_filled(
                                dot_rect.center(),
                                3.2,
                                if rule.enabled { SUCCESS } else { DIM },
                            );
                            ui.label(
                                RichText::new(if rule.enabled { "启用" } else { "停用" })
                                    .size(12.0)
                                    .color(if rule.enabled { SUCCESS } else { DIM }),
                            );
                        });
                        row.col(|ui| {
                            ui.label(RichText::new(rule.scope).size(12.0).color(MUTED));
                        });
                    });
                });
        });
}

// ---------------------------------------------------------------------------
// Modal dialog
// ---------------------------------------------------------------------------

fn show_modal_if_open(ui: &mut Ui, app: &mut EguiEvalApp) {
    if !app.form.modal_open {
        return;
    }
    let ctx = ui.ctx().clone();
    let mut close_clicked = false;
    let gesture = GESTURES[app.form.gesture_idx];
    let action = ACTIONS[app.form.action_idx];
    let summary = format!("{gesture}手势 → {action}");

    let modal_response = Modal::new(Id::unique("egui_eval_rule_preview_modal"))
        .backdrop_color(Color32::from_black_alpha(150))
        .show(&ctx, |ui| {
            ui.set_width(390.0);
            ui.label(RichText::new("规则预览").size(19.0).strong().color(TEXT));
            ui.add_space(2.0);
            ui.label(
                RichText::new("egui::Modal 提供遮罩、焦点限制与 Esc / 点击遮罩关闭。")
                    .size(12.0)
                    .color(MUTED),
            );
            ui.add_space(10.0);

            Frame::new()
                .fill(INPUT_BG)
                .stroke(Stroke::new(1.0, CARD_BORDER))
                .corner_radius(10)
                .inner_margin(Margin::same(14))
                .show(ui, |ui| {
                    ui.set_width(ui.available_width());
                    modal_kv(ui, "规则名称", &app.form.name);
                    modal_kv(ui, "执行动作", &summary);
                    modal_kv(
                        ui,
                        "触发阈值",
                        &format!("{:.0} px", app.form.threshold_px),
                    );
                    modal_kv(
                        ui,
                        "开关状态",
                        match (app.form.enabled, app.form.swallow) {
                            (true, true) => "已启用 · 阻止事件穿透",
                            (true, false) => "已启用 · 允许事件穿透",
                            (false, _) => "已停用",
                        },
                    );
                });
            ui.add_space(12.0);

            ui.horizontal(|ui| {
                ui.label(
                    RichText::new(format!("列表共 {TOTAL_ROWS} 行，主界面会保留在遮罩后方"))
                        .size(12.0)
                        .color(MUTED),
                );
                ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                    let close_btn = Button::new(RichText::new("关闭").color(ACCENT_TEXT).strong())
                        .fill(ACCENT)
                        .corner_radius(8)
                        .min_size(vec2(84.0, 34.0));
                    if ui.add(close_btn).clicked() {
                        close_clicked = true;
                    }
                });
            });
        });

    if modal_response.should_close() || close_clicked {
        app.form.modal_open = false;
    }
}

fn modal_kv(ui: &mut Ui, key: &str, value: &str) {
    ui.horizontal(|ui| {
        ui.add_sized(
            [76.0, 20.0],
            Label::new(RichText::new(key).size(12.0).color(MUTED)),
        );
        ui.label(RichText::new(value).size(13.0).color(TEXT));
    });
}

// ---------------------------------------------------------------------------
// main
// ---------------------------------------------------------------------------

fn main() -> eframe::Result {
    let args: Vec<String> = std::env::args().skip(1).collect();
    if args.iter().any(|a| a == "--help" || a == "-h") {
        println!(
            "egui-eval - WuGesture egui 0.38 capability and footprint evaluation\n\
             \n\
             USAGE:\n\
             \x20 egui-eval                 interactive sample window\n\
             \x20 egui-eval --self-test     automated STATE_B -> minimize -> STATE_A run, auto exits\n\
             \x20 egui-eval --scroll-bench  automated virtualized list scroll benchmark, auto exits\n"
        );
        return Ok(());
    }

    let mode = if args.iter().any(|a| a == "--self-test") {
        RunMode::SelfTest
    } else if args.iter().any(|a| a == "--scroll-bench") {
        RunMode::ScrollBench
    } else {
        RunMode::Interactive
    };

    // Watchdog: never leave a sample process behind, even if the event loop wedges.
    if mode != RunMode::Interactive {
        let timeout_secs = if mode == RunMode::SelfTest { 75 } else { 50 };
        std::thread::spawn(move || {
            std::thread::sleep(Duration::from_secs(timeout_secs));
            emit_line(&format!(
                "WATCHDOG_TIMEOUT timeout_secs={timeout_secs} mode={mode:?}"
            ));
            std::process::exit(99);
        });
    }

    let viewport = egui::ViewportBuilder::default()
        .with_title("WuGesture · egui 评估样例")
        .with_decorations(false)
        .with_resizable(true)
        .with_inner_size([1220.0, 790.0])
        .with_min_inner_size([1000.0, 680.0]);

    let options = eframe::NativeOptions {
        viewport,
        // eframe 0.38 defaults to `centered: false`; centre explicitly so the sample window
        // never covers the top-left corner where automated runs park the mouse pointer.
        centered: true,
        ..Default::default()
    };

    if mode != RunMode::Interactive {
        // Keep hover-driven repaints (tooltips, floating scroll-bar highlight) out of the
        // automated measurement: park the pointer in the top-left screen corner.
        let _ = win_diag::park_cursor();
    }

    eframe::run_native(
        "WuGesture · egui 评估样例",
        options,
        Box::new(move |cc| Ok(Box::new(EguiEvalApp::new(cc, mode)))),
    )
}
