"""Build the Serra bottle with Blender 5.3 in background mode."""
from pathlib import Path
from math import sin, cos, pi, tau
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 24
scene.frame_end = 96
scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0

def material(name, rgb, rough=.4, alpha=1, transmission=0, ior=1.45):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = (*rgb, alpha)
    p = m.node_tree.nodes.get('Principled BSDF')
    for key, value in {'Base Color': (*rgb, 1), 'Alpha': alpha, 'Roughness': rough,
                       'Transmission Weight': transmission, 'IOR': ior}.items():
        p.inputs[key].default_value = value
    return m

pet = material('PET cristal', (.78,.96,1), .13, .31, .82, 1.57)
water = material('Agua de nascente', (.46,.85,.91), .105, .91, .72, 1.333)
ink = material('Azul petroleo', (.008,.083,.116))
jade = material('Verde nascente', (.018,.42,.37))
ivory = material('Papel marfim', (.93,.94,.81))
copper = material('Sol ocre', (.98,.43,.09))
cap_mat = material('Polimero da tampa', (.012,.22,.25), .35)

def mesh(name, verts, faces, mat):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    data.materials.append(mat)
    return obj

def lathe(name, profile, mat, n=40, ripple=None):
    # Dimensions in mm, bottom to top. Return along the inside for hollow parts.
    verts, faces = [], []
    for j,(z,r) in enumerate(profile):
        for i in range(n):
            a = tau*i/n
            dr,dz = ripple(j,a) if ripple else (0,0)
            verts.append(((r+dr)*cos(a)/1000,(r+dr)*sin(a)/1000,(z+dz)/1000))
            if j:
                k = (j-1)*n
                h = (i+1)%n
                faces.append((k+i,k+h,k+n+h,k+n+i))
    faces.extend([tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))])
    obj = mesh(name, verts, faces, mat)
    for p in obj.data.polygons[:-2]:
        p.use_smooth=True
    return obj

profile = [(3,7),(2,17),(0,26),(1,29),(4,31),(9,32)]
for z in (16,27,38,49,60,71):
    profile.extend([(z-2,32),(z,30.4),(z+1.6,30.6),(z+3,32)])
profile += [(80,31.6),(85,31),(111,31),(115,31.7),(119,32),(121,30.8),
            (124,32),(145,32),(153,31.5),(160,30),(167,26.6),(175,20),
            (180,15),(183,12.5),(184,15.8),(185.8,15.8),(186.4,12.2),
            (198,12.2),(198.6,11.7),(198.6,10.5),(197.8,10.3)]
inside = [(z,r-.55) for z,r in reversed(profile[:profile.index((183,12.5))+1]) if z>=9]
body = lathe('Corpo PET oco',profile+inside+[(5,26),(4,10)],pet,
             ripple=lambda j,a:(0,(1-cos(5*a))*1.6 if j in (1,2,3) else 0))

# The wall of the cap is recessed so that the open underside is visible.
cap = lathe('Tampa estriada',[(0,13.6),(.6,14.1),(2,14.3),(10,14.3),(11.5,14),
            (12,13),(12,1),(10.6,1),(10.6,12.6),(.2,12.6)],cap_mat,96,
            lambda j,a:(.39*cos(32*a) if j in (2,3) else 0,0))
# Close the thin bottom rim between the outer and inner profiles; remove end disks.
def hollow_rim(obj,n):
    import bmesh
    bm=bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    disks=list(bm.faces)[-2:]
    bmesh.ops.delete(bm,geom=disks,context='FACES_ONLY')
    bm.verts.ensure_lookup_table()
    k=len(bm.verts)-n
    for i in range(n):
        h=(i+1)%n
        bm.faces.new([bm.verts[h],bm.verts[i],bm.verts[k+i],bm.verts[k+h]])
    bm.to_mesh(obj.data)
    bm.free()
hollow_rim(cap,96)
# A moulded index mark makes the cap rotation legible at game distance.
mark=mesh('Indice da tampa', [(-.0014,-.012,.01212),(.0014,-.012,.01212),
          (0,-.006,.01212)],[(0,1,2)],ivory)
mark.parent=cap
ring=lathe('Lacre fixo',[(186.8,13.4),(187.3,14),(189.2,14),(189.7,13.6),
                         (189.7,12.35),(186.8,12.35)],cap_mat)
hollow_rim(ring,40)

verts,faces=[],[]
for i in range(145):
    a=tau*2*i/144
    for j in range(6):
        b=tau*j/6
        r=.01245+.00078*cos(b)
        verts.append((r*cos(a),r*sin(a),.190+.006*i/144+.0007*sin(b)))
        if i:
            q=(i-1)*6
            h=(j+1)%6
            faces.append((q+j,q+6+j,q+6+h,q+h))
mesh('Rosca helicoidal',verts,faces,pet)

