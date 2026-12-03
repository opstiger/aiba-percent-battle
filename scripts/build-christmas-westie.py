"""Build the original Westie GLB in Blender. Run headless with --python."""
from math import cos, exp, pi, sin, sqrt, tau
from pathlib import Path
from random import Random
from tempfile import TemporaryDirectory
import struct
import zlib

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = Path(__file__).resolve().parents[1] / "assets/christmas/westie-groomed.glb"
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = Random(92274)


def material(name, color, roughness):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Roughness"].default_value = roughness
    return mat


coat = material("Warm white undercoat", (.60, .565, .505), .85)
strand = material("Layered white coat", (.87, .84, .78), .71)
colors = strand.node_tree.nodes.new("ShaderNodeVertexColor")
colors.layer_name = "Coat tones"
strand.node_tree.links.new(colors.outputs["Color"], strand.node_tree.nodes.get("Principled BSDF").inputs["Base Color"])
tongue = material("Tongue and lip color", (.41, .139, .126), .78)
ear_inner = material("Inner ear suede", (.265, .137, .112), .88)
nose = material("Charcoal nose", (.025, .022, .021), .36)
mouth = material("Lip and lids", (.043, .031, .027), .68)
eye = material("Deep brown eye", (.019, .013, .009), .17)
iris = material("Brown iris fibers", (.37, .16, .062), .27)
iris_color = iris.node_tree.nodes.new("ShaderNodeVertexColor")
iris_color.layer_name = "Iris tones"
iris.node_tree.links.new(iris_color.outputs["Color"], iris.node_tree.nodes.get("Principled BSDF").inputs["Base Color"])
nostril = material("Nostril interior", (.008, .006, .006), .84)
claw = material("Dark claws", (.052, .041, .034), .65)
glint = material("Eye catchlight", (.91,.90,.88), .35)
scarf = material("Knitted holly red", (.39, .016, .029), .86)
thread = material("Wool edge", (.36, .013, .022), .85)


