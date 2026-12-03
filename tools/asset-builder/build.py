"""Unified headless Blender CLI runner for parametric game-asset builders.

Examples:
  blender --background --factory-startup --python-exit-code 1 \
    --python tools/asset-builder/build.py -- --all --out-dir /tmp/aiba-built --preview-dir /tmp/aiba-previews

  blender --background --factory-startup --python-exit-code 1 \
    --python tools/asset-builder/build.py -- --preset presets/racks/nba_pro.json --out /tmp/nba.glb
"""
import argparse
import json
import sys
from pathlib import Path

BUILDER_ROOT = Path(__file__).resolve().parent
if str(BUILDER_ROOT) not in sys.path:
    sys.path.insert(0, str(BUILDER_ROOT))

from builders import BUILDERS  # noqa: E402
from core.exporter import export_glb, render_studio_preview  # noqa: E402
from core.primitives import clear_scene  # noqa: E402
from core.validator import validate_asset  # noqa: E402


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser(description="Parametric Blender CLI Asset Builder")
    ap.add_argument("--preset", help="Single preset JSON path (relative to tools/asset-builder or absolute)")
    ap.add_argument("--all", action="store_true", help="Build and validate all presets under presets/")
    ap.add_argument("--out", help="Output .glb path (for single --preset)")
    ap.add_argument("--out-dir", default=str(BUILDER_ROOT / "dist"), help="Output root directory for --all")
    ap.add_argument("--preview-dir", help="Optional directory to render 3/4 EEVEE studio previews")
    return ap.parse_args(argv)


def build_one(preset_path, out_path, preview_dir=None):
    preset = json.loads(Path(preset_path).read_text(encoding="utf-8"))
    builder_name = preset["builder"]
    if builder_name not in BUILDERS:
        raise KeyError(f"Unknown builder '{builder_name}' (available: {list(BUILDERS)})")

    clear_scene()
    root = BUILDERS[builder_name](preset)
    report = validate_asset(root, preset.get("contract", {}))
    size_kb = export_glb(root, out_path)
    report["output"] = str(out_path)
    report["size_kb"] = size_kb

    if preview_dir:
        preview_file = Path(preview_dir) / f"{preset['name']}.png"
        render_studio_preview(root, preview_file, report["size_m"])
        report["preview"] = str(preview_file)

    print(
        f"[OK] {preset['name']:24s} | {report['tris']:5d} tris | "
        f"{report['size_m'][0]:.2f}x{report['size_m'][1]:.2f}x{report['size_m'][2]:.2f}m | "
        f"minZ={report['min_z_m']:+.3f}m | {size_kb:5.1f} KB"
    )
    return report


def main():
    args = parse_args()
    reports = []

    if args.all:
        preset_files = sorted((BUILDER_ROOT / "presets").rglob("*.json"))
        for pf in preset_files:
            preset = json.loads(pf.read_text(encoding="utf-8"))
            rel_out = preset.get("output", f"{pf.stem}.glb")
            out_path = Path(args.out_dir) / rel_out
            reports.append(build_one(pf, out_path, args.preview_dir))
    elif args.preset:
        pf = Path(args.preset)
        if not pf.is_absolute():
            pf = BUILDER_ROOT / pf
        preset = json.loads(pf.read_text(encoding="utf-8"))
        out_path = Path(args.out) if args.out else Path(args.out_dir) / preset.get("output", f"{pf.stem}.glb")
        reports.append(build_one(pf, out_path, args.preview_dir))
    else:
        raise SystemExit("Pass either --all or --preset <path>")

    manifest_path = Path(args.out_dir) / "build-manifest.json"
    manifest_path.parent.mkdir(parents=True, exist_ok=True)
    manifest_path.write_text(json.dumps(reports, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"[asset-builder] Built & validated {len(reports)} assets -> {manifest_path}")


if __name__ == "__main__":
    main()
