cmake_minimum_required(VERSION 3.25)
project(dav1d LANGUAGES C)

include(CheckCCompilerFlag)
include(CheckCSourceCompiles)
include(CheckIncludeFile)
include(CheckSymbolExists)

set(DAV1D_SOURCE_DIR "${CMAKE_CURRENT_LIST_DIR}/../dav1d")
if (NOT EXISTS "${DAV1D_SOURCE_DIR}/include/dav1d/dav1d.h")
    message(FATAL_ERROR "dav1d submodule is missing at ${DAV1D_SOURCE_DIR}")
endif ()

# Read dav1d project version from meson.build for vcs_version.h
file(READ "${DAV1D_SOURCE_DIR}/meson.build" DAV1D_MESON_BUILD_CONTENT)
if (DAV1D_MESON_BUILD_CONTENT MATCHES "project\\('dav1d',[ \t\r\n]*\\['c'\\],[ \t\r\n]*version:[ \t\r\n]*'([^']+)'")
    set(DAV1D_VERSION_STRING "${CMAKE_MATCH_1}")
else ()
    set(DAV1D_VERSION_STRING "1.5.5")
endif ()

# Cross-compile-aware target CPU normalization
if (ANDROID)
    if (DEFINED ANDROID_ABI AND ANDROID_ABI)
        set(DAV1D_RAW_ARCH "${ANDROID_ABI}")
    elseif (DEFINED CMAKE_ANDROID_ARCH_ABI AND CMAKE_ANDROID_ARCH_ABI)
        set(DAV1D_RAW_ARCH "${CMAKE_ANDROID_ARCH_ABI}")
    else ()
        set(DAV1D_RAW_ARCH "${CMAKE_SYSTEM_PROCESSOR}")
    endif ()
elseif (APPLE AND CMAKE_OSX_ARCHITECTURES)
    list(GET CMAKE_OSX_ARCHITECTURES 0 DAV1D_RAW_ARCH)
else ()
    set(DAV1D_RAW_ARCH "${CMAKE_SYSTEM_PROCESSOR}")
endif ()

string(TOLOWER "${DAV1D_RAW_ARCH}" DAV1D_RAW_ARCH_LOWER)
if (DAV1D_RAW_ARCH_LOWER MATCHES "^(arm64-v8a|aarch64|arm64|arm64e)$")
    set(DAV1D_TARGET_ARCH "aarch64")
elseif (DAV1D_RAW_ARCH_LOWER MATCHES "^(armeabi-v7a|armv7.*|arm)$")
    set(DAV1D_TARGET_ARCH "arm")
elseif (DAV1D_RAW_ARCH_LOWER MATCHES "^(x86_64|amd64|x64)$")
    set(DAV1D_TARGET_ARCH "x86_64")
elseif (DAV1D_RAW_ARCH_LOWER MATCHES "^(i[3-6]86|x86)$")
    set(DAV1D_TARGET_ARCH "x86")
else ()
    message(FATAL_ERROR "Unsupported target architecture for dav1d: ${DAV1D_RAW_ARCH}")
endif ()

set(DAV1D_ARCH_AARCH64 0)
set(DAV1D_ARCH_ARM 0)
set(DAV1D_ARCH_X86 0)
set(DAV1D_ARCH_X86_64 0)
set(DAV1D_ARCH_X86_32 0)

if (DAV1D_TARGET_ARCH STREQUAL "aarch64")
    set(DAV1D_ARCH_AARCH64 1)
elseif (DAV1D_TARGET_ARCH STREQUAL "arm")
    set(DAV1D_ARCH_ARM 1)
elseif (DAV1D_TARGET_ARCH STREQUAL "x86_64")
    set(DAV1D_ARCH_X86 1)
    set(DAV1D_ARCH_X86_64 1)
elseif (DAV1D_TARGET_ARCH STREQUAL "x86")
    set(DAV1D_ARCH_X86 1)
    set(DAV1D_ARCH_X86_32 1)
endif ()

# Assembly is mandatory on all supported Milestro architectures
set(DAV1D_HAVE_ASM 1)
if (CMAKE_BUILD_TYPE STREQUAL "Debug")
    set(DAV1D_TRIM_DSP_FUNCTIONS 0)
else ()
    set(DAV1D_TRIM_DSP_FUNCTIONS 1)
endif ()

if (CMAKE_C_BYTE_ORDER STREQUAL "BIG_ENDIAN")
    set(DAV1D_ENDIANNESS_BIG 1)
else ()
    set(DAV1D_ENDIANNESS_BIG 0)
endif ()

# Save check state
set(DAV1D_OLD_REQUIRED_DEFINITIONS "${CMAKE_REQUIRED_DEFINITIONS}")
set(DAV1D_OLD_REQUIRED_LIBRARIES "${CMAKE_REQUIRED_LIBRARIES}")
set(DAV1D_OLD_TRY_COMPILE_TARGET_TYPE "${CMAKE_TRY_COMPILE_TARGET_TYPE}")

if (CMAKE_SYSTEM_NAME STREQUAL "Linux")
    list(APPEND CMAKE_REQUIRED_DEFINITIONS "-D_GNU_SOURCE")
endif ()

function(dav1d_bool_to_01 var_name out_name)
    if (${var_name})
        set(${out_name} 1 PARENT_SCOPE)
    else ()
        set(${out_name} 0 PARENT_SCOPE)
    endif ()
endfunction()

