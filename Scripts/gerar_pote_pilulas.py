"""Gerar com Blender em background. Perfis e posições em milímetros."""
from pathlib import Path
from math import sin,cos,pi,tau,radians
import bpy
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.unit_settings.system='METRIC'
s.render.fps=24
s.frame_start,s.frame_end=1,72
bpy.context.preferences.filepaths.save_version=0

def mat(name,color,rough=.34):
    m=bpy.data.materials.new(name)
    m.diffuse_color=(*color,1)
    m.use_nodes=True
    p=m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value=m.diffuse_color
    p.inputs['Roughness'].default_value=rough
    return m

amber=mat('PET ambar',(.34,.086,.019),.22)
amber.node_tree.nodes['Principled BSDF'].inputs['Transmission Weight'].default_value=.48
cream=mat('Marfim',(.91,.83,.61))
green=mat('Verde pinho',(.025,.26,.19))
label=mat('Rotulo Serra',(.85,.8,.63))
tex=label.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(ROOT/'Blender/Rotulo_Capsulas_Serra.png'))
tex.image.pack()
label.node_tree.links.new(tex.outputs[0],label.node_tree.nodes['Principled BSDF'].inputs['Base Color'])

def lathe(name,profile,m,n=40,flutes=False):
    v=[]; faces=[]
    for j,(z,r) in enumerate(profile):
        for i in range(n):
            a=tau*i/n+pi/2
            radius=r+(.34*cos(32*a) if flutes and j in (2,3) else 0)
            v.append((.001*radius*cos(a),.001*radius*sin(a),.001*z))
            if j:
                k=(j-1)*n; h=(i+1)%n
                faces.append((k+i,k+h,k+n+h,k+n+i))
    faces.extend([tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))])
    data=bpy.data.meshes.new(name)
    data.from_pydata(v,[],faces);data.update()
    o=bpy.data.objects.new(name,data);s.collection.objects.link(o);data.materials.append(m)
    for p in data.polygons[:-2]:p.use_smooth=True
    return o

def export(name,objects,**kwargs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(ROOT/f'Export/{name}.glb'),use_selection=True,**kwargs)

pill=lathe('Capsula bicolor',[(-8,.3),(-7.8,1.2),(-7,2.45),(-5.9,3.05),(-4.9,3.2),
    (.15,3.2),(.18,3.32),(.48,3.4),(4.8,3.4),(6.05,3.13),(7.15,2.46),(7.85,1.15),(8,.3)],cream,20)
pill.data.materials.append(green)
for p in pill.data.polygons:
    if p.center.z>.00016:p.material_index=1
export('Pilula_Serra',[pill],export_animations=False)
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        space=area.spaces.active
        space.clip_start=.0001
        space.region_3d.view_distance=.038
        space.shading.color_type='MATERIAL'
        space.overlay.show_overlays=False
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender/Pilula_Serra.blend'),compress=True)
for i in range(18):
    o=pill if i==0 else pill.copy()
    if i:s.collection.objects.link(o)
    layer,k=divmod(i,3)
    a=k*tau/3+layer*.7
    o.location=(.009*cos(a),.009*sin(a),.0065+.0072*layer)
    o.rotation_euler=(0,pi/2,a+pi/2)

jar=lathe('Frasco de boca larga',[(.8,12),(0,15),(.3,17.8),(1.7,19),(4,19.4),(48,19.4),
    (51,19),(54,17.4),(56,15),(58,14.5),(64,14.5),(65,14.1),(65,12.9),(64.6,12.6),
    (57,12.6),(53,15.7),(48,18),(4,18),(2.4,15)],amber)
# Helical ridge winds in the same direction and pitch as the cap animation.
curve=bpy.data.curves.new('Filete','CURVE');curve.dimensions='3D';curve.bevel_depth=.00065;curve.bevel_resolution=1
sp=curve.splines.new('POLY');sp.points.add(90)
for i,p in enumerate(sp.points):
    a=tau*1.5*i/90
    p.co=(.0147*cos(a),.0147*sin(a),.058+.0045*i/90,1)
