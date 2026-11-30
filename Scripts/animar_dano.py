# -*- coding: utf-8 -*-
"""
Reacoes de dano do PersonagemBase, feitas para uma CAMADA ADITIVA na Unity
(somam-se ao que estiver tocando: ataque, idle, andar...). Por isso o primeiro e o ultimo
quadro sao exatamente a pose do idle (pose de referencia da camada aditiva).

  Dano_Fraco  - so o tronco vai um pouco para tras e volta (0.45 s)
  Dano_Forte  - o corpo todo sofre: tranco para tras, tremida, se curva e os joelhos cedem (0.9 s)

Referencias: golpe fraco = pouca amplitude e pouca vibracao; golpe forte = mais amplitude,
mais vibracao e recuperacao mais lenta (~0.7 s ou mais).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_dano.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
from animar_ataques import track, feet_idle

ROOT = r"D:\PersonagemBase"
FBX_DANO = os.path.join(ROOT, "Export", "PersonagemBase_Dano.fbx")
FPS = 30
V0 = Vector((0, 0, 0))


def log(*a):
    print("[dano]", *a, flush=True)


# ------------------------------------------------------------------ dano fraco

T_FRACO = 0.45


def make_fraco(rig):
    spine = [(0.0, 0.0, ""), (0.06, -9.0, "out"), (0.16, -6.5, "lin"), (0.30, 1.5, "io"), (T_FRACO, 0.0, "io")]
    chest = [(0.0, 0.0, ""), (0.06, -6.0, "out"), (0.18, -4.0, "lin"), (0.32, 1.0, "io"), (T_FRACO, 0.0, "io")]
    neck = [(0.0, 0.0, ""), (0.05, -2.0, "out"), (0.10, -9.0, "out"), (0.22, -2.0, "io"), (0.34, 1.5, "io"),
            (T_FRACO, 0.0, "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        L.add("Spine", 'X', track(spine, t))
        L.add("Chest", 'X', track(chest, t))
        L.add("Neck", 'X', track(neck, t))
        feet_idle(rig, L)
        return L
    return fn


# ------------------------------------------------------------------ dano forte

T_FORTE = 0.90


def make_forte(rig):
    # tranco para tras (0-0.07), curva-se e os joelhos cedem (ate 0.35), recupera devagar
    hips_loc = [(0.0, V0, ""), (0.07, Vector((0, 0.06, -0.03)), "out"), (0.35, Vector((0, 0.08, -0.10)), "io"),
                (0.55, Vector((0, 0.06, -0.08)), "lin"), (T_FORTE, V0, "io")]
    hips_x = [(0.0, 0.0, ""), (0.07, -4.0, "out"), (0.35, 7.0, "io"), (0.55, 6.0, "lin"), (T_FORTE, 0.0, "io")]
    hips_z = [(0.0, 0.0, ""), (0.07, 5.0, "out"), (0.30, -3.0, "io"), (T_FORTE, 0.0, "io")]
    spine = [(0.0, 0.0, ""), (0.07, -12.0, "out"), (0.35, 16.0, "io"), (0.55, 13.0, "lin"), (T_FORTE, 0.0, "io")]
    chest = [(0.0, 0.0, ""), (0.07, -8.0, "out"), (0.35, 10.0, "io"), (0.55, 8.0, "lin"), (T_FORTE, 0.0, "io")]
    upper = [(0.0, 0.0, ""), (0.07, -6.0, "out"), (0.35, 6.0, "io"), (0.55, 5.0, "lin"), (T_FORTE, 0.0, "io")]
    neck = [(0.0, 0.0, ""), (0.05, -4.0, "out"), (0.10, -15.0, "out"), (0.35, 12.0, "io"), (0.55, 10.0, "lin"),
            (T_FORTE, 0.0, "io")]
    # bracos: sao jogados no impacto e depois se fecham na barriga
    arm_x = [(0.0, 0.0, ""), (0.07, -12.0, "out"), (0.35, -25.0, "io"), (0.55, -22.0, "lin"), (T_FORTE, 0.0, "io")]
    arm_y = [(0.0, 0.0, ""), (0.07, -12.0, "out"), (0.35, 6.0, "io"), (0.55, 5.0, "lin"), (T_FORTE, 0.0, "io")]
    fore_x = [(0.0, 0.0, ""), (0.07, -10.0, "out"), (0.35, -55.0, "io"), (0.55, -50.0, "lin"), (T_FORTE, 0.0, "io")]

    def tremor(t):
        """tremida rapida que diminui (golpe forte = mais vibracao)"""
        if t < 0.07 or t > 0.45:
            return 0.0
        x = (t - 0.07) / 0.38
        return math.sin(2 * math.pi * 11 * (t - 0.07)) * (1 - x) ** 2

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        L.loc("Hips", track(hips_loc, t))
        L.add("Hips", 'X', track(hips_x, t))
        L.add("Hips", 'Z', track(hips_z, t))
        tr = tremor(t)
        L.add("Spine", 'X', track(spine, t) + 2.5 * tr)
        L.add("Chest", 'X', track(chest, t) + 1.5 * tr)
        L.add("UpperChest", 'X', track(upper, t))
        L.add("Neck", 'X', track(neck, t) - 3.0 * tr)
        for side, sg in Lc.SIDES:
            L.add(side + "UpperArm", 'X', track(arm_x, t))
            L.add(side + "UpperArm", 'Y', sg * track(arm_y, t))
            L.add(side + "LowerArm", 'X', track(fore_x, t) + 4.0 * tr)
        feet_idle(rig, L)
        return L
    return fn


ANIMS = [
    ("Dano_Fraco", T_FRACO, make_fraco),
    ("Dano_Forte", T_FORTE, make_forte),
]


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    for name, T, mk in ANIMS:
        Lc.build_action(rig, name, T, mk(rig), order, loop=False)

    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.fbx(
        filepath=FBX_DANO, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    log("FBX de dano:", FBX_DANO)
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True)
    log("blend salvo")


if __name__ == "__main__":
    main()
