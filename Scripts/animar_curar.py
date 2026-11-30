# -*- coding: utf-8 -*-
"""
Animacao do personagem se curando:
  Curar  - ergue o antebraco esquerdo na frente do peito, olha para ele e enrola uma atadura com a mao direita
           (3 voltas, do punho ate perto do cotovelo), alisa a atadura e volta ao normal  [3,2 s]
Bracos com IK anatomico (cotovelo como dobradica), para caber nos limites do Humanoid da Unity.
Na previa (GIF) aparecem um rolo de atadura na mao direita e a atadura crescendo no antebraco esquerdo
(objetos so da previa: na Unity serao props controlados por script).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/animar_curar.py
"""
import bpy
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import animar_idles as I
import animar_locomocao as Lc
from animar_pistola import Pistola, pes_parado, CENTRO_MAO

ROOT = r"D:\PersonagemBase"
FBX_OUT = os.path.join(ROOT, "Export", "PersonagemBase_Curar.fbx")
FPS = 30
V = lambda x, y, z: Vector((x, y, z))

T_CURAR = 3.2
T_SOBE, T_ENROLA_FIM, T_ALISA_FIM = 0.40, 2.40, 2.72     # depois: volta ao normal ate T_CURAR
VOLTAS = 3
S_INICIO, S_FIM = 0.80, 0.32          # posicao ao longo do antebraco (0 = cotovelo, 1 = punho)
RAIO = 0.075                           # distancia da palma direita ao eixo do antebraco

# antebraco esquerdo na frente do peito (coordenadas do peito em repouso; seguem o tronco)
PUNHO_E = V(-0.03, -0.29, 1.20)
POLO_E = V(1.0, -0.2, -0.35)
DEDOS_E = V(-0.95, -0.30, 0.05)
PALMA_E = V(0.0, 0.25, -1.0)
POLO_D = V(-0.8, -0.2, -0.6)


def log(*a):
    print("[curar]", *a, flush=True)


