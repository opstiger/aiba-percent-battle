"""Parametric Courtside Bench Builder (park slats, NBA padded bench, rustic split-timber)."""
import math

import bmesh

from core.materials import make_material
from core.primitives import add_box, add_tube, add_weathered_plank, make_empty, new_mesh_obj


def build(preset):
    p = preset["params"]
    mats_cfg = preset.get("materials", {})
    style = p.get("style", "park_slat")
    length = float(p.get("length_m", 2.10))
    seat_h = float(p.get("seat_height_m", 0.45))
    seat_d = float(p.get("seat_depth_m", 0.46))
    has_back = bool(p.get("backrest", style != "rustic_log"))
    has_arms = bool(p.get("armrests", style == "park_slat"))
    slats = int(p.get("slat_count", 4))

    root = make_empty(preset.get("name", "CourtsideBench"))

    m_frame = make_material("BenchFrame", mats_cfg.get("frame", "steel_dark"))
    m_seat = make_material("BenchSeat", mats_cfg.get("seat", "wood_warm_oak"))
    m_trim = make_material("BenchTrim", mats_cfg.get("trim", "steel_brushed"))

    bm_frame, bm_seat, bm_trim = bmesh.new(), bmesh.new(), bmesh.new()

    half_l = length * 0.5
    half_d = seat_d * 0.5
    leg_xs = [-(half_l - 0.20), half_l - 0.20]
    if length >= 2.2:
        leg_xs.insert(1, 0.0)

    # 1. Support legs grounded cleanly at Z = 0
    for idx, lx in enumerate(leg_xs):
        if style == "rustic_log":
            # Chunky notched timber leg blocks resting flat on Z = 0
            add_box(bm_frame, (lx, 0.0, seat_h * 0.46), (0.14, seat_d * 0.88, seat_h * 0.92), bevel=0.015)
            add_box(bm_trim, (lx, 0.0, 0.025), (0.17, seat_d * 0.94, 0.05), bevel=0.008)
        else:
            # Sleek welded steel leg frame with floor footplates at Z = 0
            for sy in (-1, 1):
                ly = sy * (half_d - 0.04)
                add_tube(bm_frame, (lx, ly, 0.018), (lx, ly * 0.92, seat_h - 0.02), 0.024, 0.022, segs=10)
                add_box(bm_trim, (lx, ly, 0.012), (0.075, 0.075, 0.024), bevel=0.004)
            # Seat cradle under-bar & lower stretcher
            add_box(bm_frame, (lx, 0.0, seat_h - 0.03), (0.042, seat_d * 0.92, 0.036), bevel=0.005)
            add_tube(bm_frame, (lx, -(half_d - 0.05), 0.14), (lx, half_d - 0.05, 0.14), 0.016, segs=8)

            if has_back:
                # Angled backrest stanchion (+Y is back of bench)
                add_tube(bm_frame, (lx, half_d - 0.04, seat_h - 0.02), (lx, half_d + 0.07, seat_h + 0.40), 0.022, 0.019, segs=10)

            if has_arms and idx in (0, len(leg_xs) - 1):
                add_tube(bm_frame, (lx, -(half_d - 0.04), seat_h), (lx, -(half_d - 0.04), seat_h + 0.21), 0.018, segs=8)
                add_tube(bm_frame, (lx, -(half_d - 0.04), seat_h + 0.21), (lx, half_d + 0.01, seat_h + 0.21), 0.020, segs=8)

    # Longitudinal under-seat beam
    add_tube(bm_frame, (leg_xs[0], 0.0, seat_h - 0.07), (leg_xs[-1], 0.0, seat_h - 0.07), 0.020, segs=10)

    # 2. Seat deck (slats, padded cushions, or weathered split timber)
    if style == "arena_padded":
        # Thick beveled leather seat cushion + backrest cushion
        add_box(bm_seat, (0, -0.01, seat_h + 0.035), (length, seat_d, 0.085), bevel=0.022, segments=2)
        # Subtle divider seams along cushion
        for k in range(-1, 2):
            add_box(bm_trim, (k * (length * 0.26), -0.01, seat_h + 0.075), (0.012, seat_d - 0.04, 0.012), bevel=0.003)
        if has_back:
            add_box(bm_seat, (0, half_d + 0.035, seat_h + 0.26), (length, 0.075, 0.28), rot=(-0.22, 0, 0), bevel=0.020, segments=2)
    elif style == "rustic_log":
        # Two thick organic weathered planks with subtle wood wobble
        for k, oy in enumerate((-0.105, 0.105)):
            add_weathered_plank(bm_seat, (0, oy, seat_h + 0.015), (length, 0.19, 0.055),
                                segs_x=10, jitter=0.005, seed=42 + k)
    else:
        # Park slat bench: spaced wooden slats on seat + backrest
        slat_d = (seat_d - 0.02 * (slats - 1)) / slats
        for i in range(slats):
            sy = -half_d + slat_d * 0.5 + i * (slat_d + 0.02)
            add_weathered_plank(bm_seat, (0, sy, seat_h + 0.008), (length, slat_d, 0.032),
                                segs_x=8, jitter=0.002, seed=100 + i)
        if has_back:
            for i in range(3):
                bz = seat_h + 0.14 + i * 0.105
                by = half_d + 0.005 + i * 0.024
                add_weathered_plank(bm_seat, (0, by, bz), (length, 0.030, 0.082),
                                    rot=(-0.22, 0, 0), segs_x=8, jitter=0.002, seed=200 + i)

    # Seat anchor empties so spectators/players can sit at exact positions
    for idx, sx in enumerate((-length * 0.28, 0.0, length * 0.28)):
        make_empty(f"SeatAnchor_{idx}", (sx, 0.0, seat_h + 0.03), parent=root)

    new_mesh_obj("BenchFrameMesh", bm_frame, m_frame, root, smooth=(style != "rustic_log"))
    new_mesh_obj("BenchSeatMesh", bm_seat, m_seat, root, smooth=(style == "arena_padded"))
    if len(bm_trim.verts):
        new_mesh_obj("BenchTrimMesh", bm_trim, m_trim, root, smooth=False)
    else:
        bm_trim.free()

    return root
