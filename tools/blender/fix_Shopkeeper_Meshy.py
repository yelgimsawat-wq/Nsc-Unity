"""Meshy shopkeeper: symmetric quad preview. No FBX export until review."""
import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/_Game/Art/Models/Lobby/preview'
SRC = Path(r'C:\Users\chatc\OpenBot\Shared\Transfers\47a31682-8996-4812-b414-a8adffed1768\Meshy_AI_Crimson_Mechanic_Cadet_20261207_generate_low_poly.fbx')
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(SRC))
original = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
bpy.context.view_layer.objects.active = original
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
before = len(original.data.polygons)
for v in original.data.vertices:
    v.co = (v.co + Vector((0,0,.952547729))) * 2.1

scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.display.shading.color_type = 'MATERIAL'
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.display.shading.background_type = 'WORLD'
scene.world = bpy.data.worlds.new('Review_World')
scene.world.color = (.055,.065,.085)
scene.render.resolution_x = 1000
scene.render.resolution_y = 1100
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
cam = bpy.data.objects.new('Review_Camera', bpy.data.cameras.new('Review_Camera'))
scene.collection.objects.link(cam)
scene.camera = cam
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 4.8
views = {'front': (0,-9,2.1), 'three_quarter':(6,-9,3.0), 'side':(9,0,2.1)}
def render(tag, pos):
    cam.location = pos
    cam.rotation_euler = (Vector((0,0,2.0))-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath = str(OUT / ('Shopkeeper_Meshy_'+tag+'.png'))
    bpy.ops.render.render(write_still=True)
for tag,pos in views.items(): render('before_'+tag,pos)

palette = {'Skin':'F2BEA0', 'Hair':'3A2A22', 'Hat':'D8433B', 'Shirt':'EEE2C1',
           'Pants':'2C3A55', 'Shoes':'262D3A', 'Eyes':'312523', 'EyeWhite':'FFF9EB',
           'Iris':'B96B36', 'Metal':'8DA7B3'}
mats={}
for name,h in palette.items():
    rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    linear=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb]
    m=bpy.data.materials.new(name);m.diffuse_color=(*linear,1);m.use_nodes=True
    node=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    node.inputs['Base Color'].default_value=(*linear,1)
    node.inputs['Roughness'].default_value=.85
    mats[name]=m
parts=[]
def finish(o,name,mat):
    o.name=name;o.data.materials.clear();o.data.materials.append(mats[mat]);parts.append(o)
    return o
def mesh(name,vs,fs,mat):
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
    o=bpy.data.objects.new(name,me);scene.collection.objects.link(o)
    return finish(o,name,mat)
def cap(fs,ring,reverse=False):
    # An even ring closes with quads and no collapsed tip vertices.
    for i in range(1,len(ring)-2,2):
        f=(ring[0],ring[i],ring[i+1],ring[i+2]);fs.append(f[::-1] if reverse else f)
def loft(name,rings,mat):
    n=len(rings[0]);vs=[v for r in rings for v in r];fs=[]
    for j in range(len(rings)-1):
        for i in range(n): fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    cap(fs,list(range(n)),True);cap(fs,list(range((len(rings)-1)*n,len(rings)*n)))
    return mesh(name,vs,fs,mat)
def oval_ring(z,rx,ry,cy=0,n=16):
    return [(rx*math.cos(2*math.pi*i/n),cy+ry*math.sin(2*math.pi*i/n),z) for i in range(n)]

# Retain the source torso, sleeves, hands and boots, rebuilding only their topology.
body=original
bm=bmesh.new();bm.from_mesh(body.data)
bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.00001,
                      plane_co=(0,0,2.98),plane_no=(0,0,1),clear_outer=True)
bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
bm.to_mesh(body.data);bm.free()
body.data.use_mirror_x=True
bpy.context.view_layer.objects.active=body
sys.path.insert(0,r'C:\Users\chatc\OpenBot\Shared\skills\blender-agent-skills\skills\blender-retopology-uv\scripts')
import auto_retopo
source_name=body.name
print('RETOPO',auto_retopo.run(objects=[source_name],method='quadriflow',tris=5400,symmetry=True),flush=True)
body=bpy.data.objects[source_name+'_low']
bpy.data.objects.remove(original,do_unlink=True)
# Relax locally without adding geometry; preserve the original silhouette.
bm=bmesh.new();bm.from_mesh(body.data)
for iteration in range(3):
    bmesh.ops.smooth_vert(bm,verts=list(bm.verts),factor=.16,use_axis_x=True,use_axis_y=True,use_axis_z=True)
