"""Build an Apollo Lunar Module (LM-5 Eagle inspired) GLB asset using Blender CLI.

Coordinate convention:
- Built in Blender with +Z up, -Y front (window/hatch/ladder side), +X right.
- Exported via glTF with export_yup=True so Three.js receives +Y up, +Z front, +X right.
- Footpad centers sit at radius 3.17 m on the cardinal axes (0°, 90°, 180°, 270°),
  matching the lunarCrater padDust and astronaut bootprint layout in world-wonders.js.
- Footpad_0..3 are kept as named child objects so runtime code can snap each pad to
  local crater terrain height without floating.

Run:
  /opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
    --python scripts/build-lunar-lander.py
"""
import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = REPO_ROOT / "assets" / "lunar"
OUTPUT_GLB = OUTPUT_DIR / "apollo-lander.glb"


def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_to_linear(hex_val):
    r = ((hex_val >> 16) & 0xFF) / 255.0
    g = ((hex_val >> 8) & 0xFF) / 255.0
    b = (hex_val & 0xFF) / 255.0
    return (srgb_to_linear(r), srgb_to_linear(g), srgb_to_linear(b), 1.0)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_material(name, base_hex, roughness=0.45, metallic=0.2, use_vcol=False,
                  emissive_hex=None, emissive_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    base_rgba = hex_to_linear(base_hex)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic

    if use_vcol:
        vcol = nt.nodes.new("ShaderNodeVertexColor")
        vcol.layer_name = "Col"
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = base_rgba

    if emissive_hex is not None and emissive_strength > 0:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_to_linear(emissive_hex)
            bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat


def new_mesh_obj(name, bm, mat, parent=None, smooth=False):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if parent is not None:
        obj.parent = parent
    return obj


def set_bm_vcol(bm, color_fn):
    layer = bm.loops.layers.color.verify()
    for face in bm.faces:
        col = color_fn(face)
        for loop in face.loops:
            loop[layer] = col


def add_beveled_box(bm, center, size, rot_euler=(0, 0, 0), bevel_width=0.015, segments=1):
    mat_rot = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    mat_scale = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    mat_trans = Matrix.Translation(center)
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat_trans @ mat_rot @ mat_scale)
    verts = res["verts"]
    if bevel_width > 0:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(
            bm,
            geom=edges,
            offset=bevel_width,
            segments=segments,
            affect="EDGES",
            clamp_overlap=True,
        )
    return verts


def add_tube(bm, p0, p1, r0, r1=None, segs=12, cap_ends=True):
    if r1 is None:
        r1 = r0
    v0 = Vector(p0)
    v1 = Vector(p1)
    d = v1 - v0
    length = d.length
    if length < 1e-5:
        return []
    mid = (v0 + v1) * 0.5
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    mat = Matrix.Translation(mid) @ q.to_matrix().to_4x4()
    res = bmesh.ops.create_cone(
        bm,
        cap_ends=cap_ends,
        cap_tris=False,
        segments=segs,
        radius1=r0,
        radius2=r1,
        depth=length,
        matrix=mat,
    )
    return res["verts"]


def add_lathe(bm, profile_rz, segs=24, center=(0, 0, 0), rot_euler=(0, 0, 0), close_top=False, close_bottom=False):
    """Profile is list of (radius, z). Builds revolved surface."""
    mat = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            p = mat @ Vector((math.cos(a) * r, math.sin(a) * r, z))
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for k in range(len(rings) - 1):
        rA, rB = rings[k], rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rA[i], rA[j], rB[j], rB[i]))
    if close_bottom and len(rings[0]) >= 3:
        bm.faces.new(list(reversed(rings[0])))
    if close_top and len(rings[-1]) >= 3:
        bm.faces.new(rings[-1])
    return rings


def octagon_points(rx, ry, chamfer=0.58):
    """Return 8 vertices of an Apollo-like octagon in XY plane.
    Cardinal flats face -Y (front), +X (right), +Y (back), -X (left).
    """
    cx = rx * chamfer
    cy = ry * chamfer
    return [
        Vector((-cx, -ry, 0)),  # 0: front-left
        Vector((cx, -ry, 0)),   # 1: front-right
        Vector((rx, -cy, 0)),   # 2: right-front
        Vector((rx, cy, 0)),    # 3: right-back
        Vector((cx, ry, 0)),    # 4: back-right
        Vector((-cx, ry, 0)),   # 5: back-left
        Vector((-rx, cy, 0)),   # 6: left-back
        Vector((-rx, -cy, 0)),  # 7: left-front
    ]


