//! CLI configuration for the core prototype.

use std::env;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Button {
    Right,
    Left,
    Middle,
}

impl Button {
    pub fn parse(s: &str) -> Result<Self, String> {
        match s.to_ascii_lowercase().as_str() {
            "right" | "r" => Ok(Button::Right),
            "left" | "l" => Ok(Button::Left),
            "middle" | "m" => Ok(Button::Middle),
            other => Err(format!(
                "invalid --button '{other}' (expected right|left|middle)"
            )),
        }
    }

    pub fn name(self) -> &'static str {
        match self {
            Button::Right => "right",
            Button::Left => "left",
            Button::Middle => "middle",
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Mode {
    /// Manual right/left/middle-button drag with overlay; exits after `seconds`.
    Interactive,
    /// Automated verification run (synthetic input + latency + memory holds).
    SelfTest,
}

#[derive(Clone, Copy, Debug)]
pub struct Config {
    pub mode: Mode,
    pub button: Button,
    pub start_px: f64,
    pub turn_px: f64,
    /// Dwell time for each memory state (STATE_A / STATE_B) in --self-test.
    pub hold_ms: u64,
    /// Idle observation window in --self-test.
    pub idle_ms: u64,
    /// Auto-exit duration for interactive mode.
    pub seconds: u64,
}

impl Default for Config {
    fn default() -> Self {
        Self {
            mode: Mode::Interactive,
            button: Button::Right,
            start_px: 12.0,
            turn_px: 28.0,
            hold_ms: 8000,
            idle_ms: 2000,
            seconds: 55,
        }
    }
}

pub const WATCHDOG_MS: u64 = 75_000;
pub const FRAME_INTERVAL_MS: u32 = 16;
pub const FADE_MS: f64 = 240.0;

pub fn usage() -> &'static str {
    "wu-gesture-core-proto [options]\n\
     \n\
     Modes:\n\
       --self-test             run the automated verification (synthetic drags, latency,\n\
                               STATE_A/STATE_B holds, frame counts) and exit 0 on success\n\
       (default)               interactive overlay; auto-exits after --seconds\n\
     \n\
     Options:\n\
       --button right|left|middle   button that starts a gesture (default: right)\n\
       --start-px N                 start displacement threshold in px (default: 12)\n\
       --turn-px N                  direction-change displacement threshold in px (default: 28)\n\
       --hold-ms N                  STATE_A / STATE_B dwell in --self-test (default: 8000, max 20000)\n\
       --idle-ms N                  idle frame-count window in --self-test (default: 2000)\n\
       --seconds N                  interactive run time in seconds (default: 55, 5..=70)\n\
       --help                       show this help\n\
     \n\
     Directions: R=right, DR=down-right, D=down, DL=down-left, L=left, UL=up-left, U=up, UR=up-right.\n\
     The prototype never edits registry/settings; --self-test moves the cursor and restores it on exit.\n"
}

pub fn parse_args() -> Result<Option<Config>, String> {
    let mut cfg = Config::default();
    let args: Vec<String> = env::args().skip(1).collect();
    let mut i = 0;
    let next = |i: &mut usize, flag: &str| -> Result<String, String> {
        *i += 1;
        args.get(*i)
            .cloned()
            .ok_or_else(|| format!("missing value for {flag}"))
    };
    while i < args.len() {
        match args[i].as_str() {
            "--self-test" => cfg.mode = Mode::SelfTest,
            "--button" => {
                let v = next(&mut i, "--button")?;
                cfg.button = Button::parse(&v)?;
            }
            "--start-px" => {
                let v = next(&mut i, "--start-px")?;
                cfg.start_px = v
                    .parse::<f64>()
                    .map_err(|_| format!("invalid --start-px '{v}'"))?;
                if !(2.0..=80.0).contains(&cfg.start_px) {
                    return Err("--start-px must be within 2..=80".into());
                }
            }
            "--turn-px" => {
                let v = next(&mut i, "--turn-px")?;
                cfg.turn_px = v
                    .parse::<f64>()
                    .map_err(|_| format!("invalid --turn-px '{v}'"))?;
                if !(8.0..=160.0).contains(&cfg.turn_px) {
                    return Err("--turn-px must be within 8..=160".into());
                }
            }
            "--hold-ms" => {
                let v = next(&mut i, "--hold-ms")?;
                cfg.hold_ms = v
                    .parse::<u64>()
                    .map_err(|_| format!("invalid --hold-ms '{v}'"))?;
                if cfg.hold_ms > 20_000 {
                    return Err("--hold-ms must be <= 20000 (watchdog budget)".into());
                }
            }
            "--idle-ms" => {
                let v = next(&mut i, "--idle-ms")?;
                cfg.idle_ms = v
                    .parse::<u64>()
                    .map_err(|_| format!("invalid --idle-ms '{v}'"))?;
                if cfg.idle_ms > 15_000 {
                    return Err("--idle-ms must be <= 15000 (watchdog budget)".into());
                }
            }
            "--seconds" => {
                let v = next(&mut i, "--seconds")?;
                cfg.seconds = v
                    .parse::<u64>()
                    .map_err(|_| format!("invalid --seconds '{v}'"))?;
                if !(5..=70).contains(&cfg.seconds) {
                    return Err("--seconds must be within 5..=70 (watchdog budget)".into());
                }
            }
            "--help" | "-h" => {
                print!("{}", usage());
                return Ok(None);
            }
            other => return Err(format!("unknown argument '{other}' (try --help)")),
        }
        i += 1;
    }
    if cfg.turn_px < cfg.start_px + 8.0 {
        return Err("--turn-px must be at least --start-px + 8".into());
    }
    Ok(Some(cfg))
}
