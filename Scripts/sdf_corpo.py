# -*- coding: utf-8 -*-
"""
Definicao parametrica do corpo (campo de distancia assinada - SDF) em numpy.
Unidades: metros. Eixos Blender: +X = lado ESQUERDO do personagem, -Y = frente, +Z = cima.
O personagem esta em T-pose, com 1.70 m de altura (pes em z=0).

Usado por gerar_personagem.py para:
  * gerar a malha base (amostrando o campo numa grade de voxels e extraindo a isosuperficie)
  * gerar os shape keys (Musculoso / Pesado / Magro) projetando os vertices em variantes do campo
"""
import numpy as np

# ---------------------------------------------------------------- primitivas

def _dot(a, b):
    return np.einsum('ij,ij->i', a, b)


class Ellipsoid:
    def __init__(self, c, r):
        self.c = np.asarray(c, np.float64)
        self.r = np.maximum(np.asarray(r, np.float64), 1e-4)

    def sdf(self, P):
        q = (P - self.c)
        k0 = np.linalg.norm(q / self.r, axis=1)
        k1 = np.linalg.norm(q / (self.r * self.r), axis=1)
        return k0 * (k0 - 1.0) / np.maximum(k1, 1e-9)

    def bbox(self):
        return self.c - self.r, self.c + self.r


class RoundCone:
    """Cone arredondado (capsula afunilada) de a ate b com raios r1 e r2 (Inigo Quilez)."""

    def __init__(self, a, b, r1, r2):
        self.a = np.asarray(a, np.float64)
        self.b = np.asarray(b, np.float64)
        self.r1 = float(r1)
        self.r2 = float(r2)

    def sdf(self, P):
        a, b, r1, r2 = self.a, self.b, self.r1, self.r2
        ba = b - a
        l2 = float(np.dot(ba, ba))
        rr = r1 - r2
        a2 = l2 - rr * rr
        il2 = 1.0 / l2
        pa = P - a
        y = pa @ ba
        z = y - l2
        v = pa * l2 - np.outer(y, ba)
        x2 = _dot(v, v)
        y2 = y * y * l2
        z2 = z * z * l2
        k = np.sign(rr) * rr * rr * x2
        d_tip = np.sqrt(x2 + z2) * il2 - r2
        d_base = np.sqrt(x2 + y2) * il2 - r1
        d_side = (np.sqrt(np.maximum(x2 * a2 * il2, 0.0)) + y * rr) * il2 - r1
        return np.where(np.sign(z) * a2 * z2 > k, d_tip,
                        np.where(np.sign(y) * a2 * y2 < k, d_base, d_side))

    def bbox(self):
        lo = np.minimum(self.a - self.r1, self.b - self.r2)
        hi = np.maximum(self.a + self.r1, self.b + self.r2)
        return lo, hi


class RoundBox:
    def __init__(self, c, h, r):
        self.c = np.asarray(c, np.float64)
        self.h = np.asarray(h, np.float64)
        self.r = float(r)

    def sdf(self, P):
        q = np.abs(P - self.c) - self.h
        outside = np.linalg.norm(np.maximum(q, 0.0), axis=1)
        inside = np.minimum(np.max(q, axis=1), 0.0)
        return outside + inside - self.r

    def bbox(self):
        e = self.h + self.r
        return self.c - e, self.c + e


class Scaled:
    """Escala anisotropica de uma primitiva em torno de um pivo (secoes elipticas)."""

    def __init__(self, prim, pivot, s):
        self.p = prim
        self.pivot = np.asarray(pivot, np.float64)
        self.s = np.asarray(s, np.float64)

    def sdf(self, P):
        return self.p.sdf(self.pivot + (P - self.pivot) / self.s) * float(self.s.min())

    def bbox(self):
        lo, hi = self.p.bbox()
        a = self.pivot + (lo - self.pivot) * self.s
        b = self.pivot + (hi - self.pivot) * self.s
        return np.minimum(a, b), np.maximum(a, b)


# ---------------------------------------------------------------- operadores suaves

def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def smax(a, b, k):
    return -smin(-a, -b, k)


# ---------------------------------------------------------------- dimensoes do esqueleto
# Valores compartilhados com o gerador do esqueleto (mesmos numeros = ossos dentro da malha)

