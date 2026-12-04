"""Quadros de lado (4 fases) de uma corrida, para comparar com referencias.
blender -b [--factory-startup arquivo.blend] --python comparar_corridas.py -- <saida_prefixo> [fbx_para_importar] [acao]
Sem fbx: usa a action 'Correr' do arquivo aberto."""
import bpy, sys, os
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
saida = args[0]
fbx = args[1] if len(args) > 1 and args[1] != "-" else None
acao_nome = args[2] if len(args) > 2 else "Correr"
sc = bpy.context.scene
if fbx:
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.ops.import_scene.fbx(filepath=fbx)
arm = next(o for o in sc.objects if o.type == "ARMATURE")
if not fbx:
    arm.animation_data.action = bpy.data.actions[acao_nome]
act = arm.animation_data.action
f0, f1 = act.frame_range
print("ACAO", act.name, f0, f1)
# trava o deslocamento da raiz (mixamo anda para frente): mede o centro no primeiro quadro
sc.render.engine = 'BLENDER_WORKBENCH'
sc.render.resolution_x, sc.render.resolution_y = 360, 420
sc.display.shading.light = 'STUDIO'
sc.display.shading.show_object_outline = True
if sc.world is None:
    sc.world = bpy.data.worlds.new("W")
sc.world.color = (0.3, 0.33, 0.38)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
sc.collection.objects.link(cam)
sc.camera = cam
cam.data.type = 'ORTHO'
bb = [arm.matrix_world @ Vector(c) for c in arm.bound_box]
alt = max(1.0, max(p.z for p in bb) - min(p.z for p in bb))
for i in range(4):
    f = int(f0 + (f1 - f0) * i / 4)
    sc.frame_set(f)
    meshes = [o for o in sc.objects if o.type == "MESH" and o.visible_get()]
    pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box] or [arm.matrix_world.translation]
    cx = sum(p.x for p in pts) / len(pts); cy = sum(p.y for p in pts) / len(pts)
    zmin = min(p.z for p in pts); zmax = max(p.z for p in pts)
    h = zmax - zmin
    cam.data.ortho_scale = h * 1.25
    centro = Vector((cx, cy, zmin + h / 2))
    cam.location = centro + Vector((h * 4, 0, 0))     # de lado (eixo X)
    cam.rotation_euler = (centro - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = "%s_%d.png" % (saida, i)
    bpy.ops.render.render(write_still=True)
print("PRONTO")
