# -*- coding: utf-8 -*-
"""
Rifle de caca de ferrolho (low poly) com pecas que se encaixam e se mexem (esqueleto proprio):
  Raiz      - coronha de MADEIRA (soleira de borracha, punho, guarda-mato), caixa da culatra, CANO preto/chumbo,
              LUNETA da mesma cor (tubo, campanas, torres, lentes, anel de montagem)
  Ferrolho  - corpo do ferrolho dentro da caixa + alavanca com bolinha: gira para cima e corre para tras
  Gatilho   - dentro do guarda-mato
  Capsula   - capsula vazia (latao): sai voando pela janela de ejecao quando o ferrolho recua
  Municao   - cartucho novo (latao + ponta de cobre): entra por cima na recarga
  Clarao    - clarao do tiro na boca do cano (escondido fora do disparo)
Tambem exporta o cartucho sozinho (Cartucho_Rifle.fbx) para usar como municao no chao.

Animacoes (estilo desenho): Rifle_Pronto, Rifle_Disparo, Rifle_Ferrolho (abre, ejeta a capsula, fecha),
Rifle_Recarga (abre, poe um cartucho por cima, fecha).
Eixos (Blender): origem = punho da coronha (onde a mao direita segura), cano para -Y, cima +Z.

Uso:
  blender -b --factory-startup --python Scripts/modelar_rifle.py
"""
import bpy
import bmesh
import math
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

