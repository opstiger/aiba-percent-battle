"""Declarative Blender bmesh primitives for parametric game-asset builders.

All builders author in meters with Blender +Z up, -Y front, +X right.
When exported via glTF (export_yup=True), engines (Three.js / Unity / Godot)
receive +Y up, +Z front, +X right.
"""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector


def clear_scene():
    """Idempotently reset Blender to an empty scene before every build."""
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_to_linear(hex_val):
    if isinstance(hex_val, str):
        hex_val = int(hex_val.lstrip("#"), 16)
    return (
        srgb_to_linear(((hex_val >> 16) & 0xFF) / 255.0),
        srgb_to_linear(((hex_val >> 8) & 0xFF) / 255.0),
        srgb_to_linear((hex_val & 0xFF) / 255.0),
        1.0,
    )


def make_empty(name, location=(0, 0, 0), parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.location = location
    if parent is not None:
        obj.parent = parent
    return obj


def new_mesh_obj(name, bm, mat, parent=None, smooth=False, location=(0, 0, 0), subsurf=0):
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


def set_vcol(bm, color_fn):
    layer = bm.loops.layers.color.verify()
    for face in bm.faces:
        col = color_fn(face)
        for loop in face.loops:
            loop[layer] = col


def add_box(bm, center, size, rot=(0, 0, 0), bevel=0.008, segments=1):
    mat = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    if bevel > 0:
        edges = list({e for v in res["verts"] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segments, affect="EDGES", clamp_overlap=True)
    return res["verts"]


def add_tube(bm, p0, p1, r0, r1=None, segs=12, cap=True):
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


def add_ellipsoid(bm, center, radii, segs=18, rings=12, rot=(0, 0, 0)):
    mat = (
        Matrix.Translation(center)
        @ Euler(rot, "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
    )
    return bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=mat)["verts"]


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


def add_loft(bm, sections, segs=20, close_start=True, close_end=True):
    rings = []
    for center, rx, ry, rot in sections:
        c = Vector(center)
        q = Euler(rot, "XYZ").to_matrix()
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new(c + q @ Vector((math.cos(a) * rx, math.sin(a) * ry, 0.0))))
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


def add_weathered_plank(bm, center, size, rot=(0, 0, 0), segs_x=8, jitter=0.003, seed=1):
    """Subdivided wood plank with subtle organic edge wobble (avoids sterile box look)."""
    rng = random.Random(seed)
    cx, cy, cz = center
    lx, ly, lz = size
    q = Euler(rot, "XYZ").to_matrix()
    rings = []
    for i in range(segs_x + 1):
        u = i / segs_x
        x = (u - 0.5) * lx
        edge_w = math.sin(u * math.pi)
        jy = rng.uniform(-jitter, jitter) * edge_w
        jz = rng.uniform(-jitter, jitter) * edge_w
        hy, hz = ly * 0.5, lz * 0.5
        pts = [
            Vector((x, -hy + jy, -hz + jz)),
            Vector((x, hy + jy, -hz + jz)),
            Vector((x, hy + jy, hz + jz)),
            Vector((x, -hy + jy, hz + jz)),
        ]
        rings.append([bm.verts.new(Vector((cx, cy, cz)) + q @ p) for p in pts])
    for i in range(segs_x):
        rA, rB = rings[i], rings[i + 1]
        for k in range(4):
            kn = (k + 1) % 4
            bm.faces.new((rA[k], rB[k], rB[kn], rA[kn]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
