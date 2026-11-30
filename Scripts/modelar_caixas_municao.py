# -*- coding: utf-8 -*-
"""
Caixas de municao (low poly, 12 triangulos cada) com arte propria de embalagem:
  - Caixa_Municao_Pistola: vermelha e preta, "CORVO" 9mm, 30 cartuchos
  - Caixa_Municao_Rifle:   amarela e laranja, "TROVAO" .308 WIN, 20 cartuchos

A arte de cada face e desenhada no proprio Blender (textos, faixas, cartuchos, codigo de barras) e renderizada
plana (Workbench). Depois ganha cara de papelao impresso: granulado, manchas, tinta gasta nas quinas e riscos.
As 6 faces vao para um atlas (uma textura por caixa) e a caixa usa UV de cada face no atlas.
Origem: centro da caixa, no chao (z = 0). Face grande (rotulo) para cima.

Saidas: Export/Caixa_Municao_Pistola.fbx, Export/Caixa_Municao_Rifle.fbx, Export/Texturas/*.png,
        Blender/Caixas_Municao.blend, previas em Blender/Previews e GIF em GIFs/.
Uso:
  blender -b --factory-startup --python Scripts/modelar_caixas_municao.py
"""
import bpy
import math
import os
import random
import sys

import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Caixas_Municao.blend")
PREV = os.path.join(ROOT, "Blender", "Previews")
TEX_DIR = os.path.join(ROOT, "Export", "Texturas")
TMP = os.path.join(ROOT, "Blender", "_arte_caixas")
ATLAS_PX = 2048
PAD = 0.006            # espaco entre as faces no atlas (m)

FONTES = {
    "impact": r"C:\Windows\Fonts\impact.ttf",
    "black": r"C:\Windows\Fonts\ariblk.ttf",
    "bold": r"C:\Windows\Fonts\arialbd.ttf",
    "regular": r"C:\Windows\Fonts\arial.ttf",
    "mono": r"C:\Windows\Fonts\consolab.ttf",
}


def log(*a):
    print("[caixas]", *a, flush=True)


def lin(c):
    """sRGB (0-1) -> linear, para a cor sair exata no render com 'Standard'."""
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)


# ------------------------------------------------------------------ desenho 2D (no plano XY, camera de cima)

