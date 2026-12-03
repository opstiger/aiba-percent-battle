"""Parametric Basketball Hoop / Backstop Builder (NBA hydraulic, street gooseneck, rustic timber).

Coordinate convention (Blender +Z up, -Y front toward shooter):
- Rim center sits at exact regulation height `rim_height_m` (default 3.05 m) and X = 0, Y = 0.
- Backboard front face sits behind rim at Y = +0.38 m; support structure extends along +Y behind board.
- Base rests flush at Z = 0.0 m.
- Emits named anchor empties: `RimAnchor`, `BackboardAnchor`, `NetAnchor`.
"""
import math

import bmesh
from mathutils import Vector

from core.materials import make_material
from core.primitives import (
    add_box,
    add_lathe,
    add_tube,
    add_weathered_plank,
    make_empty,
    new_mesh_obj,
)


def _add_torus_rim(bm, center, major_r, minor_r, segs=28, ring_segs=10):
    cx, cy, cz = center
    loops = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        loop = []
        for j in range(ring_segs):
            b = 2.0 * math.pi * j / ring_segs
            r = major_r + minor_r * math.cos(b)
            loop.append(bm.verts.new(Vector((cx + ca * r, cy + sa * r, cz + minor_r * math.sin(b)))))
        loops.append(loop)
    for i in range(segs):
        inext = (i + 1) % segs
        for j in range(ring_segs):
            jnext = (j + 1) % ring_segs
            bm.faces.new((loops[i][j], loops[inext][j], loops[inext][jnext], loops[i][jnext]))


def _add_basketball_net(bm, top_r, bot_r, length, loops=12, tiers=5, cord_r=0.0045, chain=False):
    """Build a classic tapered 12-loop diamond-lattice basketball net (nylon, rope, or steel chain).
    Local origin is at the top rim-hook plane (Z = 0), hanging down to Z = -length.
    """
    ring_pts = []
    for row in range(tiers + 1):
        v = row / tiers
        # Classic hourglass/tapered net profile: narrows cleanly toward the bottom, slight flare at bottom lip
        r = top_r + (bot_r - top_r) * (v ** 0.82) + 0.014 * math.sin(v * math.pi)
        z = -v * length
        phase = (row % 2) * (math.pi / loops)
        pts = []
        for i in range(loops):
            a = 2.0 * math.pi * i / loops + phase
            pts.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        ring_pts.append(pts)

    for row in range(tiers):
        upper = ring_pts[row]
        lower = ring_pts[row + 1]
        even = (row % 2 == 0)
        for i in range(loops):
            p_top = upper[i]
            # Each diamond vertex connects to 2 diagonal neighbors on the next tier
            idx_a = i if even else (i + 1) % loops
            idx_b = (i - 1) % loops if even else i
            for target_idx in (idx_a, idx_b):
                p_bot = lower[target_idx]
                add_tube(bm, p_top, p_bot, cord_r, cord_r, segs=6 if chain else 5, cap=False)
            # Small braided knot / chain-link ring at interior intersections
            if row > 0:
                knot_r = cord_r * (1.75 if chain else 1.55)
                bmesh.ops.create_icosphere(bm, subdivisions=1, radius=knot_r,
                                           matrix=Vector(p_top).to_track_quat('Z', 'Y').to_matrix().to_4x4() if False else
                                           __import__('mathutils').Matrix.Translation(p_top))


