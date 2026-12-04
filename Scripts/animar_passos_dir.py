# -*- coding: utf-8 -*-
"""
Passos em 8 direcoes (andando mirando: o corpo olha para a mira e as pernas andam para qualquer lado) e passos de
girar no lugar (o corpo vira e os pes acompanham). Movimentos contidos e realistas: passos curtos, joelhos um pouco
dobrados, nada de quique exagerado.

  Passo_Parado                     - pernas paradas (centro do blend 2D)
  Passo_F, _FD, _D, _TD, _T, _TE, _E, _FE  - frente, frente-direita, direita, tras-direita, tras, tras-esquerda,
                                     esquerda, frente-esquerda (0.65 m/s, a velocidade andando mirando na Unity)
  Girar_Esquerda, Girar_Direita    - passos no lugar enquanto o corpo gira (~100 graus/s)

Saidas: UnityProject/Assets/PersonagemBase/Animacoes/PersonagemBase_Passos.fbx e GIFs/Passos_8_Direcoes.gif,
GIFs/Girar_No_Lugar.gif (o arquivo .blend nao e alterado).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_passos_dir.py
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_locomocao as Lc
import animar_idles as I
import gerar_gifs as G

ROOT = r"D:\PersonagemBase"
FBX = os.path.join(ROOT, "Export", "PersonagemBase_Passos.fbx")   # copiar para Assets/PersonagemBase/Animacoes ao aprovar
FPS = Lc.FPS

VEL = 0.65                     # m/s (velocidadeDuranteAcao no ControleJogador)
GIRO = 100.0                   # graus/s no giro no lugar

# passo mirando: curto, joelhos um pouco dobrados, pouco sobe-e-desce
BASE = dict(Lc.WALK)
BASE.update(sf=0.62, S=0.50, strike=-8.0, off=22.0, off_start=0.46, hip_base=-0.06, hip_amp=0.008,
            lat=0.012, c1=(0.0, -0.03, 0.07), c2=(0.0, -0.05, 0.045))

# agachado (blender ... --python Scripts/animar_passos_dir.py -- agachado): mesmas 8 direcoes, joelhos dobrados
AGACHADO = "agachado" in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
if AGACHADO:
    VEL = 0.72
    BASE.update(S=0.42, sf=0.63, strike=-5.0, off=13.0, off_start=0.49, hip_base=-0.225, hip_amp=0.008, lat=0.018,
                c1=(0.0, 0.015, 0.063), c2=(0.0, -0.025, 0.05))
    FBX = os.path.join(ROOT, "Export", "PersonagemBase_Agachado_Passos.fbx")
# andando normal com arma (1.4 m/s): -- andar
ANDAR = "andar" in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
if ANDAR:
    VEL = 1.4
    BASE.update(S=0.62, sf=0.60, strike=-11.0, off=28.0, off_start=0.44, hip_base=-0.085, hip_amp=0.014, lat=0.016,
                c1=(0.0, -0.04, 0.09), c2=(0.0, -0.07, 0.055))
    FBX = os.path.join(ROOT, "Export", "PersonagemBase_Passos_Andar.fbx")
PREFIXO = "Agachado_Passo_" if AGACHADO else ("Passo_Andar_" if ANDAR else "Passo_")

DIRECOES = [("F", 0), ("FD", 45), ("D", 90), ("TD", 135), ("T", 180), ("TE", 225), ("E", 270), ("FE", 315)]


def params(theta):
    """Para o lado o passo fica mais curto e mais rapido (mesma velocidade, sem cruzar as pernas)."""
    lado = abs(math.sin(math.radians(theta)))
    P = dict(BASE)
    k = 1.0 - 0.38 * lado
    P["S"] = BASE["S"] * k
    P["T"] = P["S"] / (P["sf"] * VEL)
    P["v"] = VEL
    return P


def direcao(theta):
    """Direcao do movimento no espaco do Blender (frente do personagem = -Y, direita = -X)."""
    r = math.radians(theta)
    return Vector((-math.sin(r), -math.cos(r), 0.0))


def pose_dir(rig, theta, t):
    P = params(theta)
    m = direcao(theta)
    c = math.cos(math.radians(theta))
    lado = abs(math.sin(math.radians(theta)))
    L = Lc.LPose()
    I.base_pose(L)
    # tronco firme (mirando): leve inclinacao para frente, sem balanco de bracos
    L.add("Spine", 'X', 3)
    L.add("Chest", 'X', 2)
    ph = 2 * math.pi * t / P["T"]
    # quadril: sobe/desce pouco e vai para o lado da perna apoiada (agachado: mais baixo e um pouco para tras)
    L.loc("Hips", (P["lat"] * math.sin(ph), .06 if AGACHADO else 0.0, P["hip_base"] + P["hip_amp"] * math.cos(2 * ph)))
    if AGACHADO:
        L.add("Hips", 'X', 8)
    for side, s in Lc.SIDES:
        ankle, R, Rt = Lc.cycle_leg(rig, side, t, P)
        yc = rig.feet[side]["ankle"].y + P["dy"]
        dy = ankle.y - yc
        x0 = rig.walk_x[side] * (1.0 + 0.25 * lado)            # para o lado: pes um pouco mais abertos
        lift = max(0.0, ankle.z - rig.feet[side]["ankle"].z)
        novo = Vector((x0 - dy * m.x, yc - dy * m.y, ankle.z))
        # no balanco o pe faz um arco para fora (nao bate na outra perna)
        novo.x += s * 0.9 * lado * lift
        pitch = Lc.pitch_of(R) * c
        pitcht = Lc.pitch_of(Rt) * c
        Rn = Matrix.Rotation(math.radians(pitch), 3, 'X')
        Rtn = Matrix.Rotation(math.radians(pitcht), 3, 'X')
        L.leg(side, novo, Rn, Rtn)
    L.chao = VEL * t
    return L


T_GIRO = 0.72


def pose_giro(rig, sentido, t):
    """Girar no lugar: cada pe apoiado gira ao contrario do corpo (fica parado no mundo) e o outro da um passo."""
    a = GIRO * T_GIRO * 0.5 / 2.0                      # graus que cada pe percorre apoiado
    L = Lc.LPose()
    I.base_pose(L)
    L.add("Spine", 'X', 2)
    ph = 2 * math.pi * t / T_GIRO
    L.loc("Hips", (0.008 * math.sin(ph), 0.0, -0.05 + 0.006 * math.cos(2 * ph)))
    for side, s in Lc.SIDES:
        p = (t / T_GIRO + (0.0 if side == "Left" else 0.5)) % 1.0
        if p < 0.5:
            ang = a - 2 * a * (p / 0.5)
            z = 0.0
        else:
            u = (p - 0.5) / 0.5
            ang = -a + 2 * a * Lc.smooth(u)
            z = 0.055 * math.sin(math.pi * u)
        ang *= sentido
        Rz = Matrix.Rotation(math.radians(ang), 3, 'Z')
        base = Vector((rig.walk_x[side] * 1.25, rig.feet[side]["ankle"].y, rig.feet[side]["ankle"].z))
        ankle = Rz @ base + Vector((0, 0, z))
        joelho = Matrix.Rotation(math.radians(ang * 0.6), 3, 'Z') @ Vector((0, -1, 0))    # joelho acompanha o pe
        L.leg(side, ankle, Rz, Rz, pole=joelho)
    L.chao = 0.0
    return L


def renderizar(sc, arm, acoes, nome, mover, girar_cam=0.0):
    """Renderiza as actions em sequencia; o personagem anda no mundo (para ver se o pe escorrega)."""
    quadros = []
    os.makedirs(G.TMP, exist_ok=True)
    n = 0
    for act_nome, reps, theta, giro in acoes:
        act = bpy.data.actions[act_nome]
        arm.animation_data.action = act
        f0, f1 = int(act.frame_start), int(act.frame_end)
        pos0 = arm.location.copy()
        yaw0 = arm.rotation_euler.z
        tempo = 0.0
        for r in range(reps):
            for f in range(f0, f1, G.STEP):
                sc.frame_set(f)
                tt = tempo + (f - f0) / FPS
                if mover and theta is not None:
                    arm.location = pos0 + direcao(theta) * VEL * tt
                arm.rotation_euler.z = yaw0 + math.radians(giro * tt)
                p = os.path.join(G.TMP, "%s_%05d.png" % (nome, n))
                n += 1
                sc.render.filepath = p
                bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(p)
                px = np.array(im.pixels[:], np.float32).reshape(G.SIZE, G.SIZE, -1)[::-1, :, :3]
                quadros.append(np.clip(px * 255 + 0.5, 0, 255).astype(np.uint8))
                bpy.data.images.remove(im)
            tempo += (f1 - f0) / FPS
        arm.location = Vector((0, 0, 0))
        arm.rotation_euler.z = 0.0
    return quadros


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    novas = []
    novas.append(Lc.build_action(rig, PREFIXO + "Parado", 1.0, lambda t: parado(rig), order, True))
    for nome, theta in DIRECOES:
        P = params(theta)
        novas.append(Lc.build_action(rig, PREFIXO + nome, P["T"], (lambda th: (lambda t: pose_dir(rig, th, t)))(theta), order, True))
    if not AGACHADO and not ANDAR:
        novas.append(Lc.build_action(rig, "Girar_Esquerda", T_GIRO, lambda t: pose_giro(rig, 1.0, t), order, True))
        novas.append(Lc.build_action(rig, "Girar_Direita", T_GIRO, lambda t: pose_giro(rig, -1.0, t), order, True))

    # ---- FBX so com o esqueleto e as novas actions
    guardar = {a.name for a in novas}
    for a in list(bpy.data.actions):
        if a.name not in guardar:
            a.use_fake_user = False
    for o in bpy.context.scene.objects:
        o.select_set(False)
    arm.select_set(True)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    outras = [a for a in bpy.data.actions if a.name not in guardar]
    for a in outras:
        bpy.data.actions.remove(a)
    bpy.ops.export_scene.fbx(
        filepath=FBX, use_selection=True, object_types={'ARMATURE'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL', use_custom_props=False,
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=1.0)
    Lc.log("FBX:", FBX)

    # ---- GIFs (camera mais alta e afastada, chao em grade)
    sc = G.setup_scene()
    cam = sc.camera
    cam.location = Vector((3.2, -4.2, 3.2))
    cam.rotation_euler = (Vector((0, 0, 0.7)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    grade = bpy.data.materials.new("Grade")
    grade.diffuse_color = (0.42, 0.44, 0.47, 1)
    for i in range(-10, 11):
        for eixo in (0, 1):
            bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0, 0, 0.001))
            o = bpy.context.active_object
            o.scale = (0.02, 20, 1) if eixo == 0 else (20, 0.02, 1)
            o.location = (i * 0.5, 0, 0.001) if eixo == 0 else (0, i * 0.5, 0.001)
            o.data.materials.append(grade)
    seq = [(PREFIXO + n, 2, th, 0.0) for n, th in DIRECOES]
    q = renderizar(sc, arm, seq, "passos", True)
    G.write_gif(os.path.join(ROOT, "GIFs", ("Agachado_" if AGACHADO else "Andando_" if ANDAR else "") + "Passos_8_Direcoes.gif"), q, FPS / G.STEP)
    if AGACHADO or ANDAR:
        Lc.log("GIF agachado pronto")
        return
    q = renderizar(sc, arm, [("Passo_Parado", 1, None, 0.0), ("Girar_Esquerda", 3, None, GIRO),
                             ("Passo_Parado", 1, None, 0.0), ("Girar_Direita", 3, None, -GIRO)], "giro", False)
    G.write_gif(os.path.join(ROOT, "GIFs", "Girar_No_Lugar.gif"), q, FPS / G.STEP)
    Lc.log("GIFs prontos")


def parado(rig):
    L = Lc.LPose()
    I.base_pose(L)
    L.add("Spine", 'X', 3)
    L.add("Chest", 'X', 2)
    L.loc("Hips", (0.0, .06 if AGACHADO else 0.0, BASE["hip_base"]))
    if AGACHADO:
        L.add("Hips", 'X', 8)
    for side, s in Lc.SIDES:
        ankle, R = rig.foot(side, rig.walk_x[side] * 1.1, rig.feet[side]["ankle"].y, 0.0, "ankle")
        L.leg(side, ankle, R, R)
    return L


if __name__ == "__main__":
    main()
