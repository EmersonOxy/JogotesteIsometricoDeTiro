# -*- coding: utf-8 -*-
"""
Monte de moedas de ouro (low poly) para dropar dos inimigos.
  - uma pilhinha de 4 moedas meio tortas + moedas soltas em volta (algumas inclinadas, apoiadas nas outras)
  - moedas de 8 lados, com a borda um pouco mais escura e um "cunho" (relevo) no meio da face de cima
Origem: centro do monte, no chao (z = 0).

Uso:
  blender -b --factory-startup --python Scripts/modelar_moedas.py
"""
import bpy
import bmesh
import math
import os
import random
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Moedas.blend")
FBX = os.path.join(ROOT, "Export", "Moedas.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
NOME = "Moedas"

CORES = {
    "M_Ouro": ((0.95, 0.70, 0.18), 0.45, 0.30),
    "M_Ouro_Escuro": ((0.62, 0.42, 0.10), 0.45, 0.45),
}
MAT_IDX = {n: i for i, n in enumerate(CORES)}
RAIO, ESP, LADOS = 0.030, 0.0055, 8

random.seed(11)


def log(*a):
    print("[moedas]", *a, flush=True)


def moeda(vs, fs, ms, M):
    """Uma moeda: prisma de 8 lados + relevo central na face de cima. M = matriz de posicao/rotacao."""
    def v(p):
        vs.append(M @ Vector(p))
        return len(vs) - 1
    gir = random.uniform(0, math.pi)
    baixo = [v((RAIO * math.cos(gir + 2 * math.pi * j / LADOS), RAIO * math.sin(gir + 2 * math.pi * j / LADOS), 0.0))
             for j in range(LADOS)]
    cima = [v((RAIO * math.cos(gir + 2 * math.pi * j / LADOS), RAIO * math.sin(gir + 2 * math.pi * j / LADOS), ESP))
            for j in range(LADOS)]
    # relevo: anel interno um pouco mais alto (o "cunho" da moeda)
    r2 = RAIO * 0.55
    rel = [v((r2 * math.cos(gir + 2 * math.pi * j / LADOS + math.pi / LADOS),
              r2 * math.sin(gir + 2 * math.pi * j / LADOS + math.pi / LADOS), ESP + 0.0012)) for j in range(LADOS)]
    for j in range(LADOS):
        k = (j + 1) % LADOS
        fs.append((baixo[j], baixo[k], cima[k], cima[j]))
        ms.append(MAT_IDX["M_Ouro_Escuro"])
        fs.append((cima[j], cima[k], rel[j]))
        ms.append(MAT_IDX["M_Ouro"])
        fs.append((rel[j], cima[k], rel[k]))
        ms.append(MAT_IDX["M_Ouro"])
    fs.append(tuple(rel))
    ms.append(MAT_IDX["M_Ouro"])
    fs.append(tuple(reversed(baixo)))
    ms.append(MAT_IDX["M_Ouro_Escuro"])


def construir():
    vs, fs, ms = [], [], []
    T = Matrix.Translation
    R = lambda ang, eixo: Matrix.Rotation(math.radians(ang), 4, eixo)
    # pilhinha de 4 moedas meio desalinhadas
    for i in range(4):
        off = Vector((random.uniform(-0.004, 0.004), random.uniform(-0.004, 0.004), i * ESP * 1.02))
        moeda(vs, fs, ms, T(Vector((0.004, 0.006, 0.0)) + off) @ R(random.uniform(-2, 2), 'X'))
    # moedas deitadas no chao em volta
    for x, y in ((-0.058, -0.012), (0.050, -0.040), (-0.020, 0.058), (0.062, 0.040)):
        moeda(vs, fs, ms, T((x, y, 0.0)) @ R(random.uniform(-3, 3), 'Y'))
    # moeda em cima de outra (meio por cima)
    moeda(vs, fs, ms, T((-0.045, 0.030, ESP)) @ R(8, 'Y'))
    # duas moedas inclinadas apoiadas na pilha / no chao
    moeda(vs, fs, ms, T((0.034, 0.010, 0.0)) @ R(35, 'Y') @ R(10, 'X'))
    moeda(vs, fs, ms, T((-0.010, -0.040, 0.0)) @ R(-28, 'X'))
    me = bpy.data.meshes.new(NOME)
    me.from_pydata([tuple(p) for p in vs], [], fs)
    me.update()
    for nome, (cor, metal, rug) in CORES.items():
        m = bpy.data.materials.new(nome)
        m.diffuse_color = (*cor, 1.0)
        m.metallic, m.roughness = metal, rug
        me.materials.append(m)
    for poly, mi in zip(me.polygons, ms):
        poly.material_index = mi
        poly.use_smooth = False
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(NOME, me)
    bpy.context.scene.collection.objects.link(ob)
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    log("moedas: 11 | triangulos %d | tamanho %.2f x %.2f x %.3f m" % (
        sum(len(p.vertices) - 2 for p in me.polygons), max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)))
    return ob


def previas(ob):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(640)
    sc.display.shading.show_object_outline = True
    # chao para dar escala
    bpy.ops.mesh.primitive_plane_add(size=2.0)
    chao = bpy.context.active_object
    mc = bpy.data.materials.new("Chao")
    mc.diffuse_color = (0.42, 0.44, 0.47, 1)
    chao.data.materials.append(mc)
    imgs = []
    for pos, alvo in (((0.0, -0.45, 0.30), (0, 0, 0.01)), ((0.0, -0.02, 0.45), (0, 0, 0.0)), ((0.30, -0.30, 0.10), (0, 0, 0.01))):
        olhar(cam, pos, alvo, lente=70)
        imgs.append(render_px(sc, os.path.join(PREV, "_moedas.png")))
    os.remove(os.path.join(PREV, "_moedas.png"))
    salvar_png(np.concatenate(imgs, 1), os.path.join(PREV, "moedas_vistas.png"))
    sc.render.resolution_x = sc.render.resolution_y = 420
    olhar(cam, (0.0, -0.42, 0.26), (0, 0, 0.01), lente=70)
    frames = []
    for k in range(36):
        ob.rotation_euler = (0, 0, 2 * math.pi * k / 36)
        frames.append(render_px(sc, os.path.join(PREV, "_giro.png")))
    os.remove(os.path.join(PREV, "_giro.png"))
    ob.rotation_euler = (0, 0, 0)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Moedas_Girando.gif"), frames, 15)


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    ob = construir()
    for o in bpy.context.scene.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(
        filepath=FBX, use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=False, bake_anim=False)
    log("FBX:", FBX)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    previas(ob)
    log("previas salvas")


if __name__ == "__main__":
    main()