def build_crinkled_descent_foil(parent, mat_gold, mat_copper, mat_dark, mat_silver):
    """Build the iconic octagonal Descent Stage wrapped in crinkled Kapton MLI foil."""
    rng = random.Random(19690720)

    z_bot, z_top = 1.28, 3.04
    bot_pts = octagon_points(1.56, 1.56, 0.56)
    top_pts = octagon_points(1.72, 1.72, 0.56)

    # 1. Gold Kapton & Silver Inconel crinkled MLI foil panels (isotropic dense crinkles, no vertical streaks)
    bm_gold = bmesh.new()
    bm_foil_silver = bmesh.new()

    cols = 18
    rows = 22
    for side_idx in range(8):
        p_b0 = bot_pts[side_idx]
        p_b1 = bot_pts[(side_idx + 1) % 8]
        p_t0 = top_pts[side_idx]
        p_t1 = top_pts[(side_idx + 1) % 8]

        edge = (p_b1 - p_b0).normalized()
        out_n = Vector((edge.y, -edge.x, 0)).normalized()

        # Real Apollo LM mixes luminous gold Kapton with bright silver aluminized Mylar/Inconel on side bays
        is_silver_bay = side_idx in (2, 6)
        bm_target = bm_foil_silver if is_silver_bay else bm_gold

        grid = []
        for r in range(rows + 1):
            v_base = r / rows
            row_verts = []
            for c in range(cols + 1):
                u_base = c / cols
                edge_env = math.sin(u_base * math.pi) * math.sin(v_base * math.pi)
                # Isotropic organic crinkle jitter (equilateral facets, zero woodgrain streaking)
                u0 = u_base + (rng.uniform(-0.30, 0.30) / cols) * edge_env
                v0 = v_base + (rng.uniform(-0.30, 0.30) / rows) * edge_env
                crinkle = (
                    0.022 * math.sin(u0 * 14.3 + v0 * 13.7 + side_idx * 1.9)
                    + 0.018 * math.cos(u0 * 21.1 - v0 * 19.4 + side_idx * 2.7)
                    + 0.014 * math.sin((u0 - v0) * 29.0 + side_idx)
                    + rng.uniform(-0.014, 0.014)
                ) * (0.25 + 0.75 * edge_env)

                # Gentle pillowing of multi-layer thermal blanket
                pillow = 0.026 * math.sin(u0 * math.pi) * (0.35 + 0.65 * math.sin(v0 * math.pi))

                p_bot = p_b0.lerp(p_b1, u0)
                p_top = p_t0.lerp(p_t1, u0)
                p = p_bot.lerp(p_top, v0)
                p.z = z_bot + (z_top - z_bot) * v0
                p += out_n * (pillow + crinkle)
                row_verts.append(bm_target.verts.new(p))
            grid.append(row_verts)

        for r in range(rows):
            for c in range(cols):
                v00 = grid[r][c]
                v10 = grid[r][c + 1]
                v11 = grid[r + 1][c + 1]
                v01 = grid[r + 1][c]
                if rng.random() < 0.5:
                    bm_target.faces.new((v00, v10, v11))
                    bm_target.faces.new((v00, v11, v01))
                else:
                    bm_target.faces.new((v00, v10, v01))
                    bm_target.faces.new((v10, v11, v01))

    # Subtle uniform bright gold / bright silver foil tones (contrast comes from specular crinkle normals, not dark brown paint!)
    gold_palette = [
        hex_to_linear(0xFCE06A),
        hex_to_linear(0xF5D252),
        hex_to_linear(0xFFE678),
        hex_to_linear(0xEFC844),
    ]
    silver_palette = [
        hex_to_linear(0xE2E7EC),
        hex_to_linear(0xD4DBE2),
        hex_to_linear(0xECF0F4),
        hex_to_linear(0xCCD4DC),
    ]
    set_bm_vcol(bm_gold, lambda f: gold_palette[int(abs(f.calc_center_median().x * 13 + f.calc_center_median().y * 17 + f.calc_center_median().z * 29)) % len(gold_palette)])
    set_bm_vcol(bm_foil_silver, lambda f: silver_palette[int(abs(f.calc_center_median().x * 19 + f.calc_center_median().y * 11 + f.calc_center_median().z * 23)) % len(silver_palette)])

    new_mesh_obj("DescentFoilGold", bm_gold, mat_gold, parent, smooth=False)
    new_mesh_obj("DescentFoilSilver", bm_foil_silver, mat_copper, parent, smooth=False)

    # 2. Structural frame ribs, top deck, bottom heat shield, outrigger boxes & MESA bay
    bm_dark = bmesh.new()
    bm_silver = bmesh.new()

    # Top octagonal deck plate + bottom octagonal base plate
    top_ring = [bm_dark.verts.new(Vector((p.x * 0.99, p.y * 0.99, z_top + 0.02))) for p in top_pts]
    bm_dark.faces.new(top_ring)
    bot_ring = [bm_dark.verts.new(Vector((p.x * 0.97, p.y * 0.97, z_bot - 0.02))) for p in reversed(bot_pts)]
    bm_dark.faces.new(bot_ring)

    # Perimeter upper & lower structural flange rails
    for i in range(8):
        j = (i + 1) % 8
        add_tube(bm_dark, Vector((top_pts[i].x, top_pts[i].y, z_top + 0.01)),
                 Vector((top_pts[j].x, top_pts[j].y, z_top + 0.01)), 0.042, segs=8)
        add_tube(bm_dark, Vector((bot_pts[i].x, bot_pts[i].y, z_bot)),
                 Vector((bot_pts[j].x, bot_pts[j].y, z_bot)), 0.042, segs=8)
        # Vertical corner structural posts
        add_tube(bm_dark, Vector((bot_pts[i].x * 1.01, bot_pts[i].y * 1.01, z_bot)),
                 Vector((top_pts[i].x * 1.01, top_pts[i].y * 1.01, z_top + 0.01)), 0.038, segs=8)

    # 4 cardinal dark thermal/outrigger panels (where landing legs attach)
    for k in range(4):
        ang = k * math.pi / 2.0
        # Cardinal directions: k=0 -> -Y, k=1 -> +X, k=2 -> +Y, k=3 -> -X
        dx = math.sin(ang)
        dy = -math.cos(ang)
        cx, cy = dx * 1.66, dy * 1.66
        add_beveled_box(bm_dark, (cx, cy, 2.74), (0.68, 0.14, 0.42), (0, 0, ang), bevel_width=0.015)
        add_beveled_box(bm_silver, (cx + dx * 0.06, cy + dy * 0.06, 2.76), (0.46, 0.08, 0.22), (0, 0, ang), bevel_width=0.01)
        # Lower strut anchor brackets
        for side in (-1, 1):
            tx, ty = -dy * 0.56 * side, dx * 0.56 * side
            add_beveled_box(bm_dark, (dx * 1.56 + tx, dy * 1.56 + ty, 1.52), (0.16, 0.16, 0.20), (0, 0, ang), bevel_width=0.01)

    # MESA (Modularized Equipment Stowage Assembly) on front-left diagonal (-X, -Y)
    add_beveled_box(bm_dark, (-1.28, -1.28, 1.98), (0.76, 0.22, 0.64), (0, 0, -math.pi / 4), bevel_width=0.015)
    add_beveled_box(bm_silver, (-1.34, -1.34, 2.02), (0.58, 0.08, 0.42), (0, 0, -math.pi / 4), bevel_width=0.008)

    # Interstage attachment struts & silver thermal baffle ring on top deck
    add_lathe(bm_silver, [(1.28, 3.04), (1.34, 3.08), (1.30, 3.16), (1.18, 3.16)], segs=16, close_top=True)
    for k in range(4):
        a = k * math.pi / 2.0 + math.pi / 4.0
        add_tube(bm_silver, (math.cos(a) * 1.45, math.sin(a) * 1.45, 3.04),
                 (math.cos(a) * 1.24, math.sin(a) * 1.24, 3.24), 0.055, segs=8)

    # Bottom silver/inconel engine skirt collar
    add_lathe(bm_silver, [(0.82, 1.26), (0.96, 1.22), (0.92, 1.14), (0.76, 1.14)], segs=20)

    new_mesh_obj("DescentStructureDark", bm_dark, mat_dark, parent, smooth=False)
    new_mesh_obj("DescentTrimSilver", bm_silver, mat_silver, parent, smooth=True)


