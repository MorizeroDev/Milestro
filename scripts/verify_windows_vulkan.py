#!/usr/bin/env python3
"""Checks that a Windows build really contains the Vulkan backend and does not depend on vulkan-1.dll.

  verify_windows_vulkan.py build --build-dir build_native --skia-out build_native/ext/skia --nm llvm-nm
  verify_windows_vulkan.py dlls  --bin milestro-native-windows-amd64/bin [--dumpbin dumpbin]

`build` runs after configure/build: GN arguments, Vulkan compile units and Skia symbols.
`dlls` runs on the installed binaries: no regular (non-delay-load) vulkan-1.dll dependency.
"""
import argparse
from pathlib import Path
import re
import subprocess
import sys
from typing import Dict, Iterable, List, Set

REQUIRED_GN_ARGS = ("skia_use_direct3d", "skia_use_vulkan", "skia_use_vma")
VULKAN_SOURCES = (
    "MilestroUnityRenderVulkanBackend.cpp",
    "MilestroUnityRenderVulkanDirectAdapter.cpp",
    "MilestroUnityRenderVulkanStagingCopyAdapter.cpp",
)
VULKAN_DEFINE = "MILESTRO_ENABLE_UNITY_VULKAN_RENDER"
SKIA_SYMBOLS = (
    r"\bGrDirectContexts::MakeVulkan\b",
    r"\bGrBackend(?:Textures|RenderTargets)::MakeVk\b",
)
LOADER = "vulkan-1.dll"


class VerificationError(Exception):
    pass


def parse_gn_args(text: str) -> Dict[str, str]:
    values = {}
    for raw in text.splitlines():
        line = raw.split("#", 1)[0].strip()
        if "=" in line:
            key, value = line.split("=", 1)
            values[key.strip()] = value.strip()
    return values


def check_gn_args(text: str) -> None:
    values = parse_gn_args(text)
    missing = [name for name in REQUIRED_GN_ARGS if values.get(name) != "true"]
    if missing:
        raise VerificationError("Skia GN args are not true: " + ", ".join(missing))


def ninja_compile_blocks(ninja_text: str, source_name: str) -> List[str]:
    """Returns the rule text of every `build ...<source_name>.obj|o:` statement."""
    pattern = re.compile(r"build\s+\S*" + re.escape(source_name) + r"\.(?:obj|o):")
    blocks: List[str] = []
    lines = ninja_text.splitlines()
    for index, line in enumerate(lines):
        if not pattern.match(line):
            continue
        block = [line]
        for follower in lines[index + 1:]:
            if not follower[:1].isspace():
                break
            block.append(follower)
        blocks.append("\n".join(block))
    return blocks


def defines_vulkan_backend(block: str) -> bool:
    """True when the rule's own DEFINES assignment sets the backend macro; comments do not count."""
    define = re.compile(r"[-/]D" + VULKAN_DEFINE + r"(?:=1)?(?=\s|$)")
    return any(re.match(r"\s*DEFINES\s*=", line) and define.search(line) for line in block.splitlines()[1:])


def check_compile_units(ninja_text: str) -> None:
    for name in VULKAN_SOURCES:
        blocks = ninja_compile_blocks(ninja_text, name)
        if not blocks:
            raise VerificationError(f"{name} is not compiled in the build graph")
        if not all(defines_vulkan_backend(block) for block in blocks):
            raise VerificationError(f"{name} is compiled without {VULKAN_DEFINE}")


def check_skia_symbols(nm_text: str) -> None:
    missing = [pattern for pattern in SKIA_SYMBOLS if not re.search(pattern, nm_text)]
    if missing:
        raise VerificationError("Skia library lacks Vulkan symbols: " + ", ".join(missing))


DLL_LINE = re.compile(r"[\w.\-+]+\.dll", re.IGNORECASE)


