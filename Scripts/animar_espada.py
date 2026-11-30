# -*- coding: utf-8 -*-
"""
Animacoes com a espada (mao direita) e de pegar item do chao:
  Ataque_Espada  - golpe diagonal de cima (direita) para baixo (esquerda): guarda, antecipacao
                   (espada sobe por cima do ombro), golpe rapido com passo a frente, continuacao e volta
  Correr_Espada  - corrida de guerreiro (pernas e tronco iguais ao Correr) com o braco da espada
                   baixo e a lamina apontada para baixo e para tras (arrastando atras do corpo)
  Pegar_Item     - da um passo, ajoelha no joelho direito, pega o item do chao com a mao ESQUERDA
                   (a direita pode estar com a espada), levanta olhando o item

Referencias: golpe = antecipacao + golpe rapido + continuacao segurada um pouco (peso da lamina);
corrida com espada = lamina arrastando atras do corpo; pegar item = passo, ajoelha, alcanca, levanta.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_espada.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
import animar_morte as Mo
from animar_ataques import Ref, ease, track
from previa_espada_mao import matriz_na_mao

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Espada.fbx")
FPS = 30
V = lambda x, y, z: Vector((x, y, z))


def log(*a):
    print("[espada_anim]", *a, flush=True)


# ------------------------------------------------------------------ espada na mao

class Espada:
    """Converte (posicao do cabo, direcao da lamina, direcao do fio) em (punho, rotacao da mao) para o IK."""

    def __init__(self, arm):
        self.arm = arm
        self.L = matriz_na_mao(arm)
        sock = arm.data.bones["Socket_Mao_R"]
        mao = arm.data.bones["RightHand"]
        rest = sock.matrix_local @ self.L                       # espada na pose T (espaco da armature)
        self.rest_rot = rest.to_3x3()
        self.cabo_rest = rest.translation.copy()
        self.punho_rest = mao.head_local.copy()

    @staticmethod
    def rot(lamina, fio):
        b = Vector(lamina).normalized()
        e = Vector(fio)
        e = (e - b * e.dot(b)).normalized()
        return Matrix((e, b.cross(e), b)).transposed()

    def mao(self, cabo, D):
        """D = rotacao da espada no mundo. Retorna (posicao do punho, rotacao para set_world_rot)."""
        R3 = D @ self.rest_rot.inverted()
        punho = Vector(cabo) - R3 @ (self.cabo_rest - self.punho_rest)
        return punho, R3

    def no_idle(self, rig, order):
        """Cabo e rotacao da espada na pose do idle (para o golpe sair e voltar dele)."""
        L = Lc.LPose()
        I.base_pose(L)
        Lc.apply_lpose(rig, L, order)
        M = self.arm.pose.bones["Socket_Mao_R"].matrix @ self.L
        cabo, D = M.translation.copy(), M.to_3x3()
        for p in self.arm.pose.bones:
            p.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()
        return cabo, D


def track_rot(keys, t):
    """keys: [(tempo, Matrix3, curva)] -> rotacao interpolada (slerp)."""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, r0, _), (t1, r1, kind) in zip(keys, keys[1:]):
        if t <= t1:
            u = ease((t - t0) / (t1 - t0), kind)
            q0, q1 = r0.to_quaternion(), r1.to_quaternion()
            if q0.dot(q1) < 0:
                q1 = -q1
            return q0.slerp(q1, u).to_matrix()
    return keys[-1][1]


# ------------------------------------------------------------------ ataque com a espada

T_ATQ = 1.05
IMPACTO_ATQ = 0.48


def make_ataque(rig, ref, esp, idle_cabo, idle_D):
    R, Lf = "Right", "Left"
    FL = rig.feet[Lf]["ankle"].copy()
    rot = Espada.rot
    # (tempo, cabo, rotacao da espada, cotovelo)
    G = rot((-0.05, -0.75, 0.66), (0.0, -0.66, -0.75))                     # guarda: lamina para frente e para cima
    W = rot((-0.20, 0.70, 0.68), (0.25, -0.55, -0.75))                     # antecipacao: lamina sobre o ombro, para tras
    S1 = rot((0.05, -0.45, 0.89), (0.35, -0.85, -0.40))                    # descendo: lamina para cima e para frente
    IM = rot((0.55, -0.80, -0.22), (0.45, 0.05, -0.90))                    # impacto: diagonal, cortando para baixo/esquerda
    FT = rot((0.86, 0.22, -0.46), (0.45, 0.45, -0.75))                     # continuacao: lamina baixa, para fora a esquerda
    cabo = [(0.0, idle_cabo, ""), (0.14, V(-0.20, -0.33, 1.02), "io"),
            (0.36, V(-0.30, 0.02, 1.58), "io"),
            (0.43, V(-0.22, -0.40, 1.46), "in"),
            (IMPACTO_ATQ, V(-0.03, -0.56, 1.10), "lin"),
            (0.58, V(0.24, -0.36, 0.88), "out"),
            (0.70, V(0.25, -0.35, 0.90), "lin"),
            (0.88, V(-0.20, -0.33, 1.02), "io"),
            (T_ATQ, idle_cabo, "io")]
    giro = [(0.0, idle_D, ""), (0.14, G, "io"), (0.36, W, "io"), (0.43, S1, "in"), (IMPACTO_ATQ, IM, "lin"),
            (0.58, FT, "out"), (0.70, FT, "lin"), (0.88, G, "io"), (T_ATQ, idle_D, "io")]
    pole_r = [(0.0, ref.pole[R], ""), (0.14, V(-1.0, 0.3, -0.6), "io"), (0.36, V(-0.8, 0.1, 0.6), "io"),
              (0.43, V(-1.0, 0.1, 0.2), "in"), (IMPACTO_ATQ, V(-1.0, 0.1, -0.2), "lin"),
              (0.58, V(-0.5, 0.2, -1.0), "out"), (0.70, V(-0.5, 0.2, -1.0), "lin"),
              (0.88, V(-1.0, 0.3, -0.6), "io"), (T_ATQ, ref.pole[R], "io")]
    # braco esquerdo: vai a frente na antecipacao e puxa para tras no golpe (equilibrio)
    wr_l = [(0.0, ref.wrist[Lf], ""), (0.14, V(0.20, -0.18, 1.06), "io"), (0.36, V(0.22, -0.30, 1.18), "io"),
            (IMPACTO_ATQ, V(0.30, 0.06, 1.00), "in"), (0.70, V(0.30, 0.08, 0.98), "lin"),
            (0.88, V(0.20, -0.10, 1.00), "io"), (T_ATQ, ref.wrist[Lf], "io")]
    pole_l = [(0.0, ref.pole[Lf], ""), (0.14, V(0.8, 0.3, -0.6), "io"), (0.36, V(0.9, 0.2, -0.4), "io"),
              (IMPACTO_ATQ, V(0.6, 0.6, -0.5), "in"), (0.88, V(0.8, 0.3, -0.6), "io"), (T_ATQ, ref.pole[Lf], "io")]
    # tronco: gira para a direita na antecipacao e para a esquerda no golpe (graus, + = para a esquerda)
    hips_z = [(0.0, 0.0, ""), (0.36, -14.0, "io"), (IMPACTO_ATQ, 10.0, "in"), (0.60, 14.0, "out"),
              (0.72, 13.0, "lin"), (T_ATQ, 0.0, "io")]
    chest_z = [(0.0, 0.0, ""), (0.14, -4.0, "io"), (0.36, -30.0, "io"), (IMPACTO_ATQ, 18.0, "in"),
               (0.60, 30.0, "out"), (0.72, 28.0, "lin"), (T_ATQ, 0.0, "io")]
    dip = [(0.0, 0.0, ""), (0.36, -5.0, "io"), (IMPACTO_ATQ, 12.0, "in"), (0.60, 18.0, "out"),
           (0.72, 16.0, "lin"), (T_ATQ, 0.0, "io")]
    lado = [(0.0, 0.0, ""), (0.36, -4.0, "io"), (IMPACTO_ATQ, 6.0, "in"), (0.60, 8.0, "out"), (T_ATQ, 0.0, "io")]
    hip_loc = [(0.0, V(0, 0, 0), ""), (0.36, V(-0.02, 0.03, -0.02), "io"),
               (IMPACTO_ATQ, V(0.01, -0.08, -0.06), "in"), (0.60, V(0.02, -0.10, -0.08), "out"),
               (0.72, V(0.02, -0.10, -0.08), "lin"), (T_ATQ, V(0, 0, 0), "io")]
    # passo do pe esquerdo para frente durante o golpe
    pe_l = [(0.0, FL, ""), (0.30, FL, "lin"), (0.38, FL + V(0.01, -0.09, 0.05), "io"),
            (IMPACTO_ATQ, FL + V(0.02, -0.18, 0.0), "io"), (0.76, FL + V(0.02, -0.18, 0.0), "lin"),
            (0.86, FL + V(0.01, -0.09, 0.04), "io"), (0.95, FL, "io")]
    heel_r = [(0.0, 0.0, ""), (0.36, 0.0, "io"), (IMPACTO_ATQ, 14.0, "in"), (0.72, 12.0, "lin"), (0.92, 0.0, "io")]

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
        L.add("Neck", 'Z', -cz * 0.6)
        L.add("Neck", 'X', -track(dip, t) * 0.7)
        L.add("Neck", 'Y', -track(lado, t) * 0.8)
        punho, R3 = esp.mao(track(cabo, t), track_rot(giro, t))
        L.arm(R, punho, track(pole_r, t).normalized(), R3)
        L.arm(Lf, track(wr_l, t), track(pole_l, t).normalized())
        L.leg(Lf, track(pe_l, t), Matrix.Identity(3), Matrix.Identity(3))
        F = rig.feet[R]
        pitch = track(heel_r, t)
        Ar, Rr = rig.foot(R, F["ankle"].x, F["ankle"].y, pitch, "ball")
        L.leg(R, Ar, Rr, Matrix.Identity(3) if pitch > 0.01 else Rr)
        return L
    return fn


# ------------------------------------------------------------------ correr com a espada baixa

def make_correr(rig, esp):
    P = Lc.RUN
    T = P["T"]

    def upper(L, t, k):
        Lc.upper_run(L, t, k)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand"):
            L.ops.pop(b, None)
        w = 2 * math.pi * t / T
        c = math.cos(w - 0.35)                       # braco um pouco atrasado em relacao ao corpo
        hz = Lc.hip_height(t, P)
        # braco baixo ao lado do corpo, balancando pouco (a espada pesa)
        cabo = V(-0.27, 0.03 - 0.07 * c, 0.86 + hz)
        incl = math.radians(9.0) * c                 # a lamina balanca junto com o braco
        lam = Matrix.Rotation(incl, 3, 'X') @ V(-0.22, 0.42, -0.88)
        D = Espada.rot(lam, (0.0, -1.0, 0.0))        # fio para frente, lamina para baixo e para tras
        punho, R3 = esp.mao(cabo, D)
        L.arm("Right", punho, V(-0.5, 0.8, 0.0).normalized(), R3)
    return T, lambda t: Lc.pose_cycle(rig, t, P, upper)


# ------------------------------------------------------------------ pegar item do chao (mao esquerda)

T_PEGAR = 2.4
PEGA_EM = 1.05                      # momento em que a mao fecha no item
ITEM = V(0.22, -0.58, 0.0)          # onde fica o item no chao


def poses_pegar(rig, ref, idle_cabo=None, idle_D=None):
    IDLE, _, _, _ = Mo.poses_chave(rig, ref)
    if idle_cabo is not None:
        IDLE = Mo.pose(IDLE, cr=idle_cabo.copy(), qr=idle_D.to_quaternion())
    # espada para frente e um pouco para cima enquanto ele abaixa (nao bate no chao)
    frente = Espada.rot((0.05, -0.95, 0.30), (0.0, -0.30, -0.95)).to_quaternion()
    if idle_cabo is not None and frente.dot(IDLE["qr"]) < 0:
        frente = -frente
    esp_baixa = dict(cr=V(-0.27, -0.42, 0.52), qr=frente) if idle_cabo is not None else {}
    esp_meio = dict(cr=V(-0.28, -0.30, 0.72), qr=frente) if idle_cabo is not None else {}
    ponta = Mo._ponta
    FL, FR = IDLE["al"], IDLE["ar"]
    pegar = ITEM + V(0.0, 0.0, 0.14)          # punho acima do item (a mao fecha em volta dele)
    P1 = Mo.pose(IDLE, nx=20.0, sx=6.0, hloc=V(0, 0, -0.02))                                         # olha o item
    P2 = Mo.pose(IDLE, al=FL + V(0.03, -0.30, 0.0), hloc=V(0.0, -0.14, -0.20), hx=12.0, sx=14.0, cx=4.0, nx=18.0,
                 ar=ponta("Right", FR.x, FR.y + (rig.feet["Right"]["ball"].y - FR.y), 30.0), fr=30.0, tr=-28.0,
                 wl=V(0.24, -0.30, 0.72), pl=V(1.0, 0.3, -0.4), wr=V(-0.24, -0.10, 0.70), **esp_meio)  # passo a frente
    P3 = Mo.pose(IDLE, al=FL + V(0.03, -0.30, 0.0), hloc=V(0.0, -0.18, -0.47), hx=42.0, sx=29.0, cx=13.0, ux=4.0,
                 nx=-24.0, ar=ponta("Right", FR.x, 0.10, 68.0), fr=68.0, tr=-62.0, kr=V(0, -0.4, -1.0),
                 wl=pegar, pl=V(1.0, 0.2, 0.3), wr=V(-0.22, -0.30, 0.40), pr=V(-1.0, 0.3, 0.0), **esp_baixa)  # ajoelha e alcanca
    P4 = Mo.pose(P3, wl=pegar + V(0, 0.01, -0.015), nx=-20.0)                                          # pega
    P5 = Mo.pose(IDLE, al=FL + V(0.03, -0.30, 0.0), hloc=V(0.0, -0.10, -0.18), hx=10.0, sx=8.0, cx=4.0, nx=12.0,
                 ar=FR + V(0.0, 0.02, 0.0), wl=V(0.13, -0.30, 1.00), pl=V(1.0, 0.2, -0.6),
                 wr=V(-0.24, -0.08, 0.74), **esp_meio)                                               # levanta com o item
    P6 = Mo.pose(IDLE, hloc=V(0.0, 0.0, -0.02), nx=16.0, sx=3.0, wl=V(0.10, -0.26, 1.08), pl=V(1.0, 0.2, -0.6))
    keys = [(0.0, IDLE, ""), (0.30, P1, "io"), (0.65, P2, "io"), (0.98, P3, "io"), (PEGA_EM + 0.12, P4, "out"),
            (1.55, P5, "io"), (1.90, P6, "io"), (T_PEGAR, IDLE, "io")]
    return keys


def lpose_pegar(p, esp):
    L = Mo.build_lpose(p)
    if "cr" in p:
        punho, R3 = esp.mao(p["cr"], p["qr"].normalized().to_matrix())
        L.arm("Right", punho, p["pr"].normalized(), R3)
    return L


def build_pegar(rig, order, esp, keys):
    """Como animar_morte.build, mas a mao direita segura a espada numa direcao controlada."""
    arm = rig.arm
    act = bpy.data.actions.get("Pegar_Item")
    if act:
        bpy.data.actions.remove(act)
    act = bpy.data.actions.new("Pegar_Item")
    act.use_fake_user = True
    arm.animation_data.action = act
    frames = int(round(T_PEGAR * FPS))
    menor = 1e9
    for f in range(frames + 1):
        Lc.apply_lpose(rig, lpose_pegar(Mo.interp(keys, f / FPS), esp), order)
        if f % 3 == 0:
            menor = min(menor, Mo.corpo_min_z())
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
        arm["chao"] = 0.0
        arm.keyframe_insert('["chao"]', frame=f)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("Pegar_Item %d quadros | ponto mais baixo do corpo %.3f m" % (frames, menor))


def ponta_espada_min_z(arm, esp):
    M = arm.pose.bones["Socket_Mao_R"].matrix @ esp.L
    return min((M @ V(0, 0, z)).z for z in (-0.10, 0.51))


def relatorio_alcance(rig, order, keys):
    pb = rig.arm.pose.bones
    A = rig.arms["Left"]
    for t, p, _ in keys:
        L = Mo.build_lpose(p)
        Lc.apply_lpose(rig, L, order)
        d = (p["wl"] - pb["LeftUpperArm"].head).length / (A["L1"] + A["L2"])
        mz, quem = Mo.corpo_min_z(True)
        log("   pegar t=%.2f | braco esquerdo %.0f%% | perna %.0f%% | mais baixo %.3f (%s) | joelho dir %.3f" % (
            t, d * 100, L.max_reach * 100, mz, quem, pb["RightLowerLeg"].head.z))


# ------------------------------------------------------------------ main

def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    ref = Ref(rig, order)
    esp = Espada(arm)
    idle_cabo, idle_D = esp.no_idle(rig, order)
    log("cabo no idle:", tuple(round(c, 3) for c in idle_cabo))

    acts = [Lc.build_action(rig, "Ataque_Espada", T_ATQ, make_ataque(rig, ref, esp, idle_cabo, idle_D), order, False)]
    T, fn = make_correr(rig, esp)
    acts.append(Lc.build_action(rig, "Correr_Espada", T, fn, order, True))
    keys = poses_pegar(rig, ref, idle_cabo, idle_D)
    relatorio_alcance(rig, order, keys)
    build_pegar(rig, order, esp, keys)
    pior = 9.0
    for f in range(0, int(T_PEGAR * FPS) + 1, 2):
        Lc.apply_lpose(rig, lpose_pegar(Mo.interp(keys, f / FPS), esp), order)
        pior = min(pior, ponta_espada_min_z(arm, esp))
    log("espada no Pegar_Item: ponto mais baixo %.3f m" % pior)
    log("impacto do golpe: %.2f s | pega o item em %.2f s" % (IMPACTO_ATQ, PEGA_EM))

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
