"""Build the original timber lodge and sleigh for the aiBA Christmas court.

Run with Blender in background mode from the repository root.
"""
import json
import math
import random
import struct
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Vector


OUTPUT = Path(__file__).resolve().parents[1] / "assets" / "christmas" / "lodge-and-sleigh.glb"
RAND = random.Random(20261202)


def atlas(name, snow=False):
    size = 256
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / (size - 1)
    rng = np.random.default_rng(89 if snow else 481)
    if snow:
        shade = .87 + .049 * np.sin(y * 18 + np.sin(x * 14)) + .050 * np.cos(y * 14 - x * 21)
        shade += rng.normal(0, .028, x.shape)
    else:
        warp = y + np.sin(x * 9 + y * 7) * .021
        for cx, cy, radius in [(.28, .43, .09), (.72, .71, .124), (.50, .20, .073)]:
            distance = ((x - cx) * .43) ** 2 + (y - cy) ** 2
            warp += (y - cy) * 1.8 * np.exp(-distance / (radius * radius))
        fiber = np.sin(warp * 234 + np.sin(x * 19) * .34)
        pore = np.maximum(0, np.cos(warp * 612 + x * 9)) ** 6
        shade = .68 + .105 * fiber - pore * .118 + .055 * np.cos(warp * 94) + rng.normal(0, .026, x.shape)
        for cx, cy, spread in [(.28, .43, .005), (.72, .71, .006), (.50, .20, .003)]:
            shade -= .22 * np.exp(-((x - cx)**2 * .18 + (y - cy)**2) / spread)
    pixels = np.ones((size, size, 4), dtype=np.float32)
    for channel, gain in enumerate((.98, 1., 1.05) if snow else (1.02, .99, .95)):
        pixels[:, :, channel] = np.clip(shade * gain, 0, 1)
    image = bpy.data.images.new(name, width=size, height=size)
    image.pixels.foreach_set(pixels.ravel())
    image.update()
    image.pack()
    return image


