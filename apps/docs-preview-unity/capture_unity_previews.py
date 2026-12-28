#!/usr/bin/env python3
"""Run Unity 6 batchmode captures for Milestro's Game-view documentation previews.

Stages the capture editor script and a temporary .ttf copy of the repository's
bundled LXGW WenKai OFL font into a complete Milestro Unity 6 project, imports
TMP Essential Resources if absent, runs MilestroDocsPreviewUnityCapture.Run
with a real graphics device (never -nographics), validates that every generated
PNG contains only IHDR/IDAT/IEND chunks, and removes all staged temporary files
from the Unity project afterwards.
"""

from __future__ import annotations

import argparse
import hashlib
import os
import shutil
import struct
import subprocess
import sys
import zlib
from pathlib import Path

STAGING_FOLDER_NAME = "__MilestroDocsPreviewCapture"
REPO_FONT_REL = Path("tests/data/font/霞鹜文楷-Regular.ttf.bytes")
STAGED_FONT_NAME = "LXGWWenKai-Regular.ttf"
CAPTURE_SCRIPT_REL = Path("apps/docs-preview-unity/Editor/MilestroDocsPreviewUnityCapture.cs")

EXPECTED_TARGETS = {
    "compare": [
        ("compare-tmp-vs-milestro-zh.png", 1200, 620),
        ("compare-tmp-vs-milestro.png", 1200, 620),
    ],
    "first-text": [
        ("preview-unity-game-first-text-zh.png", 1000, 380),
        ("preview-unity-game-first-text.png", 1000, 380),
    ],
}


def find_repo_root(start: Path) -> Path:
    cur = start.resolve()
    for candidate in (cur, *cur.parents):
        if (candidate / REPO_FONT_REL).is_file() and (candidate / CAPTURE_SCRIPT_REL).is_file():
            return candidate
    raise SystemExit(
        f"Could not locate Milestro repository root containing {REPO_FONT_REL}. "
        "Pass --repo-root <dir>."
    )


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def find_tmp_essential_package(project_dir: Path) -> Path | None:
    cache_dir = project_dir / "Library" / "PackageCache"
    if not cache_dir.is_dir():
        return None
    for pkg_dir in sorted(cache_dir.glob("com.unity.ugui*")):
        candidate = pkg_dir / "Package Resources" / "TMP Essential Resources.unitypackage"
        if candidate.is_file():
            return candidate
    return None


def verify_png(path: Path, expected_width: int, expected_height: int) -> tuple[int, str]:
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise RuntimeError(f"{path}: invalid PNG signature")

    pos = 8
    chunk_types: set[str] = set()
    idat = bytearray()
    width = height = bit_depth = color_type = 0

    while pos < len(data):
        if pos + 12 > len(data):
            raise RuntimeError(f"{path}: truncated PNG chunk header")
        length = struct.unpack(">I", data[pos : pos + 4])[0]
        ctype_bytes = data[pos + 4 : pos + 8]
        cdata = data[pos + 8 : pos + 8 + length]
        stored_crc = struct.unpack(">I", data[pos + 8 + length : pos + 12 + length])[0]
        computed_crc = zlib.crc32(ctype_bytes + cdata) & 0xFFFFFFFF
        if stored_crc != computed_crc:
            raise RuntimeError(f"{path}: CRC32 mismatch in chunk {ctype_bytes!r}")

        ctype = ctype_bytes.decode("ascii")
        chunk_types.add(ctype)
        if ctype == "IHDR":
            width, height, bit_depth, color_type = struct.unpack(">IIBB", cdata[:10])
        elif ctype == "IDAT":
            idat.extend(cdata)
        pos += 12 + length

    if chunk_types != {"IHDR", "IDAT", "IEND"}:
        raise RuntimeError(f"{path}: unexpected PNG chunks {sorted(chunk_types)}")
    if (width, height) != (expected_width, expected_height):
        raise RuntimeError(
            f"{path}: expected {expected_width}x{expected_height}, got {width}x{height}"
        )

    bpp = 4 if color_type == 6 else (3 if color_type == 2 else 0)
    if bit_depth != 8 or bpp == 0:
        raise RuntimeError(f"{path}: unexpected PNG bit_depth={bit_depth}, color_type={color_type}")
    raw = zlib.decompress(bytes(idat))
    expected_raw_len = height * (1 + width * bpp)
    if len(raw) != expected_raw_len:
        raise RuntimeError(f"{path}: decompressed length {len(raw)} != {expected_raw_len}")

    return len(data), hashlib.sha256(data).hexdigest()


def run_unity(cmd: list[str], env: dict[str, str], log_file: Path, label: str) -> None:
    print(f"[capture] Running Unity ({label})...", flush=True)
    result = subprocess.run(cmd, env=env, check=False)
    if result.returncode != 0:
        tail = ""
        if log_file.is_file():
            lines = log_file.read_text(encoding="utf-8", errors="replace").splitlines()
            tail = "\n".join(lines[-40:])
        raise RuntimeError(
            f"Unity ({label}) exited with code {result.returncode}. "
            f"See log: {log_file}\n{tail}"
        )