bm.to_mesh(body.data);bm.free()
finish(body,'Meshy_Body_Quad','Shirt')
for name in ('Skin','Pants','Shoes','Hat'): body.data.materials.append(mats[name])
for p in body.data.polygons:
    c=p.center
    p.material_index = 3 if c.z<.38 else 2 if c.z<1.94 else 1 if abs(c.x)>.73 and c.z>2.47 else 0

# Sculpted ring layout: jaw, cheeks, eye line, brow and skull. Front is Blender -Y.
head=loft('Anime_Head',[
    oval_ring(2.96,.12,.15,-.02),oval_ring(3.06,.25,.24,-.035),
    oval_ring(3.23,.40,.30,-.005),oval_ring(3.43,.43,.31,0),
    oval_ring(3.62,.40,.29,.025),oval_ring(3.76,.29,.23,.035),
    oval_ring(3.80,.13,.12,.035)],'Skin')
for v in head.data.vertices:
    if v.co.y<-.20 and 3.2<v.co.z<3.65: v.co.y=-.285-(3.43-v.co.z)*.025
for p in head.data.polygons: p.use_smooth=True
loft('Neck',[oval_ring(2.88,.115,.12),oval_ring(3.10,.13,.13)],'Skin')
for side in [-1,1]:
    mesh('Ear', [(side*(.4+dx),y,z) for dx,y,z in [(-.025,-.07,3.24),(.055,-.06,3.26),(.07,-.015,3.46),(-.02,.01,3.47)]], [(0,1,2,3)], 'Skin')

# A shallow faceted eye patch gives a clean anime face without texture dependencies.
def patch(name,cx,cy,cz,rx,rz,mat):
    pts=[(cx+rx*math.cos(2*math.pi*i/8),cy,cz+rz*math.sin(2*math.pi*i/8)) for i in range(8)]
    fs=[];cap(fs,list(range(8)))
    return mesh(name,pts,fs,mat)
for s in (-1,1):
    patch('Eye_Outline',s*.205,-.305,3.39,.135,.096,'Eyes')
    patch('Eye_White',s*.205,-.311,3.385,.121,.079,'EyeWhite')
    patch('Eye_Iris',s*.205,-.317,3.38,.053,.074,'Iris')
    patch('Eye_Pupil',s*.205,-.323,3.39,.025,.058,'Eyes')
    patch('Eye_Glint',s*.186,-.329,3.425,.016,.017,'EyeWhite')
    mesh('Brow',[(s*.09,-.307,3.568),(s*.32,-.287,3.586),(s*.32,-.287,3.56),(s*.09,-.307,3.544)],[(0,1,2,3)],'Hair')
patch('Mouth',0,-.292,3.155,.065,.014,'Eyes')
loft('Nose',[[(-.025,-.285,3.26),(.025,-.285,3.26),(.025,-.315,3.30),(-.025,-.315,3.30)],
             [(-.018,-.32,3.26),(.018,-.32,3.26),(.018,-.33,3.28),(-.018,-.33,3.28)]],'Skin')

# Angular layered locks. A small end ring keeps every face a real quad.
def lock(name,points,widths):
    rings=[]
    for (x,y,z),(w,d) in zip(points,widths):
        rings.append([(x-w,y,z),(x,y-d,z),(x+w,y,z),(x,y+d,z)])
    return loft(name,rings,'Hair')
loft('Hair_Back', [oval_ring(3.20,.30,.20,.105),oval_ring(3.40,.44,.29,.075),
                  oval_ring(3.67,.43,.31,.04),oval_ring(3.82,.30,.23,.04)],'Hair')
