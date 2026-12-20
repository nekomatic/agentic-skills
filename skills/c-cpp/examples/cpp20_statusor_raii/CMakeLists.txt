cmake_minimum_required(VERSION 3.20)
project(example_cpp20_statusor_raii LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_VISIBILITY_PRESET hidden)
set(CMAKE_VISIBILITY_INLINES_HIDDEN ON)

option(EXAMPLE_ENABLE_ASAN "Enable AddressSanitizer" OFF)
option(EXAMPLE_ENABLE_UBSAN "Enable UndefinedBehaviorSanitizer" OFF)
option(EXAMPLE_ENABLE_TSAN "Enable ThreadSanitizer" OFF)

if(EXAMPLE_ENABLE_TSAN AND EXAMPLE_ENABLE_ASAN)
    message(FATAL_ERROR "TSan and ASan cannot be enabled in the same build.")
endif()

find_package(absl CONFIG REQUIRED)

add_library(example_record_reader STATIC record_reader.cpp)
target_include_directories(example_record_reader PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_link_libraries(example_record_reader PUBLIC
    absl::status
    absl::statusor
    absl::strings
    absl::synchronization)

if(MSVC)
    target_compile_options(example_record_reader PRIVATE /W4 /WX /permissive-)
else()
    target_compile_options(example_record_reader PRIVATE
        -Wall -Wextra -Werror -Wconversion -Wsign-conversion -Wshadow)
endif()

if(EXAMPLE_ENABLE_ASAN)
    target_compile_options(example_record_reader PRIVATE -fsanitize=address -fno-omit-frame-pointer)
    target_link_options(example_record_reader PUBLIC -fsanitize=address)
endif()

if(EXAMPLE_ENABLE_UBSAN)
    target_compile_options(example_record_reader PRIVATE
        -fsanitize=undefined -fno-sanitize-recover=all -fno-omit-frame-pointer)
    target_link_options(example_record_reader PUBLIC -fsanitize=undefined)
endif()

if(EXAMPLE_ENABLE_TSAN)
    target_compile_options(example_record_reader PRIVATE -fsanitize=thread -fno-omit-frame-pointer)
    target_link_options(example_record_reader PUBLIC -fsanitize=thread)
endif()
