# -*- coding: utf-8 -*-
"""
Procura a melhor posicao do rifle para uma pose (mirar ou pronto): testa combinacoes de posicao do rifle,
giro do corpo e cotovelo direito, monta a pose (IK dos dois bracos) e mede:
  - quanto o rifle entra no corpo (tronco, quadril, cabeca, bracos, antebracos, coxas; sem as maos)
  - quanto os bracos esticam e se a mao direita alcanca o punho do rifle
Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/buscar_pose_rifle.py -- mirar|pronto
"""
import bpy
import itertools
import math
import os
import sys

from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
import animar_rifle as AR
from animar_pistola import Pistola, rot_pistola, pes_parado

PARTES = ["Corpo_Torso", "Corpo_Quadril", "Corpo_Cabeca", "Corpo_Bracos", "Corpo_Antebracos", "Corpo_Coxas"]
V = lambda x, y, z: Vector((x, y, z))


def carregar_rifle():
    with bpy.data.libraries.load(AR.os.path.join(AR.ROOT, "Blender", "Rifle.blend"), link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith("Rifle")]
    for o in dst.objects:
        bpy.context.scene.collection.objects.link(o)
    return bpy.data.objects["Rifle"]


def penetracao(rif):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in rif.children:
        if o.type == 'MESH' and o.name in ("Rifle_Raiz", "Rifle_Ferrolho"):
            M = o.matrix_world
            pts += [M @ v.co for v in o.evaluated_get(dg).data.vertices]
    pior, onde = 0.0, ""
    for nome in PARTES:
        o = bpy.data.objects.get(nome)
        bvh = BVHTree.FromObject(o, dg)
        for p in pts[::2]:
            loc, nrm, _, dist = bvh.find_nearest(p, 0.2)
            if loc is not None:
                d = (p - loc).dot(nrm)
                if d < -pior:
                    pior, onde = -d, nome.replace("Corpo_", "")
    return pior, onde


def montar(rig, pis, rf, rif, cand, modo):
    L = AR.base_pose_sem_bracos()
    L.loc("Hips", V(0, 0.01, -0.03))
    if modo == "mirar":
        AR.tronco_mira(L, giro=cand["giro"], cabeca=cand["cabeca"])
        pes_parado(rig, L, 0.12, 0.10)
    else:
        AR.tronco_pronto(L, giro=cand["giro"])
        pes_parado(rig, L, 0.06, 0.06)
    Dp = pis.delta_peito(L)
    O_ = cand["O"]
    Rr = rot_pistola(cand["F"], V(0, 0, 1))
    pis.ultimo_giro = {}
    rf.mao_esquerda(L, O_, Rr, Dp)
    punho, R3 = rf.no_punho(O_, Rr)
    L.arm("Right", punho, pis.pole_alinhado("Right", punho, R3, cand["cot"], Dp), R3)
    L.dobradica = True
    Lc.apply_lpose(rig, L, pis.order)
    rif.matrix_world = Matrix.Translation(O_) @ Rr.to_4x4()
    bpy.context.view_layer.update()
    pb = rig.arm.pose.bones
    tot = {s: rig.arms[s]["L1"] + rig.arms[s]["L2"] for s in ("Left", "Right")}
    alc = max((pb[s + "Hand"].head - pb[s + "UpperArm"].head).length / tot[s] for s in ("Left", "Right"))
    pen, onde = penetracao(rif)
    return pen, onde, alc


def main():
    modo = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "mirar"
    arm = bpy.data.objects["Armature"]
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    pis = Pistola(arm, rig, order)
    rf = AR.Rifle(pis)
    rif = carregar_rifle()
    for pb in rif.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    res = []
    if modo == "mirar":
        grade = itertools.product([-14, -22], [-0.10, -0.13, -0.16], [-0.24, -0.29, -0.34], [1.34, 1.38],
                                  [V(-1.0, 0.2, 0.35), V(-1.0, 0.0, -0.2)])
        for giro, x, y, z, cot in grade:
            cand = dict(giro=giro, cabeca=0.0, O=V(x, y, z), F=V(0, -1, 0), cot=cot)
            pen, onde, alc = montar(rig, pis, rf, rif, cand, modo)
            res.append((pen + max(0.0, alc - 0.88) * 2.0, pen, onde, alc, giro, x, y, z, tuple(cot)))
    else:
        # coronha embaixo da axila direita (B), cano em diagonal para frente/baixo/esquerda
        COR = V(0.0, 0.2865, -0.015)            # centro da soleira no espaco do rifle
        grade = itertools.product([-14, -22], [-0.17, -0.20, -0.23], [-0.02, 0.03], [1.17, 1.22, 1.27],
                                  [V(0.35, -0.90, -0.25), V(0.45, -0.85, -0.20), V(0.28, -0.92, -0.30)])
        for giro, bx, by, bz, F in grade:
            Rr = rot_pistola(F, V(0, 0, 1))
            O_ = V(bx, by, bz) - Rr @ COR
            cand = dict(giro=giro, O=O_, F=F, cot=V(-1.0, 0.3, -0.5))
            pen, onde, alc = montar(rig, pis, rf, rif, cand, modo)
            res.append((pen + max(0.0, alc - 0.88) * 2.0, pen, onde, alc, giro, O_.x, O_.y, O_.z,
                        "coronha (%.2f, %.2f, %.2f) cano %s" % (bx, by, bz, tuple(round(c, 2) for c in F))))
    res.sort()
    for r in res[:8]:
        print("BUSCA %s | dentro %.1f cm (%s) | bracos ate %.0f%% | giro %d | O (%.2f, %.2f, %.2f) | %s" % (
            modo, r[1] * 100, r[2], r[3] * 100, r[4], r[5], r[6], r[7], r[8]), flush=True)


main()
