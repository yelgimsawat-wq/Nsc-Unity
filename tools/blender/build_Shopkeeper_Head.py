"""Head-only review: explicit quad patches and concentric facial loops, no subdivision."""
import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/_Game/Art/Models/Lobby/preview'
SKILLS=Path(r'C:\Users\chatc\OpenBot\Shared\skills\blender-agent-skills\skills')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.world=bpy.data.worlds.new('ReviewWorld');scene.world.color=(.06,.065,.075)
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.light='STUDIO';scene.display.shading.color_type='MATERIAL'
scene.display.shading.show_cavity=False
scene.view_settings.view_transform='Standard'
scene.render.resolution_x=1000;scene.render.resolution_y=1100
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
def material(name,color):
 m=bpy.data.materials.new(name);m.diffuse_color=(*color,1)
 n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 n.inputs['Base Color'].default_value=(*color,1);return m
skin=material('Skin',(.72,.45,.33));black=material('Eyes',(.012,.008,.009))
white=material('Highlight',(.95,.95,.95));lip=material('Mouth',(.20,.045,.045))
def obj(name,vs,fs,mat):
 me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update()
 o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);me.materials.append(mat)
 bm=bmesh.new();bm.from_mesh(me)
 bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
 for p in me.polygons:p.use_smooth=True
 return o
def quadcap(fs,r):
 for i in range(1,len(r)-2,2):fs.append((r[0],r[i],r[i+1],r[i+2]))
def facepos(u,v,back=False):
 # Joined disk patches form a closed skull. Jaw tapers below the cheeks.
 x=.56*u*math.sqrt(1-v*v/2)
 z=3.43+.66*v*math.sqrt(1-u*u/2)
 if z<3.38:x*=.62+.38*max(0,(z-2.77)/.61)
 depth=math.sqrt(max(0,(1-u*u)*(1-v*v)))
 y=(.47 if back else -.37)*depth+.035
 if not back:
  blend=math.exp(-((x/.46)**6)-(((z-3.40)/.38)**6))
  y=y*(1-blend)-.325*blend
  nose=.065*math.exp(-(x/.073)**2-((z-3.32)/.14)**2)
  brow=.045*math.exp(-((abs(x)-.24)/.20)**2-((z-3.65)/.065)**2)
  y-=nose+brow
 return (x,y,z)
N=24;vs=[];fs=[];front={};back={}
for rear,idx in [(False,front),(True,back)]:
 for j in range(N+1):
  for i in range(N+1):
   idx[i,j]=len(vs);vs.append(facepos((i-12)/12,(j-12)/12,rear))
# Two 4x4 eye patches and a 6x2 mouth patch are replaced by ring topology.
holes=[(5,10,9,14,'eye'),(15,10,19,14,'eye'),(9,6,15,8,'mouth')]
for rear,idx in [(False,front),(True,back)]:
 for j in range(N):
  for i in range(N):
   if not rear and any(a<=i<c and b<=j<d for a,b,c,d,_ in holes):continue
   f=(idx[i,j],idx[i+1,j],idx[i+1,j+1],idx[i,j+1]);fs.append(f[::-1] if rear else f)
def boundary(a,b,c,d):
 return [(i,b) for i in range(a,c)]+[(c,j) for j in range(b,d)]+[(i,d) for i in range(c,a,-1)]+[(a,j) for j in range(d,b,-1)]
eye_specs=[]
for a,b,c,d,kind in holes:
 coords=boundary(a,b,c,d);prev=[front[p] for p in coords]
 center=Vector(facepos(((a+c)/2-12)/12,((b+d)/2-12)/12))
 cx,cy,cz=center
 if kind=='eye':cz+=.02;rx=.137;rz=.115;cy=-.309
 else:rx=.115;rz=.012;cy=-.298
 # Blend the rectangular outer boundary to four evenly spaced oval rings.
 for k in range(1,5):
  blend=k/4;ring=[]
  for q,(i,j) in enumerate(coords):
   u=(i-(a+c)/2)/((c-a)/2);v=(j-(b+d)/2)/((d-b)/2)
   angle=math.atan2(v,u)
   radius=1+(4-k)*.14
   target=Vector((cx+rx*math.cos(angle)*radius,cy-.004*k,cz+rz*math.sin(angle)*radius))
   p=Vector(vs[front[i,j]]).lerp(target,blend)
   ring.append(len(vs));vs.append(tuple(p))
  for q in range(len(prev)):fs.append((prev[q],prev[(q+1)%len(prev)],ring[(q+1)%len(ring)],ring[q]))
  prev=ring
 # Eye and mouth apertures are covered by their separate flat color meshes.
 eye_specs.append((kind,cx,cy-.017,cz,rx,rz))
head=obj('Head_Quad',vs,fs,skin)
# Delete unreferenced grid vertices inside replaced patches.
bm=bmesh.new();bm.from_mesh(head.data)
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
bm.to_mesh(head.data);bm.free()
def disk(name,cx,y,cz,rx,rz,mat):
 vs=[];fs=[];n=16
 for scale in (1,.65,.25):
  for i in range(n):
   t=2*math.pi*i/n;vs.append((cx+rx*scale*math.cos(t),y-.006*(1-scale),cz+rz*scale*math.sin(t)))
 for j in range(2):
  for i in range(n):fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
 quadcap(fs,list(range(32,48)))
 return obj(name,vs,fs,mat)
