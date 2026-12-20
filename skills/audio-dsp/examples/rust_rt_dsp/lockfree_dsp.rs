// Minimal clean-room Rust real-time DSP skeleton:
// - Lock-free AtomicU32 float parameter target
// - Oversampling-aware one-pole smoother
// - SoA 4-voice state pack
// - Cytomic-style TPT one-pole state-variable filter (zero allocation)

use core::f32::consts::PI;
use core::sync::atomic::{AtomicU32, Ordering};

pub struct AtomicF32(AtomicU32);

impl AtomicF32 {
    pub const fn new(val: f32) -> Self {
        Self(AtomicU32::new(val.to_bits()))
    }

    pub fn store(&self, val: f32) {
        self.0.store(val.to_bits(), Ordering::Relaxed);
    }

    pub fn load(&self) -> f32 {
        f32::from_bits(self.0.load(Ordering::Relaxed))
    }
}

#[repr(C, align(16))]
#[derive(Clone, Copy, Default)]
pub struct VoicePack4 {
    pub state: [f32; 4],
    pub target: [f32; 4],
}

impl VoicePack4 {
    #[inline]
    pub fn step(&mut self, coeff: f32) {
        for v in 0..4 {
            self.state[v] += coeff * (self.target[v] - self.state[v]);
        }
    }
}

#[derive(Clone, Copy, Default)]
pub struct TptOnePole {
    ic1eq: f32,
    g: f32,
}

impl TptOnePole {
    pub fn set_cutoff(&mut self, cutoff_hz: f32, sample_rate: f32, oversample: f32) {
        let eff_sr = (sample_rate * oversample).max(1.0);
        let fc = cutoff_hz.clamp(1.0, 0.45 * eff_sr);
        let wd = (PI * fc / eff_sr).tan();
        self.g = wd / (1.0 + wd);
    }

    #[inline]
    pub fn process_lp(&mut self, x: f32) -> f32 {
        let v = (x - self.ic1eq) * self.g;
        let lp = v + self.ic1eq;
        self.ic1eq = lp + v;
        lp
    }
}

pub fn process_block_zero_alloc(
    buffer: &mut [f32],
    cutoff_param: &AtomicF32,
    sample_rate: f32,
    oversample: f32,
    filter: &mut TptOnePole,
) {
    filter.set_cutoff(cutoff_param.load(), sample_rate, oversample);
    for sample in buffer.iter_mut() {
        *sample = filter.process_lp(*sample);
    }
}
