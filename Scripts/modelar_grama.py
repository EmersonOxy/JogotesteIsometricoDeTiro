# -*- coding: utf-8 -*-
"""
Grama/capim low poly em tufos: Grama_Baixa, Grama_Media, Grama_Alta.
Cada folha e uma tira fina que afina ate a ponta (4 segmentos), um pouco curvada, com giro e inclinacao aleatorios.
UV: x = numero aleatorio da folha (variacao de cor e de fase do vento), y = altura ao longo da folha (0 raiz, 1 ponta).
O shader da Unity (PersonagemBase/Grama) usa o UV.y para o vento e para os personagens empurrarem/achatarem as folhas.
Origem: centro do tufo, no chao.

Saidas: Export/Grama_Baixa.fbx, Grama_Media.fbx, Grama_Alta.fbx, Blender/Grama.blend, previas e GIF (vento + bola passando).
Uso:
  blender -b --factory-startup --python Scripts/modelar_grama.py
"""
import bpy
import math
import os
import random
import sys

import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Grama.blend")
PREV = os.path.join(ROOT, "Blender", "Previews")
SEGMENTOS = 4

# nome: (folhas, altura min, altura max, largura da base, raio do tufo, inclinacao max)
TIPOS = {
    "Grama_Baixa": (14, 0.10, 0.24, 0.018, 0.10, 0.35),
    "Grama_Media": (18, 0.28, 0.50, 0.022, 0.15, 0.40),
    "Grama_Alta": (22, 0.65, 1.10, 0.026, 0.20, 0.45),
}


def log(*a):
    print("[grama]", *a, flush=True)


