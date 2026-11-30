# -*- coding: utf-8 -*-
"""
Gera o personagem base (masculino, low poly, 1.70 m) no Blender, pronto para Unity.

Uso (linha de comando):
  blender -b --factory-startup --python gerar_personagem.py -- [--stage mesh|full]

Saidas:
  D:/PersonagemBase/Blender/PersonagemBase.blend
  D:/PersonagemBase/Export/PersonagemBase.fbx
  D:/PersonagemBase/Blender/Previews/*.png
"""
import bpy
import bmesh
import math
import os
import sys
import time

import numpy as np
import openvdb
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib
import sdf_corpo as S
importlib.reload(S)

ROOT = r"D:\PersonagemBase"
BLEND_PATH = os.path.join(ROOT, "Blender", "PersonagemBase.blend")
FBX_PATH = os.path.join(ROOT, "Export", "PersonagemBase.fbx")
PREVIEW_DIR = os.path.join(ROOT, "Blender", "Previews")

VOXEL = 0.003
TARGET_TRIS = 4400          # corpo (sem olhos)
FACE_TRIS_HALF = int(sys.argv[sys.argv.index("--face") + 1]) if "--face" in sys.argv else 220
SCALE_K = 1.0               # definido em build_base_mesh
HEIGHT = 1.70

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
STAGE = ARGS[ARGS.index("--stage") + 1] if "--stage" in ARGS else "full"

T0 = time.time()


def log(*a):
    print("[%6.1fs]" % (time.time() - T0), *a, flush=True)


# =====================================================================  cena

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    sc.frame_start = sc.frame_end = 1
    return sc


def link(obj, coll=None):
    (coll or bpy.context.scene.collection).objects.link(obj)
    return obj


def set_active(obj):
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        if o is not None:
            o.select_set(False)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)


# =====================================================================  malha base

