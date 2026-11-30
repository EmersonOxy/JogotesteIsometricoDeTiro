"""Run with blender -b Blender/PersonagemBase.blend --python Scripts/animar_beber.py."""
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector

ROOT = Path.cwd()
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
scene.render.fps = 30
scene.frame_start, scene.frame_end = 0, 150
bpy.context.preferences.filepaths.save_version = 0
arm.animation_data_clear()
rig = loco.Rig(arm)
order = idles.bone_order(arm)
hands = Pistola(arm, rig, order)
idle = cura.pose_idle(rig)
loco.apply_lpose(rig, idle, order)
right = bones['RightHand']
rest_hand = right.matrix @ CENTRO_MAO
rest_rot = (right.matrix.to_3x3() @ right.bone.matrix_local.to_3x3().inverted()).to_quaternion()
head_rest = bones['Head'].bone.matrix_local.inverted()
arm.animation_data_create().action = bpy.data.actions.new('Tomar_Pilula')

# Take only the bottle assembly from its editable source, excluding studio objects.
with bpy.data.libraries.load(str(ROOT/'Blender/Pote_Pilulas.blend')) as (src,dst):
    dst.objects = [name for name in src.objects if name.startswith('Capsula bicolor') or name in ('Frasco de boca larga','Rosca','Faixa impressa','Tampa estriada','Marca de giro')]
parts = []
for obj in dst.objects:
    if obj.type not in ('CURVE','MESH'):
        continue
    scene.collection.objects.link(obj)
    obj.animation_data_clear()
    if obj.type == "MESH" and obj.data.users > 1: obj.data = obj.data.copy()
    parts.append(obj)
    if getattr(obj.data,'shape_keys',None):
        obj.data.shape_keys.animation_data_clear()
        for key in obj.data.shape_keys.key_blocks[1:]:
            key.value=0
base = bpy.data.objects.new('Garrafa na mao esquerda',None)
scene.collection.objects.link(base)
cap = next(o for o in parts if o.name=='Tampa estriada')
for obj in parts:
    if not obj.parent and obj != cap:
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

# Opening and closing each include three short strokes with a wrist reset between strokes.
def screw(frame):
    turns=0
    wrist_angle=0
    for start in (18,26,34):
        turns+=ramp(frame,start,start+5)
        wrist_angle+=ramp(frame,start,start+5)-ramp(frame,start+5,start+8)
    return turns/3,wrist_angle

mouth_local=head_rest @ V((0,-.106,1.502))
base_grip=V((.024,0,.03))
for f in range(0,151):
    ready=ramp(f,0,18)-ramp(f,132,150)
    lift=ramp(f,54,78)-ramp(f,99,119)
    separate=ramp(f,42,54)-ramp(f,119,128)
    # Closing traverses the opening strokes in reverse.
    turns,stroke=screw(min(f,170-f) if f>=119 else f)
    if f>=128:
        turns,stroke=screw(42-(f-128)*1.75)
    sip=(ramp(f,77,84)-ramp(f,91,99))
    pose=cura.pose_idle(rig)
    for side in ('Left','Right'):
        for segment in ('UpperArm','LowerArm','Hand'):
            pose.ops.pop(side+segment,None)
    pose.dobradica=True
    pose.add('Chest','X',3*ready-6*lift)
    pose.add('Neck','X',10*ready-24*lift)
    pose.add('Head','X',4*ready-12*lift-2*sip)
    pose.add('LeftShoulder','Z',-4*ready)
    loco.apply_lpose(rig,pose,order)
    mouth=bones['Head'].matrix @ mouth_local
    tilt=rotation(-lift*(96+5*sip),'X')
    home=V((.27,-.115,.84)).lerp(V((.046,-.279,1.085)),ready)
    # Rotate around the lip during the sip so that the neck stays at the mouth.
    bottom=home.lerp(mouth-tilt @ V((0,0,.065)),lift)
    left_center=bottom+tilt @ base_grip
    left_rot=hands.rot_mao('Left',tilt @ V((-.28,-.94,.19)),tilt @ V((-1,.28,0)))
    wrist('Left',left_center,left_rot,V((1,.12,-.55)),pose)
    parked=V((-.135,-.265,1.232))
    cap_bottom=(bottom+tilt @ V((0,0,.056+.0045*turns))).lerp(parked,separate)
    angle=math.radians(48*stroke)
    reach=ramp(f,3,18)-ramp(f,142,150)
    pinch=rotation(math.degrees(angle),'Z') @ V((-.015,-.004,.022))
    right_center=rest_hand.lerp(cap_bottom+pinch,reach)
    right_rot=hands.rot_mao('Right',rotation(math.degrees(angle),'Z') @ V((.88,-.47,-.03)),V((0,0,-1)))
    wrist('Right',right_center,rest_rot.slerp(right_rot.to_quaternion(),reach).to_matrix(),
          V((-.9,0,-.48)),pose)
    loco.apply_lpose(rig,pose,order)
    for pb in bones:
        pb.rotation_mode='QUATERNION'
        pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
        if pb.name=='Hips':
            pb.keyframe_insert('location',frame=f,group=pb.name)
    key_transform(base,bottom,tilt,f)
    key_transform(cap,cap_bottom,rotation(540*turns,'Z'),f)
    if f in (18,43,80,90,128):
        error=((bones['LeftHand'].matrix @ CENTRO_MAO)-left_center).length
        assert error<.012,(f,'left grip',error)
        assert ((bones['RightHand'].matrix @ CENTRO_MAO)-right_center).length<.012
        if 80<=f<=90:
            assert (bottom+tilt @ V((0,0,.065))-mouth).length<.001

for f,label in [(0,'Segurar'),(18,'Desrosquear'),(42,'Retirar tampa'),(54,'Erguer'),
                (78,'Beber'),(99,'Baixar'),(128,'Rosquear'),(150,'Repouso')]:
    scene.timeline_markers.new(label,frame=f)
scene.frame_set(0)
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True)
bpy.context.view_layer.objects.active=arm
bpy.ops.export_scene.fbx(filepath=str(ROOT/'UnityProject/Assets/PersonagemBase/Animacoes/PersonagemBase_Pilula.fbx'),use_selection=True,
    object_types={'ARMATURE'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',
    add_leaf_bones=False,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,
    bake_anim_simplify_factor=.1)

dose=next(o for o in parts if o.name=='Capsula bicolor.017')
inicio=dose.location.copy()
for frame,pos,size in [(0,inicio,1),(68,inicio,1),(79,V((0,0,.058)),1),
                       (85,V((0,0,.067)),1),(89,V((0,0,.069)),0)]:
    dose.location=pos
    dose.scale=(size,)*3
    dose.keyframe_insert('location',frame=frame)
    dose.keyframe_insert('scale',frame=frame)
for side in ('Left','Right'):
    marker=bpy.data.objects.new('Pulso'+side,None)
    scene.collection.objects.link(marker)
    parts.append(marker)
    for f in range(151):
        scene.frame_set(f)
        marker.location=arm.matrix_world @ bones[side+'Hand'].head
        marker.keyframe_insert('location',frame=f)
scene.frame_set(0)
bpy.ops.object.select_all(action='DESELECT')
for obj in [base,*parts]:
    obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(ROOT/'UnityProject/Assets/PersonagemBase/Modelos/Pote_Pilulas.fbx'),use_selection=True,
    apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0)