thread=bpy.data.objects.new('Rosca',curve);s.collection.objects.link(thread);curve.materials.append(amber)
wrap=lathe('Faixa impressa',[(12,19.46),(43,19.46)],label,64)
# Only the outer strip carries printing.
import bmesh
bm=bmesh.new();bm.from_mesh(wrap.data)
bmesh.ops.delete(bm,geom=list(bm.faces)[-2:],context='FACES_ONLY');bm.to_mesh(wrap.data);bm.free()
uv=wrap.data.uv_layers.new()
for i,p in enumerate(wrap.data.polygons):
    for idx,coord in zip(p.loop_indices,[(i/64,0),((i+1)/64,0),((i+1)/64,1),(i/64,1)]):
        uv.data[idx].uv=coord
cap=lathe('Tampa estriada',[(9.3,14.95),(.1,15.1),(0,16.7),(9.5,16.9),(11,16.4),(11.5,15.4)],cream,96,True)
mark=lathe('Marca de giro',[(0,1.15),(.12,1.15)],green,16);mark.parent=cap;mark.location=(0,-.012,.0115)
def key(f,turn,lift):
    cap.location=(0,0,.056+lift)
    cap.rotation_euler.z=tau*turn
    cap.keyframe_insert('location',frame=f);cap.keyframe_insert('rotation_euler',frame=f)
opening=[(1,0,0),(5,0,0),(24,1.5,.0045),(35,1.5,.026),(36,1.5,.026)]
for f,t,z in opening:key(f,t,z)
op=cap.animation_data.action;op.name='Abrir';op.use_fake_user=True
cap.animation_data.action=None
for f,t,z in reversed(opening):key(37-f,t,z)
cl=cap.animation_data.action;cl.name='Fechar';cl.use_fake_user=True
cap.animation_data.action=None
for action,start in [(op,1),(cl,37)]:
    track=cap.animation_data.nla_tracks.new();track.name=action.name
    strip=track.strips.new(action.name,start,action);strip.extrapolation='NOTHING'
s.frame_set(1)
export('Pote_Pilulas',list(s.objects),export_animation_mode='NLA_TRACKS')
for f,name in [(1,'Fechado'),(36,'Aberto'),(72,'Fechado novamente')]:s.timeline_markers.new(name,frame=f)

def aim(o):o.rotation_euler=(Vector((0,0,.044))-o.location).to_track_quat('-Z','Y').to_euler()
# Separate example beside the jar for the studio preview only.
sample=pill.copy();s.collection.objects.link(sample);sample.name='Amostra para previa'
sample.location=(.028,-.019,.0034);sample.rotation_euler=(0,pi/2,-.45)
bpy.ops.object.camera_add(location=(.017,-.23,.143))
cam=bpy.context.object;aim(cam);s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=.12;cam.data.clip_start=.001
for pos,w,size in [((-.1,-.12,.18),1.5,.13),((.13,.09,.15),2,.12),((.1,-.1,.08),.55,.08)]:
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=w;o.data.size=size;aim(o)
bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.0001));bpy.context.object.data.materials.append(mat('Estudio',(.048,.095,.093)))
s.world=bpy.data.worlds.new('Luz ambiente');s.world.color=(.3,.3,.3)
s.render.engine='CYCLES';s.cycles.samples=12;s.cycles.use_denoising=True
s.render.resolution_x=420;s.render.resolution_y=460;s.render.resolution_percentage=100
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.region_3d.view_perspective='CAMERA';area.spaces.active.overlay.show_overlays=False
s.render.filepath='//Previews/Pote_Pilulas.png'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender/Pote_Pilulas.blend'),compress=True)
s.frame_set(36);bpy.ops.render.render(write_still=True)