def build(preset):
    p = preset["params"]
    mats_cfg = preset.get("materials", {})
    style = p.get("style", "arena_hydraulic")
    rim_h = float(p.get("rim_height_m", 3.05))
    rim_r = float(p.get("rim_radius_m", 0.23))
    board_w = float(p.get("board_width_m", 1.83))
    board_h = float(p.get("board_height_m", 1.07))
    overhang = float(p.get("overhang_m", 1.65))
    has_shot_clock = bool(p.get("shot_clock", style == "arena_hydraulic"))
    net_style = p.get("net_style", "chain_link" if style == "street_gooseneck" else ("rope_rustic" if style == "rustic_timber" else "nylon_braid"))
    net_len = float(p.get("net_length_m", 0.44))

    root = make_empty(preset.get("name", "BasketballHoop"))

    m_pole = make_material("HoopStructure", mats_cfg.get("structure", "steel_dark"))
    m_pad = make_material("HoopPadding", mats_cfg.get("padding", "leather_dark"))
    m_board = make_material("HoopBackboard", mats_cfg.get("backboard", "steel_brushed"))
    m_frame = make_material("HoopBoardFrame", mats_cfg.get("board_frame", "steel_brushed"))
    m_rim = make_material("HoopRim", mats_cfg.get("rim", "painted_crimson"))
    m_accent = make_material("HoopAccent", mats_cfg.get("accent", "painted_gold"))
    default_net_mat = (
        "steel_brushed" if net_style == "chain_link"
        else ("rope_hemp" if net_style == "rope_rustic" else {"color": "#E6E4DE", "roughness": 0.78, "metallic": 0.0})
    )
    m_net = make_material("HoopNet", mats_cfg.get("net", default_net_mat))

    bm_pole, bm_pad, bm_board, bm_frame, bm_rim, bm_accent = (bmesh.new() for _ in range(6))

    board_y = rim_r + 0.15  # Front face of backboard behind rim center (Y = 0)
    board_z = rim_h + board_h * 0.5 - 0.15  # Regulation: rim sits 15 cm above bottom edge of board
    pole_y = board_y + overhang

    # 1. Backboard & Frame
    if style == "rustic_timber":
        # Multi-plank weathered wooden backboard with subtle organic wobble
        planks = 5
        plank_h = board_h / planks
        for i in range(planks):
            pz = (board_z - board_h * 0.5) + (i + 0.5) * plank_h
            w_var = board_w * (0.97 + 0.04 * ((i * 3) % 3) / 2.0)
            add_weathered_plank(bm_board, (0, board_y + 0.03, pz), (w_var, 0.048, plank_h - 0.008),
                                segs_x=8, jitter=0.005, seed=300 + i)
        # Rear horizontal timber battens + forged iron corner straps
        for sx in (-1, 1):
            add_box(bm_frame, (sx * board_w * 0.32, board_y + 0.08, board_z), (0.09, 0.05, board_h * 0.92), bevel=0.006)
        # Painted shooter's square outline
        sq_w, sq_h = 0.59, 0.45
        sq_z = rim_h + sq_h * 0.5
        add_box(bm_accent, (0, board_y - 0.002, sq_z + sq_h * 0.5), (sq_w, 0.012, 0.032), bevel=0.002)
        add_box(bm_accent, (0, board_y - 0.002, sq_z - sq_h * 0.5), (sq_w, 0.012, 0.032), bevel=0.002)
        for sx in (-1, 1):
            add_box(bm_accent, (sx * sq_w * 0.5, board_y - 0.002, sq_z), (0.032, 0.012, sq_h), bevel=0.002)
    else:
        # Tempered glass / steel backboard with perimeter frame & shooter's square
        add_box(bm_board, (0, board_y + 0.02, board_z), (board_w - 0.06, 0.024, board_h - 0.06), bevel=0.004)
        # Perimeter aluminum/steel frame
        add_box(bm_frame, (0, board_y + 0.02, board_z + board_h * 0.5 - 0.025), (board_w, 0.055, 0.05), bevel=0.006)
        add_box(bm_frame, (0, board_y + 0.02, board_z - board_h * 0.5 + 0.025), (board_w, 0.055, 0.05), bevel=0.006)
        for sx in (-1, 1):
            add_box(bm_frame, (sx * (board_w * 0.5 - 0.025), board_y + 0.02, board_z), (0.05, 0.055, board_h), bevel=0.006)
        # Bottom protective foam padding on arena boards
        if style == "arena_hydraulic":
            add_box(bm_pad, (0, board_y + 0.02, board_z - board_h * 0.5 - 0.01), (board_w + 0.04, 0.09, 0.07), bevel=0.012)
        # Shooter's square
        sq_w, sq_h = 0.59, 0.45
        sq_z = rim_h + sq_h * 0.5
        add_box(bm_accent, (0, board_y + 0.004, sq_z + sq_h * 0.5), (sq_w, 0.010, 0.035), bevel=0.002)
        add_box(bm_accent, (0, board_y + 0.004, sq_z - sq_h * 0.5), (sq_w, 0.010, 0.035), bevel=0.002)
        for sx in (-1, 1):
            add_box(bm_accent, (sx * sq_w * 0.5, board_y + 0.004, sq_z), (0.035, 0.010, sq_h), bevel=0.002)

    # 2. Breakaway Rim & Mounting Bracket
    _add_torus_rim(bm_rim, (0.0, 0.0, rim_h), rim_r, 0.012, segs=28, ring_segs=10)
    add_box(bm_rim, (0.0, board_y - 0.06, rim_h - 0.03), (0.14, 0.14, 0.11), bevel=0.008)
    # 12 tiny net hooks around underside of rim
    for k in range(12):
        a = 2.0 * math.pi * k / 12
        add_tube(bm_rim, (math.cos(a) * rim_r, math.sin(a) * rim_r, rim_h - 0.01),
                 (math.cos(a) * (rim_r - 0.01), math.sin(a) * (rim_r - 0.01), rim_h - 0.032), 0.004, segs=6)

    # 3. Support Structure (grounded flush at Z = 0)
    if style == "arena_hydraulic":
        # Heavy padded counterweight base box (Z = 0 .. 1.15 m)
        add_box(bm_pad, (0, pole_y + 0.45, 0.56), (0.96, 1.48, 1.12), bevel=0.035, segments=2)
        add_box(bm_pole, (0, pole_y + 0.45, 0.04), (1.02, 1.54, 0.08), bevel=0.01)
        # Angled main cantilever boom + hydraulic cylinder + upper/lower H-frame arms
        boom_base = Vector((0, pole_y + 0.10, 0.95))
        boom_knee = Vector((0, pole_y - 0.15, 2.75))
        boom_head = Vector((0, board_y + 0.14, board_z - 0.05))
        add_tube(bm_pole, boom_base, boom_knee, 0.115, 0.105, segs=12)
        add_tube(bm_pole, boom_knee, boom_head, 0.105, 0.095, segs=12)
        # Front protective pad sleeve on upright mast
        add_box(bm_pad, (0, pole_y - 0.06, 1.88), (0.34, 0.34, 1.72), rot=(0.14, 0, 0), bevel=0.03)
        # Diagonal hydraulic strut + steel piston
        add_tube(bm_pole, (0, pole_y + 0.65, 1.08), (0, pole_y + 0.12, 2.05), 0.068, 0.062, segs=12)
        add_tube(bm_frame, (0, pole_y + 0.12, 2.05), (0, pole_y - 0.15, 2.65), 0.032, 0.032, segs=10)
        # Dual diagonal stabilizer arms to upper backboard corners
        for sx in (-1, 1):
            add_tube(bm_pole, (sx * 0.12, pole_y - 0.25, 2.72), (sx * 0.58, board_y + 0.07, board_z + 0.32), 0.030, segs=10)
            add_tube(bm_pole, (sx * 0.12, pole_y - 0.25, 2.55), (sx * 0.58, board_y + 0.07, board_z - 0.28), 0.030, segs=10)
        if has_shot_clock:
            sc_z = board_z + board_h * 0.5 + 0.42
            add_tube(bm_pole, (0, board_y + 0.16, board_z + 0.25), (0, board_y + 0.16, sc_z - 0.18), 0.034, segs=10)
            add_box(bm_pole, (0, board_y + 0.12, sc_z), (0.56, 0.26, 0.44), bevel=0.015)
            add_box(bm_accent, (0, board_y - 0.012, sc_z), (0.44, 0.012, 0.32), bevel=0.004)
    elif style == "street_gooseneck":
        # Heavy streetball tubular steel gooseneck post with concrete footing plate at Z = 0
        add_lathe(bm_pole, [(0.01, 0.0), (0.24, 0.0), (0.22, 0.08), (0.14, 0.12)], segs=16, center=(0, pole_y, 0.0), close_bot=True)
        # Curved gooseneck sweep up to height and forward to backboard
        pts = [
            Vector((0, pole_y, 0.08)),
            Vector((0, pole_y, 2.65)),
            Vector((0, pole_y - 0.18, 3.18)),
            Vector((0, pole_y - 0.62, 3.45)),
            Vector((0, board_y + 0.42, 3.42)),
            Vector((0, board_y + 0.08, board_z)),
        ]
        for k in range(len(pts) - 1):
            add_tube(bm_pole, pts[k], pts[k + 1], 0.082, 0.078, segs=14)
        # Lower diagonal V-braces to backboard
        for sx in (-1, 1):
            add_tube(bm_frame, (0, pole_y - 0.25, 2.95), (sx * 0.46, board_y + 0.06, board_z - 0.25), 0.022, segs=8)
    else:
        # Rustic outdoor A-frame timber trestle with stone/iron anchor footings flush at Z = 0
        for sx in (-1, 1):
            add_tube(bm_pole, (sx * 0.68, pole_y * 0.55, 0.06), (sx * 0.30, board_y + 0.14, board_z + 0.22), 0.078, 0.062, segs=10)
            add_box(bm_pad, (sx * 0.68, pole_y * 0.55, 0.06), (0.24, 0.24, 0.12), bevel=0.018)
        # Rear angled prop timber seated inside rear footing block
        add_tube(bm_pole, (0, pole_y + 0.20, 0.06), (0, board_y + 0.18, board_z - 0.15), 0.074, 0.060, segs=10)
        add_box(bm_pad, (0, pole_y + 0.20, 0.06), (0.26, 0.26, 0.12), bevel=0.018)
        # Horizontal timber cross-tie
        add_tube(bm_pole, (-0.54, pole_y * 0.44, 1.15), (0.54, pole_y * 0.44, 1.15), 0.048, segs=10)

    # Anchor empties for physics & net mounting
    make_empty("RimAnchor", (0.0, 0.0, rim_h), parent=root)
    make_empty("BackboardAnchor", (0.0, board_y, board_z), parent=root)
    net_anchor = make_empty("NetAnchor", (0.0, 0.0, rim_h - 0.02), parent=root)

    if net_style and net_style != "none":
        bm_net = bmesh.new()
        cord_r = 0.0052 if net_style == "rope_rustic" else (0.0044 if net_style == "chain_link" else 0.0048)
        _add_basketball_net(
            bm_net,
            top_r=rim_r - 0.008,
            bot_r=rim_r * 0.56,
            length=net_len,
            loops=12,
            tiers=5,
            cord_r=cord_r,
            chain=(net_style == "chain_link"),
        )
        new_mesh_obj("HoopNetMesh", bm_net, m_net, net_anchor, smooth=True)

    new_mesh_obj("HoopStructureMesh", bm_pole, m_pole, root, smooth=(style != "rustic_timber"))
    if len(bm_pad.verts):
        new_mesh_obj("HoopPaddingMesh", bm_pad, m_pad, root, smooth=False)
    else:
        bm_pad.free()
    new_mesh_obj("HoopBackboardMesh", bm_board, m_board, root, smooth=False)
    if len(bm_frame.verts):
        new_mesh_obj("HoopBoardFrameMesh", bm_frame, m_frame, root, smooth=False)
    else:
        bm_frame.free()
    new_mesh_obj("HoopRimMesh", bm_rim, m_rim, root, smooth=True)
    if len(bm_accent.verts):
        new_mesh_obj("HoopAccentMesh", bm_accent, m_accent, root, smooth=False)
    else:
        bm_accent.free()

    return root
