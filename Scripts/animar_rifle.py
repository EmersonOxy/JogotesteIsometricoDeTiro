# -*- coding: utf-8 -*-
"""
Animacoes do personagem com o RIFLE de ferrolho (o rifle fica preso na MAO ESQUERDA, que segura a madeira;
a mao direita vai do punho para a alavanca do ferrolho, para a cintura e para a janela):
  Rifle_Mirar       - corpo de lado (posicao de tiro), coronha no ombro direito, rosto na coronha, olho na luneta
  Rifle_Atirar      - coice exagerado (cano sobe, ombro e cabeca vao para tras) e depois a mao direita
                      manobra o ferrolho (abre, a capsula sai voando, fecha) e volta para o punho  [1,3 s]
  Rifle_Recarregar  - abaixa e inclina o rifle, abre o ferrolho, pega um cartucho na cintura, coloca pela janela,
                      fecha o ferrolho e volta a mirar  [1,6 s]
Os tempos batem com as animacoes do proprio rifle (Rifle_Tiro e Rifle_Recarga em modelar_rifle.py).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_rifle.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
import modelar_rifle as MR
from animar_ataques import track
from animar_pistola import Pistola, rot_pistola, pes_parado, girar

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Rifle.fbx")
FPS = 30
V = lambda x, y, z: Vector((x, y, z))

# cabo do rifle (punho da coronha): mesma ideia da pistola, inclinacao de 10 graus
INCL = math.radians(10.0)
G_M = V(0, -math.sin(INCL), math.cos(INCL))
E_M = V(0, -math.cos(INCL), -math.sin(INCL))
M_S = Matrix((E_M, G_M.cross(E_M), G_M)).transposed()
# mao esquerda embaixo da madeira (espaco do rifle: origem no punho, +X = esquerda do rifle, -Y = frente)
APOIO_PALMA = V(0.016, -0.170, 0.008 - 0.028)   # embaixo e a esquerda da madeira
DEDOS_ESQ = V(0.0, -1.0, 0.30)            # dedos para a frente, subindo um pouco pelo lado da madeira
PALMA_ESQ = V(-0.50, 0.0, 0.866)          # palma para cima e para a direita, apoiando a madeira
# (essa pegada foi escolhida por busca: pede so ~20-30 graus de torcao no braco e no antebraco, cabe na Unity)
# ferrolho no espaco do rifle (origem no punho)
O = MR.ORIGEM
PIVO_FERROLHO = V(0.0, 0.0, MR.EIXO_Z) - O
BOLINHA = V(-0.066, 0.070, MR.EIXO_Z - 0.020) - O
PIVO_MUNICAO = V(0.0, -0.024, MR.EIXO_Z + 0.004) - O

T_ATIRAR = MR.T_TIRO
T_RECARREGAR = MR.T_RECARGA


def log(*a):
    print("[rifle_anim]", *a, flush=True)


def bolinha(estado):
    """Posicao (espaco do rifle) da bolinha da alavanca, com o ferrolho girado/recuado."""
    R = Matrix.Rotation(math.radians(estado["gir"]), 3, 'Y')
    return PIVO_FERROLHO + R @ (BOLINHA - PIVO_FERROLHO) + V(0, estado["rec"], 0)


def tronco_mira(L, resp=0.0, recuo=0.0, cabeca=0.0, giro=None, w=1.0):
    """Mirando: corpo de lado (posicao de tiro de rifle); a cabeca DESCE e inclina para a luneta. w = peso."""
    giro = MIRA_GIRO if giro is None else giro
    total = giro * 1.58
    # giro so na coluna (sem girar o quadril): a camada do rifle na Unity mexe so tronco/cabeca/bracos
    L.add("Spine", 'Z', giro * 0.70 * w)
    L.add("Chest", 'Z', giro * 0.50 * w)
    L.add("UpperChest", 'Z', giro * 0.38 * w)
    L.add("Spine", 'X', (6 + resp + recuo) * w)
    L.add("Chest", 'X', (2 + recuo * 0.5) * w)
    L.add("Neck", 'Z', -total * 0.65 * w)
    L.add("Head", 'Z', -total * 0.25 * w)
    L.add("Neck", 'Y', -12 * w)                 # inclina a cabeca para a luneta
    L.add("Neck", 'X', (16 - resp + cabeca) * w)  # cabeca desce ate a luneta
    L.add("Head", 'X', 6 * w)
    L.add("LeftShoulder", 'Z', -10 * w)
    L.add("RightShoulder", 'Z', 4 * w)


def tronco_pronto(L, resp=0.0, giro=None, w=1.0):
    """Fora da mira: corpo um pouco de lado, cabeca reta olhando para frente. w = peso."""
    giro = PRONTO_GIRO if giro is None else giro
    total = giro * 1.58
    # giro so na coluna (sem girar o quadril): a camada do rifle na Unity mexe so tronco/cabeca/bracos
    L.add("Spine", 'Z', giro * 0.70 * w)
    L.add("Chest", 'Z', giro * 0.50 * w)
    L.add("UpperChest", 'Z', giro * 0.38 * w)
    L.add("Spine", 'X', (4 + resp) * w)
    L.add("Neck", 'Z', -total * 0.65 * w)
    L.add("Head", 'Z', -total * 0.25 * w)
    L.add("Neck", 'X', (2 - resp) * w)
    L.add("LeftShoulder", 'Z', -6 * w)


def base_pose_sem_bracos():
    L = Lc.LPose()
    I.base_pose(L)
    for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
        L.ops.pop(b, None)
    return L


MIRA_GIRO = -22
PRONTO_GIRO = -22          # mesmo giro do corpo nas duas poses (a transicao fica so no rifle e na cabeca)
# pose do rifle mirando (mundo): punho na frente do ombro direito, cano para frente
MIRA = dict(O=V(-0.130, -0.340, 1.410), F=V(0.0, -1.0, 0.0), U=V(0.0, 0.0, 1.0))      # achada por busca: rifle fora do corpo
# fora da mira: coronha embaixo da axila direita, cano em diagonal para frente/baixo/esquerda (achada por busca)
PRONTO = dict(O=V(-0.086, -0.244, 1.124), F=V(0.35, -0.75, -0.55), U=V(0.0, 0.0, 1.0))   # cano mais para baixo: braco esquerdo fora do peito
# pose do rifle na recarga: mais baixo, cano um pouco para baixo, inclinado para a janela ficar para cima
RECARGA = dict(O=V(-0.050, -0.260, 1.230), F=V(0.40, -0.88, -0.22), U=V(-0.55, 0.0, 0.85))


def medidas_tronco(z0=1.02, z1=1.38):
    """Elipse (centro, meias larguras) do tronco na pose de descanso, para o braco nao entrar no peito."""
    o = bpy.data.objects["Corpo_Torso"]
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    pts = [p for p in pts if z0 <= p.z <= z1]
    xs, ys = [p.x for p in pts], [p.y for p in pts]
    return ((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, (max(xs) - min(xs)) / 2 * 0.80,
            (max(ys) - min(ys)) / 2 * 0.85, z0, z1)


class Rifle:
    def __init__(self, pis):
        self.pis = pis
        self.hr3 = {s: pis.arm.data.bones[s + "Hand"].matrix_local.to_3x3() for s in ("Left", "Right")}

    def mao_esquerda(self, L, O_, Rr, Dp):
        R3e = self.pis.rot_mao("Left", Rr @ DEDOS_ESQ, Rr @ PALMA_ESQ)
        ap = self.pis.punho_pela_palma("Left", O_ + Rr @ APOIO_PALMA, R3e)
        L.arm("Left", ap, self.pis.pole_alinhado("Left", ap, R3e, (0.6, -0.2, -1.0), Dp), R3e)

    def no_punho(self, O_, Rr):
        """(punho, R3) da mao direita segurando o punho da coronha."""
        return self.pis.esp.mao(O_, Rr @ M_S)

    def palma_em(self, centro, dedos, palma):
        R3 = self.pis.rot_mao("Right", dedos, palma)
        return self.pis.punho_pela_palma("Right", centro, R3), R3

    def mao_direita(self, L, estado_mao, Dp, cotovelo=(-1.0, 0.0, -0.2)):
        punho, R3 = estado_mao
        L.arm("Right", punho, self.pis.pole_alinhado("Right", punho, R3, cotovelo, Dp), R3)


def misturar(a, b, u):
    """Mistura dois estados de mao (punho, R3)."""
    qa, qb = a[1].to_quaternion(), b[1].to_quaternion()
    if qa.dot(qb) < 0:
        qb = -qb
    return a[0].lerp(b[0], u), qa.slerp(qb, u).to_matrix()


def sequencia(t, chaves):
    """chaves: [(tempo, funcao_estado)] - entre duas chaves mistura suavemente os dois estados (avaliados agora)."""
    if t <= chaves[0][0]:
        return chaves[0][1]()
    for (t0, f0), (t1, f1) in zip(chaves, chaves[1:]):
        if t <= t1:
            u = (t - t0) / max(1e-6, t1 - t0)
            u = u * u * (3 - 2 * u)
            return misturar(f0(), f1(), u)
    return chaves[-1][1]()


# ------------------------------------------------------------------ mirar

def make_mirar(rig, pis, rf):
    return 2.0, lambda t: pose_pronto_mira(rig, pis, rf, 1.0, math.sin(2 * math.pi * t / 2.0))


# ------------------------------------------------------------------ pronto (fora da mira) e as transicoes

ARCO_ERGUER = V(-0.03, -0.10, 0.03)
COTOVELO_PRONTO = V(-1.0, 0.3, -0.5)    # para onde o cotovelo direito aponta (pose parada)
COTOVELO_MIRA = V(-1.0, 0.0, -0.2)


def pose_pronto_mira(rig, pis, rf, k, resp=0.0):
    """k = 0: pronto (coronha embaixo da axila); k = 1: mirando (rifle sobe ao ombro, cabeca desce na luneta)."""
    L = base_pose_sem_bracos()
    L.loc("Hips", V(0, 0.0, 0.003 * resp))      # quadril na altura normal (na Unity o corpo vem da camada do rifle)
    # a cabeca so desce depois que o rifle ja saiu do peito (senao o rifle passa pelo queixo)
    kc = min(1.0, max(0.0, (k - 0.35) / 0.65))
    kc = kc * kc * (3 - 2 * kc)
    tronco_pronto(L, resp=0.5 * resp, w=1.0 - kc)
    tronco_mira(L, resp=0.5 * resp, w=kc)
    pes_parado(rig, L, 0.06 + 0.06 * k, 0.06 + 0.04 * k)
    Dp = pis.delta_peito(L)
    # no meio da subida o rifle faz um arco para frente, longe do corpo
    O_ = PRONTO["O"].lerp(MIRA["O"], k) + ARCO_ERGUER * math.sin(math.pi * k)
    qa = rot_pistola(PRONTO["F"], PRONTO["U"]).to_quaternion()
    qb = rot_pistola(MIRA["F"], MIRA["U"]).to_quaternion()
    if qa.dot(qb) < 0:
        qb = -qb
    Rr = qa.slerp(qb, k).to_matrix()
    rf.mao_esquerda(L, O_, Rr, Dp)
    rf.mao_direita(L, rf.no_punho(O_, Rr), Dp, COTOVELO_PRONTO.lerp(COTOVELO_MIRA, k))
    return L


def make_pronto(rig, pis, rf):
    return 2.0, lambda t: pose_pronto_mira(rig, pis, rf, 0.0, math.sin(2 * math.pi * t / 2.0))


T_ERGUER = 0.35


def make_erguer(rig, pis, rf):
    def fn(t):
        u = min(1.0, t / T_ERGUER)
        return pose_pronto_mira(rig, pis, rf, u * u * (3 - 2 * u))
    return T_ERGUER, fn


def make_baixar(rig, pis, rf):
    def fn(t):
        u = 1.0 - min(1.0, t / T_ERGUER)
        return pose_pronto_mira(rig, pis, rf, u * u * (3 - 2 * u))
    return T_ERGUER, fn


# ------------------------------------------------------------------ atirar (coice + ferrolho)

def make_atirar(rig, pis, rf):
    T = T_ATIRAR
    kick = [(0.0, 0.0, ""), (0.015, 0.0, "lin"), (0.06, 1.0, "out"), (0.16, 0.7, "lin"), (0.34, -0.06, "io"), (0.42, 0.0, "io"), (T, 0.0, "lin")]
    manobra = [(0.0, 0.0, ""), (0.40, 0.0, "lin"), (0.48, 1.0, "io"), (1.12, 1.0, "lin"), (1.26, 0.0, "io"), (T, 0.0, "lin")]

    def fn(t):
        L = base_pose_sem_bracos()
        k = track(kick, t)
        m = track(manobra, t)
        L.loc("Hips", V(0, 0.02 * k, 0.0))
        tronco_mira(L, recuo=-9 * k, cabeca=-12 * k)
        pes_parado(rig, L, 0.12, 0.10)
        Dp = pis.delta_peito(L)
        # coice: rifle vai para tras e o cano sobe (gira em volta da coronha no ombro); na manobra abaixa um pouco
        O_ = MIRA["O"] + V(0, 0.06 * k, 0.035 * k - 0.02 * m)
        F = girar(MIRA["F"], V(1, 0, 0), 14 * k - 3 * m)
        U = girar(MIRA["U"], V(1, 0, 0), 14 * k - 3 * m)
        Rr = rot_pistola(F, U)
        rf.mao_esquerda(L, O_, Rr, Dp)
        er = MR.estado_tiro(t)
        bol = O_ + Rr @ bolinha(er)
        na_bolinha = lambda: rf.palma_em(bol + Rr @ V(-0.012, 0.010, 0.012), Rr @ V(0.3, -0.95, 0.0), Rr @ V(0.5, 0.0, -0.85))
        no_punho = lambda: rf.no_punho(O_, Rr)
        mao = sequencia(t, [(0.0, no_punho), (0.40, no_punho), (0.47, na_bolinha), (1.12, na_bolinha), (1.27, no_punho)])
        rf.mao_direita(L, mao, Dp)
        return L
    return T, fn


# ------------------------------------------------------------------ recarregar (um cartucho pela janela)

def make_recarregar(rig, pis, rf):
    T = T_RECARREGAR
    pose = [(0.0, 0.0, ""), (0.16, 1.0, "io"), (1.32, 1.0, "lin"), (1.52, 0.0, "io"), (T, 0.0, "lin")]

    def fn(t):
        L = base_pose_sem_bracos()
        k = track(pose, t)
        L.loc("Hips", V(0, 0.0, 0.0))
        tronco_mira(L, cabeca=16 * k)                 # olha para a janela
        L.add("Neck", 'Z', -10 * k)
        pes_parado(rig, L, 0.12, 0.10)
        Dp = pis.delta_peito(L)
        O_ = MIRA["O"].lerp(RECARGA["O"], k)
        F = MIRA["F"].normalized().lerp(RECARGA["F"].normalized(), k)
        U = MIRA["U"].normalized().lerp(RECARGA["U"].normalized(), k)
        Rr = rot_pistola(F, U)
        rf.mao_esquerda(L, O_, Rr, Dp)
        er = MR.estado_recarga(t)
        bol = O_ + Rr @ bolinha(er)
        mun = O_ + Rr @ (PIVO_MUNICAO + er["mun"])
        na_bolinha = lambda: rf.palma_em(bol + Rr @ V(-0.012, 0.010, 0.012), Rr @ V(0.3, -0.95, 0.0), Rr @ V(0.5, 0.0, -0.85))
        no_punho = lambda: rf.no_punho(O_, Rr)
        cintura = lambda: rf.palma_em(V(-0.20, -0.05, 1.01), V(0.0, -0.2, -1.0), V(1.0, 0.2, 0.0))
        cartucho_desce = MR.chaves([(MR.RC_MUN[0], 1.0, ""), (MR.RC_MUN[1], 0.0, "io")], max(t, MR.RC_MUN[0]))
        perto_janela = O_ + Rr @ (PIVO_MUNICAO + V(-0.075 * cartucho_desce, 0, 0.022 * cartucho_desce))
        no_cartucho = lambda: rf.palma_em(perto_janela + Rr @ V(-0.020, 0.0, 0.018), Rr @ V(0.5, -0.85, 0.0), Rr @ V(0.4, 0.0, -0.9))
        mao = sequencia(t, [(0.0, no_punho), (0.04, na_bolinha), (0.36, na_bolinha), (0.50, cintura), (0.55, cintura),
                            (0.64, no_cartucho), (0.85, no_cartucho), (0.94, na_bolinha), (1.30, na_bolinha), (1.44, no_punho)])
        rf.mao_direita(L, mao, Dp)
        return L
    return T, fn


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    pis = Pistola(arm, rig, order)
    rf = Rifle(pis)
    for nome, mk, loop in (("Rifle_Baixo", make_pronto, True), ("Rifle_Erguer", make_erguer, False),
                           ("Rifle_Baixar", make_baixar, False),
                           ("Rifle_Mirar", make_mirar, True), ("Rifle_Atirar", make_atirar, False),
                           ("Rifle_Recarregar", make_recarregar, False)):
        pis.ultimo_giro = {}
        T, fn = mk(rig, pis, rf)

        def fn_dobra(t, fn=fn):
            L = fn(t)
            L.dobradica = True
            return L
        Lc.build_action(rig, nome, T, fn_dobra, order, loop)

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
