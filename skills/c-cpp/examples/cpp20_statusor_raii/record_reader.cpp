#include "record_reader.hpp"

#include <limits>
#include <utility>

#include "absl/status/status.h"
#include "absl/strings/str_cat.h"
#include "absl/strings/string_view.h"

namespace example {
namespace {

constexpr std::size_t kHeaderSize = 4u;

absl::StatusOr<std::uint16_t> ReadLeU16(std::span<const std::uint8_t> bytes, std::size_t offset) {
    if (offset + 2u > bytes.size()) {
        return absl::OutOfRangeError("buffer too short for u16 field");
    }
    const std::uint32_t lo = static_cast<std::uint32_t>(bytes[offset]);
    const std::uint32_t hi = static_cast<std::uint32_t>(bytes[offset + 1u]) << 8u;
    return static_cast<std::uint16_t>(lo | hi);
}

}  // namespace

RecordReader::RecordReader(std::size_t max_payload_bytes)
    : max_payload_bytes_(max_payload_bytes) {}

absl::StatusOr<std::unique_ptr<RecordReader>> RecordReader::Create(std::size_t max_payload_bytes) {
    if (max_payload_bytes == 0u ||
        max_payload_bytes > std::numeric_limits<std::uint16_t>::max()) {
        return absl::InvalidArgumentError("max_payload_bytes must be in 1..65535");
    }
    return std::unique_ptr<RecordReader>(new RecordReader(max_payload_bytes));
}

absl::StatusOr<RecordHeader> RecordReader::ParseHeader(std::span<const std::uint8_t> frame) {
    if (frame.size() < kHeaderSize) {
        return absl::InvalidArgumentError("frame shorter than 4-byte header");
    }

    const absl::StatusOr<std::uint16_t> version_res = ReadLeU16(frame, 0u);
    if (!version_res.ok()) {
        return version_res.status();
    }

    const absl::StatusOr<std::uint16_t> len_res = ReadLeU16(frame, 2u);
    if (!len_res.ok()) {
        return len_res.status();
    }

    const std::uint16_t version = version_res.value();
    const std::uint16_t payload_bytes = len_res.value();
    if (static_cast<std::size_t>(payload_bytes) > max_payload_bytes_) {
        return absl::InvalidArgumentError("payload length exceeds configured maximum");
    }

    {
        absl::MutexLock lock(&mu_);
        processed_count_ += 1u;
        last_tag_ = absl::StrCat("v", version);
    }

    return RecordHeader{.version = version, .payload_bytes = payload_bytes};
}

std::string_view RecordReader::ExtractTag(
    std::string_view line,
    std::size_t offset,
    std::size_t max_len) {
    return absl::ClippedSubstr(line, offset, max_len);
}

std::string RecordReader::SnapshotLastTag() const {
    absl::ReaderMutexLock lock(&mu_);
    return last_tag_;
}

std::size_t RecordReader::ProcessedCount() const {
    absl::ReaderMutexLock lock(&mu_);
    return processed_count_;
}

}  // namespace example
