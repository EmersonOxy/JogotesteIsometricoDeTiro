# -*- coding: utf-8 -*-
"""
Postura do tronco das armas como camada ADITIVA (igual a camada "Virar"): quadro 0 = pose neutra, quadros 1-10 = a
coluna/pescoco/cabeca na pose da arma. Na Unity essa diferenca e somada por cima do tronco da locomocao, entao as
pernas e o quadril continuam vindo de parado/andar/correr/de lado, e os bracos vem da camada da arma.

  Tronco_Neutro_Add, Tronco_RifleBaixo_Add, Tronco_RifleMira_Add, Tronco_PistolaPronta_Add, Tronco_PistolaMira_Add

Tambem gera GIFs de previa juntando: locomocao (capturas/passos) + tronco da arma + bracos da arma + rifle/pistola.
Saidas: Export/PersonagemBase_ArmaTronco.fbx e GIFs/Arma_*.gif. O .blend nao e alterado.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_tronco_armas.py
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_locomocao as Lc
import animar_idles as I
import gerar_gifs as G

ROOT = r"D:\PersonagemBase"
FBX = os.path.join(ROOT, "Export", "PersonagemBase_ArmaTronco.fbx")
FPS = 30
TRONCO = ["Spine", "Chest", "UpperChest", "Neck", "Head"]
POSES = [("Tronco_Neutro_Add", None), ("Tronco_RifleBaixo_Add", "Rifle_Baixo"), ("Tronco_RifleMira_Add", "Rifle_Mirar"),
         ("Tronco_PistolaPronta_Add", "Pistola_Pronta"), ("Tronco_PistolaMira_Add", "Pistola_Mirar")]


def log(*a):
    print("[tronco]", *a, flush=True)


def locais(arm):
    return {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}


def pose_acao(arm, nome, quadro=0):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    arm.animation_data.action = bpy.data.actions[nome]
    bpy.context.scene.frame_set(quadro)
    q = locais(arm)
    arm.animation_data.action = None
    return q


def main():
    arm = bpy.data.objects["Armature"]
    sc = bpy.context.scene
    sc.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    arm.animation_data_create()
    # pose neutra (a base de todas as poses do projeto)
    L = Lc.LPose()
    I.base_pose(L)
    Lc.apply_lpose(rig, L, order)
    neutro = locais(arm)
    armas = {n: pose_acao(arm, a) for n, a in POSES if a}

    novas = []
    for nome, acao in POSES:
        act = bpy.data.actions.new(nome)
        act.use_fake_user = True
        arm.animation_data.action = act
        for f in range(0, 11):
            for pb in arm.pose.bones:
                pb.rotation_mode = 'QUATERNION'
                q = neutro[pb.name]
                if f > 0 and acao and pb.name in TRONCO:
                    q = armas[nome][pb.name]
                pb.rotation_quaternion = q
                pb.location = (0, 0, 0)
                pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
                if pb.name == "Hips":
                    pb.keyframe_insert("location", frame=f, group=pb.name)
        act.use_frame_range = True
        act.frame_start, act.frame_end = 0, 10
        novas.append(act)
        log(nome)
    arm.animation_data.action = None

    # ---- locomocoes para a previa (capturas e passos exportados)
    loco = {}
    for arq in ("PersonagemBase_Mocap.fbx", "PersonagemBase_Passos_Andar.fbx", "PersonagemBase_Passos.fbx"):
        antes = set(bpy.data.actions)
        objs = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "Export", arq))
        for a in set(bpy.data.actions) - antes:
            loco[a.name.split("|")[-1]] = a
            a.use_fake_user = True
        for o in set(bpy.data.objects) - objs:
            bpy.data.objects.remove(o, do_unlink=True)
    log("locomocoes:", sorted(loco))

    # bracos de cada arma (quadro 0 da action da arma)
    BRACOS = [pb.name for pb in arm.pose.bones if any(k in pb.name for k in ("Shoulder", "Arm", "Hand", "Socket_Mao"))]
    delta = {n: {b: neutro[b].inverted() @ armas[n][b] for b in TRONCO} for n in armas}

    def compor(nome_loco, tronco, f):
        act = loco[nome_loco]
        arm.animation_data.action = act
        slots = getattr(act, "slots", None)
        if slots and hasattr(arm.animation_data, "action_slot"):
            arm.animation_data.action_slot = slots[0]
        sc.frame_set(f)
        q = locais(arm)
        hip = arm.pose.bones["Hips"].location.copy()
        arm.animation_data.action = None
        for pb in arm.pose.bones:
            pb.rotation_quaternion = q[pb.name]
        arm.pose.bones["Hips"].location = hip
        for b in TRONCO:                                   # aditivo: tronco da locomocao + diferenca da arma
            arm.pose.bones[b].rotation_quaternion = q[b] @ delta[tronco][b]
        for b in BRACOS:                                   # bracos: da arma (camada com mascara so dos bracos)
            arm.pose.bones[b].rotation_quaternion = armas[tronco][b]

    sc2 = G.setup_scene()
    cam = sc2.camera
    cam.location = Vector((2.6, -3.2, 1.7))
    cam.rotation_euler = (Vector((0, 0, 0.9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    import previa_rifle_anims as PR
    arm.animation_data.action = bpy.data.actions["Rifle_Mirar"]
    rel = PR.rifle_na_mao_esquerda(arm)
    arm.animation_data.action = None
    rif = PR.anexar(arm, rel)
    PR.usar_acao(rif, "Rifle_Pronto")
    cam.location = Vector((2.6, -3.2, 1.7))
    cam.rotation_euler = (Vector((0, 0, 0.9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    def gif(nome, sequencia):
        quadros = []
        os.makedirs(G.TMP, exist_ok=True)
        n = 0
        for nome_loco, tronco, reps in sequencia:
            act = loco[nome_loco]
            f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
            for r in range(reps):
                for f in range(f0, f1, G.STEP):
                    compor(nome_loco, tronco, f)
                    bpy.context.view_layer.update()
                    p = os.path.join(G.TMP, "%s_%05d.png" % (nome.lower(), n))
                    n += 1
                    sc2.render.filepath = p
                    bpy.ops.render.render(write_still=True)
                    import numpy as np
                    im = bpy.data.images.load(p)
                    px = np.array(im.pixels[:], np.float32).reshape(G.SIZE, G.SIZE, -1)[::-1, :, :3]
                    quadros.append(np.clip(px * 255 + 0.5, 0, 255).astype(np.uint8))
                    bpy.data.images.remove(im)
        G.write_gif(os.path.join(ROOT, "GIFs", nome + ".gif"), quadros, FPS / G.STEP)

    gif("Arma_Rifle_Parado_Andando_Correndo", [("Mocap_Agachado_Idle", "Tronco_RifleBaixo_Add", 0),
                                               ("Passo_Andar_F", "Tronco_RifleBaixo_Add", 2),
                                               ("Mocap_Correr", "Tronco_RifleBaixo_Add", 3)])
    gif("Arma_Rifle_De_Lado", [("Passo_Andar_D", "Tronco_RifleBaixo_Add", 3), ("Passo_Andar_E", "Tronco_RifleBaixo_Add", 3)])
    gif("Arma_Rifle_Mirando_Andando", [("Passo_F", "Tronco_RifleMira_Add", 1), ("Passo_D", "Tronco_RifleMira_Add", 2),
                                       ("Passo_T", "Tronco_RifleMira_Add", 1)])
    for o in [o for o in bpy.data.objects if o.name.startswith("Rifle")]:
        o.hide_render = True
    import previa_pistola_anims as PP
    cam = sc2.camera
    cam.data.lens = 62
    cam.location = Vector((2.6, -3.2, 1.7))
    cam.rotation_euler = (Vector((0, 0, 0.9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    pis = bpy.data.objects.get("Pistola") or PP.anexar_pistola(arm)
    pis.hide_render = False
    gif("Arma_Pistola_Andando_Correndo", [("Passo_Andar_F", "Tronco_PistolaPronta_Add", 2),
                                          ("Mocap_Correr", "Tronco_PistolaPronta_Add", 3)])
    gif("Arma_Pistola_Mirando_De_Lado", [("Passo_D", "Tronco_PistolaMira_Add", 2), ("Passo_E", "Tronco_PistolaMira_Add", 2)])

    # ---- FBX so com as posturas aditivas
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
    log("FBX:", FBX)


if __name__ == "__main__":
    main()
