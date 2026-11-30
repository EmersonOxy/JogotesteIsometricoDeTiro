"""Bake the two handheld item timelines and wrist reference points for Unity."""
from pathlib import Path
import bpy
root = Path(__file__).resolve().parents[1]
for action, item, handle in [('Beber','Garrafa_Agua','Garrafa na mao esquerda'),
                             ('Comer','Barra_Cereal','Barra na mao esquerda')]:
    bpy.ops.wm.open_mainfile(filepath=str(root/f'Blender/PersonagemBase_{action}.blend'))
    sc=bpy.context.scene
    holder=sc.objects[handle]
    parts=[holder,*holder.children_recursive]
    if action=='Beber':
        cap=sc.objects['Tampa estriada']
        parts.extend([cap,*cap.children_recursive])
        # Preserve the water surface animation from the original bottle.
        with bpy.data.libraries.load(str(root/'Blender/Garrafa_Agua.blend')) as (src,dst):
            dst.actions=[a for a in src.actions if a.startswith('Agua com menisco')]
        water=sc.objects['Agua com menisco'].data.shape_keys
        for action_data in dst.actions:
            if any(slot.target_id_type=='KEY' for slot in action_data.slots):
                water.animation_data_create().action=action_data
                water.animation_data.action_slot=action_data.slots[0]
                break
    rig=sc.objects['Armature']
    for side in ('Left','Right'):
        marker=bpy.data.objects.new('Pulso'+side,None)
        sc.collection.objects.link(marker)
        parts.append(marker)
        for f in range(sc.frame_start,sc.frame_end+1):
            sc.frame_set(f)
            marker.location=rig.matrix_world @ rig.pose.bones[side+'Hand'].head
            marker.keyframe_insert('location',frame=f)
    sc.frame_set(sc.frame_start)
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(root/f'UnityProject/Assets/PersonagemBase/Modelos/{item}.fbx'),
        use_selection=True,object_types={'MESH','EMPTY'},apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',axis_up='Y',bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0,path_mode='STRIP',use_mesh_modifiers=False)