def build_base_mesh(coll):
    ops = S.body_ops()
    lo = np.array([-0.905, -0.225, -0.012])
    hi = np.array([0.905, 0.165, 1.715])
    shape = np.ceil((hi - lo) / VOXEL).astype(int) + 1
    if shape[0] % 2 == 0:
        shape[0] += 1
    lo[0] = -(shape[0] - 1) / 2 * VOXEL            # grade simetrica em X
    log("grade", shape, "voxels =", int(np.prod(shape)))
    field = S.eval_grid(ops, lo, VOXEL, tuple(shape))
    band = VOXEL * 4
    np.clip(field, -band, band, out=field)
    log("campo pronto, min", float(field.min()))

    grid = openvdb.FloatGrid(band)
    grid.copyFromArray(field)
    del field
    pts, quads = grid.convertToQuads(isovalue=0.0)
    pts = lo + pts.astype(np.float64) * VOXEL
    log("isosuperficie:", len(pts), "verts", len(quads), "quads")

    me = bpy.data.meshes.new("Body_hi")
    me.from_pydata(pts.tolist(), [], quads.tolist())
    me.update()
    obj = link(bpy.data.objects.new("Body_hi", me), coll)

    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # mantem apenas a metade +X (lado esquerdo); a outra metade sera espelhada
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7,
                           plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True)
    bm.to_mesh(me)
    bm.free()

    # ---- decimacao da metade (rosto e maos protegidos para manter detalhe)
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    def in_face(co):
        return co.z > 1.475 and co.y < -0.01 and abs(co.x) < 0.07

    def decimate(src_obj, ratio, lock_face):
        """lock_face=True: rosto travado; False: somente o rosto e decimado."""
        vg = src_obj.vertex_groups.get("Detalhe") or src_obj.vertex_groups.new(name="Detalhe")
        vg.add([v.index for v in src_obj.data.vertices if in_face(v.co)], 1.0, 'REPLACE')
        mod = src_obj.modifiers.new("Dec", 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.vertex_group = "Detalhe"
        mod.invert_vertex_group = lock_face
        mod.vertex_group_factor = 1.0
        dg = bpy.context.evaluated_depsgraph_get()
        out = bpy.data.meshes.new_from_object(src_obj.evaluated_get(dg))
        old_me = src_obj.data
        bpy.data.objects.remove(src_obj)
        bpy.data.meshes.remove(old_me)
        bm_ = bmesh.new()
        bm_.from_mesh(out)
        dl_ = bm_.verts.layers.deform.active
        if dl_ is not None:
            bm_.verts.layers.deform.remove(dl_)
        bm_.to_mesh(out)
        bm_.free()
        o = link(bpy.data.objects.new("Body_tmp", out), coll)
        return o

    def tri_count(m, face_only=False):
        return sum(len(p.vertices) - 2 for p in m.polygons if (not face_only or in_face(p.center)))

    half_target = TARGET_TRIS * 0.5
    face_hi = tri_count(me, True)
    # passo 1: corpo decimado com rosto travado
    o1 = decimate(obj, (half_target - FACE_TRIS_HALF + face_hi) / tris, lock_face=True)
    # passo 2: somente o rosto e decimado ate o orcamento dele
    n1 = tri_count(o1.data)
    o2 = decimate(o1, half_target / n1, lock_face=False)
    low = o2.data
    bpy.data.objects.remove(o2)
    low.name = "Body"

    # ---- espelha (simetria exata)
    bm = bmesh.new()
    bm.from_mesh(low)
    dl = bm.verts.layers.deform.active
    if dl is not None:
        bm.verts.layers.deform.remove(dl)      # remove o grupo temporario "Detalhe"
    bdry = [v for v in bm.verts if v.is_boundary]
    for v in bdry:
        v.co.x = 0.0
    for v in bm.verts:
        if v.co.x < 0:
            v.co.x = 0.0
    # triangulos -> quads (topologia mais facil de editar), feito na metade para manter simetria
    bmesh.ops.join_triangles(bm, faces=bm.faces[:], cmp_seam=False, cmp_sharp=False, cmp_uvs=False,
                             cmp_vcols=False, cmp_materials=False,
                             angle_face_threshold=math.radians(40), angle_shape_threshold=math.radians(40))
    ret = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])
    dup_verts = [e for e in ret['geom'] if isinstance(e, bmesh.types.BMVert)]
    dup_faces = [e for e in ret['geom'] if isinstance(e, bmesh.types.BMFace)]
    for v in dup_verts:
        v.co.x = -v.co.x
    bmesh.ops.reverse_faces(bm, faces=dup_faces)
    center = [v for v in bm.verts if abs(v.co.x) < 1e-7]
    bmesh.ops.remove_doubles(bm, verts=center, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # altura exata de 1.70 m (o mesmo fator e aplicado aos ossos e olhos)
    global SCALE_K
    k = HEIGHT / max(v.co.z for v in bm.verts)
    SCALE_K = k
    log("fator de escala para 1.70 m: %.4f" % k)
    for v in bm.verts:
        v.co *= k
    bm.to_mesh(low)
    nm =sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()
    body = link(bpy.data.objects.new("Body", low), coll)
    nface = sum(1 for p in low.polygons if p.center.z > 1.475 and p.center.y < -0.01)
    log("faces no rosto:", nface)
    log("decimado:", len(low.vertices), "verts", sum(len(p.vertices) - 2 for p in low.polygons),
        "tris | arestas nao-manifold:", nm)
    return body


def symmetrize(bm, tol=2e-4):
    """Forca simetria exata em X (decimacao simetrica deixa pares quase identicos)."""
    for v in bm.verts:
        if abs(v.co.x) < tol:
            v.co.x = 0.0
    kd = KDTree(len(bm.verts))
    for v in bm.verts:
        kd.insert(v.co, v.index)
    kd.balance()
    verts = list(bm.verts)
    unmatched = 0
    for v in verts:
        if v.co.x > 0:
            co, idx, dist = kd.find((-v.co.x, v.co.y, v.co.z))
            if dist < tol * 5:
                o = verts[idx]
                x = (v.co.x - o.co.x) * 0.5
                y = (v.co.y + o.co.y) * 0.5
                z = (v.co.z + o.co.z) * 0.5
                v.co = (x, y, z)
                o.co = (-x, y, z)
            else:
                unmatched += 1
    return unmatched


# =====================================================================  previews

def setup_render(sc, res=900):
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.film_transparent = False
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'OBJECT'
    sh.show_cavity = True
    sh.cavity_type = 'WORLD'
    sh.show_object_outline = False
    sc.render.image_settings.file_format = 'PNG'
    world = bpy.data.worlds.new("W")
    sc.world = world
    world.color = (0.18, 0.18, 0.2)


def camera(sc, loc, rot, ortho=None, lens=50):
    cam = bpy.data.cameras.get("PrevCam") or bpy.data.cameras.new("PrevCam")
    obj = bpy.data.objects.get("PrevCam")
    if obj is None:
        obj = bpy.data.objects.new("PrevCam", cam)
        sc.collection.objects.link(obj)
    cam.type = 'ORTHO' if ortho else 'PERSP'
    if ortho:
        cam.ortho_scale = ortho
    cam.lens = lens
    cam.clip_end = 100
    obj.location = loc
    obj.rotation_euler = [math.radians(a) for a in rot]
    sc.camera = obj
    return obj


def render(sc, name):
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    sc.render.filepath = os.path.join(PREVIEW_DIR, name)
    bpy.ops.render.render(write_still=True)
    log("render", name)


def wire_overlay(objs, coll):
    """Copias com modificador Wireframe para visualizar a topologia nos renders."""
    out = []
    for o in objs:
        w = o.copy()
        w.data = o.data
        w.name = o.name + "_wire"
        w.modifiers.clear()
        if o.parent and o.parent.type == 'ARMATURE':
            am = w.modifiers.new("Arm", 'ARMATURE')
            am.object = o.parent
        m = w.modifiers.new("W", 'WIREFRAME')
        m.thickness = 0.0009
        m.use_replace = True
        m.use_even_offset = False
        w.color = (0.05, 0.05, 0.05, 1)
        coll.objects.link(w)
        out.append(w)
    return out


def standard_views(sc, prefix, center_z=0.86, ortho=1.95):
    camera(sc, (0, -6, center_z), (90, 0, 0), ortho)
    render(sc, prefix + "_frente.png")
    camera(sc, (6, 0, center_z), (90, 0, 90), ortho)
    render(sc, prefix + "_lado.png")
    camera(sc, (0, 6, center_z), (90, 0, 180), ortho)
    render(sc, prefix + "_costas.png")


# =====================================================================  main

def main_mesh_stage():
    sc = reset_scene()
    coll = bpy.data.collections.new("PersonagemBase")
    sc.collection.children.link(coll)
    body = build_base_mesh(coll)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    um = symmetrize(bm)
    log("vertices sem par simetrico:", um)
    bm.to_mesh(body.data)
    bm.free()
    for p in body.data.polygons:
        p.use_smooth = True
    body.color = (0.85, 0.68, 0.58, 1)
    setup_render(sc)
    wires = wire_overlay([body], coll)
    standard_views(sc, "teste")
    # close-ups
    camera(sc, (0, -3, 1.59), (90, 0, 0), 0.30)
    render(sc, "teste_cabeca.png")
    camera(sc, (0.72, -0.02, 3), (0, 0, 0), 0.30)
    render(sc, "teste_mao.png")
    camera(sc, (0.6, -2.2, 0.15), (85, 0, 15), 0.5)
    sc.camera.data.type = 'ORTHO'
    render(sc, "teste_pes.png")


# =====================================================================  modulos (partes do corpo)

# id -> (nome do objeto, cor de debug)
PARTS = {
    0: ("Corpo_Cabeca", (0.95, 0.75, 0.60)),
    1: ("Corpo_Torso", (0.45, 0.65, 0.95)),
    2: ("Corpo_Quadril", (0.95, 0.55, 0.35)),
    3: ("Corpo_Bracos", (0.55, 0.85, 0.55)),
    4: ("Corpo_Antebracos", (0.85, 0.85, 0.45)),
    5: ("Corpo_Maos", (0.85, 0.50, 0.80)),
    6: ("Corpo_Coxas", (0.40, 0.80, 0.80)),
    7: ("Corpo_Pernas", (0.70, 0.55, 0.95)),
    8: ("Corpo_Pes", (0.95, 0.40, 0.45)),
}
HEAD, TORSO, HIPS, ARMS_UP, ARMS_LOW, HANDS, LEGS_UP, LEGS_LOW, FEET = range(9)

NECK_CO = Vector((0, 0, 1.468))
NECK_NO = Vector((0, -0.15, 1)).normalized()
SHOULDER_CUT = 0.205
ELBOW_CUT = 0.445
WRIST_CUT = 0.668
WAIST_CUT = 0.985
CROTCH_CUT = 0.770
KNEE_CUT = 0.470
ANKLE_CUT = 0.120


def seam_cuts():
    cuts = [("pescoco", NECK_CO, NECK_NO, lambda c: abs(c.x) < 0.11 and 1.40 < c.z < 1.54)]
    for s in (1, -1):
        cuts.append(("ombro", Vector((s * SHOULDER_CUT, 0, 0)), Vector((1, 0, 0)),
                     lambda c, s=s: 0.15 < s * c.x < 0.26 and c.z > 1.30))
        cuts.append(("cotovelo", Vector((s * ELBOW_CUT, 0, 0)), Vector((1, 0, 0)),
                     lambda c, s=s: 0.40 < s * c.x < 0.49 and c.z > 1.30))
        cuts.append(("punho", Vector((s * WRIST_CUT, 0, 0)), Vector((1, 0, 0)),
                     lambda c, s=s: 0.64 < s * c.x < 0.69 and c.z > 1.30))
    for name, z, zr in (("cintura", WAIST_CUT, (0.90, 1.10)), ("virilha", CROTCH_CUT, (0.70, 0.84)),
                        ("joelho", KNEE_CUT, (0.40, 0.55)), ("tornozelo", ANKLE_CUT, (0.06, 0.20))):
        cuts.append((name, Vector((0, 0, z)), Vector((0, 0, 1)),
                     lambda c, zr=zr: abs(c.x) < 0.26 and zr[0] < c.z < zr[1]))
    return cuts


def classify(c):
    ax = abs(c.x)
    if c.z > 1.25 and ax > WRIST_CUT:
        return HANDS
    if c.z > 1.25 and ax > ELBOW_CUT:
        return ARMS_LOW
    if c.z > 1.28 and ax > SHOULDER_CUT:
        return ARMS_UP
    if c.z > 1.40 and ax < 0.11 and (c - NECK_CO).dot(NECK_NO) > 0:
        return HEAD
    if c.z > 1.50 and ax < 0.13:
        return HEAD
    if c.z >= WAIST_CUT:
        return TORSO
    if c.z >= CROTCH_CUT:
        return HIPS
    if c.z >= KNEE_CUT:
        return LEGS_UP
    if c.z >= ANKLE_CUT:
        return LEGS_LOW
    return FEET


def scale_seams():
    """As alturas das costuras foram definidas no espaco do SDF; aplica o fator da altura final."""
    global NECK_CO, SHOULDER_CUT, ELBOW_CUT, WRIST_CUT, WAIST_CUT, CROTCH_CUT, KNEE_CUT, ANKLE_CUT
    k = SCALE_K
    NECK_CO = NECK_CO * k
    SHOULDER_CUT, ELBOW_CUT, WRIST_CUT = SHOULDER_CUT * k, ELBOW_CUT * k, WRIST_CUT * k
    WAIST_CUT, CROTCH_CUT, KNEE_CUT, ANKLE_CUT = WAIST_CUT * k, CROTCH_CUT * k, KNEE_CUT * k, ANKLE_CUT * k


def cut_and_classify(body):
    scale_seams()
    me = body.data
    bm = bmesh.new()
    bm.from_mesh(me)
    for name, co, no, region in seam_cuts():
        # aproxima vertices quase sobre o plano (evita triangulos finissimos)
        for v in bm.verts:
            if region(v.co):
                d = (v.co - co).dot(no)
                if abs(d) < 0.004:
                    v.co -= no * d
        faces = [f for f in bm.faces if region(f.calc_center_median())]
        edges = list({e for f in faces for e in f.edges})
        verts = list({v for f in faces for v in f.verts})
        bmesh.ops.bisect_plane(bm, geom=verts + edges + faces, dist=1e-6, plane_co=co, plane_no=no)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons, quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(me)
    bm.free()
    attr = me.attributes.new("part", 'INT', 'FACE')
    vals = [classify(p.center) for p in me.polygons]
    attr.data.foreach_set("value", vals)
    counts = {PARTS[k][0]: sum(1 for v in vals if v == k) for k in PARTS}
    log("faces por modulo:", counts)
    return vals


# =====================================================================  esqueleto

def bone_defs(eye_y):
    """(nome, head, tail, parent, deform, colecao). Nomes = nomes Humanoid da Unity."""
    d = []

    def add(n, h, t, p, deform=True, col="Corpo"):
        # posicoes definidas no espaco do SDF -> mesma escala aplicada a malha (altura 1.70 m)
        d.append((n, Vector(h) * SCALE_K, Vector(t) * SCALE_K, p, deform, col))

    add("Hips", (0, 0.012, 0.93), (0, 0.010, 1.02), None)
    add("Spine", (0, 0.010, 1.02), (0, 0.008, 1.13), "Hips")
    add("Chest", (0, 0.008, 1.13), (0, 0.010, 1.26), "Spine")
    add("UpperChest", (0, 0.010, 1.26), (0, 0.014, 1.395), "Chest")
    add("Neck", (0, 0.014, 1.395), (0, 0.006, 1.53), "UpperChest")
    add("Head", (0, 0.006, 1.53), (0, 0.006, 1.717), "Neck")
    for side, s in (("Left", 1), ("Right", -1)):
        m = lambda p: (p[0] * s, p[1], p[2])
        ex, ey, ez = (c / SCALE_K for c in eye_y)     # posicao final -> espaco do SDF (escala aplicada depois)
        add(side + "Eye", m((ex, ey, ez)), m((ex, ey - 0.03, ez)), "Head", True, "Olhos")
        add(side + "Shoulder", m((0.020, -0.004, 1.392)), m((S.SHOULDER_X, 0.012, S.ARM_Z)), "UpperChest")
        add(side + "UpperArm", m((S.SHOULDER_X, 0.012, S.ARM_Z)), m((S.ELBOW_X, 0.015, S.ARM_Z)), side + "Shoulder")
        add(side + "LowerArm", m((S.ELBOW_X, 0.015, S.ARM_Z)), m((S.WRIST_X, 0.007, S.ARM_Z + 0.002)), side + "UpperArm")
        add(side + "Hand", m((S.WRIST_X, 0.007, S.ARM_Z + 0.002)), m((0.770, -0.004, 1.404)), side + "LowerArm")
        for fname, (base, tip, _r) in S.FINGERS.items():
            J = S.finger_joints(m(base), m(tip))
            add(side + fname + "Proximal", J[0], J[1], side + "Hand", True, "Dedos")
            add(side + fname + "Intermediate", J[1], J[2], side + fname + "Proximal", True, "Dedos")
            add(side + fname + "Distal", J[2], J[3], side + fname + "Intermediate", True, "Dedos")
        TJ = [m(p) for p in S.THUMB]
        add(side + "ThumbProximal", TJ[0], TJ[1], side + "Hand", True, "Dedos")
        add(side + "ThumbIntermediate", TJ[1], TJ[2], side + "ThumbProximal", True, "Dedos")
        add(side + "ThumbDistal", TJ[2], TJ[3], side + "ThumbIntermediate", True, "Dedos")
        add(side + "UpperLeg", m((S.HIP_X, 0.006, S.HIP_Z)), m(S.KNEE), "Hips")
        add(side + "LowerLeg", m(S.KNEE), m(S.ANKLE), side + "UpperLeg")
        add(side + "Foot", m(S.ANKLE), m((0.106, -0.112, 0.022)), side + "LowerLeg")
        add(side + "Toes", m((0.106, -0.112, 0.022)), m((0.108, -0.185, 0.022)), side + "Foot")
    # sockets (ossos sem deformacao) para equipar itens e acessorios
    add("Socket_Cabeca", (0, 0.006, 1.717), (0, 0.006, 1.80), "Head", False, "Sockets")
    add("Socket_Costas", (0, 0.125, 1.30), (0, 0.125, 1.40), "UpperChest", False, "Sockets")
    add("Socket_Peito", (0, -0.115, 1.28), (0, -0.115, 1.36), "UpperChest", False, "Sockets")
    for side, sfx, s in (("Left", "L", 1), ("Right", "R", -1)):
        add("Socket_Mao_" + sfx, (s * 0.735, -0.004, 1.383), (s * 0.735, -0.084, 1.383), side + "Hand", False, "Sockets")
        add("Socket_Quadril_" + sfx, (s * 0.165, 0.005, 0.93), (s * 0.165, 0.005, 0.85), "Hips", False, "Sockets")
    return d


def build_armature(coll, eye_y):
    arm_data = bpy.data.armatures.new("Armature")
    arm = link(bpy.data.objects.new("Armature", arm_data), coll)
    arm.show_in_front = True
    arm_data.display_type = 'OCTAHEDRAL'
    set_active(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    defs = bone_defs(eye_y)
    for n, h, t, p, deform, col in defs:
        eb = arm_data.edit_bones.new(n)
        eb.head, eb.tail = h, t
        eb.roll = 0.0
        eb.use_deform = deform
    for n, h, t, p, deform, col in defs:
        if p:
            eb = arm_data.edit_bones[n]
            eb.parent = arm_data.edit_bones[p]
            eb.use_connect = (eb.head - eb.parent.tail).length < 1e-5
    bpy.ops.object.mode_set(mode='OBJECT')
    cols = {}
    for n, h, t, p, deform, col in defs:
        if col not in cols:
            cols[col] = arm_data.collections.new(col)
        cols[col].assign(arm_data.bones[n])
    log("ossos:", len(defs), "| deformacao:", sum(1 for d in defs if d[4]))
    return arm


def skin(body, arm):
    # olhos e sockets fora do calculo automatico de pesos
    for b in arm.data.bones:
        if b.name.endswith("Eye"):
            b.use_deform = False
    set_active(arm)
    body.select_set(True)
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    for b in arm.data.bones:
        if b.name.endswith("Eye"):
            b.use_deform = True
    set_active(body)
    bpy.ops.object.vertex_group_clean(group_select_mode='ALL', limit=0.02)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)

    # vertices sem peso -> osso mais proximo (seguranca)
    me = body.data
    deform = [b for b in arm.data.bones if b.use_deform and not b.name.endswith("Eye")]
    fixed = 0
    for v in me.vertices:
        if sum(g.weight for g in v.groups) < 1e-4:
            best, bd = None, 1e9
            for b in deform:
                h, t = b.head_local, b.tail_local
                ab = t - h
                tt = max(0.0, min(1.0, (v.co - h).dot(ab) / ab.length_squared))
                dd = (v.co - (h + ab * tt)).length
                if dd < bd:
                    best, bd = b.name, dd
            vg = body.vertex_groups.get(best) or body.vertex_groups.new(name=best)
            vg.add([v.index], 1.0, 'REPLACE')
            fixed += 1
    log("pesos automaticos ok | vertices corrigidos:", fixed)


# =====================================================================  olhos

def build_eyes(coll, mats, body):
    # localiza a superficie da orbita (na malha low poly final) para posicionar o globo ocular
    from mathutils.bvhtree import BVHTree
    me_b = body.data
    tree = BVHTree.FromPolygons([v.co for v in me_b.vertices], [p.vertices[:] for p in me_b.polygons])
    ex, _, ez = (c * SCALE_K for c in S.head_pt((S.EYE[0], 0.0, S.EYE[1])))
    hit = tree.ray_cast(Vector((ex, -0.3, ez)), Vector((0, 1, 0)))
    surf_y = hit[0].y
    r = 0.0125 * S.HEAD_SCALE * SCALE_K
    cy = surf_y - 0.0085 + r
    me = bpy.data.meshes.new("Corpo_Olhos")
    bm = bmesh.new()
    for s in (1, -1):
        ret = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=r)
        vs = ret['verts']
        bmesh.ops.rotate(bm, verts=vs, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'X'))
        bmesh.ops.translate(bm, verts=vs, vec=(s * ex, cy, ez))
    for f in bm.faces:
        c = f.calc_center_median()
        cx = ex if c.x > 0 else -ex
        dirn = (c - Vector((cx, cy, ez))).normalized()
        f.material_index = 1 if dirn.y < -0.85 else 0
        f.smooth = True
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mats["M_Olho"])
    me.materials.append(mats["M_Iris"])
    eyes = link(bpy.data.objects.new("Corpo_Olhos", me), coll)
    # UV simples (projecao frontal) para o olho
    uv = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        cx = ex if co.x > 0 else -ex
        uv.data[loop.index].uv = (0.5 + (co.x - cx) / (2 * r) * 0.5, 0.5 + (co.z - ez) / (2 * r) * 0.5)
    log("olhos: superficie da orbita y=%.4f, centro y=%.4f, %d tris" % (surf_y, cy, sum(len(p.vertices) - 2 for p in me.polygons)))
    return eyes, (ex, cy, ez)