def build_descent_engine(parent, mat_engine, mat_silver):
    """Build the ribbed Apollo Descent Propulsion System (DPS) engine bell."""
    bm_eng = bmesh.new()
    # Authentic flared ablative carbon bell (z=1.18 down to z=0.46)
    profile = [
        (0.32, 1.18),
        (0.42, 1.04),
        (0.56, 0.86),
        (0.68, 0.68),
        (0.76, 0.50),
        (0.77, 0.46),
        (0.73, 0.46),
        (0.64, 0.68),
        (0.44, 1.02),
        (0.28, 1.14),
    ]
    add_lathe(bm_eng, profile, segs=28, close_top=False)

    # Circumferential stiffening rings along the bell
    for r, z in [(0.47, 0.96), (0.60, 0.78), (0.71, 0.60), (0.78, 0.48)]:
        ring_prof = [(r - 0.01, z + 0.016), (r + 0.022, z + 0.012), (r + 0.022, z - 0.012), (r - 0.01, z - 0.016)]
        add_lathe(bm_eng, ring_prof, segs=28)

    new_mesh_obj("DescentEngineBell", bm_eng, mat_engine, parent, smooth=True)

    # Gimbal actuator struts around engine throat
    bm_gim = bmesh.new()
    for k in range(4):
        a = k * math.pi / 2.0 + math.pi / 4.0
        add_tube(bm_gim, (math.cos(a) * 0.46, math.sin(a) * 0.46, 0.96),
                 (math.cos(a) * 0.96, math.sin(a) * 0.96, 1.24), 0.028, segs=8)
    new_mesh_obj("DescentEngineGimbal", bm_gim, mat_silver, parent, smooth=True)


