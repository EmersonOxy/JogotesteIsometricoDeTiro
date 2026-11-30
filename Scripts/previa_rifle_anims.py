# -*- coding: utf-8 -*-
"""
GIFs do personagem com o rifle (preso na MAO ESQUERDA, como na Unity) tocando as animacoes do rifle juntas.
Tambem mede onde a mao direita fica em relacao ao punho do rifle e se o braco esquerdo alcanca. Nao salva o .blend.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/previa_rifle_anims.py -- [nomes]
"""
import bpy
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_gifs as GG
import animar_rifle as AR
from animar_pistola import rot_pistola

ROOT = r"D:\PersonagemBase"
RIFLE_BLEND = os.path.join(ROOT, "Blender", "Rifle.blend")


def log(*a):
    print("[previa_rifle]", *a, flush=True)


def usar_acao(obj, nome):
    act = bpy.data.actions[nome]
    obj.animation_data.action = act
    slots = getattr(act, "slots", None)
    if slots and hasattr(obj.animation_data, "action_slot"):
        obj.animation_data.action_slot = slots[0]


def rifle_na_mao_esquerda(arm):
    """Rifle relativo ao osso LeftHand (constante): medido na pose de mira."""
    usar_acao(arm, "Rifle_Mirar")
    bpy.context.scene.frame_set(0)
    H = arm.matrix_world @ arm.pose.bones["LeftHand"].matrix
    W = Matrix.Translation(AR.MIRA["O"]) @ rot_pistola(AR.MIRA["F"], AR.MIRA["U"]).to_4x4()
    return H.inverted() @ W


def anexar(arm, rel):
    with bpy.data.libraries.load(RIFLE_BLEND, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("Rifle")]
        dst.actions = [n for n in src.actions if n.startswith("Rifle_")]
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    rif = bpy.data.objects["Rifle"]
    rif.parent = arm
    rif.parent_type = 'BONE'
    rif.parent_bone = "LeftHand"
    rif.matrix_parent_inverse = Matrix.Translation((0, -arm.data.bones["LeftHand"].length, 0))
    rif.matrix_basis = rel
    rif.animation_data_create()
    return rif


def medir(arm, rif):
    """Mao direita x punho do rifle (quando ela deve estar no punho) e alcance do braco esquerdo."""
    import animar_locomocao as Lc
    rig = Lc.Rig(arm)
    tot = rig.arms["Left"]["L1"] + rig.arms["Left"]["L2"]
    for nome in ("Rifle_Baixo", "Rifle_Erguer", "Rifle_Mirar", "Rifle_Baixar", "Rifle_Atirar", "Rifle_Recarregar"):
        usar_acao(arm, nome)
        act = bpy.data.actions[nome]
        pior_e, pior_d = 0.0, 0.0
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            bpy.context.scene.frame_set(f)
            pb = arm.pose.bones
            pior_e = max(pior_e, (pb["LeftHand"].head - pb["LeftUpperArm"].head).length / tot)
            t = f / 30.0
            no_punho = (nome in ("Rifle_Baixo", "Rifle_Erguer", "Rifle_Mirar", "Rifle_Baixar")) or (nome == "Rifle_Atirar" and (t < 0.38 or t > 1.28)) or \
                       (nome == "Rifle_Recarregar" and (t < 0.02 or t > 1.46))
            if no_punho:
                d = ((arm.matrix_world @ pb["RightHand"].matrix).translation - (rif.matrix_world.translation)).length
                pior_d = max(pior_d, d)
        log("%-17s braco esquerdo ate %.0f%% esticado | punho da mao direita ate %.1f cm do punho do rifle" % (nome, pior_e * 100, pior_d * 100))


def main():
    arm = bpy.data.objects["Armature"]
    rel = rifle_na_mao_esquerda(arm)
    rif = anexar(arm, rel)
    usar_acao(rif, "Rifle_Pronto")
    medir(arm, rif)
    sc = GG.setup_scene()
    stripes = GG.make_stripes()
    cam = sc.camera
    pos0, rot0 = cam.location.copy(), cam.rotation_euler.copy()

    def cam_lado():
        cam.location = Vector((-3.1, -1.6, 1.8))
        cam.rotation_euler = (Vector((0, -0.3, 1.15)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    def cam_perto():
        cam.location = Vector((-1.35, -1.45, 1.85))
        cam.rotation_euler = (Vector((-0.05, -0.25, 1.25)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    def cam_frente():
        cam.location = Vector((-1.2, -3.2, 1.6))
        cam.rotation_euler = (Vector((-0.05, -0.2, 1.2)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    sobe_desce = [("Rifle_Baixo", 1), ("Rifle_Erguer", 1), ("Rifle_Mirar", 1), ("Rifle_Baixar", 1)]
    gifs = [
        ("Rifle_Erguer_Mirar", "Rifle_Pronto", None, 1, sobe_desce),
        ("Rifle_Erguer_Mirar_Lado", "Rifle_Pronto", cam_lado, 1, sobe_desce),
        ("Rifle_Erguer_Mirar_Frente", "Rifle_Pronto", cam_frente, 1, sobe_desce),
        ("Rifle_Atirar", "Rifle_Tiro", cam_lado, 1, None),
        ("Rifle_Atirar_Perto", "Rifle_Tiro", cam_perto, 1, None),
        ("Rifle_Recarregar", "Rifle_Recarga", cam_perto, 1, None),
    ]
    so = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for nome, acao_rifle, camf, passo, segs in gifs:
        if so and nome not in so:
            continue
        cam.location, cam.rotation_euler = pos0, rot0
        if camf:
            camf()
        usar_acao(rif, acao_rifle)
        clip = nome.replace("_Lado", "").replace("_Perto", "")
        fr = GG.render_sequence(sc, arm, nome, segs or [(clip, 1)], stripes, 0, passo)
        if passo == 1:
            fr = [fr[0]] * 10 + fr + [fr[-1]] * 6
        GG.write_gif(os.path.join(ROOT, "GIFs", nome + ".gif"), fr, 30 / passo)
    log("GIFs prontos")


if __name__ == "__main__":
    main()