ROOT = r"D:\PersonagemBase"
BLEND = os.path.join(ROOT, "Blender", "Rifle.blend")
FBX = os.path.join(ROOT, "Export", "Rifle.fbx")
FBX_CARTUCHO = os.path.join(ROOT, "Export", "Cartucho_Rifle.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
FPS = 30

ORIGEM = Vector((0.0, 0.085, -0.040))      # punho da coronha: a origem do rifle (mao direita)
EIXO_Z = 0.012                               # altura do eixo do cano / ferrolho
LUNETA_Z = 0.0285 + 0.0128 + 0.0010     # luneta encostada em cima da caixa da culatra

CORES = {
    "M_Rifle_Madeira": ((0.48, 0.25, 0.11), 0.0, 0.55),
    "M_Rifle_Madeira_Escura": ((0.30, 0.15, 0.07), 0.0, 0.60),
    "M_Rifle_Metal": ((0.11, 0.11, 0.12), 0.75, 0.40),          # preto/chumbo (cano, luneta, caixa)
    "M_Rifle_Metal_Claro": ((0.24, 0.24, 0.26), 0.85, 0.30),    # ferrolho polido
    "M_Rifle_Borracha": ((0.05, 0.05, 0.05), 0.0, 0.90),
    "M_Rifle_Lente": ((0.10, 0.20, 0.30), 0.3, 0.05),
    "M_Rifle_Latao": ((0.86, 0.63, 0.22), 0.9, 0.30),
    "M_Rifle_Cobre": ((0.72, 0.38, 0.20), 0.8, 0.35),
    "M_Rifle_Clarao": ((1.00, 0.82, 0.25), 0.0, 1.00),
}


def log(*a):
    print("[rifle]", *a, flush=True)


def material(nome):
    m = bpy.data.materials.get(nome)
    if m:
        return m
    cor, metal, rug = CORES[nome]
    m = bpy.data.materials.new(nome)
    m.diffuse_color = (*cor, 1.0)
    m.metallic, m.roughness = metal, rug
    return m


class Peca:
    def __init__(self):
        self.v, self.f, self.m = [], [], []

    def _juntar(self, bm, mat):
        off = len(self.v)
        bm.verts.index_update()
        self.v += [v.co.copy() for v in bm.verts]
        for f in bm.faces:
            self.f.append([off + v.index for v in f.verts])
            self.m.append(mat)
        bm.free()

    def prisma(self, perfil_yz, x0, x1, mat, chanfro=0.0):
        """Perfil (y, z) extrudado de x0 ate x1; 'chanfro' arredonda as quinas das laterais."""
        bm = bmesh.new()
        vs0 = [bm.verts.new((x0, y, z)) for y, z in perfil_yz]
        vs1 = [bm.verts.new((x1, y, z)) for y, z in perfil_yz]
        n = len(perfil_yz)
        t0 = bm.faces.new(vs0)
        t1 = bm.faces.new(list(reversed(vs1)))
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((vs0[i], vs0[j], vs1[j], vs1[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if chanfro > 0:
            arestas = list(set(t0.edges) | set(t1.edges))
            bmesh.ops.bevel(bm, geom=arestas, offset=chanfro, segments=1, profile=0.5, affect='EDGES')
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self._juntar(bm, mat)

    def caixa(self, c, t, mat):
        x, y, z = c
        sx, sy, sz = t[0] / 2, t[1] / 2, t[2] / 2
        self.prisma([(y - sy, z - sz), (y + sy, z - sz), (y + sy, z + sz), (y - sy, z + sz)], x - sx, x + sx, mat)

    def tubo(self, pontos, lados, mat, eixo='Y', centro=(0.0, 0.0), tampas=True, giro=0.0):
        """Tubo de revolucao: pontos = [(posicao no eixo, raio)]. eixo Y (cano/luneta), X ou Z."""
        bm = bmesh.new()
        aneis = []
        for pos, r in pontos:
            anel = []
            for k in range(lados):
                a = 2 * math.pi * k / lados + math.pi / lados + giro
                u, w = r * math.cos(a), r * math.sin(a)
                if eixo == 'Y':
                    co = (centro[0] + u, pos, centro[1] + w)
                elif eixo == 'X':
                    co = (pos, centro[0] + u, centro[1] + w)
                else:
                    co = (centro[0] + u, centro[1] + w, pos)
                anel.append(bm.verts.new(co))
            aneis.append(anel)
        for a, b in zip(aneis, aneis[1:]):
            for k in range(lados):
                j = (k + 1) % lados
                bm.faces.new((a[k], a[j], b[j], b[k]))
        if tampas:
            bm.faces.new(aneis[0])
            bm.faces.new(list(reversed(aneis[-1])))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self._juntar(bm, mat)

    def objeto(self, nome, piv):
        me = bpy.data.meshes.new(nome)
        me.from_pydata([tuple(v - piv) for v in self.v], [], self.f)
        me.update()
        usados = []
        for mn in self.m:
            if mn not in usados:
                usados.append(mn)
        for mn in usados:
            me.materials.append(material(mn))
        for poly, mn in zip(me.polygons, self.m):
            poly.material_index = usados.index(mn)
            poly.use_smooth = False
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(nome, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def cartucho(P, y0, centro, vazio=False):
    """Cartucho .308 deitado no eixo Y (fundo em y0, ponta para -Y)."""
    x, z = centro
    P.tubo([(y0, 0.0058), (y0 - 0.002, 0.0058), (y0 - 0.0025, 0.0052), (y0 - 0.0045, 0.0060),
            (y0 - 0.040, 0.0058), (y0 - 0.044, 0.0042), (y0 - 0.051, 0.0042)], 8, "M_Rifle_Latao", 'Y', (x, z))
    if not vazio:
        P.tubo([(y0 - 0.051, 0.0041), (y0 - 0.062, 0.0032), (y0 - 0.069, 0.0016), (y0 - 0.072, 0.0004)],
               8, "M_Rifle_Cobre", 'Y', (x, z))


# ------------------------------------------------------------------ pecas

def construir():
    pecas = {}
    A = Peca()
    # coronha de madeira (perfil lateral, com chanfro nas quinas)
    curta = lambda y: y if y <= 0.125 else 0.125 + (y - 0.125) * 0.62       # coronha encurtada (puxada ~32 cm)
    coronha = [(0.500, -0.128), (0.500, 0.018), (0.330, 0.010), (0.150, 0.000), (0.125, -0.006), (0.075, -0.006),
               (0.075, 0.005), (-0.140, 0.005), (-0.150, 0.007), (-0.370, 0.007), (-0.385, 0.000),
               (-0.385, -0.030), (-0.370, -0.040), (-0.065, -0.042), (-0.045, -0.047), (0.020, -0.047),
               (0.040, -0.058), (0.062, -0.092), (0.075, -0.104), (0.105, -0.104), (0.118, -0.090),
               (0.125, -0.062), (0.200, -0.064), (0.360, -0.092)]
    coronha = [(curta(y), z) for y, z in coronha]
    A.prisma(coronha, -0.019, 0.019, "M_Rifle_Madeira", chanfro=0.005)
    # soleira de borracha
    A.prisma([(curta(0.500), -0.128), (curta(0.500) + 0.014, -0.130), (curta(0.500) + 0.014, 0.020), (curta(0.500), 0.018)],
             -0.0195, 0.0195, "M_Rifle_Borracha", chanfro=0.003)
    # ponta da telha (madeira escura) e quadrillado do punho (faixas escuras)
    A.prisma([(-0.385, 0.000), (-0.398, -0.003), (-0.398, -0.028), (-0.385, -0.030)], -0.017, 0.017, "M_Rifle_Madeira_Escura", chanfro=0.003)
    for s in (1, -1):
        A.prisma([(0.068, -0.020), (0.110, -0.020), (0.112, -0.060), (0.072, -0.058)], s * 0.0189, s * 0.0200, "M_Rifle_Madeira_Escura")
    # caixa da culatra (metal) em cima da madeira, com janela de ejecao do lado direito
    A.tubo([(-0.125, 0.0165), (0.072, 0.0165)], 8, "M_Rifle_Metal", 'Y', (0.0, EIXO_Z))
    A.caixa((-0.0168, -0.030, EIXO_Z + 0.006), (0.0012, 0.050, 0.014), "M_Rifle_Borracha")
    # cano (preto/chumbo, afinando) e boca escura
    A.tubo([(-0.125, 0.0120), (-0.150, 0.0115), (-0.670, 0.0085)], 8, "M_Rifle_Metal", 'Y', (0.0, EIXO_Z))
    A.tubo([(-0.6705, 0.0042), (-0.6650, 0.0042)], 6, "M_Rifle_Borracha", 'Y', (0.0, EIXO_Z))
    # guarda-mato e chapa do carregador
    A.prisma([(-0.030, -0.047), (0.040, -0.047), (0.036, -0.054), (0.028, -0.072), (-0.012, -0.072), (-0.022, -0.054)],
             -0.0055, 0.0055, "M_Rifle_Metal")
    A.prisma([(-0.022, -0.052), (0.026, -0.052), (0.020, -0.066), (-0.006, -0.066)], -0.0056, 0.0056, "M_Rifle_Borracha")
    A.caixa((0.0, -0.085, -0.044), (0.020, 0.060, 0.004), "M_Rifle_Metal")
    # luneta (mesma cor do cano): campana da frente, tubo, campana de tras, torres, lentes
    A.tubo([(-0.215, 0.0172), (-0.178, 0.0172), (-0.145, 0.0128), (0.060, 0.0128), (0.078, 0.0158), (0.122, 0.0158)],
           12, "M_Rifle_Metal", 'Y', (0.0, LUNETA_Z))
    A.tubo([(-0.2165, 0.0148), (-0.2135, 0.0148)], 12, "M_Rifle_Lente", 'Y', (0.0, LUNETA_Z))
    A.tubo([(0.1215, 0.0138), (0.1235, 0.0138)], 12, "M_Rifle_Lente", 'Y', (0.0, LUNETA_Z))
    A.tubo([(LUNETA_Z + 0.010, 0.0075), (LUNETA_Z + 0.024, 0.0075)], 10, "M_Rifle_Metal", 'Z', (0.0, -0.040))       # torre de cima
    A.tubo([(-0.010, 0.0070), (-0.023, 0.0070)], 10, "M_Rifle_Metal", 'X', (-0.040, LUNETA_Z))                     # torre do lado
    A.tubo([(-0.011, 0.0145), (-0.0115, 0.0145)], 10, "M_Rifle_Metal", 'X', (-0.040, LUNETA_Z))
    # montagem: dois aneis na luneta + bases na caixa
    for y in (-0.095, 0.030):
        A.tubo([(y - 0.007, 0.0150), (y + 0.007, 0.0150)], 12, "M_Rifle_Metal", 'Y', (0.0, LUNETA_Z))   # argola encostada na caixa
    pecas["Raiz"] = (A, ORIGEM.copy())

    # ferrolho: corpo dentro da caixa, capa de tras, alavanca para a direita com bolinha
    F = Peca()
    F.tubo([(-0.080, 0.0090), (0.072, 0.0090)], 8, "M_Rifle_Metal_Claro", 'Y', (0.0, EIXO_Z))
    F.tubo([(0.072, 0.0120), (0.090, 0.0110), (0.098, 0.0070)], 8, "M_Rifle_Metal", 'Y', (0.0, EIXO_Z))
    bm = bmesh.new()
    alav = [Vector((-0.004, 0.058, EIXO_Z)), Vector((-0.034, 0.062, EIXO_Z - 0.004)), Vector((-0.062, 0.068, EIXO_Z - 0.016))]
    secs = []
    for i, p in enumerate(alav):
        tan = (alav[min(i + 1, 2)] - alav[max(i - 1, 0)]).normalized()
        lado = tan.cross(Vector((0, 0, 1))).normalized()
        cima = lado.cross(tan).normalized()
        r = 0.0035
        secs.append([bm.verts.new(p + lado * r * math.cos(a) + cima * r * math.sin(a)) for a in [2 * math.pi * k / 6 for k in range(6)]])
    for a, b in zip(secs, secs[1:]):
        for k in range(6):
            bm.faces.new((a[k], a[(k + 1) % 6], b[(k + 1) % 6], b[k]))
    bm.faces.new(list(reversed(secs[0])))
    bm.faces.new(secs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    F._juntar(bm, "M_Rifle_Metal_Claro")
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.0085)
    bmesh.ops.translate(bm, verts=bm.verts, vec=alav[-1] + Vector((-0.004, 0.002, -0.004)))
    F._juntar(bm, "M_Rifle_Metal")
    pecas["Ferrolho"] = (F, Vector((0.0, 0.0, EIXO_Z)))

    # gatilho
    G = Peca()
    G.prisma([(0.004, -0.046), (0.010, -0.046), (0.009, -0.058), (0.004, -0.066), (0.000, -0.064), (0.004, -0.056)],
             -0.0028, 0.0028, "M_Rifle_Metal_Claro")
    pecas["Gatilho"] = (G, Vector((0.0, 0.007, -0.047)))

    # capsula vazia (no lugar do cartucho, dentro da camara) e cartucho novo (para a recarga)
    C = Peca()
    cartucho(C, -0.030, (0.0, EIXO_Z), vazio=True)
    pecas["Capsula"] = (C, Vector((0.0, -0.056, EIXO_Z)))
    M = Peca()
    cartucho(M, 0.012, (0.0, EIXO_Z + 0.004))
    pecas["Municao"] = (M, Vector((0.0, -0.024, EIXO_Z + 0.004)))

    # clarao do tiro
    K = Peca()
    bm = bmesh.new()
    y0 = -0.672
    ring = []
    for k in range(16):
        r = 0.060 if k % 2 == 0 else 0.022
        a = 2 * math.pi * k / 16
        ring.append(bm.verts.new((r * math.cos(a), y0, EIXO_Z + r * math.sin(a))))
    c0 = bm.verts.new((0, y0 - 0.004, EIXO_Z))
    for k in range(16):
        bm.faces.new((c0, ring[k], ring[(k + 1) % 16]))
    ponta = bm.verts.new((0, y0 - 0.12, EIXO_Z))
    base = [bm.verts.new((0.017 * math.cos(2 * math.pi * k / 5), y0, EIXO_Z + 0.017 * math.sin(2 * math.pi * k / 5))) for k in range(5)]
    for k in range(5):
        bm.faces.new((ponta, base[(k + 1) % 5], base[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    K._juntar(bm, "M_Rifle_Clarao")
    pecas["Clarao"] = (K, Vector((0, y0, EIXO_Z)))
    return pecas


def montar():
    pecas = construir()
    arm_data = bpy.data.armatures.new("Rifle_Rig")
    arm = bpy.data.objects.new("Rifle", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for nome, (_, piv) in pecas.items():
        eb = arm_data.edit_bones.new(nome)
        eb.head = piv - ORIGEM
        eb.tail = piv - ORIGEM + Vector((0, 0, 0.03))
        eb.roll = 0.0
        if nome != "Raiz":
            eb.parent = arm_data.edit_bones["Raiz"]
    bpy.ops.object.mode_set(mode='OBJECT')
    objs = {}
    tris = 0
    for nome, (peca, piv) in pecas.items():
        ob = peca.objeto("Rifle_" + nome, piv)
        ob.parent = arm
        ob.parent_type = 'BONE'
        ob.parent_bone = nome
        b = arm_data.bones[nome]
        ob.matrix_parent_inverse = Matrix.Translation((0, -b.length, 0)) @ b.matrix_local.inverted() @ Matrix.Translation(piv - ORIGEM)
        ob.matrix_basis = Matrix.Identity(4)
        objs[nome] = ob
        tris += sum(len(p.vertices) - 2 for p in ob.data.polygons)
    log("pecas: %s | triangulos %d" % (", ".join(objs), tris))
    return arm, objs


# ------------------------------------------------------------------ animacoes

def chaves(keys, t):
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0, _), (t1, v1, k) in zip(keys, keys[1:]):
        if t <= t1:
            u = (t - t0) / (t1 - t0) if t1 > t0 else 1.0
            if k == "in":
                u = u ** 3
            elif k == "out":
                u = 1 - (1 - u) ** 3
            elif k == "io":
                u = u * u * (3 - 2 * u)
            elif k == "step":
                u = 1.0 if u >= 1.0 else 0.0
            elif k == "volta":
                u = 1 - (1 - u) ** 3 + math.sin(math.pi * u) * 0.25 * (1 - u)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


def pose_osso(arm, nome, desloc=Vector(), rot=None, escala=1.0, pre=None):
    b = arm.data.bones[nome]
    pb = arm.pose.bones[nome]
    R = rot if rot is not None else Matrix.Identity(3)
    M = (R @ b.matrix_local.to_3x3()) * escala
    W = Matrix.Translation(b.head_local + desloc) @ M.to_4x4()
    pb.matrix = (pre @ W) if pre is not None else W
    bpy.context.view_layer.update()


def rot_eixo(graus, eixo):
    return Matrix.Rotation(math.radians(graus), 3, eixo)


T_DISPARO, T_FERROLHO, T_RECARGA = 0.40, 0.90, 1.60
T_TIRO = T_DISPARO + T_FERROLHO          # tiro completo: coice e depois o ferrolho (o personagem manobra)
RC_MUN = (0.62, 0.85)                    # recarga: o cartucho aparece do lado e entra (a mao traz da cintura)
PORTA = Vector((-0.018, -0.030 + 0.056, 0.008))     # onde a capsula sai (relativo ao osso Capsula)


def estado_base():
    return dict(gir=0.0, rec=0.0, gat=0.0, cla=0.0, kick=0.0, pitch=0.0, est=1.0,
                cap=Vector(), cap_rot=0.0, cap_esc=0.0001, mun=Vector(), mun_esc=0.0001)


def estado_disparo(t):
    e = estado_base()
    k = T_DISPARO
    e["gat"] = chaves([(0, 0.0, ""), (0.015, 22.0, "in"), (0.12, 22.0, "lin"), (0.22, 0.0, "out"), (k, 0.0, "lin")], t)
    e["cla"] = chaves([(0, 0.0, ""), (0.012, 0.0, "lin"), (0.024, 1.4, "out"), (0.045, 1.0, "lin"), (0.075, 0.0, "in"), (k, 0.0, "lin")], t)
    e["kick"] = chaves([(0, 0.0, ""), (0.015, 0.0, "lin"), (0.050, 0.040, "out"), (0.18, -0.004, "io"), (k, 0.0, "io")], t)
    e["pitch"] = chaves([(0, 0.0, ""), (0.015, 0.0, "lin"), (0.060, 6.0, "out"), (0.20, -0.8, "io"), (k, 0.0, "io")], t)
    e["est"] = chaves([(0, 1.0, ""), (0.020, 0.92, "in"), (0.080, 1.05, "out"), (0.20, 1.0, "out"), (k, 1.0, "lin")], t)
    return e


def abrir_fechar(t, abre, recua, avanca, fecha):
    """Ferrolho: (gira, recuo) com tempos [inicio, fim] de cada etapa."""
    gir = chaves([(0, 0.0, ""), (abre[0], 0.0, "lin"), (abre[1], 58.0, "out"), (fecha[0], 58.0, "lin"),
                  (fecha[1], 0.0, "volta")], t)
    rec = chaves([(0, 0.0, ""), (recua[0], 0.0, "lin"), (recua[1], 0.105, "out"), (avanca[0], 0.105, "lin"),
                  (avanca[1], 0.0, "in")], t)
    return gir, rec


def estado_ferrolho(t):
    e = estado_base()
    e["gir"], e["rec"] = abrir_fechar(t, (0.03, 0.13), (0.13, 0.28), (0.44, 0.56), (0.58, 0.70))
    # capsula: escondida na camara; quando o ferrolho recua ela sai pela janela e voa girando para a direita
    if 0.24 <= t < 0.80:
        u = (t - 0.24) / 0.56
        voo = Vector((-0.30 * u, 0.06 * u, 0.30 * u - 0.55 * u * u))
        e["cap"] = PORTA * min(1.0, (t - 0.24) / 0.04) + voo
        e["cap_rot"] = 900.0 * u
        e["cap_esc"] = 1.0 if u < 0.85 else max(0.0001, (1.0 - u) / 0.15)
    return e


def estado_recarga(t):
    e = estado_base()
    e["gir"], e["rec"] = abrir_fechar(t, (0.05, 0.18), (0.18, 0.36), (0.95, 1.12), (1.16, 1.30))
    # cartucho novo: aparece do lado direito, entra pela janela de ejecao e o ferrolho empurra para a camara
    if RC_MUN[0] <= t < 1.10:
        desce = chaves([(RC_MUN[0], 1.0, ""), (RC_MUN[1], 0.0, "io"), (1.10, 0.0, "lin")], t)
        empurra = chaves([(RC_MUN[0], 0.0, ""), (0.95, 0.0, "lin"), (1.10, -0.060, "in")], t)
        e["mun"] = Vector((-0.075 * desce, empurra, 0.022 * desce))      # entra pelo lado direito (janela de ejecao)
        e["mun_esc"] = 1.0 if t < 1.06 else 0.0001
    return e


def estado_tiro(t):
    """Disparo e, em seguida, o ciclo do ferrolho (ejeta a capsula)."""
    return estado_disparo(t) if t < T_DISPARO else estado_ferrolho(t - T_DISPARO)


def aplicar_estado(arm, e):
    S = Matrix.Diagonal((1.0 / math.sqrt(e["est"]), e["est"], 1.0 / math.sqrt(e["est"]), 1.0))
    # coice: a arma inteira vai para tras e o cano sobe (gira em volta do punho)
    K = Matrix.Translation((0, e["kick"], 0)) @ Matrix.Rotation(math.radians(-e["pitch"]), 4, 'X') @ S   # - = cano sobe
    pose_osso(arm, "Raiz", pre=K)
    pose_osso(arm, "Ferrolho", Vector((0, e["rec"], 0)), rot=rot_eixo(e["gir"], 'Y'), pre=K)
    pose_osso(arm, "Gatilho", rot=rot_eixo(e["gat"], 'X'), pre=K)
    pose_osso(arm, "Capsula", e["cap"], rot=rot_eixo(e["cap_rot"], 'X'), escala=e["cap_esc"], pre=K)
    pose_osso(arm, "Municao", e["mun"], escala=e["mun_esc"], pre=K)
    pose_osso(arm, "Clarao", escala=max(e["cla"], 0.0001), pre=K)


def construir_action(arm, nome, T, fn):
    act = bpy.data.actions.get(nome)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(nome)
    act.use_fake_user = True
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    frames = max(1, int(round(T * FPS)))
    for f in range(frames + 1):
        aplicar_estado(arm, fn(f / FPS))
        for pb in arm.pose.bones:
            pb.keyframe_insert("location", frame=f, group=pb.name)
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            pb.keyframe_insert("scale", frame=f, group=pb.name)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%-16s %3d quadros (%.2f s)" % (nome, frames, T))


def animar(arm):
    construir_action(arm, "Rifle_Pronto", 1.0 / FPS, lambda t: estado_base())
    construir_action(arm, "Rifle_Disparo", T_DISPARO, estado_disparo)
    construir_action(arm, "Rifle_Ferrolho", T_FERROLHO, estado_ferrolho)
    construir_action(arm, "Rifle_Recarga", T_RECARGA, estado_recarga)
    construir_action(arm, "Rifle_Tiro", T_TIRO, estado_tiro)


# ------------------------------------------------------------------ cartucho sozinho (municao no chao)

def cartucho_avulso():
    P = Peca()
    cartucho(P, 0.036, (0.0, 0.0058))
    ob = P.objeto("Cartucho_Rifle", Vector((0, 0, 0)))
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    log("cartucho avulso: %d triangulos" % tris)
    return ob


# ------------------------------------------------------------------ previas

def previas(arm, cart):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(640)
    sc.render.fps = FPS
    cart.hide_render = True
    arm.animation_data.action = bpy.data.actions["Rifle_Pronto"]
    sc.frame_set(0)
    imgs = []
    for pos, alvo, orto in (((-1.6, -0.1, 0.05), (0, -0.16, 0.0), 1.30), ((-0.75, -0.95, 0.35), (0, -0.16, 0.0), None),
                            ((-0.30, -0.10, 0.10), (0, -0.04, 0.02), None)):
        olhar(cam, pos, alvo, lente=55, orto=orto)
        imgs.append(render_px(sc, os.path.join(PREV, "_rifle.png")))
    # pecas separadas (vista explodida)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    for n, d in (("Ferrolho", Vector((0, 0.16, -0.06))), ("Gatilho", Vector((0, 0, -0.07))), ("Capsula", Vector((-0.06, 0, 0.12))),
                 ("Municao", Vector((-0.06, 0, 0.18))), ("Clarao", Vector((0, -0.06, 0)))):
        pose_osso(arm, n, d)
    olhar(cam, (-1.6, -0.1, 0.10), (0, -0.16, 0.0), orto=1.30)
    imgs.append(render_px(sc, os.path.join(PREV, "_rifle.png")))
    os.remove(os.path.join(PREV, "_rifle.png"))
    salvar_png(np.concatenate(imgs[:2], 1), os.path.join(PREV, "rifle_vistas.png"))
    salvar_png(np.concatenate(imgs[2:], 1), os.path.join(PREV, "rifle_detalhe_explodida.png"))
    # cartucho avulso
    cart.hide_render = False
    arm.hide_render = True
    for o in arm.children:
        o.hide_render = True
    olhar(cam, (-0.10, -0.06, 0.05), (0, 0.0, 0.006), lente=80)
    salvar_png(render_px(sc, os.path.join(PREV, "_c.png")), os.path.join(PREV, "rifle_cartucho.png"))
    os.remove(os.path.join(PREV, "_c.png"))
    cart.hide_render = True
    for o in arm.children:
        o.hide_render = False
    # GIF das animacoes (de lado, perto da caixa da culatra; o tiro mais devagar)
    sc.render.resolution_x, sc.render.resolution_y = 560, 420
    frames = []
    olhar(cam, (-0.95, -0.05, 0.10), (0, -0.20, 0.03), orto=0.95)
    for nome, lento in (("Rifle_Disparo", 2), ("Rifle_Ferrolho", 1), ("Rifle_Recarga", 1)):
        act = bpy.data.actions[nome]
        arm.animation_data.action = act
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            sc.frame_set(f)
            frames += [render_px(sc, os.path.join(PREV, "_g.png"))] * lento
        frames += [frames[-1]] * 8
    os.remove(os.path.join(PREV, "_g.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Rifle_Pecas.gif"), frames, 30)
    # ferrolho de perto (3/4 por cima, lado direito, para ver a capsula saindo)
    frames = []
    olhar(cam, (-0.42, -0.30, 0.30), (0, -0.02, 0.03), lente=50)
    for nome in ("Rifle_Ferrolho", "Rifle_Recarga"):
        act = bpy.data.actions[nome]
        arm.animation_data.action = act
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            sc.frame_set(f)
            frames.append(render_px(sc, os.path.join(PREV, "_g.png")))
        frames += [frames[-1]] * 8
    os.remove(os.path.join(PREV, "_g.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Rifle_Ferrolho_Perto.gif"), frames, 30)
    log("previas salvas")


def exportar(objs, caminho, anim):
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=caminho, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', mesh_smooth_type='FACE',
        bake_anim=anim, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    log("FBX:", caminho)


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.context.scene.render.fps = FPS
    arm, objs = montar()
    animar(arm)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    exportar([arm] + list(objs.values()), FBX, True)
    cart = cartucho_avulso()
    exportar([cart], FBX_CARTUCHO, False)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    if "--sem-previas" not in sys.argv:
        previas(arm, cart)


if __name__ == "__main__":
    main()
