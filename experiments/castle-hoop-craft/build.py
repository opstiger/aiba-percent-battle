"""Build the castle basket support fittings offline with Sand3D and Blender."""
from pathlib import Path
from math import cos, pi, sin

import bpy
import numpy as np
import sand3d as s3d
from mathutils import Vector, noise


OUTPUT = Path(__file__).resolve().parents[2] / "assets" / "castle" / "forged-hoop-fittings.glb"
BATCHES = {
    "Painted iron": [], "Cast iron": [], "Worn steel": [], "Tarnished brass": [], "Seals": [],
}


def point(xyz):
    x, height, forward = xyz
    return Vector((x * 1000, -forward * 1000, height * 1000))


def part(obj, finish, bevel_mm=0, position=None, axis=None):
    if position is not None:
        obj.location = point(position)
    if axis is not None:
        obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(axis.normalized()).to_euler()
    if bevel_mm:
        bevel = obj.modifiers.new("Rounded casting edges", "BEVEL")
        bevel.width = bevel_mm
        bevel.segments = 2
    BATCHES[finish].append(obj)
    return obj


def plate(name, size, at, finish="Cast iron", bevel=5):
    return part(s3d.box(name, *size), finish, bevel, at)


def ring(name, diameter, bore, length, at, axis, finish, bevel=1.8):
    return part(s3d.tube(name, diameter, bore, length), finish, bevel, at, axis)


def bolt(at, axis=Vector((0, 0, 1)), size=29):
    with s3d.facets(8):
        ring("Steel washer", size * 1.62, size * .55, 4, at, axis, "Worn steel", bevel=0)
    base = point(at) + axis * 3
    head = part(s3d.extrude("Hex head", s3d.polygon(6, size), size * .47), "Worn steel", 1.4, at, axis)
    head.location = base


def shoes():
    for x, z, height in [(.49, -.08, 286), (-.52, -.19, 239)]:
        plate("Recessed tar seam", (464, 676, 9), (x, .001, z), "Seals", 2)
        plate("Cast deck shoe", (460, 670, 35), (x, .009, z))
        for side in [-1, 1]:
            xx = x + side * .194
            plate("Bent timber cheek", (43, 312, height), (xx, .037, z + side * .024), "Painted iron", 7)
            for offset in [-.246, .24]:
                bolt((x + side * .15, .044, z + offset), size=35)
        for sign in [-1, 1]:
            plate("Raised end lip", (360, 25, 47), (x, .044, z + sign * .162), "Cast iron", 5)
            # Pressed end gussets carry the bracket load toward the deck bolts.
            profile = s3d.poly([(0, 0), (141, 0), (141, 20), (16, 114), (0, 114)], fillet=3)
            gusset = part(s3d.extrude("End gusset", profile, 19), "Cast iron", 3, (x + .112, .044, z + sign * .12))
            gusset.rotation_euler = (pi/2, 0, -sign*pi/2)
        bolt((x + .217, .171, z + .059), Vector((1, 0, 0)), 36)


def collars():
    for x, y, z, width, depth in [(.43, 1.36, -.15, 434, 384), (.16, 3.287, .44, 373, 361)]:
        for sign in [-1, 1]:
            cheek_x = x + sign * (width * .0005 - .014)
            plate("Clamping cheek", (36, depth + 36, 208), (cheek_x, y - .106, z), "Painted iron", 8)
            for shift in [-.063, .073]:
                bolt((cheek_x + sign * .019, y + shift, z + .036), Vector((sign, 0, 0)), 33)
            plate("Folded lip reinforcement", (11, 281, 24),
                  (cheek_x + sign * .021, y - .075, z), "Cast iron", 3)
            end_z = z + sign * depth * .0005
            plate("Folded joining flange", (width + 78, 33, 158), (x, y - .076, end_z), "Cast iron", 6)
            plate("Soft sealing strip", (width + 14, 11, 20), (x, y - .096, end_z), "Seals", 2)
            for bolt_sign in [-1, 1]:
                bx = x + bolt_sign * (width * .0005 + .019)
                bolt((bx, y + bolt_sign * .013, end_z + sign * .018), Vector((0, -sign, 0)), 37)


def pipework():
    path = [(-.59, .049, .20), (-.64, .68, .23), (-.67, 1.43, .29),
            (-.54, 2.28, .45), (-.39, 2.82, .69), (-.36, 3.16, 1.39), (-.37, 3.408, 2.22)]
    with s3d.facets(14, smooth=True):
        part(s3d.wire("Reused return pipe", [point(p) for p in path], 120, fillet=112, tip="flat", rings=12), "Painted iron")
        ring("Deck pipe flange", 230, 117, 46, path[0], Vector((0, 0, 1)), "Cast iron")
        for index in (1, 3, 5):
            at = path[index]
            axis = (point(path[index + 1]) - point(path[index - 1])).normalized()
            ring("Split pipe sleeve", 151, 116, 74, at, axis, "Cast iron")
            ring("Sleeve face", 187, 115, 14, at, axis, "Tarnished brass" if index == 3 else "Worn steel")
            side = axis.cross(Vector((0, 1, 0))).normalized()
            up = axis.cross(side).normalized()
            for n in range(4):
                a = n * pi / 2 + .12
                v = point(at) + axis * 15 + 77 * (cos(a) * side + sin(a) * up)
                bolt((v.x / 1000, v.z / 1000, -v.y / 1000), axis, 21)
    for x in [-.71, -.47]:
        bolt((x, .07, .20), size=26)


