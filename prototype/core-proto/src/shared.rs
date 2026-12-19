//! Process-wide state shared by the hook thread, UI thread and self-test thread.
//!
//! The low-level hook callback only touches lock-free fields: the SPSC event ring,
//! a few atomics and `PostMessageW`.  The UI thread is the single consumer of the
//! ring and the only owner of the overlay/GDI state.

use std::cell::UnsafeCell;
use std::mem::MaybeUninit;
use std::sync::atomic::{
    AtomicBool, AtomicI32, AtomicI64, AtomicIsize, AtomicU32, AtomicU64, AtomicUsize, Ordering,
};
use std::sync::{Mutex, OnceLock};

use windows::Win32::System::Performance::{QueryPerformanceCounter, QueryPerformanceFrequency};

use crate::config::{Button, Config};
use crate::gesture::Dir;

/// Extra info tag carried by every synthetic event injected by --self-test.
/// The hook uses it both to pair latency samples and to suppress those events
/// from reaching applications underneath the overlay.
pub const MAGIC: usize = 0x5747_0001;

pub const RING_CAP: usize = 8192;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum HookEventKind {
    Down,
    Move,
    Up,
}

#[derive(Clone, Copy, Debug)]
pub struct HookEvent {
    pub kind: HookEventKind,
    pub x: i32,
    pub y: i32,
}

/// Single-producer (hook thread) / single-consumer (UI thread) bounded ring.
pub struct SpscRing<T: Copy, const N: usize> {
    buf: UnsafeCell<[MaybeUninit<T>; N]>,
    head: AtomicUsize,
    tail: AtomicUsize,
}

// Safety: T is Copy + Send (plain data); only one producer and one consumer exist;
// the slot at `tail` is published to the consumer by the Release store of `head`
// and the slot is only reused after the consumer's Release store of `tail`.
unsafe impl<T: Copy + Send, const N: usize> Sync for SpscRing<T, N> {}

impl<T: Copy, const N: usize> SpscRing<T, N> {
    pub const fn new() -> Self {
        Self {
            buf: UnsafeCell::new([const { MaybeUninit::uninit() }; N]),
            head: AtomicUsize::new(0),
            tail: AtomicUsize::new(0),
        }
    }

    /// Producer-only push. Returns false when full.
    pub fn push(&self, value: T) -> bool {
        let head = self.head.load(Ordering::Relaxed);
        let tail = self.tail.load(Ordering::Acquire);
        if head.wrapping_sub(tail) >= N {
            return false;
        }
        unsafe {
            (*self.buf.get())[head % N].write(value);
        }
        self.head.store(head.wrapping_add(1), Ordering::Release);
        true
    }

    /// Consumer-only pop.
    pub fn pop(&self) -> Option<T> {
        let tail = self.tail.load(Ordering::Relaxed);
        let head = self.head.load(Ordering::Acquire);
        if tail == head {
            return None;
        }
        let value = unsafe { (*self.buf.get())[tail % N].assume_init() };
        self.tail.store(tail.wrapping_add(1), Ordering::Release);
        Some(value)
    }
}

pub struct Shared {
    /// 1 = right, 2 = left, 3 = middle; immutable after hook installation.
    pub button_code: u8,
    pub ring: SpscRing<HookEvent, RING_CAP>,
    pub ui_hwnd: AtomicIsize,
    pub qpc_freq: i64,
    /// Successful UpdateLayeredWindow frames.  Incremented only by the UI thread.
    pub frames: AtomicU64,
    /// QPC ticks spent producing successful frames (rasterize + UpdateLayeredWindow).
    pub draw_ticks_total: AtomicU64,
    /// Sum of QPC tick gaps between consecutive successful frames, and gap count.
    pub frame_gap_ticks_total: AtomicU64,
    pub frame_gap_count: AtomicU64,
    pub last_frame_tick: AtomicI64,
    pub overlay_visible: AtomicBool,
    pub timer_active: AtomicBool,
    pub tracking: AtomicBool,
    /// One entry per completed gesture; appended by the UI thread.
    pub gestures: Mutex<Vec<Vec<Dir>>>,
    /// Number of MAGIC events processed by the hook callback.
    pub synth_event_count: AtomicU64,
    /// Number of MAGIC moves processed while a latency sample was armed.
    pub synth_move_done: AtomicU64,
    /// Sender-armed QPC ticks immediately before SendInput (0 = disarmed).
    pub expected_t0: AtomicI64,
    /// Hook callback entry ticks minus expected_t0.
    pub last_latency_ticks: AtomicI64,
    /// Hook callback body duration in QPC ticks.
    pub last_cb_ticks: AtomicI64,
    pub ring_dropped: AtomicU64,
    pub post_failures: AtomicU64,
    pub draw_errors: AtomicU32,
    pub fg_checks_ok: AtomicU32,
    pub fg_checks_total: AtomicU32,
    pub style_checks_ok: AtomicU32,
    pub style_checks_total: AtomicU32,
    pub visible_seen: AtomicBool,
    pub timed_out: AtomicBool,
    pub stop: AtomicBool,
    pub exit_code: AtomicI32,
}

impl Shared {
    fn new(cfg: &Config) -> Self {
        let mut freq: i64 = 0;
        unsafe {
            let _ = QueryPerformanceFrequency(&mut freq);
        }
        if freq <= 0 {
            freq = 1;
        }
        Self {
            button_code: match cfg.button {
                Button::Right => 1,
                Button::Left => 2,
                Button::Middle => 3,
            },
            ring: SpscRing::new(),
            ui_hwnd: AtomicIsize::new(0),
            qpc_freq: freq,
            frames: AtomicU64::new(0),
            draw_ticks_total: AtomicU64::new(0),
            frame_gap_ticks_total: AtomicU64::new(0),
            frame_gap_count: AtomicU64::new(0),
            last_frame_tick: AtomicI64::new(0),
            overlay_visible: AtomicBool::new(false),
            timer_active: AtomicBool::new(false),
            tracking: AtomicBool::new(false),
            gestures: Mutex::new(Vec::new()),
            synth_event_count: AtomicU64::new(0),
            synth_move_done: AtomicU64::new(0),
            expected_t0: AtomicI64::new(0),
            last_latency_ticks: AtomicI64::new(0),
            last_cb_ticks: AtomicI64::new(0),
            ring_dropped: AtomicU64::new(0),
            post_failures: AtomicU64::new(0),
            draw_errors: AtomicU32::new(0),
            fg_checks_ok: AtomicU32::new(0),
            fg_checks_total: AtomicU32::new(0),
            style_checks_ok: AtomicU32::new(0),
            style_checks_total: AtomicU32::new(0),
            visible_seen: AtomicBool::new(false),
            timed_out: AtomicBool::new(false),
            stop: AtomicBool::new(false),
            exit_code: AtomicI32::new(0),
        }
    }

    pub fn ticks_to_us(&self, ticks: i64) -> f64 {
        ticks as f64 * 1_000_000.0 / self.qpc_freq as f64
    }

    pub fn ticks_to_ms(&self, ticks: i64) -> f64 {
        ticks as f64 * 1_000.0 / self.qpc_freq as f64
    }
}

static SHARED: OnceLock<Shared> = OnceLock::new();

pub fn init_shared(cfg: &Config) -> &'static Shared {
    SHARED.get_or_init(|| Shared::new(cfg))
}

pub fn shared() -> &'static Shared {
    SHARED.get().expect("shared state not initialized")
}

pub fn qpc_now() -> i64 {
    let mut v: i64 = 0;
    unsafe {
        let _ = QueryPerformanceCounter(&mut v);
    }
    v
}
