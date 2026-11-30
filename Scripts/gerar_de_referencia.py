# -*- coding: utf-8 -*-
"""
Personagem base a partir do modelo "Proportional Low Poly Man" (Robin Butler / @StarTrekGuy, CC BY 4.0).

Pipeline: aplica Mirror -> 1.70 m -> esqueleto Humanoid (Unity) ajustado as juntas da malha ->
pesos automaticos -> conversao A-pose -> T-pose -> costuras dos modulos -> blend shapes ->
UV -> separacao em modulos -> previews -> .blend + FBX.

Uso:
  blender -b --factory-startup --disable-autoexec "Referencia/LowPolyMan_original.blend" --python Scripts/gerar_de_referencia.py
"""
import bpy
import bmesh
import math
import os
import sys

import numpy as np
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gerar_personagem as G   # funcoes utilitarias (render, separacao, pesos...)

ROOT = r"D:\PersonagemBase"
BLEND_PATH = os.path.join(ROOT, "Blender", "PersonagemBase.blend")
FBX_PATH = os.path.join(ROOT, "Export", "PersonagemBase.fbx")
HEIGHT = 1.70
Y_SHIFT = 0.088            # centraliza o corpo em Y (o original esta deslocado para a frente)
log = G.log

PARTS = G.PARTS
HEAD, TORSO, HIPS, ARMS_UP, ARMS_LOW, HANDS, LEGS_UP, LEGS_LOW, FEET = range(9)


# =====================================================================  malha

