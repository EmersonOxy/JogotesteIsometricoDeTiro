# -*- coding: utf-8 -*-
"""
GIFs do personagem com a pistola (a pistola toca as proprias animacoes junto; na recarga o carregador
aparece na mao esquerda enquanto ela vai ate a cintura). Nao salva o .blend.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/previa_pistola_anims.py -- [nomes]
"""
import bpy
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_gifs as GG
from previa_espada_mao import matriz_na_mao
from animar_pistola import M_S, RC, DIR_CABO

ROOT = r"D:\PersonagemBase"
PISTOLA_BLEND = os.path.join(ROOT, "Blender", "Pistola.blend")


def log(*a):
    print("[previa_pistola]", *a, flush=True)


def anexar_pistola(arm):
    nomes = []
    with bpy.data.libraries.load(PISTOLA_BLEND, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("Pistola")]
        dst.actions = [n for n in src.actions if n.startswith("Pistola_")]
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    pis = bpy.data.objects["Pistola"]
    pis.parent = arm
    pis.parent_type = 'BONE'
    pis.parent_bone = "Socket_Mao_R"
    comp = arm.data.bones["Socket_Mao_R"].length
    pis.matrix_parent_inverse = Matrix.Translation((0, -comp, 0))
    pis.matrix_basis = matriz_na_mao(arm) @ M_S.inverted().to_4x4()
    pis.animation_data_create()
    return pis


def usar_acao(obj, nome):
    """Liga a action no objeto (no Blender 5 a action tem 'slots': precisa escolher o slot certo)."""
    # o personagem tambem tem uma action "Pistola_Pronta": usa a da pistola (slot do objeto "Pistola")
    cands = [a for a in bpy.data.actions if a.name.split(".")[0] == nome]
    act = cands[0]
    for a in cands:
        if any("Pistola" in sl.identifier for sl in getattr(a, "slots", [])):
            act = a
    obj.animation_data.action = act
    slots = getattr(act, "slots", None)
    if slots and hasattr(obj.animation_data, "action_slot"):
        if obj.animation_data.action_slot is None or obj.animation_data.action_slot not in list(slots):
            obj.animation_data.action_slot = slots[0]


def carregador_na_mao(arm, pis):
    """Copia do carregador presa na mao esquerda (aparece so enquanto a mao leva o carregador)."""
    orig = bpy.data.objects["Pistola_Carregador"]
    copia = orig.copy()
    copia.data = orig.data
    copia.name = "Carregador_Mao"
    bpy.context.scene.collection.objects.link(copia)
    # posicao relativa a mao no instante em que ela pega (carregador ja fora do cabo)
    sc = bpy.context.scene
    arm.animation_data.action = bpy.data.actions["Pistola_Recarregar"]
    usar_acao(pis, "Pistola_Recarga")
    sc.frame_set(round(RC["sai"] * 30))
    M_mag = orig.matrix_world.copy()
    mao = arm.matrix_world @ arm.pose.bones["LeftHand"].matrix
    copia.parent = None
    rel = mao.inverted() @ M_mag
    copia["rel"] = [v for linha in rel for v in linha]
    return copia, rel


def main():
    arm = bpy.data.objects["Armature"]
    pis = anexar_pistola(arm)
    copia, rel = carregador_na_mao(arm, pis)
    sc = GG.setup_scene()
    stripes = GG.make_stripes()
    cam = sc.camera
    pos0, rot0 = cam.location.copy(), cam.rotation_euler.copy()
    estado = {"recarga": False}

    def seguir(scene, *_):
        f = scene.frame_current / 30.0
        on = estado["recarga"] and RC["some"] <= f < RC["volta"]
        copia.hide_render = not on
        if on:
            copia.matrix_world = arm.matrix_world @ arm.pose.bones["LeftHand"].matrix @ rel

    bpy.app.handlers.frame_change_post.append(seguir)

    def cam_lado():
        cam.location = Vector((-3.1, -1.9, 1.7))
        cam.rotation_euler = (Vector((0, -0.2, 1.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    def cam_perto():
        cam.location = Vector((1.25, -1.55, 1.75))
        cam.rotation_euler = (Vector((0.0, -0.15, 1.10)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    def pistola(act):
        usar_acao(pis, act)

    gifs = [
        ("Pistola_Andar", "Pistola_Pronta", [("Pistola_Andar", 2)], 0.5, None, GG.STEP),
        ("Pistola_Correr", "Pistola_Pronta", [("Pistola_Correr", 3)], 0.6, None, GG.STEP),
        ("Pistola_Correr_Lado", "Pistola_Pronta", [("Pistola_Correr", 3)], 0.6, cam_lado, GG.STEP),
        ("Pistola_Pronta", "Pistola_Pronta", [("Pistola_Pronta", 1)], 0, cam_perto, GG.STEP),
        ("Pistola_Mirar", "Pistola_Pronta", [("Pistola_Mirar", 1)], 0, None, GG.STEP),
        ("Pistola_Atirar", "Pistola_Disparo", [("Pistola_Atirar", 1)], 0, cam_lado, 1),
        ("Pistola_Atirar_Frente", "Pistola_Disparo", [("Pistola_Atirar", 1)], 0, None, 1),
        ("Pistola_Recarregar", "Pistola_Recarga", [("Pistola_Recarregar", 1)], 0, cam_perto, 1),
    ]
    so = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for nome, acao_pistola, segs, listras, camf, passo in gifs:
        if so and nome not in so:
            continue
        cam.location, cam.rotation_euler = pos0, rot0
        if camf:
            camf()
        pistola(acao_pistola)
        estado["recarga"] = nome == "Pistola_Recarregar"
        fr = GG.render_sequence(sc, arm, nome, segs, stripes, listras, passo)
        if passo == 1:
            fr = [fr[0]] * 10 + fr + [fr[-1]] * 6
        if nome == "Pistola_Atirar" or nome == "Pistola_Atirar_Frente":
            fr = fr + fr[10:] + fr[10:]                 # 3 tiros seguidos
        GG.write_gif(os.path.join(ROOT, "GIFs", nome + ".gif"), fr, 30 / passo)
    bpy.app.handlers.frame_change_post.remove(seguir)
    log("GIFs prontos")


main()
