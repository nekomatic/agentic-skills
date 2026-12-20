# 01. Filters, Nonlinearities & Anti-Aliasing

## Contents

- [1. Filter Topology Selection](#1-filter-topology-selection)
- [2. Nonlinearities & Anti-Aliasing](#2-nonlinearities--anti-aliasing)
- [3. Anti-Patterns](#3-anti-patterns)

## 1. Filter Topology Selection

| Topology | Key Equation / Mechanism | Strength | Best Fit |
| --- | --- | --- | --- |
| **Cytomic TPT / SVF** | Trapezoidal integration (`g = tan(pi * fc / fs)`), simultaneous LP/BP/HP | Energy-stable under fast audio-rate cutoff modulation | Modulated synth/FX filters |
| **Zero-Delay Feedback (ZDF) Ladder** | Implicit 4-pole nonlinear feedback via Newton-Raphson or Mystran approx | Authentic resonant saturation without 1-sample delay | Analog-modeled synth ladders |
| **Biquad / SOS Cascade** | Second-order sections | Lowest CPU cost | Static or slowly modulated EQs |
| **Wave Digital Filters (WDF)** | Wave variables (`a`, `b`) + `RootRtypeAdaptor` nonlinearities | Direct passive analog circuit modeling | Guitar amps, pedals, passive networks |

## 2. Nonlinearities & Anti-Aliasing

- **1st/2nd-order ADAA**: Computes `(F1(x[n]) - F1(x[n-1])) / (x[n] - x[n-1])`
  with an ill-conditioned epsilon fallback `(x[n] + x[n-1]) / 2` when
  `|x[n] - x[n-1]|` is small. Cuts aliasing substantially without heavy
  4x--8x oversampling.
- **Polyphase / Kaiser-Sinc Oversampling**: Upsamples 2x--8x before steep
  clipping or saturation, processes the nonlinearity at higher Nyquist, then
  low-pass decimates back to host sample rate.

## 3. Anti-Patterns

- `[-]` Modulating unsmoothed Direct Form I/II biquad coefficients at audio
  rate (causes energy blow-ups and zipper noise).
- `[-]` Applying raw hard clipping or steep `tanh` at 1x sample rate without
  ADAA or oversampling.
- `[-]` Omitting the small-`dx` fallback in ADAA (division-by-zero / noise
  spikes).
