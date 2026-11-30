# -*- coding: utf-8 -*-
"""
Cria 3 animacoes de idle no esqueleto do PersonagemBase:
  Idle_Padrao      - parado respirando, bracos se movendo bem devagar e bem pouco (6 s)
  Idle_OlharLados  - respira e olha para a esquerda e para a direita (8 s)
  Idle_BalancarPe  - peso na perna esquerda, bate o pe direito no chao (6 s)

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_idles.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

ROOT = r"D:\PersonagemBase"
FBX_ANIM = os.path.join(ROOT, "Export", "PersonagemBase_Idles.fbx")
VIDEO_DIR = os.path.join(ROOT, "Blender", "Previews")
FPS = 30
SIDES = (("Left", 1), ("Right", -1))


def log(*a):
    print("[idle]", *a, flush=True)


# ------------------------------------------------------------------ curvas auxiliares

def wave(t, period, phase=0.0):
    return math.sin(2 * math.pi * t / period + phase)


def breath(t, period):
    """0 = expirado, 1 = inspirado (curva suave)."""
    return 0.5 - 0.5 * math.cos(2 * math.pi * t / period)


def smooth_keys(keys, t):
    """Interpolacao suave (smoothstep) entre chaves (tempo, valor)."""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t0 <= t <= t1:
            u = (t - t0) / (t1 - t0)
            u = u * u * (3 - 2 * u)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


# ------------------------------------------------------------------ poses

class Pose:
    def __init__(self):
        self.rot = {}

    def add(self, bone, axis, deg):
        if abs(deg) > 1e-6:
            self.rot.setdefault(bone, []).append((axis, deg))


def base_pose(P):
    """Pose relaxada: bracos ao lado do corpo, cotovelos levemente dobrados."""
    for side, s in SIDES:
        P.add(side + "Shoulder", 'Y', s * 4)
        P.add(side + "UpperArm", 'Y', s * 74)
        P.add(side + "UpperArm", 'X', -3)
        P.add(side + "LowerArm", 'X', -14)
        P.add(side + "Hand", 'X', -4)
    P.add("Head", 'X', 3)


def breathing(P, t, period, arm_period, amp=1.0):
    b = breath(t, period)
    P.add("Spine", 'X', -0.5 * b * amp)
    P.add("Chest", 'X', -0.8 * b * amp)
    P.add("UpperChest", 'X', -1.0 * b * amp)
    P.add("Neck", 'X', 1.3 * b * amp)          # compensa para a cabeca ficar estavel
    P.add("Head", 'X', 0.8 * b * amp)
    for side, s in SIDES:
        ph = 0.0 if s > 0 else 1.1
        P.add(side + "Shoulder", 'Y', -s * 1.4 * b * amp)                         # ombros sobem ao inspirar
        # bracos: bem devagar e bem pouco
        P.add(side + "UpperArm", 'X', 1.0 * wave(t, arm_period, ph))
        P.add(side + "UpperArm", 'Y', s * 0.7 * wave(t, arm_period, ph + 1.3))
        P.add(side + "LowerArm", 'X', -1.2 * (0.5 - 0.5 * math.cos(2 * math.pi * t / arm_period + ph + 0.6)))


def idle_padrao(t):
    P = Pose()
    base_pose(P)
    breathing(P, t, period=3.0, arm_period=6.0)
    return P


def idle_olhar(t):
    P = Pose()
    base_pose(P)
    breathing(P, t, period=4.0, arm_period=8.0)
    yaw = smooth_keys([(0.0, 0), (1.2, 0), (2.2, 38), (3.4, 38), (4.3, 0), (4.9, 0),
                       (5.9, -34), (7.0, -34), (8.0, 0)], t)
    look = abs(yaw) / 38.0
    P.add("UpperChest", 'Z', yaw * 0.12)
    P.add("Neck", 'Z', yaw * 0.38)
    P.add("Head", 'Z', yaw * 0.50)
    P.add("Head", 'X', 2.0 * look)             # leve inclinacao para baixo ao olhar para o lado
    return P


def idle_pe(t):
    P = Pose()
    base_pose(P)
    breathing(P, t, period=3.0, arm_period=6.0)
    # peso na perna esquerda; perna direita relaxada e levemente dobrada
    P.add("RightUpperLeg", 'X', -12)
    P.add("RightLowerLeg", 'X', 24)
    P.add("RightFoot", 'X', -12)
    P.add("Spine", 'Y', -1.0)
    P.add("UpperChest", 'Y', 0.8)
    # 4 batidas do pe (ponta sobe e desce) e depois descansa
    tap = 0.5 - 0.5 * math.cos(2 * math.pi * (t - 0.8) / 0.6) if 0.8 <= t <= 3.2 else 0.0
    P.add("RightFoot", 'X', -22 * tap)
    P.add("RightToes", 'X', 8 * tap)
    return P


ANIMS = [
    ("Idle_Padrao", 6.0, idle_padrao),
    ("Idle_OlharLados", 8.0, idle_olhar),
    ("Idle_BalancarPe", 6.0, idle_pe),
]


# ------------------------------------------------------------------ aplicacao no esqueleto

def bone_order(arm):
    def depth(pb):
        d = 0
        while pb.parent:
            pb = pb.parent
            d += 1
        return d
    return sorted(arm.pose.bones, key=depth)


def apply_pose(arm, P, order):
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for pb in order:
        for axis, deg in P.rot.get(pb.name, []):
            h = pb.head.copy()
            R = Matrix.Rotation(math.radians(deg), 4, axis)
            pb.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
            bpy.context.view_layer.update()


def build_action(arm, name, length, fn, order, step=2):
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    frames = int(round(length * FPS))
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    for f in list(range(0, frames, step)) + [frames]:
        t = (f % frames) / FPS            # ultimo quadro = primeiro (loop perfeito)
        apply_pose(arm, fn(t), order)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%s: %d quadros (%.1f s)" % (name, frames, length))
    return act


# ------------------------------------------------------------------ preview em video

def render_videos(arm, actions):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.fps = FPS
    sc.render.resolution_x = sc.render.resolution_y = 540
    sc.render.resolution_percentage = 100
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'MATERIAL'
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    try:
        sc.render.image_settings.media_type = 'VIDEO'
    except Exception:
        pass
    sc.render.image_settings.file_format = 'FFMPEG'
    sc.render.ffmpeg.format = 'MPEG4'
    sc.render.ffmpeg.codec = 'H264'
    sc.render.ffmpeg.constant_rate_factor = 'HIGH'
    cam = bpy.data.objects.new("VidCam", bpy.data.cameras.new("VidCam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 50
    target = Vector((0, 0, 1.0))
    cam.location = Vector((1.9, -3.1, 2.3))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    for act in actions:
        arm.animation_data.action = act
        sc.frame_start, sc.frame_end = int(act.frame_start), int(act.frame_end) - 1
        sc.render.filepath = os.path.join(VIDEO_DIR, act.name + ".mp4")
        bpy.ops.render.render(animation=True)
        log("video:", sc.render.filepath)
    bpy.data.objects.remove(cam)


def contact_sheet(arm, actions):
    """Imagens de conferencia: quadros-chave de cada idle lado a lado."""
    sc = bpy.context.scene
    try:
        sc.render.image_settings.media_type = 'IMAGE'
    except Exception:
        pass
    sc.render.image_settings.file_format = 'PNG'
    sc.render.resolution_x = sc.render.resolution_y = 400
    sc.render.resolution_percentage = 100
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.color_type = 'MATERIAL'
    cam = bpy.data.objects.new("SheetCam", bpy.data.cameras.new("SheetCam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = Vector((1.2, -2.6, 1.45))
    cam.rotation_euler = (Vector((0, 0, 1.05)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    import numpy as np
    sheets = {"Idle_Padrao": [0, 45, 90, 135], "Idle_OlharLados": [0, 80, 140, 195],
              "Idle_BalancarPe": [0, 33, 42, 120]}
    rows = []
    for act in actions:
        arm.animation_data.action = act
        imgs = []
        for f in sheets[act.name]:
            sc.frame_set(f)
            p = os.path.join(VIDEO_DIR, "_tmp_%d.png" % f)
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            im = bpy.data.images.load(p)
            imgs.append(np.array(im.pixels[:], np.float32).reshape(400, 400, 4))
            bpy.data.images.remove(im)
            os.remove(p)
        rows.append(np.concatenate(imgs, axis=1))
    big = np.concatenate(rows[::-1], axis=0)      # pixels do Blender sao de baixo para cima
    out = bpy.data.images.new("sheet", big.shape[1], big.shape[0])
    out.pixels.foreach_set(big.ravel())
    out.filepath_raw = os.path.join(VIDEO_DIR, "idles_quadros.png")
    out.file_format = 'PNG'
    out.save()
    bpy.data.images.remove(out)
    bpy.data.objects.remove(cam)
    log("folha de quadros:", os.path.join(VIDEO_DIR, "idles_quadros.png"))


# ------------------------------------------------------------------ main

def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    order = bone_order(arm)
    actions = [build_action(arm, n, L, fn, order) for n, L, fn in ANIMS]

    # export: somente o esqueleto + animacoes (cada action vira um clip na Unity)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    # modelo (sem animacao) com as MESMAS configuracoes do FBX de animacoes
    for o in bpy.context.scene.objects:
        o.select_set(o.type in {'ARMATURE', 'MESH'} and (o == arm or o.parent == arm))
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(ROOT, "Export", "PersonagemBase.fbx"), use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', bake_anim=False)
    log("FBX do modelo reexportado")
    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    # "Apply Transform" (bake_space_transform) quebra animacoes de esqueleto no exportador FBX
    bpy.ops.export_scene.fbx(
        filepath=FBX_ANIM, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL',
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)   # sem chaves no objeto Armature (a Unity deitava o esqueleto)
    log("FBX de animacoes:", FBX_ANIM)

    contact_sheet(arm, actions)
    if "--sem-video" not in sys.argv:
        render_videos(arm, actions)

    arm.animation_data.action = actions[0]
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, int(actions[0].frame_end)
    bpy.context.scene.frame_set(0)
    for o in [o for o in bpy.data.objects if o.type == 'CAMERA']:
        bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True)
    log("blend salvo com as 3 actions")


if __name__ == "__main__":
    main()
