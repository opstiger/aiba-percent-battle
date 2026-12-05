#!/usr/bin/env python3
"""
AiBA A+ Automated Verification Gate Runner (Gate 1 Geometry + Gate 2 Material + Gate 3 Visual Diff & Heatmap).
Usage:
  python3 scripts/aplus-gate-verify.py --venue lunarCrater
"""
import argparse
import json
import math
from pathlib import Path
import numpy as np
from PIL import Image


def compute_ssim_gray(a: np.ndarray, b: np.ndarray) -> float:
    """Global windowed SSIM approximation on luminance (0..255 float arrays)."""
    C1 = (0.01 * 255.0) ** 2
    C2 = (0.03 * 255.0) ** 2
    # 8x8 non-overlapping block SSIM for fast, accurate structural similarity
    h, w = a.shape
    bh, bw = h // 8, w // 8
    a_blk = a[:bh * 8, :bw * 8].reshape(bh, 8, bw, 8).transpose(0, 2, 1, 3).reshape(-1, 64)
    b_blk = b[:bh * 8, :bw * 8].reshape(bh, 8, bw, 8).transpose(0, 2, 1, 3).reshape(-1, 64)
    mu_a = a_blk.mean(axis=1)
    mu_b = b_blk.mean(axis=1)
    var_a = a_blk.var(axis=1)
    var_b = b_blk.var(axis=1)
    cov_ab = ((a_blk - mu_a[:, None]) * (b_blk - mu_b[:, None])).mean(axis=1)
    num = (2.0 * mu_a * mu_b + C1) * (2.0 * cov_ab + C2)
    den = (mu_a ** 2 + mu_b ** 2 + C1) * (var_a + var_b + C2)
    return float(np.mean(num / np.maximum(den, 1e-8)))


def make_heatmap(diff_rgb: np.ndarray) -> Image.Image:
    """Amplified RGB pixel-difference heatmap (black=identical, blue=minor, yellow/red=major diff)."""
    mag = np.clip(np.mean(diff_rgb, axis=2) * 3.0, 0.0, 255.0) / 255.0
    r = np.clip(mag * 2.0, 0.0, 1.0)
    g = np.clip(1.0 - np.abs(mag - 0.5) * 2.2, 0.0, 1.0) * (mag > 0.05)
    b = np.clip((0.5 - mag) * 2.0, 0.0, 1.0) * (mag > 0.03)
    heat = np.stack([r, g, b], axis=2) * 255.0
    return Image.fromarray(heat.astype(np.uint8), mode="RGB")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--venue", default="lunarCrater")
    args = ap.parse_args()

    extract_dir = Path("artifacts/aplus-extract") / args.venue
    manifest = json.loads((extract_dir / "manifest.json").read_text())
    unity_rep = json.loads((extract_dir / "unity_import_report.json").read_text())
    audit = manifest["audit"]

    # Gate 1: Geometry Parity
    web_meshes = audit["meshCount"]
    web_inst = audit["totalInstanceCount"]
    web_verts = audit["totalVertices"]
    web_tris = audit["totalTriangles"]
    g1_pass = (
        unity_rep["importedMeshes"] == web_meshes
        and unity_rep["importedInstances"] == web_inst
        and unity_rep["importedVertices"] == web_verts
        and unity_rep["importedTriangles"] == web_tris
    )

    # Gate 2: Material & Texture Parity
    web_mats = len(manifest["materials"])
    web_tex = sum(1 for t in manifest["textures"] if t.get("file"))
    web_shaders = len(audit["shaderMaterials"])
    g2_pass = (
        unity_rep["importedMaterials"] == web_mats
        and unity_rep["importedTextures"] == web_tex
        and unity_rep["shaderMaterialsMapped"] == web_shaders
    )

    # Gate 3: 5-Camera Visual Parity + Diff Heatmaps
    renders_dir = extract_dir / "renders"
    cam_results = []
    for cam in manifest["cameras"]:
        cid = cam["id"]
        web_p = renders_dir / f"web_{cid}.png"
        uni_p = renders_dir / f"unity_{cid}.png"
        if not web_p.exists() or not uni_p.exists():
            cam_results.append({"camera": cid, "error": "missing_render"})
            continue

        wa = np.asarray(Image.open(web_p).convert("RGB"), dtype=np.float32)
        ua = np.asarray(Image.open(uni_p).convert("RGB"), dtype=np.float32)
        if wa.shape != ua.shape:
            ua = np.asarray(Image.open(uni_p).convert("RGB").resize((wa.shape[1], wa.shape[0])), dtype=np.float32)

        diff = np.abs(wa - ua)
        mae = float(np.mean(diff))
        rmse = float(math.sqrt(np.mean(diff ** 2)))
        psnr = float(20.0 * math.log10(255.0 / max(rmse, 1e-4)))

        wg = 0.299 * wa[:, :, 0] + 0.587 * wa[:, :, 1] + 0.114 * wa[:, :, 2]
        ug = 0.299 * ua[:, :, 0] + 0.587 * ua[:, :, 1] + 0.114 * ua[:, :, 2]
        ssim = compute_ssim_gray(wg, ug)

        heat_path = renders_dir / f"diff_{cid}.png"
        make_heatmap(diff).save(heat_path)

        # Side-by-side comparison strip (Web | Unity | Diff)
        strip = Image.new("RGB", (wa.shape[1] * 3, wa.shape[0]))
        strip.paste(Image.open(web_p).convert("RGB"), (0, 0))
        strip.paste(Image.open(uni_p).convert("RGB"), (wa.shape[1], 0))
        strip.paste(Image.open(heat_path).convert("RGB"), (wa.shape[1] * 2, 0))
        strip.save(renders_dir / f"compare_{cid}.png")

        cam_results.append({
            "camera": cid,
            "mae": round(mae, 2),
            "rmse": round(rmse, 2),
            "psnr_db": round(psnr, 2),
            "ssim": round(ssim, 4),
            "heatmap": str(heat_path)
        })

    avg_ssim = float(np.mean([c["ssim"] for c in cam_results if "ssim" in c])) if cam_results else 0.0
    avg_mae = float(np.mean([c["mae"] for c in cam_results if "mae" in c])) if cam_results else 999.0

    report = {
        "venue": args.venue,
        "gate1_geometry": {
            "pass": g1_pass,
            "web": {"meshes": web_meshes, "instances": web_inst, "vertices": web_verts, "triangles": web_tris},
            "unity": {
                "meshes": unity_rep["importedMeshes"],
                "instances": unity_rep["importedInstances"],
                "vertices": unity_rep["importedVertices"],
                "triangles": unity_rep["importedTriangles"]
            }
        },
        "gate2_materials": {
            "pass": g2_pass,
            "web": {"materials": web_mats, "textures": web_tex, "shaderMaterials": web_shaders},
            "unity": {
                "materials": unity_rep["importedMaterials"],
                "textures": unity_rep["importedTextures"],
                "shaderMaterialsMapped": unity_rep["shaderMaterialsMapped"]
            }
        },
        "gate3_visual": {
            "avg_ssim": round(avg_ssim, 4),
            "avg_mae": round(avg_mae, 2),
            "cameras": cam_results
        }
    }

    out_json = extract_dir / "gate-report.json"
    out_json.write_text(json.dumps(report, indent=2))
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()
