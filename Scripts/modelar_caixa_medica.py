# -*- coding: utf-8 -*-
"""
Caixa medica (kit de primeiros socorros) low poly: caixa branca com cruz vermelha, tampa com dobradica atras,
duas travas na frente, alca na frente e conteudo por dentro (ataduras, gaze, frasco, esparadrapo).
Esqueleto proprio (como as armas): Raiz, Tampa (pivo na dobradica), Trava_E, Trava_D.

Animacoes:
  Caixa_Fechada  - parada fechada
  Caixa_Abrir    - solta as travas e a tampa abre (passa um pouco e volta)          [0,7 s]
  Caixa_Aberta   - parada aberta
  Caixa_Fechar   - a tampa fecha (bate e quica um pouco) e as travas fecham        [0,55 s]
Origem: centro da caixa, no chao (z = 0). Frente para -Y.

Saidas: Export/Caixa_Medica.fbx, Blender/Caixa_Medica.blend, previas e GIF.
Uso:
  blender -b --factory-startup --python Scripts/modelar_caixa_medica.py
"""
import bpy
import math
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import modelar_rifle as MR
from modelar_rifle import Peca, chaves, pose_osso, rot_eixo

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Caixa_Medica.blend")
FBX = os.path.join(ROOT, "Export", "Caixa_Medica.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
FPS = 30

# cores: (cor linear, metal, rugosidade) - usadas pelo material() do modelar_rifle
MR.CORES.update({
    "M_Med_Branco": ((0.86, 0.87, 0.86), 0.0, 0.45),
    "M_Med_Branco_Sujo": ((0.66, 0.67, 0.66), 0.0, 0.55),
    "M_Med_Vermelho": ((0.62, 0.02, 0.02), 0.0, 0.40),
    "M_Med_Cinza": ((0.18, 0.19, 0.20), 0.6, 0.45),
    "M_Med_Interior": ((0.55, 0.57, 0.58), 0.0, 0.70),
    "M_Med_Atadura": ((0.92, 0.90, 0.84), 0.0, 0.90),
    "M_Med_Gaze": ((0.18, 0.40, 0.75), 0.0, 0.60),
    "M_Med_Frasco": ((0.45, 0.17, 0.03), 0.1, 0.25),
})

LX, LY = 0.30, 0.20          # largura (x) e profundidade (y)
HB = 0.085                   # altura da base
HT = 0.032                   # altura da tampa
E = 0.007                    # espessura das paredes
CH = 0.006                   # chanfro das quinas
ZJ = HB                      # junta base/tampa
PIVO_TAMPA = Vector((0.0, LY / 2, ZJ))
X_TRAVA = 0.085
PIVO_TRAVA = Vector((0.0, -LY / 2 - 0.004, ZJ - 0.022))
ABERTA = -108.0              # graus da tampa aberta (gira em X na dobradica)


def log(*a):
    print("[caixa_medica]", *a, flush=True)


def caixa_oca(P, x0, x1, y0, y1, z0, z1, e, mat, mat_in, fundo_em_baixo=True):
    """Caixa aberta de um lado (em cima se fundo_em_baixo, senao embaixo): paredes com espessura e."""
    zf0, zf1 = (z0, z0 + e) if fundo_em_baixo else (z1 - e, z1)
    # fundo (ou teto) com chanfro nas quinas verticais
    P.prisma([(y0, zf0), (y1, zf0), (y1, zf1), (y0, zf1)], x0, x1, mat, chanfro=CH * 0.5)
    zw0, zw1 = (z0 + e, z1) if fundo_em_baixo else (z0, z1 - e)
    # paredes externas (frente, tras, lados)
    P.prisma([(y0, zw0), (y0 + e, zw0), (y0 + e, zw1), (y0, zw1)], x0, x1, mat)
    P.prisma([(y1 - e, zw0), (y1, zw0), (y1, zw1), (y1 - e, zw1)], x0, x1, mat)
    P.prisma([(y0 + e, zw0), (y1 - e, zw0), (y1 - e, zw1), (y0 + e, zw1)], x0, x0 + e, mat)
    P.prisma([(y0 + e, zw0), (y1 - e, zw0), (y1 - e, zw1), (y0 + e, zw1)], x1 - e, x1, mat)
    # forro interno (cinza claro) um pouco para dentro, para o interior nao ficar branco estourado
    zi = (zf1 + 0.0005) if fundo_em_baixo else (zf0 - 0.0005)
    P.prisma([(y0 + e, zi - 0.0005), (y1 - e, zi - 0.0005), (y1 - e, zi), (y0 + e, zi)], x0 + e, x1 - e, mat_in)


def cruz(P, cx, cy, z, braco, larg, alt, plano="XY"):
    """Cruz vermelha em relevo. plano XY (em cima) ou XZ (na frente, y = cy)."""
    if plano == "XY":
        P.caixa((cx, cy, z + alt / 2), (braco, larg, alt), "M_Med_Vermelho")
        P.caixa((cx, cy, z + alt / 2), (larg, braco, alt), "M_Med_Vermelho")
    else:
        P.caixa((cx, cy - alt / 2, z), (braco, alt, larg), "M_Med_Vermelho")
        P.caixa((cx, cy - alt / 2, z), (larg, alt, braco), "M_Med_Vermelho")


def construir():
    pecas = {}
    x0, x1, y0, y1 = -LX / 2, LX / 2, -LY / 2, LY / 2

    # ---------------- base (com conteudo)
    B = Peca()
    caixa_oca(B, x0, x1, y0, y1, 0.0, ZJ - 0.002, E, "M_Med_Branco", "M_Med_Interior")
    # friso cinza na junta (um pouco para fora)
    B.prisma([(y0 - 0.002, ZJ - 0.008), (y0 + 0.004, ZJ - 0.008), (y0 + 0.004, ZJ - 0.002), (y0 - 0.002, ZJ - 0.002)], x0 + 0.004, x1 - 0.004, "M_Med_Cinza")
    B.prisma([(y1 - 0.004, ZJ - 0.008), (y1 + 0.002, ZJ - 0.008), (y1 + 0.002, ZJ - 0.002), (y1 - 0.004, ZJ - 0.002)], x0 + 0.004, x1 - 0.004, "M_Med_Cinza")
    B.prisma([(y0 + 0.004, ZJ - 0.008), (y1 - 0.004, ZJ - 0.008), (y1 - 0.004, ZJ - 0.002), (y0 + 0.004, ZJ - 0.002)], x0 - 0.002, x0 + 0.004, "M_Med_Cinza")
    B.prisma([(y0 + 0.004, ZJ - 0.008), (y1 - 0.004, ZJ - 0.008), (y1 - 0.004, ZJ - 0.002), (y0 + 0.004, ZJ - 0.002)], x1 - 0.004, x1 + 0.002, "M_Med_Cinza")
    # pezinhos
    for sx in (-1, 1):
        for sy in (-1, 1):
            B.caixa((sx * (LX / 2 - 0.025), sy * (LY / 2 - 0.022), 0.0015), (0.022, 0.016, 0.003), "M_Med_Cinza")
    # cruz pequena na frente da base
    cruz(B, 0.0, y0, 0.061, 0.026, 0.009, 0.002, plano="XZ")
    # alca na frente (U deitado), presa em dois suportes
    for sx in (-1, 1):
        B.caixa((sx * 0.050, y0 - 0.006, 0.050), (0.012, 0.012, 0.016), "M_Med_Cinza")
    B.tubo([(-0.056, 0.0045), (0.056, 0.0045)], 6, "M_Med_Cinza", eixo='X', centro=(y0 - 0.017, 0.036))
    for sx in (-1, 1):
        B.tubo([(0.036, 0.0045), (0.050, 0.0045)], 6, "M_Med_Cinza", eixo='Z', centro=(sx * 0.054, y0 - 0.013))
    # dobradicas atras
    for sx in (-1, 1):
        B.tubo([(sx * 0.07 - 0.022, 0.0045), (sx * 0.07 + 0.022, 0.0045)], 6, "M_Med_Cinza", eixo='X', centro=(y1 + 0.002, ZJ))
    # suportes das travas
    for sx in (-1, 1):
        B.caixa((sx * X_TRAVA, y0 - 0.0015, ZJ - 0.030), (0.030, 0.004, 0.012), "M_Med_Cinza")
    # ---- conteudo
    zc = E + 0.0005
    for i, cx in enumerate((-0.095, -0.050)):                       # ataduras (rolos em pe)
        B.tubo([(zc, 0.019), (zc + 0.048, 0.019)], 10, "M_Med_Atadura", eixo='Z', centro=(cx, 0.040))
        B.tubo([(zc + 0.0481, 0.006), (zc + 0.0482, 0.006)], 8, "M_Med_Branco_Sujo", eixo='Z', centro=(cx, 0.040))
    B.caixa((-0.065, -0.035, zc + 0.012), (0.090, 0.055, 0.024), "M_Med_Gaze")                       # pacote de gaze
    B.caixa((-0.065, -0.035, zc + 0.0245), (0.060, 0.030, 0.001), "M_Med_Branco")
    B.tubo([(zc, 0.016), (zc + 0.050, 0.016), (zc + 0.056, 0.008), (zc + 0.062, 0.008)], 8, "M_Med_Frasco", eixo='Z', centro=(0.040, 0.045))
    B.tubo([(zc + 0.062, 0.0095), (zc + 0.072, 0.0095)], 8, "M_Med_Branco", eixo='Z', centro=(0.040, 0.045))   # tampa do frasco
    B.caixa((0.040, 0.045, zc + 0.028), (0.022, 0.0015, 0.020), "M_Med_Branco")                  # rotulo
    B.tubo([(0.075, 0.018), (0.095, 0.018)], 10, "M_Med_Atadura", eixo='X', centro=(-0.035, zc + 0.018))   # esparadrapo deitado
    B.tubo([(0.0749, 0.009), (0.0951, 0.009)], 8, "M_Med_Cinza", eixo='X', centro=(-0.035, zc + 0.018))
    B.caixa((0.100, 0.040, zc + 0.006), (0.050, 0.070, 0.012), "M_Med_Branco_Sujo")              # caixinha de curativos
    cruz(B, 0.100, 0.040, zc + 0.012, 0.026, 0.008, 0.0008)
    pecas["Raiz"] = (B, Vector((0, 0, 0)))

    # ---------------- tampa (pivo na dobradica)
    T = Peca()
    caixa_oca(T, x0, x1, y0, y1, ZJ, ZJ + HT, E, "M_Med_Branco", "M_Med_Interior", fundo_em_baixo=False)
    cruz(T, 0.0, 0.0, ZJ + HT, 0.13, 0.042, 0.003)                       # cruz grande em cima
    # aba da frente (onde as travas prendem) e friso
    for sx in (-1, 1):
        T.caixa((sx * X_TRAVA, y0 - 0.002, ZJ + 0.010), (0.034, 0.004, 0.010), "M_Med_Cinza")
    pecas["Tampa"] = (T, PIVO_TAMPA.copy())

    # ---------------- travas (giram para fora)
    for nome, sx in (("Trava_E", 1), ("Trava_D", -1)):
        K = Peca()
        px = sx * X_TRAVA
        K.prisma([(PIVO_TRAVA.y - 0.004, PIVO_TRAVA.z), (PIVO_TRAVA.y, PIVO_TRAVA.z), (PIVO_TRAVA.y, PIVO_TRAVA.z + 0.036),
                  (PIVO_TRAVA.y + 0.006, PIVO_TRAVA.z + 0.040), (PIVO_TRAVA.y + 0.006, PIVO_TRAVA.z + 0.044),
                  (PIVO_TRAVA.y - 0.004, PIVO_TRAVA.z + 0.044)], px - 0.012, px + 0.012, "M_Med_Cinza", chanfro=0.0015)
        pecas[nome] = (K, Vector((px, PIVO_TRAVA.y, PIVO_TRAVA.z)))
    return pecas


def montar():
    pecas = construir()
    arm_data = bpy.data.armatures.new("Caixa_Medica_Rig")
    arm = bpy.data.objects.new("Caixa_Medica", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for nome, (_, piv) in pecas.items():
        eb = arm_data.edit_bones.new(nome)
        eb.head = piv
        eb.tail = piv + Vector((0, 0, 0.03))
        eb.roll = 0.0
        if nome != "Raiz":
            eb.parent = arm_data.edit_bones["Raiz"]
    bpy.ops.object.mode_set(mode='OBJECT')
    objs, tris = {}, 0
    for nome, (peca, piv) in pecas.items():
        ob = peca.objeto("Caixa_Medica_" + nome, piv)
        ob.parent = arm
        ob.parent_type = 'BONE'
        ob.parent_bone = nome
        b = arm_data.bones[nome]
        ob.matrix_parent_inverse = Matrix.Translation((0, -b.length, 0)) @ b.matrix_local.inverted() @ Matrix.Translation(piv)
        ob.matrix_basis = Matrix.Identity(4)
        objs[nome] = ob
        tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    log("pecas: %s | triangulos %d" % (", ".join(objs), tris))
    return arm, objs


# ------------------------------------------------------------------ animacoes

T_ABRIR, T_FECHAR = 0.70, 0.55


def estado(tampa, trava):
    return dict(tampa=tampa, trava=trava)


def estado_abrir(t):
    trava = chaves([(0, 0.0, ""), (0.04, 0.0, "lin"), (0.16, 75.0, "out"), (T_ABRIR, 75.0, "lin")], t)
    # a tampa da um pulinho quando solta, abre rapido, passa um pouco e volta
    tampa = chaves([(0, 0.0, ""), (0.14, 0.0, "lin"), (0.19, -6.0, "out"), (0.44, ABERTA - 8.0, "io"),
                    (0.56, ABERTA + 3.0, "io"), (T_ABRIR, ABERTA, "io")], t)
    return estado(tampa, trava)


def estado_fechar(t):
    tampa = chaves([(0, ABERTA, ""), (0.08, ABERTA + 4.0, "out"), (0.30, 0.0, "in"), (0.36, -4.0, "out"),
                    (0.42, 0.0, "in"), (T_FECHAR, 0.0, "lin")], t)
    trava = chaves([(0, 75.0, ""), (0.38, 75.0, "lin"), (0.50, 0.0, "in"), (T_FECHAR, 0.0, "lin")], t)
    return estado(tampa, trava)


def aplicar(arm, e):
    pose_osso(arm, "Raiz")
    pose_osso(arm, "Tampa", rot=rot_eixo(e["tampa"], 'X'))
    pose_osso(arm, "Trava_E", rot=rot_eixo(e["trava"], 'X'))
    pose_osso(arm, "Trava_D", rot=rot_eixo(e["trava"], 'X'))


def construir_action(arm, nome, T, fn):
    act = bpy.data.actions.get(nome)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(nome)
    act.use_fake_user = True
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    frames = max(1, int(round(T * FPS)))
    for f in range(frames + 1):
        aplicar(arm, fn(f / FPS))
        for pb in arm.pose.bones:
            pb.keyframe_insert("location", frame=f, group=pb.name)
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            pb.keyframe_insert("scale", frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%-14s %3d quadros (%.2f s)" % (nome, frames, T))


def animar(arm):
    construir_action(arm, "Caixa_Fechada", 1.0 / FPS, lambda t: estado(0.0, 0.0))
    construir_action(arm, "Caixa_Abrir", T_ABRIR, estado_abrir)
    construir_action(arm, "Caixa_Aberta", 1.0 / FPS, lambda t: estado(ABERTA, 75.0))
    construir_action(arm, "Caixa_Fechar", T_FECHAR, estado_fechar)


# ------------------------------------------------------------------ previas

def previas(arm):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(640)
    sc.render.fps = FPS
    bpy.ops.mesh.primitive_plane_add(size=3.0)
    chao = bpy.context.active_object
    mc = bpy.data.materials.new("Chao")
    mc.diffuse_color = (0.42, 0.44, 0.47, 1)
    chao.data.materials.append(mc)
    imgs = []
    for acao, pos, alvo in (("Caixa_Fechada", (0.35, -0.55, 0.40), (0, 0, 0.05)),
                            ("Caixa_Aberta", (0.30, -0.50, 0.50), (0, 0.02, 0.06)),
                            ("Caixa_Aberta", (0.0, -0.12, 0.62), (0, 0.0, 0.04))):
        arm.animation_data.action = bpy.data.actions[acao]
        sc.frame_set(0)
        olhar(cam, pos, alvo, lente=50)
        imgs.append(render_px(sc, os.path.join(PREV, "_med.png")))
    os.remove(os.path.join(PREV, "_med.png"))
    salvar_png(np.concatenate(imgs, 1), os.path.join(PREV, "caixa_medica_vistas.png"))
    sc.render.resolution_x, sc.render.resolution_y = 480, 400
    olhar(cam, (0.40, -0.62, 0.42), (0, 0.03, 0.07), lente=50)
    frames = []
    for acao, espera in (("Caixa_Fechada", 12), ("Caixa_Abrir", 0), ("Caixa_Aberta", 18), ("Caixa_Fechar", 0)):
        act = bpy.data.actions[acao]
        arm.animation_data.action = act
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            sc.frame_set(f)
            frames.append(render_px(sc, os.path.join(PREV, "_g.png")))
        frames += [frames[-1]] * espera
    frames += [frames[-1]] * 10
    os.remove(os.path.join(PREV, "_g.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Caixa_Medica_Abrir_Fechar.gif"), frames, 30)
    bpy.data.objects.remove(chao)
    log("previas salvas")


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.context.scene.render.fps = FPS
    arm, objs = montar()
    animar(arm)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    MR.exportar([arm] + list(objs.values()), FBX, True)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    previas(arm)


if __name__ == "__main__":
    main()
