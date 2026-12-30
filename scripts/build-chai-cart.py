"""Run with Blender --background --factory-startup --python scripts/build-chai-cart.py."""
from math import pi, sin, cos
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
source = ROOT / "art" / "ChaiCart.blend"
export = ROOT / "NH44" / "Assets" / "Resources" / "NH44" / "ChaiCart.fbx"
source.parent.mkdir(exist_ok=True)
export.parent.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
materials = {}
for name, rgb, metal, roughness in [
    ("Teal", "126460", .22, .35), ("Vermilion", "bc422c", .08, .48),
    ("Ivory", "ffdf9f", .0, .68), ("Brass", "d69740", .78, .27),
    ("Iron", "262127", .38, .48), ("Steel", "b7bdba", .86, .22),
    ("Wood", "79412a", .0, .62), ("Clay", "b66b43", .0, .67)
]:
    mat = bpy.data.materials.new(name)
    rgba = tuple((int(rgb[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
    mat.diffuse_color = rgba
    mat.metallic, mat.roughness = metal, roughness
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = roughness
    materials[name] = mat

vertices, faces, slots = [], [], []
def add(points, polygons, paint):
    offset = len(vertices)
    vertices.extend(points)
    for poly in polygons:
        faces.append(tuple(i+offset for i in poly))
        slots.append(list(materials).index(paint))

def panel(p, size, paint, tilt=0):
    x,y,z = p
    a,b,c = (v/2 for v in size)
    add([(x+i*a,y+j*b,z+k*c+j*b*tilt) for k in (-1,1)
         for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))],
        [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],paint)

def lathe(origin, sections, paint, n=20, axis=(0,0,1)):
    w = Vector(axis).normalized()
    u = w.orthogonal().normalized()
    v = w.cross(u)
    ring = [u*cos(i*2*pi/n)+v*sin(i*2*pi/n) for i in range(n)]
    points = [Vector(origin)+w*h+r*d for h,r in sections for d in ring]
    polygons = []
    for j in range(len(sections)-1):
        for i in range(n):
            a,b = j*n+i, j*n+(i+1)%n
            polygons.append((a,b,b+n,a+n))
    if sections[0] != sections[-1]:
        polygons += [tuple(reversed(range(n))),tuple(range(len(points)-n,len(points)))]
    add(points,polygons,paint)

def rod(p,q,r,paint,n=10):
    d = Vector(q)-Vector(p)
    lathe(p,[(0,r),(d.length,r)],paint,n,d)

# Sprung handcart, painted timber panels and bicycle wheels.
for x in (-.73,.73):
    rod((x,-.58,.35),(x,.58,.35),.026,"Iron")
    for y in (-.526,.526):
        lathe((x,y,.35),[(-.032,.309),(-.026,.344),(.026,.344),(.032,.309),(-.032,.309)],"Iron",32,(0,1,0))
        lathe((x,y,.35),[(-.018,.293),(-.018,.313),(.018,.313),(.018,.293),(-.018,.293)],"Steel",32,(0,1,0))
        for i in range(16):
            a = i*pi/8
            rod((x,y,.35),(x+.3*cos(a),y,.35+.3*sin(a)),.0055,"Steel",5)
        rod((x,y-.055,.35),(x,y+.055,.35),.05,"Brass",16)
    panel((x,0,.51),(.085,.79,.34),"Wood")
panel((0,0,.69),(2.19,.92,.52),"Teal")
for side in (-1,1):
    y = side*.472
    panel((0,y,.72),(1.45,.028,.37),"Brass")
    panel((0,side*.49,.72),(1.41,.02,.33),"Vermilion")
    for x in (-1.03,-.84,.84,1.03):
        panel((x,y,.7),(.037,.032,.46),"Ivory")
    for z in (.456,.928):
        panel((0,y,z),(2.23,.05,.04),"Brass")
    for x in (-1.02,1.02):
        rod((x,.39*side,.94),(x,.39*side,2.16),.026,"Brass")
        rod((x,.39*side,1.84),(.75*x,.39*side,2.15),.015,"Iron")
panel((0,0,.985),(2.32,1.04,.085),"Wood")
panel((0,0,1.04),(2.29,1,.032),"Steel")
for j in range(14):
    x = (j-6.5)*.18
    fabric = "Vermilion" if j%2 else "Ivory"
    for side in (-1,1):
        panel((x,side*.33,2.245),(.18,.66,.035),fabric,-.275*side)
        panel((x,side*.65,2.09),(.18,.035,.138),fabric)
        lathe((x,side*.65,2.02),[(-.016,.089),(.016,.089)],fabric,12,(0,1,0))
rod((-1.29,0,2.34),(1.29,0,2.34),.027,"Brass")

# Brass boiler, tap, kettle, condiment tins and terracotta kulhads.
lathe((.72,.04,1.056),[(0,.19),(.06,.2),(.09,.15),(.13,.193),(.46,.193),
    (.48,.21),(.5,.17),(.545,.08),(.56,.037)],"Brass",32)
rod((.72,.04,1.6),(.72,.04,1.66),.037,"Iron")
rod((.72,-.1,1.23),(.72,-.27,1.23),.024,"Steel")
rod((.72,-.27,1.24),(.72,-.27,1.17),.02,"Steel")
panel((.72,-.237,1.272),(.13,.026,.024),"Vermilion")
lathe((-.62,.01,1.056),[(0,.16),(.16,.175),(.24,.112),(.258,.13),(.284,.06)],"Steel",24)
rod((-.62,.01,1.34),(-.62,.01,1.38),.027,"Iron")
lathe((-.51,.01,1.16),[(0,.057),(.25,.027)],"Steel",14,(.86,0,.64))
for j in range(10):
    def handle(i):
        return (-.62+.165*cos(i*pi/10),.01,1.25+.225*sin(i*pi/10))
    rod(handle(j),handle(j+1),.018,"Iron")
for j in range(3):
    x = -.23+j*.22
    rod((x,.21,1.056),(x,.21,1.274),.084,"Steel",16)
    rod((x,.21,1.274),(x,.21,1.302),.089,"Teal",16)
for j in range(6):
    lathe((-.32+j*.132,-.342,1.056),[(0,.032),(.1,.055),(.113,.058),(.113,.05),(.018,.031)],"Clay",14)

mesh = bpy.data.meshes.new("ChaiCart")
mesh.from_pydata(vertices,[],faces)
mesh.update()
cart = bpy.data.objects.new("NH44 Chai Cart",mesh)
scene.collection.objects.link(cart)
for mat in materials.values():
    mesh.materials.append(mat)
for face,index in zip(mesh.polygons,slots):
    face.material_index = index

# Keep lettering editable in the source. FBX converts it to geometry.
for side in (-1,1):
    letters = bpy.data.curves.new("Hand lettering",type="FONT")
    letters.align_x = letters.align_y = "CENTER"
    letters.body = "NH44   CHAI"
    letters.size = .205
    letters.extrude = .003
    letters.resolution_u = 4
    letters.materials.append(materials["Ivory"])
    sign = bpy.data.objects.new("Chai sign",letters)
    scene.collection.objects.link(sign)
    sign.location = (0,side*.504,.728)
    sign.rotation_euler = (pi/2,0,pi if side>0 else 0)

bpy.context.view_layer.objects.active = cart
cart.select_set(True)
for area in bpy.context.screen.areas:
    if area.type == "VIEW_3D":
        area.spaces.active.shading.color_type = "MATERIAL"
        area.spaces.active.region_3d.view_distance = 4.8
        area.spaces.active.region_3d.view_location = (0,0,1.1)
assert bpy.ops.wm.save_as_mainfile(filepath=str(source),compress=True) == {"FINISHED"}
assert bpy.ops.export_scene.fbx(filepath=str(export),object_types={"MESH","OTHER"},
    apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",
    axis_up="Y",bake_anim=False,add_leaf_bones=False,use_triangles=True) == {"FINISHED"}
print("NH44 cart exported:", export, "source faces",len(mesh.polygons))

# Validate an actual FBX round trip instead of only checking that a file exists.
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(export))
objects = [o for o in bpy.context.scene.objects if o.type == "MESH"]
body = max(objects,key=lambda o:o.dimensions.x)
print("NH44 cart check:",len(objects),"meshes",len(body.data.materials),"materials",tuple(body.dimensions))
assert len(objects) == 3 and len(body.data.materials) == 8
assert 2.5 < body.dimensions.x < 2.65 and 2.3 < body.dimensions.z < 2.5