def split_dumpbin_sections(output: str, headers: Dict[str, str]) -> Dict[str, Set[str]]:
    """Collects DLL names per section; `headers` maps a lowercase header line to a section name.

    A DLL name outside every known section means dumpbin printed something this parser
    does not understand (for example a localized header), which is an error rather than
    a silent pass.
    """
    result: Dict[str, Set[str]] = {name: set() for name in headers.values()}
    mode = None
    for line in output.splitlines():
        stripped = line.strip()
        lowered = stripped.lower()
        if lowered in headers:
            mode = headers[lowered]
        elif lowered == "summary" or stripped.endswith(":"):
            # A section title we do not know ends the current section, so DLL names
            # listed under it are reported instead of being attributed to the old one.
            mode = None
        elif DLL_LINE.fullmatch(stripped):
            if mode is None:
                raise VerificationError(f"unrecognized dumpbin output near {stripped!r}")
            result[mode].add(lowered)
    return result


DEPENDENTS_HEADERS = {
    "image has the following dependencies:": "regular",
    "image has the following delay load dependencies:": "delay",
}
IMPORTS_HEADERS = {
    "section contains the following imports:": "regular",
    "section contains the following delay load imports:": "delay",
}


def dumpbin_dependencies(output: str) -> Dict[str, Set[str]]:
    """Splits `dumpbin /dependents` output into regular and delay-load dependencies."""
    return split_dumpbin_sections(output, DEPENDENTS_HEADERS)


def dumpbin_imports(output: str) -> Dict[str, Set[str]]:
    """Splits `dumpbin /imports` output into regular and delay-load imported DLLs."""
    return split_dumpbin_sections(output, IMPORTS_HEADERS)


def check_no_loader_dependency(name: str, dependents_output: str, imports_output: str = "") -> None:
    if "image has the following dependencies:" not in dependents_output.lower():
        raise VerificationError(f"{name}: dumpbin /dependents output has no dependency list")
    regular = dumpbin_dependencies(dependents_output)["regular"]
    if imports_output:
        regular |= dumpbin_imports(imports_output)["regular"]
    if LOADER in regular:
        raise VerificationError(f"{name} has a regular import dependency on {LOADER}")


def run(command: List[str]) -> str:
    result = subprocess.run(command, text=True, capture_output=True, errors="replace")
    if result.returncode != 0:
        raise VerificationError(f"{' '.join(command)} failed: {result.stderr.strip()}")
    return result.stdout


def command_build(args) -> None:
    build_dir = Path(args.build_dir)
    cache = (build_dir / "CMakeCache.txt").read_text(encoding="utf-8", errors="replace")
    if not re.search(r"^MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER:BOOL=ON$", cache, re.MULTILINE):
        raise VerificationError("MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER is not ON in CMakeCache.txt")
    check_gn_args((Path(args.skia_out) / "args.gn").read_text(encoding="utf-8", errors="replace"))
    check_compile_units((build_dir / "build.ninja").read_text(encoding="utf-8", errors="replace"))
    library = next(iter(sorted(Path(args.skia_out).glob("skia.lib"))), None)
    if library is None:
        raise VerificationError(f"skia.lib was not found in {args.skia_out}")
    check_skia_symbols(run([args.nm, "--defined-only", "--demangle", str(library)]))


def command_dlls(args) -> None:
    dlls = sorted(Path(args.bin).glob("*.dll"))
    if not dlls:
        raise VerificationError(f"no DLLs found in {args.bin}")
    for dll in dlls:
        dependents = run([args.dumpbin, "/nologo", "/dependents", str(dll)])
        imports = run([args.dumpbin, "/nologo", "/imports", str(dll)])
        print(f"== {dll.name}\n{dependents}\n{imports}")
        check_no_loader_dependency(dll.name, dependents, imports)


def main(argv: Iterable[str] = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    build = sub.add_parser("build")
    build.add_argument("--build-dir", required=True)
    build.add_argument("--skia-out", required=True)
    build.add_argument("--nm", default="llvm-nm")
    build.set_defaults(func=command_build)
    dlls = sub.add_parser("dlls")
    dlls.add_argument("--bin", required=True)
    dlls.add_argument("--dumpbin", default="dumpbin")
    dlls.set_defaults(func=command_dlls)
    args = parser.parse_args(argv)
    try:
        args.func(args)
    except (VerificationError, OSError) as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1
    print("OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
