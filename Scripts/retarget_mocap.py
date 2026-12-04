# -*- coding: utf-8 -*-
"""
Passa animacoes de captura de movimento (KinemIQ .glb com esqueleto padrao Unreal, Mixamo .fbx) para o esqueleto do
PersonagemBase, osso a osso: cada osso nosso aponta para onde o osso da captura aponta (corrige a diferenca de pose de
repouso, A-pose x T-pose) e o quadril segue a altura/balanco da captura (escala pela altura do quadril). As animacoes
em loop ficam no lugar (o deslocamento para frente sai e vira a velocidade medida, que vai no log).

Saidas: Export/PersonagemBase_Mocap.fbx (actions Mocap_*) e GIFs/Mocap_*.gif. O .blend nao e alterado.
Licencas: Referencia/kinemiq/LICENCAS.txt.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/retarget_mocap.py
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_gifs as G

ROOT = r"D:\PersonagemBase"
K = os.path.join(ROOT, "Referencia", "kinemiq")
M = os.path.join(ROOT, "Referencia", "mixamo")
FBX = os.path.join(ROOT, "Export", "PersonagemBase_Mocap.fbx")
FPS = 30

UE = {"pelvis": "Hips", "spine_01": "Spine", "spine_02": "Chest", "spine_03": "UpperChest", "neck_01": "Neck",
      "Head": "Head", "clavicle_l": "LeftShoulder", "upperarm_l": "LeftUpperArm", "lowerarm_l": "LeftLowerArm",
      "hand_l": "LeftHand", "clavicle_r": "RightShoulder", "upperarm_r": "RightUpperArm", "lowerarm_r": "RightLowerArm",
      "hand_r": "RightHand", "thigh_l": "LeftUpperLeg", "calf_l": "LeftLowerLeg", "foot_l": "LeftFoot", "ball_l": "LeftToes",
      "thigh_r": "RightUpperLeg", "calf_r": "RightLowerLeg", "foot_r": "RightFoot", "ball_r": "RightToes"}
MX = {"mixamorig:" + a: b for a, b in {
    "Hips": "Hips", "Spine": "Spine", "Spine1": "Chest", "Spine2": "UpperChest", "Neck": "Neck", "Head": "Head",
    "LeftShoulder": "LeftShoulder", "LeftArm": "LeftUpperArm", "LeftForeArm": "LeftLowerArm", "LeftHand": "LeftHand",
    "RightShoulder": "RightShoulder", "RightArm": "RightUpperArm", "RightForeArm": "RightLowerArm", "RightHand": "RightHand",
    "LeftUpLeg": "LeftUpperLeg", "LeftLeg": "LeftLowerLeg", "LeftFoot": "LeftFoot", "LeftToeBase": "LeftToes",
    "RightUpLeg": "RightUpperLeg", "RightLeg": "RightLowerLeg", "RightFoot": "RightFoot", "RightToeBase": "RightToes"}.items()}

# Tronco e clavículas do esqueleto padrao Unreal tem outra curvatura de repouso: copiar a direcao absoluta deixava o
# peito estufado e os ombros erguidos. Nesses ossos passa so o MOVIMENTO em relacao ao repouso (a nossa postura neutra
# fica); bracos e pernas continuam pela direcao (corrige A-pose x T-pose).
DELTA = {"Hips", "Spine", "Chest", "UpperChest", "Neck", "Head", "LeftShoulder", "RightShoulder"}

# (nome da action nossa, arquivo, mapa, loop, no lugar)
# entrar/sair do agachado ficam no lugar: com o deslocamento da captura o corpo ia para frente e depois "deslizava"
CLIPS = [
    ("Mocap_Correr", os.path.join(M, "XBot_SlowRun.fbx"), MX, True, True),
    ("Mocap_Sprint", os.path.join(K, "sprint_loop.glb"), UE, True, True),
    ("Mocap_Agachado_Idle", os.path.join(K, "crouch_idle_loop.glb"), UE, True, True),
    ("Mocap_Agachado_F", os.path.join(K, "crouch_fwd_loop.glb"), UE, True, True),
    ("Mocap_Agachado_T", os.path.join(K, "crouch_bwd_loop.glb"), UE, True, True),
    ("Mocap_Agachado_E", os.path.join(K, "crouch_left_loop.glb"), UE, True, True),
    ("Mocap_Agachado_D", os.path.join(K, "crouch_right_loop.glb"), UE, True, True),
    ("Mocap_Agachado_Entrar", os.path.join(K, "crouch_enter.glb"), UE, False, True),
    ("Mocap_Agachado_Sair", os.path.join(K, "crouch_exit.glb"), UE, False, True),
    ("Mocap_Pistola_Mirar", os.path.join(K, "pistol_aim_neutral.glb"), UE, True, True),
    ("Mocap_CorrerTras_Parar", os.path.join(K, "male2_c8_runbackwardstostand.glb"), UE, False, False),
    ("Mocap_CorrerTras_Virar", os.path.join(K, "male2_c9_runbackwardsturnrunforward.glb"), UE, False, False),
    # caminhadas candidatas (Quaternius UAL, CC0)
    ("Mocap_Andar_A", os.path.join(K, "walk_loop.glb"), UE, True, True),
    ("Mocap_Andar_B", os.path.join(K, "walk_fwd_loop.glb"), UE, True, True),
    ("Mocap_Andar_C", os.path.join(K, "walk_formal_loop.glb"), UE, True, True),
    # zumbis (Quaternius UAL CC0; Zombie_*_100STYLE: CC BY 4.0, credito "100STYLE")
    ("Mocap_Zumbi_Idle", os.path.join(K, "zombie_idle_loop.glb"), UE, True, True),
    ("Mocap_Zumbi_Andar", os.path.join(K, "zombie_walk_fwd_loop.glb"), UE, True, True),
    ("Mocap_Zumbi_Correr", os.path.join(K, "zombie_run_fwd_loop.glb"), UE, True, True),
    ("Mocap_Zumbi_Arranhar", os.path.join(K, "zombie_scratch.glb"), UE, False, True),
    ("Mocap_Zumbi_Morder", os.path.join(K, "zombie_bite.glb"), UE, False, True),
    ("Mocap_Zumbi_Levantar", os.path.join(K, "zombie_spawn.glb"), UE, False, False),
    ("Mocap_Zumbi_Andar_100STYLE", os.path.join(K, "zombie_fw.glb"), UE, True, True),
    ("Mocap_Zumbi_Idle_100STYLE", os.path.join(K, "zombie_id.glb"), UE, True, True),
    ("Mocap_Zumbi_Correr_100STYLE", os.path.join(K, "zombie_fr.glb"), UE, True, True),
]
# so algumas: blender ... --python retarget_mocap.py -- Mocap_Andar_A Mocap_Andar_B (sem FBX, so GIFs)
SO = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


# correcoes de postura (graus, em volta do eixo lateral do personagem; + = dobra para frente / olha para baixo).
# O agachado da captura curva muito as costas e olha para o chao: endireita o peito e levanta a cabeca.
CORRECOES = {
    "Mocap_Andar": {"Neck": -4, "Head": -7},
    "Mocap_Agachado": {"Chest": -7, "UpperChest": -9, "Neck": -10, "Head": -12, "LeftShoulder": -5, "RightShoulder": -5},
}


def log(*a):
    print("[mocap]", *a, flush=True)


def importar(caminho):
    antes = set(bpy.data.objects)
    if caminho.lower().endswith(".glb"):
        bpy.ops.import_scene.gltf(filepath=caminho)
    else:
        bpy.ops.import_scene.fbx(filepath=caminho)
    novos = [o for o in bpy.data.objects if o not in antes]
    src = next(o for o in novos if o.type == "ARMATURE")
    for o in novos:
        if o.type == "MESH":
            o.hide_render = True
            o.hide_set(True)
    return src, novos


def rot3(m):
    r = m.to_3x3()
    r.normalize()
    return r


def retarget(dst, src, mapa, nome, loop, no_lugar):
    sc = bpy.context.scene
    act_src = src.animation_data.action
    f0, f1 = act_src.frame_range
    fps_src = sc.render.fps / sc.render.fps_base
    dur = (f1 - f0) / fps_src
    nf = max(2, int(round(dur * FPS)))

    # repouso: frente da captura (calcanhar -> ponta do pe) alinhada com a nossa (-Y)
    def p_rest(o, b):
        return o.matrix_world @ o.data.bones[b].head_local
    inv = {v: k for k, v in mapa.items()}
    fr = p_rest(src, inv["LeftToes"]) - p_rest(src, inv["LeftFoot"])
    fr.z = 0
    ang = Vector((fr.x, fr.y)).angle_signed(Vector((0, -1)))
    src.matrix_world = Matrix.Rotation(-ang, 4, 'Z') @ src.matrix_world
    bpy.context.view_layer.update()

    # correcao de repouso por osso
    C = {}
    delta = DELTA if mapa is UE else set()
    for s, d in mapa.items():
        Rs = rot3(src.matrix_world @ src.data.bones[s].matrix_local)
        Rd = rot3(dst.matrix_world @ dst.data.bones[d].matrix_local)
        if d in delta:
            C[d] = Rs.inverted() @ Rd          # posado = (Ps * Rs^-1) * Rd: so o movimento desde o repouso
            continue
        ys = Rs.col[1].normalized()
        yd = Rd.col[1].normalized()
        Rd2 = yd.rotation_difference(ys).to_matrix() @ Rd
        C[d] = Rs.inverted() @ Rd2
    h_src = p_rest(src, inv["Hips"]).z
    h_dst = (dst.matrix_world @ dst.data.bones["Hips"].head_local).z
    esc = h_dst / max(h_src, 1e-4)

    def tempo_src(t):
        return f0 + t * fps_src

    # deslocamento do quadril (para tirar o andar para frente nas animacoes em loop)
    def quadril(t):
        sc.frame_set(int(math.floor(tempo_src(t))), subframe=tempo_src(t) % 1.0)
        return src.matrix_world @ src.pose.bones[inv["Hips"]].head
    q0, q1 = quadril(0.0), quadril(dur)
    deriva = (q1 - q0)
    deriva.z = 0
    vel = deriva.length / max(dur, 1e-4)

    dst.animation_data_create()
    act = bpy.data.actions.new(nome)
    act.use_fake_user = True
    dst.animation_data.action = act
    ordem = [b for b in dst.pose.bones]
    ordem.sort(key=lambda pb: len(pb.parent_recursive))
    mapeados = set(mapa.values())
    Wd = rot3(dst.matrix_world).inverted()
    for k in range(nf + 1):
        t = (k % nf) * dur / nf if loop else k * dur / nf
        sc.frame_set(int(math.floor(tempo_src(t))), subframe=tempo_src(t) % 1.0)
        poses = {d: rot3(src.matrix_world @ src.pose.bones[s].matrix) for s, d in mapa.items()}
        hip = src.matrix_world @ src.pose.bones[inv["Hips"]].head
        if no_lugar:
            hip = hip - deriva * (t / dur) - Vector((q0.x, q0.y, 0))
        else:
            hip = hip - Vector((q0.x, q0.y, 0))
        hip = Vector((hip.x * esc, hip.y * esc, hip.z * esc))
        for pb in ordem:
            pb.rotation_mode = 'QUATERNION'
            pb.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()
        for pb in ordem:
            if pb.name not in mapeados:
                continue
            R = Wd @ (poses[pb.name] @ C[pb.name])
            pos = pb.matrix.translation.copy()
            if pb.name == "Hips":
                pos = dst.matrix_world.inverted() @ hip
            pb.matrix = Matrix.Translation(pos) @ R.to_4x4()
            bpy.context.view_layer.update()
        corr = next((c for pre, c in CORRECOES.items() if nome.startswith(pre)), None)
        if corr:
            # gira cada osso em volta do eixo lateral, na posicao dele (o filho acompanha)
            eixo = (dst.matrix_world.inverted().to_3x3() @ Vector((1, 0, 0))).normalized()
            # entrar/sair do agachado: a correcao so entra conforme o corpo abaixa (em pe a cabeca nao levanta antes)
            peso = 1.0
            if "Entrar" in nome or "Sair" in nome:
                peso = max(0.0, min(1.0, (h_dst - hip.z) / 0.30))
            for pb in ordem:
                g = corr.get(pb.name)
                if not g:
                    continue
                h = pb.matrix.translation.copy()
                R = Matrix.Rotation(math.radians(g * peso), 4, eixo)
                pb.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
                bpy.context.view_layer.update()
        for pb in ordem:
            pb.keyframe_insert("rotation_quaternion", frame=k, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=k, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, nf
    log("%-24s %3d quadros (%.2f s) | velocidade da captura %.2f m/s%s" % (
        nome, nf, dur, vel * esc, " (no lugar)" if no_lugar else ""))
    return act, vel * esc


def main():
    dst = bpy.data.objects["Armature"]
    sc = bpy.context.scene
    feitas = []
    for nome, arq, mapa, loop, lugar in CLIPS:
        if SO and nome not in SO:
            continue
        if not os.path.exists(arq):
            log("FALTA", arq)
            continue
        fps_antes = sc.render.fps
        src, novos = importar(arq)
        act, v = retarget(dst, src, mapa, nome, loop, lugar)
        feitas.append((act, v))
        for o in novos:
            bpy.data.objects.remove(o, do_unlink=True)
        sc.render.fps = FPS
        sc.render.fps_base = 1.0
    sc.render.fps = FPS

    # ---- GIFs no nosso boneco
    sc2 = G.setup_scene()
    listras = G.make_stripes()
    cam = sc2.camera
    cam.location = Vector((2.6, -3.2, 1.7))
    cam.rotation_euler = (Vector((0, 0, 0.8)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    for act, v in feitas:
        reps = 1 if act.frame_end > 60 else (3 if act.frame_end < 30 else 2)
        q = G.render_sequence(sc2, dst, act.name.lower(), [(act.name, reps)], listras, 0.0)
        G.write_gif(os.path.join(ROOT, "GIFs", act.name + ".gif"), q, FPS / G.STEP)

    if SO:
        # previa: tambem uma foto de lado (ortografica) no meio de cada animacao, para conferir a postura
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = 2.3
        cam.location = Vector((4.0, 0.0, 1.0))
        cam.rotation_euler = (Vector((0, 0, 1.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        for o in listras:
            o.hide_render = True
        for act, v in feitas:
            dst.animation_data.action = act
            sc2.frame_set(int(act.frame_end * 0.25))
            sc2.render.filepath = os.path.join(ROOT, "Referencia", "comparar", act.name + "_lado.png")
            bpy.ops.render.render(write_still=True)
        return                          # previa: nao mexe no FBX
    # ---- FBX so com o esqueleto e as actions Mocap_*
    guardar = {a.name for a, _ in feitas}
    for a in [a for a in bpy.data.actions if a.name not in guardar]:
        bpy.data.actions.remove(a)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    dst.select_set(True)
    bpy.context.view_layer.objects.active = dst
    dst.animation_data.action = None
    for pb in dst.pose.bones:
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
