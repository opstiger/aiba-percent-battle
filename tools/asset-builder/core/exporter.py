"""Clean glTF/GLB exporter and automatic 2-angle EEVEE studio preview renderer."""
import math
from pathlib import Path

import bpy
from mathutils import Euler, Vector

from .materials import make_material


def export_glb(root, out_path):
    out_path = Path(out_path)
    out_path.parent.mkdir(parents=True, exist_ok=True)

    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for child in root.children_recursive:
        child.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=str(out_path),
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_materials="EXPORT",
    )
    return round(out_path.stat().st_size / 1024.0, 1)


def render_studio_preview(root, preview_path, size_m):
    """Render a clean 3/4 studio preview PNG sized automatically from asset bounds."""
    preview_path = Path(preview_path)
    preview_path.parent.mkdir(parents=True, exist_ok=True)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 480
    scene.view_settings.view_transform = "AgX"

    world = bpy.data.worlds.new("AssetBuilderPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.05, 0.07, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    sun_d = bpy.data.lights.new("KeySun", type="SUN")
    sun_d.energy = 3.6
    sun_o = bpy.data.objects.new("KeySun", sun_d)
    bpy.context.collection.objects.link(sun_o)
    sun_o.rotation_euler = Euler((math.radians(48), math.radians(-16), math.radians(36)), "XYZ")

    fill_d = bpy.data.lights.new("FillSun", type="SUN")
    fill_d.energy = 1.2
    fill_d.color = (0.72, 0.85, 1.0)
    fill_o = bpy.data.objects.new("FillSun", fill_d)
    bpy.context.collection.objects.link(fill_o)
    fill_o.rotation_euler = Euler((math.radians(32), math.radians(24), math.radians(-138)), "XYZ")

    bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, -0.002))
    ground = bpy.context.active_object
    ground.data.materials.append(make_material("StudioFloor", {"color": "#4A4E56", "roughness": 0.86, "metallic": 0.0}))

    cam_d = bpy.data.cameras.new("PreviewCam")
    cam_d.lens = 48
    cam_o = bpy.data.objects.new("PreviewCam", cam_d)
    bpy.context.collection.objects.link(cam_o)
    scene.camera = cam_o

    span = max(size_m[0], size_m[1], size_m[2], 0.8)
    target = Vector((0.0, 0.0, size_m[2] * 0.48))
    cam_pos = Vector((span * 1.18, -span * 1.48, size_m[2] * 0.92 + span * 0.35))
    cam_o.location = cam_pos
    cam_o.rotation_euler = (target - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(preview_path)
    bpy.ops.render.render(write_still=True)
