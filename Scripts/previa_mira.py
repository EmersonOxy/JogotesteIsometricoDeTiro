# -*- coding: utf-8 -*-
"""
Previa da mira (MiraTela.cs) em tamanho real (1080p): pistola e rifle, mirando / sem mirar / no tiro.
Uso:
  blender -b --factory-startup --python Scripts/previa_mira.py
"""
import bpy
import math
import os

import numpy as np

OUT = r"D:\PersonagemBase\Blender\Previews\mira_previa.png"
CEL = 200          # tamanho de cada quadro (px)
VAO = 34.0
ESP, CONT = 2.0, 1.0

# (titulo, raio, deslocamento x, deslocamento y para cima)
ESTADOS = [("Pistola mirando", 18, 0, 0), ("Pistola sem mirar", 28, 0, 0), ("Pistola no tiro", 18 * 1.45, 3, 12),
           ("Rifle mirando", 11, 0, 0), ("Rifle sem mirar", 34, 0, 0), ("Rifle no tiro", 11 * 1.9, -5, 30)]


def anel(h, w, cx, cy, r, e, vao):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx, dy = xx + 0.5 - cx, yy + 0.5 - cy
    d = np.sqrt(dx * dx + dy * dy)
    a = np.clip(e * 0.5 + 0.5 - np.abs(d - r), 0, 1)
    ang = np.degrees(np.arctan2(dy, dx)) % 90.0
    dist_vao = np.minimum(ang, 90.0 - ang)                       # graus ate o meio do vao mais perto
    borda = (dist_vao - vao * 0.5) * np.radians(1.0) * np.maximum(d, 1.0)   # em px ao longo do arco
    return a * np.clip(borda + 0.5, 0, 1)


def main():
    h, w = CEL * 2, CEL * 3
    rng = np.random.default_rng(3)
    fundo = np.zeros((h, w, 3), np.float32)
    fundo[:] = (0.36, 0.38, 0.41)
    # chao xadrez suave para ver o contraste
    yy, xx = np.mgrid[0:h, 0:w]
    fundo[((xx // 40 + yy // 40) % 2) == 0] *= 1.12
    fundo *= (1 + 0.02 * rng.standard_normal((h, w, 1))).astype(np.float32)
    img = fundo.copy()
    for i, (_, r, ox, oy) in enumerate(ESTADOS):
        cx = (i % 3) * CEL + CEL / 2 + ox
        cy = (i // 3) * CEL + CEL / 2 - oy                      # imagem de cima para baixo: pulo para cima = -y
        sub = np.s_[(i // 3) * CEL:(i // 3 + 1) * CEL, (i % 3) * CEL:(i % 3 + 1) * CEL]
        hh, ww = CEL, CEL
        lx, ly = cx - (i % 3) * CEL, cy - (i // 3) * CEL
        c = anel(hh, ww, lx, ly, r, ESP + 2 * CONT, VAO - CONT / max(1, r) * 57.3 * 2) * 0.55
        b = anel(hh, ww, lx, ly, r, ESP, VAO) * 0.92
        reg = img[sub]
        reg[:] = reg * (1 - c[:, :, None])
        reg[:] = reg * (1 - b[:, :, None]) + b[:, :, None]
        if ox or oy:                                            # marca onde estava antes do pulo
            x0, y0 = int(CEL / 2), int(CEL / 2)
            reg[y0 - 1:y0 + 2, x0 - 1:x0 + 2] = (1.0, 0.45, 0.2)
    # linhas separando os quadros
    img[CEL - 1:CEL + 1, :] = 0.15
    img[:, CEL - 1:CEL + 1] = 0.15
    img[:, 2 * CEL - 1:2 * CEL + 1] = 0.15
    im = bpy.data.images.new("mira", w, h)
    rgba = np.concatenate([img[::-1], np.ones((h, w, 1), np.float32)], 2)
    im.pixels = rgba.ravel()
    im.filepath_raw = OUT
    im.file_format = 'PNG'
    im.save()
    print("MIRA", OUT, flush=True)


main()
