# -*- coding: utf-8 -*-
"""
Caixa de madeira (low poly) feita de tabuas separadas, com esqueleto proprio (uma peca por osso, como as armas).
  - Laterais com 3 tabuas cada, tampa e fundo com 4 tabuas, 4 colunas nas quinas e 2 travessas em diagonal.
Animacoes:
  Caixa_Inteira  - parada
  Caixa_Golpe    - levou um golpe sem quebrar: treme, da um pulinho e amassa um pouco            [0,35 s]
  Caixa_Quebrar  - as tabuas voam para os lados girando, caem, quicam no chao e somem             [1,7 s]
Origem: centro da caixa no chao (z = 0).

Saidas: Export/Caixa_Madeira.fbx, Blender/Caixa_Madeira.blend, previas e GIFs.
Uso:
  blender -b --factory-startup --python Scripts/modelar_caixa_madeira.py
"""
import bpy
import math
import os
import random
import sys

import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import modelar_rifle as MR
from modelar_rifle import Peca, chaves, pose_osso

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Caixa_Madeira.blend")
FBX = os.path.join(ROOT, "Export", "Caixa_Madeira.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
FPS = 30

MR.CORES.update({
    "M_Madeira_Clara": ((0.42, 0.24, 0.10), 0.0, 0.85),
    "M_Madeira": ((0.32, 0.17, 0.07), 0.0, 0.85),
    "M_Madeira_Escura": ((0.17, 0.09, 0.04), 0.0, 0.90),
    "M_Prego": ((0.10, 0.10, 0.11), 0.6, 0.5),
})

L = 0.62           # lado da caixa
E = 0.022          # espessura das tabuas
C = 0.055          # coluna das quinas
T_GOLPE, T_QUEBRAR = 0.35, 1.7


def log(*a):
    print("[caixa_madeira]", *a, flush=True)


def construir():
    """Pecas: nome -> (Peca, pivo). Cada tabua e uma peca (voa sozinha na quebra)."""
    rnd = random.Random(4)
    pecas = {}
    h = L / 2

    def tabua(nome, c, t, mat=None):
        P = Peca()
        P.caixa(c, t, mat or rnd.choice(("M_Madeira_Clara", "M_Madeira")))
        # dois pregos em cada ponta (so de enfeite)
        pecas[nome] = (P, Vector(c))

    # fundo e tampa: 4 tabuas ao longo de X
    larg = (L - 2 * C) / 4
    for i in range(4):
        y = -h + C + larg * (i + 0.5)
        tabua("Fundo_%d" % i, (0, y, E / 2), (L - 0.01, larg - 0.006, E))
        tabua("Tampa_%d" % i, (0, y, L - E / 2), (L - 0.01, larg - 0.006, E))
    # laterais: 3 tabuas horizontais
    alt = (L - 2 * E) / 3
    for i in range(3):
        z = E + alt * (i + 0.5)
        tabua("Frente_%d" % i, (0, -h + E / 2, z), (L - 2 * C, E, alt - 0.008))
        tabua("Tras_%d" % i, (0, h - E / 2, z), (L - 2 * C, E, alt - 0.008))
        tabua("Esq_%d" % i, (-h + E / 2, 0, z), (E, L - 2 * C, alt - 0.008))
        tabua("Dir_%d" % i, (h - E / 2, 0, z), (E, L - 2 * C, alt - 0.008))
    # colunas das quinas
    for i, (sx, sy) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1))):
        tabua("Coluna_%d" % i, (sx * (h - C / 2), sy * (h - C / 2), L / 2), (C, C, L), "M_Madeira_Escura")
    # travessas em diagonal na frente e atras (por fora)
    for nome, y in (("Travessa_F", -h - E / 2), ("Travessa_T", h + E / 2)):
        P = Peca()
        comp = math.hypot(L - 2 * C, L - 2 * E) * 0.98
        P.caixa((0, 0, 0), (comp, E, 0.07), "M_Madeira_Escura")
        ang = math.atan2(L - 2 * E, L - 2 * C)
        R = Matrix.Rotation(ang if y < 0 else -ang, 3, 'Y')
        P.v = [R @ v + Vector((0, y, L / 2)) for v in P.v]
        pecas[nome] = (P, Vector((0, y, L / 2)))
    # pregos nas tabuas da frente (pecas fixas na raiz nao: pregos vao junto com a frente)
    return pecas


