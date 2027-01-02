"""Unit tests for scripts/verify_windows_vulkan.py parsing (no Windows tools needed)."""
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import verify_windows_vulkan as verify  # noqa: E402

DEPENDENTS = """Dump of file libMilestro.dll

File Type: DLL

  Image has the following dependencies:

    KERNEL32.dll
    d3d11.dll
    {regular}

  Image has the following delay load dependencies:

    {delay}

  Summary

        1000 .data
"""


class VerifyWindowsVulkanTests(unittest.TestCase):
    def test_regular_and_delay_dependencies_are_separated(self):
        deps = verify.dumpbin_dependencies(DEPENDENTS.format(regular="dxgi.dll", delay="vulkan-1.dll"))
        self.assertEqual(deps["regular"], {"kernel32.dll", "d3d11.dll", "dxgi.dll"})
        self.assertEqual(deps["delay"], {"vulkan-1.dll"})

    def test_regular_loader_dependency_fails(self):
        with self.assertRaises(verify.VerificationError):
            verify.check_no_loader_dependency("libMilestro.dll", DEPENDENTS.format(regular="VULKAN-1.dll", delay="x.dll"))

    def test_clean_dll_passes(self):
        verify.check_no_loader_dependency("libMilestro.dll", DEPENDENTS.format(regular="dxgi.dll", delay="x.dll"))

    def test_gn_args_must_enable_all_three_backends(self):
        good = "skia_use_direct3d=true\nskia_use_vulkan = true\nskia_use_vma=true # note\n"
        verify.check_gn_args(good)
        with self.assertRaises(verify.VerificationError):
            verify.check_gn_args(good.replace("skia_use_vma=true", "skia_use_vma=false"))
        with self.assertRaises(verify.VerificationError):
            verify.check_gn_args("skia_use_direct3d=true\n")

    @staticmethod
    def ninja(define="-DMILESTRO_ENABLE_UNITY_VULKAN_RENDER", skip=None):
        text = "# MilestroUnityRenderVulkanBackend.cpp -DMILESTRO_ENABLE_UNITY_VULKAN_RENDER\n"
        for name in verify.VULKAN_SOURCES:
            if name == skip:
                continue
            text += (f"build CMakeFiles/Milestro.dir/src/unity_render/{name}.obj: CXX_COMPILER "
                     f"C$:/src/unity_render/{name} || order\n  DEFINES = {define} -DOTHER\n  FLAGS = /O2\n\n")
        return text

    def test_every_vulkan_source_must_compile_with_the_backend_define(self):
        verify.check_compile_units(self.ninja())
        verify.check_compile_units(self.ninja(define="/DMILESTRO_ENABLE_UNITY_VULKAN_RENDER=1"))
        with self.assertRaises(verify.VerificationError):
            verify.check_compile_units(self.ninja(skip=verify.VULKAN_SOURCES[1]))
        with self.assertRaises(verify.VerificationError):
            verify.check_compile_units(self.ninja(define="-DMILESTRO_ENABLE_UNITY_VULKAN_RENDER=0"))

    def test_comments_do_not_count_as_compile_units(self):
        only_comments = "# " + " ".join(verify.VULKAN_SOURCES) + " -DMILESTRO_ENABLE_UNITY_VULKAN_RENDER\n"
        with self.assertRaises(verify.VerificationError):
            verify.check_compile_units(only_comments)

    def test_skia_symbols_are_required_in_their_namespaces(self):
        verify.check_skia_symbols("GrDirectContexts::MakeVulkan\nGrBackendTextures::MakeVk\n")
        verify.check_skia_symbols("GrDirectContexts::MakeVulkan\nGrBackendRenderTargets::MakeVk\n")
        with self.assertRaises(verify.VerificationError):
            verify.check_skia_symbols("GrDirectContexts::MakeVulkan\n")
        with self.assertRaises(verify.VerificationError):
            verify.check_skia_symbols("Other::MakeVulkan\nOther::MakeVk\n")

    def test_unrecognized_dumpbin_output_is_an_error(self):
        localized = DEPENDENTS.format(regular="dxgi.dll", delay="x.dll").replace(
            "Image has the following dependencies:", "Abhaengigkeiten:")
        with self.assertRaises(verify.VerificationError):
            verify.check_no_loader_dependency("libMilestro.dll", localized)
        with self.assertRaises(verify.VerificationError):
            verify.dumpbin_dependencies("stray\n    VULKAN-1.dll\n")

    def test_unknown_section_title_ends_the_delay_load_section(self):
        imports = """Dump of file libMilestro.dll

  Section contains the following delay load imports:

    foo.dll

  Unknown regular imports:

    vulkan-1.dll
"""
        with self.assertRaises(verify.VerificationError):
            verify.dumpbin_imports(imports)
        dependents = DEPENDENTS.format(regular="dxgi.dll", delay="x.dll")
        with self.assertRaises(verify.VerificationError):
            verify.check_no_loader_dependency("a", dependents, imports)

    def test_ninja_comments_inside_a_rule_do_not_count(self):
        name = verify.VULKAN_SOURCES[0]
        text = (f"build CMakeFiles/Milestro.dir/src/{name}.obj: CXX src/{name}\n"
                "  # DEFINES = -DMILESTRO_ENABLE_UNITY_VULKAN_RENDER\n"
                "  # -DMILESTRO_ENABLE_UNITY_VULKAN_RENDER\n"
                "  DEFINES = -DOTHER\n\n")
        self.assertFalse(verify.defines_vulkan_backend(verify.ninja_compile_blocks(text, name)[0]))

    def test_imports_output_is_checked_for_regular_imports_only(self):
        imports = """Dump of file libMilestro.dll

  Section contains the following imports:

    KERNEL32.dll
    {regular}

  Section contains the following delay load imports:

    {delay}

  Summary
"""
        dependents = DEPENDENTS.format(regular="dxgi.dll", delay="x.dll")
        verify.check_no_loader_dependency("a", dependents, imports.format(regular="d3d11.dll", delay="vulkan-1.dll"))
        with self.assertRaises(verify.VerificationError):
            verify.check_no_loader_dependency("a", dependents, imports.format(regular="vulkan-1.dll", delay="x.dll"))


if __name__ == "__main__":
    unittest.main()
