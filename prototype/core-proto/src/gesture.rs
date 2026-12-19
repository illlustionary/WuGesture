//! Simplified 8-direction gesture recognizer with displacement hysteresis.
//!
//! Model:
//! * Recognition starts once the pointer moves `start_px` away from the press point.
//! * Screen coordinates: +x = right, +y = down.  Eight 45-degree sectors:
//!   R [-22.5,22.5), DR [22.5,67.5), D [67.5,112.5), DL [112.5,157.5),
//!   L [157.5,180) / [-180,-157.5), UL [-157.5,-112.5), U [-112.5,-67.5), UR [-67.5,-22.5).
//! * Once a direction is active, every micro-step that points in the same sector
//!   advances the anchor to the latest point, so a turn is measured from the actual
//!   corner instead of carrying up to `turn_px` of leftover motion from the previous
//!   direction.  A micro-step pointing elsewhere freezes the anchor; once the chord
//!   from that anchor reaches `turn_px`, its quantized sector is compared with the
//!   active direction: same => merge, different => commit and start a new segment.
//! * `finish` commits the current direction.

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Dir {
    R,
    DR,
    D,
    DL,
    L,
    UL,
    U,
    UR,
}

impl Dir {
    pub fn code(self) -> &'static str {
        match self {
            Dir::R => "R",
            Dir::DR => "DR",
            Dir::D => "D",
            Dir::DL => "DL",
            Dir::L => "L",
            Dir::UL => "UL",
            Dir::U => "U",
            Dir::UR => "UR",
        }
    }

}

pub fn format_dirs(dirs: &[Dir]) -> String {
    if dirs.is_empty() {
        return "(none)".into();
    }
    dirs.iter()
        .map(|d| d.code())
        .collect::<Vec<_>>()
        .join(" -> ")
}

/// Quantize a displacement (screen coordinates, +y down) into one of 8 sectors.
pub fn quantize(dx: f64, dy: f64) -> Dir {
    // atan2 in (-pi, pi]; sector = round(angle / 45deg).
    let deg = dy.atan2(dx).to_degrees(); // (-180, 180]
    let sector = (deg / 45.0).round() as i32; // -4..=4
    match sector {
        0 => Dir::R,
        1 => Dir::DR,
        2 => Dir::D,
        3 => Dir::DL,
        4 | -4 => Dir::L,
        -3 => Dir::UL,
        -2 => Dir::U,
        -1 => Dir::UR,
        _ => unreachable!(),
    }
}

#[derive(Clone, Debug)]
pub struct GestureTracker {
    start_px: f64,
    turn_px: f64,
    start: (f64, f64),
    anchor: (f64, f64),
    prev: (f64, f64),
    started: bool,
    current: Option<Dir>,
    committed: Vec<Dir>,
}

impl GestureTracker {
    pub fn new(start_px: f64, turn_px: f64) -> Self {
        Self {
            start_px,
            turn_px,
            start: (0.0, 0.0),
            anchor: (0.0, 0.0),
            prev: (0.0, 0.0),
            started: false,
            current: None,
            committed: Vec::with_capacity(16),
        }
    }

    pub fn start(&mut self, x: f64, y: f64) {
        self.start = (x, y);
        self.anchor = (x, y);
        self.prev = (x, y);
        self.started = false;
        self.current = None;
        self.committed.clear();
    }

    pub fn feed(&mut self, x: f64, y: f64) {
        let (sx, sy) = self.start;
        if !self.started {
            if (x - sx).hypot(y - sy) < self.start_px {
                self.prev = (x, y);
                return;
            }
            // Begin recognition. The first direction is only committed once the
            // pointer has travelled turn_px from the press point.
            self.started = true;
        }

        let mdx = x - self.prev.0;
        let mdy = y - self.prev.1;
        self.prev = (x, y);

        match self.current {
            None => {
                let dx = x - self.anchor.0;
                let dy = y - self.anchor.1;
                if dx.hypot(dy) < self.turn_px {
                    return;
                }
                self.current = Some(quantize(dx, dy));
                self.anchor = (x, y);
            }
            Some(cur) => {
                // Advance the anchor while the latest micro-step still points along
                // the active direction.  This keeps the anchor at the true corner.
                if (mdx != 0.0 || mdy != 0.0) && quantize(mdx, mdy) == cur {
                    self.anchor = (x, y);
                    return;
                }
                // Micro-step deviates: anchor is frozen at the corner; accumulate the
                // chord of new-direction motion before deciding whether this is a turn.
                let dx = x - self.anchor.0;
                let dy = y - self.anchor.1;
                if dx.hypot(dy) < self.turn_px {
                    return;
                }
                let d = quantize(dx, dy);
                if d == cur {
                    // Still reads as the active direction (e.g. a one-event wobble).
                    self.anchor = (x, y);
                } else {
                    self.committed.push(cur);
                    self.current = Some(d);
                    self.anchor = (x, y);
                }
            }
        }
    }

