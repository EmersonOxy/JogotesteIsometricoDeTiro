# -*- coding: utf-8 -*-
"""
Mede as articulacoes dos bracos nas animacoes (para caber nos limites dos musculos do Humanoid da Unity):
  - torcao do braco (em volta do proprio eixo, em relacao ao ombro)       Unity: +-90
  - antebraco: torcao +-90; cotovelo dobra so como dobradica (cotovelo_lado deve ser ~0)
  - punho: flexao +-80, in-out +-40, sem torcao

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/medir_bracos.py -- Acao1 Acao2 ...
"""
import bpy
import math
import sys

from mathutils import Quaternion, Vector


def decompor(rel, eixo_a, eixo_b):
    """rel em espaco local do pai (relativo ao repouso). Torcao em volta do Y local; o resto (dobra)
    separado nos componentes sobre eixo_a e eixo_b (locais). Graus."""
    q = rel.to_quaternion()
    tw = Quaternion((q.w, 0.0, q.y, 0.0))
    if tw.magnitude < 1e-8:
        tw = Quaternion()
    tw.normalize()
    sw = q @ tw.inverted()
    ang_tw = math.degrees(2 * math.atan2(abs(tw.y), abs(tw.w)))
    eixo, ang = sw.to_axis_angle()
    ang = math.degrees(ang)
    if ang > 180:
        ang = 360 - ang
    return ang_tw, abs(ang * eixo.dot(eixo_a)), abs(ang * eixo.dot(eixo_b))


def relativo(arm, filho, pai):
    """Rotacao do filho relativa ao pai, comparada com o repouso, no espaco local do PAI (repouso)."""
    b, bp = arm.data.bones[filho], arm.data.bones[pai]
    W = arm.pose.bones[filho].matrix.to_3x3()
    Wp = arm.pose.bones[pai].matrix.to_3x3()
    R = b.matrix_local.to_3x3()
    Rp = bp.matrix_local.to_3x3()
    rel_mundo_rep = (Wp.transposed() @ W) @ (Rp.transposed() @ R).transposed()     # no local do pai
    return rel_mundo_rep


def local(arm, osso, v):
    return (arm.data.bones[osso].matrix_local.to_3x3().transposed() @ Vector(v)).normalized()


def medir(arm, acao):
    act = bpy.data.actions[acao]
    arm.animation_data.action = act
    pior = {}
    for f in range(int(act.frame_start), int(act.frame_end) + 1):
        bpy.context.scene.frame_set(f)
        for side in ("Right", "Left"):
            s = 1 if side == "Right" else -1
            # cotovelo: dobradica = Z do mundo na pose T (no local do braco); punho: flexao = Y do mundo, in-out = Z do mundo
            dob = local(arm, side + "UpperArm", (0, 0, s))
            outro = local(arm, side + "UpperArm", (0, 1, 0))
            tb, _, _ = decompor(relativo(arm, side + "UpperArm", side + "Shoulder"), Vector((1, 0, 0)), Vector((0, 0, 1)))
            tf, dob_ok, dob_lado = decompor(relativo(arm, side + "LowerArm", side + "UpperArm"), dob, outro)
            flex = local(arm, side + "LowerArm", (0, 1, 0))
            inout = local(arm, side + "LowerArm", (0, 0, 1))
            th, fl, io = decompor(relativo(arm, side + "Hand", side + "LowerArm"), flex, inout)
            for k, v in (("braco_torcao", tb), ("antebraco_torcao", tf), ("cotovelo_dobra", dob_ok), ("cotovelo_lado", dob_lado),
                         ("punho_torcao", th), ("punho_flexao", fl), ("punho_inout", io)):
                chave = side[0] + "_" + k
                if v > pior.get(chave, (-1, 0))[0]:
                    pior[chave] = (v, f)
    ordem = ["braco_torcao", "antebraco_torcao", "cotovelo_dobra", "cotovelo_lado", "punho_torcao", "punho_flexao", "punho_inout"]
    for side in ("R", "L"):
        print("MEDIDA %-20s %s | %s" % (acao, side, " | ".join(
            "%s %.0f (q%d)" % (k, pior[side + "_" + k][0], pior[side + "_" + k][1]) for k in ordem)), flush=True)


def main():
    arm = bpy.data.objects["Armature"]
    acoes = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [a.name for a in bpy.data.actions if a.name.startswith("Pistola_")]
    for a in acoes:
        if a in bpy.data.actions:
            medir(arm, a)


main()
