#!/usr/bin/env python3
"""Measure two PNG captures only when their shared game-state manifest matches.

This reports image differences; it never labels a cross-engine image pair as
visually accepted. Human review and the target-device check remain required.
Requires Pillow (PIL).
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops


PARITY_KEYS = (
    "case_id",
    "web_source_sha",
    "mode_id",
    "venue_id",
    "player_id",
    "player_position_m",
    "pose_id",
    "pose_time_ms",
    "camera_position_m",
    "camera_rotation_deg",
    "camera_fov_deg",
    "scene_time_ms",
    "ui_state",
    "weather_state",
    "lighting_state",
    "quality_preset",
    "resolution",
)


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def load_manifest(path: Path) -> dict:
    with path.open(encoding="utf-8") as stream:
        value = json.load(stream)
    if not isinstance(value, dict):
        raise ValueError(f"Manifest must be a JSON object: {path}")
    missing = [key for key in PARITY_KEYS if key not in value]
    if missing:
        raise ValueError(f"{path}: missing parity fields: {', '.join(missing)}")
    return value


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reference", required=True, type=Path, help="Frozen Web PNG")
    parser.add_argument("--candidate", required=True, type=Path, help="Unity PNG")
    parser.add_argument("--reference-meta", required=True, type=Path, help="Web capture JSON manifest")
    parser.add_argument("--candidate-meta", required=True, type=Path, help="Unity capture JSON manifest")
    parser.add_argument("--out-dir", required=True, type=Path, help="Directory for report and PNGs")
    parser.add_argument("--pixel-threshold", type=int, default=8,
                        help="Per-channel delta (0-255) counted as changed; report only, default 8")
    parser.add_argument("--diff-gain", type=float, default=4.0,
                        help="Brightness multiplier for the difference heatmap")
    args = parser.parse_args()

    if not 0 <= args.pixel_threshold <= 255:
        parser.error("--pixel-threshold must be between 0 and 255")
    if args.diff_gain <= 0:
        parser.error("--diff-gain must be positive")

    try:
        reference_meta = load_manifest(args.reference_meta)
        candidate_meta = load_manifest(args.candidate_meta)
        mismatches = {
            key: {"reference": reference_meta[key], "candidate": candidate_meta[key]}
            for key in PARITY_KEYS
            if reference_meta[key] != candidate_meta[key]
        }
        if mismatches:
            print(json.dumps({
                "status": "NOT_COMPARABLE",
                "reason": "capture manifests differ",
                "mismatches": mismatches,
            }, ensure_ascii=False, indent=2))
            return 2

        with Image.open(args.reference) as image:
            reference = image.convert("RGB")
        with Image.open(args.candidate) as image:
            candidate = image.convert("RGB")
        if reference.size != candidate.size:
            print(json.dumps({
                "status": "NOT_COMPARABLE",
                "reason": "image dimensions differ",
                "reference_size": list(reference.size),
                "candidate_size": list(candidate.size),
            }, ensure_ascii=False, indent=2))
            return 2
        if list(reference.size) != reference_meta["resolution"]:
            raise ValueError("Image dimensions do not match manifest resolution")

        args.out_dir.mkdir(parents=True, exist_ok=True)
        difference = ImageChops.difference(reference, candidate)
        pixels = list(difference.getdata())
        count = len(pixels)
        channel_abs_sum = [sum(pixel[channel] for pixel in pixels) for channel in range(3)]
        square_sum = sum(value * value for pixel in pixels for value in pixel)
        changed = sum(max(pixel) > args.pixel_threshold for pixel in pixels)
        mae = sum(channel_abs_sum) / (count * 3 * 255)
        rmse = math.sqrt(square_sum / (count * 3 * 255 * 255))

        overlay = Image.blend(reference, candidate, 0.5)
        channels = difference.split()
        strongest = ImageChops.lighter(ImageChops.lighter(channels[0], channels[1]), channels[2])
        strongest = strongest.point(lambda value: min(255, round(value * args.diff_gain)))
        black = Image.new("L", strongest.size)
        heatmap = Image.merge("RGB", (strongest, black, black))
        overlay_path = args.out_dir / "overlay.png"
        diff_path = args.out_dir / "difference.png"
        overlay.save(overlay_path)
        heatmap.save(diff_path)

        report = {
            "status": "COMPARABLE_REQUIRES_HUMAN_REVIEW",
            "case_id": reference_meta["case_id"],
            "dimensions": list(reference.size),
            "reference": {"path": str(args.reference), "sha256": sha256(args.reference)},
            "candidate": {"path": str(args.candidate), "sha256": sha256(args.candidate)},
            "metrics": {
                "mean_absolute_error_0_1": mae,
                "root_mean_square_error_0_1": rmse,
                "changed_pixel_ratio_over_threshold": changed / count,
                "pixel_threshold": args.pixel_threshold,
                "mean_abs_channel_delta_0_255": [value / count for value in channel_abs_sum],
            },
            "outputs": {"overlay": str(overlay_path), "difference_heatmap": str(diff_path)},
            "acceptance": "Not decided by this tool; reviewer must inspect the pair and record disposition.",
        }
        report_path = args.out_dir / "report.json"
        report_path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 0
    except (OSError, ValueError, json.JSONDecodeError) as error:
        print(f"visual-parity-diff: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
