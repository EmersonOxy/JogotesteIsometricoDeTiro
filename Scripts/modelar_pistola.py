# -*- coding: utf-8 -*-
"""
Pistola low poly com pecas que se encaixam e se mexem (esqueleto proprio):
  Raiz        - armacao: trilho, cabo OCO (o carregador entra dentro), guarda-mato, talas de madeira
  Ferrolho    - corre para tras no tiro (encaixado em cima do trilho), com massa de mira e alca de mira
  Cano        - dentro do ferrolho; a boca aparece na frente e inclina um pouco quando o ferrolho recua
  Gatilho     - dentro do guarda-mato, gira para tras
  Cao         - atras do ferrolho; armado (deitado para tras); cai no tiro e o ferrolho arma de novo
  Carregador  - dentro do cabo, com uma bala em cima; desliza para fora pela base do cabo
  Clarao      - clarao de tiro (estrela), escondido (escala 0) fora do disparo

Animacoes (exageradas, estilo desenho): Pistola_Pronta, Pistola_Disparo, Pistola_Recarga.
Eixos (Blender): origem = centro do cabo (onde a mao fecha), cano para -Y (frente), cima +Z.

Uso:
  blender -b --factory-startup --python Scripts/modelar_pistola.py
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
BLEND = os.path.join(ROOT, "Blender", "Pistola.blend")
FBX = os.path.join(ROOT, "Export", "Pistola.fbx")
PREV = os.path.join(ROOT, "Blender", "Previews")
FPS = 30

INCL = math.radians(15.0)                 # inclinacao do cabo
CABO_TOPO, CABO_BASE = 0.040, -0.058
EIXO_Z = 0.076                            # altura do eixo do cano

CORES = {
    "M_Pistola_Metal": ((0.20, 0.21, 0.23), 0.85, 0.40),
    "M_Pistola_Ferrolho": ((0.30, 0.31, 0.34), 0.85, 0.30),
    "M_Pistola_Escuro": ((0.08, 0.08, 0.09), 0.50, 0.60),
    "M_Pistola_Madeira": ((0.42, 0.22, 0.10), 0.0, 0.65),
    "M_Pistola_Latao": ((0.85, 0.62, 0.22), 0.9, 0.30),
    "M_Pistola_Clarao": ((1.00, 0.82, 0.25), 0.0, 1.00),
}


def log(*a):
    print("[pistola]", *a, flush=True)


def centro_cabo(z):
    """Linha do meio do cabo (inclinado): mais para tras quanto mais para baixo."""
    return -z * math.tan(INCL)


class Peca:
    def __init__(self):
        self.v, self.f, self.m = [], [], []

    def prisma(self, perfil_yz, x0, x1, mat):
        """Perfil (y, z) extrudado de x0 ate x1 (tampas trianguladas: funciona com perfil concavo)."""
        bm = bmesh.new()
        vs0 = [bm.verts.new((x0, y, z)) for y, z in perfil_yz]
        vs1 = [bm.verts.new((x1, y, z)) for y, z in perfil_yz]
        n = len(perfil_yz)
        bm.faces.new(vs0)
        bm.faces.new(list(reversed(vs1)))
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((vs0[i], vs0[j], vs1[j], vs1[i]))
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self._juntar(bm, mat)

    def caixa(self, c, t, mat):
        x, y, z = c
        sx, sy, sz = t[0] / 2, t[1] / 2, t[2] / 2
        self.prisma([(y - sy, z - sz), (y + sy, z - sz), (y + sy, z + sz), (y - sy, z + sz)], x - sx, x + sx, mat)

    def cilindro_y(self, y0, y1, z, r, lados, mat, x=0.0):
        bm = bmesh.new()
        a0 = [bm.verts.new((x + r * math.cos(2 * math.pi * k / lados + math.pi / lados), y0,
                            z + r * math.sin(2 * math.pi * k / lados + math.pi / lados))) for k in range(lados)]
        a1 = [bm.verts.new((v.co.x, y1, v.co.z)) for v in a0]
        bm.faces.new(a0)
        bm.faces.new(list(reversed(a1)))
        for k in range(lados):
            j = (k + 1) % lados
            bm.faces.new((a0[k], a0[j], a1[j], a1[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        self._juntar(bm, mat)

    def _juntar(self, bm, mat):
        off = len(self.v)
        bm.verts.index_update()
        self.v += [v.co.copy() for v in bm.verts]
        for f in bm.faces:
            self.f.append([off + v.index for v in f.verts])
            self.m.append(mat)
        bm.free()

    def objeto(self, nome, origem):
        me = bpy.data.meshes.new(nome)
        me.from_pydata([tuple(v - origem) for v in self.v], [], self.f)
        me.update()
        usados = []
        for mname in self.m:
            if mname not in usados:
                usados.append(mname)
        for mname in usados:
            me.materials.append(material(mname))
        for poly, mname in zip(me.polygons, self.m):
            poly.material_index = usados.index(mname)
            poly.use_smooth = False
        ob = bpy.data.objects.new(nome, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def material(nome):
    m = bpy.data.materials.get(nome)
    if m:
        return m
    cor, metal, rug = CORES[nome]
    m = bpy.data.materials.new(nome)
    m.diffuse_color = (*cor, 1.0)
    m.metallic, m.roughness = metal, rug
    return m


def parede_cabo(meia_prof_ext, meia_prof_int, frente):
    """Parede da frente (ou de tras) do cabo inclinado: perfil (y, z)."""
    s = -1 if frente else 1
    zt, zb = CABO_TOPO, CABO_BASE
    return [(centro_cabo(zt) + s * meia_prof_int, zt), (centro_cabo(zt) + s * meia_prof_ext, zt),
            (centro_cabo(zb) + s * meia_prof_ext, zb), (centro_cabo(zb) + s * meia_prof_int, zb)]


def perfil_cabo(meia_prof, zt, zb):
    return [(centro_cabo(zt) - meia_prof, zt), (centro_cabo(zt) + meia_prof, zt),
            (centro_cabo(zb) + meia_prof, zb), (centro_cabo(zb) - meia_prof, zb)]


# ------------------------------------------------------------------ pecas

def construir():
    pecas = {}
    # ---- armacao (Raiz)
    A = Peca()
    A.prisma([(-0.122, 0.047), (-0.122, 0.060), (0.046, 0.060), (0.046, 0.050), (0.032, 0.041),
              (0.016, CABO_TOPO), (-0.040, CABO_TOPO), (-0.048, 0.047)], -0.013, 0.013, "M_Pistola_Metal")
    EXT, INT, LARG, LARG_INT = 0.026, 0.0225, 0.0155, 0.012
    A.prisma(perfil_cabo(EXT, CABO_TOPO, CABO_BASE), LARG_INT, LARG, "M_Pistola_Metal")         # parede esquerda
    A.prisma(perfil_cabo(EXT, CABO_TOPO, CABO_BASE), -LARG, -LARG_INT, "M_Pistola_Metal")       # parede direita
    A.prisma(parede_cabo(EXT, INT, True), -LARG_INT, LARG_INT, "M_Pistola_Metal")               # frente
    A.prisma(parede_cabo(EXT, INT, False), -LARG_INT, LARG_INT, "M_Pistola_Metal")              # tras
    for s in (1, -1):                                                                          # talas de madeira
        A.prisma(perfil_cabo(0.020, CABO_TOPO - 0.010, CABO_BASE + 0.008), s * LARG, s * (LARG + 0.0022), "M_Pistola_Madeira")
    # guarda-mato
    A.prisma([(-0.074, 0.016), (-0.030, 0.016), (-0.030, 0.021), (-0.071, 0.021)], -0.006, 0.006, "M_Pistola_Metal")
    A.prisma([(-0.080, 0.022), (-0.074, 0.016), (-0.071, 0.021), (-0.074, 0.047), (-0.080, 0.047)], -0.006, 0.006, "M_Pistola_Metal")
    # botao do carregador
    A.caixa((0.0158, -0.040, 0.034), (0.003, 0.008, 0.007), "M_Pistola_Escuro")
    pecas["Raiz"] = (A, Vector((0, 0, 0)))

    # ---- ferrolho: encaixa no trilho (z 0.060) e cobre o cano
    F = Peca()
    F.prisma([(-0.150, 0.060), (-0.150, 0.086), (-0.144, 0.092), (0.040, 0.092), (0.042, 0.088), (0.042, 0.060)],
             -0.015, 0.015, "M_Pistola_Ferrolho")
    F.caixa((-0.0152, -0.033, 0.083), (0.0012, 0.034, 0.014), "M_Pistola_Escuro")              # janela de ejecao
    for k in range(4):                                                                         # serrilha de tras
        for s in (1, -1):
            F.caixa((s * 0.0152, 0.018 + k * 0.006, 0.076), (0.0010, 0.0022, 0.024), "M_Pistola_Escuro")
    F.caixa((0.0, -0.139, 0.095), (0.003, 0.005, 0.007), "M_Pistola_Escuro")                   # massa de mira
    for s in (1, -1):
        F.caixa((s * 0.006, 0.033, 0.0955), (0.005, 0.006, 0.008), "M_Pistola_Escuro")         # alca de mira
    pecas["Ferrolho"] = (F, Vector((0, 0.040, EIXO_Z)))

    # ---- cano
    C = Peca()
    C.cilindro_y(-0.153, -0.020, EIXO_Z, 0.0068, 8, "M_Pistola_Metal")
    C.cilindro_y(-0.1535, -0.150, EIXO_Z, 0.0035, 6, "M_Pistola_Escuro")                      # boca escura
    pecas["Cano"] = (C, Vector((0, -0.120, EIXO_Z)))

    # ---- gatilho
    G = Peca()
    G.prisma([(-0.052, 0.046), (-0.045, 0.046), (-0.044, 0.033), (-0.047, 0.022), (-0.053, 0.020),
              (-0.051, 0.032)], -0.003, 0.003, "M_Pistola_Escuro")
    pecas["Gatilho"] = (G, Vector((0, -0.049, 0.044)))

    # ---- cao (armado = deitado para tras)
    H = Peca()
    H.prisma([(0.032, 0.054), (0.040, 0.053), (0.064, 0.058), (0.067, 0.064), (0.061, 0.066), (0.036, 0.062)],
             -0.004, 0.004, "M_Pistola_Escuro")
    pecas["Cao"] = (H, Vector((0, 0.036, 0.058)))

    # ---- carregador (dentro do cabo) + bala em cima
    M = Peca()
    M.prisma(perfil_cabo(0.0215, 0.038, CABO_BASE), -0.0115, 0.0115, "M_Pistola_Escuro")
    M.prisma(perfil_cabo(0.028, CABO_BASE, CABO_BASE - 0.006), -0.016, 0.016, "M_Pistola_Metal")   # base
    M.cilindro_y(centro_cabo(0.043) - 0.012, centro_cabo(0.043) + 0.010, 0.043, 0.0045, 6, "M_Pistola_Latao")
    pecas["Carregador"] = (M, Vector((0, centro_cabo(0.038), 0.038)))

    # ---- clarao do tiro (estrela + pontas para frente)
    K = Peca()
    bm = bmesh.new()
    y0 = -0.156
    ring = []
    for k in range(16):
        r = 0.050 if k % 2 == 0 else 0.019
        a = 2 * math.pi * k / 16
        ring.append(bm.verts.new((r * math.cos(a), y0, EIXO_Z + r * math.sin(a))))
    centro = bm.verts.new((0, y0 - 0.004, EIXO_Z))
    for k in range(16):
        bm.faces.new((centro, ring[k], ring[(k + 1) % 16]))
    ponta = bm.verts.new((0, y0 - 0.085, EIXO_Z))
    base = [bm.verts.new((0.014 * math.cos(2 * math.pi * k / 5), y0, EIXO_Z + 0.014 * math.sin(2 * math.pi * k / 5))) for k in range(5)]
    for k in range(5):
        bm.faces.new((ponta, base[(k + 1) % 5], base[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    K._juntar(bm, "M_Pistola_Clarao")
    pecas["Clarao"] = (K, Vector((0, y0, EIXO_Z)))
    return pecas


def montar():
    pecas = construir()
    arm_data = bpy.data.armatures.new("Pistola_Rig")
    arm = bpy.data.objects.new("Pistola", arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for nome, (_, piv) in pecas.items():
        eb = arm_data.edit_bones.new(nome)
        eb.head = piv
        eb.tail = piv + Vector((0, 0, 0.03))
        eb.roll = 0.0
        if nome != "Raiz":
            eb.parent = arm_data.edit_bones["Raiz"]
    bpy.ops.object.mode_set(mode='OBJECT')
    objs = {}
    for nome, (peca, piv) in pecas.items():
        ob = peca.objeto("Pistola_" + nome, piv)
        ob.parent = arm
        ob.parent_type = 'BONE'
        ob.parent_bone = nome
        comp = arm_data.bones[nome].length
        ob.matrix_parent_inverse = Matrix.Translation((0, -comp, 0)) @ arm_data.bones[nome].matrix_local.inverted() @ Matrix.Translation(piv)
        ob.matrix_basis = Matrix.Identity(4)
        objs[nome] = ob
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs.values())
    log("pecas: %s | triangulos %d" % (", ".join(objs), tris))
    return arm, objs


# ------------------------------------------------------------------ animacoes da pistola

def chaves(keys, t):
    """keys: [(t, valor, curva)] com curvas 'in', 'out', 'io', 'lin', 'step'."""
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
            elif k == "volta":                    # passa um pouco do ponto e volta (desenho)
                u = 1 - (1 - u) ** 3 + math.sin(math.pi * u) * 0.25 * (1 - u)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


def pose_osso(arm, nome, desloc=Vector(), rot_x=0.0, escala=1.0, pre=None):
    """Pose do osso no espaco da pistola. 'pre' = deformacao da pistola inteira (estica/encolhe)."""
    b = arm.data.bones[nome]
    pb = arm.pose.bones[nome]
    R = Matrix.Rotation(math.radians(rot_x), 3, 'X')
    M = (R @ b.matrix_local.to_3x3()) * escala
    W = Matrix.Translation(b.head_local + desloc) @ M.to_4x4()
    pb.matrix = (pre @ W) if pre is not None else W
    bpy.context.view_layer.update()


DIR_CABO = Vector((0, -math.sin(INCL), math.cos(INCL)))     # de baixo para cima ao longo do cabo
T_DISPARO = 0.40
T_RECARGA = 1.50
# tempos da recarga (iguais aos da animacao do personagem)
RC = dict(solta=0.12, sai=0.22, some=0.30, volta=0.95, entra=1.06, libera=1.16)


def estado_disparo(t):
    k = T_DISPARO
    fer = chaves([(0, 0.0, ""), (0.015, 0.0, "lin"), (0.040, 0.050, "in"), (0.075, 0.050, "lin"),
                  (0.160, 0.0, "volta"), (k, 0.0, "lin")], t)
    gat = chaves([(0, 0.0, ""), (0.015, 24.0, "in"), (0.10, 24.0, "lin"), (0.20, 0.0, "out"), (k, 0.0, "lin")], t)
    cao = chaves([(0, 0.0, ""), (0.012, 0.0, "lin"), (0.020, 62.0, "in"), (0.040, 0.0, "in"), (k, 0.0, "lin")], t)
    cano = chaves([(0, 0.0, ""), (0.030, 0.0, "lin"), (0.045, -6.0, "in"), (0.090, -6.0, "lin"), (0.150, 0.0, "out"), (k, 0.0, "lin")], t)
    cla = chaves([(0, 0.0, ""), (0.012, 0.0, "lin"), (0.022, 1.35, "out"), (0.040, 1.0, "lin"), (0.065, 0.0, "in"), (k, 0.0, "lin")], t)
    est = chaves([(0, 1.0, ""), (0.020, 0.86, "in"), (0.080, 1.08, "out"), (0.180, 1.0, "out"), (k, 1.0, "lin")], t)   # estica/encolhe
    return dict(fer=fer, gat=gat, cao=cao, cano=cano, cla=cla, est=est, mag=0.0, mag_esc=1.0)


def estado_recarga(t):
    k = T_RECARGA
    # o ferrolho comeca travado para tras (atirou ate acabar) e volta no final com um tranco
    fer = chaves([(0, 0.050, ""), (RC["libera"], 0.050, "lin"), (RC["libera"] + 0.05, 0.0, "in"), (k, 0.0, "lin")], t)
    cano = chaves([(0, -6.0, ""), (RC["libera"], -6.0, "lin"), (RC["libera"] + 0.05, 0.0, "in"), (k, 0.0, "lin")], t)
    # carregador: escorrega para fora, some (vai para a mao esquerda), volta por baixo e entra com um tapa
    mag = chaves([(0, 0.0, ""), (RC["solta"], 0.0, "lin"), (RC["sai"], 0.070, "out"), (RC["some"], 0.085, "lin"),
                  (RC["volta"], 0.085, "step"), (RC["entra"], 0.0, "in"), (k, 0.0, "lin")], t)
    mag_esc = 0.0 if RC["some"] < t < RC["volta"] else 1.0
    return dict(fer=fer, gat=0.0, cao=0.0, cano=cano, cla=0.0, est=1.0, mag=mag, mag_esc=mag_esc)


def aplicar_estado(arm, e):
    # estica/encolhe (desenho): a pistola inteira, no sentido do cano, a partir do cabo
    S = Matrix.Diagonal((1.0 / math.sqrt(e["est"]), e["est"], 1.0 / math.sqrt(e["est"]), 1.0))
    pose_osso(arm, "Raiz", pre=S)
    pose_osso(arm, "Ferrolho", Vector((0, e["fer"], 0)), pre=S)
    pose_osso(arm, "Cano", rot_x=e["cano"], pre=S)
    pose_osso(arm, "Gatilho", rot_x=e["gat"], pre=S)
    pose_osso(arm, "Cao", rot_x=e["cao"], pre=S)
    pose_osso(arm, "Carregador", -DIR_CABO * e["mag"], escala=max(e["mag_esc"], 0.0001), pre=S)
    pose_osso(arm, "Clarao", escala=max(e["cla"], 0.0001), pre=S)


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
    return act


def animar(arm):
    repouso = lambda t: dict(fer=0.0, gat=0.0, cao=0.0, cano=0.0, cla=0.0, est=1.0, mag=0.0, mag_esc=1.0)
    construir_action(arm, "Pistola_Pronta", 1.0 / FPS, repouso)
    construir_action(arm, "Pistola_Disparo", T_DISPARO, estado_disparo)
    construir_action(arm, "Pistola_Recarga", T_RECARGA, estado_recarga)


# ------------------------------------------------------------------ previas

def previas(arm):
    import gerar_gifs as GG
    from modelar_espada import cena_render, olhar, render_px, salvar_png
    sc, cam = cena_render(640)
    sc.render.fps = FPS
    arm.animation_data.action = bpy.data.actions["Pistola_Pronta"]
    sc.frame_set(0)
    imgs = []
    for pos, alvo, orto in (((-0.75, 0.0, 0.03), (0, -0.05, 0.02), 0.32), ((-0.40, -0.48, 0.25), (0, -0.04, 0.02), None),
                            ((0.0, 0.55, 0.12), (0, -0.04, 0.03), None)):
        olhar(cam, pos, alvo, lente=60, orto=orto)
        imgs.append(render_px(sc, os.path.join(PREV, "_pistola.png")))
    # vista explodida: pecas separadas (mostra o encaixe)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    sep = {"Ferrolho": Vector((0, 0, 0.05)), "Cano": Vector((0, -0.02, 0.10)), "Carregador": -DIR_CABO * 0.10,
           "Gatilho": Vector((0, 0, -0.045)), "Cao": Vector((0, 0.05, 0.02)), "Clarao": Vector((0, -0.05, 0))}
    for n, d in sep.items():
        pose_osso(arm, n, d, escala=1.0)
    olhar(cam, (-0.85, 0.0, 0.05), (0, -0.04, 0.02), orto=0.42)
    imgs.append(render_px(sc, os.path.join(PREV, "_pistola.png")))
    os.remove(os.path.join(PREV, "_pistola.png"))
    salvar_png(np.concatenate(imgs, 1), os.path.join(PREV, "pistola_vistas.png"))
    # GIF das animacoes da pistola (de lado, bem de perto, devagar para ver as pecas)
    sc.render.resolution_x = sc.render.resolution_y = 420
    olhar(cam, (-0.62, -0.10, 0.06), (0, -0.05, 0.01), orto=0.36)
    frames = []
    for nome, lento in (("Pistola_Disparo", 3), ("Pistola_Recarga", 1)):
        act = bpy.data.actions[nome]
        arm.animation_data.action = act
        for f in range(int(act.frame_start), int(act.frame_end) + 1):
            sc.frame_set(f)
            img = render_px(sc, os.path.join(PREV, "_g.png"))
            frames += [img] * lento
        frames += [frames[-1]] * 8
    os.remove(os.path.join(PREV, "_g.png"))
    GG.write_gif(os.path.join(ROOT, "GIFs", "Pistola_Pecas.gif"), frames, 30)
    log("previas salvas")


def main():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    bpy.context.scene.render.fps = FPS
    arm, objs = montar()
    animar(arm)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    for o in bpy.context.scene.objects:
        o.select_set(o == arm or o.parent == arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=FBX, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', mesh_smooth_type='FACE',
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.0)
    log("FBX:", FBX)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
    if "--sem-previas" not in sys.argv:
        previas(arm)


if __name__ == "__main__":
    main()