fill = [(5.8,8),(6.5,24),(10,31)] + [(z,r-.9) for z,r in profile if 10<z<=124]
fill += [(129,31.1),(138.7,31.1),(138.1,30.4),(138,22),(138,11),(138,1)]
liquid=lathe('Agua com menisco',fill,water)
liquid.shape_key_add(name='Repouso')
for name,axis in [('Onda lateral',0),('Onda frontal',1)]:
    key=liquid.shape_key_add(name=name)
    key.slider_min=-1
    for v in key.data:
        weight=max(0,min(1,(v.co.z-.129)/.008))
        v.co.z+=weight*.29*v.co[axis]
    for frame,value in [(1,0),(11,.8),(20,-.65),(30,.43),(41,-.25),(52,.13),
                         (62,-.06),(72,0),(96,0)]:
        key.value=value*(1 if axis==0 else .48)
        key.keyframe_insert(data_path='value',frame=min(96,frame+(3 if axis else 0)))

# A printed wrap with a mountain emblem and curved type, facing -Y.
band=lathe('Rotulo marfim',[(85.5,31.22),(110.5,31.22)],ivory)
# Remove the end disks of this thin wrap so they do not cut across the water.
import bmesh
bm=bmesh.new()
bm.from_mesh(band.data)
bmesh.ops.delete(bm,geom=list(bm.faces)[-2:],context='FACES_ONLY')
bm.to_mesh(band.data)
bm.free()
def wrap(x,z,r=.03134):
    a=x/r
    return (r*sin(a),-r*cos(a),z)
def badge(name,points,mat,r=.03134):
    # Subdivide the flat artwork before bending it against the label.
    obj=mesh(name,[(x/1000,0,z/1000) for x,z in points],
             [tuple(range(len(points)))],mat)
    bm=bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bmesh.ops.subdivide_edges(bm,edges=list(bm.edges),cuts=6,use_grid_fill=True)
    for v in bm.verts:
        v.co=wrap(v.co.x,v.co.z,r)
    bm.to_mesh(obj.data)
    bm.free()
    return obj
badge('Pico verde',[(-8,103),(-2,109),(4,103)],jade)
badge('Pico azul',[(0,103),(4.3,107.3),(9,103)],ink,.0314)
badge('Disco solar',[(7+.95*cos(i*tau/16),108+.95*sin(i*tau/16)) for i in range(16)],copper,.03142)
def lettering(name,content,size,z):
    bpy.ops.object.text_add()
    o=bpy.context.object
    o.name=name
    o.data.body=content
    o.data.align_x='CENTER'
    o.data.size=size
    o.data.space_character=1.12
    o.data.materials.append(ink)
    bpy.ops.object.convert(target='MESH')
    for v in o.data.vertices:
        v.co=wrap(v.co.x,z+v.co.y,.03158)
lettering('Marca Serra','SERRA',.0098,.094)
lettering('Origem e volume','ÁGUA  /  500 ml',.0035,.089)

for frame,turn,lift,x in [(1,0,0,0),(10,0,0,0),(32,2,6,0),(43,2,24,4),
                           (53,2,24,4),(64,2,6,0),(86,0,0,0),(96,0,0,0)]:
    cap.location=(x/1000,0,(190+lift)/1000)
    cap.rotation_euler.z=tau*turn
    cap.keyframe_insert(data_path='location',frame=frame)
    cap.keyframe_insert(data_path='rotation_euler',frame=frame)
for frame,name in [(1,'Fechada'),(10,'Desrosquear'),(43,'Aberta'),(64,'Rosquear'),(86,'Fechada novamente')]:
    scene.timeline_markers.new(name,frame=frame)
scene.frame_set(1)
parts=list(scene.objects)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=str(ROOT/'Export/Garrafa_Agua.glb'),use_selection=True,
    export_animation_mode='SCENE',export_anim_scene_split_object=False,export_frame_range=True,export_negative_frame='SLIDE')

def aim(o,target):
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
def area(name,pos,power,color,size):
    bpy.ops.object.light_add(type='AREA',location=pos)
    o=bpy.context.object
    o.name=name
    o.data.energy=power
    o.data.shape='DISK'
    o.data.size=size
    o.data.color=color
    aim(o,(0,0,.10))
area('Luz principal',(-.22,-.28,.35),3.4,(1,.94,.8),.21)
area('Recorte',(.12,.14,.27),4,(.72,.95,1),.17)
area('Rebatedor',(.23,-.08,.18),1.6,(.74,.91,1),.12)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0001))
bpy.context.object.name='Fundo de estudio'
bpy.context.object.data.materials.append(material('Fundo ardósia',(.047,.092,.105),.6))
bpy.ops.object.camera_add(location=(.023,-.47,.217))
cam=bpy.context.object
aim(cam,(0,0,.109))
cam.data.type='ORTHO'
cam.data.ortho_scale=.265
cam.data.clip_start=.001
scene.camera=cam
scene.world=bpy.data.worlds.new('Estudio')
scene.world.color=(.32,.32,.32)
scene.render.engine='CYCLES'
scene.cycles.samples=32
scene.cycles.use_denoising=True
scene.render.resolution_x=450
scene.render.resolution_y=560
scene.render.resolution_percentage=100
for screen in bpy.data.screens:
    for area_ui in screen.areas:
        if area_ui.type=='VIEW_3D':
            space=area_ui.spaces.active
            space.region_3d.view_perspective='CAMERA'
            space.shading.type='MATERIAL'
            space.overlay.show_overlays=False
scene.render.filepath='//Previews/Garrafa_Agua.png'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender/Garrafa_Agua.blend'))
scene.frame_set(43)
bpy.ops.render.render(write_still=True)

