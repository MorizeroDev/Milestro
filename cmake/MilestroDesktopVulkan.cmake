# Resolves the optional desktop Unity Vulkan backend. Include it before Skia is
# configured: the Skia build reads MILESTRO_ENABLE_UNITY_VULKAN_RENDER, so the
# answer must be final by then. An explicit MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER=ON
# never falls back to "off" silently; a missing SDK stops the configure step.
#
# Sets MILESTRO_ENABLE_UNITY_VULKAN_RENDER and appends the Vulkan link target to
# PROJECT_PLATFORM_LIBRARIES. Requires PROJECT_PLATFORM_LIBRARIES to exist.
if (NOT MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER OR ANDROID)
    return()
endif ()

if (APPLE)
    message(FATAL_ERROR
            "MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER is supported on Windows and Linux only; "
            "Apple platforms render through Metal.")
endif ()

if (WIN32)
    # Windows needs only the headers. Every Vulkan entry point is resolved through
    # Unity's function table, so linking vulkan-1.lib would add a hard vulkan-1.dll
    # import and stop the plugin from loading on machines without a Vulkan loader.
    find_path(MILESTRO_VULKAN_INCLUDE_DIR
            NAMES vulkan/vulkan_core.h
            HINTS ENV VULKAN_SDK
            PATH_SUFFIXES include Include)
    # An explicit or cached MILESTRO_VULKAN_INCLUDE_DIR skips the search above, so
    # always check the files the backend includes in the final directory.
    set(MILESTRO_VULKAN_HEADERS_COMPLETE OFF)
    if (MILESTRO_VULKAN_INCLUDE_DIR)
        set(MILESTRO_VULKAN_HEADERS_COMPLETE ON)
        foreach (header vulkan.h vulkan_core.h vk_platform.h)
            if (NOT EXISTS "${MILESTRO_VULKAN_INCLUDE_DIR}/vulkan/${header}")
                set(MILESTRO_VULKAN_HEADERS_COMPLETE OFF)
            endif ()
        endforeach ()
    endif ()
    if (NOT MILESTRO_VULKAN_HEADERS_COMPLETE)
        message(FATAL_ERROR
                "MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER=ON but the Vulkan headers were not found "
                "(vulkan/vulkan.h, vulkan_core.h and vk_platform.h are required). "
                "Install the Vulkan SDK or Vulkan-Headers and set VULKAN_SDK, "
                "or pass -DMILESTRO_VULKAN_INCLUDE_DIR=<dir containing vulkan/vulkan.h>.")
    endif ()
    if (CMAKE_CXX_COMPILER_LOADED)
        # Prove the directory works as an include root, not just that files exist.
        include(CheckIncludeFileCXX)
        set(CMAKE_REQUIRED_INCLUDES "${MILESTRO_VULKAN_INCLUDE_DIR}")
        unset(MILESTRO_VULKAN_HEADERS_COMPILE CACHE)
        check_include_file_cxx("vulkan/vulkan.h" MILESTRO_VULKAN_HEADERS_COMPILE)
        unset(CMAKE_REQUIRED_INCLUDES)
        if (NOT MILESTRO_VULKAN_HEADERS_COMPILE)
            message(FATAL_ERROR
                    "MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER=ON but #include <vulkan/vulkan.h> does not "
                    "compile with MILESTRO_VULKAN_INCLUDE_DIR=${MILESTRO_VULKAN_INCLUDE_DIR}.")
        endif ()
    endif ()
    add_library(milestro_vulkan_headers INTERFACE)
    target_include_directories(milestro_vulkan_headers SYSTEM INTERFACE "${MILESTRO_VULKAN_INCLUDE_DIR}")
    list(APPEND PROJECT_PLATFORM_LIBRARIES milestro_vulkan_headers)
else ()
    find_package(Vulkan REQUIRED)
    list(APPEND PROJECT_PLATFORM_LIBRARIES Vulkan::Vulkan)
endif ()

set(MILESTRO_ENABLE_UNITY_VULKAN_RENDER ON)
message(STATUS "Milestro desktop Vulkan render backend enabled")
