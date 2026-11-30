"""Renderiza os icones do inventario (fundo transparente, 256 px) a partir dos FBX em Export/.
Saida: Export/Icones/<nome>.png
blender -b -P icones_inventario.py
"""
import bpy, os, math
from mathutils import Vector

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXP = os.path.join(RAIZ, "Export")
OUT = os.path.join(EXP, "Icones")
os.makedirs(OUT, exist_ok=True)

ITENS = [  # nome do icone, fbx, rotacao extra (graus) para mostrar de lado
    ("Rifle", "Rifle.blend"),
    ("Pistola", "Pistola.blend"),
    ("Espada", "Espada_Quebrada.blend"),
    ("KitMedico", "Caixa_Medica.blend"),
]


def limpar():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def render(nome, fbx):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(RAIZ, "Blender", fbx))
    cena = bpy.context.scene
    cena.frame_set(cena.frame_start)
    for o in list(cena.objects):
        if o.type in ("CAMERA", "LIGHT"):
            bpy.data.objects.remove(o)
    for o in cena.objects:
        if any(k in o.name for k in ("Clarao", "Cartucho", "Municao", "Capsula", "Chao", "Plano", "Fundo")):
            o.hide_render = True
    malhas = [o for o in cena.objects if o.type == "MESH" and o.visible_get() and not o.hide_render]
    for mt in bpy.data.materials:
        if mt.node_tree:
            for nd in mt.node_tree.nodes:
                if nd.type == "BSDF_PRINCIPLED":
                    nd.inputs["Base Color"].default_value = mt.diffuse_color
                    nd.inputs["Metallic"].default_value = min(nd.inputs["Metallic"].default_value, 0.3)
    print("MALHAS", nome, [o.name for o in malhas])
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in malhas for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centro = (mn + mx) / 2
    tam = mx - mn
    # olha pelo menor eixo (mostra o lado maior do objeto); caixa: diagonal 3/4
    eixos = sorted(range(3), key=lambda i: tam[i])
    if nome == "KitMedico":
        dirv = Vector((0.9, -1.0, 0.75)).normalized()
    else:
        dirv = Vector((0, 0, 0)); dirv[eixos[0]] = 1.0
        if eixos[0] == 2:
            dirv = Vector((0, 0, 1))
        dirv = (dirv + Vector((0, 0, 0.15)) if eixos[0] != 2 else dirv).normalized()
    cam_d = bpy.data.cameras.new("cam")
    cam_d.type = "ORTHO"
    cam = bpy.data.objects.new("cam", cam_d)
    cena.collection.objects.link(cam)
    cam.location = centro + dirv * (tam.length * 3)
    cam.rotation_euler = (centro - cam.location).to_track_quat("-Z", "Y" if eixos[0] == 2 else "Z").to_euler()
    # diagonal: o maior lado deitado na diagonal do quadrado
    if nome in ("Rifle", "Espada", "Pistola"):
        cam.rotation_euler.rotate_axis("Z", math.radians(35 if nome != "Pistola" else 90))
    cam_d.ortho_scale = max(tam) * (0.95 if nome in ("Rifle", "Espada") else 1.25)
    cena.camera = cam
    for ang, en in [((50, 0, 30), 3.5), ((-30, 0, 200), 1.5)]:
        ld = bpy.data.lights.new("sol", "SUN"); ld.energy = en
        lo = bpy.data.objects.new("sol", ld); lo.rotation_euler = [math.radians(a) for a in ang]
        cena.collection.objects.link(lo)
    w = bpy.data.worlds.new("w"); cena.world = w
    w.color = (0.5, 0.5, 0.52)
    cena.render.engine = "BLENDER_EEVEE"
    cena.render.film_transparent = True
    cena.render.resolution_x = cena.render.resolution_y = 256
    cena.render.image_settings.file_format = "PNG"
    cena.render.image_settings.color_mode = "RGBA"
    cena.view_settings.view_transform = "Standard"
    cena.render.filepath = os.path.join(OUT, nome + ".png")
    bpy.ops.render.render(write_still=True)
    print("ICONE", nome, tam)


for n, f in ITENS:
    render(n, f)