ARM_Z = 1.402          # altura do eixo dos bracos em T-pose
SHOULDER_X = 0.175     # articulacao do ombro
ELBOW_X = 0.44
WRIST_X = 0.675
HIP_X = 0.088
HIP_Z = 0.885
KNEE = (0.098, -0.008, 0.48)
ANKLE = (0.102, 0.022, 0.085)

# dedos: (nome, junta da base, ponta) - palma para baixo, polegar para frente (-Y)
FINGERS = {
    'Index':  ((0.772, -0.027, 1.404), (0.852, -0.040, 1.400), (0.0092, 0.0085, 0.0078, 0.0070)),
    'Middle': ((0.776, -0.009, 1.404), (0.862, -0.012, 1.400), (0.0095, 0.0088, 0.0080, 0.0072)),
    'Ring':   ((0.772, 0.010, 1.404), (0.850, 0.019, 1.400), (0.0090, 0.0083, 0.0076, 0.0068)),
    'Little': ((0.761, 0.027, 1.403), (0.822, 0.042, 1.399), (0.0078, 0.0072, 0.0066, 0.0060)),
}
FINGER_SPLIT = (0.45, 0.75)   # proporcao das falanges (proximal / intermediaria / distal)
THUMB = ((0.688, -0.018, 1.398), (0.716, -0.044, 1.392), (0.740, -0.061, 1.390), (0.757, -0.072, 1.389))
THUMB_R = (0.0140, 0.0112, 0.0098, 0.0088)


# cabeca levemente maior (leitura melhor em camera isometrica / vista de cima)
HEAD_SCALE = 1.08
HEAD_PIVOT = (0.0, 0.0, 1.50)
EYE = (0.030, 1.599)          # (x, z) do centro do olho antes da escala da cabeca


def head_pt(p):
    """Aplica a escala da cabeca a um ponto (para posicionar olhos/ossos da cabeca)."""
    return tuple(HEAD_PIVOT[i] + (p[i] - HEAD_PIVOT[i]) * HEAD_SCALE for i in range(3))


def finger_joints(base, tip):
    base = np.asarray(base)
    tip = np.asarray(tip)
    j1 = base + FINGER_SPLIT[0] * (tip - base)
    j2 = base + FINGER_SPLIT[1] * (tip - base)
    return [base, j1, j2, tip]


def mirror(p, s):
    return (p[0] * s, p[1], p[2])


# ---------------------------------------------------------------- definicao do corpo

