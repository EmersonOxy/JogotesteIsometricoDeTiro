"""Texturas do chao (repetiveis, 512 px): Grama_Chao.png e Terra_Chao.png + mascara do mapa (Chao_Mascara.png,
256 px, branco = terra) e uma previa da mistura.
blender -b -P texturas_chao.py
"""
import bpy, os
import numpy as np

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(RAIZ, "Export", "Texturas")
os.makedirs(OUT, exist_ok=True)
N = 512
rng = np.random.default_rng(7)


def ruido(n, freq, seed):
    """Ruido de valor repetivel (as bordas emendam): grade freq x freq interpolada suave."""
    r = np.random.default_rng(seed).random((freq, freq))
    u = np.arange(n) / n * freq
    i0 = np.floor(u).astype(int) % freq
    i1 = (i0 + 1) % freq
    f = u - np.floor(u)
    f = f * f * (3 - 2 * f)
    a = r[i0][:, i0] * (1 - f)[None, :] + r[i0][:, i1] * f[None, :]
    b = r[i1][:, i0] * (1 - f)[None, :] + r[i1][:, i1] * f[None, :]
    return a * (1 - f)[:, None] + b * f[:, None]


def fbm(n, freqs, seed):
    t = np.zeros((n, n)); s = 0
    for k, fq in enumerate(freqs):
        w = 0.55 ** k
        t += ruido(n, fq, seed + k) * w; s += w
    return t / s


def salvar(nome, rgb):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(nome, w, h, alpha=True)
    px = np.ones((h, w, 4), dtype=np.float32)
    px[..., :3] = np.clip(rgb, 0, 1)
    img.pixels = px.ravel()
    img.filepath_raw = os.path.join(OUT, nome + ".png")
    img.file_format = "PNG"
    img.save()
    print("SALVO", nome)


def cor(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


# ---------------- grama: verde com manchas e tracinhos de folhas
base = fbm(N, [4, 8, 16, 32], 10)
g = cor("4f7a2e")[None, None] * (0.78 + 0.45 * base[..., None])
amarelo = fbm(N, [3, 6], 20)
am = np.clip((amarelo - 0.5) * 3, 0, 1)[..., None] * 0.3
g = g * (1 - am) + cor("7d8636")[None, None] * am
for _ in range(9000):                       # folhinhas (tracos curtos, repetiveis com modulo)
    x, y = rng.integers(0, N, 2)
    L = rng.integers(4, 10)
    dx = rng.uniform(-0.5, 0.5)
    c = cor("7fae45") if rng.random() < 0.5 else cor("2f5420")
    k = rng.uniform(0.25, 0.6)
    for j in range(L):
        xx = int(x + dx * j) % N; yy = (y + j) % N
        g[yy, xx] = g[yy, xx] * (1 - k) + c * k
salvar("Grama_Chao", g)

# ---------------- terra: marrom com variacao, rachaduras suaves e pedrinhas
base = fbm(N, [4, 8, 16, 32, 64], 30)
t = cor("6e5136")[None, None] * (0.75 + 0.5 * base[..., None])
umida = fbm(N, [3, 6], 40)
t = t * (1 - 0.25 * np.clip((umida[..., None] - 0.55) * 4, 0, 1))
yy, xx = np.mgrid[0:N, 0:N]
for _ in range(220):                        # pedrinhas
    cx, cy = rng.integers(0, N, 2)
    r = rng.uniform(1.2, 3.2)
    dxm = (xx - cx + N // 2) % N - N // 2
    dym = (yy - cy + N // 2) % N - N // 2
    d = np.sqrt(dxm ** 2 + dym ** 2)
    m = d < r
    if not m.any():
        continue
    c = cor("9c8a74") * rng.uniform(0.75, 1.1)
    luz = np.clip(1.15 - (dym[m] + dxm[m]) / (r * 3), 0.7, 1.25)
    t[m] = c * luz[:, None]
    som = (d >= r) & (d < r + 1.5) & (dym > 0)
    t[som] *= 0.8
salvar("Terra_Chao", t)

# ---------------- mascara do mapa (nao repete): manchas de terra + trilhas
M = 256
mk = fbm(M, [3, 6, 12, 24], 50)
mask = np.clip((mk - 0.56) * 6, 0, 1)
v = np.mgrid[0:M, 0:M]
for (a, b, c0, w) in [(0.012, 0.0, 0.45, 3.5), (0.0, 0.018, 0.6, 3.0)]:      # duas trilhas onduladas
    if a:
        cy = M * c0 + 14 * np.sin(v[1] * a * 6.28 * 2)
        d = np.abs(v[0] - cy)
    else:
        cx = M * c0 + 12 * np.sin(v[0] * b * 6.28)
        d = np.abs(v[1] - cx)
    mask = np.maximum(mask, np.clip((w - d) / 2.0, 0, 1) * (0.7 + 0.3 * mk))
mask[M // 2 - 10:M // 2 + 10, M // 2 - 10:M // 2 + 10] = np.maximum(mask[M // 2 - 10:M // 2 + 10, M // 2 - 10:M // 2 + 10], 0.0)
salvar("Chao_Mascara", np.repeat(mask[..., None], 3, axis=2))

# ---------------- previa: um pedaco de 32 m do mapa (texturas a cada 4 m)
P = 768
ii, jj = np.mgrid[0:P, 0:P]
metros = ii / P * 32.0, jj / P * 32.0
tx = lambda img, m: img[(m[0] / 4.0 * N).astype(int) % N, (m[1] / 4.0 * N).astype(int) % N]
gi = tx(g, metros); ti = tx(t, metros)
fy = (metros[0] + 84) / 200 * M - 0.5; fx = (metros[1] + 84) / 200 * M - 0.5
y0 = np.floor(fy).astype(int); x0 = np.floor(fx).astype(int); ay = (fy - y0)[..., None]; ax = (fx - x0)[..., None]
mm = mask[..., None]
S = lambda a, b: mm[a % M, b % M]
mi = (S(y0, x0) * (1 - ax) + S(y0, x0 + 1) * ax) * (1 - ay) + (S(y0 + 1, x0) * (1 - ax) + S(y0 + 1, x0 + 1) * ax) * ay
macro = fbm(P, [3, 5], 70)[..., None]
gi = gi * (0.88 + 0.24 * macro)
borda = fbm(P, [24, 48], 60)[..., None]
mi = np.clip((mi - 0.5 + (borda - 0.5) * 0.6) * 4 + 0.5, 0, 1)
salvar("_Previa_Chao", gi * (1 - mi) + ti * mi)
