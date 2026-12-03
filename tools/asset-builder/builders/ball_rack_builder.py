"""Parametric 5-Ball Shooting Rack Builder (covers indoor NBA, street, wood, sci-fi & holiday courts)."""
import math

import bmesh
from mathutils import Vector

from core.materials import make_material
from core.primitives import add_box, add_lathe, add_tube, add_weathered_plank, make_empty, new_mesh_obj


def build(preset):
    p = preset["params"]
    mats_cfg = preset.get("materials", {})
    style = p.get("style", "pro_arena")
    length = float(p.get("length_m", 1.38))
    height = float(p.get("height_m", 0.82))
    width = float(p.get("width_m", 0.34))
    tilt_deg = float(p.get("rail_tilt_deg", 5.0))
    ball_count = int(p.get("ball_count", 5))
    ball_radius = float(p.get("ball_radius_m", 0.125))
    has_casters = bool(p.get("caster_wheels", style == "pro_arena"))
    has_placard = bool(p.get("side_placard", style in ("pro_arena", "lunar_industrial")))

    root = make_empty(preset.get("name", "BallRack"))

    m_frame = make_material("RackFrame", mats_cfg.get("frame", "steel_dark"))
    m_rail = make_material("RackRail", mats_cfg.get("rail", "steel_brushed"))
    m_accent = make_material("RackAccent", mats_cfg.get("accent", "painted_gold"))
    m_placard = make_material("RackPlacard", mats_cfg.get("placard", "painted_navy"))
    m_foot = make_material("RackFoot", mats_cfg.get("foot", "rubber_caster"))

    bm_frame, bm_rail, bm_accent, bm_placard, bm_foot = (bmesh.new() for _ in range(5))

    half_l = length * 0.5
    half_w = width * 0.5
    tilt_rad = math.radians(tilt_deg)
    foot_h = 0.08 if has_casters else 0.035

    def rail_z(x):
        return height + x * math.tan(tilt_rad)

    # 1. End A-frame legs / trestles
    for sx in (-1, 1):
        lx = sx * (half_l - 0.06)
        top_z = rail_z(lx)
        if style == "rustic_wood":
            # Rustic crossed timber trestle with hemp rope lashings
            for sy in (-1, 1):
                add_tube(bm_frame, (lx, sy * (half_w + 0.07), 0.0), (lx, -sy * (half_w * 0.65), top_z + 0.02), 0.030, 0.026, segs=8)
            add_tube(bm_accent, (lx - 0.04, 0, top_z * 0.52), (lx + 0.04, 0, top_z * 0.52), 0.036, 0.036, segs=10)
        else:
            # Structural vertical/slightly splayed uprights
            for sy in (-1, 1):
                bot_y = sy * (half_w + 0.05)
                top_y = sy * (half_w * 0.72)
                add_tube(bm_frame, (lx, bot_y, foot_h), (lx, top_y, top_z), 0.022, 0.020, segs=10)
            # Lower & mid horizontal crossbars
            add_tube(bm_frame, (lx, -(half_w + 0.05), foot_h + 0.04), (lx, half_w + 0.05, foot_h + 0.04), 0.020, segs=10)
            add_tube(bm_frame, (lx, -(half_w * 0.85), top_z * 0.55), (lx, half_w * 0.85, top_z * 0.55), 0.018, segs=10)

            # Casters or leveled footpads resting flush at Z = 0
            for sy in (-1, 1):
                fy = sy * (half_w + 0.05)
                if has_casters:
                    # Caster fork + rubber wheel bottom at Z = 0
                    add_box(bm_frame, (lx, fy, foot_h - 0.015), (0.04, 0.04, 0.03), bevel=0.004)
                    add_lathe(bm_foot, [(0.01, -0.016), (0.034, -0.016), (0.034, 0.016), (0.01, 0.016)],
                              segs=14, center=(lx, fy, 0.034), rot=(math.pi / 2, 0, 0), close_top=True, close_bot=True)
                else:
                    # Wide aerospace / industrial leveled footpad at Z = 0
                    add_lathe(bm_foot, [(0.01, 0.0), (0.052, 0.0), (0.046, 0.022), (0.024, foot_h)],
                              segs=14, center=(lx, fy, 0.0), close_bot=True)
                    if style == "lunar_industrial":
                        add_box(bm_accent, (lx, fy, foot_h + 0.02), (0.06, 0.06, 0.025), bevel=0.004)

    # 2. Longitudinal cradle rails holding the 5 basketballs + lower tie-bar
    for sy in (-1, 1):
        ry = sy * (ball_radius * 0.72)
        p0 = (-half_l, ry, rail_z(-half_l))
        p1 = (half_l, ry, rail_z(half_l))
        if style == "rustic_wood":
            add_weathered_plank(bm_rail, (0, ry, height), (length + 0.08, 0.048, 0.042),
                                rot=(0, -tilt_rad, 0), segs_x=8, jitter=0.004, seed=10 + sy)
        else:
            add_tube(bm_rail, p0, p1, 0.019, 0.019, segs=12)
        # End-stop curved bumper bars so balls don't roll off
        add_tube(bm_rail, (-half_l, -ry, rail_z(-half_l)), (-half_l, ry, rail_z(-half_l)), 0.018, segs=10)
        add_tube(bm_rail, (half_l, -ry, rail_z(half_l)), (half_l, ry, rail_z(half_l)), 0.018, segs=10)

    # Lower longitudinal brace
    add_tube(bm_frame, (-(half_l - 0.06), 0, foot_h + 0.08), (half_l - 0.06, 0, foot_h + 0.08), 0.020, segs=10)

    # 3. Optional courtside sponsor/ID placard panels on front & back (-Y / +Y)
    if has_placard:
        panel_h = height * 0.34
        panel_z = height * 0.56
        for sy in (-1, 1):
            py = sy * (half_w * 0.78)
            add_box(bm_placard, (0, py, panel_z), (length - 0.16, 0.018, panel_h), rot=(0, -tilt_rad * 0.5, 0), bevel=0.005)
            # Top & bottom metallic/accent trim strips
            add_box(bm_accent, (0, py + sy * 0.010, panel_z + panel_h * 0.48), (length - 0.14, 0.012, 0.022),
                    rot=(0, -tilt_rad * 0.5, 0), bevel=0.003)
            add_box(bm_accent, (0, py + sy * 0.010, panel_z - panel_h * 0.48), (length - 0.14, 0.012, 0.022),
                    rot=(0, -tilt_rad * 0.5, 0), bevel=0.003)

    # 4. Exact BallSlot_0..N-1 anchor empties along the rail centerline
    usable_l = length - ball_radius * 2.2
    for i in range(ball_count):
        u = 0.5 if ball_count == 1 else i / (ball_count - 1)
        bx = (u - 0.5) * usable_l
        bz = rail_z(bx) + math.sqrt(max(0.001, ball_radius ** 2 - (ball_radius * 0.72) ** 2)) + 0.018
        make_empty(f"BallSlot_{i}", (bx, 0.0, bz), parent=root)

    if len(bm_frame.verts):
        new_mesh_obj("RackFrameMesh", bm_frame, m_frame, root, smooth=(style != "rustic_wood"))
    else:
        bm_frame.free()
    if len(bm_rail.verts):
        new_mesh_obj("RackRailMesh", bm_rail, m_rail, root, smooth=(style != "rustic_wood"))
    else:
        bm_rail.free()
    if len(bm_accent.verts):
        new_mesh_obj("RackAccentMesh", bm_accent, m_accent, root, smooth=False)
    else:
        bm_accent.free()
    if len(bm_placard.verts):
        new_mesh_obj("RackPlacardMesh", bm_placard, m_placard, root, smooth=False)
    else:
        bm_placard.free()
    if len(bm_foot.verts):
        new_mesh_obj("RackFootMesh", bm_foot, m_foot, root, smooth=True)
    else:
        bm_foot.free()

    return root
