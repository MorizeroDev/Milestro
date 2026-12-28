import importlib.util
import json
import os
import stat
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile


REPO_ROOT = Path(__file__).resolve().parents[1]

SPEC = importlib.util.spec_from_file_location(
    "collect_third_party_notices",
    REPO_ROOT / "scripts" / "collect_third_party_notices.py",
)
MODULE = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


def write_text(path: Path, content: str) -> Path:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(content, encoding="utf-8", newline="\n")
    return path


def create_mock_gn(path: Path, responses: dict) -> Path:
    script = (
        f"#!{sys.executable}\n"
        "import json, sys\n"
        f"RESPONSES = {json.dumps(responses)!r}\n"
        "DATA = json.loads(RESPONSES)\n"
        "args = sys.argv[1:]\n"
        "args = [a for a in args if not a.startswith('--root=')]\n"
        "assert args[0] == 'desc', args\n"
        "target = args[2]\n"
        "what = args[3]\n"
        "key = f'{target}|{what}'\n"
        "if key in DATA:\n"
        "    for line in DATA[key]:\n"
        "        print(line)\n"
        "    sys.exit(0)\n"
        "if what in ('sources', 'include_dirs'):\n"
        "    sys.exit(1)\n"
        "sys.exit(0)\n"
    )
    write_text(path, script)
    path.chmod(path.stat().st_mode | stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH)
    return path


def create_mock_repo(root: Path, *, include_avif: bool = True) -> Path:
    write_text(root / "LICENSE", "MIT License\nCopyright (c) 2024 Morizero\n")
    write_text(root / "ext/skmodules/LICENSE", "Copyright (c) 2011 Google Inc.\nBSD-3-Clause\n")
    write_text(root / "ext/skmodules/vendor-meta", "source-commit: deadbeef\n")
    write_text(root / "ext/PluginAPI/LICENSE.md", "Unity Native Plugin API copyright 2015 Unity Technologies ApS\n")
    write_text(root / "ext/icu/LICENSE", "UNICODE LICENSE V3\nCopyright Unicode, Inc.\n")
    write_text(root / "ext/spdlog/LICENSE", "The MIT License (MIT)\nCopyright (c) 2016 Gabi Melman.\n")
    write_text(root / "ext/json/LICENSE.MIT", "MIT License\nCopyright (c) 2013-2025 Niels Lohmann\n")
    write_text(root / "ext/markdig/license.txt", "Copyright (c) 2016-2026, Alexandre Mutel\nBSD-2-Clause\n")
    if include_avif:
        write_text(root / "ext/libavif/LICENSE", "Copyright 2019 Joe Drago.\nBSD-2-Clause\n")
        write_text(root / "ext/dav1d/COPYING", "Copyright 2018-2025 VideoLAN and dav1d authors.\nBSD-2-Clause\n")
        write_text(root / "ext/libyuv/LICENSE", "Copyright 2011 The LibYuv Project Authors.\nBSD-3-Clause\n")
    return root


