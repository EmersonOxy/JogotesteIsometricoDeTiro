# -*- coding: utf-8 -*-
"""
Poses de "virar" do PersonagemBase, usadas numa CAMADA ADITIVA da Unity para o tronco
anunciar a nova direcao antes do corpo terminar de girar (em vez de girar seco).

Referencias: a cabeca lidera a virada; quadril e ombros torcem; uma leve inclinacao para dentro
da curva, maior na parte de baixo da coluna; reduzir a inclinacao para nao exagerar.

  Virar_Neutro    - sem mudanca (referencia)
  Virar_Esquerda  - quadro 0 neutro, quadros 1-10 virado para a esquerda
  Virar_Direita   - quadro 0 neutro, quadros 1-10 virado para a direita
  Virar_Demo      - so para o GIF: neutro -> esquerda -> neutro -> direita -> neutro

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_virar.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Virar.fbx")
FPS = 30


def log(*a):
    print("[virar]", *a, flush=True)


def pose_virar(lado):
    """lado: +1 = esquerda, -1 = direita, 0 = neutro (valores ja suavizados)."""
    L = Lc.LPose()
    I.base_pose(L)
    s = lado
    # torcao: cabeca lidera, ombros e quadril acompanham (menos embaixo)
    L.add("Hips", 'Z', 4 * s)
    L.add("Spine", 'Z', 5 * s)
    L.add("Chest", 'Z', 6 * s)
    L.add("UpperChest", 'Z', 8 * s)
    L.add("Neck", 'Z', 22 * s)
    # inclinacao para dentro da curva (maior na parte de baixo da coluna, reduzida)
    L.add("Hips", 'Y', 2.0 * s)
    L.add("Spine", 'Y', 2.5 * s)
    L.add("Chest", 'Y', 1.0 * s)
    L.add("Neck", 'Y', -2.0 * s)          # cabeca se mantem mais reta
    return L


def construir(rig, order, nome, fn, quadros):
    arm = rig.arm
    act = bpy.data.actions.get(nome)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(nome)
    act.use_fake_user = True
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    for f in range(quadros + 1):
        Lc.apply_lpose(rig, fn(f), order)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
        arm["chao"] = 0.0
        arm.keyframe_insert('["chao"]', frame=f)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, quadros
    log("%-15s %d quadros" % (nome, quadros))


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    construir(rig, order, "Virar_Neutro", lambda f: pose_virar(0.0), 10)
    construir(rig, order, "Virar_Esquerda", lambda f: pose_virar(0.0 if f == 0 else 1.0), 10)
    construir(rig, order, "Virar_Direita", lambda f: pose_virar(0.0 if f == 0 else -1.0), 10)

    def demo(f):
        t = f / FPS
        u = (t % 3.0) / 3.0
        lado = math.sin(2 * math.pi * u)                       # esquerda, volta, direita, volta
        lado = math.copysign(abs(lado) ** 0.8, lado)
        return pose_virar(lado)
    construir(rig, order, "Virar_Demo", demo, 90)

    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    log("FBX:", FBX_OUT)
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True)
    log("blend salvo")


if __name__ == "__main__":
    main()