class Desenho:
    """Uma face: desenha em coordenadas locais (0..w, 0..h) metros; cada elemento fica um pouco acima do anterior."""

    def __init__(self, nome, w, h, offset):
        self.nome, self.w, self.h = nome, w, h
        self.o = Vector((offset, 0.0, 0.0))
        self.z = 0.0
        self.col = bpy.data.collections.new("Arte_" + nome)
        bpy.context.scene.collection.children.link(self.col)
        self.mats = {}

    def _mat(self, cor):
        k = tuple(round(c, 3) for c in cor)
        if k not in self.mats:
            m = bpy.data.materials.new("A_%s_%d" % (self.nome, len(self.mats)))
            m.diffuse_color = lin(cor) + (1.0,)
            self.mats[k] = m
        return self.mats[k]

    def _z(self):
        self.z += 0.0002
        return self.z

    def poli(self, pts, cor):
        z = self._z()
        me = bpy.data.meshes.new("p")
        me.from_pydata([(self.o.x + x, self.o.y + y, z) for x, y in pts], [], [list(range(len(pts)))])
        ob = bpy.data.objects.new("p", me)
        ob.data.materials.append(self._mat(cor))
        self.col.objects.link(ob)
        return ob

    def ret(self, x, y, w, h, cor):
        return self.poli([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], cor)

    def moldura(self, x, y, w, h, e, cor):
        self.ret(x, y, w, e, cor)
        self.ret(x, y + h - e, w, e, cor)
        self.ret(x, y, e, h, cor)
        self.ret(x + w - e, y, e, h, cor)

    def circulo(self, cx, cy, r, cor, n=40, r_in=None):
        if r_in is None:
            return self.poli([(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)], cor)
        for i in range(n):            # anel: quadrilateros
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
            self.poli([(cx + r_in * math.cos(a0), cy + r_in * math.sin(a0)), (cx + r * math.cos(a0), cy + r * math.sin(a0)),
                       (cx + r * math.cos(a1), cy + r * math.sin(a1)), (cx + r_in * math.cos(a1), cy + r_in * math.sin(a1))], cor)

    def texto(self, s, x, y, tam, cor, fonte="bold", alinhar="LEFT", largura_max=None, inclinar=0.0,
              contorno=None, esp_contorno=0.0, espaco=1.0, girar=0.0):
        """Texto centrado na vertical em y. contorno: cor de um contorno feito com copias deslocadas atras."""
        def um(dx, dy, c):
            cu = bpy.data.curves.new("t", 'FONT')
            cu.body = s
            cu.font = bpy.data.fonts.load(FONTES[fonte], check_existing=True)
            cu.size = tam
            cu.align_x = alinhar
            cu.align_y = 'CENTER'
            cu.shear = inclinar
            cu.space_character = espaco
            ob = bpy.data.objects.new("t", cu)
            ob.location = (self.o.x + x + dx, self.o.y + y + dy, self._z())
            ob.rotation_euler = (0, 0, girar)
            ob.data.materials.append(self._mat(c))
            self.col.objects.link(ob)
            return ob
        principal = um(0, 0, cor)
        bpy.context.view_layer.update()
        esc = 1.0
        if largura_max and principal.dimensions.x > largura_max:
            esc = largura_max / principal.dimensions.x
            principal.scale = (esc, esc, 1)
        if contorno is not None and esp_contorno > 0:
            z_txt = principal.location.z
            for i in range(12):
                a = 2 * math.pi * i / 12
                c = um(esp_contorno * math.cos(a), esp_contorno * math.sin(a), contorno)
                c.scale = (esc, esc, 1)
                c.location.z = z_txt - 0.0001          # atras do texto
        return principal

    def cartucho(self, x, y, comp, diam, ang, tipo="pistola", casco=(0.86, 0.66, 0.25), ponta=(0.74, 0.40, 0.20), sombra=None, fantasma=False):
        """Cartucho de perfil, base em (x, y), apontando no angulo ang (rad)."""
        d, r = Vector((math.cos(ang), math.sin(ang))), None
        n = Vector((-d.y, d.x))
        if tipo == "pistola":
            k_casco, k_pescoco = 0.62, 0.62
            ogiva = [(0.62, 0.50), (0.78, 0.47), (0.90, 0.36), (0.97, 0.22), (1.0, 0.0)]
        else:
            k_casco, k_pescoco = 0.60, 0.72          # garrafa: ombro e pescoco
            ogiva = [(0.72, 0.30), (0.84, 0.28), (0.93, 0.18), (0.98, 0.08), (1.0, 0.0)]
        b = Vector((x, y))

        def P(t, s):
            return tuple(b + d * (t * comp) + n * (s * diam))
        if sombra:
            self.poli([P(0.03, -0.55), P(k_casco + 0.03, -0.55), P(k_casco + 0.03, 0.4), P(0.03, 0.4)], sombra)
        if tipo == "pistola":
            self.poli([P(0, -0.5), P(k_casco, -0.5), P(k_casco, 0.5), P(0, 0.5)], casco)
        else:
            self.poli([P(0, -0.5), P(k_casco, -0.5), P(0.66, -0.30), P(k_pescoco, -0.30), P(k_pescoco, 0.30), P(0.66, 0.30), P(k_casco, 0.5), P(0, 0.5)], casco)
        # ogiva (projetil)
        pts = [P(t, -s) for t, s in ogiva] + [P(t, s) for t, s in reversed(ogiva[:-1])]
        self.poli(pts, ponta)
        if fantasma:
            return
        # aro escuro na base e brilho no casco
        esc = tuple(c * 0.6 for c in casco)
        self.poli([P(0.0, -0.52), P(0.06, -0.52), P(0.06, 0.52), P(0.0, 0.52)], esc)
        self.poli([P(0.09, 0.22), P(k_casco - 0.04, 0.22), P(k_casco - 0.04, 0.34), P(0.09, 0.34)], tuple(min(1, c * 1.18 + 0.06) for c in casco))

    def codigo_barras(self, x, y, w, h, cor=(0.05, 0.05, 0.05), fundo=(0.97, 0.97, 0.95), seed=3):
        rnd = random.Random(seed)
        self.ret(x - 0.002, y - 0.004, w + 0.004, h + 0.0065, fundo)
        cx = x
        while cx < x + w:
            larg = rnd.choice((0.0004, 0.0004, 0.0008, 0.0012))
            if rnd.random() < 0.6:
                self.ret(cx, y, larg, h, cor)
            cx += larg + rnd.choice((0.0004, 0.0008))
        self.texto("7 891234 %06d 4" % (seed * 7919 % 1000000), x + w / 2, y - 0.0022, 0.0028, cor, "mono", "CENTER")

    def raio(self, x, y, s, cor, contorno=None):
        """Raio estilizado (ziguezague), centro aproximado em (x, y), altura s."""
        pts = [(0.10, 0.50), (0.42, 0.50), (0.22, 0.08), (0.48, 0.08), (-0.10, -0.50), (0.08, -0.04), (-0.18, -0.04)]
        if contorno:
            k = 1.18
            self.poli([(x + px * s * k, y + py * s * k) for px, py in pts], contorno)
        self.poli([(x + px * s, y + py * s) for px, py in pts], cor)


