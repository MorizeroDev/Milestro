cmake_minimum_required(VERSION 3.25)
project(libyuv-cmake LANGUAGES C CXX)

include(CheckCXXSourceCompiles)

# Guard against duplicate libyuv vendoring if a future Skia revision re-adds libyuv to its GN build.
set(MILESTRO_SKIA_BUNDLED_LIBYUV "")
if (TARGET skia)
    get_target_property(MILESTRO_SKIA_IFACE_LIBS skia INTERFACE_LINK_LIBRARIES)
    if (MILESTRO_SKIA_IFACE_LIBS)
        foreach (SKIA_LIB_ENTRY IN LISTS MILESTRO_SKIA_IFACE_LIBS)
            if (SKIA_LIB_ENTRY MATCHES "(^|[/\\\\])(lib)?yuv(\\.a|\\.lib)$")
                set(MILESTRO_SKIA_BUNDLED_LIBYUV "${SKIA_LIB_ENTRY}")
                break()
            endif ()
        endforeach ()
    endif ()
endif ()

if (MILESTRO_SKIA_BUNDLED_LIBYUV)
    get_target_property(MILESTRO_SKIA_IFACE_INCS skia INTERFACE_INCLUDE_DIRECTORIES)
    list(GET MILESTRO_SKIA_IFACE_INCS 0 MILESTRO_SKIA_ROOT_CANDIDATE)
    set(SKIA_LIBYUV_INCLUDE_DIR "${MILESTRO_SKIA_ROOT_CANDIDATE}/third_party/externals/libyuv/include")
    if (NOT EXISTS "${SKIA_LIBYUV_INCLUDE_DIR}/libyuv/version.h")
        message(FATAL_ERROR
                "Skia links a bundled libyuv archive (${MILESTRO_SKIA_BUNDLED_LIBYUV}), "
                "but headers were not found at ${SKIA_LIBYUV_INCLUDE_DIR}."
        )
    endif ()

    file(READ "${SKIA_LIBYUV_INCLUDE_DIR}/libyuv/version.h" LIBYUV_VERSION_H_CONTENTS)
    string(REGEX MATCH "#define LIBYUV_VERSION ([0-9]+)" _ "${LIBYUV_VERSION_H_CONTENTS}")
    set(LIBYUV_VERSION "${CMAKE_MATCH_1}" CACHE INTERNAL "Detected libyuv version")

    if (NOT TARGET yuv::yuv)
        add_library(yuv::yuv STATIC IMPORTED GLOBAL)
        set_target_properties(yuv::yuv PROPERTIES
                IMPORTED_LOCATION "${MILESTRO_SKIA_BUNDLED_LIBYUV}"
                AVIF_LOCAL ON
        )
        target_include_directories(yuv::yuv INTERFACE "${SKIA_LIBYUV_INCLUDE_DIR}")
    endif ()
    message(STATUS "libyuv ${LIBYUV_VERSION}: reusing Skia's bundled libyuv (${MILESTRO_SKIA_BUNDLED_LIBYUV})")
    return()
endif ()

set(LIBYUV_SOURCE_DIR "${CMAKE_CURRENT_LIST_DIR}/../libyuv")
set(LIBYUV_INCLUDE_DIR "${LIBYUV_SOURCE_DIR}/include")
set(LIBYUV_SRC_DIR "${LIBYUV_SOURCE_DIR}/source")

if (NOT EXISTS "${LIBYUV_INCLUDE_DIR}/libyuv/version.h")
    message(FATAL_ERROR "libyuv submodule is missing at ${LIBYUV_SOURCE_DIR}")
endif ()

file(READ "${LIBYUV_INCLUDE_DIR}/libyuv/version.h" LIBYUV_VERSION_H_CONTENTS)
string(REGEX MATCH "#define LIBYUV_VERSION ([0-9]+)" _ "${LIBYUV_VERSION_H_CONTENTS}")
if (NOT CMAKE_MATCH_1)
    message(FATAL_ERROR "Failed to parse LIBYUV_VERSION from ${LIBYUV_INCLUDE_DIR}/libyuv/version.h")
