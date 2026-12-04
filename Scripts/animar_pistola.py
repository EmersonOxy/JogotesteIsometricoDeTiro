# -*- coding: utf-8 -*-
"""
Animacoes do personagem com a PISTOLA (mao direita segura, mao esquerda apoia):
  Pistola_Pronta      - parado, pistola com as duas maos perto do rosto, cano para cima (estilo RE4)
  Pistola_Andar       - caminhada (1,4 m/s) com a pistola perto do rosto
  Pistola_Correr      - corrida (2,7 m/s, passadas da corrida de guerreiro) com a pistola perto do rosto
  Pistola_Mirar       - bracos esticados para frente, duas maos, pernas firmes (respira)
  Pistola_Atirar      - coice exagerado (desenho): bracos e cano sobem, tronco e cabeca vao para tras, volta
  Pistola_Recarregar  - traz a pistola para perto do corpo, mao esquerda tira o carregador, leva ate a cintura,
                        volta com outro, enfia com um tapa, o ferrolho fecha e volta para a posicao pronta

A pistola segue o peito (UpperChest): no andar/correr ela balanca junto com o tronco.
Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_pistola.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
from animar_ataques import Ref, ease, track
from animar_espada import Espada

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Pistola.fbx")
FPS = 30
V = lambda x, y, z: Vector((x, y, z))

INCL = math.radians(15.0)
G_M = V(0, -math.sin(INCL), math.cos(INCL))          # eixo do cabo (de baixo para cima), espaco da pistola
E_M = V(0, -math.cos(INCL), -math.sin(INCL))         # direcao do "antebraco" no cabo
M_S = Matrix((E_M, G_M.cross(E_M), G_M)).transposed()
DIR_CABO = G_M
CENTRO_MAO = V(0.0, 0.068, 0.0)          # centro da mao no espaco do osso Hand (medido na malha Corpo_Maos)
APOIO_PALMA = V(0.034, -0.004, -0.010)   # centro da mao esquerda no espaco da pistola: lado esquerdo do cabo, mesma altura
# tempos da recarga (iguais aos da pistola em modelar_pistola.py)
RC = dict(solta=0.12, sai=0.22, some=0.30, volta=0.95, entra=1.06, libera=1.16)
T_ATIRAR, T_RECARGA = 0.45, 1.50


def log(*a):
    print("[pistola_anim]", *a, flush=True)


def rot_pistola(F, U):
    """Rotacao da pistola no mundo: cano para F, parte de cima para U."""
    F = Vector(F).normalized()
    U = Vector(U)
    U = (U - F * U.dot(F)).normalized()
    ey, ez = -F, U
    ex = ey.cross(ez)
    return Matrix((ex, ey, ez)).transposed()


def girar(v, eixo, graus):
    return Matrix.Rotation(math.radians(graus), 3, Vector(eixo)) @ Vector(v)


class Pistola:
    def __init__(self, arm, rig, order):
        self.esp = Espada(arm)
        self.arm = arm
        self.rig = rig
        self.order = order
        # peito de referencia (pose base do idle)
        L = Lc.LPose()
        I.base_pose(L)
        Lc.apply_lpose(rig, L, order)
        self.peito_ref = arm.pose.bones["UpperChest"].matrix.copy()
        self.ultimo_giro = {}
        # (cx, cy, rx, ry, z0, z1): elipse do tronco (medida no Corpo_Torso + folga); o cotovelo/braco evita entrar nela
        self.corpo = (0.0, 0.0, 0.25, 0.195, 0.95, 1.52)          # com a grossura do braco
        self.dentro_peso = 6000.0

    def delta_peito(self, L_tronco):
        """Quanto o peito se moveu (para a pistola acompanhar o tronco)."""
        Lc.apply_lpose(self.rig, L_tronco, self.order)
        return self.arm.pose.bones["UpperChest"].matrix @ self.peito_ref.inverted()

    def rot_mao(self, side, dedos, palma):
        """Rotacao (para set_world_rot) da mao: dedos para 'dedos', palma virada para 'palma'."""
        hr3 = self.arm.data.bones[side + "Hand"].matrix_local.to_3x3()
        y_rest = hr3 @ Vector((0, 1, 0))
        return Lc._frame(Vector(dedos), Vector(palma)) @ Lc._frame(y_rest, Vector((0, 0, -1))).transposed()

    def punho_pela_palma(self, side, centro, R3):
        """Posicao do punho para o CENTRO da mao ficar em 'centro' (a mao se estende 6,8 cm a partir do punho)."""
        hr3 = self.arm.data.bones[side + "Hand"].matrix_local.to_3x3()
        return Vector(centro) - (R3 @ hr3) @ CENTRO_MAO

    def pole_alinhado(self, side, punho, R3, pole_base, Dp):
        """Escolhe para onde o cotovelo aponta (gira em volta da linha ombro-punho) de modo que o punho
        fique dentro dos limites do Humanoid (dobra de lado <= ~35 graus, flexao <= ~65) e o cotovelo
        fique para baixo/fora (perto de 'pole_base'), nunca acima do ombro."""
        hr3 = self.arm.data.bones[side + "Hand"].matrix_local.to_3x3()
        Hw = R3 @ hr3
        dedos = Hw @ Vector((0, 1, 0))
        palma = Hw @ (hr3.transposed() @ Vector((0, 0, -1)))
        lado = dedos.cross(palma).normalized()
        ombro = self.arm.data.bones[side + "UpperArm"].head_local
        if Dp is not None:
            ombro = Dp @ ombro
        w = Vector(punho)
        A = self.rig.arms[side]
        d_vec = w - ombro
        d = min(d_vec.length, (A["L1"] + A["L2"]) * 0.995)
        eixo = d_vec.normalized()
        a = (A["L1"] ** 2 - A["L2"] ** 2 + d * d) / (2 * d)
        h = math.sqrt(max(A["L1"] ** 2 - a * a, 0.0))
        base = Vector(pole_base)
        base = (base - eixo * base.dot(eixo)).normalized()
        melhor, custo_min, g_melhor = base, 1e9, 0
        anterior = self.ultimo_giro.get(side)
        for graus in range(-120, 121, 4):
            p = Matrix.Rotation(math.radians(graus), 3, eixo) @ base
            cot = ombro + eixo * a + p * h
            f = (w - cot).normalized()
            inout = abs(math.degrees(math.atan2(f.dot(lado), max(1e-6, f.dot(dedos)))))
            flex = abs(math.degrees(math.atan2(f.dot(palma), max(1e-6, f.dot(dedos)))))
            if f.dot(dedos) < 0:
                inout, flex = 180.0, 180.0
            custo = max(0.0, inout - 15.0) * 3.0 + max(0.0, inout - 32.0) * 12.0 + max(0.0, flex - 55.0) * 2.0 + abs(graus) * 0.35
            custo += max(0.0, self.torcao_antebraco(side, cot - ombro, w - cot, Hw) - 65.0) * 3.0
            custo += max(0.0, self.torcao_braco(side, cot - ombro, w - cot, Dp) - 60.0) * 3.0
            custo += max(0.0, cot.z - (ombro.z - 0.06)) * 600.0          # cotovelo acima do ombro: nao
            if anterior is not None:
                custo += abs(graus - anterior) * 0.6                   # continuidade: o cotovelo nao pula entre quadros
            if self.corpo is not None:                                 # opcional: braco nao entra no peito
                custo += self.dentro_do_corpo(ombro, cot, w, Dp) * getattr(self, "dentro_peso", 900.0)
            if custo < custo_min:
                custo_min, melhor, g_melhor = custo, p, graus
        self.ultimo_giro[side] = g_melhor
        return melhor

    def dentro_do_corpo(self, ombro, cot, punho, Dp):
        """Quanto (m) o braco (cotovelo e pontos do braco/antebraco) fica dentro do tronco (elipse por fatia)."""
        cx, cy, rx, ry, z0, z1 = self.corpo
        inv = Dp.inverted() if Dp is not None else None
        pior = 0.0
        for t in (0.55, 0.8, 1.0):
            for p in (ombro.lerp(cot, t), cot.lerp(punho, 1.0 - t)):
                q = inv @ p if inv is not None else p
                if not (z0 <= q.z <= z1):
                    continue
                e = math.sqrt(((q.x - cx) / rx) ** 2 + ((q.y - cy) / ry) ** 2)
                if e < 1.0:
                    pior = max(pior, (1.0 - e) * min(rx, ry))
        return pior

    def torcao_antebraco(self, side, braco, antebraco, Hw):
        """Torcao (graus) que o antebraco teria (cotovelo como dobradica + mao com rotacao Hw)."""
        u, f = braco.normalized(), antebraco.normalized()
        nrm = u.cross(f)
        if nrm.length < 1e-5:
            return 0.0
        nrm.normalize()
        rest = self.arm.data.bones[side + "LowerArm"].matrix_local.to_3x3()
        hr3 = self.arm.data.bones[side + "Hand"].matrix_local.to_3x3()
        h_rest = Vector((0, 0, 1 if side == "Right" else -1))
        W = Lc._frame(f, nrm) @ Lc._frame(rest @ Vector((0, 1, 0)), h_rest).transposed() @ rest
        q = ((W.transposed() @ Hw) @ (rest.transposed() @ hr3).transposed()).to_quaternion()
        return math.degrees(2 * math.atan2(abs(q.y), abs(q.w)))

    def torcao_braco(self, side, braco, antebraco, Dp):
        """Torcao (graus) do braco em volta do proprio eixo, em relacao ao ombro (cotovelo como dobradica)."""
        u, f = braco.normalized(), antebraco.normalized()
        nrm = u.cross(f)
        if nrm.length < 1e-5:
            return 0.0
        nrm.normalize()
        rest = self.arm.data.bones[side + "UpperArm"].matrix_local.to_3x3()
        rs = self.arm.data.bones[side + "Shoulder"].matrix_local.to_3x3()
        h_rest = Vector((0, 0, 1 if side == "Right" else -1))
        W = Lc._frame(u, nrm) @ Lc._frame(rest @ Vector((0, 1, 0)), h_rest).transposed() @ rest
        Ws = (Dp.to_3x3() @ rs) if Dp is not None else rs
        q = ((Ws.transposed() @ W) @ (rs.transposed() @ rest).transposed()).to_quaternion()
        return math.degrees(2 * math.atan2(abs(q.y), abs(q.w)))

    def segurar(self, L, cabo, F, U, pole_r, apoio=True, pole_l=None, mao_esq=None, Dp=None, giro_apoio=None):
        """Mao direita no cabo (cano F, cima U); mao esquerda apoiando (ou num ponto livre 'mao_esq').
        giro_apoio = (F, U) para a ROTACAO da mao esquerda (no coice ela acompanha a posicao, mas cede no giro)."""
        L.dobradica = True
        if Dp is not None:
            cabo = Dp @ Vector(cabo)
            F = Dp.to_3x3() @ Vector(F)
            U = Dp.to_3x3() @ Vector(U)
        Rm = rot_pistola(F, U)
        punho, R3 = self.esp.mao(cabo, Rm @ M_S)
        L.arm("Right", punho, self.pole_alinhado("Right", punho, R3, pole_r, Dp), R3)
        if apoio:
            # mao esquerda: a PALMA encosta no lado esquerdo do cabo, por cima da mao direita, na mesma altura;
            # dedos para frente (na linha do cano), palma virada para a pistola (pegada de duas maos)
            Ra = Rm
            if giro_apoio is not None:
                Fa, Ua = giro_apoio
                if Dp is not None:
                    Fa, Ua = Dp.to_3x3() @ Vector(Fa), Dp.to_3x3() @ Vector(Ua)
                Ra = rot_pistola(Fa, Ua)
            R3e = self.rot_mao("Left", Ra @ E_M, Ra @ V(-1.0, 0.0, 0.0))
            palma_centro = Vector(cabo) + Rm @ APOIO_PALMA
            ap = self.punho_pela_palma("Left", palma_centro, R3e)
            L.arm("Left", ap, self.pole_alinhado("Left", ap, R3e, pole_l or (1.0, 0.15, -0.8), Dp), R3e)
        elif mao_esq is not None:
            pos, pole, R3e = mao_esq
            L.arm("Left", Vector(pos), self.pole_alinhado("Left", pos, R3e, pole, Dp), R3e)
        return Rm


def pes_parado(rig, L, frente=0.0, tras=0.0):
    for side, s in Lc.SIDES:
        F = rig.feet[side]["ankle"]
        dy = -frente if side == "Left" else tras
        A, R = rig.foot(side, F.x, F.y + dy, 0.0, "ankle")
        L.leg(side, A, R, R)


# ------------------------------------------------------------------ poses

PRONTA = dict(cabo=V(-0.05, -0.33, 1.34), F=V(0.03, -0.80, 0.60), U=V(0.0, 0.60, 0.80), pr=V(-1.0, 0.15, -0.8))   # pronta: pistola na frente do peito, cotovelos para baixo e para fora (nao encostam no tronco)   # altura do rosto, cano 45 graus para frente (o braco curto consegue com o punho reto)
MIRA = dict(cabo=V(-0.035, -0.455, 1.33), F=V(0.0, -1.0, 0.0), U=V(0.0, 0.0, 1.0), pr=V(-0.7, 0.1, -0.7))
RECARGA = dict(cabo=V(-0.03, -0.27, 1.17), F=V(0.35, -0.85, 0.40), U=V(-0.55, 0.15, 1.0), pr=V(-0.8, 0.3, -0.6))


def tronco_pronto(L, t=0.0, resp=True):
    """Tronco um pouco curvado e atento (respiracao leve)."""
    r = 0.6 * math.sin(2 * math.pi * t / 2.0) if resp else 0.0
    L.add("Spine", 'X', 5 + r)
    L.add("Chest", 'X', 2)
    L.add("Neck", 'X', 4 - r)
    L.add("Head", 'X', 2)


def make_pronta(rig, pis):
    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
            L.ops.pop(b, None)
        L.loc("Hips", V(0, 0, -0.02 + 0.004 * math.sin(2 * math.pi * t / 2.0)))
        tronco_pronto(L, t)
        pes_parado(rig, L, 0.03, 0.03)
        Dp = pis.delta_peito(L)
        pis.segurar(L, PRONTA["cabo"], PRONTA["F"], PRONTA["U"], PRONTA["pr"], Dp=Dp)
        return L
    return 2.0, fn


def make_locomocao(rig, pis, P, upper, extra_tronco):
    def up(L, t, k):
        upper(L, t, k)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand",
                  "RightShoulder", "LeftShoulder"):
            L.ops.pop(b, None)
        extra_tronco(L, t)

    def fn(t):
        L = Lc.pose_cycle(rig, t, P, up)
        Dp = pis.delta_peito(L)
        pis.segurar(L, PRONTA["cabo"], PRONTA["F"], PRONTA["U"], PRONTA["pr"], Dp=Dp)
        return L
    return P["T"], fn


def extra_andar(L, t):
    # anda meio agachado e atento (RE4): tronco curvado, cabeca firme
    L.add("Spine", 'X', 6)
    L.add("Chest", 'X', 2)
    L.add("Neck", 'X', -2)


def extra_correr(L, t):
    # a corrida de guerreiro ja inclina bastante: endireita um pouco para segurar a arma no rosto
    L.add("Spine", 'X', -5)
    L.add("Neck", 'X', 4)


def ombros_mira(L):
    """Mira com as duas maos: o tronco gira um pouco para a direita e a clavicula esquerda vai para frente,
    para o braco esquerdo alcancar a pistola sem ficar esticado (braco esticado e o que mais erra na Unity)."""
    L.add("UpperChest", 'Z', -7)
    L.add("LeftShoulder", 'Z', -16)
    L.add("RightShoulder", 'Z', 5)


def make_mirar(rig, pis):
    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
            L.ops.pop(b, None)
        r = math.sin(2 * math.pi * t / 2.0)
        L.loc("Hips", V(0, 0.01, -0.035 + 0.004 * r))
        L.add("Spine", 'X', 7 + 0.5 * r)
        L.add("Chest", 'X', 3)
        L.add("Neck", 'X', -4 - 0.5 * r)
        L.add("Head", 'X', 4)
        ombros_mira(L)
        pes_parado(rig, L, 0.11, 0.09)
        Dp = pis.delta_peito(L)
        # a mira quase nao mexe (o corpo respira por baixo); a pistola fica exata no mundo
        cabo = MIRA["cabo"] + V(0.002 * math.sin(2 * math.pi * t / 3.0), 0, 0.003 * r)
        R0 = Dp.to_3x3().inverted()
        pis.segurar(L, Dp.inverted() @ cabo, R0 @ MIRA["F"], R0 @ MIRA["U"], MIRA["pr"], pole_l=(0.7, 0.1, -0.7), Dp=Dp)
        return L
    return 2.0, fn


def make_atirar(rig, pis):
    T = T_ATIRAR
    # coice exagerado: rapido para cima/tras, volta mais devagar e passa um pouco do ponto
    # coice: quem sobe sao os BRACOS inteiros (a partir do ombro); o punho gira pouco (dobrar o punho de lado e limitado)
    ang = [(0.0, 0.0, ""), (0.025, 0.0, "lin"), (0.07, 22.0, "out"), (0.13, 18.0, "lin"), (0.27, -3.0, "io"),
           (0.36, 1.0, "io"), (T, 0.0, "io")]
    sobe = [(0.0, V(0, 0, 0), ""), (0.025, V(0, 0, 0), "lin"), (0.07, V(0.0, 0.07, 0.13), "out"),
            (0.13, V(0.0, 0.06, 0.11), "lin"), (0.27, V(0, -0.01, -0.015), "io"), (T, V(0, 0, 0), "io")]
    tronco = [(0.0, 0.0, ""), (0.025, 0.0, "lin"), (0.08, -9.0, "out"), (0.30, 1.5, "io"), (T, 0.0, "io")]
    cabeca = [(0.0, 0.0, ""), (0.03, 0.0, "lin"), (0.09, -14.0, "out"), (0.30, 3.0, "io"), (T, 0.0, "io")]
    quadril = [(0.0, V(0, 0, 0), ""), (0.03, V(0, 0, 0), "lin"), (0.10, V(0, 0.035, 0.01), "out"), (0.32, V(0, -0.005, -0.004), "io"),
               (T, V(0, 0, 0), "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
            L.ops.pop(b, None)
        L.loc("Hips", V(0, 0.01, -0.035) + track(quadril, t))
        L.add("Spine", 'X', 7 + track(tronco, t))
        L.add("Chest", 'X', 3 + track(tronco, t) * 0.5)
        L.add("Neck", 'X', -4 + track(cabeca, t))
        L.add("Head", 'X', 4)
        ombros_mira(L)
        # coice: os ombros sobem um pouco (nao vao para tras: o braco esquerdo nao estica demais)
        L.add("RightShoulder", 'Y', track(ang, t) * 0.10)
        L.add("LeftShoulder", 'Y', -track(ang, t) * 0.10)
        pes_parado(rig, L, 0.11, 0.09)
        Dp = pis.delta_peito(L)
        a = track(ang, t)
        eixo = V(1, 0, 0)                          # gira o cano para cima em volta do eixo lateral
        cabo = Dp.inverted() @ MIRA["cabo"] + track(sobe, t)
        R0 = Dp.to_3x3().inverted()
        F = R0 @ girar(MIRA["F"], eixo, a)
        U = R0 @ girar(MIRA["U"], eixo, a)
        # a mao esquerda acompanha a pistola, mas gira so 30% do coice
        Fa = R0 @ girar(MIRA["F"], eixo, a * 0.1)
        Ua = R0 @ girar(MIRA["U"], eixo, a * 0.1)
        pis.segurar(L, cabo, F, U, MIRA["pr"] + V(0, 0, a * 0.01), pole_l=(0.7, 0.1, -0.7), Dp=Dp, giro_apoio=(Fa, Ua))
        return L
    return T, fn


def make_recarregar(rig, pis):
    T = T_RECARGA
    P0, R1 = PRONTA, RECARGA
    pose_k = [(0.0, 0.0, ""), (0.12, 1.0, "io"), (RC["libera"] + 0.06, 1.0, "lin"), (T, 0.0, "io")]
    tranco = [(0.0, 0.0, ""), (RC["entra"], 0.0, "lin"), (RC["entra"] + 0.04, 1.0, "out"), (RC["entra"] + 0.16, 0.0, "io"),
              (RC["libera"], 0.0, "lin"), (RC["libera"] + 0.04, 1.6, "out"), (RC["libera"] + 0.20, 0.0, "io"), (T, 0.0, "lin")]
    olhar = [(0.0, 0.0, ""), (0.15, 1.0, "io"), (RC["libera"] + 0.05, 1.0, "lin"), (T, 0.0, "io")]

    def fn(t):
        L = Lc.LPose()
        I.base_pose(L)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
            L.ops.pop(b, None)
        L.loc("Hips", V(0, 0, -0.02))
        tronco_pronto(L, t, resp=False)
        o = track(olhar, t)
        L.add("Neck", 'X', 14 * o)                       # olha para a pistola
        L.add("UpperChest", 'Z', -6 * o)
        pes_parado(rig, L, 0.03, 0.03)
        Dp = pis.delta_peito(L)
        k = track(pose_k, t)
        tr = track(tranco, t)
        cabo = P0["cabo"].lerp(R1["cabo"], k) + V(0, 0, 0.012 * tr)
        F = P0["F"].normalized().lerp(R1["F"].normalized(), k)
        U = P0["U"].normalized().lerp(R1["U"].normalized(), k)
        F = girar(F, V(1, 0, 0), 6 * tr)
        U = girar(U, V(1, 0, 0), 6 * tr)
        Rm = rot_pistola(Dp.to_3x3() @ F, Dp.to_3x3() @ U)
        cabo_w = Dp @ cabo
        base_cabo = cabo_w + Rm @ (-DIR_CABO * 0.060)         # base do cabo (onde o carregador sai/entra)
        if t < RC["solta"] or t > RC["libera"] + 0.06:
            pis.segurar(L, cabo, F, U, P0["pr"], Dp=Dp)
            return L
        # mao esquerda: pega o carregador embaixo do cabo, leva ate a cintura e volta
        cintura = V(0.17, -0.10, 0.93)
        mag_fora = base_cabo + Rm @ (-DIR_CABO * 0.085)
        pts = [(RC["solta"], base_cabo + Rm @ V(0.03, 0.0, -0.02), ""), (RC["sai"], mag_fora, "io"),
               (RC["some"], mag_fora + V(0.02, 0.0, -0.03), "lin"), (0.55, cintura, "io"), (0.68, cintura + V(0.0, 0.01, 0.01), "lin"),
               (RC["volta"], mag_fora, "io"), (RC["entra"], base_cabo + Rm @ (-DIR_CABO * 0.01), "in"),
               (RC["libera"], base_cabo + Rm @ V(0.03, 0.0, -0.025), "out"), (RC["libera"] + 0.06, base_cabo + Rm @ V(0.03, 0.0, -0.02), "io")]
        pos = track(pts, t)
        w = track([(RC["solta"], 0.0, ""), (RC["some"], 0.0, "lin"), (0.50, 1.0, "io"), (0.72, 1.0, "lin"),
                   (RC["volta"] - 0.05, 0.0, "io")], t)
        no_cabo = pis.rot_mao("Left", Rm @ V(-0.4, -1.0, 0.0), Rm @ V(-1.0, 0.0, 0.0)).to_quaternion()   # palma no carregador
        cintura_q = pis.rot_mao("Left", V(0.15, -0.35, -1.0), V(-1.0, 0.25, 0.0)).to_quaternion()
        if no_cabo.dot(cintura_q) < 0:
            cintura_q = -cintura_q
        R3e = no_cabo.slerp(cintura_q, w).to_matrix()
        pole = V(1.0, 0.0, -1.0).lerp(V(1.0, 0.6, -0.6), w)
        pis.segurar(L, cabo, F, U, P0["pr"], apoio=False, mao_esq=(pos, pole, R3e), Dp=Dp)
        return L
    return T, fn


ANIMS = [
    ("Pistola_Pronta", make_pronta, True),
    ("Pistola_Mirar", make_mirar, True),
    ("Pistola_Atirar", make_atirar, False),
    ("Pistola_Recarregar", make_recarregar, False),
]


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    pis = Pistola(arm, rig, order)
    for nome, mk, loop in ANIMS:
        pis.ultimo_giro = {}
        T, fn = mk(rig, pis)
        Lc.build_action(rig, nome, T, fn, order, loop)
    pis.ultimo_giro = {}
    T, fn = make_locomocao(rig, pis, Lc.WALK, Lc.upper_walk, extra_andar)
    Lc.build_action(rig, "Pistola_Andar", T, fn, order, True)
    pis.ultimo_giro = {}
    T, fn = make_locomocao(rig, pis, Lc.RUN, Lc.upper_run, extra_correr)
    Lc.build_action(rig, "Pistola_Correr", T, fn, order, True)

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
