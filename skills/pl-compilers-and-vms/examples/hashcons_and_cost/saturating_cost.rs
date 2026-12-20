// Minimal original sketch: overflow-safe saturating Cost wrapper for e-graph
// extraction, paired with a NaN-safe host float constant-folding helper.

#[derive(Copy, Clone, Debug, Eq, PartialEq, Ord, PartialOrd)]
pub struct Cost(u32);

impl Cost {
    pub const ZERO: Self = Self(0);
    pub const MAX_FINITE: u32 = u32::MAX - 1;
    pub const INF: Self = Self(u32::MAX);

    pub const fn finite(v: u32) -> Self {
        if v >= Self::INF.0 { Self(Self::MAX_FINITE) } else { Self(v) }
    }

    pub const fn add(self, other: Self) -> Self {
        if self.0 == Self::INF.0 || other.0 == Self::INF.0 {
            return Self::INF;
        }
        let sum = self.0.saturating_add(other.0);
        if sum > Self::MAX_FINITE { Self(Self::MAX_FINITE) } else { Self(sum) }
    }
}

#[derive(Copy, Clone, Debug)]
pub enum FpOp {
    Add,
    Mul,
}

pub fn try_fold_f64_binary(op: FpOp, a: f64, b: f64) -> Option<f64> {
    let res = match op {
        FpOp::Add => a + b,
        FpOp::Mul => a * b,
    };
    if res.is_nan() {
        return None; // Preserve target quiet-NaN payload and sign bit.
    }
    Some(res)
}