def montar():
    pecas = construir()
    arm_data = bpy.data.armatures.new("Caixa_Madeira_Rig")
    arm = bpy.data.objects.new("Caixa_Madeira", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    raiz = arm_data.edit_bones.new("Raiz")
    raiz.head, raiz.tail = Vector((0, 0, 0)), Vector((0, 0, 0.05))
    for nome, (_, piv) in pecas.items():
        eb = arm_data.edit_bones.new(nome)
        eb.head = piv
        eb.tail = piv + Vector((0, 0, 0.03))
        eb.parent = arm_data.edit_bones["Raiz"]
    bpy.ops.object.mode_set(mode='OBJECT')
    objs, tris = {}, 0
    for nome, (peca, piv) in pecas.items():
        ob = peca.objeto("Caixa_" + nome, piv)
        ob.parent = arm
        ob.parent_type = 'BONE'
        ob.parent_bone = nome
        b = arm_data.bones[nome]
        ob.matrix_parent_inverse = Matrix.Translation((0, -b.length, 0)) @ b.matrix_local.inverted() @ Matrix.Translation(piv)
        ob.matrix_basis = Matrix.Identity(4)
        objs[nome] = ob
        tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    log("pecas: %d | triangulos %d" % (len(objs), tris))
    return arm, objs, pecas


# ------------------------------------------------------------------ animacoes

def simular_quebra(pecas, seed=9):
    """Cada tabua: velocidade para fora + para cima, giro, gravidade e quique no chao. Devolve {nome: [(pos, rot)]}."""
    rnd = random.Random(seed)
    n = int(round(T_QUEBRAR * FPS))
    dt = 1.0 / FPS
    centro = Vector((0, 0, L / 2))
    trilhas = {}
    for nome, (P, piv) in pecas.items():
        fora = piv - centro
        fora.z *= 0.4
        if fora.length < 1e-3:
            fora = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0))
        fora.normalize()
        v = fora * rnd.uniform(0.45, 1.0) + Vector((0, 0, rnd.uniform(0.5, 1.2) + (0.3 if piv.z > L * 0.8 else 0)))
        eixo = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized()
        w = math.radians(rnd.uniform(90, 280))
        # meia espessura minima da peca (para encostar no chao)
        vs = np.array([tuple(x) for x in P.v])
        tam = vs.max(0) - vs.min(0)
        meia = max(0.012, float(np.min(tam)) / 2)
        fino = Vector([1.0 if i == int(np.argmin(tam)) else 0.0 for i in range(3)])     # eixo mais fino da tabua
        no_chao = False
        pos, rot = piv.copy(), Quaternion()
        espera = rnd.uniform(0.0, 0.05)
        tr = []
        for f in range(n + 1):
            t = f * dt
            if t > espera:
                v.z -= 9.81 * dt
                pos += v * dt
                rot = Quaternion(eixo, w * dt) @ rot
                if pos.z < meia + 0.002:
                    no_chao = True
                    pos.z = meia
                    if v.z < 0:
                        v.z = -v.z * 0.25
                    v.x *= 0.55
                    v.y *= 0.55
                    w *= 0.4
                if no_chao:
                    # deita a tabua: o lado mais fino fica para cima/baixo (nunca de pe ou de lado)
                    eixo_fino = rot @ fino
                    alvo = Vector((0, 0, 1 if eixo_fino.z >= 0 else -1))
                    deita = eixo_fino.rotation_difference(alvo) @ rot
                    rot = rot.slerp(deita, 0.3)
            tr.append((pos.copy(), rot.copy()))
        trilhas[nome] = tr
    return trilhas


