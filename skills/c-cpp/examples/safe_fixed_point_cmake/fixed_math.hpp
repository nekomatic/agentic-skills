#ifndef EXAMPLE_FIXED_MATH_HPP
#define EXAMPLE_FIXED_MATH_HPP

#include <cstdint>

namespace example {

// Saturating Q15 addition without signed-integer overflow UB.
std::int16_t SaturatingAddQ15(std::int16_t a, std::int16_t b) noexcept;

// Well-defined unsigned modulo-2^32 wraparound addition.
std::uint32_t WrappingAddU32(std::uint32_t a, std::uint32_t b) noexcept;

// Left-shifts an unsigned value with an explicit shift-width guard.
// Returns 0 when shift_bits >= 32 to avoid undefined shift behavior.
std::uint32_t SafeShiftLeftU32(std::uint32_t value, unsigned shift_bits) noexcept;

// Converts IEEE-754 f32 bits to bf16 bits (round-to-nearest-even) while
// preserving quiet-NaN semantics (never truncating a NaN to infinity).
std::uint16_t FloatToBf16PreserveNaN(float value) noexcept;

}  // namespace example

#endif  // EXAMPLE_FIXED_MATH_HPP
