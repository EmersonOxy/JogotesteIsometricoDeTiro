"""Generate the animated Serra cereal bar with Blender 5.3."""
from pathlib import Path
import math
import random
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
rng = random.Random(42)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = 'Consumir_Barra'
scene.render.fps = 24
scene.frame_start, scene.frame_end = 1, 96
scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0

def material(name, rgb, rough=.5, metal=0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb,1)
    p = m.node_tree.nodes.get('Principled BSDF') if m.use_nodes else None
    if not p:
        m.use_nodes=True
        p=m.node_tree.nodes.get('Principled BSDF')
    for key,value in [('Base Color',(*rgb,1)),('Roughness',rough),('Metallic',metal)]:
        p.inputs[key].default_value=value
    return m

paper=material('Filme verde pinho',(.019,.116,.083),.4,.22)
lining=material('Forro metalizado',(.53,.55,.49),.37,.68)
label=material('Rotulo Serra',(.85,.69,.42),.47,.06)
tex=label.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(str(ROOT/'Blender/Rotulo_Barra_Serra.png'))
tex.image.pack()
label.node_tree.links.new(tex.outputs['Color'],label.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
ingredients=[material(n,c,r) for n,c,r in [
    ('Cereal com mel',(.41,.176,.043),.58),('Chocolate amargo',(.074,.024,.011),.36),
    ('Aveia dourada',(.73,.41,.14),.63),('Aveia clara',(.84,.62,.32),.67),
    ('Amendoa tostada',(.36,.12,.032),.48),('Miolo de amendoa',(.66,.35,.12),.53)]]

class Geometry:
    def __init__(self):
        self.v,self.f,self.mi=[],[],[]
    def face(self,indices,material):
        self.f.append(tuple(indices))
        self.mi.append(material)
    def object(self,name,materials):
        data=bpy.data.meshes.new(name)
        data.from_pydata([tuple(t*.001 for t in v) for v in self.v],[],self.f)
        data.update()
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        for mat in materials:
            data.materials.append(mat)
        for poly,i in zip(data.polygons,self.mi):
            poly.material_index=i
        return obj

# The exposed cross sections follow an uneven arc left by a bite.
def edge(i,y):
    return -47+24.5*i + (0 if i in (0,4) else 2.8*(y/13)**2+1.05*math.cos(y*.47+i))

pieces=[]
for i in range(4):
    geo=Geometry()
    ring=[(-13,4),(-12,2),(12,2),(13,4),(13,11.6),(11.8,13),
          (8,13.4),(5,13.1),(1,13.5),(-3,13.35),(-7,13.6),(-11.8,13),(-13,11.6)]
    for portion in (0,.5,1):
        for y,z in ring:
            x=(1-portion)*edge(i,y)+portion*edge(i+1,y)
            geo.v.append((x,y,z))
    n=len(ring)
    for j in range(2):
        for k in range(n):
            h=(k+1)%n
            geo.face((j*n+k,j*n+h,(j+1)*n+h,(j+1)*n+k),int(k in (0,1,2)))
    geo.face(reversed(range(n)),0)
    geo.face(range(2*n,3*n),0)

    def kernel(x,y,z,length,width,height,angle,mat):
        # Flattened tapered grains, slightly asymmetric with a raised ridge.
        first=len(geo.v)
        for u,v,w in [(1,0,0),(.55,.82,.06),(-.38,1,0),(-1,.06,0),
                      (-.52,-.84,-.03),(.45,-1,0),(.02,.09,1),(-.1,0,-.65)]:
            a,b=u*length,v*width
            geo.v.append((x+a*math.cos(angle)-b*math.sin(angle),
                          y+a*math.sin(angle)+b*math.cos(angle),z+w*height))
        for j in range(6):
            h=(j+1)%6
            geo.face((first+j,first+h,first+6),mat)
            geo.face((first+h,first+j,first+7),mat)

    for row in range(7):
        for col in range(5):
            y=-10.9+row*3.55+rng.uniform(-.7,.7)
            frac=(col+.55+rng.uniform(-.18,.18))/5
            x=edge(i,y)*(1-frac)+edge(i+1,y)*frac
            kernel(x,y,13.35+rng.uniform(0,.65),rng.uniform(1.8,3.4),rng.uniform(.9,1.9),
                   rng.uniform(.65,1.6),rng.uniform(-2,2),rng.choice((2,2,3,4,5)))
    for sign in (-1,1):
        for j in range(14):
            y=sign*rng.uniform(12.05,12.78)
            x=rng.uniform(edge(i,y)+2,edge(i+1,y)-2)
            kernel(x,y,rng.uniform(5,11),1.9,1.05,1.5,rng.uniform(-.45,.45),rng.choice((2,3,4,5)))
    # Two narrow chocolate ribbons per portion, curving down both sides.
    for dx in (7,18):
        first=len(geo.v)
        for j in range(19):
            y=-13.35+j*26.7/18
            x=edge(i,0)+dx+.25*y+math.sin(y*.32)*.65
            z=14.95-.95*(abs(y)/13)**3-3.0*(abs(y)/13)**12
            for shift,dz in ((-.88,0),(0,.48),(.88,0)):
                geo.v.append((x+shift,y,z+dz))
        for j in range(18):
            for k in (0,1):
                a=first+3*j+k
                geo.face((a,a+1,a+4,a+3),1)
    obj=geo.object(f'Porcao {4-i}',ingredients)
    # Local pivot centered on this bite keeps its removal local.
    pivot=(edge(i,0)+edge(i+1,0))*.0005
    for v in obj.data.vertices:
        v.co.x-=pivot
        v.co.z-=.008
    pieces.append((obj,pivot))

# Loop around the wrapper, with a broad printed face and a folded underside.
outline=[(-1,.34),(-1,.66),(-.91,.95),(-.72,1),(-.45,1),(-.2,1),(0,1),
         (.22,1),(.5,1),(.75,1),(.92,.95),(1,.67),(1,.35),(.92,.05),
         (.55,0),(0,0),(-.55,0),(-.92,.05)]
sections=[(-61,1.0),(-59,1.0),(-57,1.0),(-55,1.0),(-53,1.8),(-50,7),
          (-46,13.5),(-41,15.8),(-26,16),(-12,16),(0,16),(3.5,17.2)]
shell=Geometry()
n=len(outline)
for row,(x,height) in enumerate(sections):
    for j,(y,z) in enumerate(outline):
        jag=(1.0 if j%2 else -.8) if row in (0,len(sections)-1) else 0
        halfwidth=17.8 if row<5 else 15
        h=height+(.72 if row in (1,3) else 0)
        shell.v.append((x+jag,halfwidth*y,1.0+z*h+(1-min(1,h/15))*6.5))
    if row:
        for j in range(n):
            h=(j+1)%n
            a=(row-1)*n
            shell.face((a+n+j,a+n+h,a+h,a+j),2 if row>=7 and 2<=j<10 else 0)
sleeve=shell.object('Embalagem aberta', [paper,lining,label])
uv=sleeve.data.uv_layers.new(name='Impressao')
for poly in sleeve.data.polygons:
    for idx in poly.loop_indices:
        v=sleeve.data.vertices[sleeve.data.loops[idx].vertex_index].co
        uv.data[idx].uv=(max(.001,min(.999,(v.x+.046)/.051)),max(.001,min(.999,(v.y+.014)/.028)))
# Visible reverse face of the foil, with its normals facing the hollow interior.
inner=sleeve.copy()
inner.data=sleeve.data.copy()
scene.collection.objects.link(inner)
inner.name='Interior da embalagem'
inner.data.materials.clear()
inner.data.materials.append(lining)
for v in inner.data.vertices:
    v.co.y*=.995
    center=.0086 if v.co.x>-.053 else .0078
    v.co.z=center+(v.co.z-center)*.975
for poly in inner.data.polygons:
    poly.material_index=0
    poly.flip()
def empty_wrapper(obj):
    obj.shape_key_add(name='Cheia')
    key=obj.shape_key_add(name='Vazia')
    for v in key.data:
        x,y,z=v.co
        f=max(0,min(1,(x+.055)/.014))
        v.co.z=z+( (.0018+(z-.001)*.22+.0011*math.sin(x*131+y*169)) -z)*f
    for frame,value in ((1,0),(72,0),(79,.23),(83,.30),(89,1),(96,1)):
        key.value=value
        key.keyframe_insert(data_path='value',frame=frame)
for obj in (sleeve,inner):
    empty_wrapper(obj)

# The remaining food is pushed forward between bites.
for i,(obj,pivot) in enumerate(pieces):
    bite=(81,60,39,18)[i]
    for f,travel in ((1,0),(21,0),(33,14),(42,14),(54,30),(63,30),(75,47),(96,47)):
        obj.location=(pivot+travel*.001,0,.008)
        obj.keyframe_insert(data_path='location',frame=f)
    for f,k in ((1,1),(bite,1),(bite+3,0),(96,0)):
        obj.scale=(k,k,k)
        obj.keyframe_insert(data_path='scale',frame=f)
for f,name in ((1,'Inteira'),(18,'Primeira mordida'),(39,'Segunda mordida'),(60,'Terceira mordida'),(81,'Ultima mordida'),(89,'Embalagem vazia')):
    scene.timeline_markers.new(name,frame=f)
scene.frame_set(1)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=str(ROOT/'Export/Barra_Cereal.glb'),use_selection=True,
                         export_animation_mode='SCENE',export_anim_scene_split_object=False)

