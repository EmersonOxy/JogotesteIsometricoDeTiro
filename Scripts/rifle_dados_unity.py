# -*- coding: utf-8 -*-
"""
Dados do rifle para o setup da Unity (copiar para PersonagemBaseSetup.cs / MaoDireitaRifle):
  - posicao e direcoes (cano, cima) do rifle no mundo com o personagem na pose T, preso na mao esquerda
  - centro da mao direita, dedos e palma (espaco do rifle) quando ela segura o punho
Conversao Blender -> Unity: (x, y, z) -> (-x, z, -y). No rifle da Unity: +Z = cano, +Y = cima.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/rifle_dados_unity.py
"""
import bpy
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import previa_rifle_anims as PR

CENTRO_MAO = 0.068


def u(v):
    return "new Vector3(%.4ff, %.4ff, %.4ff)" % (-v.x, v.z, -v.y)


def main():
    arm = bpy.data.objects["Armature"]
    rel = PR.rifle_na_mao_esquerda(arm)            # rifle em relacao ao osso LeftHand (mira, quadro 0)
    pb = arm.pose.bones

    # mao direita no punho (mira, quadro 0), no espaco do rifle
    PR.usar_acao(arm, "Rifle_Mirar")
    bpy.context.scene.frame_set(0)
    W = arm.matrix_world @ pb["LeftHand"].matrix @ rel
    Wi = W.inverted()
    M = arm.matrix_world @ pb["RightHand"].matrix
    hr3 = arm.data.bones["RightHand"].matrix_local.to_3x3()
    dedos = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    palma = (M.to_3x3() @ (hr3.transposed() @ Vector((0, 0, -1)))).normalized()
    centro = M.translation + dedos * CENTRO_MAO
    print("DADOS RifleMaoCentro = %s;" % u(Wi @ centro))
    print("DADOS RifleMaoDedos = %s;" % u((Wi.to_3x3() @ dedos).normalized()))
    print("DADOS RifleMaoPalma = %s;" % u((Wi.to_3x3() @ palma).normalized()))

    # pose T (repouso): rifle preso na mao esquerda
    arm.animation_data.action = None
    for b in pb:
        b.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    Wt = arm.matrix_world @ pb["LeftHand"].matrix @ rel
    R = Wt.to_3x3()
    print("DADOS RiflePosT = %s;" % u(Wt.translation))
    print("DADOS RifleCano = %s;" % u((R @ Vector((0, -1, 0))).normalized()))
    print("DADOS RifleCima = %s;" % u((R @ Vector((0, 0, 1))).normalized()))
    print("DADOS MaoEsquerdaT = %s;" % u((arm.matrix_world @ pb["LeftHand"].matrix).translation))


main()