def skin_eyes(eyes, arm):
    eyes.parent = arm
    mod = eyes.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm
    gl = eyes.vertex_groups.new(name="LeftEye")
    gr = eyes.vertex_groups.new(name="RightEye")
    gl.add([v.index for v in eyes.data.vertices if v.co.x > 0], 1.0, 'REPLACE')
    gr.add([v.index for v in eyes.data.vertices if v.co.x < 0], 1.0, 'REPLACE')


# =====================================================================  blend shapes

MORPHS = [
    ("Musculoso", {'muscle': 1.0}),
    ("Pesado", {'fat': 1.0}),
    ("Magro", {'thin': 1.0}),
]


def project(ops, P, N, iters=5):
    P = P.copy()
    for _ in range(iters):
        d = S.eval_points(ops, P)
        P -= N * d[:, None]
    return P


def build_shape_keys(body):
    me = body.data
    n = len(me.vertices)
    P0 = np.empty(n * 3)
    me.vertices.foreach_get("co", P0)
    P0 = P0.reshape(-1, 3)
    N = np.empty(n * 3)
    me.vertex_normals.foreach_get("vector", N)
    N = N.reshape(-1, 3)
    base = project(S.body_ops(), P0, N)
    body.shape_key_add(name="Basis", from_mix=False)
    for name, V in MORPHS:
        var = project(S.body_ops(V), P0, N)
        delta = var - base
        delta[np.abs(delta) < 1e-5] = 0.0
        kb = body.shape_key_add(name=name, from_mix=False)
        kb.data.foreach_set("co", (P0 + delta).ravel())
        kb.slider_max = 1.0
        kb.value = 0.0          # no Blender 5.x novas shape keys nascem com valor 1.0
        log("blend shape %-10s deslocamento max %.1f mm" % (name, 1000 * float(np.linalg.norm(delta, axis=1).max())))
    me.shape_keys.use_relative = True