def aim(obj,target):
    obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=20)
bpy.context.object.data.materials.append(material('Mesa de estudio',(.054,.084,.076),.84))
bpy.ops.object.camera_add(location=(.058,-.20,.22))
cam=bpy.context.object
cam.data.type='ORTHO'
cam.data.ortho_scale=.143
cam.data.clip_start=.001
aim(cam,(-.004,0,.007))
scene.camera=cam
for pos,power,size in [((-.08,-.08,.18),.75,.13),((.08,.12,.15),1.35,.09),((.06,-.14,.07),.35,.1)]:
    bpy.ops.object.light_add(type='AREA',location=pos)
    lamp=bpy.context.object
    lamp.data.energy=power
    lamp.data.size=size
    aim(lamp,(0,0,.006))
scene.world=bpy.data.worlds.new('Estudio')
scene.world.color=(.29,.29,.29)
scene.render.engine='CYCLES'
scene.cycles.samples=12
scene.cycles.use_denoising=True
scene.render.resolution_x=660
scene.render.resolution_y=350
scene.render.resolution_percentage=100
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.overlay.show_overlays=False
scene.render.filepath='//Previews/Barra_Cereal.png'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender/Barra_Cereal.blend'),compress=True)
bpy.ops.render.render(write_still=True)