    pub fn finish(&mut self) -> Vec<Dir> {
        let mut out = std::mem::take(&mut self.committed);
        if let Some(cur) = self.current.take() {
            if out.last() != Some(&cur) {
                out.push(cur);
            }
        }
        out
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn run_path(start: (f64, f64), steps: &[(f64, f64)], start_px: f64, turn_px: f64) -> Vec<Dir> {
        let mut t = GestureTracker::new(start_px, turn_px);
        t.start(start.0, start.1);
        let mut x = start.0;
        let mut y = start.1;
        for &(dx, dy) in steps {
            x += dx;
            y += dy;
            t.feed(x, y);
        }
        t.finish()
    }

    #[test]
    fn quantize_sectors() {
        assert_eq!(quantize(10.0, 0.0), Dir::R);
        assert_eq!(quantize(0.0, 10.0), Dir::D);
        assert_eq!(quantize(-10.0, 0.0), Dir::L);
        assert_eq!(quantize(0.0, -10.0), Dir::U);
        assert_eq!(quantize(10.0, 10.0), Dir::DR);
        assert_eq!(quantize(-10.0, 10.0), Dir::DL);
        assert_eq!(quantize(-10.0, -10.0), Dir::UL);
        assert_eq!(quantize(10.0, -10.0), Dir::UR);
    }

    #[test]
    fn right_down_upleft() {
        let mut steps = Vec::new();
        for _ in 0..100 {
            steps.push((2.0, 0.0));
        }
        for _ in 0..100 {
            steps.push((0.0, 2.0));
        }
        for _ in 0..100 {
            steps.push((-2.0, -2.0));
        }
        assert_eq!(
            run_path((680.0, 360.0), &steps, 12.0, 28.0),
            vec![Dir::R, Dir::D, Dir::UL]
        );
    }

    #[test]
    fn same_direction_merges_and_reversal_splits() {
        let mut steps = Vec::new();
        for _ in 0..120 {
            steps.push((2.0, 1.0)); // DR-ish? angle 26.6 => DR
        }
        for _ in 0..120 {
            steps.push((-2.0, -2.0)); // UL after reversal
        }
        assert_eq!(
            run_path((500.0, 300.0), &steps, 12.0, 28.0),
            vec![Dir::DR, Dir::UL]
        );
    }

    #[test]
    fn odd_length_right_then_down_is_not_diagonal() {
        // 194 px right (not a multiple of turn_px) then 200 px down: the first turn
        // must still read as D, not DR.
        let mut steps = Vec::new();
        for _ in 0..97 {
            steps.push((2.0, 0.0));
        }
        for _ in 0..100 {
            steps.push((0.0, 2.0));
        }
        assert_eq!(
            run_path((100.0, 100.0), &steps, 12.0, 28.0),
            vec![Dir::R, Dir::D]
        );
    }

    #[test]
    fn diagonal_after_cardinal_is_recognized() {
        let mut steps = Vec::new();
        for _ in 0..100 {
            steps.push((2.0, 0.0));
        }
        for _ in 0..100 {
            steps.push((2.0, 2.0));
        }
        assert_eq!(
            run_path((100.0, 100.0), &steps, 12.0, 28.0),
            vec![Dir::R, Dir::DR]
        );
    }

    #[test]
    fn jitter_below_start_and_turn_threshold_is_ignored() {
        let mut t = GestureTracker::new(12.0, 28.0);
        t.start(100.0, 100.0);
        t.feed(108.0, 100.0); // below start
        t.feed(120.0, 100.0); // starts, but only 20px from anchor
        t.feed(103.0, 128.0); // delta (3,28) => 84deg, D
        let out = t.finish();
        assert_eq!(out, vec![Dir::D]);
    }
}
