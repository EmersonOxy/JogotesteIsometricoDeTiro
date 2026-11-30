# -*- coding: utf-8 -*-
"""
Encurta os bracos do PersonagemBase (malha + shape keys + ossos), a partir da costura do ombro.

Uso:
  Comparar (nao salva nada):
    blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/ajustar_bracos.py -- --comparar 1.0 0.9 0.82
  Aplicar (salva o .blend; faz backup antes):
    blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/ajustar_bracos.py -- --aplicar 0.9
"""
import bpy
import math
import os
import shutil
import sys

import numpy as np
from mathutils import Vector

ROOT = r"D:\PersonagemBase"
PREV = os.path.join(ROOT, "Blender", "Previews")
ARM_Z_BAND = 0.25


def log(*a):
    print("[bracos]", *a, flush=True)


def costura_ombro():
    bra = bpy.data.objects["Corpo_Bracos"]
    return min(abs(v.co.x) for v in bra.data.vertices)


def arm_z():
    return bpy.data.objects["Armature"].data.bones["LeftUpperArm"].head_local.z


def guardar_original():
    orig = {"meshes": {}, "bones": {}}
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.data.shape_keys:
            orig["meshes"][o.name] = [np.array([v.co[:] for v in kb.data]) for kb in o.data.shape_keys.key_blocks]
        elif o.type == 'MESH':
            orig["meshes"][o.name] = [np.array([v.co[:] for v in o.data.vertices])]
    arm = bpy.data.objects["Armature"]
    for b in arm.data.bones:
        orig["bones"][b.name] = (b.head_local.copy(), b.tail_local.copy())
    return orig


AY = 0.04          # eixo do braco em Y (T-pose)
RAMPA = 0.08       # distancia (m) a partir do ombro em que a espessura muda aos poucos


def transformar(P, x0, az, k, t=1.0):
    """k = fator de comprimento; t = fator de espessura (1 = igual)."""
    P = P.copy()
    ax = np.abs(P[:, 0])
    m = (ax > x0) & (np.abs(P[:, 2] - az) < ARM_Z_BAND)
    if t != 1.0:
        f = np.clip((ax[m] - x0) / RAMPA, 0, 1)
        s = 1.0 + (t - 1.0) * f
        P[m, 1] = AY + (P[m, 1] - AY) * s
        P[m, 2] = az + (P[m, 2] - az) * s
    P[m, 0] = np.sign(P[m, 0]) * (x0 + (ax[m] - x0) * k)
    return P


def aplicar_fator(orig, k, x0, az, t=1.0):
    for name, layers in orig["meshes"].items():
        o = bpy.data.objects[name]
        if o.data.shape_keys:
            for kb, P in zip(o.data.shape_keys.key_blocks, layers):
                kb.data.foreach_set("co", transformar(P, x0, az, k, t).ravel())
            o.data.vertices.foreach_set("co", transformar(layers[0], x0, az, k, t).ravel())
        else:
            o.data.vertices.foreach_set("co", transformar(layers[0], x0, az, k, t).ravel())
        o.data.update()
    arm = bpy.data.objects["Armature"]
    bpy.context.view_layer.objects.active = arm
    for o in bpy.context.scene.objects:
        o.select_set(o == arm)
    bpy.ops.object.mode_set(mode='EDIT')
    for eb in arm.data.edit_bones:
        h, t_ = orig["bones"][eb.name]
        hh = transformar(np.array([h[:]]), x0, az, k, 1.0)[0]
        tt = transformar(np.array([t_[:]]), x0, az, k, 1.0)[0]
        eb.head, eb.tail = Vector(hh), Vector(tt)
    bpy.ops.object.mode_set(mode='OBJECT')


def preparar_render():
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x, sc.render.resolution_y = 420, 620
    sc.render.resolution_percentage = 100
    try:
        sc.render.image_settings.media_type = 'IMAGE'
    except Exception:
        pass
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGB'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'MATERIAL'
    sh.show_object_outline = True
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.30, 0.33, 0.38)
    cam = bpy.data.objects.new("CmpCam", bpy.data.cameras.new("CmpCam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 1.95
    cam.location = (0, -6, 0.88)
    cam.rotation_euler = (math.radians(90), 0, 0)
    return sc


def comparar(fatores):
    orig = guardar_original()
    x0, az = costura_ombro(), arm_z()
    log("costura do ombro x=%.3f | altura do braco %.3f" % (x0, az))
    sc = preparar_render()
    arm = bpy.data.objects["Armature"]
    arm.animation_data.action = bpy.data.actions["Idle_Padrao"]
    sc.frame_set(0)
    cols = []
    for item in fatores:
        k, t = (float(v) for v in (item.split(":") + ["1"])[:2])
        aplicar_fator(orig, k, x0, az, t)
        sc.frame_set(1)
        sc.frame_set(0)
        mao = (arm.matrix_world @ arm.pose.bones["LeftHand"].tail)
        log("comprimento %.2f espessura %.2f: ponta da mao a %.2f m do chao" % (k, t, mao.z))
        p = os.path.join(PREV, "_cmp_%d_%d.png" % (int(k * 100), int(t * 100)))
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p)
        w, h = im.size
        cols.append(np.array(im.pixels[:], np.float32).reshape(h, w, -1))
        bpy.data.images.remove(im)
        os.remove(p)
    sep = np.ones((cols[0].shape[0], 6, 4), np.float32)
    parts = []
    for i, c in enumerate(cols):
        parts.append(c)
        if i < len(cols) - 1:
            parts.append(sep)
    big = np.concatenate(parts, axis=1)
    out = bpy.data.images.new("cmp", big.shape[1], big.shape[0])
    out.pixels.foreach_set(big.ravel())
    out.filepath_raw = os.path.join(PREV, "comparacao_bracos.png")
    out.file_format = 'PNG'
    out.save()
    log("comparacao salva:", out.filepath_raw)


def aplicar(k, t=1.0):
    src = bpy.data.filepath
    bak = src.replace(".blend", "_antes_bracos.blend")
    shutil.copy2(src, bak)
    log("backup:", bak)
    orig = guardar_original()
    aplicar_fator(orig, k, costura_ombro(), arm_z(), t)
    bpy.ops.wm.save_as_mainfile(filepath=src, compress=True)
    log("bracos ajustados (comprimento %.2f, espessura %.2f) e .blend salvo" % (k, t))


args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if "--comparar" in args:
    comparar(args[args.index("--comparar") + 1:])
elif "--aplicar" in args:
    k, t = (float(v) for v in (args[args.index("--aplicar") + 1].split(":") + ["1"])[:2])
    aplicar(k, t)
