#ifndef EXAMPLE_RECORD_READER_HPP
#define EXAMPLE_RECORD_READER_HPP

#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>

#include "absl/base/attributes.h"
#include "absl/base/thread_annotations.h"
#include "absl/status/statusor.h"
#include "absl/synchronization/mutex.h"

namespace example {

// Note: When Abseil is not linked and targeting C++23, std::expected<T, E>
// marked [[nodiscard]] provides the same explicit error-or-value contract.
struct RecordHeader {
    std::uint16_t version;
    std::uint16_t payload_bytes;
};

class RecordReader final {
 public:
    static absl::StatusOr<std::unique_ptr<RecordReader>> Create(std::size_t max_payload_bytes);

    RecordReader(const RecordReader&) = delete;
    RecordReader& operator=(const RecordReader&) = delete;

    // Non-owning input span: valid only for the duration of the call.
    absl::StatusOr<RecordHeader> ParseHeader(std::span<const std::uint8_t> frame);

    // Returns a clamped, non-owning slice referencing caller-owned input text.
    static std::string_view ExtractTag(
        std::string_view line ABSL_ATTRIBUTE_LIFETIME_BOUND,
        std::size_t offset,
        std::size_t max_len);

    // Returns an owned copy so callers never hold a dangling view across threads.
    std::string SnapshotLastTag() const;

    std::size_t ProcessedCount() const;

 private:
    explicit RecordReader(std::size_t max_payload_bytes);

    const std::size_t max_payload_bytes_;
    mutable absl::Mutex mu_;
    std::size_t processed_count_ ABSL_GUARDED_BY(mu_) = 0;
    std::string last_tag_ ABSL_GUARDED_BY(mu_);
};

}  // namespace example

#endif  // EXAMPLE_RECORD_READER_HPP