def body_ops(V=None):
    """Lista de operacoes (tipo, primitiva, k). V = variantes {'muscle','fat','thin'} em 0..1."""
    V = V or {}
    M, F, T = V.get('muscle', 0.0), V.get('fat', 0.0), V.get('thin', 0.0)

    def R(r, m=0.0, f=0.0, t=0.10):
        """raio escalar com influencias das variantes"""
        return r * (1.0 + m * M + f * F - t * T)

    def Rv(r, m=(0, 0, 0), f=(0, 0, 0), t=(0.10, 0.10, 0.10)):
        r = np.asarray(r, np.float64)
        return r * (1.0 + np.asarray(m) * M + np.asarray(f) * F - np.asarray(t) * T)

    ops = []

    def add(prim, k):
        ops.append(('add', prim, k))

    def sub(prim, k):
        ops.append(('sub', prim, k))

    # ------------------------------------------------ tronco
    add(Ellipsoid((0, 0.012, 0.905), Rv((0.146, 0.104, 0.105), f=(0.18, 0.15, 0.05), t=(0.06, 0.06, 0))), 0.0)
    add(Ellipsoid((0, 0.006, 1.06), Rv((0.130, 0.090, 0.140), f=(0.35, 0.50, 0.10), t=(0.10, 0.12, 0))), 0.06)
    add(Ellipsoid((0, -0.026, 1.025), Rv((0.088, 0.060, 0.090), f=(0.40, 1.00, 0.30), t=(0.15, 0.30, 0))), 0.05)
    add(Ellipsoid((0, 0.010, 1.255), Rv((0.136, 0.104, 0.160), m=(0.06, 0.06, 0), f=(0.12, 0.18, 0.03), t=(0.08, 0.08, 0))), 0.06)
    for s in (1, -1):
        # peitoral (barra achatada inclinada em direcao ao ombro - formato masculino)
        add(Ellipsoid(mirror((0.064, -0.071, 1.298), s), Rv((0.072, 0.024, 0.050), m=(0.15, 0.80, 0.15), f=(0.20, 0.90, 0.35), t=(0.10, 0.40, 0.05))), 0.05)
        # dorsais (formato em V: largos sob a axila, afinando ate a cintura)
        add(RoundCone(mirror((0.128, 0.032, 1.318), s), mirror((0.098, 0.024, 1.090), s),
                      R(0.046, 0.40, 0.15, 0.15), R(0.034, 0.20, 0.25, 0.10)), 0.05)
        # escapulas
        add(Ellipsoid(mirror((0.078, 0.072, 1.320), s), Rv((0.062, 0.034, 0.068), m=(0.20, 0.35, 0.10), f=(0.10, 0.25, 0.05))), 0.04)
        # clavicula / base do ombro
        add(RoundCone(mirror((0.000, -0.010, 1.392), s), mirror((0.160, 0.010, 1.405), s), R(0.030, 0.10, 0.10), R(0.040, 0.15, 0.10)), 0.04)
        # trapezio (baixo o bastante para a costura do pescoco ficar limpa)
        add(RoundCone(mirror((0.040, 0.036, 1.425), s), mirror((0.150, 0.024, 1.408), s), R(0.030, 0.35, 0.25), R(0.034, 0.25, 0.15)), 0.04)
        # gluteos
        add(Ellipsoid(mirror((0.068, 0.066, 0.872), s), Rv((0.080, 0.064, 0.085), m=(0.10, 0.18, 0.05), f=(0.20, 0.35, 0.15), t=(0.10, 0.15, 0.05))), 0.04)
        # flancos (so aparecem na variante pesada)
        add(Ellipsoid(mirror((0.098, 0.010, 1.000), s), Rv((0.016, 0.050, 0.050), f=(4.0, 0.8, 0.7), t=(0.2, 0.2, 0))), 0.04)
    # volume neutro da virilha (sem genitalia - pronto para roupas)
    add(Ellipsoid((0, -0.068, 0.815), (0.038, 0.030, 0.036)), 0.03)
    # pescoco
    add(RoundCone((0, 0.014, 1.395), (0, 0.004, 1.565), R(0.060, 0.12, 0.25, 0.08), R(0.054, 0.10, 0.18, 0.06)), 0.03)

    # ------------------------------------------------ cabeca (estilo limpo para camera isometrica)
    # tudo definido em coordenadas "normais" e depois escalado por HEAD_SCALE em torno da base do cranio
    def addh(prim, k):
        add(Scaled(prim, HEAD_PIVOT, (HEAD_SCALE,) * 3), k)

    def subh(prim, k):
        sub(Scaled(prim, HEAD_PIVOT, (HEAD_SCALE,) * 3), k)

    addh(Ellipsoid((0, 0.008, 1.618), Rv((0.074, 0.093, 0.083), t=(0, 0, 0))), 0.025)                                   # cranio
    addh(Ellipsoid((0, -0.020, 1.552), Rv((0.059, 0.062, 0.064), f=(0.20, 0.06, 0.04), t=(0.05, 0, 0))), 0.04)          # rosto / mandibula
    for s in (1, -1):
        addh(Ellipsoid(mirror((0.046, -0.004, 1.530), s), Rv((0.016, 0.026, 0.024), f=(0.7, 0.2, 0.2))), 0.03)           # angulo da mandibula
        addh(Ellipsoid(mirror((0.044, -0.054, 1.578), s), Rv((0.020, 0.018, 0.013), f=(0.6, 0.3, 0.3))), 0.025)         # macas do rosto
        addh(Ellipsoid(mirror((0.073, 0.012, 1.590), s), (0.010, 0.019, 0.027)), 0.008)                                  # orelhas
    addh(Ellipsoid((0, -0.068, 1.500), (0.020, 0.015, 0.017)), 0.025)                                                   # queixo
    addh(Ellipsoid((0, -0.068, 1.623), (0.050, 0.016, 0.013)), 0.03)                                                    # testa / sobrancelha suave
    addh(RoundCone((0, -0.083, 1.600), (0, -0.096, 1.567), 0.0065, 0.0095), 0.012)                                      # nariz pequeno
    for s in (1, -1):
        subh(Ellipsoid(mirror((0.030, -0.087, 1.599), s), (0.016, 0.012, 0.011)), 0.008)                                # orbitas rasas

    # ------------------------------------------------ bracos (T-pose, palma para baixo)
    for s in (1, -1):
        az = ARM_Z
        add(Ellipsoid(mirror((0.180, 0.010, az), s), Rv((0.060, 0.056, 0.058), m=(0.30, 0.30, 0.30), f=(0.10, 0.10, 0.10), t=(0.12, 0.12, 0.12))), 0.04)
        add(RoundCone(mirror((0.180, 0.012, az), s), mirror((ELBOW_X, 0.015, az), s), R(0.047, 0.15, 0.25, 0.15), R(0.036, 0.10, 0.15, 0.12)), 0.03)
        add(Ellipsoid(mirror((0.305, -0.012, az - 0.004), s), Rv((0.072, 0.031, 0.035), m=(0.15, 0.55, 0.40), f=(0.10, 0.25, 0.25), t=(0.10, 0.25, 0.20))), 0.02)   # biceps
        add(Ellipsoid(mirror((0.290, 0.029, az), s), Rv((0.082, 0.026, 0.034), m=(0.10, 0.45, 0.30), f=(0.15, 0.70, 0.35), t=(0.10, 0.25, 0.20))), 0.02)          # triceps
        add(Ellipsoid(mirror((ELBOW_X, 0.020, az), s), (0.030, 0.033, 0.033)), 0.02)                                                                                 # cotovelo
        fa = RoundCone(mirror((ELBOW_X, 0.015, az), s), mirror((WRIST_X, 0.007, az + 0.002), s), R(0.040, 0.15, 0.15, 0.12), R(0.026, 0.05, 0.05, 0.05))
        add(Scaled(fa, mirror((0.56, 0.011, az + 0.001), s), (1.0, 1.0, 0.84)), 0.03)
        add(Ellipsoid(mirror((0.500, 0.008, az + 0.003), s), Rv((0.075, 0.041, 0.035), m=(0.10, 0.30, 0.30), f=(0.10, 0.15, 0.15), t=(0.10, 0.20, 0.20))), 0.03)  # musculatura do antebraco
        add(Ellipsoid(mirror((WRIST_X, 0.006, az + 0.002), s), (0.016, 0.027, 0.016)), 0.015)                                                                       # punho

        # ------------------------------------------------ maos
        add(RoundBox(mirror((0.725, 0.004, az), s), (0.041, 0.035, 0.0085), 0.008), 0.016)                                      # palma
        add(Ellipsoid(mirror((0.703, -0.030, az - 0.006), s), (0.027, 0.018, 0.014)), 0.012)                                    # tenar
        for name, (base, tip, radii) in FINGERS.items():
            J = finger_joints(mirror(base, s), mirror(tip, s))
            add(RoundCone(J[0], J[1], radii[0], radii[1]), 0.012)
            add(RoundCone(J[1], J[2], radii[1], radii[2]), 0.003)
            add(RoundCone(J[2], J[3], radii[2], radii[3]), 0.003)
        TJ = [mirror(p, s) for p in THUMB]
        add(RoundCone(TJ[0], TJ[1], THUMB_R[0], THUMB_R[1]), 0.012)
        add(RoundCone(TJ[1], TJ[2], THUMB_R[1], THUMB_R[2]), 0.004)
        add(RoundCone(TJ[2], TJ[3], THUMB_R[2], THUMB_R[3]), 0.003)

    # ------------------------------------------------ pernas
    for s in (1, -1):
        add(RoundCone(mirror((HIP_X, 0.006, HIP_Z), s), mirror(KNEE, s), R(0.080, 0.12, 0.20, 0.15), R(0.048, 0.10, 0.15, 0.10)), 0.05)
        add(Ellipsoid(mirror((0.098, -0.024, 0.680), s), Rv((0.056, 0.048, 0.160), m=(0.25, 0.35, 0.05), f=(0.25, 0.25, 0.05), t=(0.15, 0.20, 0))), 0.04)   # quadriceps
        add(Ellipsoid(mirror((0.112, 0.006, 0.790), s), Rv((0.042, 0.056, 0.110), m=(0.15, 0.10, 0), f=(0.45, 0.25, 0.05), t=(0.15, 0.10, 0))), 0.04)      # lateral da coxa
        add(Ellipsoid(mirror((0.094, 0.030, 0.660), s), Rv((0.048, 0.038, 0.140), m=(0.20, 0.25, 0.05), f=(0.20, 0.25, 0), t=(0.15, 0.20, 0))), 0.04)      # posteriores
        add(Ellipsoid(mirror((KNEE[0], -0.012, KNEE[2] + 0.005), s), (0.044, 0.044, 0.045)), 0.03)                                                          # joelho
        add(Ellipsoid(mirror((KNEE[0], -0.044, KNEE[2] + 0.012), s), (0.022, 0.012, 0.025)), 0.015)                                                         # patela
        add(RoundCone(mirror((KNEE[0], -0.002, KNEE[2]), s), mirror((ANKLE[0], ANKLE[1], 0.10), s), R(0.045, 0.10, 0.20, 0.12), R(0.029, 0.05, 0.10, 0.05)), 0.03)
        add(Ellipsoid(mirror((0.100, 0.022, 0.360), s), Rv((0.045, 0.041, 0.100), m=(0.30, 0.35, 0.15), f=(0.25, 0.30, 0.10), t=(0.15, 0.20, 0.05))), 0.035)  # panturrilha
        add(Ellipsoid(mirror(ANKLE, s), (0.031, 0.029, 0.034)), 0.02)                                                                                         # tornozelo
        add(Ellipsoid(mirror((ANKLE[0] + 0.027, 0.024, 0.080), s), (0.010, 0.012, 0.012)), 0.01)                                                              # maleolo externo
        add(Ellipsoid(mirror((ANKLE[0] - 0.025, 0.018, 0.088), s), (0.010, 0.012, 0.012)), 0.01)                                                              # maleolo interno
        # ------------------------------------------------ pes
        add(Ellipsoid(mirror((0.102, 0.040, 0.034), s), (0.032, 0.036, 0.042)), 0.02)                                                                          # calcanhar
        foot = RoundCone(mirror((0.102, 0.028, 0.044), s), mirror((0.107, -0.112, 0.026), s), 0.036, 0.030)
        add(Scaled(foot, mirror((0.105, -0.042, 0.035), s), (1.32, 1.0, 0.80)), 0.025)
        add(Ellipsoid(mirror((0.108, -0.110, 0.024), s), (0.045, 0.034, 0.026)), 0.02)                                                                         # planta
        add(RoundBox(mirror((0.110, -0.158, 0.019), s), (0.034, 0.024, 0.007), 0.012), 0.02)                                                                   # dedos
        add(Ellipsoid(mirror((0.089, -0.176, 0.020), s), (0.016, 0.024, 0.017)), 0.01)                                                                         # dedao
    ops.append(('floor', None, 0.004))   # sola plana em z = 0
    return ops