def build_landing_gear_and_ladder(parent, mat_alu, mat_gold, mat_dark, mat_footpad, mat_plaque):
    """Build 4 articulated Apollo landing legs, named Footpad_0..3, probes, porch & 9-rung ladder."""
    bm_alu = bmesh.new()
    bm_leg_foil = bmesh.new()
    bm_dark = bmesh.new()
    bm_plaque = bmesh.new()

    pad_r = 3.17
    for i in range(4):
        # i=0: front (-Y in Blender -> +Z in Three.js)
        # i=1: right (+X)
        # i=2: back (+Y -> -Z in Three.js)
        # i=3: left (-X)
        ang = i * math.pi / 2.0
        dx = math.sin(ang)
        dy = -math.cos(ang)
        tx = -dy  # tangent right
        ty = dx

        # Key attachment joints
        pad_center = Vector((dx * pad_r, dy * pad_r, 0.0))
        ankle = Vector((dx * pad_r, dy * pad_r, 0.16))
        upper_hinge = Vector((dx * 1.98, dy * 1.98, 2.86))
        mid_sleeve = upper_hinge.lerp(ankle, 0.56)
        lower_brace_pt = upper_hinge.lerp(ankle, 0.72)

        # Outrigger upper V-truss connecting descent stage corners to upper_hinge
        for side in (-1, 1):
            hull_top = Vector((dx * 1.62 + tx * 0.56 * side, dy * 1.62 + ty * 0.56 * side, 2.94))
            hull_mid = Vector((dx * 1.56 + tx * 0.56 * side, dy * 1.56 + ty * 0.56 * side, 2.48))
            add_tube(bm_alu, hull_top, upper_hinge, 0.044, segs=10)
            add_tube(bm_alu, hull_mid, upper_hinge, 0.036, segs=10)

        # Primary strut upper sleeve (wrapped in crinkled gold Kapton!)
        add_tube(bm_leg_foil, upper_hinge, mid_sleeve, 0.105, 0.095, segs=12)
        # Locking collar & hinge clevis
        add_tube(bm_dark, upper_hinge, upper_hinge.lerp(ankle, 0.07), 0.12, segs=12)
        add_tube(bm_dark, mid_sleeve.lerp(upper_hinge, 0.06), mid_sleeve.lerp(ankle, 0.05), 0.108, segs=12)

        # Primary strut lower telescoping aluminum piston (extends slightly below ankle into pad cup)
        add_tube(bm_alu, mid_sleeve, Vector((ankle.x, ankle.y, ankle.z - 0.06)), 0.062, 0.056, segs=12)

        # Secondary A-frame deployment struts (pair from lower descent hull to mid_sleeve)
        for side in (-1, 1):
            hull_bot = Vector((dx * 1.54 + tx * 0.58 * side, dy * 1.54 + ty * 0.58 * side, 1.50))
            add_tube(bm_alu, hull_bot, mid_sleeve, 0.038, segs=10)
            # Down-lock link from lower hull to lower_brace_pt
            add_tube(bm_alu, hull_bot.lerp(mid_sleeve, 0.42), lower_brace_pt, 0.028, segs=8)

        # Inward drag strut from descent stage underside to lower primary strut
        under_anchor = Vector((dx * 1.44, dy * 1.44, 1.32))
        add_tube(bm_alu, under_anchor, lower_brace_pt, 0.034, segs=10)

        # Build individual named Footpad_i centered at its own origin (dx*3.17, dy*3.17, 0)
        # so runtime JS can snap each pad to exact crater floorY without moving the hull!
        bm_pad = bmesh.new()
        pad_profile = [
            (0.01, -0.045),
            (0.36, -0.045),
            (0.47, 0.015),
            (0.49, 0.068),
            (0.45, 0.088),
            (0.38, 0.070),
            (0.24, 0.115),
            (0.14, 0.175),
            (0.10, 0.175),
            (0.08, 0.105),
        ]
        add_lathe(bm_pad, pad_profile, segs=24, close_bottom=True)

        # Surface-sensing contact probe on non-ladder legs (i = 1, 2, 3), slightly bent on touchdown
        if i != 0:
            probe_start = Vector((dx * 0.44, dy * 0.44, 0.06))
            probe_bend = Vector((dx * 0.92 + tx * 0.18, dy * 0.92 + ty * 0.18, 0.04))
            probe_tip = Vector((dx * 1.28 + tx * 0.36, dy * 1.28 + ty * 0.36, 0.01))
            add_tube(bm_pad, probe_start, probe_bend, 0.012, segs=6)
            add_tube(bm_pad, probe_bend, probe_tip, 0.010, segs=6)

        # Vertex color: dusty lunar regolith underneath, warm anodized gold-aluminum on top dish
        dust_col = hex_to_linear(0x7E7A75)
        gold_dish = hex_to_linear(0xC29D5C)
        set_bm_vcol(bm_pad, lambda f: tuple(
            dust_col[k] + (gold_dish[k] - dust_col[k]) * max(0.0, min(1.0, (f.calc_center_median().z - 0.005) / 0.12))
            for k in range(4)
        ))
        pad_obj = new_mesh_obj(f"Footpad_{i}", bm_pad, mat_footpad, parent, smooth=True)
        pad_obj.location = pad_center

        # Front Porch & 9-Rung Ladder on Leg 0 (front, -Y)
        if i == 0:
            # Porch platform right below the forward egress hatch
            porch_z = 3.12
            porch_y = -1.78
            add_beveled_box(bm_dark, (0.0, porch_y, porch_z), (0.98, 0.56, 0.055), bevel_width=0.008)
            # Porch grating slats
            for s in range(-3, 4):
                add_beveled_box(bm_alu, (s * 0.13, porch_y, porch_z + 0.032), (0.04, 0.50, 0.016), bevel_width=0.003)
            # Porch underside diagonal supports to descent stage
            for side in (-1, 1):
                add_tube(bm_alu, (side * 0.44, -1.66, 2.74), (side * 0.44, porch_y - 0.22, porch_z), 0.024, segs=8)
                # Side safety handrails
                add_tube(bm_alu, (side * 0.47, -1.52, porch_z + 0.02), (side * 0.47, porch_y - 0.24, porch_z + 0.36), 0.018, segs=8)
                add_tube(bm_alu, (side * 0.47, porch_y - 0.24, porch_z + 0.02), (side * 0.47, porch_y - 0.24, porch_z + 0.36), 0.018, segs=8)

            # 9-rung Apollo ladder mounted cleanly along the front primary strut
            lad_bot = upper_hinge.lerp(ankle, 0.80) + Vector((0, -0.14, 0.02))
            lad_top = Vector((0, porch_y - 0.24, porch_z + 0.02))
            rail_half = 0.23
            for side in (-1, 1):
                add_tube(bm_alu, lad_bot + Vector((side * rail_half, 0, 0)),
                         lad_top + Vector((side * rail_half, 0, 0)), 0.022, segs=8)
            for r_idx in range(9):
                t = r_idx / 8.0
                rp = lad_bot.lerp(lad_top, t)
                add_beveled_box(bm_alu, rp, (rail_half * 2.0 + 0.03, 0.052, 0.028), bevel_width=0.004)
            # Ladder standoff brackets to primary strut
            for t in (0.18, 0.55, 0.88):
                lp = lad_bot.lerp(lad_top, t)
                sp = lp + Vector((0, 0.14, 0.0))
                for side in (-1, 1):
                    add_tube(bm_dark, lp + Vector((side * rail_half, 0, 0)),
                             sp + Vector((side * 0.08, 0, 0)), 0.016, segs=6)

            # Commemorative plaque flush between rungs 3 and 5 ("WE CAME IN PEACE FOR ALL MANKIND")
            plaque_pos = lad_bot.lerp(lad_top, 0.44) + Vector((0, 0.025, 0))
            lad_dir = (lad_top - lad_bot).normalized()
            pitch = -math.atan2(lad_dir.y, lad_dir.z)
            add_beveled_box(bm_plaque, plaque_pos, (0.34, 0.018, 0.24), (pitch, 0, 0), bevel_width=0.003)

    # Color the gold-wrapped primary strut sleeves with luminous Kapton variation
    gold_leg = [hex_to_linear(0xF4C240), hex_to_linear(0xE2A62C), hex_to_linear(0xFFD25A)]
    set_bm_vcol(bm_leg_foil, lambda f: gold_leg[int(abs(f.calc_center_median().z * 11 + f.calc_center_median().x * 7)) % len(gold_leg)])

    new_mesh_obj("LandingGearAluminum", bm_alu, mat_alu, parent, smooth=True)
    new_mesh_obj("LandingGearFoilSleeves", bm_leg_foil, mat_gold, parent, smooth=False)
    new_mesh_obj("LandingGearHardware", bm_dark, mat_dark, parent, smooth=False)
    new_mesh_obj("CommemorativePlaque", bm_plaque, mat_plaque, parent, smooth=False)


