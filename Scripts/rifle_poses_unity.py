# -*- coding: utf-8 -*-
"""
Exporta, quadro a quadro, a pose do rifle em relacao ao PEITO (osso UpperChest) em cada animacao do rifle,
para a Unity colocar o rifle exatamente onde ele esta no Blender (sem depender de como o Humanoid converte
os bracos). As maos vao ate o rifle por IK na Unity (RifleNoPeito.cs).

Formato (Export/Rifle_Poses.json, lido pelo JsonUtility):
  { "fps": 30, "clips": [ { "nome": "Rifle_Mirar", "quadros": N, "dados": [px,py,pz, fx,fy,fz, ux,uy,uz, ...] } ],
    "maoEsq": {...}, "maoDir": {...} }
  Cada quadro: posicao do punho do rifle e direcoes do cano (+Z do rifle) e de cima (+Y), no espaco do personagem
  da Unity, COMO SE O PEITO ESTIVESSE NA POSE T. Na Unity: pose = (giro do peito desde a pose T) * isso.
  maoEsq/maoDir: centro da palma, dedos e palma no espaco do rifle da Unity (para o IK).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/rifle_poses_unity.py
"""
import bpy
import json
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import previa_rifle_anims as PR
import animar_rifle as AR

OUT = r"D:\PersonagemBase\Export\Rifle_Poses.json"
CLIPS = ["Rifle_Baixo", "Rifle_Erguer", "Rifle_Mirar", "Rifle_Baixar", "Rifle_Atirar", "Rifle_Recarregar"]
CENTRO_MAO = 0.068


def u3(v):
    return [round(-v.x, 5), round(v.z, 5), round(-v.y, 5)]


def main():
    arm = bpy.data.objects["Armature"]
    rel = PR.rifle_na_mao_esquerda(arm)
    mw = arm.matrix_world
    C0 = mw @ arm.data.bones["UpperChest"].matrix_local            # peito na pose T (mundo)
    saida = {"fps": 30, "clips": []}
    pb = arm.pose.bones
    for nome in CLIPS:
        act = bpy.data.actions[nome]
        PR.usar_acao(arm, nome)
        f0, f1 = int(act.frame_start), int(act.frame_end)
        dados = []
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            W = mw @ pb["LeftHand"].matrix @ rel                    # rifle no mundo
            C = mw @ pb["UpperChest"].matrix                        # peito agora
            A = C @ C0.inverted()                                   # giro/deslocamento do peito desde a pose T
            K = A.inverted() @ W                                    # rifle "com o peito na pose T"
            R = K.to_3x3().normalized()
            dados += u3(K.translation) + u3((R @ Vector((0, -1, 0))).normalized()) + u3((R @ Vector((0, 0, 1))).normalized())
        saida["clips"].append({"nome": nome, "quadros": f1 - f0 + 1, "dados": dados})
        print("POSES %-18s %d quadros" % (nome, f1 - f0 + 1), flush=True)

    # maos no espaco do rifle (Unity: +Z cano, +Y cima, X = -X do Blender)
    def mao(centro, dedos, palma):
        return {"centro": u3(Vector(centro)), "dedos": u3(Vector(dedos).normalized()), "palma": u3(Vector(palma).normalized())}
    saida["maoEsq"] = mao(AR.APOIO_PALMA, AR.DEDOS_ESQ, AR.PALMA_ESQ)
    # mao direita no punho: medida na mira (quadro 0)
    PR.usar_acao(arm, "Rifle_Mirar")
    bpy.context.scene.frame_set(0)
    W = mw @ pb["LeftHand"].matrix @ rel
    Wi = W.inverted()
    M = mw @ pb["RightHand"].matrix
    hr3 = arm.data.bones["RightHand"].matrix_local.to_3x3()
    dedos = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    palma = (M.to_3x3() @ (hr3.transposed() @ Vector((0, 0, -1)))).normalized()
    saida["maoDir"] = mao(Wi @ (M.translation + dedos * CENTRO_MAO), Wi.to_3x3() @ dedos, Wi.to_3x3() @ palma)
    # conferencia: mao esquerda real x alvo (no quadro 0 da mira)
    Ml = mw @ pb["LeftHand"].matrix
    hl3 = arm.data.bones["LeftHand"].matrix_local.to_3x3()
    dl = (Ml.to_3x3() @ Vector((0, 1, 0))).normalized()
    real = Wi @ (Ml.translation + dl * CENTRO_MAO)
    print("POSES mao esquerda: alvo %s | real %s" % (saida["maoEsq"]["centro"], u3(real)), flush=True)
    with open(OUT, "w", encoding="utf-8") as fh:
        json.dump(saida, fh)
    print("POSES salvo:", OUT, "(%d KB)" % (os.path.getsize(OUT) // 1024), flush=True)


main()
