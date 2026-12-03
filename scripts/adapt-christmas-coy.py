"""Blender --background --python scripts/adapt-christmas-coy.py -- /path/to/coy.glb"""
from pathlib import Path
import runpy
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
SOURCE = Path(sys.argv[sys.argv.index("--") + 1])
if not SOURCE.is_file():
    raise FileNotFoundError(SOURCE)

# Use the same joints, snow-contact dimensions and knitted scarf as the existing visitor.
runpy.run_path(str(ROOT / "scripts/build-christmas-westie.py"), run_name="westie_template")
scene = bpy.context.scene
bpy.context.view_layer.update()
scarf_names = {"Lower scarf fold", "Upper scarf fold", "Hanging knitted scarf", "Knitted scarf hem"}
pivots = {}
parents = {}
scarf_meshes = []
for obj in list(scene.objects):
    if obj.type == "EMPTY" or obj.name == "WestieNose":
        pivots[obj.name] = obj.matrix_world.translation.copy()
        parents[obj.name] = obj.parent.name if obj.parent else None
    if obj.name in scarf_names:
        parent = obj.parent.name
        transform = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = Matrix.Identity(4)
        obj.data.transform(transform)
        # Widen the two folds around Coy's thicker neck.
        for v in obj.data.vertices:
            v.co.x *= 1.09
            v.co.y = -.128 + (v.co.y + .111) * 1.02
            v.co.z -= .009
        scarf_meshes.append((obj, parent))

for obj in list(scene.objects):
    if obj.name not in scarf_names:
        bpy.data.objects.remove(obj, do_unlink=True)
pivots["WestieNose"] = Vector((0, -.214, .269))

armature = bpy.data.armatures.new("Coy skeleton")
rig = bpy.data.objects.new("Coy animation rig", armature)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
for name, pos in pivots.items():
    bone = armature.edit_bones.new(name)
    bone.head, bone.tail = pos, pos + Vector((0, 0, .009))
for name, parent in parents.items():
    if parent:
        armature.edit_bones[name].parent = armature.edit_bones[parent]
bpy.ops.object.mode_set(mode="OBJECT")

def bind(obj):
    obj.parent = rig
    modifier = obj.modifiers.new("Court movements", "ARMATURE")
    modifier.object = rig

for obj, parent in scarf_meshes:
    obj.vertex_groups.new(name=parent).add(list(range(len(obj.data.vertices))), 1, "REPLACE")
    bind(obj)

bpy.ops.import_scene.gltf(filepath=str(SOURCE), merge_vertices=False)
bpy.context.view_layer.update()
imported = [obj for obj in scene.objects if obj.type == "MESH" and obj.name not in scarf_names]
# The author painted with Tilt Brush. A brush mesh can contain both fur and landscape.
# The bounds below are in the original painting's coordinates (height and longitudinal axis).
def dog_region(x, h, z):
    if abs(x) > .52 or h < .07 or h > 2.19 or not -1.205 < z < 1.135:
        return False
    if h < .56:
        return (-.78 < z < -.38 or .25 < z < .66) and .055 < abs(x) < .41
    if h < .65 and -.37 < z < .24:
        return False
    return True

