# -*- coding: utf-8 -*-
"""
Mirando agachado com rifle e com pistola: pernas agachadas (iguais ao Agachado_Idle / Agachado_Andar), mas o tronco
fica de pe para mirar, com a postura de mira de cada arma (coluna, pescoco, cabeca e bracos das actions Rifle_Mirar
e Pistola_Mirar). Movimento contido: pouco balanco, tronco firme.

  Agachado_Mira_Rifle_Idle, Agachado_Mira_Rifle_Andar, Agachado_Mira_Pistola_Idle, Agachado_Mira_Pistola_Andar

Saidas: Export/PersonagemBase_Agachado_Mira.fbx (copiar para Assets/PersonagemBase/Animacoes ao aprovar) e
GIFs/Agachado_Mira_Rifle.gif, GIFs/Agachado_Mira_Pistola.gif. O .blend nao e alterado.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_agachado_mira.py
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_locomocao as Lc
import animar_idles as I
import gerar_gifs as G

ROOT = r"D:\PersonagemBase"
FBX = os.path.join(ROOT, "Export", "PersonagemBase_Agachado_Mira.fbx")
FPS = Lc.FPS
PERIODO = 1.2
VEL = .72
MARCHA = dict(Lc.WALK, T=PERIODO, sf=.63, S=VEL * PERIODO * .63,
              strike=-5, off=13, off_start=.49, c1=(0, .015, .063), c2=(0, -.025, .05))
TRONCO = ["Spine", "Chest", "UpperChest", "Neck", "Head"]


def pose(rig, t, andar):
    """Pernas do agachado; o quadril um pouco mais alto e o tronco quase reto (a mira vem depois)."""
    p = Lc.LPose()
    I.base_pose(p)
    fase = 2 * math.pi * t / (PERIODO if andar else 2.8)
    lateral = .02 * math.sin(fase) if andar else .002 * math.sin(fase)
    altura = -.225 + (.008 * math.cos(2 * fase) if andar else .003 * math.sin(fase))
    p.loc("Hips", (lateral, .06, altura))
    p.add("Hips", 'X', 8)                      # o quadril inclina; o tronco endireita (abaixo, na copia da mira)
    for lado, sinal in Lc.SIDES:
        if andar:
            p.leg(lado, *Lc.cycle_leg(rig, lado, t, MARCHA))
        else:
            tornozelo = rig.feet[lado]["ankle"].copy()
            tornozelo.y -= .05 * sinal
            p.leg(lado, tornozelo, Matrix.Identity(3), Matrix.Identity(3))
    return p


def ossos_mira(arm, acao):
    """Rotacoes locais do tronco e dos bracos na pose de mira (quadro 0 da action)."""
    arm.animation_data.action = bpy.data.actions[acao]
    bpy.context.scene.frame_set(0)
    cima = set(TRONCO)
    for pb in arm.pose.bones:
        n = pb.name
        if any(k in n for k in ("Shoulder", "Arm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little", "Socket")):
            cima.add(n)
    return {n: arm.pose.bones[n].rotation_quaternion.copy() for n in cima if n in arm.pose.bones}


def acao_mira(rig, order, nome, comprimento, fn, mira, compensar):
    """Constroi a action do agachado e troca o tronco/bracos pela pose de mira (o tronco compensa o quadril)."""
    act = Lc.build_action(rig, nome, comprimento, fn, order, True)
    arm = rig.arm
    frames = int(round(comprimento * FPS))
    comp = Matrix.Rotation(math.radians(-compensar), 4, 'X').to_quaternion()
    for f in range(frames + 1):
        bpy.context.scene.frame_set(f)
        for n, q in mira.items():
            pb = arm.pose.bones[n]
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = (comp @ q) if n == "Spine" else q.copy()
            pb.keyframe_insert("rotation_quaternion", frame=f, group=n)
    return act


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    mira_rifle = ossos_mira(arm, "Rifle_Mirar")
    mira_pistola = ossos_mira(arm, "Pistola_Mirar")
    novas = []
    for arma, mira in (("Rifle", mira_rifle), ("Pistola", mira_pistola)):
        novas.append(acao_mira(rig, order, "Agachado_Mira_%s_Idle" % arma, 2.8, lambda t: pose(rig, t, False), mira, 8))
        novas.append(acao_mira(rig, order, "Agachado_Mira_%s_Andar" % arma, PERIODO, lambda t: pose(rig, t, True), mira, 8))

    # ---- GIFs com as armas na mao (antes de apagar as outras actions)
    sc = G.setup_scene()
    cam = sc.camera
    cam.location = Vector((2.4, -2.9, 1.6))
    cam.rotation_euler = (Vector((0, 0, 0.75)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    stripes = G.make_stripes()
    import previa_rifle_anims as PR
    rel = PR.rifle_na_mao_esquerda(arm)
    rif = PR.anexar(arm, rel)
    PR.usar_acao(rif, "Rifle_Pronto")
    q = G.render_sequence(sc, arm, "agach_rifle", [("Agachado_Mira_Rifle_Idle", 1), ("Agachado_Mira_Rifle_Andar", 3)], stripes, 0.4)
    G.write_gif(os.path.join(ROOT, "GIFs", "Agachado_Mira_Rifle.gif"), q, FPS / G.STEP)
    for o in [o for o in bpy.data.objects if o.name.startswith("Rifle")]:
        o.hide_render = True
    import previa_pistola_anims as PP
    # (importar previa_pistola_anims roda a previa dela e mexe na camera: volta a camera)
    cam = sc.camera
    cam.location = Vector((2.4, -2.9, 1.6))
    cam.rotation_euler = (Vector((0, 0, 0.75)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    pis = bpy.data.objects.get("Pistola") or PP.anexar_pistola(arm)
    pis.hide_render = False
    PP.usar_acao(pis, "Pistola_Pronta")
    q = G.render_sequence(sc, arm, "agach_pistola", [("Agachado_Mira_Pistola_Idle", 1), ("Agachado_Mira_Pistola_Andar", 3)], stripes, 0.4)
    G.write_gif(os.path.join(ROOT, "GIFs", "Agachado_Mira_Pistola.gif"), q, FPS / G.STEP)

    # ---- FBX so com o esqueleto e as novas actions
    guardar = {a.name for a in novas}
    for o in list(bpy.data.objects):
        if o.name.startswith(("Rifle", "Pistola")):
            bpy.data.objects.remove(o, do_unlink=True)
    for a in [a for a in bpy.data.actions if a.name not in guardar]:
        bpy.data.actions.remove(a)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.fbx(
        filepath=FBX, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    Lc.log("FBX:", FBX)


if __name__ == "__main__":
    main()