def joint(name, point=(0, 0, 0), parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    obj.location = point
    return obj


def mesh(name, parent, points, faces, mats, smooth=True):
    data = bpy.data.meshes.new(name)
    data.from_pydata(points, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    for mat in mats:
        data.materials.append(mat)
    for face in data.polygons:
        face.use_smooth = smooth
    return obj


def ellipsoid(name, parent, point, scale, mat=coat, rotation=(0, 0, 0), detail=16):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=detail, ring_count=detail // 2)
    obj = bpy.context.object
    obj.name = name
    obj.parent = parent
    obj.location, obj.scale, obj.rotation_euler = point, scale, rotation
    obj.data.materials.append(mat)
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def select(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def fuse(name, objects, voxel):
    select(objects)
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    remesh = obj.modifiers.new("Continuous silhouette", "REMESH")
    remesh.mode, remesh.voxel_size, remesh.use_smooth_shade = "VOXEL", voxel, True
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    polish = obj.modifiers.new("Soften joined contours", "SMOOTH")
    polish.factor, polish.iterations = .52, 3
    bpy.ops.object.modifier_apply(modifier=polish.name)
    reduce = obj.modifiers.new("Browser mesh", "DECIMATE")
    reduce.ratio = .44
    bpy.ops.object.modifier_apply(modifier=reduce.name)
    return obj


def tube(name, parent, path, rings, mat, sides=8, uv_scale=None):
    points, faces = [], []
    path = [Vector(p) for p in path]
    for i, (point, radius) in enumerate(zip(path, rings)):
        direction = (path[min(len(path)-1, i+1)] - path[max(0, i-1)]).normalized()
        across = direction.cross(Vector((0, 1, 0)))
        if across.length < .03:
            across = direction.cross(Vector((1, 0, 0)))
        across.normalize()
        along = direction.cross(across)
        for j in range(sides):
            a = tau * j / sides
            points.append(point + radius*(across*cos(a) + along*sin(a)))
            if i:
                j1 = (j+1) % sides
                faces.append(((i-1)*sides+j, (i-1)*sides+j1, i*sides+j1, i*sides+j))
    faces.extend([tuple(range(sides-1, -1, -1)), tuple(range(len(points)-sides, len(points)))])
    return mesh(name, parent, points, faces, [mat])


def paint(obj, name, colors):
    attr=obj.data.color_attributes.new(name=name,type="FLOAT_COLOR",domain="POINT")
    for color, item in zip(colors, attr.data):
        item.color=color


def surface(obj):
    return BVHTree.FromPolygons([obj.matrix_basis @ v.co for v in obj.data.vertices],
                               [tuple(f.vertices) for f in obj.data.polygons])


def region_flow(mode, p, n):
    x, y, z=p
    side=1 if x>=0 else -1
    if mode=="face":
        if y<-.052 and z<.038:
            return Vector((side*(.48+2*abs(x)),-.10,-.86))
        if y<-.042 and z>.068:
            return Vector((side*(.47+2*abs(x)),-.32,-.41+z*2.0))
        if abs(x)>.039:
            return Vector((side*.53,.26,-.79))
        return Vector((side*.63,-.48,-.29))
    if mode=="body":
        return Vector((side*.24,.65,-.31 if z>.213 else -.86))
    if mode=="tail":
        return Vector((side*.12,.43,.91))
    return Vector((side*.16,-.29 if mode=="paw" else .21,-.94))


def eye_clearance(p):
    if p.y>-.055:
        return 4
    return sqrt(((abs(p.x)-.042)/.016)**2+((p.z-.051)/.0132)**2)


def nose_clearance(p):
    if p.y>-.088:
        return 4
    return sqrt((p.x/.0235)**2+((p.z-.019)/.0168)**2)


def groom(name, parent, samples, mode):
    """Layer broad, curved locks on the actual sculpt, with a dark seam and lit center."""
    vertices, faces, tones, flex, hair_uv=[],[],[],[],[]
    for obj, center, count, length, accept in samples:
        tree=surface(obj)
        anchor=Vector(center)
        for i in range(count):
            up=1-2*(i+.5)/count
            a=i*2.399963+rng.uniform(-.50,.50)
            horizontal=sqrt(max(0,1-up*up))
            ray=Vector((horizontal*cos(a),horizontal*sin(a),up))
            root, n, _, _=tree.ray_cast(anchor+ray*.42,-ray,.45)
            if root is None or not accept(root,n):
                continue
            if mode=="face":
                if eye_clearance(root)<1.13 or nose_clearance(root)<1.16:
                    continue
            flow=region_flow(mode,root,n)
            tangent=(flow-n*flow.dot(n)).normalized()
            if tangent.length<.3:
                continue
            side=n.cross(tangent).normalized()
            extent=length*rng.uniform(.71,1.26)
            if mode=="body":
                extent*=.70 if root.z>.23 else 1.25 if root.z<.161 else 1.
            if mode=="face" and root.y<-.062:
                extent*=.87 if root.z>.035 else 1.11
            width=extent*rng.uniform(.135,.226)
            height=extent*rng.uniform(.12,.21)
            turn=rng.uniform(-.21,.29)*extent
            hue=rng.uniform(.89,1.02)
            flip=rng.uniform(0,tau)
            count_across=4
            for row,t in enumerate((0,.22,.54,.81,1)):
                diameter=(.60,1,.88,.50,.028)[row]
                # Follow the surface curvature. The end hangs free so it can flex in the wind.
                guess=root+tangent*extent*t+side*turn*sin(t*pi*.82)
                local, new_n, _, _=tree.find_nearest(guess)
                outward=n.lerp(new_n,.68*t).normalized() if local is not None else n
                if local is not None:
                    guess=local.lerp(guess,.21+.48*t)
                guess+=outward*(height*sin(t*pi*.83)-.0017*(1-t))
                axis=outward.cross(tangent).normalized()
                for col,u in enumerate((-1,-.38,.34,1)):
                    rise=height*(.47*(1-u*u)+.11*cos(u*9+flip))*(.40+.60*diameter)
                    point=guess+axis*(width*diameter*u)+outward*rise
                    movement=t**1.85
                    if mode=="face":
                        iris_gap=eye_clearance(point)
                        nose_gap=nose_clearance(point)
                        if iris_gap<1.24:
                            keep=min(1,(1.24-iris_gap)/.22)
                            point.y=max(point.y,point.y*(1-keep)-.064*keep)
                            movement*=1-keep
                        if nose_gap<1.29:
                            keep=min(1,(1.29-nose_gap)/.21)
                            point.y=max(point.y,point.y*(1-keep)-.094*keep)
                            movement*=1-keep
                    vertices.append(point)
                    hair_uv.append((.5+.5*u,t))
                    color=hue*(.60+.38*sin(.32+t*1.35)+.14*(1-u*u)-.035*cos(u*12+flip))
                    tones.append((color*.90,color*.864,color*.792,1))
                    flex.append((movement,extent,axis,outward,tangent))
                    if row and col:
                        q=len(vertices)-1
                        faces.append((q-1-count_across,q-1,q,q-count_across))
    dogcoat=mesh(name,parent,vertices,faces,[strand])
    paint(dogcoat,"Coat tones",tones)
    uv=dogcoat.data.uv_layers.new()
    for loop in dogcoat.data.loops:
        uv.data[loop.index].uv=hair_uv[loop.vertex_index]
    dogcoat.shape_key_add(name="Basis")
    breeze=dogcoat.shape_key_add(name="Breeze")
    stride=dogcoat.shape_key_add(name="Stride")
    for i,(t,L,axis,n,tangent) in enumerate(flex):
        breeze.data[i].co+=(tangent*.21+axis*.45-n*.16)*t*L
        stride.data[i].co+=(n*.32-axis*.15-tangent*.25)*t*L


def packed_png(name, lookup, noncolor=False, size=128):
    data=bytearray()
    for y in range(size):
        data.append(0)
        for x in range(size):
            data.extend(lookup(x/size,y/size))
    def chunk(tag,payload):
        return struct.pack(">I",len(payload))+tag+payload+struct.pack(">I",zlib.crc32(tag+payload)&0xffffffff)
    raw=bytes.fromhex("89504e470d0a1a0a")+chunk(b"IHDR",struct.pack(">IIBBBBB",size,size,8,2,0,0,0))
    raw+=chunk(b"IDAT",zlib.compress(data))+chunk(b"IEND",b"")
    with TemporaryDirectory(prefix="westie-texture-") as directory:
        path=Path(directory)/f"{name}.png"
        path.write_bytes(raw)
        img=bpy.data.images.load(str(path))
        if noncolor:
            img.colorspace_settings.name="Non-Color"
        img.pack()
    return img

def fiber_map(mat):
    def height(u,v):
        lock=u+.032*sin(v*tau*.77)+.012*sin(v*tau*1.57)
        return (.56*sin(lock*tau*13)+.27*sin(lock*tau*21+.31*v)+.14*cos(lock*tau*34+.7*v))
    def pixel(u,v):
        w=1/256
        slope=(height(u-w,v)-height(u+w,v))*.73
        slide=(height(u,v-w)-height(u,v+w))*.73
        n=Vector((slope,slide,1)).normalized()
        return tuple(round(255*(.5+.5*x)) for x in n)
    shader=mat.node_tree.nodes.get("Principled BSDF")
    tex=mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image=packed_png("Fine directional coat fibers",pixel,True,256)
    normals=mat.node_tree.nodes.new("ShaderNodeNormalMap")
    normals.inputs["Strength"].default_value=.81
    mat.node_tree.links.new(tex.outputs["Color"],normals.inputs["Color"])
    mat.node_tree.links.new(normals.outputs["Normal"],shader.inputs["Normal"])

    # Export the strand tone texture together with the per-vertex color multiplier.
    def color(u,v):
        h=height(u,v)
        tone=round(248-21*(.5-.5*h)**2)
        return tone,tone,round(tone*.997)
    rgb=mat.node_tree.nodes.new("ShaderNodeTexImage")
    rgb.image=packed_png("Fine directional coat shading",color,False,256)
    mixer=mat.node_tree.nodes.new("ShaderNodeMixRGB")
    mixer.blend_type="MULTIPLY";mixer.inputs[0].default_value=1
    mat.node_tree.links.new(rgb.outputs["Color"],mixer.inputs[1])
    mat.node_tree.links.new(colors.outputs["Color"],mixer.inputs[2])
    mat.node_tree.links.new(mixer.outputs["Color"],shader.inputs["Base Color"])


def knit_maps(mat):
    """Pack a repeatable knit albedo and tangent normal into the exported model."""
    def height(u,v):
        thread_height=0
        for side in (-1,1):
            center=.50+side*(.07+.24*(.5+.5*sin(tau*(v+.28))))
            distance=abs((u-center+.5)%1-.5)
            rib=exp(-distance**2/.009)
            thread_height+=rib*(.86+.14*cos(tau*(u*9+v*3)*side))
        return min(1,thread_height*.78)

    def rgb(u,v):
        h=height(u,v)
        return (int(121+43*h),int(16+13*h),int(23+16*h))
    def normal(u,v):
        w=1/128
        n=Vector(((height(u-w,v)-height(u+w,v))*2.8,(height(u,v-w)-height(u,v+w))*2.8,1)).normalized()
        return tuple(round(255*(.5+.5*x)) for x in n)

    shader=mat.node_tree.nodes.get("Principled BSDF")
    tex=mat.node_tree.nodes.new("ShaderNodeTexImage");tex.image=packed_png("Red knit yarn",rgb)
    bump=mat.node_tree.nodes.new("ShaderNodeTexImage");bump.image=packed_png("Red knit relief",normal,True)
    normals=mat.node_tree.nodes.new("ShaderNodeNormalMap")
    normals.inputs["Strength"].default_value=.78
    for source,target in [(tex.outputs["Color"],shader.inputs["Base Color"]),
                          (bump.outputs["Color"],normals.inputs["Color"]),
                          (normals.outputs["Normal"],shader.inputs["Normal"])]:
        mat.node_tree.links.new(source,target)


fiber_map(strand)
root = joint("Westie")
body = joint("WestieBody", parent=root)
# Blender -Y exports to Three.js +Z. Preserve the established joint and paw coordinates.
torso=fuse("Deep chest and short back", [
    ellipsoid("Rib cage",body,(0,-.037,.182),(.092,.115,.090)),
    ellipsoid("Haunches",body,(0,.066,.178),(.082,.079,.084)),
    ellipsoid("Breast",body,(0,-.099,.167),(.080,.076,.087)),
    ellipsoid("Neck",body,(0,-.106,.243),(.064,.066,.075),rotation=(.33,0,0)),
],.0053)
anywhere=lambda p,n:True
groom("Coat across shoulders, back and skirt",body,[
    (torso,(0,-.004,.179),410,.044,anywhere),
    (torso,(0,-.088,.173),125,.041,lambda p,n:p.y<-.085 and p.z<.234),
], "body")

head=joint("WestieHead",(0,-.125,.274),body)
mask=fuse("Round skull, cheek pads and short jaw",[
    ellipsoid("Skull",head,(0,-.012,.041),(.077,.063,.073)),
    ellipsoid("Brow ridge",head,(0,-.037,.066),(.067,.041,.053)),
    ellipsoid("Left cheek",head,(-.039,-.034,.025),(.049,.046,.057)),
    ellipsoid("Right cheek",head,(.039,-.034,.025),(.049,.046,.057)),
    ellipsoid("Left whisker pad",head,(-.024,-.071,.010),(.039,.041,.038)),
    ellipsoid("Right whisker pad",head,(.024,-.071,.010),(.039,.041,.038)),
    ellipsoid("Chin",head,(0,-.069,-.013),(.046,.036,.026)),
],.0043)
groom("Rounded head furnishings and whisker coat",head,[
    (mask,(0,-.020,.043),460,.038,anywhere),
    (mask,(0,-.065,.019),250,.029,lambda p,n:p.y<-.061),
    (mask,(0,-.037,.058),105,.037,lambda p,n:p.y<-.049 and p.z>.052),
],"face")


def build_eye(parent, side):
    label="L" if side<0 else "R"
    eye_joint=joint("Eye"+label,(side*.042,-.070,.051),parent)
    eye_joint.rotation_euler.z=side*.15
    eye_joint.scale.z=.85
    ellipsoid("Recessed lid "+label,eye_joint,(0,.001,0),(.0152,.0082,.0116),mouth)
    ellipsoid("Eye surface "+label,eye_joint,(0,-.0038,.0003),(.0132,.0074,.0098),eye)
    points,faces,colors=[],[],[]
    steps=22
    for j,radius in enumerate((.0008,.0041,.0054,.0075,.0089)):
        for i in range(steps):
            a=i*tau/steps
            x=cos(a)*radius
            z=sin(a)*radius*.90
            y=-.0040-.0075*sqrt(max(.10,1-(x/.0145)**2-(z/.0118)**2))
            points.append((x,y-.00031,z+.0003))
            light=(.0,.025,.47,.31,.065)[j]*(.71+.29*sin(a*18+side*.9)**2)
            colors.append((.013+light*.255,.008+light*.108,.005+light*.040,1))
            if j:
                b=(j-1)*steps; k=(i+1)%steps
                faces.append((b+i,b+steps+i,b+steps+k,b+k))
    painted=mesh("Brown iris "+label,eye_joint,points,faces,[iris])
    paint(painted,"Iris tones",colors)
    # The lid follows the ellipse and gives the retraced socket a distinct upper edge.
    tube("Upper lid "+label,eye_joint,[(-.014,.0005,.002),(-.009,-.0065,.0088),
         (-.002,-.0085,.0103),(.006,-.0071,.0096),(.012,-.0025,.0057)],
         [.00055,.00105,.00120,.00105,.00062],mouth,6)
    ellipsoid("Subtle eye highlight "+label,eye_joint,(-.0024,-.0114,.0035),(.0012,.0006,.0014),glint,detail=8)


for side in (-1,1):
    label="L" if side<0 else "R"
    ear=joint("Ear"+label,(side*.051,.000,.084),head)
    pts=[(side*x,y,z) for x,y,z in [
        (-.026,-.025,-.006),(.026,-.020,-.004),(.019,-.010,.032),
        (.014,.000,.052),(.003,-.002,.049),(-.013,-.018,.026),
        (.004,.013,.017),(.003,-.026,.021)]]
    faces=[(0,1,7),(1,2,7),(2,3,7),(3,4,7),(4,5,7),(5,0,7),
           (1,0,6),(2,1,6),(3,2,6),(4,3,6),(5,4,6),(0,5,6)]
    if side<0:
        faces=[tuple(reversed(f)) for f in faces]
    shell=mesh("Tapered ear "+label,ear,pts,faces,[coat])
    bevel=shell.modifiers.new("Round ear rims","BEVEL")
    bevel.width,bevel.segments=.003,3
    inner=[(side*x,y,z) for x,y,z in [
        (-.011,-.026,.001),(.017,-.027,.006),(.012,-.008,.040),
        (.007,-.009,.038),(-.004,-.024,.015),(.006,-.031,.016)]]
    inner_faces=[(0,1,5),(1,2,5),(2,3,5),(3,4,5),(4,0,5)]
    mesh("Recessed ear lining "+label,ear,inner,[f[::side] for f in inner_faces],[ear_inner])
    groom("Short hairs around ear "+label,ear,[
        (shell,(side*.005,-.006,.014),57,.012,lambda p,n:n.y>-.60 or p.z<.009)
    ],"tail")
    build_eye(head,side)

button=ellipsoid("WestieNose",head,(0,-.108,.020),(.021,.013,.013),nose,detail=28)
for vert in button.data.vertices:
    x,y,z=vert.co
    vert.co.x*=.89+.18*z
    vert.co.z+=.06*abs(x)
# A recessed pair of nostrils and a tiny center seam break up the nose silhouette.
for side in (-1,1):
    ellipsoid("Nostril",head,(side*.0086,-.118,.017),(.0051,.0025,.0044),nostril,
              rotation=(.18,side*.25,side*.22),detail=14)
tube("Philtrum",head,[(0,-.117,.010),(0,-.113,.004),(0,-.112,-.004)],
     [.0010,.0010,.00045],mouth,6)
jaw=joint("WestieJaw",(0,-.046,-.008),head)
tube("Lower lip",jaw,[(-.026,-.048,.001),(-.015,-.060,-.002),(0,-.065,-.003),(.015,-.060,-.002),(.026,-.048,.001)],
     [.0008,.0013,.0016,.0013,.0008],mouth,7)
chin=ellipsoid("Soft chin",jaw,(0,-.030,-.010),(.039,.035,.017),coat)
groom("Beard fringe",jaw,[(chin,(0,-.030,-.010),99,.025,lambda p,n:p.z<.001)],"leg")
ellipsoid("Tongue",jaw,(0,-.045,-.001),(.014,.013,.0032),tongue,detail=12)

for label,x,y in [("FL",-.057,-.084),("FR",.057,-.084),("HL",-.058,.075),("HR",.058,.075)]:
    leg=joint("Leg"+label,(x,y,.173),body)
    knee=joint("Knee"+label,(0,0,-.083),leg)
    ankle=joint("Paw"+label,(0,0,-.076),knee)
    rear=label.startswith("H")
    top=ellipsoid("Haunch" if rear else "Shoulder",leg,(0,.004,-.020),
        ((.040,.051,.064) if rear else (.033,.040,.058)),rotation=(.14 if rear else -.10,0,0))
    shin=ellipsoid("Leg shaft",knee,(0,.001,-.029),(.022,.023,.053),detail=18)
    paw=fuse("Compact paw "+label,[
        ellipsoid("Paw pad",ankle,(0,-.007,-.002),(.024,.029,.014)),
        *[ellipsoid("Toe",ankle,(u,-.027,-.005),(.008,.015,.011),detail=12) for u in (-.016,-.005,.007,.017)]
    ],.0034)
    for i,u in enumerate((-.016,-.005,.007,.017)):
        ellipsoid("Claw",ankle,(u,-.039+abs(i-1.5)*.002,-.007),(.0025,.0045,.0030),claw,detail=8)
    groom("Groomed upper leg "+label,leg,[(top,(0,0,-.021),86,.029,lambda p,n:p.z<.008)],"leg")
    groom("Groomed lower leg "+label,knee,[(shin,(0,0,-.029),70,.026,lambda p,n:p.z<.006)],"leg")
    groom("Toe furnishings "+label,ankle,[(paw,(0,-.012,-.002),45,.018,lambda p,n:n.z>.02)],"paw")

tail=joint("WestieTail",(0,.121,.223),body)
tail_sculpt=tube("Carrot tail",tail,[(0,0,0),(.001,.011,.038),(.004,.023,.080),(.005,.030,.118),(.004,.027,.136)],
     [.027,.025,.019,.009,.0012],coat,12)
groom("Tail coat",tail,[(tail_sculpt,(0,.015,.059),115,.026,lambda p,n:p.z>.018)],"tail")

knit_maps(scarf)
def scarf_fold(name,z,radius,skew):
    points,faces=[],[]
    rings,sides=36,12
    for i in range(rings+1):
        a=tau*i/rings
        for j in range(sides+1):
            v=tau*j/sides
            expansion=radius*(.96+.08*sin(a*3+.27))
            points.append(((.064+expansion*cos(v))*cos(a),
                           -.111+(.063+expansion*cos(v))*sin(a),
                           z+skew*sin(a)+expansion*.91*sin(v)))
            if i and j:
                q=len(points)-1
                faces.append((q-sides-2,q-1,q,q-sides-1))
    roll=mesh(name,body,points,faces,[scarf])
    uv=roll.data.uv_layers.new()
    for loop in roll.data.loops:
        ring,side=divmod(loop.vertex_index,sides+1)
        uv.data[loop.index].uv=(ring/rings*18,side/sides*5)


scarf_fold("Lower scarf fold",.232,.014,.013)
scarf_fold("Upper scarf fold",.252,.013,.007)

flap=joint("WestieScarf",(.049,-.146,.238),body)
rows=(0,.16,.35,.57,.79,.95,1)
across=(-1,-.7,0,.7,1)
points=[]
for v in rows:
    for u in across:
        edge=u*.026*(1-.10*v)
        points.append((edge-v*.018,-.014-.016*sin(v*pi*.86)-.006*(1-u*u),-v*.128+.004*u*v*v))
faces=[(i,i+5,i+6,i+1) for i in range(len(points)-5) if i%5!=4]
weave=mesh("Hanging knitted scarf",flap,points,faces,[scarf])
uv=weave.data.uv_layers.new()
for loop in weave.data.loops:
    row,col=divmod(loop.vertex_index,5)
    uv.data[loop.index].uv=((across[col]+1)*4.5, rows[row]*12.0)
edge=[points[-5+col] for col in range(5)]
tube("Knitted scarf hem",flap,edge,[.0021]*5,thread,7)
scarf.use_backface_culling=False

bpy.ops.object.select_all(action="DESELECT")
if __name__ == "__main__":
    bpy.ops.export_scene.gltf(filepath=str(OUT),export_format="GLB",export_animations=False,
                              export_morph_normal=False,export_all_vertex_colors=True)
    print(OUT)
