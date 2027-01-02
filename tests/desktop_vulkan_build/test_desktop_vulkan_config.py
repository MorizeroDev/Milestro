"""Dependency-free CMake policy tests for the desktop Vulkan backend switch.

Run: python tests/desktop_vulkan_build/test_desktop_vulkan_config.py
No Skia download, SDK, or initialized submodules are needed; the Windows branch
is exercised with a fake header tree.
"""
from pathlib import Path
import os
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]


class DesktopVulkanConfigTests(unittest.TestCase):
    def configure(self, enabled, windows=True, android=False, headers=None, apple=False, cache_dir=None,
                  compile_probe=False):
        """headers: None (absent), 'core' (vulkan_core.h only), 'no-platform' or 'full'.

        cache_dir: pass the header directory as MILESTRO_VULKAN_INCLUDE_DIR instead of
        VULKAN_SDK, which skips the header search.
        compile_probe: enable C++ so the module can compile `#include <vulkan/vulkan.h>`;
        headers='broken-chain' makes vulkan.h include a file that does not exist.
        """
        with tempfile.TemporaryDirectory(prefix="milestro-desktop-vulkan-") as directory:
            root = Path(directory)
            sdk = root / "sdk"
            if headers:
                (sdk / "include" / "vulkan").mkdir(parents=True)
                (sdk / "include" / "vulkan" / "vulkan_core.h").touch()
                vulkan = sdk / "include" / "vulkan"
                if headers in ("full", "no-platform", "vk-only"):
                    vulkan.joinpath("vulkan.h").write_text('#include "vulkan_core.h"\n')
                    vulkan.joinpath("vulkan_core.h").write_text('#include "vk_platform.h"\n')
                if headers == "broken-chain":
                    vulkan.joinpath("vulkan.h").write_text('#include "missing_header.h"\n')
                    vulkan.joinpath("vk_platform.h").touch()
                if headers == "full":
                    vulkan.joinpath("vk_platform.h").touch()
            setup = ""
            if windows:
                setup += "set(WIN32 TRUE)\n"
            if android:
                setup += "set(ANDROID TRUE)\n"
            if apple:
                setup += "set(APPLE TRUE)\n"
            (root / "CMakeLists.txt").write_text(f"""
cmake_minimum_required(VERSION 3.26)
project(DesktopVulkanContract LANGUAGES {"CXX" if compile_probe else "NONE"})
{setup}
set(CMAKE_FIND_USE_CMAKE_SYSTEM_PATH FALSE)
set(CMAKE_FIND_USE_SYSTEM_ENVIRONMENT_PATH FALSE)
set(PROJECT_PLATFORM_LIBRARIES)
set(MILESTRO_ENABLE_UNITY_VULKAN_RENDER OFF)
set(MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER {"ON" if enabled else "OFF"})
include("{(ROOT / 'cmake/MilestroDesktopVulkan.cmake').as_posix()}")
set(headers_target OFF)
if (TARGET milestro_vulkan_headers)
    set(headers_target ON)
endif ()
file(WRITE "${{CMAKE_BINARY_DIR}}/result.txt"
     "Vulkan=${{MILESTRO_ENABLE_UNITY_VULKAN_RENDER}}\\nLibs=${{PROJECT_PLATFORM_LIBRARIES}}\\nHeaders=${{headers_target}}\\n")
""", encoding="utf-8")
            env = dict(os.environ)
            env.pop("VULKAN_SDK", None)
            command = ["cmake", "-S", str(root), "-B", str(root / "build")]
            if headers and cache_dir:
                command.append(f"-DMILESTRO_VULKAN_INCLUDE_DIR={sdk / 'include'}")
            elif headers:
                env["VULKAN_SDK"] = str(sdk)
            result = subprocess.run(command, text=True, capture_output=True, env=env)
            values = {}
            output = root / "build" / "result.txt"
            if result.returncode == 0:
                values = dict(line.split("=", 1) for line in output.read_text().splitlines())
            return result, values

    def test_disabled_leaves_backend_off(self):
        result, values = self.configure(enabled=False)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(values, {"Vulkan": "OFF", "Libs": "", "Headers": "OFF"})

    def test_windows_uses_headers_only_and_never_the_import_library(self):
        result, values = self.configure(enabled=True, headers="full")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(values["Vulkan"], "ON")
        self.assertEqual(values["Libs"], "milestro_vulkan_headers")
        self.assertEqual(values["Headers"], "ON")
        self.assertNotIn("Vulkan::Vulkan", values["Libs"])

    def test_missing_headers_fail_instead_of_silently_disabling(self):
        result, _ = self.configure(enabled=True, headers=None)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Vulkan headers were not found", " ".join(result.stderr.split()))

    def test_incomplete_header_tree_fails(self):
        result, _ = self.configure(enabled=True, headers="core")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Vulkan headers were not found", " ".join(result.stderr.split()))

    def test_explicit_include_dir_must_hold_every_required_header(self):
        for headers in ("vk-only", "core", "no-platform"):
            with self.subTest(headers=headers):
                result, _ = self.configure(enabled=True, headers=headers, cache_dir=True)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("Vulkan headers were not found", " ".join(result.stderr.split()))

    def test_explicit_include_dir_with_complete_headers_is_accepted(self):
        result, values = self.configure(enabled=True, headers="full", cache_dir=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(values["Libs"], "milestro_vulkan_headers")

    def test_headers_must_compile_as_an_include_root(self):
        result, values = self.configure(enabled=True, headers="full", compile_probe=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(values["Libs"], "milestro_vulkan_headers")
        result, _ = self.configure(enabled=True, headers="broken-chain", compile_probe=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("does not compile", " ".join(result.stderr.split()))

    def test_apple_is_rejected(self):
        result, _ = self.configure(enabled=True, windows=False, apple=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Windows and Linux only", " ".join(result.stderr.split()))

    def test_android_is_left_to_its_own_module(self):
        result, values = self.configure(enabled=True, windows=False, android=True)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(values, {"Vulkan": "OFF", "Libs": "", "Headers": "OFF"})


if __name__ == "__main__":
    unittest.main()
