# -*- coding: utf-8 -*-
"""
Renderiza no Blender as mesmas fotos que o setup da Unity tira do rifle (mesma camera, mesmos quadros),
para comparar lado a lado com Blender/Previews/unity_rifle_*.png. Salva Blender/Previews/blender_rifle_*.png.
Tambem imprime onde fica o punho do rifle e a mao esquerda (convertidos para coordenadas da Unity).

Uso:
  blender -b --factory-startup "Blender/PersonagemBase.blend" --python Scripts/comparar_rifle_unity.py
"""
import bpy
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import previa_rifle_anims as PR

PREV = r"D:\PersonagemBase\Blender\Previews"


def b(u):
    """Unity (x, y, z) -> Blender."""
    return Vector((-u[0], -u[2], u[1]))


def u(v):
    return "(%.3f, %.3f, %.3f)" % (-v.x, v.z, -v.y)


FOTOS = [("Rifle_Baixo", 0.0, "Rifle_Pronto", 0.0, "1_baixo"), ("Rifle_Erguer", 0.5, "Rifle_Pronto", 0.0, "2_erguendo"),
         ("Rifle_Mirar", 0.0, "Rifle_Pronto", 0.0, "3_mirando"), ("Rifle_Atirar", 0.05, "Rifle_Tiro", 0.05, "4_coice"),
         ("Rifle_Atirar", 0.55, "Rifle_Tiro", 0.55, "5_ferrolho"), ("Rifle_Recarregar", 0.55, "Rifle_Recarga", 0.55, "6_recarga")]


def main():
    arm = bpy.data.objects["Armature"]
    rif = PR.anexar(arm, PR.rifle_na_mao_esquerda(arm))
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.render.resolution_x, sc.render.resolution_y = 1280, 960
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.display.shading.show_object_outline = True
    if sc.world is None:
        sc.world = bpy.data.worlds.new("W")
    sc.world.color = (0.45, 0.5, 0.58)
    bpy.ops.mesh.primitive_plane_add(size=12)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.sensor_fit = 'VERTICAL'
    cam.data.angle = math.radians(40.0)
    cam.location = b((-1.6, 1.6, 1.9))
    cam.rotation_euler = (b((0.0, 1.15, 0.25)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    for acao, t, acao_r, tr, nome in FOTOS:
        act = bpy.data.actions[acao]
        PR.usar_acao(arm, acao)
        PR.usar_acao(rif, acao_r)
        f = act.frame_start + t * (act.frame_end - act.frame_start)
        sc.frame_set(int(round(f)))
        pb = arm.pose.bones
        print("POS %-16s punho rifle %s | mao esq %s | cabeca %s | quadril %s | cano %s" % (
            nome, u(rif.matrix_world.translation), u(arm.matrix_world @ pb["LeftHand"].head),
            u(arm.matrix_world @ pb["Head"].head), u(arm.matrix_world @ pb["Hips"].head),
            u((rif.matrix_world.to_3x3() @ Vector((0, -1, 0))).normalized())), flush=True)
        sc.render.filepath = os.path.join(PREV, "blender_rifle_%s.png" % nome)
        bpy.ops.render.render(write_still=True)


main()