# Platform thread & libc probes
set(DAV1D_HAVE_CLOCK_GETTIME 0)
set(DAV1D_HAVE_SIGACTION 0)
set(DAV1D_HAVE_POSIX_MEMALIGN 0)
set(DAV1D_HAVE_MEMALIGN 0)
set(DAV1D_HAVE_ALIGNED_ALLOC 0)
set(DAV1D_HAVE_DLSYM 0)
set(DAV1D_HAVE_GETAUXVAL 0)
set(DAV1D_HAVE_ELF_AUX_INFO 0)
set(DAV1D_HAVE_PTHREAD_NP_H 0)
set(DAV1D_HAVE_PTHREAD_GETAFFINITY_NP 0)
set(DAV1D_HAVE_PTHREAD_SETAFFINITY_NP 0)
set(DAV1D_HAVE_PTHREAD_SETNAME_NP 0)
set(DAV1D_HAVE_PTHREAD_SET_NAME_NP 0)
set(DAV1D_PLATFORM_LIBS)
set(DAV1D_EXTRA_COMPILE_DEFS)
set(DAV1D_EXTRA_COMPILE_OPTIONS)

if (WIN32)
    check_symbol_exists(fseeko "stdio.h" DAV1D_WIN32_HAVE_FSEEKO)
else ()
    set(THREADS_PREFER_PTHREAD_FLAG ON)
    find_package(Threads REQUIRED)
    list(APPEND DAV1D_PLATFORM_LIBS Threads::Threads)
    list(APPEND CMAKE_REQUIRED_LIBRARIES Threads::Threads)

    check_symbol_exists(clock_gettime "time.h" DAV1D_CHK_CLOCK_GETTIME)
    if (NOT DAV1D_CHK_CLOCK_GETTIME AND NOT APPLE)
        find_library(DAV1D_RT_LIB rt)
        if (DAV1D_RT_LIB)
            list(APPEND DAV1D_PLATFORM_LIBS "${DAV1D_RT_LIB}")
            list(APPEND CMAKE_REQUIRED_LIBRARIES "${DAV1D_RT_LIB}")
            unset(DAV1D_CHK_CLOCK_GETTIME CACHE)
            check_symbol_exists(clock_gettime "time.h" DAV1D_CHK_CLOCK_GETTIME)
        endif ()
    endif ()
    dav1d_bool_to_01(DAV1D_CHK_CLOCK_GETTIME DAV1D_HAVE_CLOCK_GETTIME)

    check_symbol_exists(sigaction "signal.h" DAV1D_CHK_SIGACTION)
    dav1d_bool_to_01(DAV1D_CHK_SIGACTION DAV1D_HAVE_SIGACTION)

    check_symbol_exists(posix_memalign "stdlib.h" DAV1D_CHK_POSIX_MEMALIGN)
    dav1d_bool_to_01(DAV1D_CHK_POSIX_MEMALIGN DAV1D_HAVE_POSIX_MEMALIGN)

    check_include_file("malloc.h" DAV1D_CHK_MALLOC_H)
    if (DAV1D_CHK_MALLOC_H)
        check_symbol_exists(memalign "malloc.h" DAV1D_CHK_MEMALIGN)
        dav1d_bool_to_01(DAV1D_CHK_MEMALIGN DAV1D_HAVE_MEMALIGN)
    endif ()

    check_symbol_exists(aligned_alloc "stdlib.h" DAV1D_CHK_ALIGNED_ALLOC)
    dav1d_bool_to_01(DAV1D_CHK_ALIGNED_ALLOC DAV1D_HAVE_ALIGNED_ALLOC)

    if (ANDROID)
        check_symbol_exists(fseeko "stdio.h" DAV1D_ANDROID_HAVE_FSEEKO)
        if (NOT DAV1D_ANDROID_HAVE_FSEEKO)
            list(APPEND DAV1D_EXTRA_COMPILE_OPTIONS "-U_FILE_OFFSET_BITS")
        endif ()
    endif ()

    if (CMAKE_SYSTEM_NAME STREQUAL "Linux")
        if (CMAKE_DL_LIBS)
            list(APPEND DAV1D_PLATFORM_LIBS ${CMAKE_DL_LIBS})
            list(APPEND CMAKE_REQUIRED_LIBRARIES ${CMAKE_DL_LIBS})
        endif ()
        check_symbol_exists(dlsym "dlfcn.h" DAV1D_CHK_DLSYM)
        dav1d_bool_to_01(DAV1D_CHK_DLSYM DAV1D_HAVE_DLSYM)
    endif ()

    find_library(DAV1D_M_LIB m)
    if (DAV1D_M_LIB)
        list(APPEND DAV1D_PLATFORM_LIBS "${DAV1D_M_LIB}")
    endif ()

    check_include_file("pthread_np.h" DAV1D_CHK_PTHREAD_NP_H)
    dav1d_bool_to_01(DAV1D_CHK_PTHREAD_NP_H DAV1D_HAVE_PTHREAD_NP_H)

    set(DAV1D_PTHREAD_HEADERS "pthread.h")
    if (DAV1D_HAVE_PTHREAD_NP_H)
        list(APPEND DAV1D_PTHREAD_HEADERS "pthread_np.h")
    endif ()

    check_symbol_exists(pthread_getaffinity_np "${DAV1D_PTHREAD_HEADERS}" DAV1D_CHK_PTHREAD_GETAFFINITY_NP)
    dav1d_bool_to_01(DAV1D_CHK_PTHREAD_GETAFFINITY_NP DAV1D_HAVE_PTHREAD_GETAFFINITY_NP)

    check_symbol_exists(pthread_setaffinity_np "${DAV1D_PTHREAD_HEADERS}" DAV1D_CHK_PTHREAD_SETAFFINITY_NP)
    dav1d_bool_to_01(DAV1D_CHK_PTHREAD_SETAFFINITY_NP DAV1D_HAVE_PTHREAD_SETAFFINITY_NP)

    check_symbol_exists(pthread_setname_np "${DAV1D_PTHREAD_HEADERS}" DAV1D_CHK_PTHREAD_SETNAME_NP)
    dav1d_bool_to_01(DAV1D_CHK_PTHREAD_SETNAME_NP DAV1D_HAVE_PTHREAD_SETNAME_NP)

    check_symbol_exists(pthread_set_name_np "${DAV1D_PTHREAD_HEADERS}" DAV1D_CHK_PTHREAD_SET_NAME_NP)
    dav1d_bool_to_01(DAV1D_CHK_PTHREAD_SET_NAME_NP DAV1D_HAVE_PTHREAD_SET_NAME_NP)

    if (DAV1D_ARCH_AARCH64 OR DAV1D_ARCH_ARM)
        check_include_file("sys/auxv.h" DAV1D_CHK_SYS_AUXV_H)
        if (DAV1D_CHK_SYS_AUXV_H)
            check_symbol_exists(getauxval "sys/auxv.h" DAV1D_CHK_GETAUXVAL)
            dav1d_bool_to_01(DAV1D_CHK_GETAUXVAL DAV1D_HAVE_GETAUXVAL)

            check_symbol_exists(elf_aux_info "sys/auxv.h" DAV1D_CHK_ELF_AUX_INFO)
            dav1d_bool_to_01(DAV1D_CHK_ELF_AUX_INFO DAV1D_HAVE_ELF_AUX_INFO)
        endif ()
    endif ()
