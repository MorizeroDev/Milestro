#!/usr/bin/env python3
"""Collect and verify third-party license notices for Milestro release packages.

Subcommands:
  collect-native  Inspect an active Skia GN build output via `gn desc` and emit
                  a JSON manifest of Skia and all statically linked third-party
                  licenses for that target platform.
  generate        Merge native manifests (or pinned upstream Skia/submodule
                  revisions via `--fetch-pinned-skia`) with Milestro's packaged
                  dependencies to produce an aggregated THIRD-PARTY-NOTICES file.
  verify          Validate an aggregated THIRD-PARTY-NOTICES file and, when
                  requested, verify SIL OFL 1.1 license files for test fonts.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import os
import re
import subprocess
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Sequence, Tuple


SKIA_GN_TARGETS: Tuple[str, ...] = (
    "//:skia",
    "//third_party/harfbuzz:harfbuzz",
    "//modules/skshaper:skshaper",
    "//modules/svg:svg",
)

ALL_RELEASE_PLATFORMS: Tuple[str, ...] = (
    "android-arm64",
    "ios-arm64",
    "linux-amd64",
    "macos-arm64",
    "windows-amd64",
)

NON_WINDOWS_PLATFORMS: Tuple[str, ...] = (
    "android-arm64",
    "ios-arm64",
    "linux-amd64",
    "macos-arm64",
)

VULKAN_PLATFORMS: Tuple[str, ...] = (
    "android-arm64",
    "linux-amd64",
    "windows-amd64",
)

# Explicit license file selections for Skia third_party/externals/* directories.
# Entries with dual licenses (e.g. FreeType: FTL vs GPLv2) explicitly select the
# permissive license used by Milestro so incompatible alternatives are excluded.
SKIA_EXTERNAL_SPECS: Dict[str, Dict[str, object]] = {
    "brotli": {
        "name": "Brotli",
        "license_files": ["LICENSE"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "d3d12allocator": {
        "name": "D3D12 Memory Allocator",
        "license_files": ["LICENSE.txt", "NOTICES.txt"],
        "platforms": ("windows-amd64",),
    },
    "dng_sdk": {
        "name": "Adobe DNG SDK",
        "license_files": ["LICENSE", "NOTICE", "PATENTS"],
        "platforms": NON_WINDOWS_PLATFORMS,
    },
    "expat": {
        "name": "Expat",
        "license_files": ["COPYING"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "freetype": {
        "name": "FreeType (FreeType License)",
        "license_files": ["LICENSE.TXT", "docs/FTL.TXT"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "harfbuzz": {
        "name": "HarfBuzz",
        "license_files": ["COPYING"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "libjpeg-turbo": {
        "name": "libjpeg-turbo",
        "license_files": ["LICENSE.md", "README.ijg"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "libpng": {
        "name": "libpng",
        "license_files": ["LICENSE"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "libwebp": {
        "name": "libwebp",
        "license_files": ["COPYING", "PATENTS"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "piex": {
        "name": "PIEX (Preview Image Extractor)",
        "license_files": ["LICENSE"],
        "platforms": NON_WINDOWS_PLATFORMS,
    },
    "spirv-cross": {
        "name": "SPIRV-Cross",
        "license_files": ["LICENSE"],
        "platforms": ("windows-amd64",),
    },
    "vulkan-headers": {
        "name": "Khronos Vulkan Headers",
        "license_files": ["LICENSE.md", "LICENSES/Apache-2.0.txt"],
        "platforms": VULKAN_PLATFORMS,
    },
    "vulkanmemoryallocator": {
        "name": "Vulkan Memory Allocator",
        "license_files": ["LICENSE.txt"],
        "platforms": VULKAN_PLATFORMS,
    },
    "wuffs": {
        "name": "Wuffs",
        "license_files": ["LICENSE"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
    "zlib": {
        "name": "zlib (Chromium fork)",
        "license_files": ["LICENSE"],
        "platforms": ALL_RELEASE_PLATFORMS,
    },
}

# Fallback filename priority when a future Skia upgrade links a new external
# directory that is not listed in SKIA_EXTERNAL_SPECS.
GENERIC_LICENSE_NAMES: Tuple[str, ...] = (
    "LICENSE",
    "LICENSE.txt",
    "LICENSE.TXT",
    "LICENSE.md",
    "LICENSE.MIT",
    "COPYING",
    "COPYING.txt",
    "COPYING.TXT",
    "NOTICE",
    "NOTICE.txt",
    "NOTICES.txt",
    "PATENTS",
)


@dataclass(frozen=True)
class DirectComponentSpec:
    component_id: str
    name: str
    category: str
    submodule_path: str
    license_relpath: str
    platforms: Tuple[str, ...]
    avif_only: bool = False
    is_submodule: bool = True


DIRECT_COMPONENTS: Tuple[DirectComponentSpec, ...] = (
    DirectComponentSpec(
        component_id="milestro-skmodules",
        name="Skia Modules (skparagraph / skunicode)",
        category="direct",
        submodule_path="ext/skmodules",
        license_relpath="ext/skmodules/LICENSE",
        platforms=ALL_RELEASE_PLATFORMS,
        is_submodule=False,
    ),
    DirectComponentSpec(
        component_id="unity-plugin-api",
        name="Unity Native Plugin API",
        category="direct",
        submodule_path="ext/PluginAPI",
        license_relpath="ext/PluginAPI/LICENSE.md",
        platforms=ALL_RELEASE_PLATFORMS,
        is_submodule=False,
    ),
    DirectComponentSpec(
        component_id="icu",
        name="ICU (International Components for Unicode)",
        category="direct",
        submodule_path="ext/icu",
        license_relpath="ext/icu/LICENSE",
        platforms=ALL_RELEASE_PLATFORMS,
    ),
    DirectComponentSpec(
        component_id="spdlog",
        name="spdlog",
        category="direct",
        submodule_path="ext/spdlog",
        license_relpath="ext/spdlog/LICENSE",
        platforms=ALL_RELEASE_PLATFORMS,
    ),
    DirectComponentSpec(
        component_id="nlohmann-json",
        name="nlohmann/json",
        category="direct",
        submodule_path="ext/json",
        license_relpath="ext/json/LICENSE.MIT",
        platforms=ALL_RELEASE_PLATFORMS,
    ),
    DirectComponentSpec(
        component_id="markdig",
        name="Markdig",
        category="direct",
        submodule_path="ext/markdig",
        license_relpath="ext/markdig/license.txt",
        platforms=("managed-netstandard2.1",),
    ),
    DirectComponentSpec(
        component_id="libavif",
        name="libavif",
        category="direct-avif",
        submodule_path="ext/libavif",
        license_relpath="ext/libavif/LICENSE",
        platforms=ALL_RELEASE_PLATFORMS,
        avif_only=True,
    ),
    DirectComponentSpec(
        component_id="dav1d",
        name="dav1d",
        category="direct-avif",
        submodule_path="ext/dav1d",
        license_relpath="ext/dav1d/COPYING",
        platforms=ALL_RELEASE_PLATFORMS,
        avif_only=True,
    ),
    DirectComponentSpec(
        component_id="libyuv",
        name="libyuv",
        category="direct-avif",
        submodule_path="ext/libyuv",
        license_relpath="ext/libyuv/LICENSE",
        platforms=ALL_RELEASE_PLATFORMS,
        avif_only=True,
    ),
)

REQUIRED_VERIFY_IDS: Tuple[str, ...] = (
    "skia",
    "skia-skcms",
    "milestro-skmodules",
    "unity-plugin-api",
    "icu",
    "spdlog",
    "nlohmann-json",
    "markdig",
    "skia-ext-brotli",
    "skia-ext-d3d12allocator",
    "skia-ext-dng_sdk",
    "skia-ext-expat",
    "skia-ext-freetype",
    "skia-ext-harfbuzz",
    "skia-ext-libjpeg-turbo",
    "skia-ext-libpng",
    "skia-ext-libwebp",
    "skia-ext-piex",
    "skia-ext-spirv-cross",
    "skia-ext-vulkan-headers",
    "skia-ext-vulkanmemoryallocator",
    "skia-ext-wuffs",
    "skia-ext-zlib",
    "skia-vulkan-wrapper",
    "android-ndk-cpufeatures",
)

AVIF_VERIFY_IDS: Tuple[str, ...] = (
    "libavif",
    "dav1d",
    "libyuv",
)

ANDROID_NDK_CPUFEATURES_URL = (
    "https://android.googlesource.com/platform/ndk/+/refs/heads/main/"
    "sources/android/cpufeatures/cpu-features.c?format=TEXT"
)


class NoticeCollectionError(RuntimeError):
    """Raised when required license information cannot be collected or verified."""


def parse_bool(value: str) -> bool:
    normalized = value.strip().lower()
    if normalized in {"1", "true", "yes", "on"}:
        return True
    if normalized in {"0", "false", "no", "off"}:
        return False
    raise argparse.ArgumentTypeError(f"Expected a boolean value, got: {value!r}")


def normalize_text(text: str) -> str:
    normalized = text.replace("\r\n", "\n").replace("\r", "\n")
    lines = [line.rstrip() for line in normalized.split("\n")]
    return "\n".join(lines).strip()


def sha256_text(text: str) -> str:
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def read_nonempty_text(path: Path) -> str:
    if not path.is_file():
        raise NoticeCollectionError(f"Required license file is missing: {path}")
    text = normalize_text(path.read_text(encoding="utf-8", errors="replace"))
    if not text:
        raise NoticeCollectionError(f"Required license file is empty: {path}")
    return text


def make_license_entry(path_label: str, text: str) -> Dict[str, str]:
    normalized = normalize_text(text)
    if not normalized:
        raise NoticeCollectionError(f"License text is empty for {path_label}")
    return {
        "path": path_label,
        "sha256": sha256_text(normalized),
        "text": normalized,
    }


def deduplicate_license_entries(entries: Sequence[Dict[str, str]]) -> List[Dict[str, str]]:
    seen_hashes = set()
    unique: List[Dict[str, str]] = []
    for entry in entries:
        digest = entry["sha256"]
        if digest in seen_hashes:
            continue
        seen_hashes.add(digest)
        unique.append(entry)
    return unique


def git_rev_parse(repo_dir: Path) -> str:
    if not repo_dir.exists():
        return ""
    result = subprocess.run(
        ["git", "-C", str(repo_dir), "rev-parse", "HEAD"],
        check=False,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    if result.returncode == 0:
        return result.stdout.strip()
    return ""


def run_gn_desc(gn_exe: Path, skia_dir: Path, skia_out: Path, target: str, what: str, extra_args: Sequence[str] = ()) -> List[str]:
    cmd = [
        str(gn_exe),
        f"--root={skia_dir}",
        "desc",
        str(skia_out),
        target,
        what,
        *extra_args,
    ]
    result = subprocess.run(
        cmd,
        check=False,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    if result.returncode != 0:
        # `gn desc <target> sources` or `include_dirs` may return non-zero on
        # targets that do not define those attributes (e.g. `group` targets).
        if what in {"sources", "include_dirs"} and not extra_args:
            return []
        raise NoticeCollectionError(
            f"gn desc failed ({' '.join(cmd)}): {result.stderr.strip() or result.stdout.strip()}"
        )
    return [line.strip() for line in result.stdout.splitlines() if line.strip()]


def parse_args_gn(args_gn_path: Path) -> Dict[str, str]:
    values: Dict[str, str] = {}
    if not args_gn_path.is_file():
        return values
    for raw_line in args_gn_path.read_text(encoding="utf-8", errors="replace").splitlines():
        line = raw_line.split("#", 1)[0].strip()
        if not line or "=" not in line:
            continue
        key, raw_val = line.split("=", 1)
        key = key.strip()
        val = raw_val.strip()
        if len(val) >= 2 and val[0] == '"' and val[-1] == '"':
            val = val[1:-1]
        values[key] = val
    return values


def extract_c_comment_license(source_text: str, source_label: str) -> str:
    match = re.search(r"/\*(.*?)\*/", source_text, re.DOTALL)
    if not match:
        raise NoticeCollectionError(f"Could not find leading license comment in {source_label}")
    cleaned_lines: List[str] = []
    for line in match.group(1).splitlines():
        stripped = re.sub(r"^\s*\*\s?", "", line)
        cleaned_lines.append(stripped.rstrip())
    text = normalize_text("\n".join(cleaned_lines))
    if "Copyright" not in text:
        raise NoticeCollectionError(f"Leading comment in {source_label} does not contain a copyright notice")
    return text


def discover_external_license_files(ext_dir: Path, ext_name: str) -> List[Path]:
    if not ext_dir.is_dir():
        raise NoticeCollectionError(f"Linked Skia external directory is missing: {ext_dir}")

    spec = SKIA_EXTERNAL_SPECS.get(ext_name)
    if spec is not None:
        paths = [ext_dir / rel for rel in spec["license_files"]]
        for path in paths:
            if not path.is_file():
                raise NoticeCollectionError(
                    f"Expected license file missing for Skia external '{ext_name}': {path}"
                )
        return paths

    found: List[Path] = []
    existing_by_lower = {child.name.lower(): child for child in sorted(ext_dir.iterdir()) if child.is_file()}
    for candidate in GENERIC_LICENSE_NAMES:
        match = existing_by_lower.get(candidate.lower())
        if match is not None and match not in found:
            found.append(match)
    if not found:
        raise NoticeCollectionError(
            f"Linked Skia external '{ext_name}' at {ext_dir} has no recognized license file. "
            f"Add an explicit rule to SKIA_EXTERNAL_SPECS."
        )
    return found


def find_gn_executable(skia_dir: Path, explicit_gn: Optional[Path]) -> Path:
    if explicit_gn is not None:
        if not explicit_gn.is_file():
            raise NoticeCollectionError(f"Specified GN executable does not exist: {explicit_gn}")
        return explicit_gn
    candidates = [skia_dir / "bin" / "gn.exe", skia_dir / "bin" / "gn"] if os.name == "nt" else [
        skia_dir / "bin" / "gn",
        skia_dir / "bin" / "gn.exe",
    ]
    for candidate in candidates:
        if candidate.is_file():
            return candidate
    raise NoticeCollectionError(f"Skia GN executable not found under {skia_dir / 'bin'}")


def collect_native_components(
    platform: str,
    skia_dir: Path,
    skia_out: Path,
    gn_exe: Optional[Path] = None,
    android_ndk: Optional[Path] = None,
) -> Dict[str, object]:
    skia_dir = skia_dir.resolve()
    skia_out = skia_out.resolve()
    if not (skia_dir / "BUILD.gn").is_file():
        raise NoticeCollectionError(f"Not a valid Skia checkout (missing BUILD.gn): {skia_dir}")
    if not skia_out.is_dir():
        raise NoticeCollectionError(f"Skia GN output directory does not exist: {skia_out}")

    gn = find_gn_executable(skia_dir, gn_exe)
    gn_args = parse_args_gn(skia_out / "args.gn")

    all_dep_labels = set()
    external_names = set()
    uses_skcms = False
    uses_cpu_features = False
    uses_internal_vulkan = gn_args.get("skia_use_vulkan", "").lower() == "true"

    def scan_paths(paths: Iterable[str]) -> None:
        nonlocal uses_skcms, uses_internal_vulkan
        for raw_path in paths:
            normalized = raw_path.replace("\\", "/")
            ext_match = re.search(r"(?:^|/)third_party/externals/([^/]+)/?", normalized)
            if ext_match:
                external_names.add(ext_match.group(1))
            if "modules/skcms" in normalized:
                uses_skcms = True
            if "include/third_party/vulkan" in normalized:
                uses_internal_vulkan = True

    for root_target in SKIA_GN_TARGETS:
        deps = run_gn_desc(gn, skia_dir, skia_out, root_target, "deps", ("--all",))
        all_dep_labels.update(deps)
        scan_paths(run_gn_desc(gn, skia_dir, skia_out, root_target, "sources"))
        scan_paths(run_gn_desc(gn, skia_dir, skia_out, root_target, "include_dirs"))

    for label in sorted(all_dep_labels):
        if label.startswith("//modules/skcms"):
            uses_skcms = True
        if label.startswith("//third_party/cpu-features"):
            uses_cpu_features = True
        if (
            label.startswith("//third_party/")
            or label.startswith("//modules/skcms")
            or label.startswith("//src/gpu/vk/vulkanmemoryallocator")
        ):
            scan_paths([label])
            scan_paths(run_gn_desc(gn, skia_dir, skia_out, label, "sources"))
            scan_paths(run_gn_desc(gn, skia_dir, skia_out, label, "include_dirs"))

    # Skia links Milestro's own ext/icu (skia_use_icu=false), so ignore Skia's
    # unused third_party/externals/icu if only referenced transitively as a header search root.
    if gn_args.get("skia_use_icu", "").lower() == "false":
        external_names.discard("icu")

    if uses_internal_vulkan:
        external_names.add("vulkan-headers")

    skia_rev = git_rev_parse(skia_dir)
    components: List[Dict[str, object]] = []

    components.append(
        {
            "id": "skia",
            "name": "Skia",
            "category": "skia",
            "origin": "https://github.com/google/skia (ext/skia)",
            "revision": skia_rev,
            "platforms": [platform],
            "license_files": [
                make_license_entry("ext/skia/LICENSE", read_nonempty_text(skia_dir / "LICENSE"))
            ],
        }
    )

    if uses_skcms:
        components.append(
            {
                "id": "skia-skcms",
                "name": "skcms (Skia Color Management System)",
                "category": "skia-module",
                "origin": "https://github.com/google/skia (ext/skia/modules/skcms)",
                "revision": skia_rev,
                "platforms": [platform],
                "license_files": [
                    make_license_entry(
                        "ext/skia/modules/skcms/LICENSE",
                        read_nonempty_text(skia_dir / "modules" / "skcms" / "LICENSE"),
                    )
                ],
            }
        )

    if uses_internal_vulkan:
        components.append(
            {
                "id": "skia-vulkan-wrapper",
                "name": "Skia Internal Vulkan Headers Wrapper",
                "category": "skia-vendored",
                "origin": "https://github.com/google/skia (ext/skia/include/third_party/vulkan)",
                "revision": skia_rev,
                "platforms": [platform],
                "license_files": [
                    make_license_entry(
                        "ext/skia/include/third_party/vulkan/LICENSE",
                        read_nonempty_text(skia_dir / "include" / "third_party" / "vulkan" / "LICENSE"),
                    )
                ],
            }
        )

    for ext_name in sorted(external_names):
        ext_dir = skia_dir / "third_party" / "externals" / ext_name
        license_paths = discover_external_license_files(ext_dir, ext_name)
        entries = deduplicate_license_entries(
            [
                make_license_entry(
                    f"ext/skia/third_party/externals/{ext_name}/{p.relative_to(ext_dir).as_posix()}",
                    read_nonempty_text(p),
                )
                for p in license_paths
            ]
        )
        spec = SKIA_EXTERNAL_SPECS.get(ext_name)
        display_name = str(spec["name"]) if spec is not None else ext_name
        components.append(
            {
                "id": f"skia-ext-{ext_name}",
                "name": display_name,
                "category": "skia-external",
                "origin": f"ext/skia/third_party/externals/{ext_name}",
                "revision": git_rev_parse(ext_dir),
                "platforms": [platform],
                "license_files": entries,
            }
        )

    if uses_cpu_features:
        ndk_root = android_ndk
        if ndk_root is None and gn_args.get("ndk"):
            ndk_root = Path(gn_args["ndk"])
        if ndk_root is None:
            raise NoticeCollectionError(
                "Skia links //third_party/cpu-features, but neither --android-ndk nor args.gn `ndk` was provided."
            )
        cpu_features_c = ndk_root / "sources" / "android" / "cpufeatures" / "cpu-features.c"
        if not cpu_features_c.is_file():
            raise NoticeCollectionError(f"Android NDK cpufeatures source not found: {cpu_features_c}")
        license_text = extract_c_comment_license(
            cpu_features_c.read_text(encoding="utf-8", errors="replace"),
            str(cpu_features_c),
        )
        components.append(
            {
                "id": "android-ndk-cpufeatures",
                "name": "Android NDK cpufeatures",
                "category": "platform-runtime",
                "origin": "Android NDK (sources/android/cpufeatures/cpu-features.c)",
                "revision": "",
                "platforms": [platform],
                "license_files": [
                    make_license_entry("ndk/sources/android/cpufeatures/cpu-features.c", license_text)
                ],
            }
        )

    return {
        "schema_version": 1,
        "platform": platform,
        "skia_commit": skia_rev,
        "targets": list(SKIA_GN_TARGETS),
        "components": components,
    }


def http_get_text(url: str, *, retries: int = 4) -> str:
    last_error: Optional[Exception] = None
    for attempt in range(retries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "Milestro-Notices-Collector"})
            with urllib.request.urlopen(req, timeout=25) as response:
                return response.read().decode("utf-8", errors="replace")
        except (urllib.error.URLError, TimeoutError, OSError) as exc:
            last_error = exc
            if attempt + 1 < retries:
                time.sleep(1.5 * (attempt + 1))
    raise NoticeCollectionError(f"Failed to fetch {url}: {last_error}")


def fetch_upstream_file(repo_url: str, revision: str, relpath: str) -> str:
    url = repo_url.rstrip("/")
    if url.endswith(".git"):
        url = url[:-4]
    rel = relpath.lstrip("/")
    if "github.com/" in url:
        owner_repo = url.split("github.com/", 1)[1]
        raw_url = f"https://raw.githubusercontent.com/{owner_repo}/{revision}/{rel}"
        return http_get_text(raw_url)
    if ".googlesource.com/" in url:
        raw_b64 = http_get_text(f"{url}/+/{revision}/{rel}?format=TEXT")
        return base64.b64decode(raw_b64).decode("utf-8", errors="replace")
    raise NoticeCollectionError(f"Unsupported upstream host for pinned fetch: {repo_url}")


def parse_gitmodules(repo_root: Path) -> Dict[str, str]:
    gitmodules = repo_root / ".gitmodules"
    urls: Dict[str, str] = {}
    if not gitmodules.is_file():
        return urls
    current_path: Optional[str] = None
    for line in gitmodules.read_text(encoding="utf-8").splitlines():
        stripped = line.strip()
        if stripped.startswith("[submodule "):
            current_path = None
        elif stripped.startswith("path ="):
            current_path = stripped.split("=", 1)[1].strip()
        elif stripped.startswith("url =") and current_path:
            urls[current_path] = stripped.split("=", 1)[1].strip()
    return urls


def get_pinned_submodule_commits(repo_root: Path) -> Dict[str, str]:
    result = subprocess.run(
        ["git", "-C", str(repo_root), "ls-tree", "HEAD", "ext/"],
        check=False,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
    )
    commits: Dict[str, str] = {}
    if result.returncode != 0:
        return commits
    for line in result.stdout.splitlines():
        parts = line.split()
        if len(parts) >= 4 and parts[1] == "commit":
            commits[parts[3]] = parts[2]
    return commits


def parse_skia_commit(repo_root: Path) -> Tuple[str, str]:
    cmake_file = repo_root / "ext" / "skia-cmake" / "CMakeLists.txt"
    if not cmake_file.is_file():
        raise NoticeCollectionError(f"Missing Skia CMake wrapper: {cmake_file}")
    content = cmake_file.read_text(encoding="utf-8")
    url_match = re.search(r'set\s*\(\s*MILESTRO_SKIA_REPOSITORY_URL\s+"([^"]+)"', content)
    commit_match = re.search(r'set\s*\(\s*MILESTRO_SKIA_COMMIT\s+"([0-9a-fA-F]{40})"', content)
    if not url_match or not commit_match:
        raise NoticeCollectionError(f"Could not parse MILESTRO_SKIA_REPOSITORY_URL / MILESTRO_SKIA_COMMIT from {cmake_file}")
    return url_match.group(1), commit_match.group(1)


def parse_skia_vendor_meta(repo_root: Path) -> str:
    meta_file = repo_root / "ext" / "skmodules" / "vendor-meta"
    if not meta_file.is_file():
        return ""
    for line in meta_file.read_text(encoding="utf-8").splitlines():
        if line.startswith("source-commit:"):
            return line.split(":", 1)[1].strip()
    return ""


def parse_skia_deps_externals(deps_text: str) -> Dict[str, Tuple[str, str]]:
    externals: Dict[str, Tuple[str, str]] = {}
    pattern = re.compile(r'"third_party/externals/([^"]+)"\s*:\s*"([^"@]+)@([0-9a-fA-F]{40})"')
    for match in pattern.finditer(deps_text):
        externals[match.group(1)] = (match.group(2), match.group(3))
    return externals


def collect_pinned_skia_components(repo_root: Path) -> List[Dict[str, object]]:
    skia_url, skia_commit = parse_skia_commit(repo_root)
    deps_text = fetch_upstream_file(skia_url, skia_commit, "DEPS")
    deps_map = parse_skia_deps_externals(deps_text)

    components: List[Dict[str, object]] = [
        {
            "id": "skia",
            "name": "Skia",
            "category": "skia",
            "origin": f"{skia_url} (ext/skia)",
            "revision": skia_commit,
            "platforms": list(ALL_RELEASE_PLATFORMS),
            "license_files": [
                make_license_entry("ext/skia/LICENSE", fetch_upstream_file(skia_url, skia_commit, "LICENSE"))
            ],
        },
        {
            "id": "skia-skcms",
            "name": "skcms (Skia Color Management System)",
            "category": "skia-module",
            "origin": f"{skia_url} (ext/skia/modules/skcms)",
            "revision": skia_commit,
            "platforms": list(ALL_RELEASE_PLATFORMS),
            "license_files": [
                make_license_entry(
                    "ext/skia/modules/skcms/LICENSE",
                    fetch_upstream_file(skia_url, skia_commit, "modules/skcms/LICENSE"),
                )
            ],
        },
        {
            "id": "skia-vulkan-wrapper",
            "name": "Skia Internal Vulkan Headers Wrapper",
            "category": "skia-vendored",
            "origin": f"{skia_url} (ext/skia/include/third_party/vulkan)",
            "revision": skia_commit,
            "platforms": list(VULKAN_PLATFORMS),
            "license_files": [
                make_license_entry(
                    "ext/skia/include/third_party/vulkan/LICENSE",
                    fetch_upstream_file(skia_url, skia_commit, "include/third_party/vulkan/LICENSE"),
                )
            ],
        },
    ]

    for ext_name in sorted(SKIA_EXTERNAL_SPECS):
        if ext_name not in deps_map:
            raise NoticeCollectionError(f"Pinned Skia external '{ext_name}' not found in Skia DEPS @ {skia_commit}")
        ext_url, ext_rev = deps_map[ext_name]
        spec = SKIA_EXTERNAL_SPECS[ext_name]
        entries = deduplicate_license_entries(
            [
                make_license_entry(
                    f"ext/skia/third_party/externals/{ext_name}/{relpath}",
                    fetch_upstream_file(ext_url, ext_rev, relpath),
                )
                for relpath in spec["license_files"]
            ]
        )
        components.append(
            {
                "id": f"skia-ext-{ext_name}",
                "name": str(spec["name"]),
                "category": "skia-external",
                "origin": f"{ext_url} (ext/skia/third_party/externals/{ext_name})",
                "revision": ext_rev,
                "platforms": list(spec["platforms"]),
                "license_files": entries,
            }
        )

    cpu_src = base64.b64decode(http_get_text(ANDROID_NDK_CPUFEATURES_URL)).decode("utf-8", errors="replace")
    components.append(
        {
            "id": "android-ndk-cpufeatures",
            "name": "Android NDK cpufeatures",
            "category": "platform-runtime",
            "origin": "Android NDK (sources/android/cpufeatures/cpu-features.c)",
            "revision": "",
            "platforms": ["android-arm64"],
            "license_files": [
                make_license_entry(
                    "ndk/sources/android/cpufeatures/cpu-features.c",
                    extract_c_comment_license(cpu_src, ANDROID_NDK_CPUFEATURES_URL),
                )
            ],
        }
    )

    return components


def collect_direct_components(
    repo_root: Path,
    enable_avif: bool,
    markdig_license: Optional[Path] = None,
    allow_pinned_fetch: bool = False,
) -> List[Dict[str, object]]:
    submodule_urls = parse_gitmodules(repo_root)
    submodule_commits = get_pinned_submodule_commits(repo_root)
    skmodules_commit = parse_skia_vendor_meta(repo_root)

    components: List[Dict[str, object]] = []
    for spec in DIRECT_COMPONENTS:
        if spec.avif_only and not enable_avif:
            continue

        origin = submodule_urls.get(spec.submodule_path, spec.submodule_path)
        if spec.is_submodule:
            revision = git_rev_parse(repo_root / spec.submodule_path) or submodule_commits.get(spec.submodule_path, "")
        elif spec.component_id == "milestro-skmodules":
            revision = skmodules_commit
        else:
            revision = ""

        if spec.component_id == "markdig" and markdig_license is not None:
            text = read_nonempty_text(markdig_license)
            path_label = spec.license_relpath
        else:
            local_path = repo_root / spec.license_relpath
            if local_path.is_file():
                text = read_nonempty_text(local_path)
                path_label = spec.license_relpath
            elif allow_pinned_fetch and spec.is_submodule:
                repo_url = submodule_urls.get(spec.submodule_path)
                pinned_rev = submodule_commits.get(spec.submodule_path)
                if not repo_url or not pinned_rev:
                    raise NoticeCollectionError(
                        f"Cannot fetch pinned license for {spec.submodule_path}: missing URL or commit"
                    )
                inner_rel = Path(spec.license_relpath).relative_to(spec.submodule_path).as_posix()
                text = fetch_upstream_file(repo_url, pinned_rev, inner_rel)
                path_label = spec.license_relpath
                revision = pinned_rev
            else:
                raise NoticeCollectionError(
                    f"Required license file missing for '{spec.name}': {local_path}"
                )

        components.append(
            {
                "id": spec.component_id,
                "name": spec.name,
                "category": spec.category,
                "origin": f"{origin} ({spec.submodule_path})" if origin != spec.submodule_path else spec.submodule_path,
                "revision": revision,
                "platforms": list(spec.platforms),
                "license_files": [make_license_entry(path_label, text)],
            }
        )

    return components


def merge_components(component_lists: Sequence[Sequence[Dict[str, object]]]) -> List[Dict[str, object]]:
    merged: Dict[str, Dict[str, object]] = {}
    for components in component_lists:
        for comp in components:
            cid = str(comp["id"])
            if cid not in merged:
                merged[cid] = {
                    "id": cid,
                    "name": str(comp["name"]),
                    "category": str(comp["category"]),
                    "origin": str(comp["origin"]),
                    "revision": str(comp.get("revision", "")),
                    "platforms": sorted(set(str(p) for p in comp.get("platforms", []))),
                    "license_files": deduplicate_license_entries(list(comp["license_files"])),
                }
                continue

            existing = merged[cid]
            existing["platforms"] = sorted(
                set(existing["platforms"]) | set(str(p) for p in comp.get("platforms", []))
            )
            if not existing["revision"] and comp.get("revision"):
                existing["revision"] = str(comp["revision"])
            existing["license_files"] = deduplicate_license_entries(
                list(existing["license_files"]) + list(comp["license_files"])
            )

    category_order = {
        "direct": 0,
        "direct-avif": 1,
        "skia": 2,
        "skia-module": 3,
        "skia-vendored": 4,
        "skia-external": 5,
        "platform-runtime": 6,
    }
    return sorted(
        merged.values(),
        key=lambda item: (category_order.get(str(item["category"]), 99), str(item["name"]).lower(), str(item["id"])),
    )


def render_notices_document(components: Sequence[Dict[str, object]], *, enable_avif: bool) -> str:
    all_platforms = sorted({p for comp in components for p in comp.get("platforms", [])})
    lines: List[str] = [
        "THIRD-PARTY SOFTWARE NOTICES AND INFORMATION",
        "================================================================================",
        "",
        "Milestro incorporates or distributes the third-party open-source software",
        "components listed below in its prebuilt Unity plugin and demo packages.",
        "This file is generated by scripts/collect_third_party_notices.py.",
        "",
        f"AVIF support included: {'yes' if enable_avif else 'no'}",
        f"Platforms covered: {', '.join(all_platforms)}",
        "Note: Test fonts in the source repository under tests/data/font/ are not",
        "bundled in release packages and carry their own SIL Open Font License 1.1",
        "files alongside each font in the source tree.",
        "",
        "TABLE OF CONTENTS",
        "--------------------------------------------------------------------------------",
    ]

    for idx, comp in enumerate(components, 1):
        platforms = ", ".join(comp.get("platforms", []))
        lines.append(f"{idx:2d}. {comp['name']} [{comp['id']}] ({platforms})")

    lines.append("")

    for idx, comp in enumerate(components, 1):
        lines.extend(
            [
                "================================================================================",
                f"{idx}. {comp['name']}",
                f"Component-ID: {comp['id']}",
                f"Origin: {comp['origin']}",
            ]
        )
        lines.append(f"Platforms: {', '.join(comp.get('platforms', []))}")
        license_files = comp["license_files"]
        for file_idx, lfile in enumerate(license_files):
            if file_idx == 0:
                lines.append(f"License-Source: {lfile['path']}")
            else:
                lines.append(f"Additional-License-Source: {lfile['path']}")
        lines.append("--------------------------------------------------------------------------------")
        for file_idx, lfile in enumerate(license_files):
            if len(license_files) > 1:
                lines.append(f"--- {lfile['path']} ---")
                lines.append("")
            lines.append(str(lfile["text"]))
            lines.append("")

    return "\n".join(lines).rstrip() + "\n"


def font_license_stem(font_path: Path) -> str:
    name = font_path.name
    for suffix in (".otf.woff2.bytes", ".ttf.woff2.bytes", ".woff2.bytes", ".woff.bytes", ".ttf.bytes", ".otf.bytes", ".woff2", ".woff", ".ttf", ".otf"):
        if name.endswith(suffix):
            return name[: -len(suffix)]
    return font_path.stem


def verify_font_licenses(font_dir: Path) -> int:
    if not font_dir.is_dir():
        raise NoticeCollectionError(f"Font directory does not exist: {font_dir}")

    font_suffixes = (".ttf", ".otf", ".woff", ".woff2", ".ttf.bytes", ".otf.bytes", ".woff.bytes", ".woff2.bytes")
    fonts = sorted(
        p for p in font_dir.iterdir() if p.is_file() and p.name.lower().endswith(font_suffixes)
    )
    if not fonts:
        raise NoticeCollectionError(f"No font files found in {font_dir}")

    for font_path in fonts:
        stem = font_license_stem(font_path)
        license_path = font_dir / f"{stem}.LICENSE.txt"
        text = read_nonempty_text(license_path)
        if "SIL OPEN FONT LICENSE" not in text or "Version 1.1" not in text:
            raise NoticeCollectionError(
                f"Font license {license_path} does not contain SIL Open Font License Version 1.1 text"
            )
        if "Copyright" not in text and "COPYRIGHT" not in text:
            raise NoticeCollectionError(
                f"Font license {license_path} is missing a copyright notice"
            )
    return len(fonts)


def verify_notices_file(
    notices_path: Path,
    *,
    enable_avif: bool,
    check_fonts: Optional[Path] = None,
) -> Tuple[int, int]:
    text = read_nonempty_text(notices_path)
    sections = re.split(r"^={80}$", text, flags=re.MULTILINE)
    component_bodies: Dict[str, str] = {}
    for section in sections:
        id_match = re.search(r"^Component-ID:\s*(\S+)\s*$", section, flags=re.MULTILINE)
        if not id_match:
            continue
        cid = id_match.group(1)
        parts = re.split(r"^-{80}$", section, maxsplit=1, flags=re.MULTILINE)
        if len(parts) != 2 or not parts[1].strip():
            raise NoticeCollectionError(f"Component '{cid}' in {notices_path} has an empty license body")
        component_bodies[cid] = parts[1].strip()

    required = list(REQUIRED_VERIFY_IDS)
    if enable_avif:
        required.extend(AVIF_VERIFY_IDS)

    missing = [cid for cid in required if cid not in component_bodies]
    if missing:
        raise NoticeCollectionError(
            f"{notices_path} is missing required third-party component sections: {', '.join(missing)}"
        )

    if not enable_avif:
        unexpected_avif = [cid for cid in AVIF_VERIFY_IDS if cid in component_bodies]
        if unexpected_avif:
            raise NoticeCollectionError(
                f"{notices_path} unexpectedly includes AVIF components when enable_avif=false: {', '.join(unexpected_avif)}"
            )

    freetype_body = component_bodies["skia-ext-freetype"]
    if "The FreeType Project LICENSE" not in freetype_body:
        raise NoticeCollectionError("FreeType section is missing the FreeType License (FTL) text")
    if "GNU GENERAL PUBLIC LICENSE" in freetype_body:
        raise NoticeCollectionError("FreeType section must select FTL and must not include GPLv2 text")

    vk_headers_body = component_bodies["skia-ext-vulkan-headers"]
    if "Apache License" not in vk_headers_body:
        raise NoticeCollectionError("Khronos Vulkan Headers section is missing full Apache-2.0 license text")

    checked_fonts = 0
    if check_fonts is not None:
        checked_fonts = verify_font_licenses(check_fonts)

    return len(component_bodies), checked_fonts


def cmd_collect_native(args: argparse.Namespace) -> int:
    manifest = collect_native_components(
        platform=args.platform,
        skia_dir=args.skia_dir,
        skia_out=args.skia_out,
        gn_exe=args.gn,
        android_ndk=args.android_ndk,
    )
    output_path = args.output.resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(manifest, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    print(
        f"Collected {len(manifest['components'])} native third-party components "
        f"for {args.platform} -> {output_path}"
    )
    return 0


def cmd_generate(args: argparse.Namespace) -> int:
    repo_root = args.repo_root.resolve()
    enable_avif = args.enable_avif

    sources_specified = sum(
        1
        for flag in (
            bool(args.native_manifest),
            args.skia_dir is not None,
            args.fetch_pinned_skia,
        )
        if flag
    )
    if sources_specified == 0:
        raise NoticeCollectionError(
            "Specify one Skia notice source: --native-manifest, --skia-dir/--skia-out, or --fetch-pinned-skia."
        )

    component_lists: List[Sequence[Dict[str, object]]] = [
        collect_direct_components(
            repo_root=repo_root,
            enable_avif=enable_avif,
            markdig_license=args.markdig_license,
            allow_pinned_fetch=args.fetch_pinned_skia,
        )
    ]

    for manifest_path in args.native_manifest:
        if not manifest_path.is_file():
            raise NoticeCollectionError(f"Native notices manifest is missing: {manifest_path}")
        payload = json.loads(manifest_path.read_text(encoding="utf-8"))
        components = payload.get("components")
        if not isinstance(components, list) or not components:
            raise NoticeCollectionError(f"Native notices manifest has no components: {manifest_path}")
        component_lists.append(components)

    if args.skia_dir is not None:
        if args.skia_out is None:
            raise NoticeCollectionError("--skia-out is required when --skia-dir is provided")
        manifest = collect_native_components(
            platform=args.platform or "local",
            skia_dir=args.skia_dir,
            skia_out=args.skia_out,
            gn_exe=args.gn,
            android_ndk=args.android_ndk,
        )
        component_lists.append(manifest["components"])

    if args.fetch_pinned_skia:
        component_lists.append(collect_pinned_skia_components(repo_root))

    merged = merge_components(component_lists)
    document = render_notices_document(merged, enable_avif=enable_avif)

    output_path = args.output.resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(document, encoding="utf-8", newline="\n")
    print(f"Generated {output_path} with {len(merged)} third-party components ({len(document.encode('utf-8'))} bytes)")
    return 0


def cmd_verify(args: argparse.Namespace) -> int:
    component_count, font_count = verify_notices_file(
        args.notices,
        enable_avif=args.enable_avif,
        check_fonts=args.check_fonts,
    )
    font_msg = f" and {font_count} test font OFL 1.1 licenses" if args.check_fonts is not None else ""
    print(f"Verified {args.notices}: {component_count} third-party component sections{font_msg}")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Collect, aggregate, and verify third-party notices for Milestro."
    )
    subparsers = parser.add_subparsers(dest="command", required=True)

    p_native = subparsers.add_parser(
        "collect-native",
        help="Collect Skia and linked third-party licenses from a configured GN build.",
    )
    p_native.add_argument("--platform", required=True, help="Target platform identifier (e.g. linux-amd64).")
    p_native.add_argument("--skia-dir", type=Path, required=True, help="Path to Skia source checkout.")
    p_native.add_argument("--skia-out", type=Path, required=True, help="Path to Skia GN output directory.")
    p_native.add_argument("--gn", type=Path, default=None, help="Optional explicit path to gn executable.")
    p_native.add_argument("--android-ndk", type=Path, default=None, help="Android NDK root (for cpufeatures).")
    p_native.add_argument("--output", type=Path, required=True, help="Output JSON manifest path.")
    p_native.set_defaults(func=cmd_collect_native)

    p_gen = subparsers.add_parser(
        "generate",
        help="Generate aggregated THIRD-PARTY-NOTICES from direct dependencies and Skia notices.",
    )
    p_gen.add_argument("--repo-root", type=Path, default=Path(__file__).resolve().parents[1])
    p_gen.add_argument("--enable-avif", type=parse_bool, default=True)
    p_gen.add_argument("--markdig-license", type=Path, default=None)
    p_gen.add_argument("--native-manifest", type=Path, action="append", default=[])
    p_gen.add_argument("--skia-dir", type=Path, default=None)
    p_gen.add_argument("--skia-out", type=Path, default=None)
    p_gen.add_argument("--gn", type=Path, default=None)
    p_gen.add_argument("--android-ndk", type=Path, default=None)
    p_gen.add_argument("--platform", default="local")
    p_gen.add_argument("--fetch-pinned-skia", action="store_true")
    p_gen.add_argument("--output", type=Path, required=True)
    p_gen.set_defaults(func=cmd_generate)

    p_verify = subparsers.add_parser(
        "verify",
        help="Verify completeness of THIRD-PARTY-NOTICES and optional test font licenses.",
    )
    p_verify.add_argument("--notices", type=Path, required=True)
    p_verify.add_argument("--enable-avif", type=parse_bool, default=True)
    p_verify.add_argument("--check-fonts", type=Path, default=None)
    p_verify.set_defaults(func=cmd_verify)

    return parser


def main(argv: Optional[Sequence[str]] = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        return args.func(args)
    except NoticeCollectionError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
