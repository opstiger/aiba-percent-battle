"""Build an articulated Space Santa Easter Egg GLB for the lunarCrater supply lander.

Coordinate convention (matching Three.js glTF export_yup=True):
- Blender +Z up -> Three.js +Y up
- Blender -Y front -> Three.js +Z front
- Blender +X right -> Three.js +X right
- Feet rest on Z = 0, total height ~1.92 m (including jaunty Santa hat over space helmet).

Articulated child nodes for 1/6G lunar hop & wave animation:
- SantaBody  (torso, belt, chest DCU, PLSS backpack, overflowing gift sack)
- SantaHead  (pivoted at neck (0, 0, 1.38): face, fluffy beard, open-visor bubble helmet, Santa hat)
- SantaArmR  (pivoted at right shoulder (0.34, 0, 1.24))
- SantaArmL  (pivoted at left shoulder (-0.34, 0, 1.24))
- SantaLegL  (pivoted at left hip (-0.14, 0, 0.72))
- SantaLegR  (pivoted at right hip (0.14, 0, 0.72))

Run:
  /opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
    --python scripts/build-lunar-santa.py
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = REPO_ROOT / "assets" / "lunar"
OUTPUT_GLB = OUTPUT_DIR / "space-santa.glb"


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


def make_mat(name, base_hex, roughness=0.5, metallic=0.0, alpha=1.0,
             emissive_hex=None, emissive_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_to_linear(base_hex)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
        mat.blend_method = "BLEND"
    if emissive_hex is not None and emissive_strength > 0 and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = hex_to_linear(emissive_hex)
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    return mat


def new_obj(name, bm, mat, parent=None, smooth=True, location=(0, 0, 0)):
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


def add_ellipsoid(bm, center, radii, segs=18, rings=12, rot=(0, 0, 0)):
    mat = (
        Matrix.Translation(center)
        @ Euler(rot, "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    )
    return bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=mat)["verts"]


def add_box(bm, center, size, rot=(0, 0, 0), bevel=0.012):
    mat = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    if bevel > 0:
        edges = list({e for v in res["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
    return res["verts"]


def add_tube(bm, p0, p1, r0, r1=None, segs=14, cap=True):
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


def add_lathe(bm, profile_rz, segs=22, center=(0, 0, 0), rot=(0, 0, 0), close_top=False, close_bot=False):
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


def add_torus_ring(bm, center, major_r, minor_r, segs=24, ring_segs=10, rot=(0, 0, 0)):
    mat = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    loops = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        loop = []
        for j in range(ring_segs):
            b = 2.0 * math.pi * j / ring_segs
            cb, sb = math.cos(b), math.sin(b)
            r = major_r + minor_r * cb
            p = Vector((ca * r, sa * r, minor_r * sb))
            loop.append(bm.verts.new(mat @ p))
        loops.append(loop)
    for i in range(segs):
        inext = (i + 1) % segs
        for j in range(ring_segs):
            jnext = (j + 1) % ring_segs
            bm.faces.new((loops[i][j], loops[inext][j], loops[inext][jnext], loops[i][jnext]))


def build_space_santa():
    clear_scene()
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)

    root = bpy.data.objects.new("SpaceSantaRoot", None)
    bpy.context.collection.objects.link(root)

    # PBR materials tuned for lunarCrater AgX + harsh Apollo sunlight
    mat_red = make_mat("SantaSuitRed", 0xC62026, roughness=0.58, metallic=0.05)
    mat_fur = make_mat("SantaPlushFur", 0xEBE8E0, roughness=0.84, metallic=0.0)
    mat_black = make_mat("SantaLeatherBoot", 0x22252A, roughness=0.38, metallic=0.12)
    mat_gold = make_mat("SantaGoldTrim", 0xF4C646, roughness=0.20, metallic=0.88)
    mat_silver = make_mat("SantaSpaceSilver", 0xCCD2D8, roughness=0.28, metallic=0.82)
    mat_plss = make_mat("SantaPLSSWhite", 0xDFE4EA, roughness=0.42, metallic=0.18)
    mat_skin = make_mat("SantaRosySkin", 0xEFA882, roughness=0.58, metallic=0.0)
    mat_cheek = make_mat("SantaRosyCheek", 0xE26A62, roughness=0.56, metallic=0.0)
    mat_eye = make_mat("SantaEyeDark", 0x1A1E24, roughness=0.12, metallic=0.1)
    mat_glass = make_mat("SantaHelmetGlass", 0xCFE8FF, roughness=0.06, metallic=0.10, alpha=0.16)
    mat_sack = make_mat("SantaGiftSack", 0x8F2028, roughness=0.72, metallic=0.04)
    mat_gift_g = make_mat("SantaGiftGreen", 0x2A9D5C, roughness=0.36, metallic=0.18)
    mat_led_g = make_mat("SantaLedGreen", 0x3EF07A, roughness=0.2, emissive_hex=0x3EF07A, emissive_strength=1.4)

    # ==========================================================
    # 1. SantaBody (jolly pressurized suit torso, belt, DCU, PLSS & gift sack)
    # ==========================================================
    body = bpy.data.objects.new("SantaBody", None)
    bpy.context.collection.objects.link(body)
    body.parent = root

    bm_red, bm_fur, bm_blk, bm_gold, bm_sil, bm_plss, bm_sack, bm_gg, bm_led = (bmesh.new() for _ in range(9))

    # Jolly rounded crimson coat torso + belly
    torso_prof = [
        (0.01, 0.62), (0.31, 0.64), (0.35, 0.74), (0.37, 0.90),
        (0.35, 1.06), (0.32, 1.22), (0.26, 1.33), (0.18, 1.38), (0.01, 1.38),
    ]
    add_lathe(bm_red, torso_prof, segs=24)
    # Extra jolly round belly bulge forward (-Y)
    add_ellipsoid(bm_red, (0.0, -0.07, 0.91), (0.33, 0.30, 0.25), segs=20, rings=14)

    # Plush white fur coat hem ring, front placket (cleanly above/below belt) & collar ring
    add_torus_ring(bm_fur, (0, -0.01, 0.66), 0.33, 0.058, segs=24, ring_segs=10)
    add_box(bm_fur, (0, -0.352, 0.99), (0.082, 0.036, 0.22), rot=(-0.05, 0, 0), bevel=0.014)
    add_box(bm_fur, (0, -0.345, 0.76), (0.082, 0.036, 0.14), rot=(0.05, 0, 0), bevel=0.014)
    add_torus_ring(bm_fur, (0, 0, 1.33), 0.24, 0.055, segs=22, ring_segs=10)

    # Wide black leather belt + gleaming gold buckle
    add_torus_ring(bm_blk, (0, -0.04, 0.87), 0.365, 0.044, segs=24, ring_segs=10)
    add_box(bm_gold, (0, -0.415, 0.87), (0.135, 0.042, 0.115), bevel=0.012)
    add_box(bm_blk, (0, -0.422, 0.87), (0.075, 0.036, 0.065), bevel=0.008)

    # Apollo-style chest Display & Control Unit (DCU) above belt
    add_box(bm_plss, (0.0, -0.355, 1.15), (0.20, 0.08, 0.15), rot=(-0.18, 0, 0), bevel=0.012)
    add_box(bm_sil, (0.0, -0.398, 1.16), (0.16, 0.02, 0.10), rot=(-0.18, 0, 0), bevel=0.004)
    add_box(bm_led, (-0.04, -0.408, 1.17), (0.028, 0.018, 0.024), rot=(-0.18, 0, 0), bevel=0.003)
    add_box(bm_gold, (0.04, -0.408, 1.17), (0.028, 0.018, 0.024), rot=(-0.18, 0, 0), bevel=0.003)

    # Metallic silver helmet neck disconnect ring
    add_torus_ring(bm_sil, (0, 0, 1.38), 0.215, 0.026, segs=24, ring_segs=8)

    # Apollo PLSS Life-Support Backpack on back (+Y)
    add_box(bm_plss, (0.0, 0.34, 1.12), (0.40, 0.22, 0.52), bevel=0.028)
    add_box(bm_sil, (0.0, 0.455, 1.18), (0.30, 0.03, 0.34), bevel=0.008)
    add_box(bm_gold, (0.0, 0.34, 0.86), (0.34, 0.18, 0.05), bevel=0.01)
    # Twin VHF backpack whip antennas
    add_tube(bm_sil, (0.15, 0.36, 1.38), (0.19, 0.40, 1.88), 0.010, 0.005, segs=8)
    add_tube(bm_gold, (-0.14, 0.36, 1.38), (-0.17, 0.40, 1.72), 0.010, 0.005, segs=8)

    # Overflowing crimson Gift Sack slung on left-back (-X, +Y) with wrapped gift box peeking out!
    add_ellipsoid(bm_sack, (-0.30, 0.36, 1.06), (0.24, 0.23, 0.30), segs=18, rings=12, rot=(0.25, -0.35, 0.2))
    add_torus_ring(bm_gold, (-0.24, 0.22, 1.30), 0.10, 0.022, segs=16, ring_segs=8, rot=(0.45, -0.3, 0))
    # Wrapped green gift box with gold ribbon peeking out of sack
    add_box(bm_gg, (-0.36, 0.34, 1.38), (0.18, 0.18, 0.18), rot=(0.35, -0.25, 0.4), bevel=0.012)
    add_box(bm_gold, (-0.36, 0.34, 1.38), (0.192, 0.036, 0.192), rot=(0.35, -0.25, 0.4), bevel=0.004)
    add_box(bm_gold, (-0.36, 0.34, 1.38), (0.036, 0.192, 0.192), rot=(0.35, -0.25, 0.4), bevel=0.004)

    new_obj("BodySuitRed", bm_red, mat_red, body)
    new_obj("BodyFurTrim", bm_fur, mat_fur, body)
    new_obj("BodyBeltBlack", bm_blk, mat_black, body)
    new_obj("BodyGoldDetails", bm_gold, mat_gold, body)
    new_obj("BodySilverDetails", bm_sil, mat_silver, body)
    new_obj("BodyPLSSWhite", bm_plss, mat_plss, body)
    new_obj("BodyGiftSack", bm_sack, mat_sack, body)
    new_obj("BodyGiftBoxGreen", bm_gg, mat_gift_g, body)
    new_obj("BodyLedGreen", bm_led, mat_led_g, body)

    # ==========================================================
    # 2. SantaHead (pivoted at neck (0, 0, 1.38))
    # ==========================================================
    head = bpy.data.objects.new("SantaHead", None)
    bpy.context.collection.objects.link(head)
    head.parent = root
    head.location = (0.0, 0.0, 1.38)

    bm_h_skin, bm_h_chk, bm_h_eye, bm_h_fur, bm_h_red, bm_h_gold, bm_h_gls, bm_h_sil = (bmesh.new() for _ in range(8))

    # Head sphere
    add_ellipsoid(bm_h_skin, (0, 0, 0.18), (0.165, 0.165, 0.175), segs=20, rings=14)
    # Cute rosy nose & rosy cheeks (front = -Y)
    add_ellipsoid(bm_h_chk, (0, -0.175, 0.185), (0.036, 0.032, 0.028), segs=12, rings=8)
    for sx in (-1, 1):
        add_ellipsoid(bm_h_chk, (sx * 0.088, -0.145, 0.168), (0.034, 0.022, 0.024), segs=10, rings=8)
        # Twinkling dark eyes
        add_ellipsoid(bm_h_eye, (sx * 0.056, -0.155, 0.225), (0.018, 0.015, 0.020), segs=10, rings=8)
        # Fluffy white eyebrows
        add_ellipsoid(bm_h_fur, (sx * 0.060, -0.158, 0.262), (0.042, 0.018, 0.016), rot=(0, 0, sx * -0.15), segs=10, rings=6)

    # Sculpted fluffy multi-tuft white beard & curled mustache!
    add_ellipsoid(bm_h_fur, (0, -0.135, 0.085), (0.155, 0.115, 0.125), segs=16, rings=10)
    add_ellipsoid(bm_h_fur, (0, -0.165, 0.020), (0.115, 0.085, 0.095), segs=14, rings=10)
    for sx in (-1, 1):
        add_ellipsoid(bm_h_fur, (sx * 0.085, -0.152, 0.065), (0.072, 0.062, 0.078), segs=12, rings=8)
        # Curled mustache wings
        add_ellipsoid(bm_h_fur, (sx * 0.068, -0.176, 0.142), (0.064, 0.032, 0.028), rot=(0, sx * 0.25, sx * -0.2), segs=12, rings=8)

    # Transparent Bubble Space Helmet (radius 0.255) + raised curved gold Apollo sun visor!
    add_ellipsoid(bm_h_gls, (0, 0, 0.20), (0.255, 0.255, 0.245), segs=24, rings=16)
    # Rear white/silver helmet shell backplate & side ear-hinge pucks
    for sx in (-1, 1):
        add_tube(bm_h_sil, (sx * 0.24, 0.0, 0.20), (sx * 0.275, 0.0, 0.20), 0.045, 0.042, segs=14)
    # Raised gold sun-visor brow band high on helmet forehead (eyes, rosy nose & beard 100% clear!)
    add_torus_ring(bm_h_gold, (0, -0.01, 0.355), 0.218, 0.022, segs=24, ring_segs=8, rot=(-0.18, 0, 0))

    # Iconic Red Santa Hat worn jauntily on top of the space helmet (smooth curved lofted velvet cone!)
    add_torus_ring(bm_h_fur, (0, 0.01, 0.39), 0.205, 0.052, segs=22, ring_segs=10, rot=(-0.10, 0.06, 0))
    hat_rings = []
    hat_segs = 18
    p0, p1, p2 = Vector((0.0, 0.01, 0.40)), Vector((0.08, 0.05, 0.68)), Vector((0.30, 0.04, 0.56))
    for k in range(11):
        t = k / 10.0
        omt = 1.0 - t
        c = p0 * (omt * omt) + p1 * (2 * omt * t) + p2 * (t * t)
        tang = (2 * omt * (p1 - p0) + 2 * t * (p2 - p1)).normalized()
        q = Vector((0, 0, 1)).rotation_difference(tang)
        rad = 0.195 * (1.0 - t) ** 0.85 + 0.014
        ring = []
        for s in range(hat_segs):
            a = 2.0 * math.pi * s / hat_segs
            local_p = q @ Vector((math.cos(a) * rad, math.sin(a) * rad, 0.0))
            ring.append(bm_h_red.verts.new(c + local_p))
        hat_rings.append(ring)
    for k in range(len(hat_rings) - 1):
        rA, rB = hat_rings[k], hat_rings[k + 1]
        for s in range(hat_segs):
            sn = (s + 1) % hat_segs
            bm_h_red.faces.new((rA[s], rA[sn], rB[sn], rB[s]))
    bm_h_red.faces.new(hat_rings[-1])
    # Fluffy white pom-pom at hat tip!
    add_ellipsoid(bm_h_fur, (0.31, 0.04, 0.55), (0.062, 0.062, 0.062), segs=14, rings=10)

    new_obj("HeadSkin", bm_h_skin, mat_skin, head)
    new_obj("HeadCheeksNose", bm_h_chk, mat_cheek, head)
    new_obj("HeadEyes", bm_h_eye, mat_eye, head)
    new_obj("HeadBeardAndHatFur", bm_h_fur, mat_fur, head)
    new_obj("HeadSantaHatRed", bm_h_red, mat_red, head)
    new_obj("HeadGoldVisor", bm_h_gold, mat_gold, head)
    new_obj("HeadSilverHinges", bm_h_sil, mat_silver, head)
    new_obj("HeadBubbleGlass", bm_h_gls, mat_glass, head)

    # ==========================================================
    # 3. Articulated Arms (SantaArmR, SantaArmL)
    # ==========================================================
    for side, name in ((1, "SantaArmR"), (-1, "SantaArmL")):
        arm = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(arm)
        arm.parent = root
        arm.location = (side * 0.34, 0.0, 1.24)

        bm_a_red, bm_a_fur, bm_a_blk, bm_a_sil = (bmesh.new() for _ in range(4))
        # Shoulder ball + upper arm + slightly bent forearm
        add_ellipsoid(bm_a_red, (0, 0, 0), (0.095, 0.095, 0.095), segs=14, rings=10)
        elbow = Vector((side * 0.06, -0.04, -0.25))
        wrist = Vector((side * 0.08, -0.14, -0.46))
        add_tube(bm_a_red, (0, 0, 0), elbow, 0.086, 0.078, segs=14)
        add_ellipsoid(bm_a_red, elbow, (0.080, 0.080, 0.080), segs=12, rings=8)
        add_tube(bm_a_red, elbow, wrist, 0.076, 0.068, segs=14)
        # White fur wrist cuff + silver glove disconnect ring
        add_torus_ring(bm_a_fur, wrist, 0.072, 0.032, segs=16, ring_segs=8, rot=(0.4, 0, 0))
        add_torus_ring(bm_a_sil, wrist + Vector((0, -0.02, -0.03)), 0.062, 0.014, segs=14, ring_segs=6, rot=(0.4, 0, 0))
        # Chunky black EVA mitten glove + thumb
        hand_c = wrist + Vector((side * 0.01, -0.05, -0.08))
        add_ellipsoid(bm_a_blk, hand_c, (0.064, 0.072, 0.078), segs=14, rings=10)
        add_ellipsoid(bm_a_blk, hand_c + Vector((-side * 0.055, -0.02, 0.01)), (0.028, 0.032, 0.042), segs=10, rings=8)

        new_obj(f"{name}_Sleeve", bm_a_red, mat_red, arm)
        new_obj(f"{name}_Cuff", bm_a_fur, mat_fur, arm)
        new_obj(f"{name}_Glove", bm_a_blk, mat_black, arm)
        new_obj(f"{name}_Ring", bm_a_sil, mat_silver, arm)

    # ==========================================================
    # 4. Articulated Legs (SantaLegL, SantaLegR) — feet at Z = 0
    # ==========================================================
    for side, name in ((-1, "SantaLegL"), (1, "SantaLegR")):
        leg = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(leg)
        leg.parent = root
        leg.location = (side * 0.145, 0.0, 0.72)

        bm_l_red, bm_l_fur, bm_l_blk, bm_l_sil = (bmesh.new() for _ in range(4))
        # Pressurized red trouser thigh & shin (from z=0 down to z=-0.46)
        add_tube(bm_l_red, (0, 0, 0.02), (0, 0, -0.44), 0.115, 0.095, segs=16)
        # White fur boot cuff at z=-0.44
        add_torus_ring(bm_l_fur, (0, 0, -0.44), 0.098, 0.036, segs=18, ring_segs=8)
        # Chunky black lunar EVA boot shaft & treaded sole (down to z=-0.72 -> world Z=0!)
        add_tube(bm_l_blk, (0, 0, -0.46), (0, 0, -0.66), 0.096, 0.102, segs=16)
        add_box(bm_l_blk, (0, -0.055, -0.66), (0.185, 0.28, 0.11), bevel=0.028)
        # Silver moon-boot sole tread rim
        add_box(bm_l_sil, (0, -0.055, -0.705), (0.195, 0.29, 0.028), bevel=0.008)

        new_obj(f"{name}_Trouser", bm_l_red, mat_red, leg)
        new_obj(f"{name}_Cuff", bm_l_fur, mat_fur, leg)
        new_obj(f"{name}_Boot", bm_l_blk, mat_black, leg)
        new_obj(f"{name}_Sole", bm_l_sil, mat_silver, leg)

    # Export clean GLB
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
            c.data.calc_loop_triangles()
            tris += len(c.data.loop_triangles)
    print(f"[space-santa] Exported {OUTPUT_GLB} ({OUTPUT_GLB.stat().st_size/1024:.1f} KB, {meshes} meshes, {tris} tris)")

    if "--preview" in sys.argv:
        idx = sys.argv.index("--preview")
        out_dir = Path(sys.argv[idx + 1]) if idx + 1 < len(sys.argv) else (REPO_ROOT / "captures" / "space-santa")
        render_previews(out_dir)


def render_previews(preview_dir):
    preview_dir.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.view_settings.view_transform = "AgX"

    world = bpy.data.worlds.new("LunarSantaWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.015, 0.02, 0.035, 1.0)
        bg.inputs["Strength"].default_value = 0.7

    sun_d = bpy.data.lights.new("Sun", type="SUN")
    sun_d.energy = 4.2
    sun_o = bpy.data.objects.new("Sun", sun_d)
    bpy.context.collection.objects.link(sun_o)
    sun_o.rotation_euler = Euler((math.radians(48), math.radians(-15), math.radians(32)), "XYZ")

    fill_d = bpy.data.lights.new("Earthshine", type="SUN")
    fill_d.energy = 1.2
    fill_d.color = (0.6, 0.8, 1.0)
    fill_o = bpy.data.objects.new("Earthshine", fill_d)
    bpy.context.collection.objects.link(fill_o)
    fill_o.rotation_euler = Euler((math.radians(35), math.radians(20), math.radians(-140)), "XYZ")

    bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, 0))
    g = bpy.context.active_object
    g.data.materials.append(make_mat("Regolith", 0x5A5D62, roughness=0.92))

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50
    cam_o = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    target = Vector((0, 0, 1.02))
    for fname, pos in [
        ("01-front34.png", Vector((1.4, -2.8, 1.35))),
        ("02-rear34.png", Vector((-1.8, 2.6, 1.45))),
    ]:
        cam_o.location = pos
        cam_o.rotation_euler = (target - pos).normalized().to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(preview_dir / fname)
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    build_space_santa()