def tufo(nome, folhas, hmin, hmax, larg, raio, incl, seed):
    rnd = random.Random(seed)
    verts, faces, uvs = [], [], []
    for _ in range(folhas):
        ang = rnd.uniform(0, 2 * math.pi)
        r = raio * math.sqrt(rnd.random())
        base = Vector((math.cos(ang) * r, math.sin(ang) * r, -0.01))
        H = rnd.uniform(hmin, hmax)
        yaw = rnd.uniform(0, 2 * math.pi)
        frente = Vector((math.cos(yaw), math.sin(yaw), 0))               # para onde a folha se curva
        lado = Vector((-frente.y, frente.x, 0))
        lean = rnd.uniform(0.1, incl) * H                                # quanto a ponta vai para a frente
        # as folhas de fora inclinam para fora do tufo
        fora = Vector((base.x, base.y, 0))
        if fora.length > 1e-4:
            frente = (frente * 0.5 + fora.normalized() * 0.5).normalized()
            lado = Vector((-frente.y, frente.x, 0))
        torcao = rnd.uniform(-0.6, 0.6)
        u = rnd.random()
        w0 = larg * rnd.uniform(0.75, 1.25)
        i0 = len(verts)
        for s in range(SEGMENTOS + 1):
            t = s / SEGMENTOS
            centro = base + Vector((0, 0, H * t)) + frente * (lean * t * t)
            ld = (lado * math.cos(torcao * t) + frente * math.sin(torcao * t)).normalized()
            if s < SEGMENTOS:
                w = w0 * (1 - t) ** 0.7
                verts += [tuple(centro - ld * w * 0.5), tuple(centro + ld * w * 0.5)]
                uvs += [(u, t), (u, t)]
            else:
                verts.append(tuple(centro))
                uvs.append((u, 1.0))
        for s in range(SEGMENTOS - 1):
            a = i0 + s * 2
            faces.append((a, a + 1, a + 3, a + 2))
        a = i0 + (SEGMENTOS - 1) * 2
        faces.append((a, a + 1, i0 + SEGMENTOS * 2))
    me = bpy.data.meshes.new(nome)
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UVMap")
    for li, l in enumerate(me.loops):
        uvl.data[li].uv = uvs[l.vertex_index]
    # cor por vertice so para a previa (base escura, ponta clara)
    cor = me.color_attributes.new("Cor", 'FLOAT_COLOR', 'POINT')
    for i, (uu, t) in enumerate(uvs):
        k = 0.85 + 0.3 * uu
        base_c, ponta_c = (0.05, 0.14, 0.03), (0.32, 0.50, 0.10)
        c = [min(1, (base_c[j] + (ponta_c[j] - base_c[j]) * t) * k) for j in range(3)]
        cor.data[i].color = (*c, 1)
    me.update()
    ob = bpy.data.objects.new(nome, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.get("M_Grama") or bpy.data.materials.new("M_Grama")
    mat.diffuse_color = (0.2, 0.4, 0.1, 1)
    me.materials.append(mat)
    log("%s: %d folhas, %d triangulos, altura ate %.2f m" % (nome, folhas, sum(len(f) - 2 for f in faces), hmax))
    return ob


# ------------------------------------------------------------------ deformacao (mesma conta do shader da Unity)

VENTO = dict(forca=0.045, velocidade=1.3, escala=0.15, direcao=(1.0, 0.3), rajada=0.025)
EMPURRAO, ACHATAR = 0.45, 0.3


def deformar(P, UV, raiz, t, empurra):
    """P: (n,3) posicoes no mundo (z para cima), UV: (n,2), raiz: (n,3) raiz do tufo de cada vertice."""
    h = np.clip(UV[:, 1], 0, 1)
    alt = np.maximum(P[:, 2] - raiz[:, 2], 0.001)
    dv = np.array(VENTO["direcao"], np.float32)
    dv /= np.linalg.norm(dv)
    fase = (P[:, 0] * dv[0] + P[:, 1] * dv[1]) * VENTO["escala"] * 2 * math.pi - t * VENTO["velocidade"] + UV[:, 0] * 2 * math.pi * 0.3
    onda = np.sin(fase) * 0.6 + np.sin(fase * 2.3 + 1.7) * 0.25 + 0.15
    rajada = (np.sin(t * 0.37 + P[:, 0] * 0.05 + P[:, 1] * 0.03) * 0.5 + 0.5) * VENTO["rajada"]
    desl = np.outer((onda * VENTO["forca"] + rajada) * h * h * alt, dv)
    achata = np.zeros(len(P), np.float32)
    for (ex, ey, ez, er) in empurra:
        d = P[:, :2] - np.array([ex, ey])
        dist = np.linalg.norm(d, axis=1)
        f = np.clip(1 - dist / er, 0, 1)
        f = f * f * (3 - 2 * f)
        dirn = d / np.maximum(dist, 1e-4)[:, None]
        desl += dirn * (f * EMPURRAO * np.minimum(er, alt * 0.8) * h)[:, None]
        achata = np.maximum(achata, f)
    Q = P.copy()
    Q[:, :2] += desl
    inc = np.linalg.norm(desl, axis=1)
    Q[:, 2] -= alt - np.sqrt(np.maximum(alt * alt - np.minimum(inc * inc, alt * alt * 0.95), 0))
    Q[:, 2] = Q[:, 2] + ((raiz[:, 2] + (Q[:, 2] - raiz[:, 2]) * (1 - ACHATAR)) - Q[:, 2]) * (achata * h)
    return Q


def previa(tipos):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(560)
    sc.display.shading.color_type = 'VERTEX'
    sc.display.shading.show_object_outline = False
    bpy.ops.mesh.primitive_plane_add(size=8.0)
    chao = bpy.context.active_object
    mc = bpy.data.materials.new("Chao")
    mc.diffuse_color = (0.25, 0.20, 0.13, 1)
    chao.data.materials.append(mc)
    # campo pequeno: varios tufos juntos num mesh so
    rnd = random.Random(3)
    P, UV, R, F = [], [], [], []
    for _ in range(140):
        ob = rnd.choice(tipos)
        x, y = rnd.uniform(-1.8, 1.8), rnd.uniform(-1.8, 1.8)
        if abs(x) > 1.0:
            ob = tipos[2] if rnd.random() < 0.6 else tipos[1]
        rot = rnd.uniform(0, 2 * math.pi)
        c, s = math.cos(rot), math.sin(rot)
        me = ob.data
        base = len(P)
        uvl = {l.vertex_index: tuple(me.uv_layers[0].data[li].uv) for li, l in enumerate(me.loops)}
        for i, v in enumerate(me.vertices):
            P.append((x + v.co.x * c - v.co.y * s, y + v.co.x * s + v.co.y * c, v.co.z))
            UV.append(uvl[i])
            R.append((x, y, 0.0))
        F += [tuple(base + i for i in p.vertices) for p in me.polygons]
    P, UV, R = np.array(P, np.float32), np.array(UV, np.float32), np.array(R, np.float32)
    me = bpy.data.meshes.new("Campo")
    me.from_pydata(P.tolist(), [], F)
    cor = me.color_attributes.new("Cor", 'FLOAT_COLOR', 'POINT')
    for i, (uu, t) in enumerate(UV):
        k = 0.85 + 0.3 * uu
        cor.data[i].color = (min(1, (0.05 + 0.27 * t) * k), min(1, (0.14 + 0.36 * t) * k), min(1, (0.03 + 0.07 * t) * k), 1)
    campo = bpy.data.objects.new("Campo", me)
    sc.collection.objects.link(campo)
    for o in tipos:
        o.hide_render = True
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.25, location=(0, 0, 0.25))
    bola = bpy.context.active_object
    mb = bpy.data.materials.new("Bola")
    mb.diffuse_color = (0.8, 0.2, 0.15, 1)
    bola.data.materials.append(mb)
    olhar(cam, (3.2, -3.6, 2.2), (0, 0, 0.3), lente=40)
    frames = []
    n = 72
    for k in range(n):
        t = k / 24.0
        bx = -2.6 + 5.2 * k / (n - 1)
        bola.location = (bx, 0.1 * math.sin(k * 0.2), 0.25)
        Q = deformar(P, UV, R, t, [(bx, bola.location.y, 0.0, 0.55)])
        me.vertices.foreach_set("co", Q.ravel())
        me.update()
        frames.append(render_px(sc, os.path.join(PREV, "_g.png")))
    os.remove(os.path.join(PREV, "_g.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Grama_Vento_Empurrar.gif"), frames, 24)
    # foto dos 3 tipos lado a lado
    me.vertices.foreach_set("co", P.ravel())
    campo.hide_render = True
    bola.hide_render = True
    for i, o in enumerate(tipos):
        o.hide_render = False
        o.location = (-0.8 + i * 0.8, 0, 0)
    olhar(cam, (0, -2.6, 0.9), (0, 0, 0.35), lente=45)
    salvar_png(render_px(sc, os.path.join(PREV, "_g.png")), os.path.join(PREV, "grama_tipos.png"))
    os.remove(os.path.join(PREV, "_g.png"))
    for o in tipos:
        o.location = (0, 0, 0)
    log("previas salvas")


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    tipos = [tufo(n, *TIPOS[n], seed=11 + i) for i, n in enumerate(TIPOS)]
    for ob in tipos:
        for o in bpy.context.scene.objects:
            o.select_set(False)
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(ROOT, "Export", ob.name + ".fbx"), use_selection=True, object_types={'MESH'},
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
            axis_forward='-Z', axis_up='Y', bake_space_transform=True,      # malha ja em pe na Unity (desenhada direto)
            use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=False, bake_anim=False)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    if "--sem-previas" not in sys.argv:
        previa(tipos)


if __name__ == "__main__":
    main()