def ramp(a, b, values):
    t = np.clip((values - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

def weights_for(x, h, z):
    head = ramp(1.20, 1.53, h) * (1 - ramp(-.62, -.28, z))
    tail = ramp(.62, .88, z) * ramp(1.27, 1.52, h)
    legs = 1 - ramp(.72, 1.07, h)
    body = 1 - head - tail - legs
    jaw = head * (1-ramp(1.46, 1.60, h)) * (1-ramp(-.93,-.77,z))
    ear = head * ramp(1.96, 2.09, h)
    # Blink just the eye strokes, with a feathered transition at their edges.
    eye = head * (1-ramp(.80,1.12, np.sqrt(((np.abs(x)-.135)/.063)**2 +
                ((h-1.77)/.040)**2 + ((z+.975)/.060)**2)))
    result = {"WestieBody":body, "WestieHead":head-jaw-ear-eye, "WestieJaw":jaw, "WestieTail":tail}
    right = x < 0  # rotate the painting 180 degrees to face the court's +Z
    for side, side_mask in (("R",right),("L",~right)):
        result["Ear"+side] = ear*side_mask
        result["Eye"+side] = eye*side_mask
        for leg, leg_mask in (("F",z<0), ("H",z>=0)):
            label = leg+side
            amount = legs * leg_mask * side_mask
            hip = ramp(.58,.84,h)
            paw = 1-ramp(.20,.36,h)
            result["Leg"+label] = amount*hip
            result["Knee"+label] = amount*(1-hip-paw)
            result["Paw"+label] = amount*paw
    return result

def soften_coat_colors(mesh):
    # Tilt Brush encodes the paint and opacity in vertex colors. Only recolor
    # light pigments so the charcoal eyes, lips, nose and claws stay legible.
    paint = mesh.color_attributes.active_color
    if paint is None:
        return
    rgba = np.empty(len(paint.data)*4,dtype=np.float32)
    paint.data.foreach_get("color",rgba)
    rgba = rgba.reshape(-1,4)
    rgb = rgba[:,:3]
    value = rgb @ np.array([.213,.715,.072])
    fur = value > .39
    t = ramp(.44,.94,value[fur])[:,None]
    root = np.array([.77,.785,.79])
    white = np.array([.995,.985,.96])
    rgb[fur] = root + (white-root)*t
    paint.data.foreach_set("color",rgba.ravel())

def set_weights(obj, weights):
    for name, values in weights.items():
        buckets = np.rint(np.clip(values,0,1)*96).astype(int)
        if buckets.max() == 0:
            continue
        group = obj.vertex_groups.new(name=name)
        for value in np.unique(buckets[buckets>0]):
            group.add(np.flatnonzero(buckets==value).tolist(), float(value)/96, "REPLACE")

def undercoat():
    # The Tilt Brush strokes leave windows through to the environment. A fine,
    # continuous layer beneath them keeps the black forest out of the white coat.
    # (longitudinal position, half-width, underside, back) in painting coordinates.
    sections = [(-.78,.11,1.30,1.50),(-.72,.23,1.24,1.64),
                (-.57,.32,.83,1.89),(-.40,.345,.74,1.60),
                (-.17,.365,.73,1.415),(.12,.33,.74,1.40),
                (.38,.32,.71,1.39),(.56,.29,.68,1.37),(.74,.17,.86,1.30),
                (.80,.035,1.01,1.18)]
    sides = 28
    vertices,faces = [],[]
    for row,(z,r,lo,hi) in enumerate(sections):
        for col in range(sides):
            angle = 2*np.pi*col/sides
            x = r*np.cos(angle)
            h = (lo+hi)/2 + (hi-lo)/2*np.sin(angle)
            vertices.append((x,-z,h))
            if row:
                k = (col+1)%sides
                faces.append(((row-1)*sides+col,(row-1)*sides+k,row*sides+k,row*sides+col))
    faces += [tuple(reversed(range(sides))),tuple(range(len(vertices)-sides,len(vertices)))]
    mesh = bpy.data.meshes.new("Continuous inner coat")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    ob = bpy.data.objects.new("Coy soft undercoat",mesh)
    scene.collection.objects.link(ob)
    base = bpy.data.materials.new("Pearl white roots")
    base.use_nodes = True
    shader = base.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (.95,.95,.925,1)
    shader.inputs["Roughness"].default_value = .94
    mesh.materials.append(base)
    for face in mesh.polygons:
        face.use_smooth = True
    x,forward,h = np.asarray(vertices).T
    set_weights(ob,weights_for(x,h,-forward))
    mesh.transform(transform)
    bind(ob)

brushes = {"ShinyHull","Toon","OilPaint","Wire","Ink","Icing","Spikes","ThickPaint",
           "TaperedFlat","Highlighter","WigglyGraphite"}
scale = .180
transform = Matrix.Translation((0,-.009,-.024)) @ Matrix.Diagonal(Vector((-scale,-scale,scale,1)))
for obj in imported:
    mat = obj.data.materials[0]
    brush = mat.name.removeprefix("brush_")
    if brush not in brushes:
        bpy.data.objects.remove(obj, do_unlink=True)
        continue
    # Some Tilt Brush exports omit the metallic factor (glTF then defaults to 1).
    # Snow lighting needs diffuse hair rather than mirrored white brush strokes.
    shader = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if shader and brush in {"Spikes","Wire","Icing","ThickPaint","OilPaint","TaperedFlat"}:
        shader.inputs["Metallic"].default_value = 0
        shader.inputs["Roughness"].default_value = .84
    world = obj.matrix_world.copy()
    obj.parent = None
    obj.matrix_world = Matrix.Identity(4)
    obj.data.transform(world)
    # Keep the original diffuse and silhouette texture; soften the deep grooves
    # of the oil-paint normal maps at the scale of a terrier on a snowy court.
    for node in mat.node_tree.nodes:
        if node.type == "NORMAL_MAP":
            node.inputs["Strength"].default_value = .19
    soften_coat_colors(obj.data)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for face in list(bm.faces):
        center = face.calc_center_median()
        # Shore strokes cross beneath the paws: their triangles are many times
        # longer than the toes, even when their centroid falls inside a paw.
        shoreline = center.z < .60 and any(edge.calc_length() > .115 for edge in face.edges)
        if shoreline or not dog_region(center.x,center.z,-center.y):
            bm.faces.remove(face)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    if not obj.data.polygons:
        bpy.data.objects.remove(obj, do_unlink=True)
        continue
    # Simplify the individual brush surfaces before adding skin weights and coat motion.
    if len(obj.data.polygons) > 2000:
        bpy.context.view_layer.objects.active = obj
        simplify = obj.modifiers.new("Court brush detail", "DECIMATE")
        simplify.ratio = .22 if brush in {"Spikes","ThickPaint","Icing"} else .46
        bpy.ops.object.modifier_apply(modifier=simplify.name)
    count = len(obj.data.vertices)
    coords = np.empty(count*3,dtype=np.float32)
    obj.data.vertices.foreach_get("co",coords)
    x, forward, h = coords.reshape(-1,3).T
    z = -forward
    set_weights(obj,weights_for(x,h,z))
    obj.data.transform(transform)
    if brush in {"OilPaint","Spikes","ThickPaint","Icing","TaperedFlat"}:
        # Each stroke is separate geometry. Blend its ridged normals with the coat
        # surface so neighbouring hairs share a soft highlight in the same light.
        mesh = obj.data
        loop_count = len(mesh.loops)
        normals = np.empty(loop_count*3,dtype=np.float32)
        mesh.corner_normals.foreach_get("vector",normals)
        normals = normals.reshape(-1,3)
        ids = np.empty(loop_count,dtype=np.int32)
        mesh.loops.foreach_get("vertex_index",ids)
        face_zone = (1-ramp(-.66,-.37,z))*ramp(1.21,1.54,h)
        coat_normal = np.column_stack((-x/.40,
                            (z+.03)/.95*(1-face_zone)+(z+.74)/.34*face_zone,
                            (h-1.0)/.56*(1-face_zone)+(h-1.62)/.44*face_zone+.50))
        coat_normal /= np.maximum(np.linalg.norm(coat_normal,axis=1,keepdims=True),.001)
        dot = np.sum(normals*coat_normal[ids],axis=1,keepdims=True)
        # For double-sided ribbons keep the normal in its original hemisphere.
        target = coat_normal[ids]*np.where(dot<0,-1,1)
        blended = .32*normals + .68*target
        blended /= np.maximum(np.linalg.norm(blended,axis=1,keepdims=True),.001)
        mesh.normals_split_custom_set(blended.tolist())
    obj.name = "Coy " + brush
    bind(obj)
    if brush in {"OilPaint","Spikes","ThickPaint","Wire","TaperedFlat","Ink"}:
        obj.shape_key_add(name="Basis")
        # Short correlated displacements follow the original painted coat. Keep the muzzle
        # and feet anchored and let the longer strokes sway around the cheeks and flanks.
        sway = ramp(.28,.73,h)*(1-ramp(.76,1.08,-z))*(1-.76*ramp(1.92,2.12,h))
        sway *= (.32+.68*np.abs(np.sin(11*h+5*z+2*x)))
        for name, dx, dy, dz in (("Breeze",.004,.002,-.0009),("Stride",.0008,.003,.002)):
            key = obj.shape_key_add(name=name)
            offset = np.column_stack((dx*sway,dy*sway,dz*sway))
            basis = np.empty(count*3,dtype=np.float32)
            obj.data.vertices.foreach_get("co",basis)
            key.data.foreach_set("co",(basis.reshape(-1,3)+offset).astype(np.float32).ravel())

undercoat()

for obj in list(scene.objects):
    if obj.type == "EMPTY":
        bpy.data.objects.remove(obj,do_unlink=True)
rig["title"] = "Coy by the lake"
rig["author"] = "lindaxdiva"
rig["source"] = "https://sketchfab.com/3d-models/coy-by-the-lake-e69abb6769784558997ba1c3512f1a82"
rig["license"] = "https://creativecommons.org/licenses/by-sa/4.0/"
rig["changes"] = "Dog extracted, rescaled, skinned, given a white and pearl-gray coat, coat motion and a knitted scarf for aiBA."
out = ROOT / "assets/christmas/coy-westie.glb"
bpy.ops.export_scene.gltf(filepath=str(out),export_format="GLB",export_animations=False,
                          export_morph_normal=False,export_all_vertex_colors=True,export_extras=True,
                          export_copyright="Coy by the lake by lindaxdiva. aiBA adaptation. CC BY-SA 4.0")