endif ()
set(LIBYUV_VERSION "${CMAKE_MATCH_1}" CACHE INTERNAL "Detected libyuv version")

# Cross-compile-aware target CPU normalization
if (ANDROID)
    if (DEFINED ANDROID_ABI AND ANDROID_ABI)
        set(LIBYUV_RAW_ARCH "${ANDROID_ABI}")
    elseif (DEFINED CMAKE_ANDROID_ARCH_ABI AND CMAKE_ANDROID_ARCH_ABI)
        set(LIBYUV_RAW_ARCH "${CMAKE_ANDROID_ARCH_ABI}")
    else ()
        set(LIBYUV_RAW_ARCH "${CMAKE_SYSTEM_PROCESSOR}")
    endif ()
elseif (APPLE AND CMAKE_OSX_ARCHITECTURES)
    list(GET CMAKE_OSX_ARCHITECTURES 0 LIBYUV_RAW_ARCH)
else ()
    set(LIBYUV_RAW_ARCH "${CMAKE_SYSTEM_PROCESSOR}")
endif ()

string(TOLOWER "${LIBYUV_RAW_ARCH}" LIBYUV_RAW_ARCH_LOWER)
if (LIBYUV_RAW_ARCH_LOWER MATCHES "^(arm64-v8a|aarch64|arm64|arm64e)$")
    set(LIBYUV_TARGET_ARCH "aarch64")
elseif (LIBYUV_RAW_ARCH_LOWER MATCHES "^(armeabi-v7a|armv7.*|arm)$")
    set(LIBYUV_TARGET_ARCH "arm")
elseif (LIBYUV_RAW_ARCH_LOWER MATCHES "^(x86_64|amd64|x64)$")
    set(LIBYUV_TARGET_ARCH "x86_64")
elseif (LIBYUV_RAW_ARCH_LOWER MATCHES "^(i[3-6]86|x86)$")
    set(LIBYUV_TARGET_ARCH "x86")
else ()
    set(LIBYUV_TARGET_ARCH "${LIBYUV_RAW_ARCH_LOWER}")
endif ()

set(LIBYUV_COMMON_SOURCES
        "${LIBYUV_SRC_DIR}/compare.cc"
        "${LIBYUV_SRC_DIR}/compare_common.cc"
        "${LIBYUV_SRC_DIR}/compare_gcc.cc"
        "${LIBYUV_SRC_DIR}/compare_win.cc"
        "${LIBYUV_SRC_DIR}/convert_argb.cc"
        "${LIBYUV_SRC_DIR}/convert.cc"
        "${LIBYUV_SRC_DIR}/convert_from_argb.cc"
        "${LIBYUV_SRC_DIR}/convert_from.cc"
        "${LIBYUV_SRC_DIR}/convert_jpeg.cc"
        "${LIBYUV_SRC_DIR}/convert_to_argb.cc"
        "${LIBYUV_SRC_DIR}/convert_to_i420.cc"
        "${LIBYUV_SRC_DIR}/cpu_id.cc"
        "${LIBYUV_SRC_DIR}/mjpeg_decoder.cc"
        "${LIBYUV_SRC_DIR}/mjpeg_validate.cc"
        "${LIBYUV_SRC_DIR}/planar_functions.cc"
        "${LIBYUV_SRC_DIR}/rotate_any.cc"
        "${LIBYUV_SRC_DIR}/rotate_argb.cc"
        "${LIBYUV_SRC_DIR}/rotate.cc"
        "${LIBYUV_SRC_DIR}/rotate_common.cc"
        "${LIBYUV_SRC_DIR}/rotate_gcc.cc"
        "${LIBYUV_SRC_DIR}/rotate_lsx.cc"
        "${LIBYUV_SRC_DIR}/rotate_win.cc"
        "${LIBYUV_SRC_DIR}/row_any.cc"
        "${LIBYUV_SRC_DIR}/row_common.cc"
        "${LIBYUV_SRC_DIR}/row_gcc.cc"
        "${LIBYUV_SRC_DIR}/row_lasx.cc"
        "${LIBYUV_SRC_DIR}/row_lsx.cc"
        "${LIBYUV_SRC_DIR}/row_rvv.cc"
        "${LIBYUV_SRC_DIR}/row_win.cc"
        "${LIBYUV_SRC_DIR}/scale_any.cc"
        "${LIBYUV_SRC_DIR}/scale_argb.cc"
        "${LIBYUV_SRC_DIR}/scale.cc"
        "${LIBYUV_SRC_DIR}/scale_common.cc"
        "${LIBYUV_SRC_DIR}/scale_gcc.cc"
        "${LIBYUV_SRC_DIR}/scale_lsx.cc"
        "${LIBYUV_SRC_DIR}/scale_rgb.cc"
        "${LIBYUV_SRC_DIR}/scale_rvv.cc"
        "${LIBYUV_SRC_DIR}/scale_uv.cc"
        "${LIBYUV_SRC_DIR}/scale_win.cc"
        "${LIBYUV_SRC_DIR}/video_common.cc"
)