class CollectNativeTests(unittest.TestCase):
    def test_collect_native_discovers_sources_headers_vulkan_and_android_cpufeatures(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            skia_dir = base / "ext" / "skia"
            skia_out = base / "build_native" / "ext" / "skia"
            ndk_dir = base / "ndk"

            write_text(skia_dir / "BUILD.gn", "# mock skia\n")
            write_text(skia_dir / "LICENSE", "Copyright (c) 2011 Google Inc. BSD-3-Clause\n")
            write_text(skia_dir / "modules/skcms/LICENSE", "Copyright (c) 2018 Google Inc. skcms BSD-3\n")
            write_text(skia_dir / "include/third_party/vulkan/LICENSE", "Copyright (c) 2018 Google Inc. Vulkan wrapper\n")
            write_text(skia_dir / "third_party/externals/freetype/LICENSE.TXT", "FREETYPE LICENSES\n")
            write_text(skia_dir / "third_party/externals/freetype/docs/FTL.TXT", "The FreeType Project LICENSE\n")
            write_text(skia_dir / "third_party/externals/freetype/docs/GPLv2.TXT", "GNU GENERAL PUBLIC LICENSE\n")
            write_text(skia_dir / "third_party/externals/harfbuzz/COPYING", "Copyright (c) 2010 Google, Inc.\nMIT\n")
            write_text(skia_dir / "third_party/externals/vulkanmemoryallocator/LICENSE.txt", "Copyright AMD VMA MIT\n")
            write_text(skia_dir / "third_party/externals/vulkan-headers/LICENSE.md", "Copyright Khronos\n")
            write_text(skia_dir / "third_party/externals/vulkan-headers/LICENSES/Apache-2.0.txt", "Apache License\nVersion 2.0\n")
            write_text(skia_dir / "third_party/externals/customlib/LICENSE", "Copyright CustomLib MIT\n")
            write_text(
                ndk_dir / "sources/android/cpufeatures/cpu-features.c",
                "/*\n * Copyright (C) 2010 The Android Open Source Project\n * BSD-2-Clause\n */\n#include <stdint.h>\n",
            )
            write_text(skia_out / "args.gn", 'skia_use_vulkan=true\nskia_use_icu=false\n')

            gn_exe = create_mock_gn(
                skia_dir / "bin" / "gn",
                {
                    "//:skia|deps": [
                        "//modules/skcms:skcms",
                        "//third_party/freetype2:freetype2",
                        "//third_party/cpu-features:cpu-features",
                        "//src/gpu/vk/vulkanmemoryallocator:vulkanmemoryallocator",
                        "//third_party/customlib:customlib",
                    ],
                    "//third_party/harfbuzz:harfbuzz|sources": [
                        "//third_party/externals/harfbuzz/src/hb-shape.cc",
                    ],
                    "//modules/skshaper:skshaper|deps": ["//:skia"],
                    "//modules/svg:svg|deps": ["//:skia"],
                    "//third_party/freetype2:freetype2|sources": [
                        "//third_party/externals/freetype/src/base/ftbase.c",
                    ],
                    "//src/gpu/vk/vulkanmemoryallocator:vulkanmemoryallocator|include_dirs": [
                        "//third_party/externals/vulkanmemoryallocator/include/",
                        "//include/third_party/vulkan/",
                    ],
                    "//third_party/customlib:customlib|sources": [
                        "//third_party/externals/customlib/src/lib.c",
                    ],
                },
            )

            manifest = MODULE.collect_native_components(
                platform="android-arm64",
                skia_dir=skia_dir,
                skia_out=skia_out,
                gn_exe=gn_exe,
                android_ndk=ndk_dir,
            )

            by_id = {c["id"]: c for c in manifest["components"]}
            self.assertIn("skia", by_id)
            self.assertIn("skia-skcms", by_id)
            self.assertIn("skia-vulkan-wrapper", by_id)
            self.assertIn("skia-ext-freetype", by_id)
            self.assertIn("skia-ext-harfbuzz", by_id)
            self.assertIn("skia-ext-vulkanmemoryallocator", by_id)
            self.assertIn("skia-ext-vulkan-headers", by_id)
            self.assertIn("skia-ext-customlib", by_id)
            self.assertIn("android-ndk-cpufeatures", by_id)

            ft_texts = "\n".join(entry["text"] for entry in by_id["skia-ext-freetype"]["license_files"])
            self.assertIn("The FreeType Project LICENSE", ft_texts)
            self.assertNotIn("GNU GENERAL PUBLIC LICENSE", ft_texts)

    def test_collect_native_fails_fast_when_linked_external_has_no_license(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            skia_dir = base / "ext" / "skia"
            skia_out = base / "build_native" / "ext" / "skia"
            write_text(skia_dir / "BUILD.gn", "# mock\n")
            write_text(skia_dir / "LICENSE", "Copyright Google\n")
            (skia_dir / "third_party/externals/unlicensed_dep").mkdir(parents=True)
            skia_out.mkdir(parents=True)
            gn_exe = create_mock_gn(
                skia_dir / "bin" / "gn",
                {
                    "//:skia|deps": ["//third_party/unlicensed_dep:unlicensed_dep"],
                    "//modules/skshaper:skshaper|deps": [],
                    "//modules/svg:svg|deps": [],
                    "//third_party/unlicensed_dep:unlicensed_dep|sources": [
                        "//third_party/externals/unlicensed_dep/foo.c",
                    ],
                },
            )
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "no recognized license file"):
                MODULE.collect_native_components(
                    platform="linux-amd64",
                    skia_dir=skia_dir,
                    skia_out=skia_out,
                    gn_exe=gn_exe,
                )

    def test_collect_native_fails_fast_when_cpu_features_missing_ndk(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            skia_dir = base / "ext" / "skia"
            skia_out = base / "build_native" / "ext" / "skia"
            write_text(skia_dir / "BUILD.gn", "# mock\n")
            write_text(skia_dir / "LICENSE", "Copyright Google\n")
            skia_out.mkdir(parents=True)
            gn_exe = create_mock_gn(
                skia_dir / "bin" / "gn",
                {
                    "//:skia|deps": ["//third_party/cpu-features:cpu-features"],
                    "//modules/skshaper:skshaper|deps": [],
                    "//modules/svg:svg|deps": [],
                },
            )
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "cpu-features"):
                MODULE.collect_native_components(
                    platform="android-arm64",
                    skia_dir=skia_dir,
                    skia_out=skia_out,
                    gn_exe=gn_exe,
                )


class GenerateAndVerifyTests(unittest.TestCase):
    def test_generate_merges_manifests_and_respects_enable_avif(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            repo = create_mock_repo(base / "repo", include_avif=True)
            m1 = base / "linux.json"
            m2 = base / "windows.json"
            write_text(
                m1,
                json.dumps(
                    {
                        "schema_version": 1,
                        "platform": "linux-amd64",
                        "components": [
                            {
                                "id": "skia",
                                "name": "Skia",
                                "category": "skia",
                                "origin": "ext/skia",
                                "revision": "abc123",
                                "platforms": ["linux-amd64"],
                                "license_files": [MODULE.make_license_entry("ext/skia/LICENSE", "Copyright Google")],
                            }
                        ],
                    }
                ),
            )
            write_text(
                m2,
                json.dumps(
                    {
                        "schema_version": 1,
                        "platform": "windows-amd64",
                        "components": [
                            {
                                "id": "skia",
                                "name": "Skia",
                                "category": "skia",
                                "origin": "ext/skia",
                                "revision": "abc123",
                                "platforms": ["windows-amd64"],
                                "license_files": [MODULE.make_license_entry("ext/skia/LICENSE", "Copyright Google")],
                            },
                            {
                                "id": "skia-ext-d3d12allocator",
                                "name": "D3D12 Memory Allocator",
                                "category": "skia-external",
                                "origin": "ext/skia/third_party/externals/d3d12allocator",
                                "revision": "def456",
                                "platforms": ["windows-amd64"],
                                "license_files": [MODULE.make_license_entry("LICENSE.txt", "Copyright AMD")],
                            },
                        ],
                    }
                ),
            )

            out_avif_on = base / "NOTICES-avif-on"
            rc = MODULE.main(
                [
                    "generate",
                    "--repo-root",
                    str(repo),
                    "--enable-avif",
                    "true",
                    "--native-manifest",
                    str(m1),
                    "--native-manifest",
                    str(m2),
                    "--output",
                    str(out_avif_on),
                ]
            )
            self.assertEqual(rc, 0)
            text_on = out_avif_on.read_text(encoding="utf-8")
            self.assertIn("Platforms: linux-amd64, windows-amd64", text_on)
            self.assertIn("Component-ID: libavif", text_on)
            self.assertIn("Component-ID: dav1d", text_on)
            self.assertIn("Component-ID: libyuv", text_on)
            self.assertIn("Component-ID: skia-ext-d3d12allocator", text_on)
            self.assertNotIn("Revision:", text_on)
            self.assertNotIn("abc123", text_on)
            self.assertNotIn("def456", text_on)
            self.assertNotIn("deadbeef", text_on)

            out_avif_off = base / "NOTICES-avif-off"
            rc = MODULE.main(
                [
                    "generate",
                    "--repo-root",
                    str(repo),
                    "--enable-avif",
                    "false",
                    "--native-manifest",
                    str(m1),
                    "--output",
                    str(out_avif_off),
                ]
            )
            self.assertEqual(rc, 0)
            text_off = out_avif_off.read_text(encoding="utf-8")
            self.assertNotIn("Component-ID: libavif", text_off)
            self.assertNotIn("Component-ID: dav1d", text_off)
            self.assertNotIn("Component-ID: libyuv", text_off)

    def test_verify_real_repo_notices_and_test_fonts(self):
        notices = REPO_ROOT / "THIRD-PARTY-NOTICES"
        font_dir = REPO_ROOT / "tests" / "data" / "font"
        component_count, font_count = MODULE.verify_notices_file(
            notices,
            enable_avif=True,
            check_fonts=font_dir,
        )
        self.assertGreaterEqual(component_count, 28)
        self.assertEqual(font_count, 5)
        notices_text = notices.read_text(encoding="utf-8")
        self.assertNotIn("\nRevision:", notices_text)
        self.assertNotRegex(notices_text, r"\] @ [0-9a-f]{7,}")

    def test_verify_fonts_fails_when_license_missing(self):
        with tempfile.TemporaryDirectory() as tmp:
            font_dir = Path(tmp)
            write_text(font_dir / "ExampleFont.ttf", "fake font")
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "ExampleFont.LICENSE.txt"):
                MODULE.verify_font_licenses(font_dir)

    def test_verify_notices_rejects_gpl_freetype_and_unexpected_avif(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            real_text = (REPO_ROOT / "THIRD-PARTY-NOTICES").read_text(encoding="utf-8")

            gpl_notices = write_text(
                base / "NOTICES-gpl",
                real_text.replace("The FreeType Project LICENSE", "GNU GENERAL PUBLIC LICENSE"),
            )
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "FreeType"):
                MODULE.verify_notices_file(gpl_notices, enable_avif=True)

            # Real repo notices include AVIF, so verifying with enable_avif=False must fail.
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "unexpectedly includes AVIF"):
                MODULE.verify_notices_file(REPO_ROOT / "THIRD-PARTY-NOTICES", enable_avif=False)

            missing_notice = write_text(
                base / "NOTICES-missing",
                real_text.replace("Component-ID: markdig", "Component-ID: removed-markdig"),
            )
            with self.assertRaisesRegex(MODULE.NoticeCollectionError, "markdig"):
                MODULE.verify_notices_file(missing_notice, enable_avif=True)

    def test_package_unity_demo_includes_license_and_third_party_notices(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            plugins_dir = base / "unity-plugins"
            write_text(plugins_dir / "LICENSE", "MIT License\n")
            write_text(plugins_dir / "THIRD-PARTY-NOTICES", "THIRD-PARTY SOFTWARE NOTICES\n")
            write_text(plugins_dir / "Milestro/Placeholder.txt", "ok\n")
            write_text(plugins_dir / "Resources/Milestro/icudtl.dat.bytes", "icu\n")
            custom_notices = write_text(base / "CI-THIRD-PARTY-NOTICES", "CI GENERATED NOTICES\n")
            out_zip = base / "milestro-unity-demo.zip"

            subprocess.run(
                [
                    sys.executable,
                    str(REPO_ROOT / "scripts" / "package_unity_demo.py"),
                    "--plugins",
                    str(plugins_dir),
                    "--notices",
                    str(custom_notices),
                    "--output",
                    str(out_zip),
                    "--revision",
                    "test-sha",
                ],
                check=True,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
            )

            with ZipFile(out_zip, "r") as zf:
                names = set(zf.namelist())
                self.assertIn("milestro-unity-demo/LICENSE", names)
                self.assertIn("milestro-unity-demo/THIRD-PARTY-NOTICES", names)
                self.assertIn("milestro-unity-demo/Assets/Plugins/Milestro/LICENSE", names)
                self.assertIn("milestro-unity-demo/Assets/Plugins/Milestro/THIRD-PARTY-NOTICES", names)
                self.assertEqual(
                    zf.read("milestro-unity-demo/THIRD-PARTY-NOTICES").decode("utf-8"),
                    "CI GENERATED NOTICES\n",
                )


if __name__ == "__main__":
    unittest.main()
