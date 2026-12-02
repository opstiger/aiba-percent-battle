"""Build the two original arena backstops with Sand3D and Blender."""
from math import pi
from pathlib import Path

import bpy
import sand3d as s3d
from mathutils import Matrix, Vector


OUTPUT = Path(__file__).resolve().parents[1] / "assets" / "arena-backstops"
# Blender +Y points toward the stands. After glTF export the board is at Z=0,
# and the structure extends along -Z behind the board.
def mm(p):
    return Vector(p) * 1000


class Backstop:
    def __init__(self, materials):
        self.materials = materials
        self.parts = {name: [] for name in materials}

    def add(self, obj, material, bevel=0):
        if bevel:
            modifier = obj.modifiers.new("Soft edges", "BEVEL")
            modifier.width = bevel
            modifier.segments = 2
        self.parts[material].append(obj)
        return obj

    def block(self, name, size, center, material, bevel=6):
        obj = s3d.box(name, *mm(size))
        obj.location = mm(center) - Vector((0, 0, size[2] * 500))
        return self.add(obj, material, bevel)

    def member(self, name, start, end, width, depth, material, bevel=4):
        first, last = mm(start), mm(end)
        direction = last - first
        obj = s3d.box(name, width*1000, depth*1000, direction.length)
        obj.location = first
        obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(direction.normalized()).to_euler()
        return self.add(obj, material, bevel)

    def side(self, name, points, width, material, bevel=12, x=0):
        outline = s3d.poly([(back*1000, height*1000) for back, height in points])
        obj = s3d.extrude(name, outline, width*1000)
        obj.location.x = (x - width/2)*1000
        obj.rotation_euler = Matrix(((0,0,1), (1,0,0), (0,1,0))).to_euler()
        return self.add(obj, material, bevel)

    def axle(self, name, start, end, diameter, material, sides=12, bevel=1.5):
        first, last = mm(start), mm(end)
        direction = last - first
        with s3d.facets(sides, smooth=sides>6):
            obj = s3d.cylinder(name, diameter*1000, direction.length)
        obj.location = first
        obj.rotation_euler = Vector((0, 0, 1)).rotation_difference(direction.normalized()).to_euler()
        return self.add(obj, material, bevel)

    def hydraulic(self, start, joint, end):
        self.axle("Hydraulic cylinder", start, joint, .151, "dark", bevel=3)
        self.axle("Exposed steel piston", joint, end, .063, "steel")

    def export(self, name):
        root = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(root)
        total = 0
        for key, parts in self.parts.items():
            if not parts:
                continue
            bpy.ops.object.select_all(action="DESELECT")
            for part in parts:
                bpy.context.view_layer.objects.active = part
                for modifier in list(part.modifiers):
                    bpy.ops.object.modifier_apply(modifier=modifier.name)
                part.select_set(True)
            obj = parts[0]
            bpy.context.view_layer.objects.active = obj
            if len(parts)>1:
                bpy.ops.object.join()
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            obj.name = key
            rgb, rough, metal = self.materials[key]
            mat = bpy.data.materials.new(key)
            mat.use_nodes = True
            surface = mat.node_tree.nodes.get("Principled BSDF")
            surface.inputs["Base Color"].default_value = (*rgb, 1)
            surface.inputs["Roughness"].default_value = rough
            surface.inputs["Metallic"].default_value = metal
            obj.data.materials.clear()
            obj.data.materials.append(mat)
            for vertex in obj.data.vertices:
                vertex.co *= .001
            obj.data.update()
            obj.data.calc_loop_triangles()
            total += len(obj.data.loop_triangles)
            obj.parent = root
        path = OUTPUT / f"{name}.glb"
        bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB", export_yup=True, export_animations=False)
        print(f"{name}: {total:,} triangles, {path.stat().st_size:,} bytes")