# =====================================================================  UV

def mark_uv_seams(body):
    me = body.data
    bm = bmesh.new()
    bm.from_mesh(me)
    lay = bm.faces.layers.int.get("part")
    bm.faces.ensure_lookup_table()
    info = {}
    for f in bm.faces:
        c = f.calc_center_median()
        info[f.index] = (f[lay], c)

    def side_key(p, c):
        if p in (TORSO, HIPS):
            return 'F' if c.y < 0.012 else 'B'
        if p == HANDS:
            return 'T' if c.z >= 1.401 else 'D'
        if p == FEET:
            return 'I' if abs(c.x) < 0.104 else 'O'
        return ''

    def tube_angle(p, c):
        if p in (ARMS_UP, ARMS_LOW):
            return math.atan2(c.y - 0.012, c.z - S.ARM_Z)       # costura embaixo do braco
        if p in (LEGS_UP, LEGS_LOW):
            return math.atan2(c.y - 0.005, abs(c.x) - 0.098)     # costura no lado interno da perna
        return None

    n = 0
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        f1, f2 = e.link_faces
        p1, c1 = info[f1.index]
        p2, c2 = info[f2.index]
        seam = False
        if p1 != p2:
            seam = True                                            # borda do modulo
        elif (c1.x > 0) != (c2.x > 0) and p1 not in (HEAD, TORSO, HIPS):
            seam = True                                            # esquerda/direita separados
        elif side_key(p1, c1) != side_key(p2, c2):
            seam = True
        else:
            a1, a2 = tube_angle(p1, c1), tube_angle(p2, c2)
            if a1 is not None and a1 * a2 < 0 and abs(a1) > math.pi / 2 and abs(a2) > math.pi / 2:
                seam = True
            if p1 == HEAD and c1.y > 0.02 and c2.y > 0.02 and (c1.x > 0) != (c2.x > 0):
                seam = True                                        # costura na nuca
        e.seam = seam
        n += seam
    bm.to_mesh(me)
    bm.free()
    log("arestas de costura UV:", n)


