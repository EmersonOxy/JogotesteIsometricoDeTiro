"""Gerar com blender -b Blender/PersonagemBase.blend --python Scripts/animar_agachado.py."""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Scripts"))
import animar_locomocao as loco

PERIODO = 1.2
VELOCIDADE = .72
MARCHA = dict(loco.WALK, T=PERIODO, sf=.63, S=VELOCIDADE * PERIODO * .63,
              strike=-5, off=13, off_start=.49, c1=(0, .015, .063), c2=(0, -.025, .05))


def pose(rig, t, andar):
    p = loco.LPose()
    loco.I.base_pose(p)
    fase = 2 * math.pi * t / (PERIODO if andar else 2.8)
    lateral = .026 * math.sin(fase) if andar else .003 * math.sin(fase)
    altura = -.238 + (.012 * math.cos(2 * fase) if andar else .004 * math.sin(fase))
    p.loc("Hips", (lateral, .078, altura))
    for osso, angulo in (("Hips", 9), ("Spine", 13), ("Chest", 8), ("UpperChest", 4),
                          ("Neck", -13), ("Head", -12)):
        p.add(osso, 'X', angulo)
    p.add("Chest", 'X', 1.3 * math.sin(fase))
    for lado, sinal in loco.SIDES:
        if andar:
            p.leg(lado, *loco.cycle_leg(rig, lado, t, MARCHA))
        else:
            tornozelo = rig.feet[lado]["ankle"].copy()
            tornozelo.y -= .045 * sinal
            p.leg(lado, tornozelo, Matrix.Identity(3), Matrix.Identity(3))
        balanco = sinal * math.cos(fase) if andar else 0
        p.add(lado + "UpperArm", 'X', -9 + 10 * balanco)
        p.add(lado + "LowerArm", 'X', -60 + 7 * balanco)
    return p


arm = bpy.data.objects["Armature"]
# O arquivo original permanece intacto. Exportar somente o rig e os dois novos ciclos.
for obj in list(bpy.data.objects):
    if obj != arm:
        bpy.data.objects.remove(obj, do_unlink=True)
arm.animation_data_clear()
for act in list(bpy.data.actions):
    bpy.data.actions.remove(act)
bpy.context.scene.render.fps = loco.FPS
rig = loco.Rig(arm)
order = loco.I.bone_order(arm)
for nome, tempo, andar in [("Agachado_Idle", 2.8, False), ("Agachado_Andar", PERIODO, True)]:
    loco.build_action(rig, nome, tempo, lambda t: pose(rig, t, andar), order, True)
arm.animation_data.action = None
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
fbx = ROOT / "UnityProject/Assets/PersonagemBase/Animacoes/PersonagemBase_Agachado.fbx"
bpy.ops.export_scene.fbx(filepath=str(fbx), use_selection=True, object_types={'ARMATURE'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
    bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True, bake_anim_simplify_factor=.25)
