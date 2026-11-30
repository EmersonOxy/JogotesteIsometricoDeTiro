# -*- coding: utf-8 -*-
"""
Previa das armas presas no corpo (mesmas posicoes do setup da Unity: PistolaCoxa*, RifleCostas*):
pistola na coxa direita (cano para o chao) e rifle nas costas, atras do ombro direito (na vertical).
Presas nos ossos na pose T e depois o personagem em idle. Salva Blender/Previews/armas_corpo_previa.png.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/previa_armas_corpo.py
"""
import bpy
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

ROOT = r"D:\PersonagemBase"
PREV = os.path.join(ROOT, "Blender", "Previews")
# (Unity) iguais ao PersonagemBaseSetup.cs
PISTOLA = dict(osso="RightUpperLeg", pos=(0.215, 0.80, -0.02), cano=(0, -1, 0), cima=(0, 0, 1))
RIFLE = dict(osso="UpperChest", pos=(0.05, 1.00, -0.15), cano=(0.12, 1, 0), cima=(0, 0, -1))
# espada no quadril esquerdo: cabo na cintura (frente), lamina para baixo e para tras, face da lamina para fora
ESPADA = dict(osso="Hips", pos=(-0.19, 0.95, 0.07), cano=(-1, 0, 0), cima=(0.05, -1, -0.55))


def b(v):
    return Vector((-v[0], -v[2], v[1]))


def carregar(blend, prefixo):
    with bpy.data.libraries.load(blend, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith(prefixo)]
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
        if any(k in o.name for k in ("Clarao", "Capsula", "Municao")):
            o.hide_render = True
    raiz = bpy.data.objects[prefixo]
    raiz.animation_data_clear()
    if raiz.pose:
        for pb in raiz.pose.bones:
            pb.matrix_basis = Matrix.Identity(4)
    return raiz


def prender(arm, raiz, cfg):
    cano, cima = b(cfg["cano"]).normalized(), b(cfg["cima"]).normalized()
    y = -cano                                        # no modelo: cano para -Y, cima +Z
    z = (cima - y * cima.dot(y)).normalized()
    x = y.cross(z)
    R = Matrix((x, y, z)).transposed().to_4x4()
    W = Matrix.Translation(b(cfg["pos"])) @ R        # pose T (mundo)
    bone = arm.data.bones[cfg["osso"]]
    raiz.parent = arm
    raiz.parent_type = 'BONE'
    raiz.parent_bone = cfg["osso"]
    raiz.matrix_parent_inverse = Matrix.Identity(4)
    raiz.matrix_world = W
    return W


def main():
    import gerar_gifs as GG
    from modelar_espada import olhar, render_px, salvar_png
    arm = bpy.data.objects["Armature"]
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    pis = carregar(os.path.join(ROOT, "Blender", "Pistola.blend"), "Pistola")
    rif = carregar(os.path.join(ROOT, "Blender", "Rifle.blend"), "Rifle")
    esp = carregar(os.path.join(ROOT, "Blender", "Espada_Quebrada.blend"), "Espada_Quebrada")
    bpy.context.view_layer.update()
    prender(arm, pis, PISTOLA)
    prender(arm, rif, RIFLE)
    prender(arm, esp, ESPADA)
    bpy.context.view_layer.update()
    sc = GG.setup_scene()
    act = bpy.data.actions.get("Idle_Padrao")
    arm.animation_data.action = act
    sc.frame_set(3)
    cam = sc.camera
    sc.render.resolution_x, sc.render.resolution_y = 420, 520
    imgs = []
    for pos, alvo in (((1.3, 1.8, 1.5), (0, 0, 1.0)), ((-1.9, -0.9, 1.2), (0, 0, 0.95)), ((0.9, -2.1, 1.4), (0, 0, 1.0)),
                      ((2.0, -0.6, 1.2), (0, 0, 0.9))):
        olhar(cam, pos, alvo, lente=40)
        imgs.append(render_px(sc, os.path.join(PREV, "_ac.png")))
    os.remove(os.path.join(PREV, "_ac.png"))
    salvar_png(np.concatenate(imgs, 1), os.path.join(PREV, "armas_corpo_previa.png"))
    print("PREVIA ok", flush=True)


main()
