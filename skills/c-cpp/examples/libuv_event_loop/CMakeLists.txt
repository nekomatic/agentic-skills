cmake_minimum_required(VERSION 3.20)
project(example_libuv_event_loop LANGUAGES C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_VISIBILITY_PRESET hidden)

option(EXAMPLE_ENABLE_ASAN "Enable AddressSanitizer" OFF)
option(EXAMPLE_ENABLE_UBSAN "Enable UndefinedBehaviorSanitizer" OFF)
option(EXAMPLE_ENABLE_TSAN "Enable ThreadSanitizer" OFF)

if(EXAMPLE_ENABLE_TSAN AND EXAMPLE_ENABLE_ASAN)
    message(FATAL_ERROR "TSan and ASan cannot be enabled in the same build.")
endif()

find_package(libuv CONFIG REQUIRED)

add_library(example_loop_owner STATIC loop_owner.c)
target_include_directories(example_loop_owner PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_link_libraries(example_loop_owner PUBLIC uv)

if(MSVC)
    target_compile_options(example_loop_owner PRIVATE /W4 /WX)
else()
    target_compile_options(example_loop_owner PRIVATE
        -Wall -Wextra -Werror -Wconversion -Wsign-conversion -Wshadow)
endif()

if(EXAMPLE_ENABLE_ASAN)
    target_compile_options(example_loop_owner PRIVATE -fsanitize=address -fno-omit-frame-pointer)
    target_link_options(example_loop_owner PUBLIC -fsanitize=address)
endif()

if(EXAMPLE_ENABLE_UBSAN)
    target_compile_options(example_loop_owner PRIVATE
        -fsanitize=undefined -fno-sanitize-recover=all -fno-omit-frame-pointer)
    target_link_options(example_loop_owner PUBLIC -fsanitize=undefined)
endif()

if(EXAMPLE_ENABLE_TSAN)
    target_compile_options(example_loop_owner PRIVATE -fsanitize=thread -fno-omit-frame-pointer)
    target_link_options(example_loop_owner PUBLIC -fsanitize=thread)
endif()
