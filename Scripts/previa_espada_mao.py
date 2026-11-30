# -*- coding: utf-8 -*-
"""
Previa da espada na mao direita do personagem (nao salva o .blend do personagem).
Calcula a posicao da espada em relacao ao socket Socket_Mao_R:
  - o cabo atravessa a mao na direcao do socket (polegar -> frente)
  - os fios ficam no plano do antebraco (como quem segura uma espada de verdade)
  - o centro do cabo fica no meio da mao
Mostra tambem os numeros usados na Unity (direcoes no espaco da Unity, pose T).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/previa_espada_mao.py
"""
import bpy
import math
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_gifs as GG

ROOT = r"D:\PersonagemBase"
ESPADA_BLEND = os.path.join(ROOT, "Blender", "Espada_Quebrada.blend")
PREV = os.path.join(ROOT, "Blender", "Previews")
NOME = "Espada_Quebrada"


def log(*a):
    print("[espada_mao]", *a, flush=True)


def para_unity(v):
    """Direcao do Blender (Z para cima, frente -Y) -> Unity (Y para cima, frente +Z)."""
    return Vector((-v.x, v.z, -v.y))


def matriz_na_mao(arm):
    """Matriz da espada relativa ao osso Socket_Mao_R (pose de descanso)."""
    sock = arm.data.bones["Socket_Mao_R"]
    mao = arm.data.bones["RightHand"]
    S = arm.matrix_world @ sock.matrix_local
    lamina = (S.to_3x3() @ Vector((0, 1, 0))).normalized()
    antebraco = ((arm.matrix_world @ mao.tail_local) - (arm.matrix_world @ mao.head_local)).normalized()
    fio = (antebraco - lamina * antebraco.dot(lamina)).normalized()
    face = lamina.cross(fio).normalized()
    # centro do cabo no meio da mao (ao longo do cabo)
    mo = bpy.data.objects["Corpo_Maos"]
    vs = [mo.matrix_world @ v.co for v in mo.data.vertices if (mo.matrix_world @ v.co).x < 0]
    centro = sum(vs, Vector()) / len(vs)
    cabeca = S.translation
    desloc = lamina * (centro - cabeca).dot(lamina)
    R = Matrix((fio, face, lamina)).transposed()          # colunas: X = fio, Y = face, Z = lamina
    M = Matrix.Translation(cabeca + desloc) @ R.to_4x4()
    L = S.inverted() @ M
    log("desloc ao longo do cabo: %.3f m" % desloc.length)
    log("UNITY (pose T): lamina %s | fio %s | deslocamento %s" % (
        tuple(round(c, 4) for c in para_unity(lamina)), tuple(round(c, 4) for c in para_unity(fio)),
        tuple(round(c, 4) for c in para_unity(desloc))))
    return L


def anexar(arm, L):
    with bpy.data.libraries.load(ESPADA_BLEND, link=False) as (src, dst):
        dst.objects = [NOME]
    ob = dst.objects[0]
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = arm
    ob.parent_type = 'BONE'
    ob.parent_bone = "Socket_Mao_R"
    comp = arm.data.bones["Socket_Mao_R"].length
    ob.matrix_parent_inverse = Matrix.Translation((0, -comp, 0))
    ob.matrix_basis = L
    return ob


def main():
    arm = bpy.data.objects["Armature"]
    L = matriz_na_mao(arm)
    anexar(arm, L)
    sc = GG.setup_scene()
    stripes = GG.make_stripes()
    cam = sc.camera
    # folha com 4 poses
    poses = [("Idle_Padrao", 0), ("Andar", 8), ("Correr", 5), ("Ataque_Soco", 8)]
    imgs = []
    for nome, f in poses:
        arm.animation_data.action = bpy.data.actions[nome]
        GG.place_stripes(stripes, 0, 0)
        sc.frame_set(f)
        p = os.path.join(PREV, "_mao.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        px = np.array(im.pixels[:], np.float32).reshape(GG.SIZE, GG.SIZE, -1)[::-1, :, :3]
        imgs.append(np.clip(px * 255 + 0.5, 0, 255).astype(np.uint8))
        bpy.data.images.remove(im)
        os.remove(p)
    folha = np.concatenate(imgs, 1)
    h, w = folha.shape[:2]
    im = bpy.data.images.new("folha", w, h)
    im.pixels = np.concatenate([folha[::-1].astype(np.float32) / 255, np.ones((h, w, 1), np.float32)], 2).ravel()
    im.filepath_raw = os.path.join(PREV, "espada_na_mao.png")
    im.file_format = 'PNG'
    im.save()
    # GIF andando com a espada
    frames = GG.render_sequence(sc, arm, "Espada_Andar", [("Andar", 2)], stripes, 0.5)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Espada_Na_Mao_Andar.gif"), frames, sc.render.fps / GG.STEP)
    # GIF do ataque (lado)
    cam.location = Vector((-3.1, -1.9, 1.7))
    cam.rotation_euler = (Vector((0, -0.2, 0.95)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    frames = GG.render_sequence(sc, arm, "Espada_Soco", [("Ataque_Soco", 1)], stripes, 0, 1)
    GG.write_gif(os.path.join(ROOT, "GIFs", "Espada_Na_Mao_Ataque.gif"), [frames[0]] * 12 + frames, sc.render.fps)
    log("previas prontas")


if __name__ == "__main__":
    main()