# ------------------------------------------------------------------ cores (sRGB)

PRETO = (0.06, 0.06, 0.07)
BRANCO = (0.96, 0.94, 0.88)
LATAO = (0.86, 0.66, 0.25)
COBRE = (0.74, 0.40, 0.20)
VERMELHO = (0.80, 0.08, 0.07)
VERMELHO_ESC = (0.48, 0.03, 0.03)
AMARELO = (0.99, 0.80, 0.08)
AMARELO_ESC = (0.93, 0.69, 0.05)
LARANJA = (0.97, 0.45, 0.07)
LARANJA_ESC = (0.78, 0.28, 0.03)


# ------------------------------------------------------------------ arte da caixa da pistola

def arte_pistola(F, L, W, T):
    # ---- tampa (rotulo principal)
    f = F["topo"]
    f.ret(0, 0, L, W, VERMELHO)
    for i in range(5):                                   # faixas diagonais escuras atras do 9mm
        x0 = 0.10 * L + i * 0.016
        f.poli([(x0, 0), (x0 + 0.006, 0), (x0 + 0.006 - 0.025, 0.55 * W), (x0 - 0.025, 0.55 * W)], VERMELHO_ESC)
    f.ret(0, 0.585 * W, L, W - 0.585 * W, PRETO)
    f.ret(0, 0.565 * W, L, 0.012 * W, BRANCO)
    f.ret(0, 0.93 * W, L, 0.012 * W, VERMELHO)
    f.texto("CORVO", 0.045 * L, 0.765 * W, 0.030, BRANCO, "impact", inclinar=0.18, largura_max=0.52 * L,
            contorno=VERMELHO, esp_contorno=0.0011)
    f.texto("MUNIÇÃO DE PISTOLA", 0.56 * L, 0.70 * W, 0.0052, BRANCO, "black", largura_max=0.17 * L)
    # emblema: mira
    cx, cy, r = 0.885 * L, 0.765 * W, 0.0135
    f.circulo(cx, cy, r, VERMELHO, r_in=r * 0.78)
    f.circulo(cx, cy, r * 0.30, VERMELHO, r_in=r * 0.16)
    for a in (0, 1, 2, 3):
        d = Vector((math.cos(a * math.pi / 2), math.sin(a * math.pi / 2)))
        nrm = Vector((-d.y, d.x)) * 0.0011
        p0, p1 = Vector((cx, cy)) + d * r * 0.42, Vector((cx, cy)) + d * r * 1.25
        f.poli([tuple(p0 - nrm), tuple(p1 - nrm), tuple(p1 + nrm), tuple(p0 + nrm)], VERMELHO)
    # calibre e quantidade
    f.texto("9mm", 0.04 * L, 0.27 * W, 0.040, PRETO, "impact", largura_max=0.34 * L, contorno=BRANCO, esp_contorno=0.0012)
    f.texto("30 CARTUCHOS", 0.43 * L, 0.42 * W, 0.0085, BRANCO, "black", largura_max=0.34 * L)
    f.texto("PISTOLA  •  ALTA VELOCIDADE", 0.43 * L, 0.31 * W, 0.0050, BRANCO, "bold", largura_max=0.34 * L)
    f.texto("115 gr  FMJ  •  LUGER", 0.43 * L, 0.21 * W, 0.0050, BRANCO, "bold", largura_max=0.34 * L)
    f.ret(0.43 * L, 0.11 * W, 0.34 * L, 0.0012, BRANCO)
    for i in range(3):                                   # cartuchos em pe no canto
        f.cartucho(0.835 * L + i * 0.0125, 0.10 * W, 0.028, 0.0092, math.radians(90), "pistola", sombra=VERMELHO_ESC)
    f.moldura(0, 0, L, W, 0.0015, PRETO)

    # ---- lado da frente
    f = F["frente"]
    f.ret(0, 0, L, T, PRETO)
    f.ret(0, 0.30 * T, L, 0.40 * T, VERMELHO)
    f.ret(0, 0.27 * T, L, 0.02 * T, BRANCO)
    f.ret(0, 0.71 * T, L, 0.02 * T, BRANCO)
    f.texto("CORVO", 0.03 * L, 0.50 * T, 0.0105, BRANCO, "impact", inclinar=0.18, largura_max=0.22 * L)
    f.texto("9mm LUGER  •  30 CARTUCHOS", 0.60 * L, 0.50 * T, 0.0060, BRANCO, "black", "CENTER", largura_max=0.50 * L)
    f.texto("MUNIÇÃO DE PISTOLA", 0.50 * L, 0.15 * T, 0.0040, (0.75, 0.75, 0.75), "bold", "CENTER")
    f.texto("ALTA VELOCIDADE", 0.50 * L, 0.86 * T, 0.0040, (0.75, 0.75, 0.75), "bold", "CENTER")
    f.cartucho(0.89 * L, 0.50 * T, 0.024, 0.008, 0.0, "pistola")

    # ---- lado de tras: aviso
    f = F["tras"]
    f.ret(0, 0, L, T, PRETO)
    f.moldura(0.05 * L, 0.18 * T, 0.90 * L, 0.64 * T, 0.0009, VERMELHO)
    f.texto("ATENÇÃO: MANTENHA FORA DO ALCANCE DE CRIANÇAS", 0.50 * L, 0.60 * T, 0.0042, BRANCO, "bold", "CENTER", largura_max=0.84 * L)
    f.texto("MUNIÇÃO REAL — MANUSEIE COM CUIDADO", 0.50 * L, 0.38 * T, 0.0036, VERMELHO, "bold", "CENTER", largura_max=0.80 * L)

    # ---- fundo: ficha tecnica e codigo de barras
    f = F["fundo"]
    f.ret(0, 0, L, W, VERMELHO)
    f.ret(0.05 * L, 0.10 * W, 0.58 * L, 0.80 * W, BRANCO)
    linhas = [("CALIBRE", "9mm LUGER"), ("PROJÉTIL", "115 gr FMJ"), ("VELOCIDADE", "360 m/s"),
              ("ENERGIA", "490 J"), ("QUANTIDADE", "30 CARTUCHOS")]
    f.texto("CORVO", 0.08 * L, 0.80 * W, 0.0090, VERMELHO, "impact", inclinar=0.18)
    for i, (k, v) in enumerate(linhas):
        y = 0.64 * W - i * 0.115 * W
        f.texto(k, 0.08 * L, y, 0.0042, PRETO, "black")
        f.texto(v, 0.60 * L, y, 0.0042, PRETO, "bold", "RIGHT")
        f.ret(0.08 * L, y - 0.055 * W, 0.52 * L, 0.0005, (0.6, 0.6, 0.6))
    f.codigo_barras(0.70 * L, 0.50 * W, 0.24 * L, 0.20 * W, seed=9)
    f.texto("LOTE 26-1129", 0.82 * L, 0.32 * W, 0.0035, BRANCO, "mono", "CENTER")
    f.texto("FEITO PARA O JOGO", 0.82 * L, 0.22 * W, 0.0030, BRANCO, "bold", "CENTER")

    # ---- pontas (com a aba da embalagem)
    for nome, fundo, frente in (("ponta_dir", PRETO, VERMELHO), ("ponta_esq", VERMELHO, BRANCO)):
        f = F[nome]
        f.ret(0, 0, W, T, fundo)
        f.ret(0, 0.80 * T, W, 0.012 * T + 0.0004, tuple(c * 0.55 for c in fundo) if fundo != PRETO else (0.22, 0.22, 0.22))
        f.ret(0.08 * W, 0.80 * T, 0.0006, 0.20 * T, (0.25, 0.25, 0.25))
        f.ret(0.92 * W, 0.80 * T, 0.0006, 0.20 * T, (0.25, 0.25, 0.25))
        if nome == "ponta_dir":
            f.texto("9mm", 0.50 * W, 0.42 * T, 0.020, frente, "impact", "CENTER", largura_max=0.8 * W)
        else:
            f.texto("30", 0.32 * W, 0.42 * T, 0.020, frente, "impact", "CENTER")
            f.texto("CARTUCHOS", 0.68 * W, 0.42 * T, 0.0045, PRETO, "black", "CENTER", largura_max=0.40 * W)


