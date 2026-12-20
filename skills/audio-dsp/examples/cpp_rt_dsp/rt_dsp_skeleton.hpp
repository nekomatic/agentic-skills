// Minimal clean-room C++17/20 real-time DSP skeleton:
// - RAII FTZ/DAZ (x86_64) / FPCR.FZ (ARM64) denormal guard
// - Atomic lock-free parameter target
// - Structure-of-Arrays (SoA) 4-voice smoother
// - First-order ADAA tanh soft clipper with epsilon fallback

#pragma once

#include <atomic>
#include <cmath>
#include <cstdint>

#if defined(__SSE2__) || defined(_M_X64)
#include <xmmintrin.h>
#endif

namespace dsp_example {

struct ScopedDenormalGuard final {
#if defined(__SSE2__) || defined(_M_X64)
    unsigned int prevMxcsr;
    ScopedDenormalGuard() noexcept : prevMxcsr(_mm_getcsr()) {
        _mm_setcsr(prevMxcsr | 0x8040u); // FTZ + DAZ
    }
    ~ScopedDenormalGuard() noexcept { _mm_setcsr(prevMxcsr); }
#elif defined(__aarch64__)
    std::uint64_t prevFpcr{};
    ScopedDenormalGuard() noexcept {
        asm volatile("mrs %0, fpcr" : "=r"(prevFpcr));
        const std::uint64_t next = prevFpcr | (1ull << 24); // FZ bit
        asm volatile("msr fpcr, %0" : : "r"(next));
    }
    ~ScopedDenormalGuard() noexcept {
        asm volatile("msr fpcr, %0" : : "r"(prevFpcr));
    }
#else
    ScopedDenormalGuard() noexcept = default;
#endif
    ScopedDenormalGuard(const ScopedDenormalGuard&) = delete;
    ScopedDenormalGuard& operator=(const ScopedDenormalGuard&) = delete;
};

struct VoicePack4 final {
    alignas(16) float state[4]{};
    alignas(16) float target[4]{};

    void step(float coeff) noexcept {
        for (int v = 0; v < 4; ++v) {
            state[v] += coeff * (target[v] - state[v]);
        }
    }
};

struct AdaaTanhClipper final {
    float xPrev = 0.0f;

    static float antideriv1(float x) noexcept {
        const float ax = std::abs(x);
        return ax + std::log1p(std::exp(-2.0f * ax)) - 0.69314718f;
    }

    float process(float x) noexcept {
        const float dx = x - xPrev;
        const float y = (std::abs(dx) < 1e-5f)
            ? std::tanh(0.5f * (x + xPrev))
            : (antideriv1(x) - antideriv1(xPrev)) / dx;
        xPrev = x;
        return y;
    }
};

class AtomicParam final {
public:
    explicit AtomicParam(float initial) noexcept : value_(initial) {}
    void set(float v) noexcept { value_.store(v, std::memory_order_relaxed); }
    float get() const noexcept { return value_.load(std::memory_order_relaxed); }
private:
    std::atomic<float> value_;
};

} // namespace dsp_example
