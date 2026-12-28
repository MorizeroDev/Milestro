#!/usr/bin/env python3
"""Assemble transparent lossless Animated WebP headers from C#-rendered PNG frames.

Uses Python standard library only. Requires `ffmpeg` with the `libwebp_anim`
encoder on PATH (or passed via --ffmpeg); checked only when this script runs.
"""

from __future__ import annotations

import argparse
import pathlib
import shutil
import struct
import subprocess
import sys

VARIANTS = (
    ("zh-light", "hero-typewriter-zh-light.webp"),
    ("zh-dark", "hero-typewriter-zh-dark.webp"),
    ("en-light", "hero-typewriter-en-light.webp"),
    ("en-dark", "hero-typewriter-en-dark.webp"),
)


def parse_meta(meta_path: pathlib.Path) -> dict[str, int]:
    meta: dict[str, int] = {}
    if not meta_path.is_file():
        return meta
    for line in meta_path.read_text("utf-8").splitlines():
        if "=" in line:
            k, v = line.split("=", 1)
            meta[k.strip()] = int(v.strip())
    return meta


def patch_and_verify_webp(webp_path: pathlib.Path, expected_last_ms: int) -> tuple[int, int, int, int]:
    """Patch ANIM background to transparent (0x00000000) and trailing ANMF duration.

    Returns (frame_count, first_ms, last_ms, total_ms).
    """
    data = bytearray(webp_path.read_bytes())
    if data[:4] != b"RIFF" or data[8:12] != b"WEBP":
        raise ValueError(f"{webp_path}: not a valid RIFF/WEBP file")

    pos = 12
    anim_bg_offset: int | None = None
    anmf_dur_offsets: list[int] = []
    has_vp8x = False

    while pos + 8 <= len(data):
        fourcc = bytes(data[pos : pos + 4])
        size = struct.unpack("<I", data[pos + 4 : pos + 8])[0]
        payload = pos + 8
        if fourcc == b"VP8X":
            has_vp8x = True
        elif fourcc == b"ANIM":
            anim_bg_offset = payload
        elif fourcc == b"ANMF":
            anmf_dur_offsets.append(payload + 12)
        pos = payload + size + (size & 1)

    if not has_vp8x or anim_bg_offset is None or not anmf_dur_offsets:
        raise ValueError(f"{webp_path}: missing VP8X, ANIM, or ANMF chunks")

    # Set ANIM background color to 0x00000000 (transparent) so dark themes never flash white.
    data[anim_bg_offset : anim_bg_offset + 4] = b"\x00\x00\x00\x00"

    # Clamp trailing frame duration (ffmpeg concat demuxer may inflate the final EOF frame).
    last_off = anmf_dur_offsets[-1]
    data[last_off] = expected_last_ms & 0xFF
    data[last_off + 1] = (expected_last_ms >> 8) & 0xFF
    data[last_off + 2] = (expected_last_ms >> 16) & 0xFF

    webp_path.write_bytes(bytes(data))

    durations: list[int] = []
    for off in anmf_dur_offsets:
        dur = data[off] | (data[off + 1] << 8) | (data[off + 2] << 16)
        durations.append(dur)

    bg_check = struct.unpack("<I", data[anim_bg_offset : anim_bg_offset + 4])[0]
    if bg_check != 0:
        raise RuntimeError(f"{webp_path}: ANIM background check failed (0x{bg_check:08x})")

    return len(durations), durations[0], durations[-1], sum(durations)


def check_ffmpeg(ffmpeg_bin: str) -> str:
    resolved = shutil.which(ffmpeg_bin)
    if resolved is None:
        raise SystemExit(
            f"Error: '{ffmpeg_bin}' not found on PATH. "
            "Install FFmpeg with libwebp_anim support or pass --ffmpeg <path>."
        )
    probe = subprocess.run(
        [resolved, "-hide_banner", "-encoders"],
        capture_output=True,
        text=True,
        check=False,
    )
    if "libwebp_anim" not in probe.stdout:
        raise SystemExit(f"Error: '{resolved}' does not include the 'libwebp_anim' encoder.")
    return resolved


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Assemble lossless transparent Animated WebP files from MilestroDocsPreview hero frames."
    )
    parser.add_argument(
        "--frames-root",
        type=pathlib.Path,
        default=pathlib.Path("build/docs-preview-out/hero-frames"),
        help="Directory containing zh-light, zh-dark, en-light, en-dark subdirectories",
    )
    parser.add_argument(
        "--out",
        type=pathlib.Path,
        default=pathlib.Path("build/docs-preview-out"),
        help="Output directory for assembled .webp files",
    )
    parser.add_argument(
        "--ffmpeg",
        default="ffmpeg",
        help="FFmpeg executable name or path (default: ffmpeg from PATH)",
    )
    args = parser.parse_args()

    ffmpeg = check_ffmpeg(args.ffmpeg)
    args.out.mkdir(parents=True, exist_ok=True)

    for sub, webp_name in VARIANTS:
        src_dir = args.frames_root / sub
        concat_file = src_dir / "frames.txt"
        if not concat_file.is_file():
            raise SystemExit(f"Error: missing {concat_file}. Run --only hero first.")
        meta = parse_meta(src_dir / "meta.txt")
        expected_last_ms = meta.get("last_ms", 40)
        out_webp = args.out / webp_name

        cmd = [
            ffmpeg,
            "-y",
            "-hide_banner",
            "-loglevel",
            "error",
            "-f",
            "concat",
            "-safe",
            "0",
            "-i",
            str(concat_file),
            "-c:v",
            "libwebp_anim",
            "-lossless",
            "1",
            "-compression_level",
            "6",
            "-loop",
            "0",
            "-fps_mode",
            "vfr",
            "-map_metadata",
            "-1",
            str(out_webp),
        ]
        subprocess.run(cmd, check=True)

        count, first_ms, last_ms, total_ms = patch_and_verify_webp(out_webp, expected_last_ms)
        size = out_webp.stat().st_size
        print(
            f"Wrote {out_webp} ({size:,} B, {count} frames, "
            f"first={first_ms} ms, last={last_ms} ms, total={total_ms} ms, ANIM bg=0x00000000)"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())
