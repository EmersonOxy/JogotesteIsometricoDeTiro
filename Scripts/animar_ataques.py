# -*- coding: utf-8 -*-
"""
Ataques do PersonagemBase (no lugar; comecam e terminam na pose do idle, para poderem se alternar):
  Ataque_Soco   - soco direto com a mao direita (0.63 s)
  Ataque_Chute  - chute frontal com a perna direita (0.90 s)

Referencias usadas:
  - ataque = antecipacao curta + golpe muito rapido + pequena pausa no impacto + recuperacao
  - o quadril lidera a rotacao; ombro e braco vem logo depois
  - chute frontal: joelho sobe ate a altura do quadril (~90 graus), estende rapido (~0.2 s),
    recolhe e o pe volta ao chao; tronco reto e equilibrado

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_ataques.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc

ROOT = r"D:\PersonagemBase"
FBX_ATQ = os.path.join(ROOT, "Export", "PersonagemBase_Ataques.fbx")
FPS = 30


def log(*a):
    print("[ataque]", *a, flush=True)


# ------------------------------------------------------------------ curvas com chaves

def ease(x, kind):
    x = max(0.0, min(1.0, x))
    if kind == "in":           # acelera (golpe)
        return x * x * x
    if kind == "out":          # desacelera (recuperacao)
        return 1 - (1 - x) ** 3
    if kind == "lin":
        return x
    return x * x * (3 - 2 * x)   # "io"


def track(keys, t):
    """keys: [(tempo, valor, tipo_da_curva_ate_esta_chave)]. valor pode ser float ou Vector."""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0, _), (t1, v1, kind) in zip(keys, keys[1:]):
        if t <= t1:
            u = ease((t - t0) / (t1 - t0), kind)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


# ------------------------------------------------------------------ pose de referencia (idle)

class Ref:
    """Posicoes do idle (punhos, cotovelos) para os bracos sairem e voltarem exatamente dele."""

    def __init__(self, rig, order):
        L = Lc.LPose()
        I.base_pose(L)
        Lc.apply_lpose(rig, L, order)
        pb = rig.arm.pose.bones
        self.wrist, self.pole = {}, {}
        for side, s in Lc.SIDES:
            sh = pb[side + "UpperArm"].head.copy()
            el = pb[side + "LowerArm"].head.copy()
            wr = pb[side + "Hand"].head.copy()
            self.wrist[side] = wr
            self.pole[side] = (el - (sh + wr) * 0.5).normalized()
        for p in pb:
            p.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()


def feet_idle(rig, L, right=None):
    """Pes parados na posicao do idle (o direito pode ser substituido)."""
    for side, s in Lc.SIDES:
        if side == "Right" and right is not None:
            L.leg("Right", *right)
            continue
        F = rig.feet[side]
        A, R = rig.foot(side, F["ankle"].x, F["ankle"].y, 0.0, "ankle")
        L.leg(side, A, R, R)


def guard(side):
    """Punho na guarda (perto do queixo)."""
    s = 1 if side == "Left" else -1
    return Vector((s * 0.12, -0.17, 1.30))


def guard_pole(side):
    s = 1 if side == "Left" else -1
    return Vector((s * 0.6, 0.25, -1.0)).normalized()


# ------------------------------------------------------------------ soco

T_SOCO = 0.63


def make_soco(rig, ref):
    R, Lf = "Right", "Left"
    wr_r = [(0.0, ref.wrist[R], ""), (0.12, Vector((-0.13, -0.08, 1.25)), "io"),   # recolhe e arma o soco
            (0.21, Vector((-0.02, -0.66, 1.36)), "in"),                            # golpe rapido
            (0.29, Vector((-0.02, -0.68, 1.35)), "lin"),                           # pausa no impacto
            (0.42, guard(R), "out"), (T_SOCO, ref.wrist[R], "io")]
    pole_r = [(0.0, ref.pole[R], ""), (0.12, guard_pole(R), "io"),
              (0.21, Vector((-0.4, 0.0, -1.0)).normalized(), "in"),
              (0.42, guard_pole(R), "out"), (T_SOCO, ref.pole[R], "io")]
    wr_l = [(0.0, ref.wrist[Lf], ""), (0.12, guard(Lf), "io"), (0.42, guard(Lf), "lin"),
            (T_SOCO, ref.wrist[Lf], "io")]
    pole_l = [(0.0, ref.pole[Lf], ""), (0.12, guard_pole(Lf), "io"), (0.42, guard_pole(Lf), "lin"),
              (T_SOCO, ref.pole[Lf], "io")]
    # o quadril lidera, o peito vem logo atras (graus; + = ombro direito para frente)
    hips_z = [(0.0, 0.0, ""), (0.12, -6.0, "io"), (0.19, 15.0, "in"), (0.31, 12.0, "lin"), (0.60, 0.0, "io")]
    chest_z = [(0.0, 0.0, ""), (0.12, -9.0, "io"), (0.22, 17.0, "in"), (0.32, 14.0, "lin"), (0.62, 0.0, "io")]
    lean = [(0.0, 0.0, ""), (0.12, -2.0, "io"), (0.21, 7.0, "in"), (0.32, 6.0, "lin"), (0.62, 0.0, "io")]
    hip_loc = [(0.0, Vector((0, 0, 0)), ""), (0.12, Vector((0.0, 0.015, -0.02)), "io"),
               (0.21, Vector((0.0, -0.04, -0.035)), "in"), (0.32, Vector((0.0, -0.035, -0.03)), "lin"),
               (0.62, Vector((0, 0, 0)), "io")]
    heel_r = [(0.0, 0.0, ""), (0.12, 0.0, "io"), (0.21, 18.0, "in"), (0.34, 14.0, "lin"), (0.58, 0.0, "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        L.loc("Hips", track(hip_loc, t))
        hz, cz = track(hips_z, t), track(chest_z, t)
        L.add("Hips", 'Z', hz)
        L.add("Spine", 'Z', (cz - hz) * 0.4)
        L.add("UpperChest", 'Z', (cz - hz) * 0.6)
        L.add("Spine", 'X', track(lean, t))
        L.add("Neck", 'Z', -cz * 0.7)                     # cabeca continua olhando o alvo
        L.add("Neck", 'X', -track(lean, t) * 0.8)
        L.arm(R, track(wr_r, t), track(pole_r, t).normalized())
        L.arm(Lf, track(wr_l, t), track(pole_l, t).normalized())
        # pe de tras gira sobre a ponta (calcanhar sobe) acompanhando o quadril
        F = rig.feet[R]
        pitch = track(heel_r, t)
        A, Rf = rig.foot(R, F["ankle"].x, F["ankle"].y, pitch, "ball")
        feet_idle(rig, L, right=(A, Rf, Matrix.Identity(3) if pitch > 0.01 else Rf))
        return L
    return fn


# ------------------------------------------------------------------ chute

T_CHUTE = 0.90


def make_chute(rig, ref):
    R, Lf = "Right", "Left"
    F = rig.feet[R]
    ax, ay, az = F["ankle"].x, F["ankle"].y, F["ankle"].z
    chao = Vector((ax, ay, az))
    camara = Vector((ax + 0.02, -0.20, 0.50))           # joelho na altura do quadril
    impacto = Vector((ax + 0.03, -0.70, 0.80))
    ankle = [(0.0, chao, ""), (0.15, chao, "io"), (0.30, camara, "io"), (0.40, impacto, "in"),
             (0.48, impacto + Vector((0, -0.01, 0.0)), "lin"), (0.60, camara, "out"),
             (0.78, chao, "io"), (T_CHUTE, chao, "io")]
    pitch = [(0.0, 0.0, ""), (0.15, 0.0, "io"), (0.30, 25.0, "io"), (0.40, -60.0, "in"),
             (0.48, -60.0, "lin"), (0.60, 20.0, "out"), (0.78, 0.0, "io")]
    # quadril vai para cima da perna de apoio (esquerda) e inclina um pouco para tras no impacto
    hip_loc = [(0.0, Vector((0, 0, 0)), ""), (0.15, Vector((0.06, 0.0, -0.02)), "io"),
               (0.30, Vector((0.07, 0.01, -0.03)), "io"), (0.40, Vector((0.07, 0.02, -0.03)), "in"),
               (0.62, Vector((0.07, 0.01, -0.03)), "lin"), (0.80, Vector((0.02, 0.0, -0.01)), "io"),
               (T_CHUTE, Vector((0, 0, 0)), "io")]
    hips_x = [(0.0, 0.0, ""), (0.30, -4.0, "io"), (0.40, -12.0, "in"), (0.50, -11.0, "lin"),
              (0.66, -3.0, "out"), (T_CHUTE, 0.0, "io")]
    hips_z = [(0.0, 0.0, ""), (0.30, 3.0, "io"), (0.40, 8.0, "in"), (0.60, 4.0, "out"), (T_CHUTE, 0.0, "io")]
    # tronco reto e equilibrado: o peito compensa a inclinacao do quadril
    spine_x = [(0.0, 0.0, ""), (0.30, 4.0, "io"), (0.40, 10.0, "in"), (0.50, 9.0, "lin"),
               (0.66, 3.0, "out"), (T_CHUTE, 0.0, "io")]
    wr_r = [(0.0, ref.wrist[R], ""), (0.15, guard(R), "io"), (0.30, guard(R), "lin"),
            (0.40, Vector((-0.19, -0.10, 1.16)), "in"), (0.55, Vector((-0.18, -0.12, 1.18)), "lin"),
            (0.72, guard(R), "io"), (T_CHUTE, ref.wrist[R], "io")]
    wr_l = [(0.0, ref.wrist[Lf], ""), (0.15, guard(Lf), "io"), (0.72, guard(Lf), "lin"),
            (T_CHUTE, ref.wrist[Lf], "io")]
    pole_r = [(0.0, ref.pole[R], ""), (0.15, guard_pole(R), "io"), (0.30, guard_pole(R), "lin"),
              (0.40, Vector((-0.5, 0.2, -1.0)).normalized(), "in"), (0.72, guard_pole(R), "io"),
              (T_CHUTE, ref.pole[R], "io")]
    pole_l = [(0.0, ref.pole[Lf], ""), (0.15, guard_pole(Lf), "io"), (0.72, guard_pole(Lf), "lin"),
              (T_CHUTE, ref.pole[Lf], "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        L.loc("Hips", track(hip_loc, t))
        L.add("Hips", 'X', track(hips_x, t))
        L.add("Hips", 'Z', track(hips_z, t))
        L.add("Spine", 'X', track(spine_x, t))
        L.add("UpperChest", 'Z', -track(hips_z, t) * 0.8)
        L.add("Neck", 'Z', -track(hips_z, t) * 0.2)
        L.arm(R, track(wr_r, t), track(pole_r, t).normalized())
        L.arm(Lf, track(wr_l, t), track(pole_l, t).normalized())
        p = track(pitch, t)
        A = track(ankle, t)
        Rf = Matrix.Rotation(math.radians(p), 3, 'X')
        feet_idle(rig, L, right=(A, Rf, Rf))
        return L
    return fn


# ------------------------------------------------------------------ cruzado de cima (braco esquerdo)

T_CRUZADO = 0.78


def make_cruzado(rig, ref):
    """Cruzado de cima com a mao esquerda: o pe da frente da um passo e recebe o peso, o quadril gira
    e o braco faz um arco por cima (como um arremesso de beisebol), o cotovelo segue o punho,
    o golpe desce em diagonal no centro e a mao volta para a guarda."""
    R, Lf = "Right", "Left"
    FL = rig.feet[Lf]["ankle"].copy()
    wr_l = [(0.0, ref.wrist[Lf], ""), (0.12, guard(Lf), "io"),
            (0.22, Vector((0.26, 0.02, 1.48)), "io"),          # arma: punho atras, alto e aberto
            (0.30, Vector((0.17, -0.30, 1.62)), "in"),         # topo do arco
            (0.36, Vector((0.00, -0.62, 1.40)), "in"),         # impacto descendo no centro
            (0.44, Vector((-0.08, -0.56, 1.27)), "out"),       # continuacao
            (0.58, guard(Lf), "io"), (T_CRUZADO, ref.wrist[Lf], "io")]
    pole_l = [(0.0, ref.pole[Lf], ""), (0.12, guard_pole(Lf), "io"),
              (0.22, Vector((1.0, 0.2, 0.8)).normalized(), "io"),      # cotovelo alto
              (0.36, Vector((1.0, 0.0, 0.35)).normalized(), "in"),
              (0.58, guard_pole(Lf), "io"), (T_CRUZADO, ref.pole[Lf], "io")]
    wr_r = [(0.0, ref.wrist[R], ""), (0.12, guard(R), "io"), (0.58, guard(R), "lin"), (T_CRUZADO, ref.wrist[R], "io")]
    pole_r = [(0.0, ref.pole[R], ""), (0.12, guard_pole(R), "io"), (0.58, guard_pole(R), "lin"), (T_CRUZADO, ref.pole[R], "io")]
    # quadril lidera (graus; + = ombro esquerdo para tras)
    hips_z = [(0.0, 0.0, ""), (0.22, 8.0, "io"), (0.34, -18.0, "in"), (0.46, -16.0, "lin"), (0.75, 0.0, "io")]
    chest_z = [(0.0, 0.0, ""), (0.22, 12.0, "io"), (0.36, -24.0, "in"), (0.46, -20.0, "lin"), (0.76, 0.0, "io")]
    dip = [(0.0, 0.0, ""), (0.22, -2.0, "io"), (0.36, 12.0, "in"), (0.46, 10.0, "lin"), (0.76, 0.0, "io")]
    lado = [(0.0, 0.0, ""), (0.22, 2.0, "io"), (0.36, -8.0, "in"), (0.46, -7.0, "lin"), (0.76, 0.0, "io")]
    hip_loc = [(0.0, Vector((0, 0, 0)), ""), (0.22, Vector((0.01, 0.02, -0.02)), "io"),
               (0.36, Vector((-0.02, -0.07, -0.05)), "in"), (0.46, Vector((-0.02, -0.065, -0.05)), "lin"),
               (T_CRUZADO, Vector((0, 0, 0)), "io")]
    # passo do pe esquerdo para frente (e volta no fim)
    pe_l = [(0.0, FL, ""), (0.12, FL, "lin"), (0.20, FL + Vector((0.01, -0.08, 0.05)), "io"),
            (0.30, FL + Vector((0.02, -0.16, 0.0)), "io"), (0.56, FL + Vector((0.02, -0.16, 0.0)), "lin"),
            (0.66, FL + Vector((0.01, -0.08, 0.04)), "io"), (0.74, FL, "io")]
    heel_r = [(0.0, 0.0, ""), (0.22, 0.0, "io"), (0.36, 15.0, "in"), (0.48, 12.0, "lin"), (0.70, 0.0, "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        L.loc("Hips", track(hip_loc, t))
        hz, cz = track(hips_z, t), track(chest_z, t)
        L.add("Hips", 'Z', hz)
        L.add("Spine", 'Z', (cz - hz) * 0.4)
        L.add("UpperChest", 'Z', (cz - hz) * 0.6)
        L.add("Spine", 'X', track(dip, t))
        L.add("Spine", 'Y', track(lado, t))
        L.add("Neck", 'Z', -cz * 0.7)
        L.add("Neck", 'X', -track(dip, t) * 0.8)
        L.add("Neck", 'Y', -track(lado, t) * 0.8)
        L.arm(Lf, track(wr_l, t), track(pole_l, t).normalized())
        L.arm(R, track(wr_r, t), track(pole_r, t).normalized())
        A = track(pe_l, t)
        L.leg(Lf, A, Matrix.Identity(3), Matrix.Identity(3))
        F = rig.feet[R]
        pitch = track(heel_r, t)
        Ar, Rr = rig.foot(R, F["ankle"].x, F["ankle"].y, pitch, "ball")
        L.leg(R, Ar, Rr, Matrix.Identity(3) if pitch > 0.01 else Rr)
        return L
    return fn


# ------------------------------------------------------------------ chute lateral alto (perna esquerda)

T_LATERAL = 1.0


def make_chute_lateral(rig, ref):
    """Chute lateral alto circular com a perna esquerda: o quadril gira e conduz a perna, que faz um
    arco de um lado para o outro na altura da cabeca (nao vem de tras para frente). O pe de apoio gira
    na ponta, o tronco inclina para o lado oposto e os bracos ficam abertos, girando junto com o corpo."""
    from animar_locomocao import catmull
    R, Lf = "Right", "Left"
    FL = rig.feet[Lf]["ankle"].copy()
    FR = rig.feet[R]
    # giro do corpo (o quadril conduz): + = esquerda para tras, - = vira para a direita
    giro = [(0.0, 0.0, ""), (0.14, 6.0, "io"), (0.32, -30.0, "io"), (0.50, -105.0, "in"),
            (0.58, -112.0, "out"), (0.80, -40.0, "io"), (T_LATERAL, 0.0, "io")]
    hip_loc = [(0.0, Vector((0, 0, 0)), ""), (0.14, Vector((-0.05, 0.0, -0.02)), "io"),
               (0.32, Vector((-0.07, 0.02, -0.03)), "io"), (0.58, Vector((-0.07, 0.03, -0.03)), "lin"),
               (0.85, Vector((-0.02, 0.0, -0.01)), "io"), (T_LATERAL, Vector((0, 0, 0)), "io")]
    # tronco inclina para o lado contrario da perna (equilibrio)
    lean = [(0.0, 0.0, ""), (0.14, -3.0, "io"), (0.32, -10.0, "io"), (0.50, -24.0, "in"), (0.58, -24.0, "lin"),
            (0.80, -8.0, "io"), (T_LATERAL, 0.0, "io")]
    # trajetoria do pe: sobe para o lado (joelho aberto) e varre em arco da esquerda para a direita
    trilha = [FL, FL + Vector((0.05, 0.0, 0.12)), Vector((0.36, -0.06, 0.62)),          # camara aberta para o lado
              Vector((0.58, -0.40, 1.12)), Vector((0.18, -0.80, 1.30)),                  # arco a altura da cabeca
              Vector((-0.30, -0.70, 1.22)), Vector((-0.42, -0.45, 1.05)),                # continua para a direita
              Vector((-0.05, -0.15, 0.55)), FL + Vector((0.0, 0.0, 0.05)), FL]           # recolhe e desce
    tempos = [0.0, 0.14, 0.30, 0.40, 0.46, 0.52, 0.58, 0.74, 0.86, 0.92]

    def pe(t):
        if t >= tempos[-1]:
            return FL.copy()
        for i in range(len(tempos) - 1):
            if t <= tempos[i + 1]:
                u = (t - tempos[i]) / (tempos[i + 1] - tempos[i])
                return catmull(trilha, (i + u) / (len(trilha) - 1))
        return FL.copy()

    # bracos abertos no referencial do tronco (giram junto com o corpo)
    braco_local = {
        Lf: [(0.0, ref.wrist[Lf], ""), (0.14, Vector((0.50, 0.05, 1.18)), "io"), (0.50, Vector((0.58, 0.22, 1.22)), "in"),
             (0.80, Vector((0.45, 0.05, 1.15)), "io"), (T_LATERAL, ref.wrist[Lf], "io")],
        R: [(0.0, ref.wrist[R], ""), (0.14, Vector((-0.50, -0.05, 1.20)), "io"), (0.50, Vector((-0.55, -0.25, 1.28)), "in"),
            (0.80, Vector((-0.45, -0.05, 1.15)), "io"), (T_LATERAL, ref.wrist[R], "io")],
    }
    polo_local = {Lf: Vector((0.3, 0.6, -0.7)).normalized(), R: Vector((-0.3, 0.6, -0.7)).normalized()}
    abrir = [(0.0, 0.0, ""), (0.14, 1.0, "io"), (0.85, 1.0, "lin"), (T_LATERAL, 0.0, "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        g = track(giro, t)
        hl = track(hip_loc, t)
        L.loc("Hips", hl)
        L.add("Hips", 'Z', g)
        L.add("Hips", 'Y', track(lean, t))                # inclina para o lado oposto
        L.add("Spine", 'Y', track(lean, t) * 0.3)
        L.add("Neck", 'Z', -g * 0.55)                     # cabeca acompanha o alvo, mas menos que o corpo
        L.add("Neck", 'Y', -track(lean, t) * 0.9)
        Rz = Matrix.Rotation(math.radians(g), 3, 'Z')
        centro = Vector((hl.x, hl.y, 0.0))
        a = track(abrir, t)
        for s in (R, Lf):
            local = track(braco_local[s], t)
            alvo = centro + Rz @ (local - Vector((0, 0, 0)))  # gira o braco junto com o tronco
            polo = (Rz @ polo_local[s]) * a + ref.pole[s] * (1 - a)
            L.arm(s, alvo, polo.normalized())
        # perna do chute: segue o arco; o pe aponta para longe do quadril (peito do pe no alvo)
        A = pe(t)
        quadril = Vector((0.09, 0.0, 0.84)) + hl
        d = (A - quadril).normalized()
        q = Vector((0, -1, 0)).rotation_difference(d)
        mistura = smooth_local(t, 0.20, 0.36) * (1 - smooth_local(t, 0.62, 0.84))
        qf = Matrix.Identity(3).to_quaternion().slerp(q, mistura).to_matrix()
        frente_corpo = Rz @ Vector((0, -1, 0))
        polo_chute = (frente_corpo * 0.3 + Vector((0, 0, 1.0))).normalized() if mistura > 0.05 else frente_corpo
        L.leg(Lf, A, qf, qf, pole=polo_chute)
        # pe de apoio gira na ponta junto com o quadril
        Ar = FR["ball"] + Rz @ (FR["ankle"] - FR["ball"])
        L.leg(R, Ar, Rz, Rz, pole=frente_corpo)
        return L
    return fn


def smooth_local(t, a, b):
    x = max(0.0, min(1.0, (t - a) / (b - a)))
    return x * x * (3 - 2 * x)


ANIMS = [
    ("Ataque_Soco", T_SOCO, make_soco),
    ("Ataque_Chute", T_CHUTE, make_chute),
    ("Ataque_Cruzado", T_CRUZADO, make_cruzado),
    ("Ataque_Chute_Lateral", T_LATERAL, make_chute_lateral),
]


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    ref = Ref(rig, order)
    for name, T, mk in ANIMS:
        act = Lc.build_action(rig, name, T, mk(rig, ref), order, loop=False)
        arm["chao"] = 0.0

    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.fbx(
        filepath=FBX_ATQ, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    log("FBX de ataques:", FBX_ATQ)
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True)
    log("blend salvo")


if __name__ == "__main__":
    main()