def unwrap(body):
    set_active(body)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=0.002)
    bpy.ops.uv.average_islands_scale()
    # mais resolucao de textura para rosto e maos
    me = body.data
    bm = bmesh.from_edit_mesh(me)
    lay = bm.faces.layers.int.get("part")
    uvl = bm.loops.layers.uv.active
    for part, k in ((HEAD, 1.8), (HANDS, 1.3)):
        loops = [l for f in bm.faces if f[lay] == part for l in f.loops]
        if not loops:
            continue
        cu = sum(l[uvl].uv.x for l in loops) / len(loops)
        cv = sum(l[uvl].uv.y for l in loops) / len(loops)
        for l in loops:
            l[uvl].uv.x = cu + (l[uvl].uv.x - cu) * k
            l[uvl].uv.y = cv + (l[uvl].uv.y - cv) * k
    bmesh.update_edit_mesh(me)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin=0.004)
    bpy.ops.object.mode_set(mode='OBJECT')


def export_uv_layout(body, path, size=2048):
    """Desenha o layout UV (linhas brancas sobre fundo transparente) para servir de guia de textura."""
    me = body.data
    uv = me.uv_layers.active.data
    img = np.zeros((size, size, 4), np.float32)
    for p in me.polygons:
        idx = list(p.loop_indices)
        for a, b in zip(idx, idx[1:] + idx[:1]):
            u0, v0 = uv[a].uv
            u1, v1 = uv[b].uv
            n = int(max(abs(u1 - u0), abs(v1 - v0)) * size * 2) + 2
            t = np.linspace(0, 1, n)
            xs = np.clip(((u0 + (u1 - u0) * t) * (size - 1)).astype(int), 0, size - 1)
            ys = np.clip(((v0 + (v1 - v0) * t) * (size - 1)).astype(int), 0, size - 1)
            img[ys, xs] = (1, 1, 1, 1)
    im = bpy.data.images.new("uv_layout", size, size, alpha=True)
    im.pixels.foreach_set(img.ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)
    log("layout UV exportado:", path)


