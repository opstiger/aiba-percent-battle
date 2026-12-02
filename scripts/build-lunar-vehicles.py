"""Build upgraded Artemis 6-Wheel Lunar Rover and Orbital Supply Lander GLBs via Blender CLI.

Coordinate convention (matching Three.js glTF export_yup=True):
- Blender +Z up -> Three.js +Y up
- Blender -Y front -> Three.js +Z front
- Blender +X right -> Three.js +X right

Exports:
  assets/lunar/lunar-rover.glb   (nodes: RoverChassis, RoverDish, Wheel_0..5)
  assets/lunar/supply-lander.glb (nodes: SupplyHull, SupplyHatch)

Run:
  /opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
    --python scripts/build-lunar-vehicles.py
"""
import math
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = REPO_ROOT / "assets" / "lunar"


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_to_linear(h):
    return (
        srgb_to_linear(((h >> 16) & 0xFF) / 255.0),
        srgb_to_linear(((h >> 8) & 0xFF) / 255.0),
        srgb_to_linear((h & 0xFF) / 255.0),
        1.0,
    )


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_hex, roughness=0.4, metallic=0.3, use_vcol=False, emissive_hex=None, emissive_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if use_vcol:
        vcol = nt.nodes.new("ShaderNodeVertexColor")
        vcol.layer_name = "Col"
        nt.links.new(vcol.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = hex_to_linear(base_hex)
    if emissive_hex is not None and emissive_strength > 0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = hex_to_linear(emissive_hex)
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat


def new_obj(name, bm, mat, parent=None, smooth=False, location=(0, 0, 0)):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    obj.location = location
    if parent is not None:
        obj.parent = parent
    return obj


def set_vcol(bm, fn):
    layer = bm.loops.layers.color.verify()
    for f in bm.faces:
        col = fn(f)
        for loop in f.loops:
            loop[layer] = col


def add_box(bm, center, size, rot=(0, 0, 0), bevel=0.01):
    mat = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    if bevel > 0:
        edges = list({e for v in res["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
    return res["verts"]


def add_tube(bm, p0, p1, r0, r1=None, segs=10, cap=True):
    if r1 is None:
        r1 = r0
    v0, v1 = Vector(p0), Vector(p1)
    d = v1 - v0
    if d.length < 1e-5:
        return []
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    mat = Matrix.Translation((v0 + v1) * 0.5) @ q.to_matrix().to_4x4()
    return bmesh.ops.create_cone(
        bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=d.length, matrix=mat
    )["verts"]


def add_lathe(bm, profile_rz, segs=20, center=(0, 0, 0), rot=(0, 0, 0), close_top=False, close_bot=False):
    mat = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    rings = []
    for r, z in profile_rz:
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new(mat @ Vector((math.cos(a) * r, math.sin(a) * r, z))))
        rings.append(ring)
    for k in range(len(rings) - 1):
        rA, rB = rings[k], rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rA[i], rA[j], rB[j], rB[i]))
    if close_bot:
        bm.faces.new(list(reversed(rings[0])))
    if close_top:
        bm.faces.new(rings[-1])


def export_root(root, path):
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for c in root.children_recursive:
        c.select_set(True)
    bpy.ops.export_scene.gltf(
        filepath=str(path),
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_materials="EXPORT",
    )
    tris = 0
    meshes = 0
    for c in root.children_recursive:
        if c.type == "MESH":
            meshes += 1
            c.data.calc_loop_triangles()
            tris += len(c.data.loop_triangles)
    print(f"[lunar-vehicles] Exported {path.name} ({path.stat().st_size/1024:.1f} KB, {meshes} meshes, {tris} tris)")


def build_rover():
    clear_scene()
    root = bpy.data.objects.new("LunarRoverRoot", None)
    bpy.context.collection.objects.link(root)

    mat_ti = make_mat("RoverTitanium", 0xB8C0C8, roughness=0.38, metallic=0.62)
    mat_dark = make_mat("RoverDarkCarbon", 0x2F353D, roughness=0.52, metallic=0.40)
    mat_gold = make_mat("KaptonGold", 0xF8D65A, roughness=0.18, metallic=0.88)
    mat_silver = make_mat("KaptonSilver", 0xDCE3EA, roughness=0.18, metallic=0.90)
    mat_solar = make_mat("RoverSolarCell", 0x16294A, roughness=0.18, metallic=0.45)
    mat_lens = make_mat("RoverCameraLens", 0x1C3B50, roughness=0.08, metallic=0.2, emissive_hex=0x2B5878, emissive_strength=0.25)

    chassis = bpy.data.objects.new("RoverChassis", None)
    bpy.context.collection.objects.link(chassis)
    chassis.parent = root

    bm_ti, bm_dark, bm_gold, bm_sil, bm_sol, bm_lens = (bmesh.new() for _ in range(6))

    # Main beveled chassis deck (front = -Y, back = +Y, matching Three.js +Z forward)
    add_box(bm_ti, (0, 0, 0.43), (1.16, 1.86, 0.16), bevel=0.025)
    # Lower protective skid plate & side chassis rails
    add_box(bm_dark, (0, 0, 0.34), (0.98, 1.72, 0.06), bevel=0.015)
    for sx in (-1, 1):
        add_tube(bm_sil, (sx * 0.56, -0.94, 0.44), (sx * 0.56, 0.94, 0.44), 0.024, segs=8)
        # Front & rear tubular bumper guards
    add_tube(bm_sil, (-0.56, -0.98, 0.44), (0.56, -0.98, 0.44), 0.026, segs=8)
    add_tube(bm_sil, (-0.56, 0.98, 0.44), (0.56, 0.98, 0.44), 0.026, segs=8)

    # Central crinkled-feel faceted gold Kapton battery/avionics bay (z = 0.50..0.78)
    add_box(bm_gold, (0, 0.08, 0.62), (0.90, 0.96, 0.24), bevel=0.03)
    add_box(bm_dark, (0, 0.08, 0.74), (0.82, 0.88, 0.03), bevel=0.008)
    # Side silver radiator fins on avionics bay
    for sx in (-1, 1):
        for k in range(-2, 3):
            add_box(bm_sil, (sx * 0.46, 0.08 + k * 0.15, 0.62), (0.03, 0.09, 0.16), bevel=0.004)

    # Rear tilted photovoltaic solar array deck (at +Y back, tilted gently)
    add_box(bm_dark, (0, 0.56, 0.68), (1.12, 0.84, 0.04), rot=(0.14, 0, 0), bevel=0.008)
    add_box(bm_sol, (0, 0.56, 0.705), (1.04, 0.76, 0.018), rot=(0.14, 0, 0), bevel=0.004)
    # Solar cell silver busbar strips
    for c in (-0.34, 0.0, 0.34):
        add_box(bm_sil, (c, 0.56, 0.716), (0.018, 0.75, 0.008), rot=(0.14, 0, 0), bevel=0.002)

    # Front stereo navigation camera mast (at Three.js (-0.22, y, +0.64) -> Blender (-0.22, -0.64, z))
    add_tube(bm_sil, (-0.22, -0.64, 0.51), (-0.22, -0.64, 1.18), 0.036, 0.028, segs=10)
    add_box(bm_dark, (-0.22, -0.66, 1.22), (0.34, 0.16, 0.13), bevel=0.015)
    add_box(bm_ti, (-0.22, -0.66, 1.22), (0.36, 0.12, 0.09), bevel=0.012)
    # Twin stereo optical camera lenses facing forward (-Y)
    for lx in (-0.32, -0.12):
        add_tube(bm_dark, (lx, -0.73, 1.22), (lx, -0.78, 1.22), 0.036, 0.038, segs=12)
        add_tube(bm_lens, (lx, -0.77, 1.22), (lx, -0.79, 1.22), 0.028, 0.028, segs=12)

    # Rocker-bogie suspension arms & curved Apollo-style dust fenders for 6 wheels
    for sx in (-1, 1):
        # Longitudinal rocker tube connecting front, mid, rear axle mounts
        add_tube(bm_dark, (sx * 0.62, -0.68, 0.36), (sx * 0.62, 0.68, 0.36), 0.026, segs=8)
        for wy in (-0.68, 0.0, 0.68):
            # Strut from chassis to wheel knuckle
            add_tube(bm_dark, (sx * 0.48, wy, 0.42), (sx * 0.70, wy, 0.28), 0.024, segs=8)
            add_tube(bm_sil, (sx * 0.52, wy, 0.36), (sx * 0.70, wy, 0.28), 0.018, segs=8)
            # Curved arched fender above each wheel
            add_box(bm_ti, (sx * 0.75, wy, 0.56), (0.24, 0.32, 0.028), bevel=0.008)
            add_box(bm_ti, (sx * 0.75, wy - 0.19, 0.51), (0.24, 0.16, 0.026), rot=(-0.55, 0, 0), bevel=0.006)
            add_box(bm_ti, (sx * 0.75, wy + 0.19, 0.51), (0.24, 0.16, 0.026), rot=(0.55, 0, 0), bevel=0.006)

    new_obj("RoverChassisTi", bm_ti, mat_ti, chassis, smooth=False)
    new_obj("RoverChassisDark", bm_dark, mat_dark, chassis, smooth=False)
    new_obj("RoverChassisGold", bm_gold, mat_gold, chassis, smooth=False)
    new_obj("RoverChassisSilver", bm_sil, mat_silver, chassis, smooth=True)
    new_obj("RoverSolarDeck", bm_sol, mat_solar, chassis, smooth=False)
    new_obj("RoverCameraLenses", bm_lens, mat_lens, chassis, smooth=True)

    # Independent rotating High-Gain Dish Antenna (Three.js (0.28, 0.72, 0.48) -> Blender (0.28, -0.48, 0.72))
    dish_pivot = bpy.data.objects.new("RoverDish", None)
    bpy.context.collection.objects.link(dish_pivot)
    dish_pivot.parent = root
    dish_pivot.location = (0.28, -0.48, 0.72)

    bm_dish_sil, bm_dish_dark = bmesh.new(), bmesh.new()
    add_tube(bm_dish_sil, (0, 0, -0.06), (0, 0, 0.36), 0.028, 0.022, segs=10)
    add_box(bm_dish_dark, (0, 0, 0.38), (0.10, 0.10, 0.08), bevel=0.01)
    dish_prof = [(0.02, 0.0), (0.14, 0.02), (0.30, 0.09), (0.42, 0.20), (0.43, 0.19), (0.30, 0.07), (0.02, -0.02)]
    add_lathe(bm_dish_sil, dish_prof, segs=22, center=(0, -0.04, 0.42), rot=(0.95, 0, 0))
    # Feed horn pointing out of dish
    d_dir = Euler((0.95, 0, 0), "XYZ").to_matrix() @ Vector((0, 0, 1))
    add_tube(bm_dish_dark, Vector((0, -0.04, 0.42)), Vector((0, -0.04, 0.42)) + d_dir * 0.28, 0.014, 0.022, segs=8)
    new_obj("RoverDishMesh", bm_dish_sil, mat_silver, dish_pivot, smooth=True)
    new_obj("RoverDishFeed", bm_dish_dark, mat_dark, dish_pivot, smooth=True)

    # 6 independent spinning lunar wire-mesh wheels (Wheel_0..5)
    wheel_idx = 0
    for sx in (-1, 1):
        for wz_three in (-0.68, 0.0, 0.68):
            wy_blender = -wz_three
            w_root = bpy.data.objects.new(f"Wheel_{wheel_idx}", None)
            bpy.context.collection.objects.link(w_root)
            w_root.parent = root
            w_root.location = (sx * 0.76, wy_blender, 0.26)

            bm_w_tire, bm_w_hub = bmesh.new(), bmesh.new()
            # Outer hollow tire rim (rotated so axle is along X)
            tire_prof = [
                (0.22, -0.085), (0.265, -0.085), (0.265, 0.085), (0.22, 0.085),
                (0.22, 0.065), (0.245, 0.065), (0.245, -0.065), (0.22, -0.065),
            ]
            add_lathe(bm_w_tire, tire_prof, segs=20, rot=(0, math.pi / 2, 0))
            # 10 chevron grouser tread cleats around wheel circumference
            for k in range(10):
                a = 2.0 * math.pi * k / 10
                cy, cz = math.cos(a) * 0.268, math.sin(a) * 0.268
                add_box(bm_w_tire, (0, cy, cz), (0.16, 0.022, 0.018), rot=(a, 0, 0), bevel=0.003)
            # 6 radial titanium spokes + central gold hubcap
            for k in range(6):
                a = 2.0 * math.pi * k / 6
                add_tube(bm_w_hub, (0, 0, 0), (0, math.cos(a) * 0.225, math.sin(a) * 0.225), 0.016, segs=6)
            add_tube(bm_w_hub, (-0.095, 0, 0), (0.095, 0, 0), 0.095, 0.095, segs=12)

            new_obj(f"WheelTire_{wheel_idx}", bm_w_tire, mat_dark, w_root, smooth=False)
            new_obj(f"WheelHub_{wheel_idx}", bm_w_hub, mat_gold, w_root, smooth=True)
            wheel_idx += 1

    export_root(root, OUTPUT_DIR / "lunar-rover.glb")


def build_supply_lander():
    clear_scene()
    rng = random.Random(20261202)
    root = bpy.data.objects.new("LunarSupplyLanderRoot", None)
    bpy.context.collection.objects.link(root)

    mat_gold = make_mat("KaptonGold", 0xF8D65A, roughness=0.18, metallic=0.88, use_vcol=True)
    mat_silver = make_mat("KaptonSilver", 0xDDE3EA, roughness=0.18, metallic=0.90)
    mat_ti = make_mat("SupplyTitanium", 0xC4CCD4, roughness=0.40, metallic=0.45)
    mat_dark = make_mat("SupplyDarkFrame", 0x30363E, roughness=0.52, metallic=0.42)
    mat_solar = make_mat("SupplySolarPanel", 0x172D52, roughness=0.18, metallic=0.45)
    mat_engine = make_mat("SupplyEngineBell", 0x363A42, roughness=0.52, metallic=0.48)

    hull = bpy.data.objects.new("SupplyHull", None)
    bpy.context.collection.objects.link(hull)
    hull.parent = root

    bm_gold, bm_ti, bm_dark, bm_sil, bm_sol, bm_eng = (bmesh.new() for _ in range(6))

    # Octagonal hull with front (-Y in Blender -> +Z in Three.js) facet open for boarding hatch!
    # 8 vertices around circle, facet 0 faces -Y (angles -22.5° to +22.5° around -Y)
    def oct_ring(r, z):
        pts = []
        for i in range(8):
            # Start at front-left (-22.5° from -Y) going CCW
            a = -math.pi / 2.0 - math.pi / 8.0 + i * (math.pi / 4.0)
            pts.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
        return pts

    # Lower gold Kapton crinkled cargo bay (z = 0.88 .. 2.24) on sides 1..7 (side 0 is open front!)
    r_bot = oct_ring(1.48, 0.88)
    r_mid = oct_ring(1.32, 2.24)
    r_top = oct_ring(1.16, 3.28)

    cols, rows = 10, 10
    for s_idx in range(1, 8):
        p_b0, p_b1 = r_bot[s_idx], r_bot[(s_idx + 1) % 8]
        p_m0, p_m1 = r_mid[s_idx], r_mid[(s_idx + 1) % 8]
        p_t0, p_t1 = r_top[s_idx], r_top[(s_idx + 1) % 8]
        edge = (p_b1 - p_b0).normalized()
        out_n = Vector((edge.y, -edge.x, 0)).normalized()

        # Crinkled gold Kapton lower tier
        grid = []
        for r in range(rows + 1):
            vb = r / rows
            rv = []
            for c in range(cols + 1):
                ub = c / cols
                env = math.sin(ub * math.pi) * math.sin(vb * math.pi)
                u0 = ub + (rng.uniform(-0.28, 0.28) / cols) * env
                v0 = vb + (rng.uniform(-0.28, 0.28) / rows) * env
                cr = (0.018 * math.sin(u0 * 13 + v0 * 11 + s_idx) + rng.uniform(-0.012, 0.012)) * env
                p = p_b0.lerp(p_b1, u0).lerp(p_m0.lerp(p_m1, u0), v0) + out_n * (0.018 * env + cr)
                rv.append(bm_gold.verts.new(p))
            grid.append(rv)
        for r in range(rows):
            for c in range(cols):
                v00, v10, v11, v01 = grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]
                if rng.random() < 0.5:
                    bm_gold.faces.new((v00, v10, v11))
                    bm_gold.faces.new((v00, v11, v01))
                else:
                    bm_gold.faces.new((v00, v10, v01))
                    bm_gold.faces.new((v10, v11, v01))

        # Upper pressurized titanium hull tier (z = 2.24 .. 3.28)
        v0, v1, v2, v3 = (bm_ti.verts.new(p) for p in (p_m0, p_m1, p_t1, p_t0))
        bm_ti.faces.new((v0, v1, v2, v3))

        # Structural corner vertical ribs
        add_tube(bm_dark, p_b0, p_m0, 0.032, segs=8)
        add_tube(bm_dark, p_m0, p_t0, 0.028, segs=8)

    # Bottom base deck, top docking cap & interior cargo bulkhead (so open hatch looks deep!)
    bm_dark.faces.new([bm_dark.verts.new(p) for p in reversed(r_bot)])
    bm_sil.faces.new([bm_sil.verts.new(p) for p in r_top])
    add_lathe(bm_sil, [(1.18, 3.28), (1.20, 3.36), (0.68, 3.44), (0.58, 3.58), (0.46, 3.58)], segs=16, close_top=True)
    # Interior rear bulkhead wall
    add_box(bm_dark, (0, 0.36, 2.08), (2.10, 0.16, 2.34), bevel=0.02)

    # Front hatch doorway jambs, upper lintel & flanking solar/sensor wings
    for sx in (-1, 1):
        add_box(bm_sil, (sx * 0.59, -1.16, 2.06), (0.12, 0.16, 2.32), bevel=0.015)
        add_box(bm_dark, (sx * 0.90, -0.94, 2.66), (0.38, 0.08, 0.34), rot=(0, 0, -sx * 0.65), bevel=0.01)
        add_box(bm_sol, (sx * 0.92, -0.97, 2.66), (0.28, 0.04, 0.24), rot=(0, 0, -sx * 0.65), bevel=0.004)
    add_box(bm_sil, (0, -1.06, 3.19), (1.28, 0.22, 0.14), bevel=0.015)

    # Underside retro-thruster bell nozzle (z = 0.88 down to 0.34)
    add_lathe(bm_eng, [(0.26, 0.88), (0.42, 0.66), (0.56, 0.38), (0.52, 0.38), (0.36, 0.68)], segs=22)

    # 4 Articulated telescoping landing legs at 45° diagonals (footpads at r = 2.02)
    for k in range(4):
        a = math.pi / 4.0 + k * math.pi / 2.0
        dx, dy = math.cos(a), math.sin(a)
        tx, ty = -dy, dx
        top_pt = Vector((dx * 1.44, dy * 1.44, 1.56))
        pad_pt = Vector((dx * 2.02, dy * 2.02, 0.08))
        mid_pt = top_pt.lerp(pad_pt, 0.52)
        add_tube(bm_dark, top_pt, mid_pt, 0.082, 0.072, segs=10)
        add_tube(bm_sil, mid_pt, pad_pt, 0.052, 0.046, segs=10)
        for side in (-1, 1):
            add_tube(bm_sil, Vector((dx * 1.38 + tx * 0.34 * side, dy * 1.38 + ty * 0.34 * side, 0.96)), mid_pt, 0.028, segs=8)
        # Dished footpad
        add_lathe(bm_dark, [(0.01, -0.02), (0.24, -0.02), (0.31, 0.04), (0.27, 0.08), (0.09, 0.12)],
                  segs=16, center=(dx * 2.02, dy * 2.02, 0.02), close_bot=True)

    gold_palette = [
        hex_to_linear(0xFCE06A),
        hex_to_linear(0xF5D252),
        hex_to_linear(0xFFE678),
        hex_to_linear(0xEFC844),
    ]
    set_vcol(bm_gold, lambda f: gold_palette[int(abs(f.calc_center_median().x * 13 + f.calc_center_median().z * 23)) % 4])

    new_obj("SupplyFoilGold", bm_gold, mat_gold, hull, smooth=False)
    new_obj("SupplyUpperTi", bm_ti, mat_ti, hull, smooth=False)
    new_obj("SupplyFrameDark", bm_dark, mat_dark, hull, smooth=False)
    new_obj("SupplyHardwareSilver", bm_sil, mat_silver, hull, smooth=True)
    new_obj("SupplySolarPanels", bm_sol, mat_solar, hull, smooth=False)
    new_obj("SupplyEngineNozzle", bm_eng, mat_engine, hull, smooth=True)

    # Independent hinged Boarding Ramp Hatch (Three.js pivot (0, 0.92, 1.26) -> Blender (0, -1.26, 0.92))
    hatch = bpy.data.objects.new("SupplyHatch", None)
    bpy.context.collection.objects.link(hatch)
    hatch.parent = root
    hatch.location = (0.0, -1.26, 0.92)

    bm_h_ti, bm_h_dark, bm_h_gold = bmesh.new(), bmesh.new(), bmesh.new()
    add_box(bm_h_ti, (0, 0, 1.14), (1.08, 0.10, 2.28), bevel=0.015)
    # 7 interior boarding ramp traction ribs (on +Y interior face so when lowered they face up!)
    for i in range(7):
        add_box(bm_h_dark, (0, 0.068, 0.22 + i * 0.30), (0.94, 0.042, 0.046), bevel=0.006)
    # Flanking gold safety edge rails
    for sx in (-1, 1):
        add_box(bm_h_gold, (sx * 0.53, 0, 1.14), (0.056, 0.13, 2.26), bevel=0.008)
    set_vcol(bm_h_gold, lambda f: hex_to_linear(0xF8D65A))
    new_obj("SupplyHatchDoor", bm_h_ti, mat_ti, hatch, smooth=False)
    new_obj("SupplyHatchRibs", bm_h_dark, mat_dark, hatch, smooth=False)
    new_obj("SupplyHatchTrim", bm_h_gold, mat_gold, hatch, smooth=False)

    export_root(root, OUTPUT_DIR / "supply-lander.glb")


if __name__ == "__main__":
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    build_rover()
    build_supply_lander()
