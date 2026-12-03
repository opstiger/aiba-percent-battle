"""Build a sculpted, organic, properly scaled articulated Lunar Jade Rabbit GLB via Blender CLI.

Coordinate convention (matching Three.js glTF export_yup=True):
- Blender +Z up -> Three.js +Y up
- Blender -Y front -> Three.js +Z front
- Blender +X right -> Three.js +X right
- Realistic spirit-hare scale: feet at Z = 0, body length ~0.46 m, head top ~0.44 m,
  graceful swept ear tips ~0.68 m (natural knee-to-mid-thigh height beside a 1.84 m astronaut!).

Articulated child nodes matching world-wonders.js lunarJadeRabbit animation hooks:
- HareBody
  - HareHead
    - HareEarL, HareEarR
    - HareEyeL, HareEyeR
  - HareForeL, HareForeR
  - HareHindL, HareHindR
  - HareTail

Run:
  /opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
    --python scripts/build-lunar-hare.py
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = REPO_ROOT / "assets" / "lunar"
OUTPUT_GLB = OUTPUT_DIR / "jade-rabbit.glb"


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


def make_mat(name, base_hex, roughness=0.58, metallic=0.0, emissive_hex=None, emissive_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear(base_hex)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emissive_hex is not None and emissive_strength > 0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = hex_to_linear(emissive_hex)
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat


def new_obj(name, bm, mat, parent=None, smooth=True, location=(0, 0, 0), subsurf=0):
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
    if subsurf > 0:
        mod = obj.modifiers.new("Subsurf", "SUBSURF")
        mod.levels = subsurf
        mod.render_levels = subsurf
    return obj


def add_ellipsoid(bm, center, radii, segs=18, rings=12, rot=(0, 0, 0)):
    mat = (
        Matrix.Translation(center)
        @ Euler(rot, "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    )
    return bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=mat)["verts"]


def add_loft(bm, sections, segs=22, close_start=True, close_end=True):
    """sections: list of (center_vec, rx, ry, rot_euler) -> smooth organic loft."""
    rings = []
    for center, rx, ry, rot in sections:
        c = Vector(center)
        q = Euler(rot, "XYZ").to_matrix()
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            p = c + q @ Vector((math.cos(a) * rx, math.sin(a) * ry, 0.0))
            ring.append(bm.verts.new(p))
        rings.append(ring)
    for k in range(len(rings) - 1):
        rA, rB = rings[k], rings[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((rA[i], rA[j], rB[j], rB[i]))
    if close_start:
        bm.faces.new(list(reversed(rings[0])))
    if close_end:
        bm.faces.new(rings[-1])


def build_jade_rabbit():
    clear_scene()
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

    root = bpy.data.objects.new("JadeRabbitRoot", None)
    bpy.context.collection.objects.link(root)

    # Silky celadon-white lunar jade fur with gentle moonlight sheen
    mat_fur = make_mat("HareJadeFur", 0xEFF5F8, roughness=0.64, metallic=0.02,
                       emissive_hex=0x78C8DA, emissive_strength=0.14)
    mat_cream = make_mat("HareFluffCream", 0xF7FAFC, roughness=0.72, metallic=0.0,
                         emissive_hex=0x9CE0F0, emissive_strength=0.18)
    mat_ear_in = make_mat("HareInnerEarPink", 0xE8B4C2, roughness=0.55, metallic=0.0,
                          emissive_hex=0xD898AA, emissive_strength=0.08)
    mat_ear_tip = make_mat("HareSpiritCyan", 0x9BE8F8, roughness=0.40, metallic=0.05,
                           emissive_hex=0x5CD8F2, emissive_strength=0.48)
    mat_nose = make_mat("HareNosePink", 0xD88296, roughness=0.38, metallic=0.0)
    mat_eye_amber = make_mat("HareEyeAmber", 0xD47E1E, roughness=0.08, metallic=0.08,
                             emissive_hex=0xB86214, emissive_strength=0.22)
    mat_pupil = make_mat("HareEyePupil", 0x120E14, roughness=0.05, metallic=0.1)

    # 1. HareBody — single continuous organic lofted rabbit torso (subsurf=1 for silky silhouette)
    body = bpy.data.objects.new("HareBody", None)
    bpy.context.collection.objects.link(body)
    body.parent = root

    bm_b_fur = bmesh.new()
    body_sections = [
        ((0, 0.225, 0.145), 0.025, 0.028, (math.radians(85), 0, 0)),
        ((0, 0.185, 0.165), 0.096, 0.108, (math.radians(80), 0, 0)),
        ((0, 0.095, 0.192), 0.122, 0.132, (math.radians(74), 0, 0)),
        ((0, -0.010, 0.205), 0.104, 0.114, (math.radians(64), 0, 0)),
        ((0, -0.095, 0.252), 0.094, 0.106, (math.radians(48), 0, 0)),
        ((0, -0.148, 0.312), 0.072, 0.082, (math.radians(30), 0, 0)),
        ((0, -0.162, 0.358), 0.048, 0.052, (math.radians(14), 0, 0)),
    ]
    add_loft(bm_b_fur, body_sections, segs=24)
    new_obj("BodyFur", bm_b_fur, mat_fur, body, subsurf=1)

    # 2. HareHead — single continuous sculpted loft from nape to gentle tapered snout (NO separate glued cheek balls!)
    head = bpy.data.objects.new("HareHead", None)
    bpy.context.collection.objects.link(head)
    head.parent = body
    head.location = (0.0, -0.158, 0.352)

    bm_h_fur, bm_h_nose = bmesh.new(), bmesh.new()
    # Continuous front-to-back head profile (along -Y)
    head_sections = [
        ((0, 0.072, 0.068), 0.022, 0.022, (math.radians(90), 0, 0)),
        ((0, 0.045, 0.066), 0.074, 0.074, (math.radians(90), 0, 0)),
        ((0, 0.002, 0.062), 0.092, 0.084, (math.radians(90), 0, 0)),
        ((0, -0.045, 0.048), 0.084, 0.072, (math.radians(90), 0, 0)),
        ((0, -0.092, 0.036), 0.056, 0.050, (math.radians(90), 0, 0)),
        ((0, -0.128, 0.030), 0.036, 0.032, (math.radians(90), 0, 0)),
        ((0, -0.146, 0.028), 0.014, 0.012, (math.radians(90), 0, 0)),
    ]
    add_loft(bm_h_fur, head_sections, segs=24)
    add_ellipsoid(bm_h_nose, (0, -0.146, 0.032), (0.015, 0.010, 0.010), segs=12, rings=8)
    new_obj("HeadFur", bm_h_fur, mat_fur, head, subsurf=1)
    new_obj("HeadNose", bm_h_nose, mat_nose, head)

    # Inset dark-amber almond eyes nestled smoothly inside the skull (ZERO bug-eyes!)
    for side, name in ((-1, "HareEyeL"), (1, "HareEyeR")):
        eye = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(eye)
        eye.parent = head
        eye.location = (side * 0.058, -0.056, 0.062)
        eye.rotation_euler = (0.0, 0.0, side * 0.42)
        bm_ea, bm_ep = bmesh.new(), bmesh.new()
        add_ellipsoid(bm_ea, (0, 0, 0), (0.015, 0.020, 0.018), segs=14, rings=10)
        add_ellipsoid(bm_ep, (side * 0.009, -0.008, 0.001), (0.009, 0.013, 0.012), segs=12, rings=8)
        new_obj(f"{name}_Iris", bm_ea, mat_eye_amber, eye)
        new_obj(f"{name}_Pupil", bm_ep, mat_pupil, eye)

    # Graceful curved ears (HareEarL, HareEarR) — inner pink hollow strictly inset on front (-Y) face!
    for side, name in ((-1, "HareEarL"), (1, "HareEarR")):
        ear = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(ear)
        ear.parent = head
        ear.location = (side * 0.036, 0.016, 0.116)

        bm_ef, bm_ei, bm_et = bmesh.new(), bmesh.new(), bmesh.new()
        ear_sec = [
            ((0, 0, -0.01), 0.018, 0.018, (0, 0, 0)),
            ((side * 0.008, 0.014, 0.045), 0.030, 0.018, (0.18, side * -0.10, 0)),
            ((side * 0.020, 0.040, 0.115), 0.036, 0.017, (0.28, side * -0.12, 0)),
            ((side * 0.024, 0.074, 0.180), 0.028, 0.013, (0.40, side * -0.08, 0)),
            ((side * 0.018, 0.108, 0.228), 0.014, 0.008, (0.50, 0, 0)),
            ((side * 0.012, 0.124, 0.248), 0.004, 0.004, (0.55, 0, 0)),
        ]
        add_loft(bm_ef, ear_sec, segs=16)

        # Inner pink strip follows the EXACT same curve, offset forward (-Y by 0.010) and thin so it never pokes through the back!
        in_sec = [
            ((side * 0.008, 0.004, 0.048), 0.014, 0.005, (0.18, side * -0.10, 0)),
            ((side * 0.019, 0.028, 0.112), 0.022, 0.006, (0.28, side * -0.12, 0)),
            ((side * 0.023, 0.062, 0.172), 0.015, 0.005, (0.40, side * -0.08, 0)),
            ((side * 0.018, 0.090, 0.208), 0.005, 0.003, (0.48, 0, 0)),
        ]
        add_loft(bm_ei, in_sec, segs=12)

        # Soft glowing cyan moon-spirit tip at ear apex
        add_ellipsoid(bm_et, (side * 0.014, 0.116, 0.238), (0.012, 0.010, 0.022), segs=12, rings=8, rot=(0.50, 0, 0))
        new_obj(f"{name}_Outer", bm_ef, mat_fur, ear, subsurf=1)
        new_obj(f"{name}_Inner", bm_ei, mat_ear_in, ear)
        new_obj(f"{name}_Tip", bm_et, mat_ear_tip, ear)

    # 3. Forelegs — single smooth tapered lofted limb + dainty paw at Z = 0
    for side, name in ((-1, "HareForeL"), (1, "HareForeR")):
        fl = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(fl)
        fl.parent = body
        fl.location = (side * 0.056, -0.100, 0.190)

        bm_fl = bmesh.new()
        fl_sec = [
            ((0, 0.005, 0.015), 0.026, 0.032, (0, 0, 0)),
            ((0, 0.002, -0.045), 0.025, 0.028, (0, 0, 0)),
            ((0, -0.004, -0.115), 0.019, 0.022, (0, 0, 0)),
            ((0, -0.012, -0.165), 0.018, 0.022, (0, 0, 0)),
            ((0, -0.028, -0.182), 0.022, 0.036, (0, 0, 0)),
            ((0, -0.030, -0.190), 0.014, 0.024, (0, 0, 0)),
        ]
        add_loft(bm_fl, fl_sec, segs=16)
        new_obj(f"{name}_Mesh", bm_fl, mat_cream, fl, subsurf=1)

    # 4. Hindlegs — sculpted curved haunch flowing seamlessly into folded hock & long hind paw at Z = 0
    for side, name in ((-1, "HareHindL"), (1, "HareHindR")):
        hl = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(hl)
        hl.parent = body
        hl.location = (side * 0.082, 0.115, 0.180)

        bm_hl = bmesh.new()
        hl_sec = [
            ((0, 0.00, 0.035), 0.036, 0.058, (0, 0, 0)),
            ((0, 0.005, -0.015), 0.054, 0.082, (0, 0, 0)),
            ((0, 0.038, -0.085), 0.036, 0.052, (0, 0, 0)),
            ((0, 0.048, -0.145), 0.026, 0.038, (0, 0, 0)),
            ((0, -0.010, -0.168), 0.028, 0.072, (0, 0, 0)),
            ((0, -0.018, -0.180), 0.020, 0.056, (0, 0, 0)),
        ]
        add_loft(bm_hl, hl_sec, segs=18)
        new_obj(f"{name}_Mesh", bm_hl, mat_fur, hl, subsurf=1)

    # 5. HareTail — soft cotton-puff tail with gentle cyan spirit tip
    tail = bpy.data.objects.new("HareTail", None)
    bpy.context.collection.objects.link(tail)
    tail.parent = body
    tail.location = (0.0, 0.222, 0.155)
    bm_t_main, bm_t_tip = bmesh.new(), bmesh.new()
    add_ellipsoid(bm_t_main, (0, 0.032, 0.024), (0.044, 0.048, 0.046), segs=16, rings=10, rot=(0.45, 0, 0))
    add_ellipsoid(bm_t_tip, (0, 0.058, 0.048), (0.022, 0.024, 0.024), segs=12, rings=8)
    new_obj("TailFluff", bm_t_main, mat_cream, tail)
    new_obj("TailSpiritTip", bm_t_tip, mat_ear_tip, tail)

    # Apply subsurf modifiers & export clean GLB
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for c in root.children_recursive:
        c.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=str(OUTPUT_GLB),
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
            deps = bpy.context.evaluated_depsgraph_get()
            ev = c.evaluated_get(deps).to_mesh()
            ev.calc_loop_triangles()
            tris += len(ev.loop_triangles)
            c.evaluated_get(deps).to_mesh_clear()
    print(f"[jade-rabbit] Exported {OUTPUT_GLB} ({OUTPUT_GLB.stat().st_size/1024:.1f} KB, {meshes} meshes, {tris} tris)")

    if "--preview" in sys.argv:
        idx = sys.argv.index("--preview")
        out_dir = Path(sys.argv[idx + 1]) if idx + 1 < len(sys.argv) else (REPO_ROOT / "captures" / "jade-rabbit")
        render_previews(out_dir)


def render_previews(preview_dir):
    preview_dir.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.view_settings.view_transform = "AgX"

    world = bpy.data.worlds.new("HarePreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.015, 0.02, 0.035, 1.0)
        bg.inputs["Strength"].default_value = 0.7

    sun_d = bpy.data.lights.new("Sun", type="SUN")
    sun_d.energy = 3.6
    sun_o = bpy.data.objects.new("Sun", sun_d)
    bpy.context.collection.objects.link(sun_o)
    sun_o.rotation_euler = Euler((math.radians(48), math.radians(-18), math.radians(35)), "XYZ")

    fill_d = bpy.data.lights.new("Earthshine", type="SUN")
    fill_d.energy = 1.4
    fill_d.color = (0.55, 0.85, 1.0)
    fill_o = bpy.data.objects.new("Earthshine", fill_d)
    bpy.context.collection.objects.link(fill_o)
    fill_o.rotation_euler = Euler((math.radians(35), math.radians(22), math.radians(-135)), "XYZ")

    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    g = bpy.context.active_object
    g.data.materials.append(make_mat("Regolith", 0x5A5D62, roughness=0.92))

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 55
    cam_o = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    target = Vector((0, -0.02, 0.30))
    for fname, pos in [
        ("01-front34.png", Vector((0.68, -0.92, 0.44))),
        ("02-side-rear.png", Vector((-0.78, 0.72, 0.46))),
    ]:
        cam_o.location = pos
        cam_o.rotation_euler = (target - pos).normalized().to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(preview_dir / fname)
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    build_jade_rabbit()
