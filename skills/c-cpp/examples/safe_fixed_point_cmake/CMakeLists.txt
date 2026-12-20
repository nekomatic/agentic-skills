cmake_minimum_required(VERSION 3.20)
project(example_safe_fixed_point LANGUAGES CXX)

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

add_library(example_fixed_math STATIC fixed_math.cpp)
target_include_directories(example_fixed_math PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})

if(MSVC)
    target_compile_options(example_fixed_math PRIVATE /W4 /WX /permissive-)
else()
    target_compile_options(example_fixed_math PRIVATE
        -Wall -Wextra -Werror -Wconversion -Wsign-conversion -Wshadow)
endif()

if(EXAMPLE_ENABLE_ASAN)
    target_compile_options(example_fixed_math PRIVATE -fsanitize=address -fno-omit-frame-pointer)
    target_link_options(example_fixed_math PUBLIC -fsanitize=address)
endif()

if(EXAMPLE_ENABLE_UBSAN)
    target_compile_options(example_fixed_math PRIVATE
        -fsanitize=undefined -fno-sanitize-recover=all -fno-omit-frame-pointer)
    target_link_options(example_fixed_math PUBLIC -fsanitize=undefined)
endif()

if(EXAMPLE_ENABLE_TSAN)
    target_compile_options(example_fixed_math PRIVATE -fsanitize=thread -fno-omit-frame-pointer)
    target_link_options(example_fixed_math PUBLIC -fsanitize=thread)
endif()