# ------------------------------------------------------------------ arte da caixa do rifle

def arte_rifle(F, L, W, T):
    f = F["topo"]
    f.ret(0, 0, L, W, AMARELO)
    for i in range(4):                                   # cartuchos "fantasma" grandes no fundo
        f.cartucho(0.47 * L + i * 0.028, 0.06 * W, 0.085, 0.017, math.radians(90), "rifle",
                   casco=AMARELO_ESC, ponta=AMARELO_ESC, fantasma=True)
    f.poli([(0, 0.33 * W), (L, 0.40 * W), (L, 0.64 * W), (0, 0.57 * W)], LARANJA)          # faixa inclinada
    f.poli([(0, 0.30 * W), (L, 0.37 * W), (L, 0.385 * W), (0, 0.315 * W)], PRETO)
    f.poli([(0, 0.585 * W), (L, 0.655 * W), (L, 0.67 * W), (0, 0.60 * W)], PRETO)
    f.ret(0, 0.84 * W, L, 0.16 * W, PRETO)
    f.texto("MUNIÇÃO DE RIFLE  •  CAÇA PESADA", 0.04 * L, 0.92 * W, 0.0060, AMARELO, "black", largura_max=0.70 * L)
    f.texto(".308", 0.96 * L, 0.92 * W, 0.0090, LARANJA, "impact", "RIGHT")
    f.raio(0.10 * L, 0.48 * W, 0.040, PRETO, contorno=AMARELO)
    f.texto("TROVÃO", 0.56 * L, 0.485 * W, 0.034, AMARELO, "impact", "CENTER", inclinar=0.20, largura_max=0.70 * L,
            contorno=PRETO, esp_contorno=0.0016)
    f.texto(".308 WIN", 0.04 * L, 0.17 * W, 0.024, PRETO, "impact", largura_max=0.36 * L)
    f.texto("20 CARTUCHOS DE RIFLE", 0.43 * L, 0.21 * W, 0.0068, PRETO, "black", largura_max=0.40 * L)
    f.texto("150 gr  PONTA MACIA", 0.43 * L, 0.12 * W, 0.0055, LARANJA_ESC, "black", largura_max=0.40 * L)
    f.moldura(0, 0, L, W, 0.0018, PRETO)

    f = F["frente"]
    f.ret(0, 0, L, T, LARANJA)
    f.ret(0, 0, L, 0.16 * T, PRETO)
    f.ret(0, 0.84 * T, L, 0.16 * T, PRETO)
    f.texto("TROVÃO", 0.03 * L, 0.50 * T, 0.013, AMARELO, "impact", inclinar=0.20, largura_max=0.24 * L,
            contorno=PRETO, esp_contorno=0.0008)
    f.texto(".308 WIN  •  20 CARTUCHOS", 0.62 * L, 0.50 * T, 0.0070, PRETO, "black", "CENTER", largura_max=0.50 * L)
    f.texto("CAÇA PESADA", 0.50 * L, 0.08 * T, 0.0042, AMARELO, "bold", "CENTER")
    f.texto("ALTA PRECISÃO", 0.50 * L, 0.92 * T, 0.0042, AMARELO, "bold", "CENTER")

    f = F["tras"]
    f.ret(0, 0, L, T, AMARELO)
    f.ret(0, 0, L, 0.12 * T, LARANJA)
    f.ret(0, 0.88 * T, L, 0.12 * T, LARANJA)
    f.moldura(0.05 * L, 0.22 * T, 0.90 * L, 0.56 * T, 0.0010, PRETO)
    f.texto("ATENÇÃO: MANTENHA FORA DO ALCANCE DE CRIANÇAS", 0.50 * L, 0.59 * T, 0.0048, PRETO, "black", "CENTER", largura_max=0.84 * L)
    f.texto("MUNIÇÃO REAL — MANUSEIE COM CUIDADO", 0.50 * L, 0.40 * T, 0.0040, LARANJA_ESC, "bold", "CENTER", largura_max=0.80 * L)

    f = F["fundo"]
    f.ret(0, 0, L, W, LARANJA)
    f.ret(0.05 * L, 0.10 * W, 0.58 * L, 0.80 * W, BRANCO)
    f.texto("TROVÃO", 0.08 * L, 0.80 * W, 0.0100, LARANJA_ESC, "impact", inclinar=0.20)
    linhas = [("CALIBRE", ".308 WINCHESTER"), ("PROJÉTIL", "150 gr PONTA MACIA"), ("VELOCIDADE", "860 m/s"),
              ("ENERGIA", "3600 J"), ("QUANTIDADE", "20 CARTUCHOS")]
    for i, (k, v) in enumerate(linhas):
        y = 0.64 * W - i * 0.115 * W
        f.texto(k, 0.08 * L, y, 0.0048, PRETO, "black")
        f.texto(v, 0.60 * L, y, 0.0048, PRETO, "bold", "RIGHT", largura_max=0.30 * L)
        f.ret(0.08 * L, y - 0.055 * W, 0.52 * L, 0.0005, (0.6, 0.6, 0.6))
    f.codigo_barras(0.70 * L, 0.50 * W, 0.24 * L, 0.20 * W, seed=17)
    f.texto("LOTE 26-1129", 0.82 * L, 0.32 * W, 0.0040, PRETO, "mono", "CENTER")

    for nome, fundo, frente in (("ponta_dir", LARANJA, PRETO), ("ponta_esq", AMARELO, LARANJA_ESC)):
        f = F[nome]
        f.ret(0, 0, W, T, fundo)
        f.ret(0, 0.80 * T, W, 0.012 * T + 0.0004, tuple(c * 0.75 for c in fundo))
        f.ret(0.08 * W, 0.80 * T, 0.0006, 0.20 * T, tuple(c * 0.6 for c in fundo))
        f.ret(0.92 * W, 0.80 * T, 0.0006, 0.20 * T, tuple(c * 0.6 for c in fundo))
        if nome == "ponta_dir":
            f.texto(".308", 0.50 * W, 0.42 * T, 0.024, frente, "impact", "CENTER", largura_max=0.8 * W)
        else:
            f.texto("20", 0.30 * W, 0.42 * T, 0.024, frente, "impact", "CENTER")
            f.texto("CARTUCHOS", 0.68 * W, 0.42 * T, 0.0050, PRETO, "black", "CENTER", largura_max=0.40 * W)