def build_ascent_stage(parent, mat_light, mat_mid, mat_dark, mat_gold, mat_alu, mat_glass, mat_engine):
    """Build the iconic bug-like asymmetric Apollo LM Ascent Stage."""
    bm_light = bmesh.new()
    bm_mid = bmesh.new()
    bm_dark = bmesh.new()
    bm_gold = bmesh.new()
    bm_alu = bmesh.new()
    bm_glass = bmesh.new()
    bm_eng = bmesh.new()

    # --- 1. Central Crew Cabin (faceted multi-tier hull, z = 3.12 to 5.18) ---
    # Forward face is flat/canted (-Y), roof narrows to docking deck, sides flare for pods
    cabin_layers = [
        # (z, rx, ry_front, ry_back, chamfer)
        (3.14, 1.18, 1.24, 1.02, 0.62),
        (3.56, 1.38, 1.50, 1.18, 0.64),
        (4.56, 1.34, 1.32, 1.14, 0.62),
        (5.06, 1.02, 0.94, 0.88, 0.58),
        (5.18, 0.88, 0.78, 0.76, 0.56),
    ]

    def make_cabin_ring(z, rx, ry_f, ry_b, ch):
        cx = rx * ch
        cy_f = ry_f * ch
        cy_b = ry_b * ch
        return [
            Vector((-cx, -ry_f, z)),
            Vector((cx, -ry_f, z)),
            Vector((rx, -cy_f, z)),
            Vector((rx, cy_b, z)),
            Vector((cx, ry_b, z)),
            Vector((-cx, ry_b, z)),
            Vector((-rx, cy_b, z)),
            Vector((-rx, -cy_f, z)),
        ]

    # Lower dark thermal belly (tier 0->1), upper light/mid hull (tiers 1->4)
    rings = [make_cabin_ring(*layer) for layer in cabin_layers]
    for r in range(len(rings) - 1):
        target_bm = bm_dark if r == 0 else (bm_light if r in (1, 2) else bm_mid)
        rA, rB = rings[r], rings[r + 1]
        for i in range(8):
            j = (i + 1) % 8
            # Alternate side panel shading by routing side-rear facets to bm_mid
            bm_use = bm_mid if (r in (1, 2) and i in (3, 4, 5)) else target_bm
            v0 = bm_use.verts.new(rA[i])
            v1 = bm_use.verts.new(rA[j])
            v2 = bm_use.verts.new(rB[j])
            v3 = bm_use.verts.new(rB[i])
            bm_use.faces.new((v0, v1, v2, v3))

    # Roof cap
    roof_verts = [bm_mid.verts.new(p) for p in rings[-1]]
    bm_mid.faces.new(roof_verts)

    # --- 2. Forward Face Brow, Recessed Triangular Windows & Forward Egress Hatch ---
    # Front face slope between z=3.56 (y=-1.50) and z=4.56 (y=-1.32)
    def front_y(z):
        t = (z - 3.56) / (4.56 - 3.56)
        return -1.50 + t * 0.18

    # Overhanging visor / brow above windows (iconic LM "eyebrow")
    add_beveled_box(bm_dark, (0.0, front_y(4.56) - 0.08, 4.58), (1.64, 0.24, 0.12), (-0.18, 0, 0), bevel_width=0.015)

    # Two canted triangular windows (deeply recessed dark frame + angled reflective glass)
    for side in (-1, 1):
        # Triangular vertices in (x, z) on front face: wide outer top, narrow inner bottom
        tri_pts = [
            (side * 0.16, 4.44),
            (side * 0.86, 4.38),
            (side * 0.70, 3.92),
        ]
        if side == -1:
            tri_pts.reverse()

        cx = sum(p[0] for p in tri_pts) / 3.0
        cz = sum(p[1] for p in tri_pts) / 3.0

        def scaled_tri(scale, y_off):
            pts = []
            for x, z in tri_pts:
                sx = cx + (x - cx) * scale
                sz = cz + (z - cz) * scale
                pts.append(Vector((sx, front_y(sz) - y_off, sz)))
            return pts

        outer = scaled_tri(1.06, 0.025)
        inner = scaled_tri(0.82, 0.048)
        glass = scaled_tri(0.80, 0.018)

        # Frame bezel around recessed window
        vo = [bm_dark.verts.new(p) for p in outer]
        vi = [bm_dark.verts.new(p) for p in inner]
        for k in range(3):
            kn = (k + 1) % 3
            bm_dark.faces.new((vo[k], vo[kn], vi[kn], vi[k]))
        # Recessed glass pane
        vg = [bm_glass.verts.new(p) for p in glass]
        bm_glass.faces.new(vg)

    # Forward Egress Hatch (square with beveled frame, recessed panel, latch handle)
    hatch_z = 3.54
    hatch_y = -1.48
    add_beveled_box(bm_dark, (0.0, hatch_y - 0.04, hatch_z), (0.86, 0.12, 0.72), (-0.16, 0, 0), bevel_width=0.018)
    add_beveled_box(bm_light, (0.0, hatch_y - 0.08, hatch_z), (0.70, 0.06, 0.56), (-0.16, 0, 0), bevel_width=0.012)
    # Hatch latch & grab handle
    add_beveled_box(bm_dark, (0.22, hatch_y - 0.12, hatch_z), (0.08, 0.05, 0.12), (-0.16, 0, 0), bevel_width=0.006)
    add_tube(bm_alu, (-0.18, hatch_y - 0.12, hatch_z + 0.18), (0.18, hatch_y - 0.12, hatch_z + 0.18), 0.014, segs=8)

    # --- 3. Asymmetric Side Tank Bulges (Oxidizer starboard +X, Fuel port -X) ---
    # Starboard (+X) large faceted oxidizer tank bulge
    add_beveled_box(bm_light, (1.42, -0.05, 4.02), (0.58, 1.38, 1.18), (0, 0.08, 0), bevel_width=0.08, segments=2)
    add_beveled_box(bm_dark, (1.70, -0.05, 4.02), (0.06, 0.76, 0.56), (0, 0.08, 0), bevel_width=0.01)
    # Gold Kapton thermal strip under starboard pod
    add_beveled_box(bm_gold, (1.38, -0.05, 3.40), (0.48, 1.24, 0.16), (0, 0.14, 0), bevel_width=0.02)

    # Port (-X) fuel tank & ECS pod (distinct silhouette!)
    add_beveled_box(bm_mid, (-1.40, 0.04, 4.04), (0.54, 1.32, 1.12), (0, -0.08, 0), bevel_width=0.08, segments=2)
    add_beveled_box(bm_light, (-1.66, -0.10, 4.10), (0.08, 0.62, 0.68), (0, -0.08, 0), bevel_width=0.015)
    add_beveled_box(bm_gold, (-1.36, 0.04, 3.42), (0.46, 1.18, 0.16), (0, -0.14, 0), bevel_width=0.02)

    # --- 4. Aft Equipment Bay (+Y rear protrusion, gives true bug-like profile!) ---
    add_beveled_box(bm_mid, (0.0, 1.28, 4.18), (1.76, 0.88, 1.22), (0.06, 0, 0), bevel_width=0.06, segments=2)
    # Recessed rear thermal radiator panel & louvers
    add_beveled_box(bm_dark, (0.0, 1.72, 4.22), (1.16, 0.08, 0.74), (0.06, 0, 0), bevel_width=0.012)
    for k in range(-3, 4):
        add_beveled_box(bm_alu, (0.0, 1.76, 4.22 + k * 0.095), (1.02, 0.03, 0.024), (0.06, 0, 0), bevel_width=0.004)
    # Rear helium tank spherical bulge & gold foil belly wrap
    add_beveled_box(bm_gold, (0.0, 1.24, 3.52), (1.62, 0.76, 0.22), (0.08, 0, 0), bevel_width=0.025)

    # --- 5. Four Protruding RCS Thruster Quads (45° corners, each with 4 miniature bells!) ---
    rcs_positions = [
        (1.56, -0.92, 4.16, -0.62),
        (-1.56, -0.92, 4.16, 0.62),
        (1.52, 0.86, 4.18, -2.52),
        (-1.52, 0.86, 4.18, 2.52),
    ]
    for rx, ry, rz, yaw in rcs_positions:
        # Mounting bracket from hull
        add_beveled_box(bm_dark, (rx * 0.88, ry * 0.88, rz), (0.34, 0.26, 0.26), (0, 0, yaw), bevel_width=0.015)
        # White/light-grey thermal blanket thruster housing
        add_beveled_box(bm_light, (rx, ry, rz), (0.24, 0.28, 0.30), (0, 0, yaw), bevel_width=0.02)
        # 4 conical RCS thruster nozzles: up, down, forward/back, outward
        up_p = Vector((rx, ry, rz + 0.14))
        dn_p = Vector((rx, ry, rz - 0.14))
        add_tube(bm_eng, up_p, up_p + Vector((0, 0, 0.22)), 0.032, 0.068, segs=10, cap_ends=False)
        add_tube(bm_eng, dn_p, dn_p + Vector((0, 0, -0.22)), 0.032, 0.068, segs=10, cap_ends=False)

        out_dir = Vector((rx, ry, 0)).normalized()
        tan_dir = Vector((-out_dir.y, out_dir.x, 0))
        o_p = Vector((rx, ry, rz)) + out_dir * 0.12
        add_tube(bm_eng, o_p, o_p + out_dir * 0.20, 0.030, 0.064, segs=10, cap_ends=False)
        t_sign = 1.0 if ry < 0 else -1.0
        t_p = Vector((rx, ry, rz)) + tan_dir * (0.12 * t_sign)
        add_tube(bm_eng, t_p, t_p + tan_dir * (0.20 * t_sign), 0.030, 0.064, segs=10, cap_ends=False)

        # Curved dark plume deflector shield beneath downward thruster
        add_beveled_box(bm_dark, (rx * 0.96, ry * 0.96, rz - 0.44), (0.28, 0.28, 0.03), (0, 0, yaw), bevel_width=0.005)

    # --- 6. Overhead Docking Tunnel & Top Antenna / Radar Array ---
    # Circular docking collar on roof
    add_lathe(bm_light, [(0.52, 5.16), (0.52, 5.34), (0.48, 5.38), (0.40, 5.38), (0.40, 5.26)],
              segs=20, center=(0.0, 0.14, 0.0), close_top=True)
    add_lathe(bm_dark, [(0.42, 5.34), (0.42, 5.40), (0.36, 5.40)],
              segs=20, center=(0.0, 0.14, 0.0), close_top=True)

    # Rendezvous Radar Dish (front-top center, tilted forward toward -Y)
    rr_base = Vector((0.0, -0.82, 5.14))
    rr_hub = Vector((0.0, -0.90, 5.56))
    add_tube(bm_alu, rr_base, rr_hub, 0.042, 0.034, segs=10)
    add_beveled_box(bm_dark, rr_hub, (0.22, 0.18, 0.14), bevel_width=0.015)
    dish_prof = [(0.02, 0.0), (0.14, 0.02), (0.28, 0.09), (0.36, 0.18), (0.37, 0.17), (0.28, 0.07), (0.02, -0.02)]
    add_lathe(bm_light, dish_prof, segs=22, center=rr_hub + Vector((0, -0.08, 0.08)), rot_euler=(1.15, 0.0, 0.0))
    # Feed horn rod
    add_tube(bm_dark, rr_hub + Vector((0, -0.08, 0.08)), rr_hub + Vector((0, -0.34, 0.20)), 0.018, 0.012, segs=8)

    # S-Band Steerable High-Gain Dish Antenna (right-top, taller gimbal mast)
    sb_base = Vector((0.76, -0.36, 5.12))
    sb_hub = Vector((0.96, -0.44, 5.88))
    add_tube(bm_alu, sb_base, sb_hub, 0.038, 0.030, segs=10)
    add_beveled_box(bm_dark, sb_hub, (0.18, 0.18, 0.14), bevel_width=0.015)
    sb_prof = [(0.02, 0.0), (0.16, 0.025), (0.34, 0.11), (0.46, 0.23), (0.47, 0.21), (0.34, 0.09), (0.02, -0.025)]
    sb_rot = (0.72, 0.28, -0.35)
    add_lathe(bm_alu, sb_prof, segs=24, center=sb_hub + Vector((0.04, -0.04, 0.06)), rot_euler=sb_rot)
    # Feed horn on S-band dish
    sb_dir = Euler(sb_rot, "XYZ").to_matrix() @ Vector((0, 0, 1))
    add_tube(bm_dark, sb_hub + Vector((0.04, -0.04, 0.06)),
             sb_hub + Vector((0.04, -0.04, 0.06)) + sb_dir * 0.36, 0.016, 0.026, segs=8)

    # VHF Whip & Cross-Dipole Antennas (left-top and aft-top)
    add_tube(bm_alu, (-0.72, -0.26, 5.12), (-0.86, -0.30, 5.96), 0.018, 0.010, segs=8)
    add_tube(bm_alu, (-1.04, -0.30, 5.74), (-0.68, -0.30, 5.74), 0.010, segs=6)
    add_tube(bm_alu, (-0.86, -0.48, 5.74), (-0.86, -0.12, 5.74), 0.010, segs=6)
    # Aft omni whip
    add_tube(bm_alu, (-0.48, 1.38, 4.82), (-0.54, 1.48, 5.76), 0.016, 0.008, segs=8)

    # Subtle vertex color panel variation for gold trim on ascent stage
    gold_trim = [hex_to_linear(0xDFA22C), hex_to_linear(0xC9881E)]
    set_bm_vcol(bm_gold, lambda f: gold_trim[int(abs(f.calc_center_median().x * 9 + f.calc_center_median().y * 13)) % 2])

    new_mesh_obj("AscentHullLight", bm_light, mat_light, parent, smooth=False)
    new_mesh_obj("AscentHullMid", bm_mid, mat_mid, parent, smooth=False)
    new_mesh_obj("AscentHardwareDark", bm_dark, mat_dark, parent, smooth=False)
    new_mesh_obj("AscentGoldTrim", bm_gold, mat_gold, parent, smooth=False)
    new_mesh_obj("AscentAntennasAlu", bm_alu, mat_alu, parent, smooth=True)
    new_mesh_obj("AscentWindowsGlass", bm_glass, mat_glass, parent, smooth=False)
    new_mesh_obj("AscentRCSNozzles", bm_eng, mat_engine, parent, smooth=True)


