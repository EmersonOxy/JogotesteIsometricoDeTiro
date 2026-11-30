"""Run with blender -b Blender/PersonagemBase.blend --python Scripts/animar_comer.py."""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'Scripts'))
import animar_curar as cura
import animar_locomocao as loco
import animar_idles as idles
import gerar_gifs as gifs
from animar_pistola import CENTRO_MAO, Pistola

V = Vector
scene = bpy.context.scene
arm = bpy.data.objects['Armature']
bones = arm.pose.bones
scene.render.fps = 24
scene.frame_start, scene.frame_end = 1, 96
bpy.context.preferences.filepaths.save_version = 0
arm.animation_data_clear()
rig = loco.Rig(arm)
order = idles.bone_order(arm)
hands = Pistola(arm, rig, order)
head_rest = bones['Head'].bone.matrix_local.inverted()
arm.animation_data_create().action = bpy.data.actions.new('Comer_Barra')

# Preserve all portion and wrapper actions from the original prop.
with bpy.data.libraries.load(str(ROOT/'Blender/Barra_Cereal.blend')) as (src,dst):
    dst.objects=[n for n in src.objects if n.startswith('Porcao ') or
                 n in ('Embalagem aberta','Interior da embalagem')]
parts=dst.objects
assert len(parts)==6
base=bpy.data.objects.new('Barra na mao esquerda',None)
scene.collection.objects.link(base)
for obj in parts:
    scene.collection.objects.link(obj)
    obj.parent=base
def ramp(frame,start,end):
    return cura.suave((frame-start)/(end-start))

def rotation(degrees,axis):
    return Matrix.Rotation(math.radians(degrees),3,axis)

def key_transform(obj,position,orientation,frame):
    obj.location=position
    obj.rotation_mode='QUATERNION'
    quat=orientation.to_quaternion()
    quat.make_compatible(obj.rotation_quaternion)
    obj.rotation_quaternion=quat
    for prop in ('location','rotation_quaternion'):
        obj.keyframe_insert(prop,frame=frame)

def wrist(side,center,orientation,pole,pose):
    wrist_pos=hands.punho_pela_palma(side,center,orientation)
    pose.arm(side,wrist_pos,pole,orientation)

bites=(18,39,60,81)
mouth_local=head_rest @ V((0,-.106,1.502))
previous={}
for f in range(1,97):
    scene.frame_set(f)
    index=min(range(len(bites)),key=lambda i:abs(f-bites[i]))
    bite=bites[index]
    ready=ramp(f,1,15)-ramp(f,85,96)
    contact=ramp(f,bite-9,bite)-ramp(f,bite+3,bite+10)
    chew=ramp(f,bite+2,bite+5)*(1-ramp(f,bite+9,bite+13))
    nod=chew*math.sin((f-bite-3)*.85)
    pose=cura.pose_idle(rig)
    for segment in ('UpperArm','LowerArm','Hand'):
        pose.ops.pop('Left'+segment,None)
    pose.dobradica=True
    pose.add('Chest','X',3*ready+2*contact)
    pose.add('Neck','X',5*ready+7*contact+2*nod)
    pose.add('Head','X',4*contact+3*nod)
    pose.add('Head','Z',-3*contact+1.7*nod)
    pose.add('LeftShoulder','Z',-5*ready)
    loco.apply_lpose(rig,pose,order)
    mouth=bones['Head'].matrix @ mouth_local
    angle=rotation(112+6*contact,'Z') @ rotation(-18-14*contact,'Y')
    # Tip positions include each portion's authored slide out of the sleeve.
    tip_x=(.051,.0405,.032,.0245)[index]
    tip=V((tip_x,0,.010))
    resting=V((.22,-.115,.94)).lerp(V((.061,-.235,1.32)),ready)
    origin=resting.lerp(mouth-angle @ tip,contact)
    left=origin+angle @ V((-.040,-.026,.005))
    grip=hands.rot_mao('Left',angle @ V((.65,.73,.18)),angle @ V((-.73,.65,0)))
    wrist('Left',left,grip,V((1,.04,-.6)),pose)
    loco.apply_lpose(rig,pose,order)
    for pb in bones:
        pb.rotation_mode='QUATERNION'
        q=pb.rotation_quaternion.copy()
        if pb.name in previous:
            q.make_compatible(previous[pb.name])
        previous[pb.name]=q.copy()
        pb.rotation_quaternion=q
        pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
        if pb.name=='Hips':
            pb.keyframe_insert('location',frame=f,group=pb.name)
    key_transform(base,origin,angle,f)
    if f in bites:
        assert (mouth-origin-angle @ tip).length<.001
        assert ((bones['LeftHand'].matrix @ CENTRO_MAO)-left).length<.012
    assert (bones['RightHand'].matrix @ CENTRO_MAO).z < bones['Hips'].head.z
for i,f in enumerate(bites):
    scene.timeline_markers.new(f'Mordida {i+1}',frame=f)
scene.timeline_markers.new('Baixar a embalagem vazia',frame=89)
scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
bpy.context.view_layer.objects.active=arm
bpy.ops.export_scene.fbx(filepath=str(ROOT/'Export/PersonagemBase_Comer.fbx'),use_selection=True,
    object_types={'ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
    add_leaf_bones=False,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,
    bake_anim_simplify_factor=.1)
for obj in [arm, base, *parts, *arm.children_recursive]:
    obj.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(ROOT/'Export/PersonagemBase_Comer.glb'),use_selection=True,
    export_animation_mode='SCENE',export_anim_scene_split_object=False,export_frame_range=True)
sc=gifs.setup_scene()
bpy.context.active_object.hide_render=True if bpy.context.active_object.type=='MESH' and bpy.context.active_object.data.name.startswith('Plane') else False
cam=sc.camera
cam.location=V((-2.0,-.86,1.78))
cam.rotation_euler=(V((0,-.11,1.31))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'
cam.data.ortho_scale=.98
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.shading.color_type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender/PersonagemBase_Comer.blend'),compress=True)