def remove_asset_and_meta(asset_path: Path) -> None:
    if asset_path.is_dir():
        shutil.rmtree(asset_path, ignore_errors=True)
    elif asset_path.exists():
        asset_path.unlink(missing_ok=True)
    meta_path = Path(str(asset_path) + ".meta")
    if meta_path.exists():
        meta_path.unlink(missing_ok=True)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Capture Milestro Unity 6 Game-view documentation screenshots."
    )
    parser.add_argument(
        "--unity",
        default=os.environ.get("UNITY_EDITOR_PATH", ""),
        help="Path to the Unity 6 Editor executable (or set UNITY_EDITOR_PATH).",
    )
    parser.add_argument(
        "--project",
        required=True,
        help="Path to a complete Milestro Unity 6 project (with libMilestro, icudtl.dat.bytes, Markdig.dll).",
    )
    parser.add_argument(
        "--repo-root",
        default="",
        help="Milestro repository root (auto-detected from script location by default).",
    )
    parser.add_argument(
        "--out",
        default="",
        help="Output directory for captured PNGs (default: <repo-root>/build/docs-preview-unity-out).",
    )
    parser.add_argument(
        "--only",
        choices=("all", "compare", "first-text"),
        default="all",
        help="Which capture group to render (default: all).",
    )
    parser.add_argument(
        "--keep-temp",
        action="store_true",
        help="Keep staged Assets/__MilestroDocsPreviewCapture and temporarily imported TMP resources for debugging.",
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()

    if not args.unity:
        raise SystemExit("Unity executable path is required: pass --unity <path> or set UNITY_EDITOR_PATH.")
    unity_exe = Path(args.unity)
    if not unity_exe.is_file():
        raise SystemExit(f"Unity executable not found: {unity_exe}")

    repo_root = Path(args.repo_root).resolve() if args.repo_root else find_repo_root(Path(__file__))
    project_dir = Path(args.project).resolve()
    assets_dir = project_dir / "Assets"
    if not assets_dir.is_dir():
        raise SystemExit(f"Unity project Assets/ directory not found: {assets_dir}")

    source_font = repo_root / REPO_FONT_REL
    capture_script = repo_root / CAPTURE_SCRIPT_REL
    if not source_font.is_file():
        raise SystemExit(f"Bundled OFL test font not found: {source_font}")
    if not capture_script.is_file():
        raise SystemExit(f"Capture editor script not found: {capture_script}")

    output_dir = (
        Path(args.out).resolve()
        if args.out
        else (repo_root / "build" / "docs-preview-unity-out").resolve()
    )
    output_dir.mkdir(parents=True, exist_ok=True)
    metadata_path = output_dir / "capture-metadata.txt"
    import_log = output_dir / "unity-import-tmp.log"
    capture_log = output_dir / "unity-capture.log"

    staging_dir = assets_dir / STAGING_FOLDER_NAME
    if staging_dir.exists():
        raise SystemExit(
            f"Refusing to overwrite existing staging folder: {staging_dir}. Remove it first."
        )

    tmp_resources_dir = assets_dir / "TextMesh Pro"
    need_compare = args.only in ("all", "compare")
    imported_tmp_resources = False

    try:
        (staging_dir / "Editor").mkdir(parents=True, exist_ok=False)
        staged_font = staging_dir / STAGED_FONT_NAME
        staged_script = staging_dir / "Editor" / capture_script.name
        shutil.copy2(source_font, staged_font)
        shutil.copy2(capture_script, staged_script)

        if sha256_file(source_font) != sha256_file(staged_font):
            raise RuntimeError("Staged font copy SHA-256 mismatch.")

        env = os.environ.copy()
        env["MILESTRO_DOCS_PREVIEW_REPO_ROOT"] = str(repo_root)
        env["MILESTRO_DOCS_PREVIEW_OUTPUT_DIR"] = str(output_dir)
        env["MILESTRO_DOCS_PREVIEW_TMP_FONT_ASSET"] = f"Assets/{STAGING_FOLDER_NAME}/{STAGED_FONT_NAME}"
        env["MILESTRO_DOCS_PREVIEW_METADATA_PATH"] = str(metadata_path)
        env["MILESTRO_DOCS_PREVIEW_ONLY"] = args.only

        if need_compare and not tmp_resources_dir.exists():
            tmp_package = find_tmp_essential_package(project_dir)
            if tmp_package is None:
                raise RuntimeError(
                    "Assets/TextMesh Pro is absent and TMP Essential Resources.unitypackage "
                    "was not found under Library/PackageCache/com.unity.ugui*."
                )
            imported_tmp_resources = True
            run_unity(
                [
                    str(unity_exe),
                    "-batchmode",
                    "-projectPath",
                    str(project_dir),
                    "-importPackage",
                    str(tmp_package),
                    "-quit",
                    "-logFile",
                    str(import_log),
                ],
                env=env,
                log_file=import_log,
                label="import TMP Essential Resources",
            )

        run_unity(
            [
                str(unity_exe),
                "-batchmode",
                "-projectPath",
                str(project_dir),
                "-executeMethod",
                "MilestroDocsPreviewUnityCapture.Run",
                "-logFile",
                str(capture_log),
            ],
            env=env,
            log_file=capture_log,
            label="capture screenshots",
        )

        expected: list[tuple[str, int, int]] = []
        if args.only in ("all", "compare"):
            expected.extend(EXPECTED_TARGETS["compare"])
        if args.only in ("all", "first-text"):
            expected.extend(EXPECTED_TARGETS["first-text"])

        for fname, width, height in expected:
            out_png = output_dir / fname
            if not out_png.is_file():
                raise RuntimeError(f"Expected output PNG was not created: {out_png}")
            size_bytes, digest = verify_png(out_png, width, height)
            print(f"[ok] {fname}: {width}x{height}, {size_bytes} bytes, sha256={digest[:12]}...")

        print(f"[capture] Metadata report: {metadata_path}")
        return 0
    finally:
        if not args.keep_temp:
            remove_asset_and_meta(staging_dir)
            if imported_tmp_resources:
                remove_asset_and_meta(tmp_resources_dir)


if __name__ == "__main__":
    sys.exit(main())