def surface(name, rgb, roughness=.85, metal=0, image=None, glow=0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = (*rgb, 1)
    bsdf = next(node for node in mat.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metal
    if image:
        image_node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        image_node.image = image
        image_node.label = name
        # glTF exports the texture multiplied by the Principled base-color factor.
        tint = mat.node_tree.nodes.new("ShaderNodeMixRGB")
        tint.blend_type = "MULTIPLY"
        tint.inputs[0].default_value = 1
        tint.inputs[2].default_value = (*rgb, 1)
        mat.node_tree.links.new(image_node.outputs["Color"], tint.inputs[1])
        mat.node_tree.links.new(tint.outputs[0], bsdf.inputs["Base Color"])
        mat["gltf_base_color"] = (*rgb, 1)
    if glow:
        bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
        bsdf.inputs["Emission Strength"].default_value = glow
    return mat


class Model:
    def __init__(self, name):
        self.root = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(self.root)
        self.layers = {}

    def add(self, mat, vertices, faces, smooth=False, uv=None):
        points, indices, shading, uvs = self.layers.setdefault(mat, ([], [], [], []))
        offset = len(points)
        points.extend(vertices)
        indices.extend(tuple(index + offset for index in face) for face in faces)
        shading.extend([smooth] * len(faces))
        uvs.extend(uv if uv is not None else [None] * len(faces))

    def block(self, mat, center, size, bevel=.028, rotation=(0., 0., 0.)):
        x, y, z = (extent * .5 for extent in size)
        b = min(bevel, x * .43, y * .43, z * .43)
        vertices = []
        for height, inset in [(-z, b), (-z + b, 0), (z - b, 0), (z, b)]:
            a, c, corner = x-inset, y-inset, b*.83
            outline = [(a-corner,c), (-a+corner,c), (-a,c-corner), (-a,-c+corner),
                       (-a+corner,-c), (a-corner,-c), (a,-c+corner), (a,c-corner)]
            vertices.extend((px,py,height) for px,py in outline)
        faces = [tuple(reversed(range(8))), tuple(range(24,32))]
        for row in range(3):
            for n in range(8):
                a, c = row*8+n, row*8+(n+1)%8
                faces.append((a, c, c+8, a+8))
        uvs = []
        for face in faces:
            n = (Vector(vertices[face[1]])-Vector(vertices[face[0]])).cross(Vector(vertices[face[2]])-Vector(vertices[face[0]]))
            axis = max(range(3), key=lambda index: abs(n[index]))
            a, c = [(1,2),(0,2),(0,1)][axis]
            uvs.append([((vertices[i][a] / size[a] + .5), (vertices[i][c] / size[c] + .5)) for i in face])
        transform = Euler(rotation).to_matrix()
        offset = Vector(center)
        self.add(mat, [tuple(transform @ Vector(v) + offset) for v in vertices], faces, uv=uvs)

    def rod(self, mat, points, radii, sides=8, oval=1.0):
        vertices, faces = [], []
        vectors = [Vector(p) for p in points]
        for i, point in enumerate(vectors):
            aim = vectors[min(i+1,len(vectors)-1)] - vectors[max(0,i-1)]
            aim.normalize()
            cross = aim.cross(Vector((0,1,0)))
            if cross.length < .001:
                cross = aim.cross(Vector((1,0,0)))
            cross.normalize()
            span = aim.cross(cross).normalized()
            for k in range(sides):
                angle = math.tau*k/sides
                radius = radii[i]
                vertices.append(tuple(point + cross*(radius * math.cos(angle)) + span*(radius * math.sin(angle) * oval)))
        faces.append(tuple(reversed(range(sides))))
        uv = [[(0.,0.)] * sides]
        for row in range(len(points)-1):
            for k in range(sides):
                a,b = row*sides+k, row*sides+(k+1)%sides
                faces.append((a,b,b+sides,a+sides))
                u= row/(len(points)-1)
                v= (row+1)/(len(points)-1)
                uv.append([(u,k/sides),(u,(k+1)/sides),(v,(k+1)/sides),(v,k/sides)])
        faces.append(tuple(range(len(vertices)-sides,len(vertices))))
        uv.append([(1.,1.)]*sides)
        self.add(mat,vertices,faces,True,uv)

    def panel(self, mat, outline, near, far):
        near, far = sorted((near, far))
        pairs = zip(outline, outline[1:] + outline[:1])
        if sum(x * z2 - z * x2 for (x, z), (x2, z2) in pairs) < 0:
            outline = list(reversed(outline))
        vertices = [(x, y, z) for y in (near,far) for x,z in outline]
        n = len(outline)
        faces = [tuple(range(n)),tuple(reversed(range(n,2*n)))]
        faces.extend((i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n))
        uv = [[((vertices[k][0]+1.8)/3.6,vertices[k][2]/1.4) for k in face] for face in faces]
        self.add(mat,vertices,faces,uv=uv)

    def finish(self):
        for mat,(vertices,faces,smooth,uv) in self.layers.items():
            data = bpy.data.meshes.new(mat.name)
            data.from_pydata(vertices, [], faces)
            layer = data.uv_layers.new(name="UVMap")
            for face, custom, shade in zip(data.polygons,uv,smooth):
                face.use_smooth = shade
                for i, loop in enumerate(face.loop_indices):
                    layer.data[loop].uv = custom[i] if custom else (.45,.5)
            data.materials.append(mat)
            data.update()
            obj=bpy.data.objects.new(mat.name,data)
            bpy.context.collection.objects.link(obj)
            obj.parent=self.root


def snowy_roof(model, snow_mat):
    for side in [-1,1]:
        points, faces, uvs = [], [], []
        rows, cols = 20, 10
        def corner(i, j, under=False):
            across, along = j/cols, i/rows
            y = -2.25 + along * 4.30
            tip = .105*math.sin(i*.93+side) + .056*math.cos(i*1.84)
            x = side*(.03+across*(2.95+tip))
            y += (.075*math.sin(j*.67+i*1.3)) * max(0,1-min(i,rows-i)/4)
            height = 4.64 - abs(x)*.496
            depth = (.062 + .054*math.sin(i*.61 + j*.53)**2 + .065*math.exp(-((i-4-j*.27)/3.4)**2))
            height += depth*(.62 if across>.8 else 1.)
            if under: height -= .105+abs(math.cos(i*.67))*.049
            return x,y,height
        for lower in (False,True):
            for i in range(rows+1):
                for j in range(cols+1):
                    points.append(corner(i,j,lower))
        crop=(rows+1)*(cols+1)
        def face(ids):
            ids=tuple(ids if side==1 else reversed(ids))
            faces.append(ids)
            uvs.append([(points[k][0]/3,points[k][1]/4+.5) for k in ids])
        for i in range(rows):
            for j in range(cols):
                a=i*(cols+1)+j
                face((a,a+1,a+cols+2,a+cols+1))
        edge=list(range(cols+1))+[(i+1)*(cols+1)-1 for i in range(1,rows+1)]
        edge+=list(range(crop-2,crop-cols-2,-1))+[i*(cols+1) for i in range(rows-1,0,-1)]
        for i,a in enumerate(edge):
            b=edge[(i+1)%len(edge)]
            face((a,a+crop,b+crop,b))
        model.add(snow_mat,points,faces,True,uvs)


def cabin(model, m):
    for row in range(2):
        for i in range(16):
            x=-2.74+i*.35+(row%2)*.13
            sizes=(.38+RAND.random()*.11,.33,.235+RAND.random()*.05)
            for y in [-1.92,1.78]:
                model.block(m["stone"][i%3],(x,y,.115+row*.205),sizes,.054,(0,RAND.uniform(-.11,.11),.018))
    for index in range(13):
        y_front=-1.79
        z=.51+index*.208
        cutouts=[(-1.55,.57),(1.55,.54)] if 4<=index<=8 else []
        if index<9: cutouts.append((-.02,.40))
        edges=[-2.68]
        for center,radius in sorted(cutouts):
            edges.extend([center-radius,center+radius])
        edges.append(2.72)
        for a,b in zip(edges[::2],edges[1::2]):
            model.block(m["logs"][index%4],((a+b)/2,y_front,z),(b-a+.06,.24,.21),.047,(0,RAND.uniform(-.006,.008),0))
        model.block(m["logs"][index%4],(0,1.70,z),(5.47,.26,.21),.045)
        for x in [-2.68,2.68]:
            model.block(m["logs"][(index+1)%4],(x,-.06,z),(.25,3.85+(index%2)*.15,.21),.046)
            for y in [-1.88,1.84]:
                model.rod(m["end"],[(x,y+.077,z),(x,y + (-.14 if y < 0 else .13),z+.01)],
                    [.102,.095],sides=10)
    # Planked upper gables, ridge support and exposed rafter ends.
    for i in range(28):
        x=(i-13.5)*.202
        h=4.55-abs(x)*.49-3.04
        if h>.05:
            for wall_y in [-1.795,1.72]:
                model.block(m["logs"][i%4],(x,wall_y,3.04+h*.5),(.20,.16,h),.022,(0,.014*math.sin(i),0))
    roll=.46
    for sign in [-1,1]:
        model.block(m["roof"],(sign*1.44,-.057,3.83),(3.21,4.17,.129),.035,(0,sign*roll,0))
        for end in [-2.07,1.96]:
            model.rod(m["frame"],[(sign*.02,end,4.63),(sign*1.4,end,3.92),(sign*2.98,end,3.13)],[.096,.101,.091],sides=6)
        for i in range(9):
            y=-1.97+i*.47
            model.block(m["frame"],(sign*2.73,y,3.13),(.57,.094,.144),.022,(0,sign*roll,0))
    snowy_roof(model,m["snow"])
    for zh in [.105,.287]:
        y=-2.38+(zh-.10)*1.31
        model.block(m["stone"][1],(-.03,y,zh),(1.55-(zh-.1)*.9,.72,.165),.074)
        model.block(m["snow"],(-.12,y-.17,zh+.079),(.69,.25,.032),.014)
    model.block(m["frame"],(-.02,-1.857,1.37),(1.04,.23,2.02),.043)
    model.block(m["dark"],(-.02,-1.984,1.34),(.887,.026,1.825),.011)
    for i in range(6):
        model.block(m["logs"][(i+1)%4],(-.393+i*.148,-2.005,1.34),(.144,.061,1.795),.012)
    for h in [.78,1.85]:
        model.block(m["frame"],(-.022,-2.045,h),(.87,.044,.09),.012)
    model.rod(m["brass"],[(.227,-2.037,1.25),(.248,-2.097,1.25),(.241,-2.143,1.25),(.085,-2.153,1.25)],[.032,.029,.028,.022])
    for x in [-1.55,1.55]:
        for y, inside in [(-1.86,1), (1.79,-1)]:
            z=1.79
            model.block(m["dark"],(x,y,z),(1.18,.16,1.09),.024)
            for dx in [-.237,.237]:
                for dz in [-.194,.194]:
                    key="windowHi" if dx*dz*inside>0 else "window"
                    model.block(m[key],(x+dx,y-inside*.087,z+dz),(.445,.033,.355),.005)
            for dx in [-.48,0,.48]:
                model.block(m["frame"],(x+dx,y-inside*.118,z),(.047,.069,.86),.009)
            for dz in [-.434,0,.434]:
                model.block(m["frame"],(x,y-inside*.123,z+dz),(1.03,.065,.044),.007)
            model.block(m["frame"],(x,y-inside*.14,z-.49),(1.33,.30,.075),.016)
            model.block(m["snow"],(x-.13,y-inside*.18,z-.453),(.64,.14,.021),.009)
        for side in [-1,1]:
            for v in range(3):
                model.block(m["shutter"],(x+side*(.62+v*.121),-1.986,1.78),(.119,.112,.87),.021,(0,0,side*.062))
            for hz in [1.47,2.055]:
                model.block(m["dark"],(x+side*.733,-2.052,hz),(.33,.028,.061),.008)
    for row in range(7):
        z=3.96+row*.155
        for x in [1.23,1.56]:
            model.block(m["stone"][int(RAND.random()*3)],(x+(row%2)*.036,.31,z),(.323,.66,.15),.026)
    model.block(m["stone"][0],(1.41,.31,5.07),(.77,.78,.19),.067)
    model.block(m["snow"],(1.44,.28,5.144),(.79,.78,.056),.024)
    model.block(m["dark"],(1.41,.31,5.18),(.325,.321,.035),.012)


def sleigh(model, m):
    hull=[(-1.58,.32),(-1.66,.63),(-1.73,1.13),(-1.61,1.18),(-1.42,.97),(-1.19,.76),
          (-.87,.64),(-.49,.61),(.38,.62),(.79,.71),(1.11,.91),(1.36,1.11),(1.57,1.16),(1.62,1.04),
          (1.52,.80),(1.31,.51),(1.14,.34),(.68,.247),(-.57,.226),(-1.22,.251)]
    for side in [-1,1]:
        y=.57*side
        model.panel(m["oxblood"],hull,y-.042,y+.042)
        inset=[(x*.91,.60+(z-.60)*.77) for x,z in hull]
        model.panel(m["lacquer"],inset,y+side*.040,y+side*.052)
        model.rod(m["brass"],[(x,y+side*.067,z) for x,z in hull+[hull[0]]],[.016]*(len(hull)+1),6)
        runner=[(-1.91,.47),(-2.04,.35),(-2.00,.208),(-1.80,.102),(-1.56,.056),(-.98,.036),
                (.50,.030),(1.43,.061),(1.68,.144),(1.76,.261)]
        model.rod(m["runner"],[(x,y+side*.08,z) for x,z in runner],
                  [.024,.047,.057,.059,.063,.067,.067,.065,.054,.036],8,.70)
        for x in [-1.18,.83]:
            model.rod(m["runner"],[(x,y+side*.08,.087),(x+.17,y+side*.08,.18),(x+.23,y,.34)],
                      [.051,.041,.035],7)
            model.block(m["brass"],(x+.22,y+side*.054,.362),(.24,.030,.108),.015)
            for dx in [-.071,.075]:
                model.rod(m["steel"],[(x+.22+dx,y+side*.063,.369),(x+.22+dx,y+side*.085,.369)],[.018,.013],7)
    for i in range(5):
        model.block(m["logs"][i%4],(.02,(i-2)*.204,.316),(2.52,.193,.088),.016)
    model.block(m["frame"],(-1.23,0,.681),(.19,1.15,.71),.071,(0,-.18,0))
    model.block(m["oxblood"],(-1.13,0,.702),(.15,1.08,.59),.063,(0,-.18,0))
    model.block(m["seat"],(-.94,0,.55),(.72,1.00,.17),.081)
    for i in range(7):
        y=(i-3)*.138
        model.rod(m["seam"],[(-1.21,y,.633),(-.91,y,.643),(-.64,y,.634)], [.008,.011,.008],5)
    for x,y,z,w,d,h,roll in [(.30,.22,.60,.51,.40,.45,.11),(.77,-.22,.62,.50,.53,.51,-.15),(1.11,.18,.56,.38,.39,.39,.18)]:
        shape= (w,d,h)
        model.block(m["giftRed"] if y>0 else m["shutter"],(x,y,z),shape,.032,(0,0,roll))
        for sx,sy,sz in [(w+.011,.048,h+.012),(.054,d+.011,h+.011)]:
            model.block(m["brass"],(x,y,z),(sx,sy,sz),.008,(0,0,roll))
    # Wool blanket folded over the backrest with red stitching under the lifted ends.
    for i in range(13):
        y=(i-6)*.063
        z=.87-.071*math.cos(i*.51)
        model.rod(m["blanket"],[(-1.36,y,z-.28),(-1.37,y,z),(-1.21,y,z+.118),(-1.07,y,z+.022)],
                  [.024,.025,.037,.028],7,.85)
        if i%3==0:
            model.rod(m["seam"],[(-1.385,y,z-.298),(-1.390,y,z-.259)],[.011,.009],5)
    for x,y in [(1.46,-.48),(1.46,.42),(-1.20,.51)]:
        model.block(m["snow"],(x,y,.98 if x>0 else 1.054),(.21,.071,.051),.022)


def restore_texture_tints():
    """Keep Blender's texture-multiply tint on the glTF material."""
    glb = OUTPUT.read_bytes()
    json_length = struct.unpack_from("<I", glb, 12)[0]
    doc = json.loads(glb[20:20+json_length])
    for material in doc["materials"]:
        source = bpy.data.materials.get(material["name"])
        if source and "gltf_base_color" in source:
            material["pbrMetallicRoughness"]["baseColorFactor"] = list(source["gltf_base_color"])
    data = json.dumps(doc, separators=(",", ":")).encode("utf8")
    data += b" " * (-len(data) % 4)
    tail = glb[20+json_length:]
    header = struct.pack("<4sII", b"glTF", 2, 20+len(data)+len(tail))
    OUTPUT.write_bytes(header + struct.pack("<I4s", len(data), b"JSON") + data + tail)


def main():
    bpy.ops.object.select_all(action="DESELECT")
    wood, ice = atlas("Weathered wood grain"), atlas("Powder snow", True)
    m={}
    m["logs"]=[surface(f"Split timber {i}", color,.91,image=wood) for i,color in enumerate([
        (.37,.224,.158), (.34,.191,.138), (.42,.27,.18), (.29,.167,.117)])]
    m["stone"]=[surface(f"Masonry {i}", col,.94) for i,col in enumerate([
        (.187,.194,.213),(.245,.238,.239),(.146,.161,.185)])]
    for key, color, rough, metal, texture, glow in [
        ("end",(.313,.207,.146),.90,0,wood,0), ("frame",(.188,.114,.077),.84,0,wood,0),
        ("roof",(.105,.090,.077),.90,0,wood,0), ("dark",(.072,.063,.059),.79,0,None,0),
        ("snow",(.61,.69,.79),.93,0,ice,0), ("window",(.95,.31,.063),.45,0,None,2.5),
        ("windowHi",(.96,.46,.14),.42,0,None,2.9), ("brass",(.54,.337,.123),.44,.65,None,0),
        ("runner",(.095,.111,.131),.47,.78,None,0), ("steel",(.244,.260,.266),.52,.64,None,0),
        ("shutter",(.112,.221,.179),.76,0,wood,0), ("giftRed",(.378,.056,.077),.67,0,None,0),
        ("oxblood",(.277,.050,.061),.46,.02,wood,0), ("lacquer",(.43,.078,.084),.36,.04,wood,0),
        ("seat",(.10,.046,.047),.85,0,None,0), ("blanket",(.61,.51,.386),.98,0,ice,0),
        ("seam",(.44,.13,.126),.89,0,None,0),
    ]:
        m[key]=surface(key,color,rough,metal,texture,glow)
    lodge,carriage=Model("ChristmasLodge"),Model("SantaSleigh")
    cabin(lodge,m);sleigh(carriage,m)
    for model in [lodge,carriage]:
        model.finish();model.root.select_set(True)
        for child in model.root.children: child.select_set(True)
    OUTPUT.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=str(OUTPUT),export_format="GLB",use_selection=True,export_yup=True,
                             export_animations=False,export_cameras=False,export_lights=False)
    restore_texture_tints()
    for model in [lodge,carriage]:
        vertices=sum(len(child.data.vertices) for child in model.root.children)
        print(f"{model.root.name}: {vertices} vertices, {len(model.root.children)} material batches")
    print(f"{OUTPUT.name}: {OUTPUT.stat().st_size:,} bytes")


if __name__ == "__main__":
    main()