set(LIBYUV_COMMON_DEFS)
if (MSVC)
    list(APPEND LIBYUV_COMMON_DEFS "_CRT_SECURE_NO_WARNINGS")
endif ()

set(LIBYUV_OBJECT_TARGETS)

function(libyuv_configure_object_target tgt_name)
    target_include_directories(${tgt_name} PRIVATE "${LIBYUV_INCLUDE_DIR}")
    if (MSVC)
        target_compile_options(${tgt_name} PRIVATE /GR-)
    else ()
        target_compile_options(${tgt_name} PRIVATE -fno-rtti)
    endif ()
    set_target_properties(${tgt_name} PROPERTIES
            C_VISIBILITY_PRESET hidden
            CXX_VISIBILITY_PRESET hidden
            POSITION_INDEPENDENT_CODE ON
    )
endfunction()

set(LIBYUV_OLD_REQUIRED_FLAGS "${CMAKE_REQUIRED_FLAGS}")
set(LIBYUV_OLD_TRY_COMPILE_TARGET_TYPE "${CMAKE_TRY_COMPILE_TARGET_TYPE}")
set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)

if (LIBYUV_TARGET_ARCH STREQUAL "arm" AND NOT MSVC)
    list(APPEND LIBYUV_COMMON_DEFS "LIBYUV_NEON=1")
    add_library(libyuv_neon OBJECT
            "${LIBYUV_SRC_DIR}/compare_neon.cc"
            "${LIBYUV_SRC_DIR}/rotate_neon.cc"
            "${LIBYUV_SRC_DIR}/row_neon.cc"
            "${LIBYUV_SRC_DIR}/scale_neon.cc"
    )
    libyuv_configure_object_target(libyuv_neon)
    target_compile_definitions(libyuv_neon PRIVATE ${LIBYUV_COMMON_DEFS})
    target_compile_options(libyuv_neon PRIVATE -mfpu=neon)
    list(APPEND LIBYUV_OBJECT_TARGETS $<TARGET_OBJECTS:libyuv_neon>)
