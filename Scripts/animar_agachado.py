"""Gerar com blender -b Blender/PersonagemBase.blend --python Scripts/animar_agachado.py."""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Scripts"))
import animar_locomocao as loco

PERIODO = 1.0                      # passos curtos e mais frequentes (agachado tatico)
VELOCIDADE = .72
MARCHA = dict(loco.WALK, T=PERIODO, sf=.63, S=VELOCIDADE * PERIODO * .63,
              strike=-5, off=13, off_start=.49, c1=(0, .015, .063), c2=(0, -.025, .05))


def pose(rig, t, andar):
    p = loco.LPose()
    loco.I.base_pose(p)
    fase = 2 * math.pi * t / (PERIODO if andar else 2.8)
    # agachado tatico (referencia: "combat glide"): quadril baixo, tronco quase reto, o corpo "flutua"
    # (quase nada de sobe e desce nem de balanco), cabeca nivelada
    lateral = .015 * math.sin(fase) if andar else .002 * math.sin(fase)
    altura = -.235 + (.005 * math.cos(2 * fase) if andar else .003 * math.sin(fase))
    p.loc("Hips", (lateral, .06, altura))
    for osso, angulo in (("Hips", 10), ("Spine", 3), ("Chest", 1), ("Neck", -9), ("Head", -4)):
        p.add(osso, 'X', angulo)
    p.add("Chest", 'X', .5 * math.sin(fase))
    for lado, sinal in loco.SIDES:
        if andar:
            p.leg(lado, *loco.cycle_leg(rig, lado, t, MARCHA))
        else:
            tornozelo = rig.feet[lado]["ankle"].copy()
            tornozelo.y -= .045 * sinal
            p.leg(lado, tornozelo, Matrix.Identity(3), Matrix.Identity(3))
        balanco = sinal * math.cos(fase) if andar else 0
        p.add(lado + "UpperArm", 'X', -8 + 3 * balanco)        # bracos quietos, perto do corpo
        p.add(lado + "LowerArm", 'X', -55 + 2 * balanco)
    return p


arm = bpy.data.objects["Armature"]
bpy.context.scene.render.fps = loco.FPS
rig = loco.Rig(arm)
order = loco.I.bone_order(arm)
for nome, tempo, andar in [("Agachado_Idle", 2.8, False), ("Agachado_Andar", PERIODO, True)]:
    loco.build_action(rig, nome, tempo, (lambda a: (lambda t: pose(rig, t, a)))(andar), order, True)
# previa (GIF) antes de limpar a cena
import gerar_gifs as G
sc = G.setup_scene()
listras = G.make_stripes()
q = G.render_sequence(sc, arm, "agachado", [("Agachado_Idle", 1), ("Agachado_Andar", 3)], listras, 0.4)
G.write_gif(str(ROOT / "GIFs" / "Agachado.gif"), q, loco.FPS / G.STEP)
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
fbx = ROOT / "Export/PersonagemBase_Agachado.fbx"     # copiar para Assets/PersonagemBase/Animacoes ao aprovar
bpy.ops.export_scene.fbx(filepath=str(fbx), use_selection=True, object_types={'ARMATURE'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False,
    bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True, bake_anim_simplify_factor=.25)
