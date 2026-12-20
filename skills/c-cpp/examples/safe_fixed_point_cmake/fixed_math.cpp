#include "fixed_math.hpp"

#include <algorithm>
#include <cstring>
#include <limits>

namespace example {
namespace {

constexpr std::uint32_t kF32ExponentMask = 0x7F800000u;
constexpr std::uint32_t kF32MantissaMask = 0x007FFFFFu;
constexpr std::uint32_t kF32QuietNaNBit = 0x00400000u;
constexpr unsigned kU32BitWidth = 32u;

}  // namespace

std::int16_t SaturatingAddQ15(std::int16_t a, std::int16_t b) noexcept {
    // Widen to int32_t so addition cannot overflow signed int16_t.
    const std::int32_t sum = static_cast<std::int32_t>(a) + static_cast<std::int32_t>(b);
    const std::int32_t lo = static_cast<std::int32_t>(std::numeric_limits<std::int16_t>::min());
    const std::int32_t hi = static_cast<std::int32_t>(std::numeric_limits<std::int16_t>::max());
    return static_cast<std::int16_t>(std::clamp(sum, lo, hi));
}

std::uint32_t WrappingAddU32(std::uint32_t a, std::uint32_t b) noexcept {
    return a + b;
}

std::uint32_t SafeShiftLeftU32(std::uint32_t value, unsigned shift_bits) noexcept {
    if (shift_bits >= kU32BitWidth) {
        return 0u;
    }
    return value << shift_bits;
}

std::uint16_t FloatToBf16PreserveNaN(float value) noexcept {
    std::uint32_t bits = 0u;
    // memcpy avoids strict-aliasing-violating pointer casts or union punning.
    std::memcpy(&bits, &value, sizeof(bits));

    const bool is_nan =
        ((bits & kF32ExponentMask) == kF32ExponentMask) &&
        ((bits & kF32MantissaMask) != 0u);
    if (is_nan) {
        return static_cast<std::uint16_t>((bits | kF32QuietNaNBit) >> 16u);
    }

    const std::uint32_t lsb = (bits >> 16u) & 1u;
    const std::uint32_t rounding_bias = 0x7FFFu + lsb;
    return static_cast<std::uint16_t>((bits + rounding_bias) >> 16u);
}

}  // namespace example