elseif (LIBYUV_TARGET_ARCH STREQUAL "aarch64" AND NOT MSVC)
    add_library(libyuv_neon64 OBJECT
            "${LIBYUV_SRC_DIR}/compare_neon64.cc"
            "${LIBYUV_SRC_DIR}/rotate_neon64.cc"
            "${LIBYUV_SRC_DIR}/row_neon64.cc"
            "${LIBYUV_SRC_DIR}/scale_neon64.cc"
    )
    libyuv_configure_object_target(libyuv_neon64)
    target_compile_options(libyuv_neon64 PRIVATE -march=armv8.2-a+dotprod+i8mm)
    list(APPEND LIBYUV_OBJECT_TARGETS $<TARGET_OBJECTS:libyuv_neon64>)

    set(CMAKE_REQUIRED_FLAGS "${LIBYUV_OLD_REQUIRED_FLAGS} -march=armv8.5-a+i8mm+sve2")
    check_cxx_source_compiles("#include <arm_sve.h>\nint main() { return 0; }" LIBYUV_CAN_COMPILE_SVE2)
    if (LIBYUV_CAN_COMPILE_SVE2)
        add_library(libyuv_sve OBJECT "${LIBYUV_SRC_DIR}/row_sve.cc")
        libyuv_configure_object_target(libyuv_sve)
        target_compile_options(libyuv_sve PRIVATE -march=armv8.5-a+i8mm+sve2)
        list(APPEND LIBYUV_OBJECT_TARGETS $<TARGET_OBJECTS:libyuv_sve>)
    else ()
        list(APPEND LIBYUV_COMMON_DEFS "LIBYUV_DISABLE_SVE")
    endif ()

    set(CMAKE_REQUIRED_FLAGS "${LIBYUV_OLD_REQUIRED_FLAGS} -march=armv9-a+i8mm+sme")
    check_cxx_source_compiles("__arm_locally_streaming void func(void) {}\nint main() { return 0; }" LIBYUV_CAN_COMPILE_SME)
    if (LIBYUV_CAN_COMPILE_SME)
        add_library(libyuv_sme OBJECT
                "${LIBYUV_SRC_DIR}/rotate_sme.cc"
                "${LIBYUV_SRC_DIR}/row_sme.cc"
                "${LIBYUV_SRC_DIR}/scale_sme.cc"
        )
        libyuv_configure_object_target(libyuv_sme)
        target_compile_options(libyuv_sme PRIVATE -march=armv9-a+i8mm+sme)
        list(APPEND LIBYUV_OBJECT_TARGETS $<TARGET_OBJECTS:libyuv_sme>)
    else ()
        list(APPEND LIBYUV_COMMON_DEFS "LIBYUV_DISABLE_SME")
    endif ()
endif ()

set(CMAKE_REQUIRED_FLAGS "${LIBYUV_OLD_REQUIRED_FLAGS}")
set(CMAKE_TRY_COMPILE_TARGET_TYPE "${LIBYUV_OLD_TRY_COMPILE_TARGET_TYPE}")

add_library(libyuv_common OBJECT ${LIBYUV_COMMON_SOURCES})
libyuv_configure_object_target(libyuv_common)
target_compile_definitions(libyuv_common PRIVATE ${LIBYUV_COMMON_DEFS})
if (TARGET libyuv_neon64)
    target_compile_definitions(libyuv_neon64 PRIVATE ${LIBYUV_COMMON_DEFS})
endif ()
if (TARGET libyuv_sve)
    target_compile_definitions(libyuv_sve PRIVATE ${LIBYUV_COMMON_DEFS})
endif ()
if (TARGET libyuv_sme)
    target_compile_definitions(libyuv_sme PRIVATE ${LIBYUV_COMMON_DEFS})
endif ()

add_library(yuv STATIC
        $<TARGET_OBJECTS:libyuv_common>
        ${LIBYUV_OBJECT_TARGETS}
)
target_include_directories(yuv PUBLIC "${LIBYUV_INCLUDE_DIR}")
set_target_properties(yuv PROPERTIES
        C_VISIBILITY_PRESET hidden
        CXX_VISIBILITY_PRESET hidden
        POSITION_INDEPENDENT_CODE ON
)

if (NOT TARGET yuv::yuv)
    add_library(yuv::yuv INTERFACE IMPORTED GLOBAL)
    set_target_properties(yuv::yuv PROPERTIES AVIF_LOCAL ON)
    target_link_libraries(yuv::yuv INTERFACE yuv)
endif ()

message(STATUS "libyuv ${LIBYUV_VERSION}: arch=${LIBYUV_TARGET_ARCH}")