# ------------------------------------------------------------------ render da arte e papelao

def cena_arte():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'FLAT'
    sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_object_outline = False
    sc.display.shading.show_specular_highlight = False
    sc.display.shading.show_shadows = False
    sc.display.shading.show_cavity = False
    sc.display.render_aa = '16'
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sc.render.film_transparent = False
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.5, 0.5, 0.5)
    cam = bpy.data.objects.new("CamArte", bpy.data.cameras.new("CamArte"))
    cam.data.type = 'ORTHO'
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def render_face(sc, cam, f, ppm):
    wpx, hpx = max(8, round(f.w * ppm)), max(8, round(f.h * ppm))
    sc.render.resolution_x, sc.render.resolution_y = wpx, hpx
    sc.render.resolution_percentage = 100
    cam.data.ortho_scale = max(f.w, f.h)
    cam.location = (f.o.x + f.w / 2, f.o.y + f.h / 2, 5.0)
    cam.rotation_euler = (0, 0, 0)
    cam.data.clip_end = 20
    os.makedirs(TMP, exist_ok=True)
    path = os.path.join(TMP, "_%s.png" % f.nome)
    sc.render.filepath = path
    for c in bpy.context.scene.collection.children:                  # so a arte desta face
        c.hide_render = c is not f.col
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path)
    px = np.array(im.pixels[:], np.float32).reshape(im.size[1], im.size[0], -1)[:, :, :3]   # de baixo para cima
    bpy.data.images.remove(im)
    return px