# ---------------------------------------------------------------- avaliacao

def eval_points(ops, P):
    """Avalia o campo completo em pontos arbitrarios (N,3)."""
    P = np.asarray(P, np.float64)
    d = np.full(len(P), 1.0)
    for kind, prim, k in ops:
        if kind == 'add':
            d = smin(d, prim.sdf(P), k)
        elif kind == 'sub':
            d = smax(d, -prim.sdf(P), k)
        elif kind == 'floor':
            d = smax(d, -P[:, 2], k)
    return d


def eval_grid(ops, origin, voxel, shape, log=print):
    """Avalia o campo numa grade densa usando caixas delimitadoras por primitiva."""
    field = np.full(shape, 1.0, np.float32)
    origin = np.asarray(origin, np.float64)
    n = np.asarray(shape)
    axes = [origin[i] + np.arange(n[i]) * voxel for i in range(3)]
    band = voxel * 4
    for idx, (kind, prim, k) in enumerate(ops):
        if kind == 'floor':
            zs = axes[2]
            plane = (-zs).astype(np.float32)[None, None, :]
            field = smax(field, np.broadcast_to(plane, field.shape), k).astype(np.float32)
            continue
        lo, hi = prim.bbox()
        m = 2 * k + band
        i0 = np.maximum(np.floor((lo - m - origin) / voxel).astype(int), 0)
        i1 = np.minimum(np.ceil((hi + m - origin) / voxel).astype(int) + 1, n)
        if np.any(i1 <= i0):
            continue
        xs, ys, zs = (axes[i][i0[i]:i1[i]] for i in range(3))
        G = np.stack(np.meshgrid(xs, ys, zs, indexing='ij'), -1).reshape(-1, 3)
        d = prim.sdf(G).reshape(len(xs), len(ys), len(zs)).astype(np.float32)
        sl = (slice(i0[0], i1[0]), slice(i0[1], i1[1]), slice(i0[2], i1[2]))
        if kind == 'add':
            field[sl] = smin(field[sl], d, k)
        else:
            field[sl] = smax(field[sl], -d, k)
    return field