for s in [-1,1]:
    lock('Bang_Center',[(s*.075,-.25,3.77),(s*.10,-.31,3.67),(s*.14,-.335,3.56),(s*.19,-.32,3.51)],[(.105,.04),(.095,.04),(.05,.025),(.002,.003)])
    lock('Bang_Swept',[(s*.23,-.20,3.77),(s*.27,-.28,3.65),(s*.32,-.30,3.54),(s*.37,-.26,3.48)],[(.12,.04),(.105,.04),(.055,.025),(.002,.003)])
    lock('Side_Lock',[(s*.35,-.09,3.70),(s*.405,-.15,3.51),(s*.41,-.17,3.32),(s*.39,-.16,3.15)],[(.09,.055),(.09,.05),(.055,.03),(.002,.003)])
    lock('Back_Lock',[(s*.31,.19,3.68),(s*.40,.25,3.49),(s*.43,.23,3.30),(s*.46,.19,3.23)],[(.10,.05),(.10,.05),(.055,.03),(.002,.003)])
    lock('Outer_Lock',[(s*.37,.04,3.62),(s*.44,.05,3.45),(s*.48,.03,3.32)],[(.085,.05),(.07,.04),(.002,.003)])

loft('Hat_Crown',[oval_ring(3.69,.445,.35,.035),oval_ring(3.97,.415,.33,.04),
                  oval_ring(4.0,.37,.29,.04)],'Hat')
loft('Hat_Brim',[oval_ring(3.69,.465,.41,-.035),oval_ring(3.735,.465,.41,-.035)],'Hat')
patch('Hat_Badge',0,-.298,3.87,.095,.080,'Shirt')
patch('Hat_Badge_Center',0,-.304,3.87,.048,.041,'Metal')
# Small symmetric zip strip and collar add readable clothing detail.
mesh('Zipper',[(-.018,-.28,2.00),(.018,-.28,2.00),(.018,-.273,2.77),(-.018,-.273,2.77)],[(0,1,2,3)],'Metal')
for s in [-1,1]:
    mesh('Collar',[(s*.025,-.25,2.91),(s*.19,-.23,2.94),(s*.235,-.285,2.77),(s*.105,-.30,2.69)],[(0,1,2,3)],'Shirt')

# Bisect every part, then apply Mirror: geometry and flat materials match exactly.
for o in parts:
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.000001,
                          plane_co=(0,0,0),plane_no=(1,0,0),clear_inner=True)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.x<-.000001],context='VERTS')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(o.data);bm.free()
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    mod=o.modifiers.new('Symmetry_Mirror','MIRROR');mod.use_clip=True;mod.use_mirror_merge=True
    mod.merge_threshold=.00001
    bpy.ops.object.modifier_apply(modifier=mod.name)
    o.data.update()
    o['mirror_applied']=True

tris=0;quads=0;other=0
for o in parts:
    o.data.calc_loop_triangles();tris+=len(o.data.loop_triangles)
    quads+=sum(len(p.vertices)==4 for p in o.data.polygons)
    other+=sum(len(p.vertices)!=4 for p in o.data.polygons)
    coords={tuple(round(c,5) for c in v.co) for v in o.data.vertices}
    assert all(tuple(round(c,5) for c in (-v.co.x,v.co.y,v.co.z)) in coords for v in o.data.vertices),o.name
assert tris<=8000,(tris,'over budget')
print('PREVIEW_STATS',json.dumps({'before_tris':before,'after_tris':tris,'quads':quads,'other_faces':other}),flush=True)
for tag,pos in views.items(): render('after_'+tag,pos)
for o in parts:o.show_wire=True;o.show_all_edges=True
render('wire_front',views['front']);render('wire_three_quarter',views['three_quarter'])
for o in parts:o.show_wire=False
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=body
from mathutils import Quaternion
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.shading.type='SOLID';a.spaces.active.shading.color_type='MATERIAL'
            a.spaces.active.region_3d.view_location=(0,0,2)
            a.spaces.active.region_3d.view_distance=6
            a.spaces.active.region_3d.view_rotation=Quaternion((1,0,0),math.pi/2)
scene['preview_only']=True
scene['before_tris']=before;scene['after_tris']=tris
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'tools/blender/Shopkeeper_Meshy_preview.blend'))