def redimensionar(a, h, w):
    """Bilinear simples (a: (hs, ws))."""
    hs, ws = a.shape
    ys, xs = np.linspace(0, hs - 1, h), np.linspace(0, ws - 1, w)
    y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
    y1, x1 = np.minimum(y0 + 1, hs - 1), np.minimum(x0 + 1, ws - 1)
    fy, fx = (ys - y0)[:, None], (xs - x0)[None, :]
    a00, a01, a10, a11 = a[y0][:, x0], a[y0][:, x1], a[y1][:, x0], a[y1][:, x1]
    return (a00 * (1 - fx) + a01 * fx) * (1 - fy) + (a10 * (1 - fx) + a11 * fx) * fy


def borrar(a, r=1):
    out = a.copy()
    for _ in range(r):
        out = (out + np.roll(out, 1, 0) + np.roll(out, -1, 0) + np.roll(out, 1, 1) + np.roll(out, -1, 1)) / 5.0
    return out


def papelao(px, seed):
    """Deixa a arte com cara de papelao impresso: granulado, manchas, tinta gasta nas bordas e riscos."""
    rng = np.random.default_rng(seed)
    h, w, _ = px.shape
    papel = np.array([0.80, 0.72, 0.58], np.float32)          # cor do papelao (linear-ish, so para mistura)
    # granulado fino e fibras horizontais
    grao = borrar(rng.normal(0, 1, (h, w)).astype(np.float32), 1)
    fibras = borrar(rng.normal(0, 1, (h, max(4, w // 6))).astype(np.float32), 1)
    fibras = redimensionar(fibras, h, w)
    # manchas largas (impressao irregular)
    manchas = redimensionar(rng.normal(0, 1, (max(3, h // 64), max(3, w // 64))).astype(np.float32), h, w)
    luz = 1.0 + 0.045 * grao + 0.030 * fibras + 0.040 * manchas
    out = px * luz[:, :, None]
    # tinta gasta nas bordas da face (quina da caixa): aparece o papelao
    yy, xx = np.mgrid[0:h, 0:w]
    dist = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)).astype(np.float32)
    ruido = redimensionar(rng.random((max(3, h // 10), max(3, w // 10))).astype(np.float32), h, w)
    larg = 2.5 + 6.0 * ruido
    gasto = np.clip(1.0 - dist / larg, 0, 1) ** 2.0 * np.clip(ruido * 1.4 - 0.20, 0, 1)
    gasto = borrar(gasto.astype(np.float32), 2) * 0.85
    out = out * (1 - gasto[:, :, None]) + papel[None, None, :] * gasto[:, :, None]
    # alguns riscos finos (tinta raspada)
    for _ in range(int(rng.integers(2, 5))):
        x0, y0 = rng.random() * w, rng.random() * h
        ang, comp = rng.random() * math.pi, (0.05 + rng.random() * 0.15) * max(w, h)
        for t in np.linspace(0, comp, int(comp)):
            x, y = int(x0 + math.cos(ang) * t), int(y0 + math.sin(ang) * t)
            if 0 <= x < w and 0 <= y < h:
                out[y, x] = out[y, x] * 0.70 + papel * 0.30
    # leve escurecimento perto das bordas (sujeira de manuseio)
    sujo = np.clip(1.0 - dist / (0.08 * min(h, w)), 0, 1) * 0.10
    out = out * (1 - sujo[:, :, None])
    return np.clip(out, 0, 1)


def salvar_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new("x", w, h)
    im.pixels = np.concatenate([arr.astype(np.float32), np.ones((h, w, 1), np.float32)], 2).ravel()
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


# ------------------------------------------------------------------ caixa (modelo + atlas)

def layout(L, W, T):
    """Retangulos (x, y, w, h) em metros no atlas para cada face."""
    y = PAD
    r = {}
    r["frente"] = (PAD, y, L, T); y += T + PAD
    r["topo"] = (PAD, y, L, W); y += W + PAD
    r["tras"] = (PAD, y, L, T); y += T + PAD
    r["fundo"] = (PAD, y, L, W); y += W + PAD
    xe = PAD + L + PAD
    r["ponta_dir"] = (xe, PAD, W, T)
    r["ponta_esq"] = (xe, PAD + T + PAD, W, T)
    lado = max(y, xe + W + PAD)
    return r, lado


def faces_3d(L, W, T):
    """Cantos (BL, BR, TR, TL) de cada face vista de fora."""
    x, y = L / 2, W / 2
    return {
        "topo": [(-x, -y, T), (x, -y, T), (x, y, T), (-x, y, T)],
        "frente": [(-x, -y, 0), (x, -y, 0), (x, -y, T), (-x, -y, T)],
        "tras": [(x, y, 0), (-x, y, 0), (-x, y, T), (x, y, T)],
        "fundo": [(-x, y, 0), (x, y, 0), (x, -y, 0), (-x, -y, 0)],
        "ponta_dir": [(x, -y, 0), (x, y, 0), (x, y, T), (x, -y, T)],
        "ponta_esq": [(-x, y, 0), (-x, -y, 0), (-x, -y, T), (-x, y, T)],
    }


def fazer_caixa(nome, L, W, T, arte, seed, offset):
    rects, lado = layout(L, W, T)
    ppm = ATLAS_PX / lado
    F = {}
    for i, k in enumerate(rects):
        F[k] = Desenho("%s_%s" % (nome, k), rects[k][2], rects[k][3], offset + i * 1.0)
    arte(F, L, W, T)
    sc, cam = bpy.context.scene, bpy.context.scene.camera
    atlas = np.zeros((ATLAS_PX, ATLAS_PX, 3), np.float32)
    atlas[:] = np.array([0.55, 0.47, 0.35])
    uvs = {}
    for i, (k, (x0, y0, w, h)) in enumerate(rects.items()):
        px = papelao(render_face(sc, cam, F[k], ppm), seed * 10 + i)
        hp, wp = px.shape[:2]
        c0, r0 = int(round(x0 * ppm)), int(round(y0 * ppm))
        b = 6                                                   # borda esticada (evita costura no mip)
        ext = np.pad(px, ((b, b), (b, b), (0, 0)), mode='edge')
        atlas[r0 - b:r0 + hp + b, c0 - b:c0 + wp + b] = ext
        meio = 0.5 / ATLAS_PX
        uvs[k] = [(c0 / ATLAS_PX + meio, r0 / ATLAS_PX + meio), ((c0 + wp) / ATLAS_PX - meio, r0 / ATLAS_PX + meio),
                  ((c0 + wp) / ATLAS_PX - meio, (r0 + hp) / ATLAS_PX - meio), (c0 / ATLAS_PX + meio, (r0 + hp) / ATLAS_PX - meio)]
    for c in list(bpy.context.scene.collection.children):       # limpa a arte
        for o in list(c.objects):
            bpy.data.objects.remove(o)
        bpy.data.collections.remove(c)
    os.makedirs(TEX_DIR, exist_ok=True)
    tex_path = os.path.join(TEX_DIR, nome + ".png")
    salvar_png(atlas, tex_path)
    log("textura:", tex_path, "(%d px, %.0f px por cm)" % (ATLAS_PX, ppm / 100))

    # modelo: 6 quads com UV no atlas
    cantos = faces_3d(L, W, T)
    verts, polys, uv_lista = [], [], []
    for k in ("topo", "frente", "tras", "fundo", "ponta_dir", "ponta_esq"):
        base = len(verts)
        verts += cantos[k]
        polys.append([base, base + 1, base + 2, base + 3])
        uv_lista += uvs[k]
    me = bpy.data.meshes.new(nome)
    me.from_pydata(verts, [], polys)
    uv = me.uv_layers.new(name="UVMap")
    for li, l in enumerate(me.loops):
        uv.data[li].uv = uv_lista[l.vertex_index]
    ob = bpy.data.objects.new(nome, me)
    bpy.context.scene.collection.objects.link(ob)
    mat = bpy.data.materials.new("M_" + nome)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    img = bpy.data.images.load(tex_path)
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = img
    nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    ob.data.materials.append(mat)
    log("%s: %.0f x %.0f x %.0f cm, %d triangulos" % (nome, L * 100, W * 100, T * 100, len(polys) * 2))
    return ob


# ------------------------------------------------------------------ previas

def previas(caixas):
    import gerar_gifs as GG
    from modelar_espada import olhar, render_px, salvar_png as salvar_rgb
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.render_aa = '8'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'TEXTURE'
    sh.show_object_outline = True
    sh.object_outline_color = (0.10, 0.09, 0.08)
    sh.show_specular_highlight = True
    sh.show_shadows = False
    sc.view_settings.view_transform = 'Standard'
    sc.world.color = (0.30, 0.33, 0.38)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    bpy.ops.mesh.primitive_plane_add(size=3.0)
    chao = bpy.context.active_object
    mc = bpy.data.materials.new("Chao")
    mc.diffuse_color = (0.42, 0.44, 0.47, 1)
    chao.data.materials.append(mc)
    p, r = caixas
    p.location = (-0.10, 0.0, 0.0)
    r.location = (0.11, 0.0, 0.0)
    sc.render.resolution_x, sc.render.resolution_y = 900, 640
    imgs = []
    for pos, alvo in (((0.0, -0.55, 0.42), (0, 0, 0.02)), ((0.0, -0.02, 0.62), (0, 0, 0.0)), ((0.48, 0.40, 0.22), (0, 0, 0.03))):
        olhar(cam, pos, alvo, lente=60)
        imgs.append(render_px(sc, os.path.join(PREV, "_caixas.png")))
    salvar_rgb(np.concatenate(imgs[:2], 1), os.path.join(PREV, "caixas_municao_vistas.png"))
    salvar_rgb(imgs[2], os.path.join(PREV, "caixas_municao_tras.png"))
    # giro (cada caixa no centro)
    sc.render.resolution_x = sc.render.resolution_y = 420
    for ob, nome in ((p, "Caixa_Municao_Pistola"), (r, "Caixa_Municao_Rifle")):
        outra = r if ob is p else p
        outra.hide_render = True
        ob.location = (0, 0, 0)
        olhar(cam, (0.0, -0.36, 0.24), (0, 0, 0.025), lente=60)
        frames = []
        for k in range(36):
            ob.rotation_euler = (0, 0, 2 * math.pi * k / 36)
            frames.append(render_px(sc, os.path.join(PREV, "_giro.png")))
        ob.rotation_euler = (0, 0, 0)
        outra.hide_render = False
        GG.write_gif(os.path.join(ROOT, "GIFs", nome + "_Girando.gif"), frames, 15)
    for f in ("_caixas.png", "_giro.png"):
        if os.path.exists(os.path.join(PREV, f)):
            os.remove(os.path.join(PREV, f))
    p.location, r.location = (-0.10, 0, 0), (0.11, 0, 0)
    bpy.data.objects.remove(chao)
    bpy.data.objects.remove(cam)


def exportar(ob):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    loc = ob.location.copy()
    ob.location = (0, 0, 0)
    path = os.path.join(ROOT, "Export", ob.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', use_custom_props=False, bake_anim=False,
        path_mode='COPY', embed_textures=True)
    ob.location = loc
    log("FBX:", path)


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    sc, cam = cena_arte()
    pistola = fazer_caixa("Caixa_Municao_Pistola", 0.140, 0.085, 0.045, arte_pistola, 1, 0.0)
    rifle = fazer_caixa("Caixa_Municao_Rifle", 0.170, 0.100, 0.055, arte_rifle, 2, 20.0)
    bpy.data.objects.remove(cam)
    for ob in (pistola, rifle):
        exportar(ob)
    os.makedirs(PREV, exist_ok=True)
    previas((pistola, rifle))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    log("blend:", BLEND)


if __name__ == "__main__":
    main()