endif ()

# Compiler-only syntax & ISA probes need no linker step (fast & safe under iOS cross-compilation)
set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)

check_include_file("sys/types.h" DAV1D_CHK_SYS_TYPES_H)
dav1d_bool_to_01(DAV1D_CHK_SYS_TYPES_H DAV1D_HAVE_SYS_TYPES_H)

check_include_file("unistd.h" DAV1D_CHK_UNISTD_H)
dav1d_bool_to_01(DAV1D_CHK_UNISTD_H DAV1D_HAVE_UNISTD_H)

check_include_file("io.h" DAV1D_CHK_IO_H)
dav1d_bool_to_01(DAV1D_CHK_IO_H DAV1D_HAVE_IO_H)

check_include_file("stdatomic.h" DAV1D_CHK_STDATOMIC_H)
set(DAV1D_COMPAT_INCLUDES)
if (NOT DAV1D_CHK_STDATOMIC_H)
    if (MSVC)
        list(APPEND DAV1D_COMPAT_INCLUDES "${DAV1D_SOURCE_DIR}/include/compat/msvc")
    else ()
        check_c_source_compiles("int main(void) { int v = 0; return __atomic_fetch_add(&v, 1, __ATOMIC_SEQ_CST); }" DAV1D_CHK_GCC_ATOMICS)
        if (DAV1D_CHK_GCC_ATOMICS)
            list(APPEND DAV1D_COMPAT_INCLUDES "${DAV1D_SOURCE_DIR}/include/compat/gcc")
        else ()
            message(FATAL_ERROR "Neither stdatomic.h nor GCC/MSVC atomics are available for dav1d")
        endif ()
    endif ()
endif ()

check_c_source_compiles("int x = _Generic(0, default: 0); int main(void) { return x; }" DAV1D_CHK_C11_GENERIC)
dav1d_bool_to_01(DAV1D_CHK_C11_GENERIC DAV1D_HAVE_C11_GENERIC)

# Symbol underscore prefix rule (matches dav1d/meson.build lines 527-531)
set(DAV1D_USE_PREFIX OFF)
if (APPLE OR (WIN32 AND DAV1D_ARCH_X86_32))
    set(DAV1D_USE_PREFIX ON)
endif ()

# ARM / AArch64 assembler & ISA extension probes (1:1 port of dav1d/meson.build lines 385-498)
set(DAV1D_HAVE_AS_FUNC 0)
set(DAV1D_HAVE_AS_ARCH_DIRECTIVE 0)
set(DAV1D_AS_ARCH_LEVEL "")
set(DAV1D_DEFINE_ARM_PIC OFF)
set(DAV1D_HAVE_AS_ARCHEXT_DOTPROD_DIRECTIVE 0)
set(DAV1D_HAVE_DOTPROD 0)
set(DAV1D_HAVE_AS_ARCHEXT_I8MM_DIRECTIVE 0)
set(DAV1D_HAVE_I8MM 0)
set(DAV1D_HAVE_AS_ARCHEXT_SVE_DIRECTIVE 0)
set(DAV1D_HAVE_SVE 0)
set(DAV1D_HAVE_AS_ARCHEXT_SVE2_DIRECTIVE 0)
set(DAV1D_HAVE_SVE2 0)