def suave(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def peso_pose(t):
    """0 = pose normal (idle), 1 = pose de enfaixar."""
    if t < T_SOBE:
        return suave(t / T_SOBE)
    if t < T_ALISA_FIM:
        return 1.0
    return 1.0 - suave((t - T_ALISA_FIM) / (T_CURAR - T_ALISA_FIM))


def progresso(t):
    """0..1 das voltas (a atadura cresce)."""
    return suave((t - T_SOBE) / (T_ENROLA_FIM - T_SOBE)) if t > T_SOBE else 0.0


class Curar:
    def __init__(self, arm, rig, order):
        self.arm, self.rig, self.order = arm, rig, order
        self.pis = Pistola(arm, rig, order)
        # bracos na pose normal (para misturar no comeco e no fim)
        L = Lc.LPose()
        I.base_pose(L)
        pes_parado(rig, L, 0.0, 0.0)
        Lc.apply_lpose(rig, L, order)
        pb = arm.pose.bones
        self.idle = {}
        for s in ("Left", "Right"):
            hr3 = arm.data.bones[s + "Hand"].matrix_local.to_3x3()
            M = pb[s + "Hand"].matrix.to_3x3().normalized()
            self.idle[s] = dict(punho=pb[s + "Hand"].head.copy(), R3=M @ hr3.transposed(),
                                polo=(pb[s + "LowerArm"].head - pb[s + "UpperArm"].head).normalized())

    def tronco(self, L, w, t):
        r = 0.5 * math.sin(2 * math.pi * t / 1.6)
        L.loc("Hips", V(0, 0.005 * w, -0.012 * w))
        L.add("Spine", 'X', 5 * w + r * w)
        L.add("Chest", 'X', 3 * w)
        L.add("Spine", 'Z', 4 * w)
        L.add("Neck", 'X', 15 * w)                   # olha para o antebraco
        L.add("Head", 'X', 9 * w + 2 * math.sin(2 * math.pi * t / 0.65) * w)
        L.add("Neck", 'Z', 6 * w)
        L.add("Head", 'Y', -5 * w)                   # inclina um pouco a cabeca
        L.add("LeftShoulder", 'Z', -6 * w)
        L.add("RightShoulder", 'Z', 5 * w)

    def pose(self, t, w=1.0):
        pis, arm = self.pis, self.arm
        L = Lc.LPose()
        I.base_pose(L)
        for b in ("RightUpperArm", "RightLowerArm", "RightHand", "LeftUpperArm", "LeftLowerArm", "LeftHand"):
            L.ops.pop(b, None)
        self.tronco(L, 1.0, t)
        pes_parado(self.rig, L, 0.0, 0.0)
        L.dobradica = True
        Dp = pis.delta_peito(L)
        D3 = Dp.to_3x3().normalized()
        # ---- braco esquerdo: antebraco na frente do peito, mexendo um pouquinho enquanto enrola
        k = progresso(t)
        mex = math.sin(2 * math.pi * VOLTAS * k) * 0.006
        R3e = pis.rot_mao("Left", D3 @ DEDOS_E, D3 @ PALMA_E)
        punho_e = Dp @ (PUNHO_E + V(0, 0, mex))
        L.arm("Left", punho_e, D3 @ POLO_E, R3e)
        Lc.apply_lpose(self.rig, L, self.order)
        pb = arm.pose.bones
        E, Wl = pb["LeftLowerArm"].head.copy(), pb["LeftHand"].head.copy()
        # ---- mao direita: da voltas em volta do antebraco (do punho para o cotovelo)
        a = (Wl - E)
        comp = a.length
        a.normalize()
        n1 = (V(0, 0, 1) - a * a.z).normalized()
        n2 = a.cross(n1)
        if t <= T_ENROLA_FIM:
            th = -2 * math.pi * VOLTAS * k
            s = S_INICIO + (S_FIM - S_INICIO) * k
            raio = RAIO
        else:                                          # alisa: escorrega por cima, do cotovelo para o punho
            u = suave((t - T_ENROLA_FIM) / (T_ALISA_FIM - T_ENROLA_FIM))
            th = 0.0
            s = S_FIM + (0.70 - S_FIM) * u
            raio = RAIO - 0.012 * math.sin(math.pi * u)
        rad = n1 * math.cos(th) + n2 * math.sin(th)
        centro = E + a * (s * comp) + rad * raio
        # palma virada para o antebraco vindo da frente (gira pouco: cabe nos limites do punho da Unity)
        palma = (n2 * 0.8 - rad * 0.6).normalized()
        # dedos: meio caminho entre "ao longo do antebraco esquerdo" e a direcao natural do braco direito
        ombro_d = Dp @ arm.data.bones["RightUpperArm"].head_local
        natural = (centro - ombro_d).normalized()
        dedos = (-a * 0.45 + natural * 0.55)
        dedos = (dedos - palma * dedos.dot(palma)).normalized()
        R3d = pis.rot_mao("Right", dedos, palma)
        punho_d = pis.punho_pela_palma("Right", centro, R3d)
        L.arm("Right", punho_d, pis.pole_alinhado("Right", punho_d, R3d, D3 @ POLO_D, Dp), R3d)
        return L


def pose_idle(rig):
    L = Lc.LPose()
    I.base_pose(L)
    pes_parado(rig, L, 0.0, 0.0)
    return L


def ler_basis(arm):
    return {pb.name: (pb.matrix_basis.to_quaternion(), pb.matrix_basis.to_translation()) for pb in arm.pose.bones}


def construir_curar(c, rig, order):
    """Keys quadro a quadro. Na subida e na volta mistura (osso a osso) a pose normal com a de enfaixar,
    assim o punho nao faz caminhos estranhos (cabe nos limites do Humanoid)."""
    arm = rig.arm
    act = bpy.data.actions.get("Curar")
    if act:
        bpy.data.actions.remove(act)
    arm.animation_data_create()
    act = bpy.data.actions.new("Curar")
    act.use_fake_user = True
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    Lc.apply_lpose(rig, pose_idle(rig), order)
    idle = ler_basis(arm)
    frames = int(round(T_CURAR * FPS))
    # pose de enfaixar no inicio e no fim (para a mistura): congelada no primeiro/ultimo quadro com peso 1
    c.pis.ultimo_giro = {}
    for f in range(frames + 1):
        t = f / FPS
        w = peso_pose(t)
        tt = min(max(t, T_SOBE), T_ALISA_FIM)          # na mistura usa a pose de enfaixar do inicio/fim
        L = c.pose(tt)
        L.dobradica = True
        Lc.apply_lpose(rig, L, order)
        if w < 0.999:
            cura = ler_basis(arm)
            for pb in arm.pose.bones:
                qi, li = idle[pb.name]
                qc, lc = cura[pb.name]
                if qi.dot(qc) < 0:
                    qc = -qc
                q = qi.slerp(qc, w)
                pb.matrix_basis = Matrix.Translation(li.lerp(lc, w)) @ q.to_matrix().to_4x4()
            bpy.context.view_layer.update()
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "Hips":
                pb.keyframe_insert("location", frame=f, group=pb.name)
        arm["chao"] = 0.0
        arm.keyframe_insert('["chao"]', frame=f)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    log("Curar: %d quadros (%.2f s)" % (frames, T_CURAR))


def main():
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    bpy.context.scene.render.fps = FPS
    rig = Lc.Rig(arm)
    order = I.bone_order(arm)
    c = Curar(arm, rig, order)
    c.pis.ultimo_giro = {}

    construir_curar(c, rig, order)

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


# ------------------------------------------------------------------ previa (GIF) com a atadura

def previa():
    import gerar_gifs as GG
    arm = bpy.data.objects["Armature"]
    mat = bpy.data.materials.new("Atadura_Previa")
    mat.diffuse_color = (0.93, 0.91, 0.86, 1)
    # rolo na mao direita
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.022, depth=0.045)
    rolo = bpy.context.active_object
    rolo.data.materials.append(mat)
    hr3 = arm.data.bones["RightHand"].matrix_local.to_3x3()
    palma = (hr3.transposed() @ V(0, 0, -1)).normalized()
    eixo = V(0, 1, 0).cross(palma).normalized()
    rolo.parent = arm
    rolo.parent_type = 'BONE'
    rolo.parent_bone = "RightHand"
    bl = arm.data.bones["RightHand"].length
    rolo.matrix_parent_inverse = Matrix.Translation((0, -bl, 0))
    rolo.matrix_basis = Matrix.Translation(CENTRO_MAO + palma * 0.022) @ V(0, 0, 1).rotation_difference(eixo).to_matrix().to_4x4()
    # atadura no antebraco esquerdo (cilindro ao longo do osso, cresce do punho para o cotovelo)
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.040, depth=1.0)
    manga = bpy.context.active_object
    manga.data.materials.append(mat)
    for v in manga.data.vertices:               # eixo Z -> Y, de y = 0 a 1
        v.co = V(v.co.x, v.co.z + 0.5, v.co.y)
    manga.parent = arm
    manga.parent_type = 'BONE'
    manga.parent_bone = "LeftLowerArm"
    ll = arm.data.bones["LeftLowerArm"].length
    manga.matrix_parent_inverse = Matrix.Translation((0, -ll, 0))

    def atualizar(sc, *_):
        t = sc.frame_current / FPS
        k = progresso(t)
        rolo.hide_render = not (0.30 < t < 2.75)
        s0 = 0.86
        s1 = S_INICIO + (S_FIM - S_INICIO) * k if t < T_ENROLA_FIM else S_FIM
        manga.hide_render = k < 0.02
        manga.matrix_basis = Matrix.Translation((0, s1 * ll, 0)) @ Matrix.Diagonal((1, max(0.001, (s0 - s1) * ll), 1, 1))
    bpy.app.handlers.frame_change_post.append(atualizar)

    sc = GG.setup_scene()
    stripes = GG.make_stripes()
    cam = sc.camera
    for nome, pos, alvo in (("Curar", None, None), ("Curar_Perto", (-0.9, -1.5, 1.6), (0.0, -0.2, 1.15))):
        if pos:
            cam.location = Vector(pos)
            cam.rotation_euler = (Vector(alvo) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        fr = GG.render_sequence(sc, arm, nome, [("Curar", 1)], stripes, 0, 1)
        fr = [fr[0]] * 8 + fr + [fr[-1]] * 8
        GG.write_gif(os.path.join(ROOT, "GIFs", nome + ".gif"), fr, 30)
    bpy.app.handlers.frame_change_post.remove(atualizar)
    log("GIFs prontos")


if __name__ == "__main__":
    if "--previa" in sys.argv:
        previa()
    else:
        main()
