# Normaliza o modelo de referencia (aplica Mirror, escala para 1.70 m) e renderiza vistas + lista vertices.
import bpy, sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

OUT = r"D:\PersonagemBase\Blender\Previews"
os.makedirs(OUT, exist_ok=True)
o = bpy.data.objects['BASE_Low Poly Man']
bpy.context.view_layer.objects.active = o
o.select_set(True)
for m in list(o.modifiers):
    bpy.ops.object.modifier_apply(modifier=m.name)
me = o.data
zs = [v.co.z for v in me.vertices]
k = 1.70 / (max(zs) - min(zs))
zmin = min(zs)
for v in me.vertices:
    v.co = Vector((v.co.x * k, v.co.y * k, (v.co.z - zmin) * k))
print("ESCALA", k, "verts", len(me.vertices), "tris", sum(len(p.vertices) - 2 for p in me.polygons))
for v in sorted(me.vertices, key=lambda v: -v.co.z):
    if v.co.x >= -1e-4:
        print("V %4d  x=%.3f y=%.3f z=%.3f" % (v.index, v.co.x, v.co.y, v.co.z))

sc = bpy.context.scene
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x = sc.render.resolution_y = 900
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'SINGLE'
sc.display.shading.single_color = (0.8, 0.65, 0.55)
w = o.copy(); w.data = o.data; sc.collection.objects.link(w)
md = w.modifiers.new("W", 'WIREFRAME'); md.thickness = 0.003; md.use_replace = True
cam = bpy.data.objects.new("C", bpy.data.cameras.new("C")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 1.9
for name, loc, rot in (("ref_frente", (0, -6, 0.85), (90, 0, 0)), ("ref_lado", (6, 0, 0.85), (90, 0, 90)),
                       ("ref_costas", (0, 6, 0.85), (90, 0, 180))):
    cam.location = loc
    cam.rotation_euler = [math.radians(a) for a in rot]
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=r"D:\PersonagemBase\Referencia\LowPolyMan_normalizado.blend")
