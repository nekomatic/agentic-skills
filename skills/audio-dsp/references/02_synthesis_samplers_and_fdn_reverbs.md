# 02. Synthesis, Samplers & Algorithmic Reverbs (FDN)

## Contents

- [1. Oscillators & Synthesis Engines](#1-oscillators--synthesis-engines)
- [2. Disk-Streaming Samplers](#2-disk-streaming-samplers)
- [3. Algorithmic Reverb (FDN)](#3-algorithmic-reverb-fdn)

## 1. Oscillators & Synthesis Engines

- **PolyBLEP / MinBLEP**: Applies polynomial or minimum-phase band-limited
  step corrections at phase discontinuities (sawtooth, square, hard sync).
- **Mip-Mapped Wavetable**: Pre-computes octave-band-limited FFT tables per
  pitch range with linear/cubic phase and table-morph interpolation to avoid
  aliasing at high notes.
- **FM / Phase Modulation**: Fixed-point or float phase accumulators with
  feedback-stabilized operator pairs.
- **Physical Modeling**: Digital waveguides, Karplus-Strong plucked strings,
  and modal resonators.

## 2. Disk-Streaming Samplers

Pre-load sample attack heads into RAM so note-on latency stays zero, then
stream decaying sample tails from disk on a background I/O thread through
lock-free ring buffers into the real-time audio callback.

## 3. Algorithmic Reverb (FDN)

Route `N` **mutually prime** delay lines through an **orthogonal unitary
mixing matrix** (Householder or Hadamard) with per-band damping filters inside
the feedback loop. Unitary matrices preserve energy cleanly without runaway
gain or dull metallic ringing; prime delay lengths maximize modal density.