if (DAV1D_HAVE_ASM AND (DAV1D_ARCH_AARCH64 OR DAV1D_ARCH_ARM))
    enable_language(ASM)

    check_c_source_compiles("__asm__ (\".func meson_test\"); __asm__ (\".endfunc\"); int main(void) { return 0; }" DAV1D_CHK_AS_FUNC)
    dav1d_bool_to_01(DAV1D_CHK_AS_FUNC DAV1D_HAVE_AS_FUNC)

    check_c_source_compiles("
#if defined(PIC)
#error \"PIC already defined\"
#elif !(defined(__PIC__) || defined(__pic__))
#error \"no pic\"
#endif
int main(void) { return 0; }
" DAV1D_CHK_ARM_PIC)
    if (DAV1D_CHK_ARM_PIC)
        set(DAV1D_DEFINE_ARM_PIC ON)
    endif ()

    if (DAV1D_ARCH_AARCH64)
        check_c_source_compiles("__asm__ (\".arch armv8-a\"); int main(void) { return 0; }" DAV1D_CHK_AS_ARCH)
        dav1d_bool_to_01(DAV1D_CHK_AS_ARCH DAV1D_HAVE_AS_ARCH_DIRECTIVE)

        set(DAV1D_AS_ARCH_PREAMBLE "")
        if (DAV1D_HAVE_AS_ARCH_DIRECTIVE)
            set(DAV1D_AS_ARCH_LEVEL "armv8-a")
            foreach (CANDIDATE_ARCH IN ITEMS "armv8.2-a" "armv8.4-a" "armv8.6-a")
                string(MAKE_C_IDENTIFIER "DAV1D_CHK_ARCH_${CANDIDATE_ARCH}" ARCH_CHK_VAR)
                check_c_source_compiles("__asm__ (\".arch ${CANDIDATE_ARCH}\"); int main(void) { return 0; }" ${ARCH_CHK_VAR})
                if (${ARCH_CHK_VAR})
                    set(DAV1D_AS_ARCH_LEVEL "${CANDIDATE_ARCH}")
                endif ()
            endforeach ()

            string(MAKE_C_IDENTIFIER "DAV1D_CHK_ARCH_${DAV1D_AS_ARCH_LEVEL}_CRC" ARCH_CRC_CHK_VAR)
            check_c_source_compiles("__asm__ (\".arch ${DAV1D_AS_ARCH_LEVEL}+crc\"); int main(void) { return 0; }" ${ARCH_CRC_CHK_VAR})
            if (${ARCH_CRC_CHK_VAR})
                set(DAV1D_AS_ARCH_LEVEL "${DAV1D_AS_ARCH_LEVEL}+crc")
            endif ()

            set(DAV1D_AS_ARCH_PREAMBLE "__asm__ (\".arch ${DAV1D_AS_ARCH_LEVEL}\");")
        endif ()

        function(dav1d_probe_aarch64_ext ext_lower ext_upper sample_instr)
            check_c_source_compiles(
                    "${DAV1D_AS_ARCH_PREAMBLE} __asm__ (\".arch_extension ${ext_lower}\"); int main(void) { return 0; }"
                    DAV1D_CHK_ARCHEXT_${ext_upper}
            )
            if (DAV1D_CHK_ARCHEXT_${ext_upper})
                set(DAV1D_HAVE_AS_ARCHEXT_${ext_upper}_DIRECTIVE 1 PARENT_SCOPE)
                set(EXT_PREAMBLE "${DAV1D_AS_ARCH_PREAMBLE} __asm__ (\".arch_extension ${ext_lower}\");")
            else ()
                set(DAV1D_HAVE_AS_ARCHEXT_${ext_upper}_DIRECTIVE 0 PARENT_SCOPE)
                set(EXT_PREAMBLE "${DAV1D_AS_ARCH_PREAMBLE}")
            endif ()

            check_c_source_compiles(
                    "${EXT_PREAMBLE} __asm__ (\"${sample_instr}\"); int main(void) { return 0; }"
                    DAV1D_CHK_INSTR_${ext_upper}
            )
            if (DAV1D_CHK_INSTR_${ext_upper})
                set(DAV1D_HAVE_${ext_upper} 1 PARENT_SCOPE)
            else ()
                set(DAV1D_HAVE_${ext_upper} 0 PARENT_SCOPE)
            endif ()
        endfunction()

        dav1d_probe_aarch64_ext("dotprod" "DOTPROD" "udot v0.4s, v0.16b, v0.16b")
        dav1d_probe_aarch64_ext("i8mm" "I8MM" "usdot v0.4s, v0.16b, v0.16b")
        dav1d_probe_aarch64_ext("sve" "SVE" "whilelt p0.s, x0, x1")
        dav1d_probe_aarch64_ext("sve2" "SVE2" "sqrdmulh z0.s, z0.s, z0.s")
    endif ()
endif ()

# x86 / x86_64 NASM & VEX probes
set(DAV1D_FORCE_VEX_ENCODING 0)
if (DAV1D_ARCH_X86)
    check_c_source_compiles("
#ifndef __AVX__
#error \"no avx\"
#endif
int main(void) { return 0; }
" DAV1D_CHK_COMPILER_AVX)
    dav1d_bool_to_01(DAV1D_CHK_COMPILER_AVX DAV1D_FORCE_VEX_ENCODING)
endif ()

# Restore check state
set(CMAKE_REQUIRED_DEFINITIONS "${DAV1D_OLD_REQUIRED_DEFINITIONS}")
set(CMAKE_REQUIRED_LIBRARIES "${DAV1D_OLD_REQUIRED_LIBRARIES}")
set(CMAKE_TRY_COMPILE_TARGET_TYPE "${DAV1D_OLD_TRY_COMPILE_TARGET_TYPE}")

# Generate config.h and vcs_version.h (file(CONFIGURE) only updates timestamps when content changes)
set(DAV1D_GENERATED_DIR "${CMAKE_CURRENT_BINARY_DIR}/generated")
file(MAKE_DIRECTORY "${DAV1D_GENERATED_DIR}")

set(DAV1D_CONFIG_H_LINES
        "/* auto-generated by ext/dav1d-cmake */"
        "#pragma once"
        "#define CONFIG_8BPC 1"
        "#define CONFIG_16BPC 1"
        "#define HAVE_ASM ${DAV1D_HAVE_ASM}"
        "#define CONFIG_ASM_DEBUG 0"
        "#define TRIM_DSP_FUNCTIONS ${DAV1D_TRIM_DSP_FUNCTIONS}"
        "#define CONFIG_LOG 1"
        "#define ENDIANNESS_BIG ${DAV1D_ENDIANNESS_BIG}"
        "#define HAVE_CLOCK_GETTIME ${DAV1D_HAVE_CLOCK_GETTIME}"
        "#define HAVE_SIGACTION ${DAV1D_HAVE_SIGACTION}"
        "#define HAVE_POSIX_MEMALIGN ${DAV1D_HAVE_POSIX_MEMALIGN}"
        "#define HAVE_MEMALIGN ${DAV1D_HAVE_MEMALIGN}"
        "#define HAVE_ALIGNED_ALLOC ${DAV1D_HAVE_ALIGNED_ALLOC}"
        "#define HAVE_DLSYM ${DAV1D_HAVE_DLSYM}"
        "#define HAVE_SYS_TYPES_H ${DAV1D_HAVE_SYS_TYPES_H}"
        "#define HAVE_UNISTD_H ${DAV1D_HAVE_UNISTD_H}"
        "#define HAVE_IO_H ${DAV1D_HAVE_IO_H}"
        "#define HAVE_PTHREAD_NP_H ${DAV1D_HAVE_PTHREAD_NP_H}"
        "#define HAVE_GETAUXVAL ${DAV1D_HAVE_GETAUXVAL}"
        "#define HAVE_ELF_AUX_INFO ${DAV1D_HAVE_ELF_AUX_INFO}"
        "#define HAVE_PTHREAD_GETAFFINITY_NP ${DAV1D_HAVE_PTHREAD_GETAFFINITY_NP}"
        "#define HAVE_PTHREAD_SETAFFINITY_NP ${DAV1D_HAVE_PTHREAD_SETAFFINITY_NP}"
        "#define HAVE_PTHREAD_SETNAME_NP ${DAV1D_HAVE_PTHREAD_SETNAME_NP}"
        "#define HAVE_PTHREAD_SET_NAME_NP ${DAV1D_HAVE_PTHREAD_SET_NAME_NP}"
        "#define HAVE_C11_GENERIC ${DAV1D_HAVE_C11_GENERIC}"
        "#define ARCH_AARCH64 ${DAV1D_ARCH_AARCH64}"
        "#define ARCH_ARM ${DAV1D_ARCH_ARM}"
        "#define ARCH_X86 ${DAV1D_ARCH_X86}"
        "#define ARCH_X86_64 ${DAV1D_ARCH_X86_64}"
        "#define ARCH_X86_32 ${DAV1D_ARCH_X86_32}"
        "#define ARCH_PPC64LE 0"
        "#define ARCH_RISCV 0"
        "#define ARCH_RV32 0"
        "#define ARCH_RV64 0"
        "#define ARCH_LOONGARCH 0"
        "#define ARCH_LOONGARCH32 0"
        "#define ARCH_LOONGARCH64 0"
        "#define HAVE_AS_FUNC ${DAV1D_HAVE_AS_FUNC}"
        "#define HAVE_AS_ARCH_DIRECTIVE ${DAV1D_HAVE_AS_ARCH_DIRECTIVE}"
        "#define HAVE_AS_ARCHEXT_DOTPROD_DIRECTIVE ${DAV1D_HAVE_AS_ARCHEXT_DOTPROD_DIRECTIVE}"
        "#define HAVE_DOTPROD ${DAV1D_HAVE_DOTPROD}"
        "#define HAVE_AS_ARCHEXT_I8MM_DIRECTIVE ${DAV1D_HAVE_AS_ARCHEXT_I8MM_DIRECTIVE}"
        "#define HAVE_I8MM ${DAV1D_HAVE_I8MM}"
        "#define HAVE_AS_ARCHEXT_SVE_DIRECTIVE ${DAV1D_HAVE_AS_ARCHEXT_SVE_DIRECTIVE}"
        "#define HAVE_SVE ${DAV1D_HAVE_SVE}"
        "#define HAVE_AS_ARCHEXT_SVE2_DIRECTIVE ${DAV1D_HAVE_AS_ARCHEXT_SVE2_DIRECTIVE}"
        "#define HAVE_SVE2 ${DAV1D_HAVE_SVE2}"
)

if (WIN32)
    list(APPEND DAV1D_CONFIG_H_LINES
            "#ifndef _WIN32_WINNT"
            "#define _WIN32_WINNT 0x0601"
            "#endif"
            "#ifndef UNICODE"
            "#define UNICODE 1"
            "#endif"
            "#ifndef _UNICODE"
            "#define _UNICODE 1"
            "#endif"
            "#define __USE_MINGW_ANSI_STDIO 1"
            "#define _CRT_DECLARE_NONSTDC_NAMES 1"
    )
    if (DAV1D_WIN32_HAVE_FSEEKO)
        list(APPEND DAV1D_CONFIG_H_LINES "#define _FILE_OFFSET_BITS 64")
    else ()
        list(APPEND DAV1D_CONFIG_H_LINES
                "#define fseeko _fseeki64"
                "#define ftello _ftelli64"
        )
    endif ()
endif ()

if (DAV1D_DEFINE_ARM_PIC)
    list(APPEND DAV1D_CONFIG_H_LINES "#define PIC 3")
endif ()
if (DAV1D_HAVE_AS_ARCH_DIRECTIVE)
    list(APPEND DAV1D_CONFIG_H_LINES "#define AS_ARCH_LEVEL ${DAV1D_AS_ARCH_LEVEL}")
endif ()
if (DAV1D_USE_PREFIX)
    list(APPEND DAV1D_CONFIG_H_LINES "#define PREFIX 1")
endif ()

list(JOIN DAV1D_CONFIG_H_LINES "\n" DAV1D_CONFIG_H_CONTENT)
string(APPEND DAV1D_CONFIG_H_CONTENT "\n")
file(CONFIGURE OUTPUT "${DAV1D_GENERATED_DIR}/config.h" CONTENT "${DAV1D_CONFIG_H_CONTENT}" @ONLY)
file(CONFIGURE OUTPUT "${DAV1D_GENERATED_DIR}/vcs_version.h" CONTENT "/* auto-generated */\n#define DAV1D_VERSION \"${DAV1D_VERSION_STRING}\"\n" @ONLY)

# Compiler flags for C & ASM
if (CMAKE_SYSTEM_NAME STREQUAL "Linux")
    list(APPEND DAV1D_EXTRA_COMPILE_DEFS "_GNU_SOURCE")
endif ()

if (MSVC)
    list(APPEND DAV1D_EXTRA_COMPILE_OPTIONS /wd4028 /wd4090 /wd4996 /wd5287)
else ()
    foreach (FLAG IN ITEMS
            -Wno-missing-field-initializers
            -Wno-unused-parameter
            -fno-align-functions)
        string(MAKE_C_IDENTIFIER "DAV1D_HAS_FLAG_${FLAG}" FLAG_VAR)
        check_c_compiler_flag("${FLAG}" ${FLAG_VAR})
        if (${FLAG_VAR})
            list(APPEND DAV1D_EXTRA_COMPILE_OPTIONS "$<$<COMPILE_LANGUAGE:C>:${FLAG}>")
        endif ()
    endforeach ()
    if (DAV1D_ARCH_X86_32)
        list(APPEND DAV1D_EXTRA_COMPILE_OPTIONS "$<$<COMPILE_LANGUAGE:C>:-msse2>" "$<$<COMPILE_LANGUAGE:C>:-mfpmath=sse>")
    endif ()
endif ()

set(DAV1D_COMMON_INCLUDES
        "${DAV1D_GENERATED_DIR}"
        "${DAV1D_SOURCE_DIR}"
        "${DAV1D_SOURCE_DIR}/include/dav1d"
        "${DAV1D_SOURCE_DIR}/include"
        ${DAV1D_COMPAT_INCLUDES}
)

# Core sources (dav1d 1.5.5 src/meson.build)
set(DAV1D_CORE_SOURCES
        "${DAV1D_SOURCE_DIR}/src/cdf.c"
        "${DAV1D_SOURCE_DIR}/src/cpu.c"
        "${DAV1D_SOURCE_DIR}/src/ctx.c"
        "${DAV1D_SOURCE_DIR}/src/data.c"
        "${DAV1D_SOURCE_DIR}/src/decode.c"
        "${DAV1D_SOURCE_DIR}/src/dequant_tables.c"
        "${DAV1D_SOURCE_DIR}/src/getbits.c"
        "${DAV1D_SOURCE_DIR}/src/intra_edge.c"
        "${DAV1D_SOURCE_DIR}/src/itx_1d.c"
        "${DAV1D_SOURCE_DIR}/src/lf_mask.c"
        "${DAV1D_SOURCE_DIR}/src/lib.c"
        "${DAV1D_SOURCE_DIR}/src/log.c"
        "${DAV1D_SOURCE_DIR}/src/mem.c"
        "${DAV1D_SOURCE_DIR}/src/msac.c"
        "${DAV1D_SOURCE_DIR}/src/obu.c"
        "${DAV1D_SOURCE_DIR}/src/pal.c"
        "${DAV1D_SOURCE_DIR}/src/picture.c"
        "${DAV1D_SOURCE_DIR}/src/qm.c"
        "${DAV1D_SOURCE_DIR}/src/ref.c"
        "${DAV1D_SOURCE_DIR}/src/refmvs.c"
        "${DAV1D_SOURCE_DIR}/src/scan.c"
        "${DAV1D_SOURCE_DIR}/src/tables.c"
        "${DAV1D_SOURCE_DIR}/src/thread_task.c"
        "${DAV1D_SOURCE_DIR}/src/warpmv.c"
        "${DAV1D_SOURCE_DIR}/src/wedge.c"
)

if (WIN32)
    list(APPEND DAV1D_CORE_SOURCES "${DAV1D_SOURCE_DIR}/src/win32/thread.c")
endif ()

set(DAV1D_TMPL_SOURCES
        "${DAV1D_SOURCE_DIR}/src/cdef_apply_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/cdef_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/fg_apply_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/filmgrain_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/ipred_prepare_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/ipred_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/itx_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/lf_apply_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/loopfilter_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/looprestoration_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/lr_apply_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/mc_tmpl.c"
        "${DAV1D_SOURCE_DIR}/src/recon_tmpl.c"
)

set(DAV1D_ASM_OBJECTS)

if (DAV1D_HAVE_ASM)
    if (DAV1D_ARCH_AARCH64)
        list(APPEND DAV1D_CORE_SOURCES
                "${DAV1D_SOURCE_DIR}/src/arm/cpu.c"
                "${DAV1D_SOURCE_DIR}/src/arm/64/itx.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/lf_mask.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/looprestoration_common.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/msac.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/refmvs.S"
                # 8bpc
                "${DAV1D_SOURCE_DIR}/src/arm/64/cdef.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/filmgrain.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/ipred.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/loopfilter.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/looprestoration.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/mc.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/mc_dotprod.S"
                # 16bpc
                "${DAV1D_SOURCE_DIR}/src/arm/64/cdef16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/filmgrain16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/ipred16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/itx16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/loopfilter16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/looprestoration16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/mc16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/64/mc16_sve.S"
        )
    elseif (DAV1D_ARCH_ARM)
        list(APPEND DAV1D_CORE_SOURCES
                "${DAV1D_SOURCE_DIR}/src/arm/cpu.c"
                "${DAV1D_SOURCE_DIR}/src/arm/32/itx.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/looprestoration_common.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/msac.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/refmvs.S"
                # 8bpc
                "${DAV1D_SOURCE_DIR}/src/arm/32/cdef.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/filmgrain.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/ipred.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/loopfilter.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/looprestoration.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/mc.S"
                # 16bpc
                "${DAV1D_SOURCE_DIR}/src/arm/32/cdef16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/filmgrain16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/ipred16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/itx16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/loopfilter16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/looprestoration16.S"
                "${DAV1D_SOURCE_DIR}/src/arm/32/mc16.S"
        )
    elseif (DAV1D_ARCH_X86)
        list(APPEND DAV1D_CORE_SOURCES "${DAV1D_SOURCE_DIR}/src/x86/cpu.c")

        find_program(DAV1D_NASM_EXECUTABLE nasm)
        if (NOT DAV1D_NASM_EXECUTABLE)
            message(FATAL_ERROR
                    "NASM (>= 2.14) is required to build dav1d x86/x86_64 assembly when MILESTRO_ENABLE_AVIF=ON, "
                    "but 'nasm' was not found in PATH."
            )
        endif ()
        execute_process(
                COMMAND "${DAV1D_NASM_EXECUTABLE}" -v
                OUTPUT_VARIABLE DAV1D_NASM_VERSION_OUT
                OUTPUT_STRIP_TRAILING_WHITESPACE
                RESULT_VARIABLE DAV1D_NASM_VERSION_RES
        )
        if (NOT DAV1D_NASM_VERSION_RES EQUAL 0)
            message(FATAL_ERROR "Failed to run nasm -v (${DAV1D_NASM_EXECUTABLE})")
        endif ()
        if (DAV1D_NASM_VERSION_OUT MATCHES "version[ \t]+([0-9]+\\.[0-9]+(\\.[0-9]+)?)")
            set(DAV1D_NASM_VERSION "${CMAKE_MATCH_1}")
            if (DAV1D_NASM_VERSION VERSION_LESS "2.14")
                message(FATAL_ERROR "dav1d requires NASM >= 2.14 for AVX-512 assembly; found ${DAV1D_NASM_VERSION}")
            endif ()
        endif ()

        if (DAV1D_ARCH_X86_64 OR APPLE OR CMAKE_SYSTEM_NAME STREQUAL "Linux" OR ANDROID)
            set(DAV1D_STACK_ALIGNMENT 16)
        else ()
            set(DAV1D_STACK_ALIGNMENT 4)
        endif ()

        set(DAV1D_CONFIG_ASM_LINES
                "%define STACK_ALIGNMENT ${DAV1D_STACK_ALIGNMENT}"
                "%define private_prefix dav1d"
                "%define ARCH_X86_64 ${DAV1D_ARCH_X86_64}"
                "%define ARCH_X86_32 ${DAV1D_ARCH_X86_32}"
                "%define PIC 1"
                "%define FORCE_VEX_ENCODING ${DAV1D_FORCE_VEX_ENCODING}"
        )
        if (DAV1D_USE_PREFIX)
            list(APPEND DAV1D_CONFIG_ASM_LINES "%define PREFIX 1")
        endif ()
        list(JOIN DAV1D_CONFIG_ASM_LINES "\n" DAV1D_CONFIG_ASM_CONTENT)
        string(APPEND DAV1D_CONFIG_ASM_CONTENT "\n")
        file(CONFIGURE OUTPUT "${DAV1D_GENERATED_DIR}/config.asm" CONTENT "${DAV1D_CONFIG_ASM_CONTENT}" @ONLY)

        if (WIN32)
            set(DAV1D_NASM_FORMAT "win")
        elseif (APPLE)
            set(DAV1D_NASM_FORMAT "macho")
        else ()
            set(DAV1D_NASM_FORMAT "elf")
        endif ()
        if (DAV1D_ARCH_X86_64)
            string(APPEND DAV1D_NASM_FORMAT "64")
        else ()
            string(APPEND DAV1D_NASM_FORMAT "32")
        endif ()

        set(DAV1D_X86_ASM_SOURCES
                x86/cpuid.asm
                x86/lf_mask.asm
                x86/msac.asm
                x86/pal.asm
                x86/refmvs.asm
                x86/itx_avx512.asm
                x86/cdef_avx2.asm
                x86/cdef_avx512.asm
                x86/itx_avx2.asm
                x86/cdef_sse.asm
                x86/itx_sse.asm
                # 8bpc
                x86/filmgrain_avx512.asm
                x86/ipred_avx512.asm
                x86/loopfilter_avx512.asm
                x86/looprestoration_avx512.asm
                x86/mc_avx512.asm
                x86/filmgrain_avx2.asm
                x86/ipred_avx2.asm
                x86/loopfilter_avx2.asm
                x86/looprestoration_avx2.asm
                x86/mc_avx2.asm
                x86/filmgrain_sse.asm
                x86/ipred_sse.asm
                x86/loopfilter_sse.asm
                x86/looprestoration_sse.asm
                x86/mc_sse.asm
                # 16bpc
                x86/cdef16_avx512.asm
                x86/filmgrain16_avx512.asm
                x86/ipred16_avx512.asm
                x86/itx16_avx512.asm
                x86/loopfilter16_avx512.asm
                x86/looprestoration16_avx512.asm
                x86/mc16_avx512.asm
                x86/cdef16_avx2.asm
                x86/filmgrain16_avx2.asm
                x86/ipred16_avx2.asm
                x86/itx16_avx2.asm
                x86/loopfilter16_avx2.asm
                x86/looprestoration16_avx2.asm
                x86/mc16_avx2.asm
                x86/cdef16_sse.asm
                x86/filmgrain16_sse.asm
                x86/ipred16_sse.asm
                x86/itx16_sse.asm
                x86/loopfilter16_sse.asm
                x86/looprestoration16_sse.asm
                x86/mc16_sse.asm
        )

        set(DAV1D_NASM_OBJ_DIR "${CMAKE_CURRENT_BINARY_DIR}/nasm_objs")
        file(MAKE_DIRECTORY "${DAV1D_NASM_OBJ_DIR}")
        file(TO_CMAKE_PATH "${DAV1D_SOURCE_DIR}/src" DAV1D_NASM_SRC_INC)
        file(TO_CMAKE_PATH "${DAV1D_GENERATED_DIR}" DAV1D_NASM_GEN_INC)

        foreach (ASM_REL IN LISTS DAV1D_X86_ASM_SOURCES)
            get_filename_component(ASM_WE "${ASM_REL}" NAME_WE)
            set(ASM_SRC "${DAV1D_SOURCE_DIR}/src/${ASM_REL}")
            set(ASM_OBJ "${DAV1D_NASM_OBJ_DIR}/${ASM_WE}${CMAKE_C_OUTPUT_EXTENSION}")
            set(ASM_DEP "${DAV1D_NASM_OBJ_DIR}/${ASM_WE}.ndep")

            set(DAV1D_NASM_DEPFILE_ARGS)
            if (CMAKE_GENERATOR MATCHES "Ninja")
                set(DAV1D_NASM_DEPFILE_ARGS DEPFILE "${ASM_DEP}")
                set(DAV1D_NASM_MD_FLAGS -MD "${ASM_DEP}" -MQ "${ASM_OBJ}")
            else ()
                set(DAV1D_NASM_MD_FLAGS)
            endif ()

            add_custom_command(
                    OUTPUT "${ASM_OBJ}"
                    COMMAND "${DAV1D_NASM_EXECUTABLE}"
                            -f "${DAV1D_NASM_FORMAT}"
                            -I "${DAV1D_NASM_SRC_INC}/"
                            -I "${DAV1D_NASM_GEN_INC}/"
                            ${DAV1D_NASM_MD_FLAGS}
                            "${ASM_SRC}"
                            -o "${ASM_OBJ}"
                    DEPENDS
                            "${ASM_SRC}"
                            "${DAV1D_GENERATED_DIR}/config.asm"
                            "${DAV1D_SOURCE_DIR}/src/ext/x86/x86inc.asm"
                    ${DAV1D_NASM_DEPFILE_ARGS}
                    COMMENT "Assembling dav1d ${ASM_REL}"
                    VERBATIM
            )
            set_source_files_properties("${ASM_OBJ}" PROPERTIES EXTERNAL_OBJECT TRUE GENERATED TRUE)
            list(APPEND DAV1D_ASM_OBJECTS "${ASM_OBJ}")
        endforeach ()
    endif ()
endif ()

foreach (BITDEPTH IN ITEMS 8 16)
    add_library(dav1d_bitdepth_${BITDEPTH} OBJECT ${DAV1D_TMPL_SOURCES})
    target_include_directories(dav1d_bitdepth_${BITDEPTH} PRIVATE ${DAV1D_COMMON_INCLUDES})
    target_compile_definitions(dav1d_bitdepth_${BITDEPTH} PRIVATE
            "BITDEPTH=${BITDEPTH}"
            ${DAV1D_EXTRA_COMPILE_DEFS}
    )
    target_compile_options(dav1d_bitdepth_${BITDEPTH} PRIVATE ${DAV1D_EXTRA_COMPILE_OPTIONS})
    set_target_properties(dav1d_bitdepth_${BITDEPTH} PROPERTIES
            C_STANDARD 11
            C_VISIBILITY_PRESET hidden
            POSITION_INDEPENDENT_CODE ON
    )
endforeach ()

add_library(dav1d STATIC
        ${DAV1D_CORE_SOURCES}
        ${DAV1D_ASM_OBJECTS}
        $<TARGET_OBJECTS:dav1d_bitdepth_8>
        $<TARGET_OBJECTS:dav1d_bitdepth_16>
)
target_include_directories(dav1d
        PUBLIC
        "${DAV1D_SOURCE_DIR}/include"
        PRIVATE
        ${DAV1D_COMMON_INCLUDES}
)
target_compile_definitions(dav1d PRIVATE ${DAV1D_EXTRA_COMPILE_DEFS})
target_compile_options(dav1d PRIVATE
        ${DAV1D_EXTRA_COMPILE_OPTIONS}
        $<$<AND:$<COMPILE_LANGUAGE:ASM>,$<BOOL:${MSVC}>>:/clang:-x /clang:assembler-with-cpp>
)
if (DAV1D_PLATFORM_LIBS)
    target_link_libraries(dav1d PUBLIC ${DAV1D_PLATFORM_LIBS})
endif ()
set_target_properties(dav1d PROPERTIES
        C_STANDARD 11
        C_VISIBILITY_PRESET hidden
        POSITION_INDEPENDENT_CODE ON
)

# Expose dav1d::dav1d as an IMPORTED INTERFACE target (not ALIAS) so libavif can both detect it
# and safely call target_link_libraries(dav1d::dav1d INTERFACE ...) on Linux/Android.
if (NOT TARGET dav1d::dav1d)
    add_library(dav1d::dav1d INTERFACE IMPORTED GLOBAL)
    set_target_properties(dav1d::dav1d PROPERTIES AVIF_LOCAL ON)
    target_link_libraries(dav1d::dav1d INTERFACE dav1d)
endif ()

message(STATUS "dav1d ${DAV1D_VERSION_STRING}: arch=${DAV1D_TARGET_ARCH}, asm=${DAV1D_HAVE_ASM}, dotprod=${DAV1D_HAVE_DOTPROD}, i8mm=${DAV1D_HAVE_I8MM}, sve=${DAV1D_HAVE_SVE}, sve2=${DAV1D_HAVE_SVE2}")
