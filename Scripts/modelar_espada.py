# -*- coding: utf-8 -*-
"""
Espada de ferro meio quebrada / improvisada (low poly, sem textura: cores por material).

  - lamina reta de ferro, lascada nos dois fios e QUEBRADA na ponta (quebra diagonal com um dente)
  - manchas de ferrugem (perto da quebra, nas lascas e na base)
  - guarda improvisada: barra de ferro torta, um lado comprido e dobrado, o outro curto
  - lamina amarrada na guarda com corda (2 voltas)
  - cabo enrolado em tiras de couro, com a ponta da tira solta pendurada
  - pomo: um pedaco de ferro bruto

Eixos (Blender): origem = centro do cabo (onde a mao fecha), lamina para +Z,
fios para +-X, faces da lamina para +-Y.

Uso:
  blender -b --factory-startup --python Scripts/modelar_espada.py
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
BLEND = os.path.join(ROOT, "Blender", "Espada_Quebrada.blend")
FBX = os.path.join(ROOT, "Export", "Espada_Quebrada.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
NOME = "Espada_Quebrada"

random.seed(7)

CORES = {
    "M_Ferro": ((0.47, 0.48, 0.50), 0.85, 0.45),
    "M_Ferrugem": ((0.46, 0.25, 0.12), 0.20, 0.85),
    "M_Couro": ((0.32, 0.20, 0.11), 0.0, 0.75),
    "M_Corda": ((0.62, 0.52, 0.36), 0.0, 0.9),
    "M_Ferro_Escuro": ((0.28, 0.28, 0.30), 0.85, 0.55),
}
MAT_IDX = {n: i for i, n in enumerate(CORES)}


def log(*a):
    print("[espada]", *a, flush=True)


class Malha:
    def __init__(self):
        self.v, self.f, self.m = [], [], []

    def vert(self, p):
        self.v.append(Vector(p))
        return len(self.v) - 1

    def face(self, idx, mat):
        self.f.append(list(idx))
        self.m.append(MAT_IDX[mat])


# ------------------------------------------------------------------ lamina

def lamina(M):
    z0, z_fim = 0.090, 0.445
    estacoes = [0.090, 0.125, 0.165, 0.200, 0.214, 0.228, 0.262, 0.272, 0.282, 0.315,
                0.336, 0.346, 0.356, 0.395, 0.425, 0.445]
    # lascas: (z, lado, profundidade)  lado -1 = fio esquerdo (-X), +1 = direito (+X)
    lascas = {0.214: (-1, 0.011), 0.272: (-1, 0.005), 0.346: (+1, 0.009)}
    # secao: fio esquerdo, meio esquerdo (frente), centro (frente), meio direito (frente), fio direito,
    #        meio direito (tras), centro (tras), meio esquerdo (tras)
    secoes = []
    for z in estacoes:
        u = (z - z0) / (z_fim - z0)
        hw = 0.030 - 0.006 * u
        t = 0.0052 - 0.0012 * u
        xl, xr = -hw + random.uniform(-0.0012, 0.0012), hw + random.uniform(-0.0012, 0.0012)
        if z in lascas:
            lado, prof = lascas[z]
            if lado < 0:
                xl += prof
            else:
                xr -= prof
        secoes.append([M.vert(p) for p in (
            (xl, 0, z), (xl * 0.5, -t * 0.75, z), (0, -t, z), (xr * 0.5, -t * 0.75, z),
            (xr, 0, z), (xr * 0.5, t * 0.75, z), (0, t, z), (xl * 0.5, t * 0.75, z))])
    # quebra: fio esquerdo mais baixo, um dente alto no fio direito
    secoes.append([M.vert(p) for p in (
        (-0.023, 0, 0.468), (-0.011, -0.0030, 0.474), (0.002, -0.0038, 0.478), (0.013, -0.0030, 0.492),
        (0.025, 0, 0.514), (0.013, 0.0030, 0.492), (0.002, 0.0038, 0.478), (-0.011, 0.0030, 0.474))])
    zs = estacoes + [0.47]
    # ferrugem em manchas: (z min, z max, faixas da secao)  faixa j = face entre os pontos j e j+1
    #   0 e 7 = metade esquerda (perto do fio esquerdo), 3 e 4 = metade direita, 1,2,5,6 = meio da lamina
    manchas = [(0.40, 1.0, range(8)), (0.37, 0.43, (3, 4)), (0.38, 0.43, (0, 1)),
               (0.19, 0.24, (0, 7)), (0.20, 0.23, (6,)), (0.26, 0.29, (7,)),
               (0.33, 0.36, (3, 4)), (0.09, 0.115, (0, 1, 2, 5, 6, 7)), (0.115, 0.17, (5,)),
               (0.15, 0.20, (2,)), (0.29, 0.33, (6,))]
    for i in range(len(secoes) - 1):
        zm = 0.5 * (zs[i] + zs[i + 1])
        a, b = secoes[i], secoes[i + 1]
        for j in range(8):
            mat = "M_Ferro"
            for z_a, z_b, faixas in manchas:
                if z_a < zm < z_b and j in faixas:
                    mat = "M_Ferrugem"
            M.face((a[j], a[(j + 1) % 8], b[(j + 1) % 8], b[j]), mat)
    # tampa da quebra (superficie quebrada) e base escondida na guarda
    topo, base = secoes[-1], secoes[0]
    M.face((topo[0], topo[1], topo[7]), "M_Ferro_Escuro")
    M.face((topo[1], topo[2], topo[6], topo[7]), "M_Ferro_Escuro")
    M.face((topo[2], topo[3], topo[5], topo[6]), "M_Ferro_Escuro")
    M.face((topo[3], topo[4], topo[5]), "M_Ferro_Escuro")
    M.face(list(reversed(base)), "M_Ferro_Escuro")
    return {"meia_largura_base": 0.030}


# ------------------------------------------------------------------ cabo (tiras de couro)

def cabo(M):
    lados = 6
    zs = [-0.066, -0.050, -0.034, -0.018, -0.002, 0.014, 0.030, 0.046, 0.062, 0.070]
    aneis = []
    for k, z in enumerate(zs):
        r = 0.0155 if k % 2 == 0 else 0.0138
        if k in (0, len(zs) - 1):
            r = 0.0150
        giro = k * math.radians(14)              # as voltas da tira giram um pouco
        anel = [M.vert((r * math.cos(giro + 2 * math.pi * j / lados), r * 1.05 * math.sin(giro + 2 * math.pi * j / lados), z))
                for j in range(lados)]
        aneis.append(anel)
    for a, b in zip(aneis, aneis[1:]):
        for j in range(lados):
            M.face((a[j], a[(j + 1) % lados], b[(j + 1) % lados], b[j]), "M_Couro")
    M.face(list(reversed(aneis[0])), "M_Couro")
    M.face(aneis[-1], "M_Couro")
    # ponta da tira de couro solta, pendurada embaixo do cabo
    pts = [Vector((0.013, 0.0, -0.060)), Vector((0.020, 0.004, -0.095)), Vector((0.022, 0.010, -0.128)),
           Vector((0.018, 0.016, -0.152))]
    larg, esp = 0.0055, 0.0012
    secoes = []
    for i, p in enumerate(pts):
        tan = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        lado = tan.cross(Vector((0, 1, 0))).normalized()
        nrm = lado.cross(tan).normalized()
        w = larg * (1.0 - 0.25 * i / (len(pts) - 1))
        secoes.append([M.vert(p + lado * sx * w + nrm * sy * esp) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for a, b in zip(secoes, secoes[1:]):
        for j in range(4):
            M.face((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]), "M_Couro")
    M.face(list(reversed(secoes[0])), "M_Couro")
    M.face(secoes[-1], "M_Couro")


# ------------------------------------------------------------------ guarda (barra torta)

def tubo_quadrado(M, pts, ly, lz, mat):
    secoes = []
    for i, p in enumerate(pts):
        tan = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        ey = Vector((0, 1, 0))
        ez = tan.cross(ey).normalized()
        secoes.append([M.vert(p + ey * sy * ly + ez * sz * lz) for sy, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    for a, b in zip(secoes, secoes[1:]):
        for j in range(4):
            M.face((a[j], a[(j + 1) % 4], b[(j + 1) % 4], b[j]), mat)
    M.face(list(reversed(secoes[0])), mat)
    M.face(secoes[-1], mat)


def guarda(M):
    # lado esquerdo comprido e dobrado para baixo; lado direito curto (quebrado)
    pts = [Vector((-0.092, 0.0, 0.046)), Vector((-0.060, 0.0, 0.066)), Vector((-0.030, 0.0, 0.078)),
           Vector((0.030, 0.0, 0.080)), Vector((0.050, 0.002, 0.083))]
    tubo_quadrado(M, pts, 0.011, 0.0085, "M_Ferro_Escuro")


# ------------------------------------------------------------------ amarracoes de corda

def amarracao(M, z, altura, rx, ry, giro=0.0):
    lados = 6
    aneis = []
    for zz in (z - altura / 2, z + altura / 2):
        aneis.append([M.vert((rx * math.cos(2 * math.pi * j / lados + giro), ry * math.sin(2 * math.pi * j / lados + giro), zz))
                      for j in range(lados)])
    a, b = aneis
    for j in range(lados):
        M.face((a[j], a[(j + 1) % lados], b[(j + 1) % lados], b[j]), "M_Corda")
    M.face(list(reversed(a)), "M_Corda")
    M.face(b, "M_Corda")


# ------------------------------------------------------------------ pomo (pedaco de ferro bruto)

def pomo(M):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    off = len(M.v)
    for v in bm.verts:
        p = Vector((v.co.x * 0.021, v.co.y * 0.019, v.co.z * 0.017))
        p += Vector((random.uniform(-0.003, 0.003), random.uniform(-0.003, 0.003), random.uniform(-0.002, 0.002)))
        M.vert(p + Vector((0.001, 0.0, -0.082)))
    for f in bm.faces:
        M.face([off + v.index for v in f.verts], "M_Ferro_Escuro")
    bm.free()


# ------------------------------------------------------------------ montagem

def materiais():
    mats = []
    for nome, (cor, metal, rug) in CORES.items():
        m = bpy.data.materials.get(nome) or bpy.data.materials.new(nome)
        m.diffuse_color = (*cor, 1.0)
        m.metallic = metal
        m.roughness = rug
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*cor, 1.0)
            bsdf.inputs["Metallic"].default_value = metal
            bsdf.inputs["Roughness"].default_value = rug
        mats.append(m)
    return mats


def construir():
    M = Malha()
    lamina(M)
    cabo(M)
    guarda(M)
    amarracao(M, 0.097, 0.007, 0.034, 0.0085, giro=0.2)    # corda prendendo a lamina na guarda
    amarracao(M, 0.110, 0.006, 0.033, 0.0080, giro=0.7)
    pomo(M)
    me = bpy.data.meshes.new(NOME)
    me.from_pydata([tuple(v) for v in M.v], [], M.f)
    me.update()
    for m in materiais():
        me.materials.append(m)
    for poly, mi in zip(me.polygons, M.m):
        poly.material_index = mi
        poly.use_smooth = False
    # normais para fora (cada peca e fechada)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(NOME, me)
    bpy.context.scene.collection.objects.link(ob)
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    zs = [v.co.z for v in me.vertices]
    log("triangulos: %d | vertices: %d | comprimento %.2f m (cabo -> ponta quebrada)" % (tris, len(me.vertices), max(zs) - min(zs)))
    return ob


# ------------------------------------------------------------------ previas

def cena_render(tam=640):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x = sc.render.resolution_y = tam
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'MATERIAL'
    sh.show_object_outline = True
    sh.object_outline_color = (0.10, 0.09, 0.08)
    sh.show_specular_highlight = True
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.30, 0.33, 0.38)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def olhar(cam, pos, alvo, lente=50, orto=None):
    cam.location = Vector(pos)
    cam.rotation_euler = (Vector(alvo) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    if orto:
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = orto
    else:
        cam.data.type = 'PERSP'
        cam.data.lens = lente


def render_px(sc, path):
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    w, h = im.size
    px = np.array(im.pixels[:], np.float32).reshape(h, w, -1)[::-1, :, :3]
    bpy.data.images.remove(im)
    return np.clip(px * 255 + 0.5, 0, 255).astype(np.uint8)


def previas(ob):
    import gerar_gifs as GG
    sc, cam = cena_render(640)
    os.makedirs(PREV, exist_ok=True)
    # 3 vistas lado a lado: frente (face da lamina), lado (fio) e detalhe do cabo
    vistas = [((0.0, -1.5, 0.20), (0.0, 0.0, 0.20), 0.72), ((1.5, 0.0, 0.20), (0.0, 0.0, 0.20), 0.72),
              ((0.30, -0.42, 0.18), (0.0, 0.0, 0.03), None)]
    imgs = []
    for i, (pos, alvo, orto) in enumerate(vistas):
        olhar(cam, pos, alvo, lente=60, orto=orto)
        imgs.append(render_px(sc, os.path.join(PREV, "_espada_%d.png" % i)))
    folha = np.concatenate(imgs, 1)
    salvar_png(folha, os.path.join(PREV, "espada_quebrada_vistas.png"))
    for i in range(3):
        os.remove(os.path.join(PREV, "_espada_%d.png" % i))
    # GIF girando
    sc.render.resolution_x = sc.render.resolution_y = 420
    olhar(cam, (0.0, -1.25, 0.42), (0.0, 0.0, 0.20), lente=60)
    frames = []
    n = 36
    for k in range(n):
        ob.rotation_euler = (0.0, 0.0, 2 * math.pi * k / n)
        frames.append(render_px(sc, os.path.join(PREV, "_giro.png")))
    os.remove(os.path.join(PREV, "_giro.png"))
    ob.rotation_euler = (0, 0, 0)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Espada_Quebrada_Girando.gif"), frames, 15)
    log("previas salvas")


def salvar_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new("folha", w, h)
    rgba = np.concatenate([arr[::-1].astype(np.float32) / 255.0, np.ones((h, w, 1), np.float32)], 2)
    im.pixels = rgba.ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    ob = construir()
    os.makedirs(os.path.dirname(FBX), exist_ok=True)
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
    log("blend:", BLEND)
    if "--sem-previas" not in sys.argv:
        previas(ob)


if __name__ == "__main__":
    main()
