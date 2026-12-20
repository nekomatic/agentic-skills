// Minimal original sketch: distinct nominal wrappers for 8-bit floating
// formats so bit-layout mix-ups fail at compile time, plus a replay-safe
// integer decision boundary for durable workflows.

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
#[repr(transparent)]
pub struct F8E4M3Fn(u8); // OCP/NVIDIA: bias 7, max 448, no Inf, NaN = 0x7F/0xFF

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
#[repr(transparent)]
pub struct F8E4M3Fnuz(u8); // AMD MI300: bias 8, max 240, unsigned zero, NaN = 0x80

#[derive(Clone, Copy, Debug, Eq, PartialEq)]
#[repr(transparent)]
pub struct F8E5M2(u8); // IEEE-like exponent with Inf/NaN

impl F8E4M3Fn {
    pub const fn from_bits(bits: u8) -> Self { Self(bits) }
    pub const fn to_bits(self) -> u8 { self.0 }
    pub const fn is_nan(self) -> bool { (self.0 & 0x7F) == 0x7F }
}

impl F8E4M3Fnuz {
    pub const fn from_bits(bits: u8) -> Self { Self(bits) }
    pub const fn to_bits(self) -> u8 { self.0 }
    pub const fn is_nan(self) -> bool { self.0 == 0x80 }
}

// Explicit conversion names rounding/saturation policy instead of implicit cast.
pub fn convert_e4m3fn_to_fnuz_satfinite(v: F8E4M3Fn) -> F8E4M3Fnuz {
    if v.is_nan() {
        return F8E4M3Fnuz::from_bits(0x80);
    }
    let sign = (v.to_bits() & 0x80) != 0;
    let mag = v.to_bits() & 0x7F;
    if mag == 0 {
        return F8E4M3Fnuz::from_bits(0x00); // Collapse -0.0 into unsigned zero
    }
    // Decode -> f32 -> clamp +/-240 -> encode with satfinite and bias 8.
    let exp = ((mag >> 3) & 0x0F) as i32;
    let mant = (mag & 0x07) as f32;
    let val = if exp == 0 {
        mant * 2.0_f32.powi(-9)
    } else {
        (1.0 + mant / 8.0) * 2.0_f32.powi(exp - 7)
    };
    let clamped = val.min(240.0);
    let _ = (sign, clamped);
    F8E4M3Fnuz::from_bits(0x00) // Replace with target round-to-nearest-even encoder
}

// Replay-safe durable workflow decision: compare fixed-point integers.
#[derive(Clone, Copy, Debug, Eq, PartialEq)]
pub struct DecisionRecord {
    pub approved: bool,
    pub score_micros: i64,
}

pub const fn evaluate_replay_safe(score_micros: i64, threshold_micros: i64) -> DecisionRecord {
    DecisionRecord {
        approved: score_micros > threshold_micros,
        score_micros,
    }
}
