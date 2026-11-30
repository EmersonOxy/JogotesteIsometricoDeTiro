# -*- coding: utf-8 -*-
"""
GIFs das animacoes com espada e de pegar item (a espada fica na mao direita; o item e um saquinho
no chao que vai para a mao esquerda quando ela fecha). Nao salva o .blend.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/previa_espada_anims.py
"""
import bpy
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_gifs as GG
from previa_espada_mao import matriz_na_mao, anexar
from animar_espada import ITEM, PEGA_EM

ROOT = r"D:\PersonagemBase"


def log(*a):
    print("[previa]", *a, flush=True)


def criar_item():
    bpy.ops.mesh.primitive_cylinder_add(vertices=7, radius=0.045, depth=0.10, location=ITEM + Vector((0, 0, 0.05)))
    it = bpy.context.active_object
    it.name = "Item_Saquinho"
    m = bpy.data.materials.new("M_Item")
    m.diffuse_color = (0.75, 0.62, 0.25, 1)
    it.data.materials.append(m)
    return it


def main():
    arm = bpy.data.objects["Armature"]
    espada = anexar(arm, matriz_na_mao(arm))
    sc = GG.setup_scene()
    stripes = GG.make_stripes()
    cam = sc.camera
    pos0, rot0 = cam.location.copy(), cam.rotation_euler.copy()

    def camera_lado():
        cam.location = Vector((-3.1, -1.9, 1.7))
        cam.rotation_euler = (Vector((0, -0.2, 0.95)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    # ataque (camera de lado, 30 fps, pausa antes)
    camera_lado()
    fr = GG.render_sequence(sc, arm, "Ataque_Espada", [("Ataque_Espada", 1)], stripes, 0, 1)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Ataque_Espada.gif"), [fr[0]] * 12 + fr + [fr[-1]] * 6, 30)
    # ataque visto de frente (3/4)
    cam.location, cam.rotation_euler = pos0, rot0
    fr = GG.render_sequence(sc, arm, "Ataque_Espada_frente", [("Ataque_Espada", 1)], stripes, 0, 1)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Ataque_Espada_Frente.gif"), [fr[0]] * 12 + fr + [fr[-1]] * 6, 30)
    # correr com a espada
    fr = GG.render_sequence(sc, arm, "Correr_Espada", [("Correr_Espada", 3)], stripes, 0.6)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Correr_Espada.gif"), fr, sc.render.fps / GG.STEP)
    camera_lado()
    fr = GG.render_sequence(sc, arm, "Correr_Espada_lado", [("Correr_Espada", 3)], stripes, 0.6)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Correr_Espada_Lado.gif"), fr, sc.render.fps / GG.STEP)

    # pegar item: o item vai para a mao esquerda quando ela fecha
    item = criar_item()
    pega_f = round(PEGA_EM * 30)
    # posicao do item dentro da mao no instante em que ela fecha
    arm.animation_data.action = bpy.data.actions["Pegar_Item"]
    sc.frame_set(pega_f)
    rel = (arm.matrix_world @ arm.pose.bones["LeftHand"].matrix).inverted() @ Matrix.Translation(ITEM + Vector((0, 0, 0.05)))

    def seguir(scene, *_):
        if scene.frame_current < pega_f:
            item.matrix_world = Matrix.Translation(ITEM + Vector((0, 0, 0.05)))
        else:
            item.matrix_world = arm.matrix_world @ arm.pose.bones["LeftHand"].matrix @ rel

    bpy.app.handlers.frame_change_post.append(seguir)
    for nome, camf, saida in (("Pegar_Item", None, "Pegar_Item.gif"), ("Pegar_Item_lado", camera_lado, "Pegar_Item_Lado.gif")):
        cam.location, cam.rotation_euler = pos0, rot0
        if camf:
            camf()
        fr = GG.render_sequence(sc, arm, nome, [("Pegar_Item", 1)], stripes, 0)
        GG.write_gif(os.path.join(ROOT, "GIFs", saida), [fr[0]] * 5 + fr + [fr[-1]] * 8, sc.render.fps / GG.STEP)
    bpy.app.handlers.frame_change_post.remove(seguir)
    log("GIFs prontos")


main()