def prepare_mesh():
    src = bpy.data.objects['BASE_Low Poly Man']
    G.set_active(src)
    for m in list(src.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    me = src.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    zmin = min(v.co.z for v in bm.verts)
    zmax = max(v.co.z for v in bm.verts)
    k = HEIGHT / (zmax - zmin)
    for v in bm.verts:
        v.co = Vector((v.co.x * k, v.co.y * k + Y_SHIFT, (v.co.z - zmin) * k))
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    src.name = me.name = "Body"
    for p in me.polygons:
        p.use_smooth = False           # visual facetado do modelo original
    log("malha base: %d verts, %d tris" % (len(me.vertices), sum(len(p.vertices) - 2 for p in me.polygons)))
    return src


# =====================================================================  esqueleto (A-pose, juntas medidas na malha)

def bone_defs():
    d = []

    def add(n, h, t, p, deform=True, col="Corpo"):
        d.append((n, Vector(h), Vector(t), p, deform, col))

    add("Hips", (0, 0.0, 0.88), (0, 0.0, 0.98), None)
    add("Spine", (0, 0.0, 0.98), (0, 0.0, 1.10), "Hips")
    add("Chest", (0, 0.0, 1.10), (0, 0.005, 1.23), "Spine")
    add("UpperChest", (0, 0.005, 1.23), (0, 0.01, 1.385), "Chest")
    add("Neck", (0, 0.01, 1.385), (0, 0.0, 1.475), "UpperChest")
    add("Head", (0, 0.0, 1.475), (0, 0.0, 1.70), "Neck")
    for side, s in (("Left", 1), ("Right", -1)):
        m = lambda p: (p[0] * s, p[1], p[2])
        add(side + "Shoulder", m((0.03, 0.02, 1.375)), m((0.185, 0.045, 1.37)), "UpperChest")
        add(side + "UpperArm", m((0.185, 0.045, 1.37)), m((0.310, 0.061, 1.111)), side + "Shoulder")
        add(side + "LowerArm", m((0.310, 0.061, 1.111)), m((0.432, -0.084, 0.885)), side + "UpperArm")
        add(side + "Hand", m((0.432, -0.084, 0.885)), m((0.476, -0.150, 0.775)), side + "LowerArm")
        add(side + "UpperLeg", m((0.095, 0.0, 0.875)), m((0.202, 0.027, 0.477)), "Hips")
        add(side + "LowerLeg", m((0.202, 0.027, 0.477)), m((0.272, 0.056, 0.095)), side + "UpperLeg")
        add(side + "Foot", m((0.272, 0.056, 0.095)), m((0.290, -0.055, 0.030)), side + "LowerLeg")
        add(side + "Toes", m((0.290, -0.055, 0.030)), m((0.296, -0.140, 0.020)), side + "Foot")
    add("Socket_Cabeca", (0, 0.0, 1.70), (0, 0.0, 1.78), "Head", False, "Sockets")
    add("Socket_Costas", (0, 0.14, 1.28), (0, 0.14, 1.38), "UpperChest", False, "Sockets")
    add("Socket_Peito", (0, -0.13, 1.25), (0, -0.13, 1.33), "UpperChest", False, "Sockets")
    for side, sfx, s in (("Left", "L", 1), ("Right", "R", -1)):
        # ponto de empunhadura dentro da mao, apontando para a frente
        add("Socket_Mao_" + sfx, (s * 0.462, -0.115, 0.815), (s * 0.462, -0.195, 0.815), side + "Hand", False, "Sockets")
        add("Socket_Quadril_" + sfx, (s * 0.165, 0.0, 0.92), (s * 0.165, 0.0, 0.84), "Hips", False, "Sockets")
    return d


def build_armature(coll):
    arm_data = bpy.data.armatures.new("Armature")
    arm = G.link(bpy.data.objects.new("Armature", arm_data), coll)
    arm.show_in_front = True
    G.set_active(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    defs = bone_defs()
    for n, h, t, p, deform, col in defs:
        eb = arm_data.edit_bones.new(n)
        eb.head, eb.tail, eb.roll, eb.use_deform = h, t, 0.0, deform
    for n, h, t, p, deform, col in defs:
        if p:
            eb = arm_data.edit_bones[n]
            eb.parent = arm_data.edit_bones[p]
            eb.use_connect = (eb.head - eb.parent.tail).length < 1e-5
    bpy.ops.object.mode_set(mode='OBJECT')
    cols = {}
    for n, h, t, p, deform, col in defs:
        cols.setdefault(col, arm_data.collections.new(col)).assign(arm_data.bones[n])
    log("ossos:", len(defs), "| deformacao:", sum(1 for d in defs if d[4]))
    return arm


# =====================================================================  A-pose -> T-pose

def aim_bone(arm, name, target_dir):
    pb = arm.pose.bones[name]
    cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(Vector(target_dir).normalized())
    h = pb.head.copy()
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()


def to_tpose(arm, body):
    feet_rest = {n: arm.pose.bones[n].matrix.copy() for n in ("LeftFoot", "RightFoot")}
    for side, s in (("Left", 1), ("Right", -1)):
        aim_bone(arm, side + "UpperArm", (s, 0, 0))
        aim_bone(arm, side + "LowerArm", (s, 0, 0))
        aim_bone(arm, side + "Hand", (s, 0, 0))
        # pernas quase verticais (leve abertura), pes mantidos planos no chao
        aim_bone(arm, side + "UpperLeg", (s * 0.06, 0.02, -1))
        aim_bone(arm, side + "LowerLeg", (s * 0.06, 0.03, -1))
        pb = arm.pose.bones[side + "Foot"]
        rest = feet_rest[side + "Foot"]
        pb.matrix = Matrix.Translation(pb.head) @ rest.to_3x3().to_4x4()
        bpy.context.view_layer.update()
    # aplica a pose na malha e torna a pose o novo repouso
    G.set_active(body)
    mod = next(m for m in body.modifiers if m.type == 'ARMATURE')
    bpy.ops.object.modifier_apply(modifier=mod.name)
    G.set_active(arm)
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    m = body.modifiers.new("Armature", 'ARMATURE')
    m.object = arm
    # reapoia no chao e reescala para 1.70 m (pernas retas mudam levemente a altura)
    zs = [v.co.z for v in body.data.vertices]
    k = HEIGHT / (max(zs) - min(zs))
    T = Matrix.Scale(k, 4) @ Matrix.Translation((0, 0, -min(zs)))
    body.data.transform(T)
    G.set_active(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    for eb in arm.data.edit_bones:
        eb.head = T @ eb.head
        eb.tail = T @ eb.tail
    bpy.ops.object.mode_set(mode='OBJECT')
    log("T-pose aplicada | ajuste de escala %.4f" % k)


def bone(arm, n):
    b = arm.data.bones[n]
    return b.head_local.copy(), b.tail_local.copy()


# =====================================================================  modulos

def module_planes(arm):
    """Planos das costuras, calculados a partir do esqueleto em T-pose."""
    P = {}
    neck_h, neck_t = bone(arm, "Neck")
    P['neck_z'] = neck_h.z + 0.03
    P['waist_z'] = bone(arm, "Spine")[0].z + 0.02
    P['crotch_z'] = bone(arm, "LeftUpperLeg")[0].z - 0.075
    P['knee_z'] = bone(arm, "LeftLowerLeg")[0].z
    P['ankle_z'] = bone(arm, "LeftFoot")[0].z + 0.03
    ua_h, ua_t = bone(arm, "LeftUpperArm")
    P['shoulder_x'] = ua_h.x + 0.04
    P['elbow_x'] = ua_t.x
    P['wrist_x'] = bone(arm, "LeftHand")[0].x
    P['arm_z'] = ua_h.z
    log("costuras:", {k: round(v, 3) for k, v in P.items()})
    return P


def classify(c, P):
    ax = abs(c.x)
    if abs(c.z - P['arm_z']) < 0.16 and ax > P['shoulder_x']:
        if ax > P['wrist_x']:
            return HANDS
        if ax > P['elbow_x']:
            return ARMS_LOW
        return ARMS_UP
    if c.z > P['neck_z'] and ax < 0.10:
        return HEAD
    if c.z >= P['waist_z']:
        return TORSO
    if c.z >= P['crotch_z']:
        return HIPS
    if c.z >= P['knee_z']:
        return LEGS_UP
    if c.z >= P['ankle_z']:
        return LEGS_LOW
    return FEET


def cut_modules(body, P):
    me = body.data
    bm = bmesh.new()
    bm.from_mesh(me)
    az = P['arm_z']
    cuts = [(Vector((0, 0, P['neck_z'])), Vector((0, 0, 1)), lambda c: abs(c.x) < 0.10 and abs(c.z - P['neck_z']) < 0.08)]
    for key in ('shoulder_x', 'elbow_x', 'wrist_x'):
        for s in (1, -1):
            x = P[key] * s
            cuts.append((Vector((x, 0, 0)), Vector((1, 0, 0)),
                         lambda c, x=x: abs(c.x - x) < 0.07 and abs(c.z - az) < 0.16))
    for key, rng in (('waist_z', 0.08), ('crotch_z', 0.07), ('knee_z', 0.08), ('ankle_z', 0.06)):
        z = P[key]
        cuts.append((Vector((0, 0, z)), Vector((0, 0, 1)),
                     lambda c, z=z, rng=rng: abs(c.z - z) < rng and abs(c.x) < 0.32 and abs(c.z - az) > 0.16))
    for co, no, region in cuts:
        for v in bm.verts:
            if region(v.co):
                d = (v.co - co).dot(no)
                if abs(d) < 0.012:          # aproveita os aneis de arestas existentes
                    v.co -= no * d
        faces = [f for f in bm.faces if region(f.calc_center_median())]
        geom = list({v for f in faces for v in f.verts}) + list({e for f in faces for e in f.edges}) + faces
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-6, plane_co=co, plane_no=no)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = False
    attr = me.attributes.get("part") or me.attributes.new("part", 'INT', 'FACE')
    vals = [classify(p.center, P) for p in me.polygons]
    attr.data.foreach_set("value", vals)
    log("faces por modulo:", {PARTS[k][0]: vals.count(k) for k in PARTS})


# =====================================================================  blend shapes (inflar em torno dos ossos)

# fator radial por osso: (musculoso, pesado, magro)
MORPH_BONES = {
    "Hips": (0.04, 0.22, -0.10), "Spine": (0.05, 0.32, -0.12), "Chest": (0.10, 0.22, -0.10),
    "UpperChest": (0.14, 0.12, -0.08), "Neck": (0.18, 0.22, -0.08), "Head": (0.0, 0.05, 0.0),
    "Shoulder": (0.22, 0.10, -0.10), "UpperArm": (0.30, 0.20, -0.16), "LowerArm": (0.20, 0.12, -0.12),
    "Hand": (0.05, 0.05, -0.03), "UpperLeg": (0.18, 0.22, -0.14), "LowerLeg": (0.20, 0.12, -0.12),
    "Foot": (0.0, 0.02, 0.0), "Toes": (0.0, 0.0, 0.0),
}
MORPHS = ["Musculoso", "Pesado", "Magro"]


def build_shape_keys(body, arm):
    me = body.data
    groups = {g.index: g.name for g in body.vertex_groups}
    segs = {}
    for b in arm.data.bones:
        if b.use_deform:
            segs[b.name] = (b.head_local.copy(), b.tail_local.copy())
    body.shape_key_add(name="Basis", from_mix=False)
    for mi, name in enumerate(MORPHS):
        kb = body.shape_key_add(name=name, from_mix=False)
        maxd = 0.0
        for v in me.vertices:
            off = Vector()
            for g in v.groups:
                bn = groups[g.group]
                key = bn.replace("Left", "").replace("Right", "")
                f = MORPH_BONES.get(key, (0, 0, 0))[mi]
                if f == 0 or bn not in segs:
                    continue
                h, t = segs[bn]
                ab = t - h
                tt = max(0.0, min(1.0, (v.co - h).dot(ab) / ab.length_squared))
                radial = v.co - (h + ab * tt)
                if name == "Pesado" and key in ("Spine", "Hips", "Chest") and radial.y < 0:
                    radial.y *= 1.8                       # barriga projeta para a frente
                if name == "Musculoso" and key in ("UpperChest", "Chest") and radial.y < 0:
                    radial.y *= 1.5                       # peitoral
                off += radial * (f * g.weight)
            kb.data[v.index].co = v.co + off
            maxd = max(maxd, off.length)
        kb.value = 0.0
        log("blend shape %-10s deslocamento max %.1f mm" % (name, maxd * 1000))


# =====================================================================  UV

def unwrap(body):
    G.set_active(body)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.01, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')


# =====================================================================  main

def main():
    sc = bpy.context.scene
    for o in list(bpy.data.objects):
        if o.name != 'BASE_Low Poly Man':
            bpy.data.objects.remove(o)
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)
    coll = bpy.data.collections.new("PersonagemBase")
    sc.collection.children.link(coll)
    body = prepare_mesh()
    for c in list(body.users_collection):
        c.objects.unlink(body)
    coll.objects.link(body)

    pele = G.make_material("M_Pele", (0.80, 0.58, 0.46), 0.7)
    body.data.materials.clear()
    body.data.materials.append(pele)

    arm = build_armature(coll)
    G.skin(body, arm)
    to_tpose(arm, body)

    P = module_planes(arm)
    cut_modules(body, P)
    # pesos limpos apos os cortes (4 influencias, normalizados)
    G.set_active(body)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    build_shape_keys(body, arm)
    unwrap(body)
    G.export_uv_layout(body, os.path.join(ROOT, "Export", "PersonagemBase_UV.png"))

    parts = G.separate_parts(body)
    total = 0
    stats = []
    for pid in sorted(parts):
        o = parts[pid]
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        total += tris
        loops = G.boundary_loops(o)
        stats.append((o.name, len(o.data.vertices), tris, loops))
        log("%-18s verts %4d  tris %4d  bordas %s" % (o.name, len(o.data.vertices), tris, loops))
    log("TOTAL de triangulos:", total)
    log("altura: %.4f m" % max(v.co.z for o in parts.values() for v in o.data.vertices))

    # ------------------------------------------------ previews
    G.PREVIEW_DIR = os.path.join(ROOT, "Blender", "Previews")
    for f in os.listdir(G.PREVIEW_DIR):
        os.remove(os.path.join(G.PREVIEW_DIR, f))
    G.setup_render(sc)
    sc.display.shading.show_cavity = False
    for pid, o in parts.items():
        o.color = (*PARTS[pid][1], 1)
    wires = G.wire_overlay(list(parts.values()), coll)
    G.standard_views(sc, "modulos")
    for w in wires:
        bpy.data.objects.remove(w)
    sc.display.shading.color_type = 'MATERIAL'

    def iso(name, scale=2.0):
        d = Vector((-0.612, 0.612, -0.5))
        G.camera(sc, Vector((0, 0, 0.85)) - d * 8, (60, 0, 45), scale)
        G.render(sc, name)

    iso("iso_tpose.png")
    for name in MORPHS:
        for o in parts.values():
            for kb in o.data.shape_keys.key_blocks[1:]:
                kb.value = 1.0 if kb.name == name else 0.0
        iso("iso_%s.png" % name)
    for o in parts.values():
        for kb in o.data.shape_keys.key_blocks[1:]:
            kb.value = 0.0
    G.compose(["iso_tpose.png"] + ["iso_%s.png" % n for n in MORPHS], "blendshapes_iso.png")

    # pose de teste (bracos para baixo, cotovelo, joelho, cabeca)
    for side, s in (("Left", 1), ("Right", -1)):
        G.rotate_bone(arm, side + "LowerArm", 'Z', s * 40)
        G.rotate_bone(arm, side + "UpperArm", 'Y', s * 70)
    G.rotate_bone(arm, "LeftLowerLeg", 'X', 50)
    G.rotate_bone(arm, "LeftUpperLeg", 'X', -35)
    G.rotate_bone(arm, "RightUpperLeg", 'X', 15)
    G.rotate_bone(arm, "Head", 'Z', 25)
    iso("pose_iso.png", 1.7)
    G.camera(sc, (1.6, -2.9, 0.95), (85, 0, 30), lens=45)
    G.render(sc, "pose_frente.png")
    G.compose(["pose_iso.png", "pose_frente.png"], "pose_teste.png")
    G.reset_pose(arm)
    bpy.data.objects.remove(bpy.data.objects["PrevCam"])
    for o in parts.values():
        o.color = (1, 1, 1, 1)

    # ------------------------------------------------ salvar / exportar
    for o in list(bpy.context.scene.objects):
        o.select_set(False)
    arm.select_set(True)
    for o in parts.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', global_scale=1.0,
        axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        use_mesh_modifiers=False, mesh_smooth_type='OFF', use_tspace=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=False, armature_nodetype='NULL',
        bake_anim=False, use_custom_props=False, path_mode='AUTO', embed_textures=False)
    log("FBX exportado: %s (%.1f KB)" % (FBX_PATH, os.path.getsize(FBX_PATH) / 1024))
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, compress=True)
    log("blend salvo:", BLEND_PATH)
    with open(os.path.join(ROOT, "Export", "estatisticas.txt"), "w", encoding="utf-8") as fh:
        fh.write("Modulo;Vertices;Triangulos;Bordas\n")
        for s_ in stats:
            fh.write("%s;%d;%d;%s\n" % s_)
        fh.write("TOTAL;;%d;\n" % total)


main()