def modern():
    m = Backstop({"dark": ((.047,.055,.065),.58,.38), "steel": ((.34,.39,.44),.36,.57),
                 "pad": ((.030,.036,.047),.85,.02), "trim": ((.061,.071,.089),.69,.13),
                 "rubber": ((.019,.024,.031),.94,0)})
    m.side("Steel chassis", [(1.58,.045),(3.32,.045),(3.32,.22),(1.66,.22)], 1.01, "dark", 16)
    m.side("Front padded skirt", [(1.49,.12),(2.14,.12),(2.14,.50),(1.69,.50),(1.51,.38)], 1.025, "pad", 29)
    m.side("Rear counterweight cover", [(2.15,.13),(3.36,.13),(3.36,.45),(3.18,.55),(2.18,.55)], .94, "pad", 23)
    m.side("Front impact pad", [(1.59,.41),(1.97,.41),(2.38,1.80),(2.24,2.03),(2.06,1.97),(1.89,.69)], .65, "pad", 33)
    m.side("Bent arm weldment", [(.19,2.99),(.19,3.17),(.39,3.21),(1.32,3.17),(1.66,3.11),
           (2.00,2.96),(2.27,2.54),(2.53,1.82),(2.50,1.56),(2.25,1.53),(2.11,2.40),
           (1.82,2.77),(1.50,2.87),(.43,2.99)], .317, "dark", 15)
    m.block("Board mounting yoke", (.42,.25,.182),(0,.196,3.073),"trim")
    m.block("Frame hinge cradle", (.53,.42,.16),(0,2.39,1.59),"dark",13)
    for x in (-.225,.225):
        side = 1 if x>0 else -1
        jack = side*.156
        m.hydraulic((jack,2.91,.32),(jack,2.68,1.22),(jack,2.23,2.44))
        m.member("Twin lift cheek",(x,2.61,.22),(x,2.38,1.61),.118,.20,"dark",9)
        m.member("Lower stabilizer link",(x*.70,2.45,1.39),(x*.70,1.90,2.69),.068,.08,"trim")
        m.axle("Hinge cap",(x,2.37,1.61),(side*.28,2.37,1.61),.127,"steel")
        m.block("Transport seam",(.012,.84,.017),(side*.472,2.78,.34),"trim",2)
        m.axle("Recessed caster",(x*1.68,3.04,.125),(side*.493,3.04,.125),.198,"rubber")
        m.block("Front leveling shoe",(.19,.25,.048),(side*.355,1.69,.031),"rubber",7)
    m.block("Front pad seam",(.557,.022,.015),(0,1.708,.756),"trim",3)
    m.block("Backplate load cradle",(.21,.21,.31),(0,.225,3.37),"dark",9)
    return m


def vintage():
    m = Backstop({"dark":((.108,.111,.101),.69,.34), "steel":((.35,.34,.305),.48,.57),
                 "paint":((.384,.355,.292),.71,.16),"pad":((.18,.037,.068),.86,0),
                 "trim":((.122,.025,.044),.92,0),"rubber":((.030,.029,.027),.92,0)})
    m.block("Rectangular ballast trolley",(1.09,1.61,.23),(0,2.54,.169),"dark",8)
    m.block("Ballast vinyl cushion",(1.09,1.58,.24),(0,2.56,.348),"pad",15)
    m.block("Rectangular upright pad",(.66,.315,1.50),(0,1.89,1.08),"pad",20)
    m.block("Upright vinyl cap",(.66,.32,.066),(0,1.89,1.82),"trim",9)
    m.block("Counterweight panel seam",(1.04,.02,.016),(0,2.36,.469),"trim",2)
    m.side("Painted rectangular boom",[(.22,2.98),(.22,3.17),(.38,3.18),(2.23,2.15),(2.37,1.93),(2.09,1.89)],.263,"paint",7)
    m.member("Lower fold brace",(0,2.69,.31),(0,1.44,2.37),.105,.112,"paint",4)
    m.block("Board clevis",(.42,.20,.195),(0,.20,3.10),"paint",6)
    m.block("Exposed pivot crossmember",(.54,.20,.14),(0,2.18,2.04),"dark",6)
    for x in (-.21,.21):
        side = 1 if x>0 else -1
        m.member("Rear upright steel",(x,2.15,.32),(x,2.18,2.05),.093,.175,"paint",5)
        m.member("Rear transport stay",(x,3.07,.24),(x,2.19,1.74),.065,.09,"dark",3)
        m.member("Paired pantograph stay",(x*.61,2.13,1.32),(x*.61,.34,2.88),.069,.075,"paint")
        m.axle("Historic axle nut",(x,2.17,2.04),(side*.298,2.17,2.04),.114,"steel",6)
        m.axle("Trolley wheel",(side*.375,3.08,.118),(side*.522,3.08,.118),.195,"rubber")
        m.block("Exposed leveling jack",(.12,.142,.104),(side*.43,1.85,.070),"steel",6)
        m.block("Pad stitching",(.012,.019,1.35),(side*.297,1.726,1.086),"trim",2)
    return m


if __name__ == "__main__":
    OUTPUT.mkdir(exist_ok=True, parents=True)
    for name, build in (("modern", modern), ("vintage", vintage)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        build().export(name)