def construir_action(arm, nome, frames, fn):
    act = bpy.data.actions.get(nome)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(nome)
    act.use_fake_user = True
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    for f in range(frames + 1):
        fn(f)
        for pb in arm.pose.bones:
            pb.keyframe_insert("location", frame=f, group=pb.name)
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            pb.keyframe_insert("scale", frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%-14s %3d quadros (%.2f s)" % (nome, frames, frames / FPS))


def animar(arm, pecas):
    nomes = list(pecas)

    def inteira(f):
        pose_osso(arm, "Raiz")
        for n in nomes:
            pose_osso(arm, n)
    construir_action(arm, "Caixa_Inteira", 1, inteira)

    def golpe(f):
        t = f / FPS
        a = chaves([(0, 0.0, ""), (0.04, 1.0, "out"), (T_GOLPE, 0.0, "io")], t)
        trem = math.sin(t * 60) * a
        pulo = chaves([(0, 0.0, ""), (0.06, 0.035, "out"), (0.16, 0.0, "in"), (T_GOLPE, 0.0, "lin")], t)
        esmaga = chaves([(0, 1.0, ""), (0.05, 0.93, "out"), (0.16, 1.03, "io"), (T_GOLPE, 1.0, "io")], t)
        R = Euler((math.radians(4 * trem), math.radians(-3 * trem), math.radians(5 * trem))).to_matrix()
        b = arm.data.bones["Raiz"]
        S = Matrix.Diagonal((1 / math.sqrt(esmaga), 1 / math.sqrt(esmaga), esmaga))
        M = R @ S @ b.matrix_local.to_3x3()
        arm.pose.bones["Raiz"].matrix = Matrix.Translation((0, 0, pulo)) @ M.to_4x4()
        bpy.context.view_layer.update()
        for n in nomes:
            pose_osso(arm, n)
    construir_action(arm, "Caixa_Golpe", int(round(T_GOLPE * FPS)), golpe)

    trilhas = simular_quebra(pecas)

    def quebrar(f):
        t = f / FPS
        pose_osso(arm, "Raiz")
        esc = chaves([(0, 1.0, ""), (1.15, 1.0, "lin"), (T_QUEBRAR, 0.0001, "in")], t)
        for n in nomes:
            pos, rot = trilhas[n][f]
            piv = pecas[n][1]
            pose_osso(arm, n, desloc=pos - piv, rot=rot.to_matrix(), escala=max(esc, 0.0001))
    construir_action(arm, "Caixa_Quebrar", int(round(T_QUEBRAR * FPS)), quebrar)


# ------------------------------------------------------------------ previas

def previas(arm):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(560)
    sc.render.fps = FPS
    bpy.ops.mesh.primitive_plane_add(size=8.0)
    chao = bpy.context.active_object
    mc = bpy.data.materials.new("Chao")
    mc.diffuse_color = (0.42, 0.44, 0.47, 1)
    chao.data.materials.append(mc)
    arm.animation_data.action = bpy.data.actions["Caixa_Inteira"]
    sc.frame_set(0)
    olhar(cam, (1.4, -1.8, 1.2), (0, 0, 0.3), lente=45)
    salvar_png(render_px(sc, os.path.join(PREV, "_c.png")), os.path.join(PREV, "caixa_madeira.png"))
    frames = []
    olhar(cam, (2.6, -3.4, 2.2), (0, 0, 0.35), lente=40)
    for acao, espera in (("Caixa_Inteira", 8), ("Caixa_Golpe", 6), ("Caixa_Golpe", 10), ("Caixa_Quebrar", 14)):
        act = bpy.data.actions[acao]
        arm.animation_data.action = act
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            sc.frame_set(f)
            frames.append(render_px(sc, os.path.join(PREV, "_c.png")))
        frames += [frames[-1]] * espera
    os.remove(os.path.join(PREV, "_c.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Caixa_Madeira_Golpe_Quebrar.gif"), frames, 30)
    bpy.data.objects.remove(chao)
    log("previas salvas")


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.context.scene.render.fps = FPS
    arm, objs, pecas = montar()
    animar(arm, pecas)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    MR.exportar([arm] + list(objs.values()), FBX, True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    previas(arm)


if __name__ == "__main__":
    main()