def wear_texture():
    size = 256
    rng = np.random.default_rng(6842)
    y, x = np.mgrid[:size, :size] / size

    def tile(columns, rows):
        grid = rng.random((rows, columns))
        u, v = x * columns, y * rows
        i, j = u.astype(int), v.astype(int)
        a, b = u - i, v - j
        a, b = a*a*(3 - 2*a), b*b*(3 - 2*b)
        return ((1-a)*grid[j, i] + a*grid[j, (i+1) % columns]) * (1-b) + (
            (1-a)*grid[(j+1) % rows, i] + a*grid[(j+1) % rows, (i+1) % columns]) * b

    streaks = np.maximum(0, tile(29, 6) - .50) * tile(9, 10)
    chips = np.maximum(0, tile(39, 31) - .67) * tile(14, 12)
    pitting = tile(105, 99) - .5
    colors = np.ones((size, size, 4), dtype=np.float32)
    for channel, wear in enumerate((.33, .57, .67)):
        colors[:, :, channel] = np.clip(.98 - chips*.77 - streaks*wear + pitting*.19, .38, 1)
    image = bpy.data.images.new("Iron wear tile", size, size, alpha=False)
    image.pixels.foreach_set(colors.ravel())
    image.pack()
    return image


def finish_material(name, roughness, metal, texture):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    base = mat.node_tree.nodes.get("Principled BSDF")
    base.inputs["Roughness"].default_value = roughness
    base.inputs["Metallic"].default_value = metal
    if texture:
        color = mat.node_tree.nodes.new("ShaderNodeTexImage")
        color.image = texture
        mat.node_tree.links.new(color.outputs["Color"], base.inputs["Base Color"])
    return mat


def bake_batch(objects, name, rgb, roughness, metal, texture):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        bpy.context.view_layer.objects.active = obj
        for modifier in list(obj.modifiers):
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        obj.select_set(True)
    obj = objects[0]
    bpy.context.view_layer.objects.active = obj
    if len(objects) > 1:
        bpy.ops.object.join()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.name = name
    obj.data.materials.clear()
    obj.data.materials.append(finish_material(name, roughness, metal, texture))
    mesh = obj.data
    color = mesh.color_attributes.new(name="Weathering", type="BYTE_COLOR", domain="POINT")
    mesh.color_attributes.active_color = color
    mesh.color_attributes.render_color_index = 0
    for vertex in mesh.vertices:
        p = vertex.co
        stroke = noise.noise_vector(Vector((p.x * .017, p.y * .018, p.z * .002)))[0]
        grit = noise.noise_vector(p * .051)[1]
        shade = 1 + .31 * stroke + .13 * grit
        rust = max(0, stroke + .45 * grit - .16) * (.69 if name == "Painted iron" else .36)
        oxidized = (.204, .095, .051)
        color.data[vertex.index].color = tuple(value * shade * (1-rust) + tint * rust for value, tint in zip(rgb, oxidized)) + (1,)
        vertex.co *= .001
    mesh.update()
    if texture:
        uv = mesh.uv_layers.new(name="Iron wear")
        mesh.uv_layers.active = uv
        for face in mesh.polygons:
            axis = max(range(3), key=lambda i: abs(face.normal[i]))
            u, v = ((1, 2), (0, 2), (0, 1))[axis]
            for index in face.loop_indices:
                p = mesh.vertices[mesh.loops[index].vertex_index].co
                uv.uv[index].vector = (p[u] * 1.65, p[v] * 1.65)
    mesh.calc_loop_triangles()
    return obj, len(mesh.loop_triangles)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s3d.facets(10, smooth=True)
    shoes()
    collars()
    pipework()
    root = bpy.data.objects.new("Castle forged hoop fittings", None)
    bpy.context.collection.objects.link(root)
    looks = [((.095, .135, .117), .78, .22), ((.100, .083, .059), .74, .32),
             ((.292, .233, .162), .55, .43), ((.244, .157, .068), .51, .46), ((.045, .035, .024), .94, 0)]
    texture = wear_texture()
    triangles = 0
    for (name, objects), look in zip(BATCHES.items(), looks):
        mesh, count = bake_batch(objects, name, *look, texture if name in ("Painted iron", "Cast iron") else None)
        mesh.parent = root
        triangles += count
    bpy.ops.export_scene.gltf(filepath=str(OUTPUT), export_format="GLB", export_yup=True, export_animations=False,
                             export_vertex_color="ACTIVE")
    print(f"Sand3D {s3d.__version__}, Blender {bpy.app.version_string}, {triangles:,} triangles / basket, {OUTPUT.stat().st_size:,} bytes")


if __name__ == "__main__":
    main()