for kind,x,y,z,rx,rz in eye_specs:
 if kind=='eye':
  disk('Eye_White',x,y-.002,z,rx*.93,rz*.92,white)
  disk('Eye_Black',x,y-.008,z,rx*.57,rz*.88,black)
  disk('Eye_Highlight',x-math.copysign(.023,x),y-.016,z+.038,.025,.028,white)
  for q in range(3):
   s=1 if x>0 else -1
   xx=x+s*(.07+q*.027);zz=z+.086-q*.013
   obj('Lash',[(xx,y-.005,zz),(xx+s*.025,y-.005,zz+.035),(xx+s*.035,y-.005,zz+.032),(xx+s*.012,y-.005,zz-.009)],[(0,1,2,3)],black)
 else:disk('Mouth_Line',x,y-.01,z,rx*.85,rz*.45,lip)
# Quad neck: eight axial loops, twenty-four radial edges.
vs=[];fs=[]
for j in range(9):
 z=2.35+j*.075;r=.20+.035*(j/8)**3
 for i in range(24):
  t=2*math.pi*i/24;vs.append((r*math.cos(t),.08+r*.85*math.sin(t),z))
for j in range(8):
 for i in range(24):fs.append((j*24+i,j*24+(i+1)%24,(j+1)*24+(i+1)%24,(j+1)*24+i))
# Neck ends remain open for attachment to the body.
neck=obj('Neck_Quad',vs,fs,skin)
for s in (-1,1):
 vs=[];fs=[]
 for k in range(5):
  rad=[1,.82,.64,.48,.20][k]
  for i in range(16):
   t=2*math.pi*i/16
   vs.append((s*(.485+.115*rad*math.cos(t)),.025-.05*math.sin(k*math.pi/4),3.35+.17*rad*math.sin(t)))
 for k in range(4):
  for i in range(16):fs.append((k*16+i,k*16+(i+1)%16,(k+1)*16+(i+1)%16,(k+1)*16+i))
 quadcap(fs,list(range(64,80)))
 obj('Ear',vs,fs,skin)
# Explicit symmetry on the skin head and neck, applied before review.
for o in [head,neck]:
 bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=1e-6,plane_co=(0,0,0),plane_no=(1,0,0),clear_inner=True)
 bm.to_mesh(o.data);bm.free()
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 m=o.modifiers.new('Mirror_X','MIRROR');m.use_clip=True
 bpy.ops.object.modifier_apply(modifier=m.name)
 bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-5)
 bm.to_mesh(o.data);bm.free()
 o.select_set(False)
meshes=[o for o in scene.objects if o.type=='MESH']
for o in meshes:
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
 bpy.ops.uv.smart_project(island_margin=.02)
 bpy.ops.object.mode_set(mode='OBJECT')
# Smooth face normals from a skull ellipsoid, leaving geometry and edge loops intact.
bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=32,location=(0,.035,3.43))
proxy=bpy.context.object;proxy.scale=(.56,.43,.66)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
for p in proxy.data.polygons:p.use_smooth=True
bpy.context.view_layer.objects.active=head
m=head.modifiers.new('Face_Normal_Transfer','DATA_TRANSFER');m.object=proxy;m.mix_factor=.35
m.use_loop_data=True;m.data_types_loops={'CUSTOM_NORMAL'};m.loop_mapping='POLYINTERP_NEAREST'
bpy.ops.object.modifier_apply(modifier=m.name)
bpy.data.objects.remove(proxy,do_unlink=True)
stats={o.name:{'quads':sum(len(p.vertices)==4 for p in o.data.polygons),'other':sum(len(p.vertices)!=4 for p in o.data.polygons),'tris':sum(len(p.vertices)-2 for p in o.data.polygons)} for o in meshes}
print('HEAD_STATS',json.dumps(stats),flush=True)
sys.path.insert(0,str(SKILLS/'blender-asset-qa/scripts'))
import qa_check
qa=qa_check.run(objects=[o.name for o in meshes],profile='game',tol=.025)
(OUT/'Shopkeeper_Meshy_head_qa.json').write_text(json.dumps(qa,indent=2,default=str))
print('QA',qa.get('pass'),qa.get('errors'),flush=True)
cam=bpy.data.objects.new('ReviewCamera',bpy.data.cameras.new('ReviewCamera'));scene.collection.objects.link(cam);scene.camera=cam
cam.data.type='ORTHO';cam.data.ortho_scale=2.1
cam.location=(2.5,-5,3.8);cam.rotation_euler=(Vector((0,0,3.25))-cam.location).to_track_quat('-Z','Y').to_euler()
for wire in [False,True]:
 wires=[]
 if wire:
  for o in meshes:
   cu=bpy.data.curves.new('ReviewWire','CURVE');cu.dimensions='3D';cu.bevel_depth=.0008;cu.bevel_resolution=0
   for e in o.data.edges:
    sp=cu.splines.new('POLY');sp.points.add(1)
    for p,idx in zip(sp.points,e.vertices):p.co=(*o.data.vertices[idx].co,1)
   line=bpy.data.objects.new('ReviewWire',cu);scene.collection.objects.link(line);cu.materials.append(black);wires.append(line)
 scene.render.filepath=str(OUT/('Shopkeeper_Meshy_head_'+('wire' if wire else 'smooth')+'.png'))
 bpy.ops.render.render(write_still=True)
 for o in wires:bpy.data.objects.remove(o,do_unlink=True)
for o in meshes:o.show_wire=False
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'tools/blender/Shopkeeper_Meshy_head.blend'))
