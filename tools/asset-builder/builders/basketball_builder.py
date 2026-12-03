"""Parametric Basketball Skin Builder (classic leather, ABA tricolor, lunar alloy, trophy gold).

Generates a regulation or game-scale basketball resting on Z = 0 (center at Z = radius),
with real sculpted rubber seam ribs and multi-panel color zones via vertex colors / submeshes.
Emits named anchor empty: `BallCenter`.
"""
import math

import bmesh
from mathutils import Vector

from core.materials import make_material
from core.primitives import add_ellipsoid, hex_to_linear, make_empty, new_mesh_obj, set_vcol


def _panel_color(normal, style, palette):
    x, y, z = normal.x, normal.y, normal.z
    if style == "tricolor_money":
        # Classic ABA red / white / blue alternating panels around longitude
        ang = math.atan2(y, x)
        band = int(math.floor((ang + math.pi) / (math.pi / 3.0))) % 3
        return palette[band]
    if style == "sci_fi_lunar":
        # Equatorial tech-band + polar dark alloy caps
        if abs(z) > 0.72:
            return palette[1]
        return palette[0] if (x * y >= 0) else palette[2]
    # Classic leather / trophy gold: subtle panel-to-panel warmth variation
    idx = (1 if x >= 0 else 0) + (2 if y >= 0 else 0)
    return palette[idx % len(palette)]


def _add_seam_ring(bm, radius, tube_r, point_fn, segs=48, ring_segs=8):
    loops = []
    pts = [point_fn(2.0 * math.pi * i / segs) for i in range(segs)]
    for i in range(segs):
        p = pts[i]
        p_next = pts[(i + 1) % segs]
        p_prev = pts[(i - 1) % segs]
        tang = (p_next - p_prev).normalized()
        n = p.normalized()
        binorm = tang.cross(n).normalized()
        loop = []
        for j in range(ring_segs):
            b = 2.0 * math.pi * j / ring_segs
            off = (n * math.cos(b) + binorm * math.sin(b)) * tube_r
            loop.append(bm.verts.new(p + off))
        loops.append(loop)
    for i in range(segs):
        inext = (i + 1) % segs
        for j in range(ring_segs):
            jnext = (j + 1) % ring_segs
            bm.faces.new((loops[i][j], loops[inext][j], loops[inext][jnext], loops[i][jnext]))


def build(preset):
    p = preset["params"]
    mats_cfg = preset.get("materials", {})
    style = p.get("style", "classic_8panel")
    radius = float(p.get("radius_m", 0.12))
    rib_w = float(p.get("rib_radius_m", radius * 0.022))

    root = make_empty(preset.get("name", "Basketball"))
    center = Vector((0.0, 0.0, radius))
    make_empty("BallCenter", tuple(center), parent=root)

    # Panel color palette
    raw_palette = p.get("panel_colors", ["#C85A24", "#BE521E", "#CE6028", "#C25520"])
    palette = [hex_to_linear(c) for c in raw_palette]

    m_shell = make_material("BallShell", mats_cfg.get("shell", {"color": "#C85A24", "roughness": 0.66, "metallic": 0.0}), use_vcol=True)
    m_rib = make_material("BallRibs", mats_cfg.get("ribs", "rubber_caster"))

    bm_shell = bmesh.new()
    add_ellipsoid(bm_shell, center, (radius, radius, radius), segs=32, rings=20)
    set_vcol(bm_shell, lambda f: _panel_color((f.calc_center_median() - center).normalized(), style, palette))

    # Sculpted basketball rubber seam ribs (equator, prime meridian, and twin curved side channels)
    bm_ribs = bmesh.new()
    rr = radius * 1.003

    # 1. Equator rib (XY plane)
    _add_seam_ring(bm_ribs, rr, rib_w, lambda a: center + Vector((math.cos(a) * rr, math.sin(a) * rr, 0.0)))
    # 2. Meridian rib (XZ plane)
    _add_seam_ring(bm_ribs, rr, rib_w, lambda a: center + Vector((math.cos(a) * rr, 0.0, math.sin(a) * rr)))
    # 3. Classic curved side S-seams on +Y and -Y hemispheres
    for sy in (-1.0, 1.0):
        def side_curve(a, sign=sy):
            # Closed peanut-like oval on the ±Y side of the basketball
            u = math.cos(a) * 0.72
            v = math.sin(a) * 0.56
            w = math.sqrt(max(0.02, 1.0 - u * u - v * v)) * sign
            return center + Vector((u, w, v)).normalized() * rr
        _add_seam_ring(bm_ribs, rr, rib_w, side_curve)

    new_mesh_obj("BallShellMesh", bm_shell, m_shell, root, smooth=True)
    new_mesh_obj("BallRibsMesh", bm_ribs, m_rib, root, smooth=True)

    return root
