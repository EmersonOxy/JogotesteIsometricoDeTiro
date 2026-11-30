# Inspeciona um .blend de terceiros (somente leitura): objetos, malhas, ossos, materiais, dimensoes.
import bpy
from mathutils import Vector

print("=== INSPECAO ===")
print("textos embutidos:", [t.name for t in bpy.data.texts])
print("cenas:", [s.name for s in bpy.data.scenes], "| unidade:", bpy.context.scene.unit_settings.scale_length)
dg = bpy.context.evaluated_depsgraph_get()
lo = Vector((1e9,) * 3)
hi = Vector((-1e9,) * 3)
for o in bpy.data.objects:
    line = f"OBJ {o.name!r} tipo={o.type} pai={o.parent.name if o.parent else None} loc={tuple(round(c,3) for c in o.location)} rot={tuple(round(c,3) for c in o.rotation_euler)} esc={tuple(round(c,3) for c in o.scale)}"
    if o.type == 'MESH':
        me = o.data
        tris = sum(len(p.vertices) - 2 for p in me.polygons)
        ngon = sum(1 for p in me.polygons if len(p.vertices) > 4)
        quads = sum(1 for p in me.polygons if len(p.vertices) == 4)
        line += f" verts={len(me.vertices)} faces={len(me.polygons)} quads={quads} ngons={ngon} tris={tris}"
        line += f" mods={[m.type for m in o.modifiers]} vgroups={len(o.vertex_groups)} uv={[u.name for u in me.uv_layers]}"
        line += f" mats={[m.name if m else None for m in me.materials]} shapekeys={[k.name for k in me.shape_keys.key_blocks] if me.shape_keys else []}"
        ev = o.evaluated_get(dg)
        m2 = ev.to_mesh()
        for v in m2.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
        line += f" tris_avaliado={sum(len(p.vertices) - 2 for p in m2.polygons)}"
        ev.to_mesh_clear()
    if o.type == 'ARMATURE':
        line += f" ossos={len(o.data.bones)} " + str([b.name for b in o.data.bones][:80])
    print(line)
print("BBOX min", tuple(round(c, 3) for c in lo), "max", tuple(round(c, 3) for c in hi), "dim", tuple(round(c, 3) for c in (hi - lo)))
for m in bpy.data.materials:
    print("MAT", m.name, tuple(round(c, 3) for c in m.diffuse_color))
print("IMAGENS", [(i.name, i.filepath) for i in bpy.data.images])
print("ACOES", [a.name for a in bpy.data.actions])