def render_previews(preview_dir):
    """Render 3 quick multi-angle studio preview PNGs via Workbench/EEVEE for visual QA."""
    preview_dir.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 960
    scene.render.resolution_y = 720
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX"

    # Dark lunar space background with crisp sun + earthshine fill
    world = bpy.data.worlds.new("LunarPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.012, 0.015, 0.025, 1.0)
        bg.inputs["Strength"].default_value = 0.6

    # Harsh Apollo sun
    sun_data = bpy.data.lights.new("ApolloSun", type="SUN")
    sun_data.energy = 5.0
    sun_data.color = (1.0, 0.98, 0.94)
    sun_obj = bpy.data.objects.new("ApolloSun", sun_data)
    bpy.context.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = Euler((math.radians(52), math.radians(-18), math.radians(38)), "XYZ")

    # Cool blue Earthshine fill
    fill_data = bpy.data.lights.new("EarthshineFill", type="SUN")
    fill_data.energy = 1.1
    fill_data.color = (0.55, 0.75, 1.0)
    fill_obj = bpy.data.objects.new("EarthshineFill", fill_data)
    bpy.context.collection.objects.link(fill_obj)
    fill_obj.rotation_euler = Euler((math.radians(40), math.radians(25), math.radians(-135)), "XYZ")

    # Simple lunar regolith ground plane
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, -0.02))
    ground = bpy.context.active_object
    g_mat = make_material("PreviewRegolith", 0x5A5D62, roughness=0.92, metallic=0.0)
    ground.data.materials.append(g_mat)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 45
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    target = Vector((0.0, 0.0, 2.95))
    shots = [
        ("01-front34.png", Vector((6.2, -8.2, 3.6))),
        ("02-left-ladder.png", Vector((-5.6, -7.8, 3.2))),
        ("03-rear34.png", Vector((-6.4, 8.2, 4.2))),
    ]
    for fname, pos in shots:
        cam_obj.location = pos
        direction = (target - pos).normalized()
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(preview_dir / fname)
        bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

    root = bpy.data.objects.new("ApolloLunarLander", None)
    bpy.context.collection.objects.link(root)

    # Create PBR materials tuned for Three.js r187 AgX + lunarCrater HDRI
    # High-gloss crinkled metallic gold & silver Kapton/Mylar foil (no dark brown woodgrain!)
    mat_gold = make_material("KaptonGold", 0xF8D65A, roughness=0.18, metallic=0.88, use_vcol=True)
    mat_copper = make_material("KaptonSilver", 0xDDE3EA, roughness=0.18, metallic=0.90, use_vcol=True)
    mat_silver = make_material("InconelSilver", 0xC6CCD2, roughness=0.30, metallic=0.84)
    mat_light = make_material("AscentLightPanel", 0xBCC3C8, roughness=0.46, metallic=0.34)
    mat_mid = make_material("AscentMidPanel", 0x7A848C, roughness=0.50, metallic=0.40)
    mat_dark = make_material("ThermalDarkShield", 0x2F353C, roughness=0.54, metallic=0.36)
    mat_alu = make_material("AerospaceAluminum", 0xC6CCD0, roughness=0.32, metallic=0.72)
    mat_engine = make_material("AblativeCarbonNozzle", 0x383C42, roughness=0.56, metallic=0.45)
    mat_glass = make_material("CockpitGlass", 0x1D394A, roughness=0.10, metallic=0.18,
                              emissive_hex=0x2B566E, emissive_strength=0.22)
    mat_footpad = make_material("FootpadDustyMetal", 0xB8985E, roughness=0.72, metallic=0.30, use_vcol=True)
    mat_plaque = make_material("CommemorativePlaque", 0xD2D7DC, roughness=0.25, metallic=0.86)

    build_crinkled_descent_foil(root, mat_gold, mat_copper, mat_dark, mat_silver)
    build_descent_engine(root, mat_engine, mat_silver)
    build_landing_gear_and_ladder(root, mat_alu, mat_gold, mat_dark, mat_footpad, mat_plaque)
    build_ascent_stage(root, mat_light, mat_mid, mat_dark, mat_gold, mat_alu, mat_glass, mat_engine)

    # Export clean GLB before adding preview lights/camera/ground
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for child in root.children_recursive:
        child.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=str(OUTPUT_GLB),
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_materials="EXPORT",
    )

    # Print triangle & object stats
    tris = 0
    meshes = 0
    for child in root.children_recursive:
        if child.type == "MESH":
            meshes += 1
            child.data.calc_loop_triangles()
            tris += len(child.data.loop_triangles)
    size_kb = OUTPUT_GLB.stat().st_size / 1024.0
    print(f"[apollo-lander] Exported {OUTPUT_GLB} ({size_kb:.1f} KB, {meshes} meshes, {tris} tris)")

    if "--preview" in sys.argv:
        idx = sys.argv.index("--preview")
        out_dir = Path(sys.argv[idx + 1]) if idx + 1 < len(sys.argv) else (REPO_ROOT / "captures" / "apollo-lander")
        render_previews(out_dir)


if __name__ == "__main__":
    main()