# =====================================================================  materiais

def make_material(name, color, rough=0.6):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    m.diffuse_color = (*color, 1)
    if m.node_tree:
        bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*color, 1)
            bsdf.inputs["Roughness"].default_value = rough
    return m


# =====================================================================  separacao

def separate_parts(body):
    set_active(body)
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)
    bpy.ops.object.mode_set(mode='EDIT')
    for pid in list(PARTS)[1:]:
        bpy.ops.mesh.select_all(action='DESELECT')
        bm = bmesh.from_edit_mesh(body.data)
        lay = bm.faces.layers.int.get("part")
        n = 0
        for f in bm.faces:
            if f[lay] == pid:
                f.select_set(True)
                n += 1
        bmesh.update_edit_mesh(body.data)
        if n:
            bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    parts = {}
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and (o == body or o.name.startswith("Body.")):
            a = o.data.attributes.get("part")
            pid = a.data[0].value
            o.name = PARTS[pid][0]
            o.data.name = PARTS[pid][0]
            o.data.attributes.remove(a)
            parts[pid] = o
    return parts


def boundary_loops(obj):
    me = obj.data
    edge_faces = {}
    for p in me.polygons:
        for ek in p.edge_keys:
            edge_faces[ek] = edge_faces.get(ek, 0) + 1
    bedges = [ek for ek, c in edge_faces.items() if c == 1]
    parent = {}

    def find(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for a, b in bedges:
        parent[find(a)] = find(b)
    roots = {}
    for a, b in bedges:
        roots.setdefault(find(a), 0)
        roots[find(a)] += 1
    return sorted(roots.values())


# =====================================================================  pose de teste

def rotate_bone(arm, name, axis, deg):
    pb = arm.pose.bones[name]
    h = pb.head.copy()
    R = Matrix.Rotation(math.radians(deg), 4, axis)
    pb.matrix = Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()


def test_pose(arm):
    for side, s in (("Left", 1), ("Right", -1)):
        for f in ("Index", "Middle", "Ring", "Little"):
            for seg, a in (("Distal", 40), ("Intermediate", 45), ("Proximal", 35)):
                rotate_bone(arm, side + f + seg, 'Y', s * a)
        rotate_bone(arm, side + "ThumbDistal", 'Y', s * 20)
        rotate_bone(arm, side + "LowerArm", 'Z', s * 45)
        rotate_bone(arm, side + "UpperArm", 'Y', s * 72)
    rotate_bone(arm, "LeftLowerLeg", 'X', 50)
    rotate_bone(arm, "LeftUpperLeg", 'X', -35)
    rotate_bone(arm, "RightUpperLeg", 'X', 15)
    rotate_bone(arm, "Head", 'Z', 25)
    rotate_bone(arm, "Spine", 'Z', -10)


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()


def compose(names, out):
    imgs = [bpy.data.images.load(os.path.join(PREVIEW_DIR, n)) for n in names]
    w, h = imgs[0].size
    arrs = [np.array(i.pixels[:], np.float32).reshape(h, w, 4) for i in imgs]
    big = np.concatenate(arrs, axis=1)
    im = bpy.data.images.new("comp", w * len(arrs), h)
    im.pixels.foreach_set(big.ravel())
    im.filepath_raw = os.path.join(PREVIEW_DIR, out)
    im.file_format = 'PNG'
    im.save()
    for i in imgs:
        bpy.data.images.remove(i)
    bpy.data.images.remove(im)
    for n in names:
        os.remove(os.path.join(PREVIEW_DIR, n))


# =====================================================================  pipeline completo

def main_full():
    sc = reset_scene()
    coll = bpy.data.collections.new("PersonagemBase")
    sc.collection.children.link(coll)

    mats = {
        "M_Pele": make_material("M_Pele", (0.80, 0.58, 0.46), 0.65),
        "M_Olho": make_material("M_Olho", (0.92, 0.92, 0.90), 0.2),
        "M_Iris": make_material("M_Iris", (0.16, 0.10, 0.06), 0.2),
    }

    body = build_base_mesh(coll)
    cut_and_classify(body)
    for p in body.data.polygons:
        p.use_smooth = True
    body.data.materials.append(mats["M_Pele"])

    eyes, eye_y = build_eyes(coll, mats, body)
    arm = build_armature(coll, eye_y)
    skin(body, arm)
    skin_eyes(eyes, arm)
    build_shape_keys(body)

    mark_uv_seams(body)
    unwrap(body)
    os.makedirs(os.path.join(ROOT, "Export"), exist_ok=True)
    export_uv_layout(body, os.path.join(ROOT, "Export", "PersonagemBase_UV.png"))

    # normais do corpo inteiro (antes de separar) -> aplicadas em cada modulo como normais
    # personalizadas, assim as costuras entre modulos nao aparecem no sombreamento
    me = body.data
    kd = KDTree(len(me.vertices))
    full_normals = []
    for v in me.vertices:
        kd.insert(v.co, v.index)
        full_normals.append(v.normal.copy())
    kd.balance()

    parts = separate_parts(body)
    for pid, o in parts.items():
        nrm = [full_normals[kd.find(v.co)[1]] for v in o.data.vertices]
        o.data.normals_split_custom_set_from_vertices(nrm)
    parts[9] = eyes
    total = 0
    stats = []
    for pid in sorted(parts):
        o = parts[pid]
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        total += tris
        loops = boundary_loops(o)
        stats.append((o.name, len(o.data.vertices), tris, loops))
        log("%-18s verts %5d  tris %5d  bordas %s" % (o.name, len(o.data.vertices), tris, loops))
    log("TOTAL de triangulos:", total)
    dims = [max(v.co.z for o in parts.values() for v in o.data.vertices)]
    log("altura (topo da cabeca): %.4f m" % dims[0])

    # ------------------------------------------------ previews
    setup_render(sc)
    for pid, o in parts.items():
        col = PARTS[pid][1] if pid in PARTS else (1, 1, 1)
        o.color = (*col, 1)
    wires = wire_overlay([o for pid, o in parts.items() if pid != 9], coll)
    standard_views(sc, "modulos")
    for w in wires:
        bpy.data.objects.remove(w)

    sc.display.shading.color_type = 'MATERIAL'

    def iso(name, scale=2.0):
        d = Vector((-0.612, 0.612, -0.5))
        camera(sc, Vector((0, 0, 0.85)) - d * 8, (60, 0, 45), scale)
        render(sc, name)

    iso("iso_tpose.png")
    test_pose(arm)
    iso("iso_pose.png", 1.6)
    compose(["iso_tpose.png", "iso_pose.png"], "isometrico.png")
    camera(sc, (1.6, -2.9, 0.95), (85, 0, 30), lens=45)
    render(sc, "pose_a.png")
    camera(sc, (-2.4, -2.2, 1.05), (84, 0, -47), lens=45)
    render(sc, "pose_b.png")
    hand = arm.matrix_world @ arm.pose.bones["LeftHand"].tail
    cam = camera(sc, hand + Vector((0.25, -0.30, 0.10)), (0, 0, 0), lens=50)
    cam.rotation_euler = (hand - cam.location).to_track_quat('-Z', 'Y').to_euler()
    render(sc, "pose_mao.png")
    compose(["pose_a.png", "pose_b.png", "pose_mao.png"], "pose_teste.png")
    reset_pose(arm)
    camera(sc, (0.18, -0.55, 1.62), (88, 0, 18), lens=60)
    render(sc, "cabeca.png")

    bpy.data.objects.remove(bpy.data.objects["PrevCam"])
    for o in parts.values():
        o.color = (1, 1, 1, 1)
    sc.display.shading.color_type = 'MATERIAL'

    # ------------------------------------------------ salvar e exportar
    os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
    os.makedirs(os.path.dirname(FBX_PATH), exist_ok=True)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    arm.select_set(True)
    for o in parts.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,   # Unity: frente = +Z, sem rotacao de -90
        use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL',
        bake_anim=False, use_custom_props=False, path_mode='AUTO', embed_textures=False)
    log("FBX exportado:", FBX_PATH, "%.1f KB" % (os.path.getsize(FBX_PATH) / 1024))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True)
    log("blend salvo:", BLEND_PATH)

    with open(os.path.join(ROOT, "Export", "estatisticas.txt"), "w", encoding="utf-8") as fh:
        fh.write("Modulo;Vertices;Triangulos;Bordas\n")
        for s_ in stats:
            fh.write("%s;%d;%d;%s\n" % s_)
        fh.write("TOTAL;;%d;\n" % total)


if __name__ == "__main__":
    if STAGE == "mesh":
        main_mesh_stage()
    else:
        main_full()
