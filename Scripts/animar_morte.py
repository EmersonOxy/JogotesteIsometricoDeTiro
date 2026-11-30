# -*- coding: utf-8 -*-
"""
Morte, transicao e nascimento do PersonagemBase:
  Morte                  - leva a mao a barriga, cambaleia, cai de joelhos e tomba de frente no chao
  Morte_Para_Nascimento  - do chao: apoia as maos, empurra o corpo e fica ajoelhado com a cabeca baixa
  Nascimento             - ajoelhado (um joelho no chao, cabeca baixa) levanta e termina no idle

Fim da Morte = inicio da transicao; fim da transicao = inicio do Nascimento (encaixe perfeito).
As poses sao descritas por pontos (punhos, tornozelos, joelhos) e angulos do tronco; o corpo
deitado e ajustado automaticamente para encostar no chao sem atravessar.

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_morte.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
from animar_ataques import Ref, ease

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_MorteNascimento.fbx")
FPS = 30
V = lambda x, y, z: Vector((x, y, z))


def log(*a):
    print("[morte]", *a, flush=True)


# ------------------------------------------------------------------ poses como dicionarios de parametros

ANG = ["hx", "hy", "hz", "sx", "sy", "sz", "cx", "ux", "uz", "nx", "ny", "nz", "dx", "fl", "fr", "tl", "tr"]
VEC = ["hloc", "wl", "wr", "pl", "pr", "al", "ar", "kl", "kr"]


def pose(base, **kw):
    p = dict(base)
    p.update(kw)
    return p


def mix(a, b, u):
    return {k: a[k] + (b[k] - a[k]) * u for k in a}


def interp(keys, t):
    """keys: [(tempo, pose, curva)] -> pose interpolada"""
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, p0, _), (t1, p1, kind) in zip(keys, keys[1:]):
        if t <= t1:
            return mix(p0, p1, ease((t - t0) / (t1 - t0), kind))
    return keys[-1][1]


def build_lpose(p):
    L = Lc.LPose()
    for side, s in Lc.SIDES:
        L.add(side + "Shoulder", 'Y', s * 4)
    L.loc("Hips", p["hloc"])
    L.add("Hips", 'X', p["hx"])
    L.add("Hips", 'Y', p["hy"])
    L.add("Hips", 'Z', p["hz"])
    L.add("Spine", 'X', p["sx"])
    L.add("Spine", 'Y', p["sy"])
    L.add("Spine", 'Z', p["sz"])
    L.add("Chest", 'X', p["cx"])
    L.add("UpperChest", 'X', p["ux"])
    L.add("UpperChest", 'Z', p["uz"])
    L.add("Neck", 'X', p["nx"])
    L.add("Neck", 'Y', p["ny"])
    L.add("Neck", 'Z', p["nz"])
    L.add("Head", 'X', 3 + p["dx"])
    L.arm("Left", p["wl"], p["pl"].normalized())
    L.arm("Right", p["wr"], p["pr"].normalized())
    for side, a, f, k, tt in (("Left", "al", "fl", "kl", "tl"), ("Right", "ar", "fr", "kr", "tr")):
        Rf = Matrix.Rotation(math.radians(p[f]), 3, 'X')
        Rt = Matrix.Rotation(math.radians(p[f] + p[tt]), 3, 'X')
        L.leg(side, p[a], Rf, Rt, pole=p[k].normalized())
    return L


# ------------------------------------------------------------------ verificacoes (chao)

def corpo_min_z(com_nome=False, excluir=()):
    dg = bpy.context.evaluated_depsgraph_get()
    mz, quem = 1e9, ""
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.parent and o.parent.type == 'ARMATURE' and o.visible_get() and o.name not in excluir:
            ev = o.evaluated_get(dg)
            me = ev.to_mesh()
            M = o.matrix_world
            for v in me.vertices:
                z = (M @ v.co).z
                if z < mz:
                    mz, quem = z, o.name
            ev.to_mesh_clear()
    return (mz, quem) if com_nome else mz


def relatorio_poses(rig, order, name, keys):
    for t, p, _ in keys:
        L = build_lpose(p)
        Lc.apply_lpose(rig, L, order)
        mz, quem = corpo_min_z(True)
        log("   %-22s t=%.2f | mais baixo %.3f (%s) | joelhos %.2f / %.2f | perna %.0f%%" % (
            name, t, mz, quem, joelho_z(rig, "Left"), joelho_z(rig, "Right"), L.max_reach * 100))


def joelho_z(rig, side):
    return rig.arm.pose.bones[side + "LowerLeg"].head.z


# ------------------------------------------------------------------ poses-chave

def poses_chave(rig, ref):
    FL, FR = rig.feet["Left"]["ankle"].copy(), rig.feet["Right"]["ankle"].copy()
    fwd = V(0, -1, 0)
    IDLE = dict(hloc=V(0, 0, 0), hx=0.0, hy=0.0, hz=0.0, sx=0.0, sy=0.0, sz=0.0, cx=0.0, ux=0.0, uz=0.0,
                nx=0.0, ny=0.0, nz=0.0, dx=0.0, fl=0.0, fr=0.0, tl=0.0, tr=0.0,
                wl=ref.wrist["Left"].copy(), wr=ref.wrist["Right"].copy(),
                pl=ref.pole["Left"].copy(), pr=ref.pole["Right"].copy(),
                al=FL.copy(), ar=FR.copy(), kl=fwd.copy(), kr=fwd.copy())
    barriga = dict(wl=V(0.06, -0.15, 1.04), wr=V(-0.03, -0.16, 0.99),
                   pl=V(1, 0.4, -0.3), pr=V(-1, 0.4, -0.3))

    def ponta(side, x, y_bola, pitch):
        """Tornozelo de um pe apoiado na ponta (a bola do pe fica no chao em y_bola)."""
        F = rig.feet[side]
        A, _ = rig.foot(side, x, y_bola + (F["ankle"].y - F["ball"].y), pitch, "ball")
        return A

    # deitado de bruÃ§os, cabeca virada para o lado (fim da morte / inicio da transicao)
    DEITADO = pose(IDLE, hloc=V(0.0, -0.20, -0.76), hx=88.0, hz=6.0, sx=-4.0, cx=-3.0, ux=-2.0,
                   nx=-12.0, ny=70.0, dx=-5.0,
                   wl=V(0.33, -0.98, 0.10), pl=V(0.3, -0.2, 1.0),
                   wr=V(-0.30, -0.30, 0.10), pr=V(-0.6, 0.0, 1.0),
                   al=V(0.16, 0.56, 0.07), ar=V(-0.14, 0.57, 0.07), fl=160.0, fr=160.0,
                   kl=V(0, 0, -1), kr=V(0, 0, -1))

    # ajoelhado no joelho direito, pe esquerdo a frente, cabeca baixa (fim da transicao / inicio do nascimento)
    hy_k = 0.40
    AJOELHADO = pose(IDLE, hloc=V(0.0, hy_k, -0.425), hx=6.0, sx=18.0, cx=8.0, ux=4.0, nx=26.0, dx=6.0,
                     wl=V(0.11, -0.02, 0.52), pl=V(1.0, 0.4, -0.2),
                     wr=V(-0.21, hy_k - 0.12, 0.40), pr=V(-1.0, 0.3, 0.0),
                     al=FL.copy(), ar=ponta("Right", FR.x, hy_k + 0.24, 65.0), fr=65.0, tr=-60.0)
    # de quatro (maos e joelhos no chao) - meio da transicao
    QUATRO = pose(IDLE, hloc=V(0.0, 0.30, -0.43), hx=72.0, sx=4.0, cx=2.0, nx=-22.0,
                  wl=V(0.22, -0.20, 0.10), wr=V(-0.22, -0.20, 0.10), pl=V(0.3, 1.0, 0.2), pr=V(-0.3, 1.0, 0.2),
                  al=V(0.15, 0.68, 0.06), ar=V(-0.14, 0.68, 0.06), fl=160.0, fr=160.0,
                  kl=V(0, -0.3, -1), kr=V(0, -0.3, -1))
    globals()["_QUATRO"] = QUATRO
    globals()["_ponta"] = ponta
    return IDLE, barriga, DEITADO, AJOELHADO


def make_morte(rig, ref):
    IDLE, B, DEITADO, AJO = poses_chave(rig, ref)
    FL, FR = IDLE["al"], IDLE["ar"]
    T = 2.6
    P1 = pose(IDLE, **B, hloc=V(0, 0.03, -0.035), sx=12.0, cx=6.0, nx=8.0)                       # mao na barriga
    P2a = pose(P1, ar=FR + V(0, 0.10, 0.07), hloc=V(-0.01, 0.06, -0.04), hy=3.0, sx=15.0)          # pe direito no ar
    P2 = pose(P1, ar=FR + V(0, 0.20, 0.0), hloc=V(-0.02, 0.09, -0.05), hy=4.0, sz=-6.0, sx=18.0)   # cambaleia para tras
    P3a = pose(P2, al=FL + V(0.04, 0.02, 0.07), hloc=V(0.01, 0.08, -0.06), hy=0.0, sx=16.0)       # pe esquerdo no ar
    P3 = pose(P2, al=FL + V(0.08, 0.04, 0.0), hloc=V(0.04, 0.07, -0.08), hy=-5.0, sz=5.0, nz=-6.0, sx=20.0)
    # joelhos cedem: os dois joelhos vao ao chao, pes rolam para a ponta
    ponta = globals()["_ponta"]
    P4 = pose(P3, hloc=V(0.0, -0.20, -0.42), hx=4.0, hy=0.0, sz=0.0, nz=0.0, sx=22.0, cx=8.0, nx=18.0,
              al=ponta("Left", FL.x + 0.04, 0.05, 60.0), ar=ponta("Right", FR.x, 0.10, 60.0),
              fl=60.0, fr=60.0, tl=-55.0, tr=-55.0,
              wl=V(0.10, -0.26, 0.62), wr=V(-0.06, -0.27, 0.58))
    # tomba para frente (as maos saem da barriga)
    P5 = pose(DEITADO, hloc=DEITADO["hloc"] + V(0, 0, 0.05), hx=80.0, ny=30.0,
              wl=V(0.28, -0.80, 0.12), wr=V(-0.26, -0.55, 0.11))
    keys = [(0.0, IDLE, ""), (0.30, P1, "io"), (0.52, P2a, "io"), (0.72, P2, "io"), (0.92, P3a, "io"),
            (1.12, P3, "io"), (1.50, P4, "in"), (1.90, P5, "in"), (2.10, DEITADO, "out"), (T, DEITADO, "lin")]
    return T, keys


def make_transicao(rig, ref):
    IDLE, B, DEITADO, AJO = poses_chave(rig, ref)
    T = 1.9
    # maos embaixo dos ombros (posicao de flexao), cabeca volta para frente
    Q1 = pose(DEITADO, ny=10.0, nx=-18.0, wl=V(0.24, -0.62, 0.10), wr=V(-0.24, -0.62, 0.10),
              pl=V(0.6, 0.6, 0.4), pr=V(-0.6, 0.6, 0.4))
    # empurra o chao e fica de quatro (maos e joelhos no chao)
    Q2 = globals()["_QUATRO"]
    # tronco sobe, maos saem do chao e o pe esquerdo vem para a frente
    Q3 = pose(AJO, hloc=V(0.0, 0.38, -0.45), hx=22.0, sx=28.0, nx=30.0,
              al=V(0.15, 0.20, 0.22), fl=10.0, kl=V(0, -1, 0.3),
              wl=V(0.20, 0.0, 0.35), wr=V(-0.20, 0.05, 0.35))
    keys = [(0.0, DEITADO, ""), (0.45, Q1, "io"), (0.95, Q2, "io"), (1.40, Q3, "io"), (T, AJO, "io")]
    return T, keys


def make_nascimento(rig, ref):
    IDLE, B, DEITADO, AJO = poses_chave(rig, ref)
    FL, FR = IDLE["al"], IDLE["ar"]
    T = 2.4
    N1 = pose(AJO, nx=20.0, sx=16.0)                                          # respira, cabeca ainda baixa
    N2 = pose(AJO, nx=-4.0, sx=10.0, cx=4.0, dx=0.0)                          # levanta a cabeca
    # passa o peso para o pe da frente e comeca a subir (mao esquerda empurra o joelho)
    N3 = pose(N2, hloc=V(0.0, 0.20, -0.25), hx=10.0, sx=14.0, nx=-2.0,
              wl=V(0.12, -0.02, 0.52), ar=V(FR.x, 0.45, 0.19), fr=40.0, tr=-35.0)
    # perna direita vem para frente e pousa ao lado da esquerda
    N4 = pose(N3, hloc=V(0.0, 0.07, -0.10), hx=3.0, sx=6.0, cx=2.0, ar=V(FR.x, 0.15, 0.20), fr=10.0, tr=0.0,
              wl=V(0.20, -0.02, 0.85))
    N5 = pose(IDLE, hloc=V(0.0, 0.0, -0.02), sx=2.0)
    keys = [(0.0, AJO, ""), (0.45, N1, "io"), (0.90, N2, "io"), (1.40, N3, "io"), (1.75, N4, "io"),
            (2.05, N5, "io"), (T, IDLE, "io")]
    return T, keys


# ------------------------------------------------------------------ construcao das actions

def ajustar_chao(rig, order, keys, idx_deitado):
    """Desloca o quadril das poses deitadas para o corpo encostar no chao (min z = 0)."""
    p = keys[idx_deitado][1]
    Lc.apply_lpose(rig, build_lpose(p), order)
    mz = corpo_min_z(excluir=("Corpo_Maos",))   # as maos ficam por conta dos punhos no chao
    log("pose deitada: ponto mais baixo do corpo z=%.3f m -> ajuste %.3f m" % (mz, -mz))
    return -mz


def build(rig, order, name, T, keys):
    arm = rig.arm
    act = bpy.data.actions.get(name)
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    frames = int(round(T * FPS))
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    menor, pior_alcance = 1e9, 0.0
    for f in range(frames + 1):
        t = f / FPS
        L = build_lpose(interp(keys, t))
        Lc.apply_lpose(rig, L, order)
        pior_alcance = max(pior_alcance, L.max_reach)
        if f % 3 == 0:
            menor = min(menor, corpo_min_z())
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
        arm["chao"] = 0.0
        arm.keyframe_insert('["chao"]', frame=f)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("%-22s %3d quadros (%.1f s) | ponto mais baixo %.3f m | extensao maxima da perna %.0f%%" % (
        name, frames, T, menor, pior_alcance * 100))
    return act


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    ref = Ref(rig, order)

    # ajuste do chao feito uma vez na pose deitada e aplicado a ela (vale para morte e transicao)
    T, keys = make_morte(rig, ref)
    idx = next(i for i, k in enumerate(keys) if k[0] == 2.10)
    fix = ajustar_chao(rig, order, keys, idx)
    _orig = poses_chave

    def poses_corrigidas(rig_, ref_):
        IDLE, B, DEITADO, AJO = _orig(rig_, ref_)
        DEITADO = pose(DEITADO, hloc=DEITADO["hloc"] + V(0, 0, fix))
        return IDLE, B, DEITADO, AJO
    globals()["poses_chave"] = poses_corrigidas

    # conferencia da pose ajoelhada
    _, _, _, AJO = poses_chave(rig, ref)
    Lc.apply_lpose(rig, build_lpose(AJO), order)
    log("ajoelhado: joelho direito z=%.3f | joelho esquerdo z=%.3f | ponto mais baixo %.3f" % (
        joelho_z(rig, "Right"), joelho_z(rig, "Left"), corpo_min_z()))

    for name, mk in (("Morte", make_morte), ("Morte_Para_Nascimento", make_transicao), ("Nascimento", make_nascimento)):
        T, keys = mk(rig, ref)
        relatorio_poses(rig, order, name, keys)
        build(rig, order, name, T, keys)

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
