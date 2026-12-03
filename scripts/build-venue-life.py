"""Optimize the venue wildlife from the attributed source GLBs using Blender."""
from pathlib import Path
import json
import struct
import sys

import bpy
import numpy as np
from mathutils.kdtree import KDTree


def glb_parts(data):
    json_size, _ = struct.unpack_from("<II", data, 12)
    binary_start = 20 + json_size + 8
    return json.loads(data[20:20 + json_size]), binary_start


def accessor(data, gltf, binary_start, index):
    info = gltf["accessors"][index]
    view = gltf["bufferViews"][info["bufferView"]]
    dtype = np.dtype({5126: "<f4", 5123: "<u2", 5121: "u1"}[info["componentType"]])
    components = int(info["type"][-1])
    return np.ndarray(
        (info["count"], components), dtype=dtype, buffer=data,
        offset=binary_start + view.get("byteOffset", 0) + info.get("byteOffset", 0),
        strides=(view.get("byteStride", components * dtype.itemsize), dtype.itemsize),
    )


def restore_brush_colors(original, exported):
    """Transfer the original vertex paint by material after Blender merges the color slots."""
    source_data, result_data = original.read_bytes(), bytearray(exported.read_bytes())
    source_mesh, source_offset = glb_parts(source_data)
    result_mesh, result_offset = glb_parts(result_data)
    primitives = {
        source_mesh["materials"][piece["material"]]["name"]: piece["attributes"]
        for mesh in source_mesh["meshes"] for piece in mesh["primitives"]
        if "COLOR_0" in piece["attributes"]
    }
    for mesh in result_mesh["meshes"]:
        for piece in mesh["primitives"]:
            material = result_mesh["materials"][piece["material"]]["name"]
            if material not in primitives:
                continue
            source_attributes, result_attributes = primitives[material], piece["attributes"]
            original_points = accessor(source_data, source_mesh, source_offset, source_attributes["POSITION"])
            original_colors = accessor(source_data, source_mesh, source_offset, source_attributes["COLOR_0"])
            new_points = accessor(result_data, result_mesh, result_offset, result_attributes["POSITION"])
            new_colors = accessor(result_data, result_mesh, result_offset, result_attributes["COLOR_0"])
            tree = KDTree(len(original_points))
            for index, point in enumerate(original_points):
                tree.insert(point, index)
            tree.balance()
            closest = [tree.find(point)[1] for point in new_points]
            rgb = original_colors[closest, :3].astype(np.float64)
            if original_colors.dtype.kind == "u":
                rgb /= np.iinfo(original_colors.dtype).max
            if new_colors.dtype.kind == "u":
                rgb = np.rint(rgb * np.iinfo(new_colors.dtype).max)
            new_colors[:, :3] = rgb
    exported.write_bytes(result_data)

source, output = map(Path, sys.argv[sys.argv.index("--") + 1:])
animals = {
    "gull": ("Herring Gull", .16, {"Fly", "Glide"}),
    "cow": ("Dairy Cow", .12, {"Graze"}),
    "horse": ("Bay Horse", .095, {"Gallop"}),
}

output.mkdir(parents=True, exist_ok=True)
for key, (title, ratio, clips) in animals.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    original, exported = source / f"{key}.glb", output / f"{key}.glb"
    bpy.ops.import_scene.gltf(filepath=str(original))
    for obj in bpy.context.scene.objects:
        if obj.type != "MESH":
            continue
        bpy.context.view_layer.objects.active = obj
        paint = obj.data.color_attributes.get("Color")
        if paint:
            for material in obj.data.materials:
                for node in material.node_tree.nodes:
                    if node.type == "VERTEX_COLOR":
                        node.layer_name = paint.name
        modifier = obj.modifiers.new("Venue silhouette reduced for real-time use", "DECIMATE")
        modifier.ratio = ratio
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    for image in list(bpy.data.images):
        if max(image.size) > 512:
            factor = 512 / max(image.size)
            image.scale(*(max(1, round(size * factor)) for size in image.size))
            image.pack()
    for obj in bpy.context.scene.objects:
        if not obj.animation_data:
            continue
        for track in list(obj.animation_data.nla_tracks):
            if track.name not in clips:
                obj.animation_data.nla_tracks.remove(track)
        action = obj.animation_data.action
        if action and action.name not in clips:
            obj.animation_data.action = None
    bpy.ops.export_scene.gltf(filepath=str(exported), export_format="GLB",
                              export_animation_mode="NLA_TRACKS",
                              export_copyright=f"{title} by vinish.dev, CC BY 4.0. Reduced for aiBA.",
                              export_apply=True, export_vertex_color="NAME", export_vertex_color_name="Color",
                              export_optimize_animation_size=True)
    restore_brush_colors(original, exported)
