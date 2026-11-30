# -*- coding: utf-8 -*-
"""
Animacoes do INIMIGO ZUMBI (mesmo corpo e esqueleto do personagem; na Unity ele fica verde):
  Zumbi_Andar   - andar arrastado: costas arqueadas, bracos caidos, cabeca inclinada, uma perna arrasta
  Zumbi_Ataque  - levanta os dois bracos e golpeia de cima para baixo
  Zumbi_Morte   - cambaleia para frente e cai de cara no chao

Referencias: o andar humano e simetrico, o do zumbi nao (passo grande, passo pequeno, arrasta);
tronco inclinado para frente; movimento um pouco travado; cabeca e bracos atrasados (soltos).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_zumbi.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
from animar_ataques import Ref
from animar_morte import pose, mix, interp, build_lpose, corpo_min_z, build, V

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Zumbi.fbx")
FPS = 30


def log(*a):
    print("[zumbi]", *a, flush=True)


def onda(t, T, fase=0.0):
    return math.sin(2 * math.pi * (t / T + fase))


# ------------------------------------------------------------------ pose base do zumbi

def base_zumbi(rig, ref):
    FL, FR = rig.feet["Left"]["ankle"].copy(), rig.feet["Right"]["ankle"].copy()
    return dict(
        hloc=V(0, 0.02, -0.05), hx=4.0, hy=0.0, hz=0.0,
        sx=12.0, sy=0.0, sz=0.0, cx=12.0, ux=10.0, uz=0.0,      # costas arqueadas (curvadas para frente)
        nx=-8.0, ny=22.0, nz=4.0, dx=6.0,                        # cabeca pendendo e inclinada para o lado
        fl=0.0, fr=0.0, tl=0.0, tr=0.0,
        wl=V(0.22, -0.30, 0.72), wr=V(-0.20, -0.33, 0.69),       # bracos caidos (quase esticados) na frente do corpo
        pl=V(1.0, 0.5, 0.0), pr=V(-1.0, 0.5, 0.0),
        al=FL, ar=FR, kl=V(0, -1, 0), kr=V(0, -1, 0))


# ------------------------------------------------------------------ andar

ZW = dict(T=1.8, sf=0.66, S=0.42, strike=-3.0, strike_end=0.06, off=18.0, off_start=0.50, dy=0.0,
          c1=(0.0, -0.03, 0.07), c2=(0.0, -0.05, 0.045))
ZW["v"] = ZW["S"] / (ZW["sf"] * ZW["T"])
FASE_DIREITA = 0.55            # ritmo irregular: a perna direita nao fica exatamente no meio do ciclo


def perna_zumbi(rig, side, t):
    P = ZW
    p = (t / P["T"] + (0.0 if side == "Left" else FASE_DIREITA)) % 1.0
    if p < P["sf"]:
        A, R, Rt, _ = Lc.stance(rig, side, p, P)
        pitch = math.degrees(R.to_euler().x)
        tt = -pitch if Rt == Matrix.Identity(3) else 0.0
        return A, pitch, tt
    u = (p - P["sf"]) / (1 - P["sf"])
    A_off, _, _, _ = Lc.stance(rig, side, P["sf"], P)
    A_on, _, _, _ = Lc.stance(rig, side, 0.0, P)
    if side == "Left":
        A, R, Rt = Lc.swing(rig, side, u, A_off, P["off"], A_on, P["strike"], P)
        return A, math.degrees(R.to_euler().x), 0.0
    # perna direita ARRASTA: quase nao sobe e os dedos raspam o chao
    s = Lc.smooth(u)
    A = A_off.lerp(A_on, s) + Vector((0, 0, 0.032 * math.sin(math.pi * u)))
    pitch = P["off"] * (1 - Lc.smooth(u / 0.85)) + 6.0 * math.sin(math.pi * u)
    return A, pitch, -pitch * 0.6


def make_andar(rig, ref):
    B = base_zumbi(rig, ref)
    T = ZW["T"]

    def fn(t):
        p = dict(B)
        # perna esquerda boa, perna direita "fraca": o corpo afunda quando apoia na direita
        apoio_dir = max(0.0, onda(t, T, FASE_DIREITA - 0.15))
        apoio_esq = max(0.0, onda(t, T, -0.15))
        z = -0.05 - 0.03 * apoio_dir - 0.012 * apoio_esq
        lat = 0.045 * onda(t, T, 0.05) - 0.012 * apoio_dir
        p["hloc"] = V(lat, 0.02, z)
        p["hy"] = -6.0 * onda(t, T, 0.05) - 3.0 * apoio_dir           # balanca de um lado para o outro (cambaleia)
        p["hz"] = -5.0 * math.cos(2 * math.pi * t / T)
        p["sy"] = 3.0 * onda(t, T, 0.05)                              # o tronco compensa so um pouco
        p["sx"] = B["sx"] + 3.0 * apoio_dir                           # tranco para frente no passo ruim
        p["uz"] = 4.0 * math.cos(2 * math.pi * t / T)
        # cabeca solta: atrasa em relacao ao corpo
        p["nx"] = B["nx"] + 4.0 * onda(t, T / 2, -0.12)
        p["ny"] = B["ny"] + 3.0 * onda(t, T, -0.10)
        p["nz"] = -3.0 * math.cos(2 * math.pi * (t / T - 0.12))
        # bracos pendurados balancando soltos (atrasados e assimetricos)
        bl = onda(t, T, 0.30)
        br = onda(t, T, 0.85)
        p["wl"] = B["wl"] + V(0.02 * onda(t, T, 0.3), 0.05 * bl, 0.01 * abs(bl))
        p["wr"] = B["wr"] + V(-0.03 * onda(t, T, 0.8), 0.08 * br, 0.015 * abs(br))
        for side, a, f, tt in (("Left", "al", "fl", "tl"), ("Right", "ar", "fr", "tr")):
            A, pitch, toe = perna_zumbi(rig, side, t)
            p[a], p[f], p[tt] = A, pitch, toe
        return p

    keys_fn = fn
    return T, keys_fn


# ------------------------------------------------------------------ ataque de cima para baixo

def make_ataque(rig, ref):
    B = base_zumbi(rig, ref)
    FR = B["ar"]
    T = 1.4
    # sobe os dois bracos (antecipacao lenta), o tronco arqueia para tras
    P1 = pose(B, wl=V(0.15, -0.06, 1.78), wr=V(-0.13, -0.06, 1.78), pl=V(1, 0.2, 0.5), pr=V(-1, 0.2, 0.5),
              sx=0.0, cx=-4.0, ux=-4.0, nx=-16.0, hloc=V(0.0, 0.05, -0.03), hx=-3.0)
    P2 = pose(P1, wl=V(0.14, -0.10, 1.84), wr=V(-0.12, -0.10, 1.84), ar=FR + V(0, -0.06, 0.05))
    # golpe rapido de cima para baixo, com passo a frente
    # os bracos descem em arco pela frente (nao passam pelo rosto)
    P25 = pose(P2, wl=V(0.20, -0.52, 1.50), wr=V(-0.18, -0.52, 1.50), sx=18.0, cx=8.0, ux=4.0, nx=-4.0,
               hloc=V(0.0, -0.04, -0.08), hx=4.0, ar=FR + V(0, -0.14, 0.04))
    P3 = pose(B, wl=V(0.12, -0.56, 0.86), wr=V(-0.10, -0.56, 0.86), pl=V(1, 0.4, -0.2), pr=V(-1, 0.4, -0.2),
              sx=30.0, cx=18.0, ux=12.0, nx=6.0, hloc=V(0.0, -0.10, -0.12), hx=8.0, ar=FR + V(0, -0.20, 0.0))
    P4 = pose(P3, wl=V(0.12, -0.55, 0.80), wr=V(-0.10, -0.55, 0.80))
    P5 = pose(B, sx=22.0, cx=14.0, hloc=V(0.0, -0.05, -0.08), ar=FR + V(0, -0.20, 0.0),
              wl=V(0.18, -0.40, 0.78), wr=V(-0.16, -0.40, 0.76))
    P6 = pose(B, ar=FR + V(0, -0.10, 0.04))
    keys = [(0.0, B, ""), (0.45, P1, "io"), (0.56, P2, "out"), (0.63, P25, "in"), (0.69, P3, "lin"), (0.78, P4, "out"),
            (1.05, P5, "io"), (1.22, P6, "io"), (T, B, "io")]
    return T, keys


# ------------------------------------------------------------------ morte: cai de cara no chao

def make_morte(rig, ref, fix=0.0):
    B = base_zumbi(rig, ref)
    FL, FR = B["al"], B["ar"]
    T = 2.2
    P1 = pose(B, sx=4.0, cx=4.0, nx=-20.0, ny=6.0, hloc=V(0, 0.06, -0.04), hx=-4.0,       # recebe o golpe
              wl=V(0.30, -0.10, 0.90), wr=V(-0.28, -0.08, 0.88))
    P2a = pose(P1, ar=FR + V(0, -0.12, 0.08), sx=16.0, nx=0.0, hloc=V(0, -0.02, -0.06))
    P2 = pose(B, ar=FR + V(0, -0.26, 0.0), sx=26.0, cx=14.0, nx=14.0, ny=10.0,            # cambaleia para frente
              hloc=V(0, -0.12, -0.09), wl=V(0.20, -0.32, 0.70), wr=V(-0.18, -0.36, 0.68))
    P3 = pose(P2, hx=28.0, hloc=V(0, -0.30, -0.22), sx=20.0, nx=8.0,                    # tomba duro para frente
              wl=V(0.22, -0.55, 0.55), wr=V(-0.20, -0.58, 0.52))
    hy_d = -0.58
    DEITADO = pose(B, hloc=V(0.0, hy_d, -0.82 + fix), hx=90.0, hy=0.0, hz=0.0,             # de cara no chao
                   sx=4.0, sy=0.0, sz=0.0, cx=4.0, ux=2.0, uz=0.0, nx=-4.0, ny=6.0, nz=0.0, dx=0.0,
                   wl=V(0.27, hy_d + 0.02, 0.08), wr=V(-0.27, hy_d + 0.04, 0.08),       # bracos caidos ao lado
                   pl=V(1.0, 0.0, 0.3), pr=V(-1.0, 0.0, 0.3),
                   al=V(0.15, hy_d + 0.77, 0.08), ar=V(-0.14, hy_d + 0.78, 0.08), fl=160.0, fr=160.0,
                   tl=0.0, tr=0.0, kl=V(0, 0, -1), kr=V(0, 0, -1))
    # no meio da queda os pes saem do chao (a ponta nao atravessa o piso)
    P35 = mix(P3, DEITADO, 0.55)
    P35["al"] = P35["al"] + V(0, 0, 0.12)
    P35["ar"] = P35["ar"] + V(0, 0, 0.12)
    QUIQUE = pose(DEITADO, hloc=DEITADO["hloc"] + V(0, 0, 0.035), hx=86.0)
    keys = [(0.0, B, ""), (0.22, P1, "out"), (0.42, P2a, "io"), (0.62, P2, "io"), (0.98, P3, "in"),
            (1.16, P35, "in"), (1.30, DEITADO, "lin"), (1.42, QUIQUE, "out"), (1.60, DEITADO, "in"), (T, DEITADO, "lin")]
    return T, keys, DEITADO


# ------------------------------------------------------------------ construcao

def build_fn(rig, order, name, T, fn):
    """Como animar_morte.build, mas a pose vem de uma funcao (ciclo de andar)."""
    keys = [(i / FPS, fn(i / FPS), "lin") for i in range(int(round(T * FPS)) + 1)]
    return build(rig, order, name, T, keys)


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    ref = Ref(rig, order)

    # ajuste do chao na pose deitada (ignora as maos)
    _, _, deitado = make_morte(rig, ref)
    Lc.apply_lpose(rig, build_lpose(deitado), order)
    mz = corpo_min_z(excluir=("Corpo_Maos",))
    log("pose deitada: ponto mais baixo %.3f m -> ajuste %.3f m" % (mz, -mz))

    T, fn = make_andar(rig, ref)
    build_fn(rig, order, "Zumbi_Andar", T, fn)
    T, keys = make_ataque(rig, ref)
    build(rig, order, "Zumbi_Ataque", T, keys)
    T, keys, _ = make_morte(rig, ref, fix=-mz)
    build(rig, order, "Zumbi_Morte", T, keys)
    # deslocamento do chao do andar (so para o GIF de conferencia)
    act = bpy.data.actions["Zumbi_Andar"]
    arm.animation_data.action = act
    for f in range(int(act.frame_end) + 1):
        arm["chao"] = ZW["v"] * f / FPS
        arm.keyframe_insert('["chao"]', frame=f)
    log("velocidade do andar: %.2f m/s" % ZW["v"])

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
