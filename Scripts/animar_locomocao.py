# -*- coding: utf-8 -*-
"""
Animacoes de locomocao do PersonagemBase (no lugar / "in place"):
  Andar         - ciclo de caminhada (1.0 s, ~1.0 m/s)
  Correr        - ciclo de corrida   (0.67 s, ~2.7 m/s)
  Andar_Inicio  - sai do idle e da o primeiro passo (termina igual ao inicio do "Andar")
  Andar_Parar   - comeca igual ao inicio do "Andar" e termina na pose do idle

As pernas usam IK analitico: o pe fica parado no chao durante o apoio (sem escorregar)
e o chao "anda" para tras na velocidade do personagem. A propriedade "chao" do Armature
guarda esse deslocamento (usada so nos GIFs de conferencia).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_locomocao.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I

ROOT = r"D:\PersonagemBase"
FBX_LOCO = os.path.join(ROOT, "Export", "PersonagemBase_Locomocao.fbx")
FPS = 30
SIDES = (("Left", 1), ("Right", -1))


def log(*a):
    print("[loco]", *a, flush=True)


def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def clamp01(x):
    return max(0.0, min(1.0, x))


# ------------------------------------------------------------------ parametros dos ciclos

WALK = dict(T=0.90, sf=0.60, S=1.40 * 0.60 * 0.90, strike=-15.0, strike_end=0.08, off=35.0, off_start=0.42,
            dy=0.0, hip_base=-0.066, hip_amp=0.020, hip_phase=0.33, hip_sign=+1, lat=0.022,
            c1=(0.0, -0.05, 0.10), c2=(0.0, -0.08, 0.06))
# corrida refeita com base nas referencias (contato > baixo > impulso > voo, 20 quadros a 30 fps):
#  - pe pousa quase embaixo do corpo; o corpo fica mais baixo logo depois do contato ("down")
#  - sobe e desce ~6 cm (mais alto no voo, com os dois pes no ar)
#  - no balanco o calcanhar sobe atras e depois o joelho vai a frente (o joelho segue o pe)
# corrida de guerreiro (RPG de acao em terceira pessoa): pesada, firme e determinada
#  - centro de gravidade mais baixo (joelhos mais dobrados) e pouco quique (~3 cm)
#  - mais tempo com o pe no chao, pisada com peso e impulso forte
#  - joelho e calcanhar controlados (nada de joelho alto ou calcanhar no gluteo)
RUN = dict(T=20 / 30, sf=0.38, S=0.684, strike=-4.0, strike_end=0.06, off=38.0, off_start=0.20,
           dy=0.08, hip_base=-0.078, hip_amp=0.016, hip_phase=0.10, hip_sign=-1, lat=0.010,
           c1=(0.0, 0.05, 0.17), c2=(0.0, -0.10, 0.11), swing_run=True,
           recuperacao_z=0.27, joelho_z=0.24)
for P in (WALK, RUN):
    P["v"] = P["S"] / (P["sf"] * P["T"])          # velocidade de deslocamento (m/s)


class Rig:
    """Dados de repouso do esqueleto (T-pose) usados pelo IK."""

    def __init__(self, arm):
        self.arm = arm
        b = arm.data.bones
        self.feet = {}
        for side, s in SIDES:
            hip = b[side + "UpperLeg"].head_local.copy()
            knee = b[side + "LowerLeg"].head_local.copy()
            ankle = b[side + "Foot"].head_local.copy()
            ball = b[side + "Toes"].head_local.copy()
            heel = Vector((ankle.x, ankle.y + 0.045, 0.0))
            self.feet[side] = dict(hip=hip, ankle=ankle, ball=ball, heel=heel,
                                   L1=(knee - hip).length, L2=(ankle - knee).length)
        self.walk_x = {side: self.feet[side]["ankle"].x * 0.92 for side, s in SIDES}
        self.arms = {}
        for side, s in SIDES:
            sh = b[side + "UpperArm"].head_local
            el = b[side + "LowerArm"].head_local
            wr = b[side + "Hand"].head_local
            self.arms[side] = dict(L1=(el - sh).length, L2=(wr - el).length)
        log("pernas: coxa %.3f canela %.3f | tornozelo repouso %s" % (
            self.feet["Left"]["L1"], self.feet["Left"]["L2"], tuple(round(c, 3) for c in self.feet["Left"]["ankle"])))

    def foot(self, side, x, y, pitch, pivot, lift=0.0):
        """Pe rigido: tornozelo levado para (x, y), girado 'pitch' graus em X em torno do pivo."""
        F = self.feet[side]
        off = Vector((x - F["ankle"].x, y - F["ankle"].y, lift))
        R = Matrix.Rotation(math.radians(pitch), 3, 'X')
        pv = F[pivot] + off
        ankle = pv + R @ (F["ankle"] + off - pv)
        return ankle, R


class LPose:
    def __init__(self):
        self.ops = {}
        self.legs = {}
        self.chao = 0.0
        self.max_reach = 0.0

    def add(self, bone, axis, deg):
        if abs(deg) > 1e-6:
            self.ops.setdefault(bone, []).append(('rot', axis, deg))

    def loc(self, bone, vec):
        self.ops.setdefault(bone, []).insert(0, ('loc', Vector(vec)))

    def leg(self, side, ankle, R_foot, R_toes, pole=None):
        """IK de perna: tornozelo, rotacao do pe e dos dedos; 'pole' = para onde o joelho aponta."""
        self.legs[side] = (ankle, R_foot, R_toes)
        if pole is not None:
            self.leg_poles = getattr(self, "leg_poles", {})
            self.leg_poles[side] = Vector(pole)

    def arm(self, side, wrist, pole, hand_dir=None):
        """IK de braco: posiciona o punho; o cotovelo aponta para 'pole'."""
        self.arms = getattr(self, "arms", {})
        self.arms[side] = (Vector(wrist), Vector(pole), hand_dir)


# ------------------------------------------------------------------ pes (apoio / balanco)

def stance(rig, side, p, P, x=None, yc=None):
    """Pe apoiado: p de 0 (toque do calcanhar) ate sf (saida dos dedos)."""
    yc = rig.feet[side]["ankle"].y + P["dy"] if yc is None else yc
    x = rig.walk_x[side] if x is None else x
    y = yc - P["S"] / 2 + P["S"] * (p / P["sf"])
    if p < P["strike_end"]:
        pitch = P["strike"] * (1 - smooth(p / P["strike_end"]))
        ankle, R = rig.foot(side, x, y, pitch, "heel")
        return ankle, R, R, y
    if p > P["off_start"]:
        pitch = P["off"] * smooth((p - P["off_start"]) / (P["sf"] - P["off_start"]))
        ankle, R = rig.foot(side, x, y, pitch, "ball")
        return ankle, R, Matrix.Identity(3), y          # dedos continuam planos no chao
    ankle, R = rig.foot(side, x, y, 0.0, "ankle")
    return ankle, R, R, y


def bezier(p0, p1, p2, p3, u):
    a = 1 - u
    return p0 * a ** 3 + p1 * 3 * a * a * u + p2 * 3 * a * u * u + p3 * u ** 3


def swing(rig, side, u, A0, pitch0, A1, pitch1, P, toes_flat_start=True):
    c1 = Vector(P["c1"])
    c2 = Vector(P["c2"])
    s = smooth(u)
    ankle = bezier(A0, A0 + c1, A1 + c2, A1, s)
    pitch = pitch0 + (pitch1 - pitch0) * smooth(u)
    R = Matrix.Rotation(math.radians(pitch), 3, 'X')
    if toes_flat_start:
        k = smooth(u / 0.35)
        Rt = Matrix.Identity(3).to_quaternion().slerp(R.to_quaternion(), k).to_matrix()
    else:
        Rt = R
    return ankle, R, Rt


def cycle_leg(rig, side, t, P):
    """Perna num ciclo continuo (andar/correr). Esquerda toca o chao em t=0."""
    ph = 0.0 if side == "Left" else 0.5
    p = (t / P["T"] + ph) % 1.0
    if p < P["sf"]:
        ankle, R, Rt, y = stance(rig, side, p, P)
        return ankle, R, Rt
    u = (p - P["sf"]) / (1 - P["sf"])
    A_off, _, _, _ = stance(rig, side, P["sf"], P)
    A_on, _, _, _ = stance(rig, side, 0.0, P)
    if P.get("swing_run"):
        return swing_run(rig, side, u, A_off, A_on, P)
    return swing(rig, side, u, A_off, P["off"], A_on, P["strike"], P)


def catmull(pts, u):
    """Curva suave que passa por todos os pontos (Catmull-Rom)."""
    n = len(pts) - 1
    x = max(0.0, min(0.9999, u)) * n
    i = int(x)
    s = x - i
    p0 = pts[max(i - 1, 0)]
    p1, p2 = pts[i], pts[i + 1]
    p3 = pts[min(i + 2, n)]
    return 0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s * s + (-p0 + 3 * p1 - 3 * p2 + p3) * s ** 3)


def swing_run(rig, side, u, A_off, A_on, P):
    """Balanco da corrida: sai do chao atras, o calcanhar sobe em direcao ao gluteo,
    o joelho vai a frente com a perna dobrada e a canela estica para pousar embaixo do corpo."""
    F = rig.feet[side]
    yc = F["ankle"].y + P["dy"]
    atras_alto = Vector((A_off.x, A_off.y - 0.08, P.get("recuperacao_z", 0.36)))   # calcanhar sobe atras
    frente_alto = Vector((A_on.x, yc - 0.12, P.get("joelho_z", 0.30)))            # joelho a frente, pe ainda alto
    antes = A_on + Vector((0.0, -0.03, 0.06))                   # canela estica e o pe desce
    ankle = catmull([A_off, atras_alto, frente_alto, antes, A_on], smooth(u) * 0.6 + u * 0.4)
    pitch = track_simple([(0.0, P["off"]), (0.35, 80.0), (0.72, 8.0), (1.0, P["strike"])], u)
    R = Matrix.Rotation(math.radians(pitch), 3, 'X')
    k = smooth(u / 0.3)
    Rt = Matrix.Identity(3).to_quaternion().slerp(R.to_quaternion(), k).to_matrix()
    return ankle, R, Rt


def track_simple(keys, u):
    if u <= keys[0][0]:
        return keys[0][1]
    for (u0, v0), (u1, v1) in zip(keys, keys[1:]):
        if u <= u1:
            return v0 + (v1 - v0) * smooth((u - u0) / (u1 - u0))
    return keys[-1][1]


# ------------------------------------------------------------------ parte de cima do corpo

def hip_height(t, P):
    return P["hip_base"] + P["hip_sign"] * P["hip_amp"] * math.cos(4 * math.pi * (t / P["T"] - P["hip_phase"]))


def hip_lateral(t, P):
    """Desloca o quadril para o lado da perna apoiada (~5 cm pico a pico na caminhada)."""
    return P["lat"] * math.sin(2 * math.pi * t / P["T"])


def upper_walk(L, t, k):
    """Caminhada polida (referencias: poses contact/down/passing/up, determinantes da marcha)."""
    T = WALK["T"]
    w = 2 * math.pi * t / T
    c, s_ = math.cos(w), math.sin(w)
    # pelve: giro de +-5 graus e queda de ~4 graus para o lado da perna no ar
    L.add("Hips", 'Z', -5 * c * k)
    L.add("Hips", 'Y', -4 * s_ * k)
    # coluna compensa a pelve (ombros giram ao contrario do quadril)
    L.add("Spine", 'X', 3 * k)
    L.add("Spine", 'Y', 2.5 * s_ * k)
    L.add("Spine", 'Z', 2.5 * c * k)
    L.add("Chest", 'Y', 1.2 * s_ * k)
    L.add("UpperChest", 'Z', 4.5 * c * k)
    # arrasto: no ponto mais baixo o peito fica um pouco para tras e depois alcanca o quadril
    drag = math.cos(4 * math.pi * (t / T - 0.08 - 0.06))
    L.add("Chest", 'X', -1.0 * drag * k)
    # cabeca: segue o corpo com atraso e se mantem olhando para frente
    L.add("Neck", 'X', (-2 + 1.2 * math.cos(4 * math.pi * (t / T - 0.08 - 0.10))) * k)
    L.add("Neck", 'Z', -2 * c * k)
    L.add("Head", 'Y', -1.5 * s_ * k)
    # bracos em cadeia: ombro lidera, antebraco e mao atrasam (overlap)
    for side, sg in SIDES:
        sgn = 1 if side == "Left" else -1
        a = c * sgn                                     # +1 = braco atras
        a1 = math.cos(w - 0.35) * sgn                   # antebraco atrasado
        a2 = math.cos(w - 0.75) * sgn                   # mao mais atrasada
        L.add(side + "Shoulder", 'Z', -sg * 2 * a * k)  # ombro acompanha o braco
        L.add(side + "UpperArm", 'Y', sg * 2 * k)
        L.add(side + "UpperArm", 'X', 16 * a * k)
        L.add(side + "LowerArm", 'X', -(6 + 14 * (0.5 - 0.5 * a1)) * k)
        L.add(side + "Hand", 'X', 7 * a2 * k)


def upper_run(L, t, k):
    """Corrida de guerreiro: costas inclinadas e curvadas para frente, ombros engajados,
    antebracos a ~45 graus em direcao ao peitoral (virados de lado, nao retos para frente),
    punhos fechados, bracos bombeando forte, cabeca firme olhando adiante."""
    w = 2 * math.pi * t / RUN["T"]
    c, s_ = math.cos(w), math.sin(w)
    # costas inclinadas e curvadas para frente
    L.add("Hips", 'X', 10 * k)
    L.add("Spine", 'X', 8 * k)
    L.add("Chest", 'X', 6 * k)
    L.add("UpperChest", 'X', 5 * k)
    L.add("Hips", 'Z', -5 * c * k)
    L.add("Hips", 'Y', -1.5 * s_ * k)
    L.add("Spine", 'Z', 2.5 * c * k)
    L.add("UpperChest", 'Z', 7 * c * k)                 # ombros conduzem (giro contrario ao quadril)
    # pisada com peso: o tronco "assenta" logo depois do contato
    assenta = math.cos(4 * math.pi * (t / RUN["T"] - 0.12))
    L.add("Chest", 'X', 1.5 * assenta * k)
    # cabeca firme olhando adiante (compensa a inclinacao das costas)
    L.add("Neck", 'X', -(24 + 1.5 * assenta) * k)
    L.add("Head", 'X', -2 * k)
    L.add("Neck", 'Z', -2.5 * c * k)
    for side, sg in SIDES:
        sgn = 1 if side == "Left" else -1
        a = c * sgn                                     # +1 = braco atras
        a1 = math.cos(w - 0.25) * sgn                   # antebraco levemente atrasado
        L.add(side + "Shoulder", 'Y', -sg * 2 * k)      # ombros engajados
        L.add(side + "UpperArm", 'Y', -sg * 6 * k)      # cotovelos um pouco abertos
        L.add(side + "UpperArm", 'X', (26 * a if a > 0 else 16 * a) * k)    # bombeia mais para tras
        L.add(side + "LowerArm", 'X', -(102 - 10 * max(0.0, -a1)) * k)      # antebraco horizontal (compensa a inclinacao)
        L.add(side + "LowerArm", 'Z', -sg * 68 * k)     # antebraco a ~45 graus para o peitoral (de lado)
        L.add(side + "Hand", 'X', -8 * k)               # punho fechado e firme


# ------------------------------------------------------------------ poses de cada animacao

def pose_cycle(rig, t, P, upper):
    L = LPose()
    I.base_pose(L)
    upper(L, t, 1.0)
    L.loc("Hips", (hip_lateral(t, P), 0, hip_height(t, P)))
    for side, s in SIDES:
        L.leg(side, *cycle_leg(rig, side, t, P))
    L.chao = P["v"] * t
    return L


def make_andar(rig):
    return lambda t: pose_cycle(rig, t, WALK, upper_walk)


def make_correr(rig):
    return lambda t: pose_cycle(rig, t, RUN, upper_run)


# comecar a andar com ACELERACAO CONSTANTE (a Unity usa a mesma aceleracao: o pe nao escorrega).
#  - o corpo ja comeca a ir para frente no primeiro quadro (nada de ficar parado "pensando")
#  - a perna esquerda da o primeiro passo; a direita fica apoiada e o corpo passa por cima dela
#  - termina igual ao Andar na fase FASE_FIM_INICIO (pe direito saindo do chao, esquerdo ja apoiado)
FASE_FIM_INICIO = 0.1
T_START = 2 * (WALK["sf"] / 2) * WALK["T"]           # = 0.6 T: com a = v / T_START o pe direito vai de 0.3 a 0.6
ACEL_ANDAR = WALK["v"] / T_START
T_STOP = 1.0
DESACEL_ANDAR = WALK["v"] / (0.6 * WALK["T"])         # parar: o pe esquerdo vai de 0 a 0.3 desacelerando


def make_inicio(rig):
    P = WALK
    T, S, sf, v = P["T"], P["S"], P["sf"], P["v"]
    G = rig.feet["Left"]
    yc_l = G["ankle"].y + P["dy"]

    def chao(t):
        return 0.5 * ACEL_ANDAR * t * t

    def y_local(side, p):
        return rig.feet[side]["ankle"].y + P["dy"] - S / 2 + S * p / sf

    def p_de_y(side, y):
        return (y - (rig.feet[side]["ankle"].y + P["dy"] - S / 2)) * sf / S

    # pe esquerdo: pousa o calcanhar em t_toque e fica plantado ate o fim
    t_toque = T_START - FASE_FIM_INICIO * T
    y_fim = y_local("Left", FASE_FIM_INICIO)
    y_toque = y_fim - (chao(T_START) - chao(t_toque))
    p_toque = p_de_y("Left", y_toque)
    t_sobe = 0.10                                        # calcanhar esquerdo sobe antes de sair do chao

    def fn(t):
        u = t / T_START
        L = LPose()
        I.base_pose(L)
        tw = t - T_START + FASE_FIM_INICIO * T            # no fim: igual ao Andar em FASE_FIM_INICIO
        k = smooth(u)
        upper_walk(L, tw, k)
        lat = -0.015 * math.sin(math.pi * clamp01(u / 0.55)) + hip_lateral(tw, P) * k
        L.loc("Hips", (lat, 0, hip_height(tw, P) * smooth(u / 0.8)))
        c = chao(t)
        L.chao = c
        # perna direita: apoiada, o corpo passa por cima dela (p de 0.3 a 0.6)
        F = rig.feet["Right"]
        xr = F["ankle"].x + (rig.walk_x["Right"] - F["ankle"].x) * smooth(u / 0.8)
        p_r = 0.3 + c * sf / S
        A, R, Rt, _ = stance(rig, "Right", p_r, P, x=xr)
        L.leg("Right", A, R, Rt)
        # perna esquerda
        x0 = G["ankle"].x
        if t < t_sobe:
            pitch = 25 * smooth(t / t_sobe)
            A, R = rig.foot("Left", x0, G["ankle"].y + c, pitch, "ball")      # plantada (o corpo ja anda)
            L.leg("Left", A, R, Matrix.Identity(3))
        elif t < t_toque:
            A0, _ = rig.foot("Left", x0, G["ankle"].y + chao(t_sobe), 25, "ball")
            A1, _, _, _ = stance(rig, "Left", p_toque, P)
            L.leg("Left", *swing(rig, "Left", (t - t_sobe) / (t_toque - t_sobe), A0, 25, A1, P["strike"], P))
        else:
            p_l = p_de_y("Left", y_toque + (c - chao(t_toque)))
            A, R, Rt, _ = stance(rig, "Left", p_l, P)
            L.leg("Left", A, R, Rt)
        return L
    return fn


def make_parar(rig):
    P = WALK
    T = P["T"]

    def fn(t):
        u = t / T_STOP
        L = LPose()
        I.base_pose(L)
        k = 1 - smooth(u / 0.75)
        upper_walk(L, t, k)
        fade = 1 - smooth((t - 0.15) / 0.75)
        L.loc("Hips", (hip_lateral(t, P) * k, 0, hip_height(min(t, 0.08), P) * fade))
        # perna esquerda: apoiada na frente, o corpo desacelera (desaceleracao constante) ate ficar sobre ela
        x_ = clamp01(t / (0.6 * T))
        p_l = 0.3 * (2 * x_ - x_ * x_)
        A, R, Rt, y_l = stance(rig, "Left", p_l, P)
        L.leg("Left", A, R, Rt)
        L.chao = y_l - stance(rig, "Left", 0.0, P)[3]
        # perna direita: termina o passo e pousa ao lado da esquerda
        if t < 0.1 * T:
            A, R, Rt, _ = stance(rig, "Right", 0.5 + t / T, P)
            L.leg("Right", A, R, Rt)
        else:
            A0, _, _, _ = stance(rig, "Right", P["sf"], P)
            x_end = rig.walk_x["Right"]
            A1, _ = rig.foot("Right", x_end, stance(rig, "Left", 0.3, P)[3] - rig.feet["Left"]["ankle"].y + rig.feet["Right"]["ankle"].y, 0.0, "ankle")
            stop_swing = dict(P, c1=(0.0, -0.04, 0.07), c2=(0.0, 0.0, 0.04))
            L.leg("Right", *swing(rig, "Right", clamp01((t - 0.1 * T) / (0.45 * T)), A0, P["off"], A1, 0.0, stop_swing))
        return L
    return fn


def pitch_of(R):
    return math.degrees(R.to_euler().x)


T_RUN_START = 0.6
T_RUN_STOP = 1.2


def make_correr_inicio(rig):
    """Sai do idle correndo: antecipacao (abaixa e inclina), empurra com o pe direito
    e o pe esquerdo da o primeiro passo. Termina igual ao 'Correr' em t=0."""
    P = RUN
    T = T_RUN_START

    def chao(t):                                  # velocidade sobe de 0 ate a da corrida
        return P["v"] * T / 2.5 * clamp01(t / T) ** 2.5

    t_off = 0.45                                  # pe direito sai do chao

    def fn(t):
        u = t / T
        L = LPose()
        I.base_pose(L)
        tr = t - T
        k = smooth(u)
        upper_run(L, tr, k)
        acel = math.sin(math.pi * clamp01(u / 0.85))   # inclinacao extra de aceleracao
        L.add("Spine", 'X', 7 * acel)
        L.add("Chest", 'X', 3 * acel)
        L.add("Neck", 'X', -7 * acel)
        z = hip_height(tr, P) * smooth(u / 0.8) - 0.03 * math.sin(math.pi * clamp01(u / 0.45))
        L.loc("Hips", (hip_lateral(tr, P) * k, 0, z))
        L.chao = chao(t)
        # perna direita: apoiada, empurra o chao e sai
        F = rig.feet["Right"]
        xr = F["ankle"].x + (rig.walk_x["Right"] - F["ankle"].x) * smooth(u)
        if t <= t_off:
            pitch = 40 * smooth((t - 0.22) / (t_off - 0.22))
            A, R = rig.foot("Right", xr, F["ankle"].y + chao(t), pitch, "ball")
            L.leg("Right", A, R, Matrix.Identity(3) if pitch > 0.01 else R)
        else:
            A0, _ = rig.foot("Right", xr, F["ankle"].y + chao(t_off), 40, "ball")
            A1, R1, _ = cycle_leg(rig, "Right", 0.0, P)
            sw = dict(P, c1=(0.0, 0.03, 0.08), c2=(0.0, 0.03, 0.04))
            L.leg("Right", *swing(rig, "Right", (t - t_off) / (T - t_off), A0, 40, A1, pitch_of(R1), sw))
        # perna esquerda: calcanhar sobe e da o primeiro passo
        G = rig.feet["Left"]
        if u < 0.25:
            pitch = 30 * smooth((u - 0.05) / 0.2)
            A, R = rig.foot("Left", G["ankle"].x, G["ankle"].y, pitch, "ball")
            L.leg("Left", A, R, Matrix.Identity(3))
        else:
            A0, _ = rig.foot("Left", G["ankle"].x, G["ankle"].y, 30, "ball")
            A1, _, _, _ = stance(rig, "Left", 0.0, P)
            sw = dict(P, c1=(0.0, 0.0, 0.16), c2=(0.0, -0.08, 0.10))
            L.leg("Left", *swing(rig, "Left", (u - 0.25) / 0.75, A0, 30, A1, P["strike"], sw))
        return L
    return fn


def make_correr_parar(rig):
    """Freada de velocista com UM pe so: ele continua correndo normalmente ate o pe direito pisar
    bem a frente; toda a desaceleracao acontece nesse apoio (joelhos dobram, tronco vai para tras,
    bracos a frente para equilibrar). O pe esquerdo fica no ar e so pousa ao lado do direito depois
    que o corpo ja parou. Comeca igual ao 'Correr' em t=0 e termina na pose do idle."""
    P = RUN
    v = P["v"]
    t_plant = 0.30                                # pe direito pisa a frente (logo apos o voo)
    Db = 0.33                                     # distancia que o corpo ainda anda sobre o pe que freia
    Tb = Db * 2.5 / v                             # tempo da freada (~0.35 s)
    t_land_l = t_plant + Tb + 0.12                # pe esquerdo pousa ao lado, ja parado

    def chao(t):
        if t <= t_plant:
            return v * t                          # ainda na velocidade da corrida
        x = clamp01((t - t_plant) / Tb)
        return v * t_plant + Db * (1 - (1 - x) ** 2.5)

    def bell(t, a, b):
        return math.sin(math.pi * clamp01((t - a) / (b - a)))

    def fn(t):
        L = LPose()
        I.base_pose(L)
        k = 1 - smooth((t - 0.22) / 0.3)          # o ciclo de corrida continua ate o pe frear
        upper_run(L, t, k)
        freio = smooth((t - t_plant + 0.04) / 0.16) * (1 - smooth((t - 0.75) / 0.4))
        L.add("Hips", 'X', -5 * freio)
        L.add("Spine", 'X', -7 * freio)
        L.add("Chest", 'X', -3 * freio)
        L.add("Neck", 'X', 8 * freio)
        L.add("Spine", 'X', 2.5 * bell(t, 0.8, 1.2))      # pequena acomodacao no fim
        for side, sg in SIDES:
            L.add(side + "UpperArm", 'Y', -sg * 10 * freio)   # bracos abrem um pouco
            L.add(side + "UpperArm", 'X', -28 * freio)        # e vao para frente (equilibrio)
            L.add(side + "LowerArm", 'X', -35 * freio)
        # quadril: corre normal, abaixa forte durante a freada e depois sobe ate o idle
        if t < t_plant:
            z = hip_height(t, P)
        elif t < t_plant + Tb * 0.8:
            z0 = hip_height(t_plant, P)
            z = z0 + (-0.11 - z0) * smooth((t - t_plant) / (Tb * 0.8))
        else:
            z = -0.11 * (1 - smooth((t - t_plant - Tb * 0.8) / 0.5))
        L.loc("Hips", (hip_lateral(t, P) * k, 0, z))
        L.chao = chao(t)

        # pe direito (o unico que freia): termina o balanco e planta bem a frente, calcanhar primeiro
        F = rig.feet["Right"]
        x_r = rig.walk_x["Right"]
        y_plant = F["ankle"].y - Db
        if t < t_plant:
            A0, R0, _ = cycle_leg(rig, "Right", 0.0, P)
            A1, _ = rig.foot("Right", x_r, y_plant, -22, "heel")
            sw = dict(P, c1=(0.0, -0.12, 0.12), c2=(0.0, -0.10, 0.10))
            L.leg("Right", *swing(rig, "Right", t / t_plant, A0, pitch_of(R0), A1, -22, sw, toes_flat_start=False))
        else:
            y = y_plant + chao(t) - chao(t_plant)
            pitch = -22 * (1 - smooth((t - t_plant) / 0.16))
            A, R = rig.foot("Right", x_r, y, pitch, "heel")
            L.leg("Right", A, R, R)

        # pe esquerdo: termina o apoio normal da corrida, sai do chao, fica no ar durante a freada
        # e pousa ao lado do direito quando o corpo ja parou
        G = rig.feet["Left"]
        x_l = rig.walk_x["Left"]
        t_off_l = P["sf"] * P["T"]                # fim do apoio normal da corrida
        if t < t_off_l:
            A, R, Rt = cycle_leg(rig, "Left", t, P)
            L.leg("Left", A, R, Rt)
        elif t < t_land_l:
            A0, _, _, _ = stance(rig, "Left", P["sf"], P)
            A1, _ = rig.foot("Left", x_l, G["ankle"].y, 0.0, "ankle")
            sw = dict(P, c1=(0.0, 0.04, 0.14), c2=(0.0, 0.0, 0.06))
            L.leg("Left", *swing(rig, "Left", (t - t_off_l) / (t_land_l - t_off_l), A0, P["off"], A1, 0.0, sw))
        else:
            A, R = rig.foot("Left", x_l, G["ankle"].y, 0.0, "ankle")
            L.leg("Left", A, R, R)
        return L
    return fn


# ------------------------------------------------------------------ aplicacao no esqueleto

def apply_lpose(rig, L, order):
    arm = rig.arm
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    upd = bpy.context.view_layer.update
    for pb in order:
        n = pb.name
        for op in L.ops.get(n, []):
            if op[0] == 'loc':
                pb.matrix = Matrix.Translation(op[1]) @ pb.matrix
            else:
                h = pb.head.copy()
                R = Matrix.Rotation(math.radians(op[2]), 4, op[1])
                pb.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
            upd()
        for side, s in SIDES:
            if side not in getattr(L, "arms", {}):
                continue
            wrist, pole, hand_dir = L.arms[side]
            A = rig.arms[side]
            if n == side + "UpperArm":
                H = pb.head.copy()
                d_vec = wrist - H
                d = min(d_vec.length, (A["L1"] + A["L2"]) * 0.995)
                dirv = d_vec.normalized()
                a = (A["L1"] ** 2 - A["L2"] ** 2 + d * d) / (2 * d)
                h = math.sqrt(max(A["L1"] ** 2 - a * a, 0.0))
                pl = (pole - dirv * pole.dot(dirv)).normalized()
                cotovelo = H + dirv * a + pl * h
                if getattr(L, "dobradica", False):
                    # braco anatomico: o cotovelo so dobra como dobradica (cabe nos musculos do Humanoid da Unity)
                    u = (cotovelo - H).normalized()
                    f = (wrist - cotovelo).normalized()
                    nrm = u.cross(f)
                    if nrm.length < 1e-4:
                        nrm = u.cross(pl)
                    nrm.normalize()
                    L._dobra = getattr(L, "_dobra", {})
                    L._dobra[side] = nrm
                    girar_osso_dobradica(arm, pb, u, nrm, side)
                else:
                    aim(pb, cotovelo)
            elif n == side + "LowerArm":
                if getattr(L, "dobradica", False) and side in getattr(L, "_dobra", {}):
                    f = (wrist - pb.head).normalized()
                    girar_osso_dobradica(arm, pb, f, L._dobra[side], side,
                                         mao=hand_dir if isinstance(hand_dir, Matrix) else None)
                else:
                    aim(pb, wrist)
            elif n == side + "Hand" and hand_dir is not None:
                if isinstance(hand_dir, Matrix):
                    set_world_rot(arm, pb, hand_dir)        # rotacao completa da mao (ex.: segurando a espada)
                else:
                    aim(pb, pb.head + Vector(hand_dir))
        for side, s in SIDES:
            if side not in L.legs:
                continue
            ankle, R_foot, R_toes = L.legs[side]
            F = rig.feet[side]
            if n == side + "UpperLeg":
                H = pb.head.copy()
                d_vec = ankle - H
                d = d_vec.length
                L.max_reach = max(L.max_reach, d / (F["L1"] + F["L2"]))
                d = min(d, (F["L1"] + F["L2"]) * 0.9995)
                dirv = d_vec.normalized()
                a = (F["L1"] ** 2 - F["L2"] ** 2 + d * d) / (2 * d)
                h = math.sqrt(max(F["L1"] ** 2 - a * a, 0.0))
                pole = getattr(L, "leg_poles", {}).get(side, Vector((0, -1, 0)))
                pole = (pole - dirv * pole.dot(dirv)).normalized()
                knee = H + dirv * a + pole * h
                aim(pb, knee)
            elif n == side + "LowerLeg":
                aim(pb, ankle)
            elif n == side + "Foot":
                set_world_rot(arm, pb, R_foot)
            elif n == side + "Toes":
                set_world_rot(arm, pb, R_toes)


def _frame(d, h):
    d = d.normalized()
    h = (h - d * h.dot(d)).normalized()
    return Matrix((d, h, d.cross(h))).transposed()


def girar_osso_dobradica(arm, pb, direcao, dobra, side, mao=None):
    """Gira o osso do braco para 'direcao' com o eixo da dobra do cotovelo = 'dobra'.
    Antebraco com 'mao' (rotacao da mao): o giro do antebraco no proprio eixo leva a torcao da mao
    (no Humanoid a mao nao torce: so o antebraco)."""
    rest = arm.data.bones[pb.name].matrix_local.to_3x3()
    d_rest = rest @ Vector((0, 1, 0))
    h_rest = Vector((0, 0, 1 if side == "Right" else -1))       # na pose T o cotovelo dobra para frente
    Q = _frame(direcao, dobra) @ _frame(d_rest, h_rest).transposed()
    W = Q @ rest
    if mao is not None:
        hr3 = arm.data.bones[side + "Hand"].matrix_local.to_3x3()
        Hw = mao @ hr3
        delta = (W.transposed() @ Hw) @ (rest.transposed() @ hr3).transposed()
        q = delta.to_quaternion()
        tw = Quaternion((q.w, 0.0, q.y, 0.0))
        if tw.magnitude > 1e-6:
            tw.normalize()
            W = W @ tw.to_matrix()
    pb.matrix = Matrix.Translation(pb.head.copy()) @ W.to_4x4()
    bpy.context.view_layer.update()


def aim(pb, target):
    h = pb.head.copy()
    cur = (pb.tail - pb.head).normalized()
    want = (target - h).normalized()
    q = cur.rotation_difference(want)
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()


def set_world_rot(arm, pb, R3):
    rest = arm.data.bones[pb.name].matrix_local.to_3x3()
    pb.matrix = Matrix.Translation(pb.head) @ (R3 @ rest).to_4x4()
    bpy.context.view_layer.update()


def build_action(rig, name, length, fn, order, loop):
    arm = rig.arm
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    frames = int(round(length * FPS))
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    worst = 0.0
    for f in range(0, frames + 1):
        t = (f % frames) / FPS if loop else f / FPS
        L = fn(t)
        apply_lpose(rig, L, order)
        worst = max(worst, L.max_reach)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
        arm["chao"] = L.chao + (0.0 if not loop or f < frames else 0.0)
        arm.keyframe_insert('["chao"]', frame=f)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%-13s %3d quadros (%.2f s) | maior extensao da perna %.0f%%" % (name, frames, length, worst * 100))
    return act


ANIMS = [
    ("Andar", WALK["T"], make_andar, True),
    ("Correr", RUN["T"], make_correr, True),
    ("Andar_Inicio", T_START, make_inicio, False),
    ("Andar_Parar", T_STOP, make_parar, False),
    ("Correr_Inicio", T_RUN_START, make_correr_inicio, False),
    ("Correr_Parar", T_RUN_STOP, make_correr_parar, False),
]


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Rig(arm)
    order = I.bone_order(arm)
    log("velocidades: andar %.2f m/s | correr %.2f m/s" % (WALK["v"], RUN["v"]))
    log("comecar a andar: %.2f s, aceleracao %.2f m/s2 | parar: desaceleracao %.2f m/s2" % (T_START, ACEL_ANDAR, DESACEL_ANDAR))
    acts = [build_action(rig, n, L, mk(rig), order, loop) for n, L, mk, loop in ANIMS]

    # exporta o esqueleto + actions (a Unity filtra os clips de locomocao pelo nome)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.ops.export_scene.fbx(
        filepath=FBX_LOCO, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    log("FBX de locomocao:", FBX_LOCO)
    arm.animation_data.action = None
    bpy.ops.wm.save_as_mainfile(filepath=bpy.data.filepath, compress=True)
    log("blend salvo")


if __name__ == "__main__":
    main()
