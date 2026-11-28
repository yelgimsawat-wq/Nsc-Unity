"""Lobby assets. Run: blender --background --python tools/blender/build_Lobby_Room.py"""
from pathlib import Path
import json
import math
import sys

import bpy
import bmesh
from mathutils import Vector


STAGE = "full"
FULL = STAGE == "full"
SKIP_RENDER = '--skip-render' in sys.argv
ONLY_VIEW = sys.argv[sys.argv.index('--view')+1] if '--view' in sys.argv else None
GLOBE_CENTER = (0, 6.4, 3)
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Game/Art/Models/Lobby"
PREVIEW = OUT / "preview"
NAME = "Lobby_Room"


def xyz(x, y, z):
    """Unity coordinates to Blender: +Z Blender is height, -Y faces Unity +Z."""
    return (x, -z, y)


def material(name, color, emission=0, alpha=1):
    rgb = [int(color[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    rgb = [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in rgb]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs['Base Color'].default_value = (*rgb, 1)
    shader.inputs['Roughness'].default_value = .8
    shader.inputs['Emission Color'].default_value = (*rgb, 1)
    shader.inputs['Emission Strength'].default_value = emission
    shader.inputs['Alpha'].default_value = alpha
    mat.diffuse_color = (*rgb, alpha)
    if alpha < 1:
        mat.surface_render_method = 'DITHERED'
    return mat


def group(name, position=(0, 0, 0)):
    ob = bpy.data.objects.new(name, None)
    scene.collection.objects.link(ob)
    ob.location = xyz(*position)
    ob.parent = root
    groups[name] = ob
    return ob


def finish(ob, name, mat, parent):
    ob.name = name
    ob.color = (0,0,0,1)
    ob.data.materials.append(mats[mat])
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    world = ob.matrix_world.copy()
    ob.parent = parent
    ob.matrix_world = world
    return ob


def box(name, pos, size, mat, parent, bevel_width=None, segments=1):
    bpy.ops.mesh.primitive_cube_add(size=1, location=xyz(*pos))
    ob = bpy.context.object
    ob.dimensions = size  # width, depth, height (metres)
    finish(ob, name, mat, parent)
    if FULL and min(size) > .035:
        bevel(ob, min(.018, min(size) * .07) if bevel_width is None else bevel_width, segments)
    return ob


def cylinder(name, pos, radius, height, mat, parent, vertices=24):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=height,
                                     location=xyz(*pos))
    ob = finish(bpy.context.object, name, mat, parent)
    if FULL:
        bevel(ob, min(.035, height * .12, radius * .1))
    return ob


def sphere(name, pos, radius, mat, parent, segments=24, rings=12, smooth=False):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=radius,
                                       location=xyz(*pos))
    ob = finish(bpy.context.object, name, mat, parent)
    for face in ob.data.polygons:
        face.use_smooth = smooth
    return ob


def sign(word, pos, size, parent):
    # Large signage only, used to identify the blockout stations.
    curve = bpy.data.curves.new(word, 'FONT')
    curve.body = word
    curve.align_x = 'CENTER'
    curve.align_y = 'CENTER'
    curve.size = size
    curve.resolution_u = 2
    curve.extrude = .008 if FULL else 0
    ob = bpy.data.objects.new(word + '_Label', curve)
    scene.collection.objects.link(ob)
    ob.location = xyz(*pos)
    ob.rotation_euler = (math.pi / 2, 0, 0)
    curve.materials.append(mats['Sign'])
    bpy.context.view_layer.update()
    world = ob.matrix_world.copy()
    ob.parent = parent
    ob.matrix_world = world
    return ob


def bevel(ob, width, segments=1):
    mod = ob.modifiers.new('Baked_Chunky_Bevel', 'BEVEL')
    mod.width = width
    mod.segments = segments
    mod.affect = 'EDGES'
    mod.limit_method = 'ANGLE'
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    ob.select_set(False)


def mesh(name, vertices, faces, mat, parent):
    data = bpy.data.meshes.new(name)
    data.from_pydata([xyz(*p) for p in vertices], [], faces)
    data.update()
    ob = bpy.data.objects.new(name, data)
    ob.color = (0,0,0,1)
    scene.collection.objects.link(ob)
    data.materials.append(mats[mat])
    ob.parent = parent
    ob.matrix_parent_inverse = parent.matrix_world.inverted()
    return ob


def pipe(name, points, radius, mat, parent, closed=False):
    data = bpy.data.curves.new(name, 'CURVE')
    data.dimensions = '3D'
    data.resolution_u = 1
    data.bevel_depth = radius
    data.bevel_resolution = 0
    data.use_fill_caps = True
    spline = data.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for vert, pos in zip(spline.points, points):
        vert.co = (*xyz(*pos), 1)
    spline.use_cyclic_u = closed
    ob = bpy.data.objects.new(name, data)
    ob.color = (0,0,0,1)
    scene.collection.objects.link(ob)
    data.materials.append(mats[mat])
    bpy.context.view_layer.update()
    world = ob.matrix_world.copy()
    ob.parent = parent
    ob.matrix_world = world
    return ob


def ring(name, center, radius, mat, parent, normal=(0, 1, 0), thickness=.025, segments=48):
    rotation = Vector((0, 0, 1)).rotation_difference(Vector(xyz(*normal)).normalized())
    points = []
    for i in range(segments):
        angle = 2 * math.pi * i / segments
        point = Vector(xyz(*center)) + rotation @ Vector((radius * math.cos(angle), radius * math.sin(angle), 0))
        points.append((point.x, point.z, -point.y))
    return pipe(name, points, thickness, mat, parent, closed=True)


def rod(name, a, b, width, mat, parent):
    a, b = Vector(xyz(*a)), Vector(xyz(*b))
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    ob = bpy.context.object
    ob.rotation_euler = (b - a).to_track_quat('Z', 'Y').to_euler()
    ob.dimensions = (width, width, (b - a).length)
    finish(ob, name, mat, parent)
    bevel(ob, min(.035, width * .15))
    return ob


def lathe(name, center, profile, mat, parent, segments=16):
    vertices = [(center[0] + r * math.cos(2 * math.pi * j / segments), center[1] + h,
                 center[2] + r * math.sin(2 * math.pi * j / segments))
                for h, r in profile for j in range(segments)]
    faces = []
    for k in range(len(profile) - 1):
        for j in range(segments):
            a, b = k * segments + j, k * segments + (j + 1) % segments
            faces.append((a, a + segments, b + segments, b))
    return mesh(name, vertices, faces, mat, parent)


def solid_mesh(name, vertices, faces, mat, parent, smooth=False):
    ob = mesh(name, vertices, faces, mat, parent)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold for e in bm.edges), name
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(ob.data)
    bm.free()
    for poly in ob.data.polygons:
        poly.use_smooth = smooth and len(poly.vertices) <= 4
    return ob


def profile_solid(name, outline, near, far, mat, parent):
    n = len(outline)
    points = [(x,h,z) for z in (near,far) for x,h in outline]
    faces = [tuple(range(n)),tuple(range(n,2*n))]
    faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return solid_mesh(name,points,faces,mat,parent)


def build_guidance():
    # One recessed-looking channel, cut as a single outline with a shared junction.
    # The three heads point to the lounge, equipment terminal and mission console.
    outline = [(-.12,-6.6),(.12,-6.6),(.12,-4.92),(11.96,-4.92),
               (12.62,-4.26),(12.62,-1.22),(12.81,-1.22),(12.5,-.72),
               (12.19,-1.22),(12.38,-1.22),(12.38,-4.16),(11.86,-4.68),
               (.12,-4.68),(.12,-1.34),(.31,-1.34),(0,-.84),(-.31,-1.34),
               (-.12,-1.34),(-.12,-4.68),(-11.86,-4.68),(-12.38,-4.16),
               (-12.38,-4.08),(-12.19,-4.08),(-12.5,-3.58),(-12.81,-4.08),
               (-12.62,-4.08),(-12.62,-4.26),(-11.96,-4.92),(-.12,-4.92)]
    ob = mesh('Station_Wayfinding_Inlay',[(x,.014,z) for x,z in outline],
              [tuple(reversed(range(len(outline))))],'MetalDark',shell)
    ob.data.materials.append(mats['Glow_Cyan'])
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    face=next(iter(bm.faces))
    bmesh.ops.inset_region(bm,faces=[face],thickness=.045,use_even_offset=True,use_boundary=True)
    face.material_index=1
    bm.normal_update()
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    bm.to_mesh(ob.data)
    bm.free()


def build_bench():
    # Loft the upholstery from horizontal tailoring patterns. Each cushion gets its
    # own crown and edge return, so the contact lines remain readable in a close-up.
    def pad(name, center_z, half_span, layers, corner, rise=0, material='Fabric_Red'):
        vertices=[]
        faces=[]
        for h, rear, front, span in layers:
            half_z=half_span*span
            r=min(corner,(front-rear)*.46,half_z*.82)
            outline=[]
            for x,z,angle in ((front-r,half_z-r,0),(rear+r,half_z-r,90),
                              (rear+r,-half_z+r,180),(front-r,-half_z+r,270)):
                for i in range(6):
                    t=math.radians(angle+18*i)
                    outline.append((x+r*math.cos(t),z+r*math.sin(t)))
            n=len(outline)
            start=len(vertices)
            for x,z in outline:
                # Arm caps rise gently towards the back, over a flat mounting face.
                lift=rise*max(0,min(1,(.94-x)/1.9))*min(1,max(0,(h-.43)/.32))
                vertices.append((-15.5+x,h+lift,center_z+z))
            if start:
                for i in range(n):
                    j=(i+1)%n
                    faces.append((start-n+i,start-n+j,start+j,start+i))
        faces.extend([tuple(reversed(range(n))),tuple(range(len(vertices)-n,len(vertices)))])
        return solid_mesh(name,vertices,faces,material,sofa,True)

    for z in (-1.765,0,1.765):
        # A soft waterfall lip at the front; a narrower top ring shapes the crown.
        pad('Lounge_Seat_Pad',z,.873,[
            (.445,-.465,.86,.955),(.466,-.49,.916,.985),(.51,-.495,.95,.999),
            (.605,-.495,.972,1),(.658,-.484,.956,.996),(.692,-.463,.920,.981),
            (.713,-.420,.856,.955),(.729,-.30,.69,.87),(.737,-.11,.46,.67)],.17)
        # The lumbar section projects forward and the shoulders recline.
        pad('Lounge_Back_Pad',z,.873,[
            (.445,-.891,-.57,.94),(.50,-.92,-.531,.98),(.68,-.928,-.516,.997),
            (.81,-.943,-.507,1),(.92,-.95,-.532,.998),(1.09,-.967,-.603,.991),
            (1.25,-.978,-.666,.978),(1.335,-.964,-.699,.957),
            (1.381,-.928,-.727,.925),(1.40,-.873,-.779,.855)],.115)
    for z in (-2.829,2.829):
        pad('Lounge_Padded_Arm',z,.171,[
            (.445,-.905,.855,.84),(.485,-.955,.906,.95),(.58,-.98,.933,1),
            (.80,-.977,.943,1),(.864,-.968,.932,.984),(.906,-.94,.901,.905),
            (.933,-.885,.844,.69),(.943,-.809,.758,.47)],.14,rise=.27)

    pad('Lounge_Lower_Frame',0,2.97,[
        (.219,-.83,.78,.96),(.257,-.913,.876,.99),(.390,-.934,.903,1),
        (.445,-.91,.886,.993)],.19,material='MetalDark')
    for z in (-2.57,2.35):
        profile_solid('Lounge_Sled_Foot',[(-16.26,.219),(-14.75,.219),
                      (-14.91,.043),(-15.02,0),(-16.05,0),(-16.14,.042)],
                      z,z+.22,'Metal',sofa)


def build_cup(x):
    # Bridge two exterior wall openings. The handle and hollow cup share vertices.
    n=24
    section=[(.004,.078),(.015,.094),(.049,.101),(.087,.109),(.190,.132),
             (.229,.138),(.252,.141),(.266,.137),(.267,.125),(.256,.119),
             (.067,.081),(.042,.070)]
    pts=[(x+r*math.cos((j-.5)*math.tau/n),2.362+h,10.02+r*math.sin((j-.5)*math.tau/n))
         for h,r in section for j in range(n)]
    def cell(i,j):
        a=i*n+j
        b=i*n+(j+1)%n
        return (a,b,b+n,a+n)
    faces=[cell(i,j) for i in range(len(section)-1) for j in range(n)
           if (i,j) not in ((2,0),(4,0))]
    faces += [tuple(range(n)),tuple(range(len(pts)-n,len(pts)))]
    start=cell(4,0)
    end=cell(2,0)
    last=start
    # Sections turn with the D-shaped handle; lower attachment reverses vertically.
    for cx,h,angle in ((.164,.214,0),(.198,.209,-16),(.219,.191,-48),
                        (.224,.161,-90),(.212,.13,-122),(.184,.100,-147),
                        (.145,.079,-165)):
        loop=[]
        for dz,dh in ((-1,-1),(1,-1),(1,1),(-1,1)):
            loop.append(len(pts))
            t=math.radians(angle)
            pts.append((x+cx-dh*.018*math.sin(t),2.362+h+dh*.018*math.cos(t),10.02+dz*.017))
        faces.extend((last[j],last[(j+1)%4],loop[(j+1)%4],loop[j]) for j in range(4))
        last=loop
    target=list(reversed(end))
    faces.extend((last[j],last[(j+1)%4],target[(j+1)%4],target[j]) for j in range(4))
    solid_mesh('Ceramic_Mug_With_Integral_Handle',pts,faces,'Sign',coffee,True)


def verify_detail_surfaces():
    from mathutils.bvhtree import BVHTree
    for ob in scene.objects:
        if not ob.name.startswith(('Lounge_Seat_Pad', 'Lounge_Back_Pad', 'Lounge_Padded_Arm',
                                   'Lounge_Lower_Frame', 'Ceramic_Mug_With', 'Beam_End_Haunch',
                                   'Station_Wayfinding', 'WC_Fixed_Leaf')):
            continue
        data = ob.data
        data.calc_loop_triangles()
        triangles = [tuple(t.vertices) for t in data.loop_triangles]
        tree = BVHTree.FromPolygons([v.co for v in data.vertices], triangles, all_triangles=True)
        for i,j in tree.overlap(tree):
            if i < j:
                assert not set(triangles[i]).isdisjoint(triangles[j]), (ob.name, i, j)


def remove_names(*names):
    for name in names:
        ob = scene.objects.get(name)
        if ob:
            bpy.data.objects.remove(ob, do_unlink=True)


def hazard_strip(parent, x0, x1, z0, z1, y=.025):
    box('Hazard_Base', ((x0 + x1) / 2, y, (z0 + z1) / 2), (x1 - x0, z1 - z0, .025), 'MetalDark', parent)
    pitch = .65
    count = int((x1 - x0) / pitch)
    for i in range(count):
        x = x0 + i * pitch
        mesh('Hazard_Yellow', [(x, y + .014, z0), (x + .28, y + .014, z0),
                             (x + .55, y + .014, z1), (x + .27, y + .014, z1)],
             [(0, 3, 2, 1)], 'Paint_Yellow', parent)


def build_earth():
    from mathutils.geometry import tessellate_polygon
    for ob in list(scene.objects):
        if ob.parent == globe:
            bpy.data.objects.remove(ob, do_unlink=True)
    centre = Vector(GLOBE_CENTER)
    sphere('Earth_Holo_Ocean', GLOBE_CENTER, 2.15, 'Glow_Cyan', globe,
           segments=48, rings=24, smooth=True)
    def surface(lon, lat, radius=2.18):
        a, b = math.radians(lon), math.radians(lat)
        return centre + radius * Vector((math.cos(b) * math.sin(a), math.sin(b), -math.cos(b) * math.cos(a)))
    outlines = [
        [(-165,64),(-145,70),(-128,58),(-112,58),(-96,72),(-58,53),(-55,45),(-75,38),(-81,25),(-88,21),(-84,10),(-96,16),(-107,29),(-117,31),(-124,48),(-139,59)],
        [(-81,12),(-67,10),(-51,3),(-35,-6),(-43,-21),(-54,-33),(-67,-55),(-75,-44),(-73,-19),(-79,-5)],
        [(-17,35),(1,37),(13,33),(31,31),(43,12),(51,11),(42,-1),(39,-17),(30,-31),(18,-35),(10,-20),(8,4),(-2,5),(-16,15)],
        [(-10,36),(-9,44),(0,49),(10,55),(8,62),(28,71),(44,67),(72,72),(110,73),(150,60),(168,59),(145,46),(135,34),(119,22),(108,1),(100,9),(95,22),(81,8),(70,23),(57,25),(47,13),(35,29),(24,39),(15,41),(10,36)],
        [(113,-22),(121,-14),(135,-12),(142,-11),(153,-25),(146,-39),(129,-34),(115,-34)],
        [(-54,60),(-43,60),(-20,75),(-36,83),(-58,80),(-65,68)],
        [(46,-13),(50,-16),(48,-25),(44,-24)],
    ]
    for index, outline in enumerate(outlines):
        polygon = [Vector((lon, lat, 0)) for lon, lat in outline]
        vertices, faces = [], []
        def patch(a, b, c):
            if max((a-b).length, (b-c).length, (c-a).length) > .36:
                ab = centre + ((a+b)*.5-centre).normalized()*2.18
                bc = centre + ((b+c)*.5-centre).normalized()*2.18
                ca = centre + ((c+a)*.5-centre).normalized()*2.18
                for triangle in ((a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca)):
                    patch(*triangle)
                return
            start = len(vertices)
            vertices.extend((tuple(a),tuple(b),tuple(c)))
            face = (start,start+1,start+2)
            if (b-a).cross(c-a).dot(a-centre) < 0:
                face = tuple(reversed(face))
            faces.append(face)
        for triangle in tessellate_polygon([polygon]):
            points = [polygon[v] if isinstance(v,int) else v for v in triangle]
            patch(*(surface(v.x,v.y) for v in points))
        land = mesh('Earth_Continent_' + str(index), vertices, faces, 'Glow_Cyan', globe)
        for face in land.data.polygons:
            face.use_smooth = True
        pipe('Earth_Coastline', [surface(lon,lat,2.195) for lon,lat in outline], .014,
             'Glow_Cyan', globe, closed=True)
    for latitude in (-60,-30,0,30,60):
        a = math.radians(latitude)
        ring('Earth_Latitude', (0,6.4+2.17*math.sin(a),3), 2.17*math.cos(a),
             'Glow_Cyan', globe, thickness=.009, segments=64)
    for longitude in range(0,180,30):
        a = math.radians(longitude)
        ring('Earth_Longitude', GLOBE_CENTER, 2.17, 'Glow_Cyan', globe,
             normal=(math.cos(a),0,math.sin(a)), thickness=.009, segments=64)
    for name, normal in (('Orbit_Ring_A',(.3,1,.6)),('Orbit_Ring_B',(1,.35,-.4))):
        ob = ring(name, GLOBE_CENTER, 2.42, 'Glow_Cyan', globe,
                  normal=normal, thickness=.025, segments=64)
        ob['orbit'] = name
    for lon, lat in ((-55,25),(35,10)):
        p = surface(lon,lat,2.23)
        ring('Earth_Target_Reticle', p, .16, 'Glow_Cyan', globe,
             normal=p-centre, thickness=.022, segments=20)
    beam = lathe('Earth_Projection_Beam',(0,0,3),[(1.2,.35),(4.4,1.4)],
                 'Glow_Cyan',globe,segments=48)
    uv = beam.data.uv_layers.new(name='UVMap')
    for face in beam.data.polygons:
        face.use_smooth = True
        for index in face.loop_indices:
            p = beam.data.vertices[beam.data.loops[index].vertex_index].co
            uv.data[index].uv = (.5+math.atan2(-p.y-3,p.x)/(2*math.pi),(p.z-1.2)/3.2)
        assert Vector((face.center.x,face.center.y+3,0)).dot(face.normal)>0
    # Source animation and exported VFX tags share the same centre and category values.
    from mathutils import Matrix
    centre_blender = Vector(xyz(*GLOBE_CENTER))
    for ob in list(scene.objects):
        if ob.parent != globe:
            continue
        role = 0 if ob.name.startswith('Earth_Holo_Ocean') else 1
        if ob.name.startswith(('Earth_Latitude','Earth_Longitude','Earth_Target')):
            role = 2
        if ob.get('orbit'):
            role = 3
        if ob.name.startswith('Earth_Projection'):
            role = 4
        ob['holo_role'] = role
        ob.color = (1,role/4,0,1)
        if role < 4:
            world = ob.matrix_world.copy()
            ob.data.transform(Matrix.Translation(-centre_blender) @ world)
            ob.matrix_world = Matrix.Translation(centre_blender)
            if role < 3:
                ob.driver_add('rotation_euler',2).driver.expression = '0.22*(frame-1)/30'
                base_z = ob.location.z
                ob.driver_add('location',2).driver.expression = f'{base_z}+0.06*sin((frame-1)/30*1.4)'
            else:
                direction = -1 if ob.name.startswith('Orbit_Ring_A') else 1
                ob.driver_add('rotation_euler',2).driver.expression = f'{direction}*2*pi*(frame-1)/120'
    configure_hologram_preview()


def configure_hologram_preview():
    """Cycles equivalent of the runtime URP hologram, driven by frame/30."""
    mat = mats['Glow_Cyan']
    mat.surface_render_method = 'DITHERED'
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    base = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    output = next(n for n in nodes if n.type == 'OUTPUT_MATERIAL')
    info = nodes.new('ShaderNodeObjectInfo')
    split = nodes.new('ShaderNodeSeparateColor')
    links.new(info.outputs['Color'],split.inputs['Color'])
    def math_node(operation, a=None, b=None):
        node = nodes.new('ShaderNodeMath')
        node.operation = operation
        for index,value in enumerate((a,b)):
            if value is None:
                continue
            if isinstance(value,(float,int)):
                node.inputs[index].default_value = value
            else:
                links.new(value,node.inputs[index])
        return node
    ocean = math_node('LESS_THAN',split.outputs['Green'],.125)
    wire = math_node('GREATER_THAN',split.outputs['Green'],.375)
    fresnel = nodes.new('ShaderNodeFresnel')
    fresnel.inputs['IOR'].default_value = 1.35
    rim = math_node('MULTIPLY',fresnel.outputs[0],.5)
    water_alpha = math_node('ADD',rim.outputs[0],.06)
    mix = nodes.new('ShaderNodeMixRGB')
    links.new(ocean.outputs[0],mix.inputs[0])
    mix.inputs[1].default_value = (.55,.55,.55,1)
    links.new(water_alpha.outputs[0],mix.inputs[2])
    mix_wire = nodes.new('ShaderNodeMixRGB')
    links.new(wire.outputs[0],mix_wire.inputs[0])
    links.new(mix.outputs[0],mix_wire.inputs[1])
    mix_wire.inputs[2].default_value = (.85,.85,.85,1)
    geometry = nodes.new('ShaderNodeNewGeometry')
    wave = nodes.new('ShaderNodeTexWave')
    wave.wave_type = 'BANDS'
    wave.bands_direction = 'Z'
    wave.inputs['Scale'].default_value = 7
    links.new(geometry.outputs['Position'],wave.inputs['Vector'])
    wave.inputs['Phase Offset'].driver_add('default_value').driver.expression = '(frame-1)/30*1.2'
    scan = math_node('MULTIPLY_ADD',wave.outputs['Fac'],.2)
    scan.inputs[2].default_value = .8
    alpha = math_node('MULTIPLY',mix_wire.outputs[0],scan.outputs[0])
    # Beam is a continuous soft light field, with no wire or scan-line stripes.
    beam_class = math_node('GREATER_THAN',split.outputs['Green'],.875)
    ndv = nodes.new('ShaderNodeVectorMath')
    ndv.operation = 'DOT_PRODUCT'
    links.new(geometry.outputs['Normal'],ndv.inputs[0])
    links.new(geometry.outputs['Incoming'],ndv.inputs[1])
    soft = math_node('POWER',math_node('ABSOLUTE',ndv.outputs['Value']).outputs[0],1.6)
    beam_alpha = math_node('MULTIPLY',soft.outputs[0],.28)
    beam_mix = nodes.new('ShaderNodeMixRGB')
    links.new(beam_class.outputs[0],beam_mix.inputs[0])
    links.new(alpha.outputs[0],beam_mix.inputs[1])
    links.new(beam_alpha.outputs[0],beam_mix.inputs[2])
    front = math_node('SUBTRACT',1,geometry.outputs['Backfacing'])
    alpha_front = math_node('MULTIPLY',beam_mix.outputs[0],front.outputs[0])
    emission = nodes.new('ShaderNodeEmission')
    emission.inputs['Color'].default_value = mat.diffuse_color
    emission.inputs['Strength'].default_value = 1.15
    transparent = nodes.new('ShaderNodeBsdfTransparent')
    holo = nodes.new('ShaderNodeMixShader')
    links.new(alpha_front.outputs[0],holo.inputs[0])
    links.new(transparent.outputs[0],holo.inputs[1])
    links.new(emission.outputs[0],holo.inputs[2])
    final = nodes.new('ShaderNodeMixShader')
    links.new(split.outputs['Red'],final.inputs[0])
    links.new(base.outputs[0],final.inputs[1])
    links.new(holo.outputs[0],final.inputs[2])
    links.new(final.outputs[0],output.inputs['Surface'])


def build_instrument(section,parent):
    """A cast console housing with a recessed glass face, selector and guarded paddle."""
    angle=section*math.pi/4
    def world(u,v,h):
        radius=3-v
        return (radius*math.sin(angle)+u*math.cos(angle),2.025+.36*v+h,
                3-radius*math.cos(angle)+u*math.sin(angle))
    def casting(name,loops,slots):
        n=len(loops[0])
        pts=[world(*p) for loop in loops for p in loop]
        faces=[tuple(range(n))]
        indices=[0]
        for k in range(len(loops)-1):
            for j in range(n):
                a=k*n+j
                b=k*n+(j+1)%n
                faces.append((a,b,b+n,a+n))
                indices.append(k)
        faces.append(tuple(range(len(pts)-n,len(pts))))
        indices.append(len(slots)-1)
        ob=solid_mesh(name,pts,faces,slots[0],parent)
        for mat in slots[1:]:
            ob.data.materials.append(mats[mat])
        for f,i in zip(ob.data.polygons,indices):
            f.material_index=i
        return ob
    def rim(contour,height):
        return [(x,y,height) for x,y in contour]
    # Angular nacelle follows the wedge between neighboring operators.
    shell_shape=[(-.88,-.33),(.89,-.33),(1.00,-.20),(.89,.22),
                 (.77,.35),(-.69,.35),(-.86,.25),(-1.0,-.18)]
    glass=[(-.76,-.173),(.232,-.173),(.342,-.08),(.342,.139),
           (.251,.224),(-.665,.224),(-.775,.157),(-.805,-.095)]
    def scaled(shape,s,cx=0,cy=0):
        return [(cx+(x-cx)*s,cy+(y-cy)*s) for x,y in shape]
    casting('Nav_Cast_Instrument_Pod',[rim(scaled(shell_shape,.93),-.13),rim(shell_shape,.037),
            rim(scaled(shell_shape,.964),.082),rim(scaled(glass,1.085,-.23,.02),.082),
            rim(glass,.060)],['MetalDark','Metal','Metal','MetalDark','Screen'])
    # Screen graphics are thin polygon ribbons with shared corner vertices.
    def trace(name,path,width,mat='Glow_Cyan',level=.062):
        points=[Vector(p) for p in path]
        normals=[]
        for a,b in zip(points,points[1:]):
            d=(b-a).normalized()
            normals.append(Vector((-d.y,d.x)))
        verts=[]
        for i,p in enumerate(points):
            a,b=normals[max(0,i-1)],normals[min(i,len(normals)-1)]
            offset=(a+b)*(.5*width/(1+a.dot(b)))
            for q in (p+offset,p-offset):
                verts.append(world(q.x,q.y,level))
        ob=mesh(name,verts,[(j,j+2,j+3,j+1) for j in range(0,len(verts)-2,2)],mat,parent)
        if ob.data.polygons[0].normal.z < 0:
            ob.data.flip_normals()
    def arc(name,cx,cy,r,start,end,width,mat='Glow_Cyan',level=.062):
        path=[(cx+r*math.cos(t),cy+r*math.sin(t)) for t in
              [math.radians(start+(end-start)*i/16) for i in range(17)]]
        trace(name,path,width,mat,level)
    phase=(section%3)*24
    arc('Nav_Target_Sweep',-.48,.03,.126,-142+phase,132+phase,.012)
    arc('Nav_Target_Lock',-.48,.03,.094,155,255,.009,'Metal')
    trace('Nav_Heading_Cursor',[(-.519,.006),(-.466,.076),(-.437,.012),(-.479,.032)],.010,'Sign')
    trace('Nav_Telemetry_Plot',[(-.24,-.02),(-.17,-.02),(-.127,.054),
          (-.063,-.064),(.014,.079+section%3*.014),(.064,.005),(.211,.005)],.012)
    for j in range(7):
        trace('Nav_Graduation',[(-.24+j*.072,-.122),(-.24+j*.072,-.095 if j%3==0 else -.107)],.010,'Metal')
    for j in range(3):
        trace('Nav_Signal',[(-.23+j*.055,.132),(-.205+j*.055,.132)],.017,'Glow_Cyan' if j<2 else 'Metal')
    def wheel(r,z,flute=0):
        return [(.57+(r-flute*(j%2))*math.cos(j*math.tau/32),
                 .083+(r-flute*(j%2))*math.sin(j*math.tau/32),z) for j in range(32)]
    casting('Nav_Fluted_Selector',[wheel(.125,.082),wheel(.134,.107),wheel(.105,.12),
            wheel(.109,.171,.009),wheel(.089,.183)],['MetalDark','Metal','MetalDark','Metal','MetalDark'])
    trace('Selector_Index',[(.585,.105),(.615,.141)],.014,'Sign',.185)
    arc('Nav_Dial_Scale',.57,.083,.159,-25,192,.013,'Glow_Cyan',.084)
    paddle=[(.402,-.264),(.676,-.264),(.721,-.217),(.697,-.114),
            (.443,-.114),(.399,-.157)]
    casting('Nav_Confirm_Paddle',[rim(paddle,.082),rim(paddle,.105),
            rim(scaled(paddle,.85,.56,-.19),.138)],['MetalDark','Paint_Yellow','Paint_Yellow'])
    for u in (.36,.751):
        guard=[(u-.019,-.275),(u+.019,-.275),(u+.022,-.138),(u,-.106),(u-.022,-.138)]
        casting('Nav_Switch_Guard',[rim(guard,.082),rim(guard,.148)],['MetalDark','Metal'])
    # Directional tally marks along the operator lip, outside the screen.
    for j in range(3):
        u=-.70+j*.115
        trace('Nav_Lip_Index',[(u,-.258),(u+.037,-.212),(u+.084,-.212)],.014,
              'Paint_Yellow' if j==section%3 else 'MetalDark',.084)


def requested_layout_details():
    from mathutils import Matrix
    # A console in front of the projector: the operator looks past its controls at Earth.
    centre = Vector(xyz(0,0,3))
    scale = Matrix.Diagonal((1.3,1.3,1.2,1))
    transform = Matrix.Translation(centre) @ scale @ Matrix.Translation(-centre)
    for ob in scene.objects:
        if ob.parent == projector:
            ob.matrix_world = transform @ ob.matrix_world
        if ob.name.startswith('Mission_Floor_Inlay'):
            ob.matrix_world = Matrix.Translation(centre) @ Matrix.Diagonal((1.3,1.3,1,1)) @ Matrix.Translation(-centre) @ ob.matrix_world
    body = lathe('Command_Annular_Chassis',(0,0,3),
                 [(.1,2.6),(.1,3.2),(.25,3.42),(1.65,3.42),(1.84,3.5),
                  (2.2,2.5),(2.05,2.44),(.1,2.44),(.1,2.6)],
                 'MetalDark',projector,segments=64)
    for face in body.data.polygons:
        face.use_smooth = True
    ring('Command_Outer_Grab_Rail',(0,1.86,3),3.49,'Metal',projector,thickness=.055,segments=64)
    ring('Command_Inner_Cyan_Rim',(0,2.2,3),2.5,'Glow_Cyan',projector,thickness=.04,segments=64)
    for section in range(8):
        build_instrument(section,projector)
    # Screen is blank black glass; the actual game image will be assigned later.
    remove_names(*(ob.name for ob in list(scene.objects)
                   if ob.name.startswith(('Screen_Robot_','Screen_Limb_','Screen_Status_'))))
    # Full-frame UVs and a dedicated renderer let a RenderTexture target only the TV.
    screen = scene.objects['Terminal_Screen']
    screen['display'] = True
    uv = screen.data.uv_layers.active or screen.data.uv_layers.new(name='UVMap')
    for loop in screen.data.loops:
        p = screen.matrix_world @ screen.data.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = ((p.y+3.8)/7.6,(p.z-2.15)/4.7)
    # Shop and WC are openings in an internal wall, inside the original closed shell.
    for x0,x1,opening in ((-17.6,-6.5,(-15,-9)),(11.5,17.6,(12.5,15.5))):
        a,b = opening
        for left,right in ((x0,a),(b,x1)):
            box('Recess_Wall_Pier',((left+right)/2,7,8.6),(right-left,.4,14),'Metal',shell)
        box('Recess_Upper_Wall',((a+b)/2,9.5,8.6),(b-a,.4,9),'Metal',shell)
        box('Recess_Upper_Inset',((a+b)/2,9.7,8.37),(b-a-.45,.06,6.5),'MetalDark',shell)
        for height in (5.25,9.4,13.1):
            box('Recess_Facade_Trim',((x0+x1)/2,height,8.32),(x1-x0,.12,.16),'Metal',shell)
        box('Recess_Facade_Light',((a+b)/2,9.4,8.24),(b-a-.6,.05,.08),'Glow_Cyan',shell)
        for edge in (x0,x1):
            box('Recess_Side_Return',(edge,7,10.1),(.16,3,14),'MetalDark',shell)
        box('Recess_Header_Reveal',((a+b)/2,5.03,8.36),(b-a+.2,.12,.18),'MetalDark',shell)
        for edge in (a,b):
            box('Recess_Vertical_Frame',(edge,2.5,8.36),(.15,.12,5),'MetalDark',shell)
    remove_names(*(ob.name for ob in list(scene.objects)
                   if ob.name.startswith(('Awning_Stripe','Awning_Valance','Shop_Post'))))
    shop.location.y -= 1.08
    bpy.context.view_layer.update()
    for name, pos in (('Shop_Sign',(-12,5.35,8.3)),('SHOP_Label',(-12,5.35,8.23))):
        scene.objects[name].location = Vector(xyz(*pos))-shop.location
    for x in (-14.9,-9.1):
        box('Shop_Recess_Return',(x,2.5,10),(.2,3.2,5),'MetalDark',shop)
    box('Shop_Recess_Ceiling',(-12,5,10.25),(5.8,2.7,.14),'MetalDark',shop)
    box('Shop_Recess_Back',(-12,2.5,11.52),(5.8,.12,5),'Metal',shop)
    box('Shop_Shutter_Housing',(-12,5.1,8.56),(6,.3,.35),'MetalDark',shop)
    # Preview is open. Separate Shop FBX carries a one-second upward-opening clip.
    for i in range(16):
        ob = box('Shop_Shutter_Slat',(-12,5.02+i*.13,8.54),(5.7,.09,.12),'Metal',shop)
        ob['lift'] = True
    ob = box('Shop_Shutter_Lower_Rail',(-12,4.98,8.54),(5.7,.14,.16),'MetalDark',shop)
    ob['lift'] = True


def full_details():
    """Large readable forms first; detail is geometry with the nine shared materials."""
    # Floor is at y=0; no slab below the exported room's bottom-centre pivot.
    remove_names('Floor_36x24')
    mesh('Floor_36x24', [(-18, 0, -12), (18, 0, -12), (18, 0, 12), (-18, 0, 12)],
         [(0, 3, 2, 1)], 'Floor', shell)
    for x in (-12, -6, 0, 6, 12):
        box('Floor_Panel_Seam', (x, .003, 0), (.026, 23.2, .006), 'MetalDark', shell)
    for z in (-6, 0, 6):
        box('Floor_Panel_Seam', (0, .003, z), (35.2, .026, .006), 'MetalDark', shell)
    for x in (-16.7, 16.7):
        for z in (-6, 0, 6):
            box('Floor_Service_Grate', (x, .015, z), (.75, 1.7, .03), 'MetalDark', shell)
            for offset in (-.5, -.25, 0, .25, .5):
                box('Grate_Slat', (x, .035, z + offset), (.62, .065, .025), 'Metal', shell)
    for radius in (2.45, 2.7):
        ring('Mission_Floor_Inlay', (0, .03, 3), radius, 'Glow_Cyan', shell,
             thickness=.023, segments=48)
    # Tagged wall pieces disappear together only in the cutaway render.
    for side in ('front', 'back', 'left', 'right'):
        wall_details[side] = []
        along_x = side in ('front', 'back')
        axis = (-15, -9, -3, 3, 9, 15) if along_x else (-9, -3, 3, 9)
        for horizontal in axis:
            for height in (3.1, 9.8):
                if along_x:
                    pos = (horizontal, height, -11.53 if side == 'front' else 11.53)
                    size = (5.7, .12, 5.9)
                else:
                    pos = (-17.53 if side == 'left' else 17.53, height, horizontal)
                    size = (.12, 5.7, 5.9)
                wall_details[side].append(box('Wall_Inset_Panel', pos, size, 'Metal', shell))
        # Base trim, bright high rail and a clear darker reveal between panels.
        for height, mat, thickness in ((.27, 'MetalDark', .35), (6.5, 'MetalDark', .18), (12.95, 'Metal', .25)):
            if not along_x and height == 12.95:
                # End the rail flush against each haunch instead of piercing its face.
                x = -17.42 if side == 'left' else 17.42
                for a,b in ((-11.55,-7.24),(-6.76,-.24),(.24,6.76),(7.24,11.55)):
                    wall_details[side].append(box('Wall_Trim',(x,height,(a+b)/2),
                                                  (.18,b-a,thickness),mat,shell))
                continue
            if along_x:
                pos, size = (0, height, -11.42 if side == 'front' else 11.42), (35.2, .18, thickness)
            else:
                pos, size = (-17.42 if side == 'left' else 17.42, height, 0), (.18, 23.1, thickness)
            wall_details[side].append(box('Wall_Trim', pos, size, mat, shell))
    # A closed 8m door on the front wall, no opening or missing collision surface.
    remove_names('Entrance_Closed_8m')
    for x in (-3.02, 3.02):
        wall_details['front'].append(box('Door_Leaf_Closed', (x, 4, -11.3), (5.94, .3, 8), 'MetalDark', shell))
        wall_details['front'].append(box('Door_Armour_Panel', (x, 4.1, -11.1), (5.45, .16, 6.9), 'Metal', shell))
        for height in (1.4, 6.9):
            wall_details['front'].append(box('Door_Cross_Rib', (x, height, -10.98), (5.5, .12, .2), 'MetalDark', shell))
    for x in (-6.25, 6.25):
        wall_details['front'].append(box('Door_Jamb', (x, 4.3, -11.12), (.4, .7, 8.6), 'MetalDark', shell))
        wall_details['front'].append(box('Door_Ready_Lamp', (x, 5, -10.72), (.13, .05, 2.1), 'Glow_Cyan', shell))
    wall_details['front'].append(box('Door_Header', (0, 8.45, -11.12), (12.9, .7, .4), 'MetalDark', shell))
    hazard_strip(shell, -6, 6, -10.95, -10.55)
    for lamp in list(ceiling):
        if lamp.name.startswith('Ceiling_Light'):
            ceiling.remove(lamp)
            remove_names(lamp.name)
    for z in (-7, 0, 7):
        for x in (-12, -4, 4, 12):
            ceiling.append(box('Ceiling_Fixture_Housing', (x, 13.18, z), (2.7, .9, .24), 'Metal', shell))
            ceiling.append(box('Ceiling_Fixture_Diffuser', (x, 13.03, z), (2.3, .55, .06), 'Sign', shell))
        for side in (-1,1):
            # Tapered structural haunch transfers the crossbeam load into the wall.
            outline=[(side*x,h) for x,h in ((13.85,13.30),(17.6,13.30),
                     (17.6,11.85),(17.15,11.85),(16.75,12.38),(14.35,13.02))]
            ceiling.append(profile_solid('Beam_End_Haunch',outline,z-.24,z+.24,'Metal',shell))
    # Projector's stepped housing, luminous annuli, lens and eight rim vents.
    ring('Projector_Lens_Rim', (0, .94, 3), 1.43, 'MetalDark', projector, thickness=.055)
    ring('Projector_Cyan_Annulus', (0, .79, 3), 1.77, 'Glow_Cyan', projector, thickness=.045)
    cylinder('Projector_Lens_Inset', (0, .995, 3), .72, .01, 'Screen', projector, 32)
    for i in range(12):
        angle = i * 2 * math.pi / 12
        x, z = 1.86 * math.cos(angle), 3 + 1.86 * math.sin(angle)
        vent = box('Projector_Rim_Vent', (x, .39, z), (.37, .06, .17), 'MetalDark', projector)
        vent.rotation_euler.z = -angle - math.pi / 2
        bpy.context.view_layer.objects.active = vent
        vent.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        vent.select_set(False)
        cylinder('Projector_Top_Fastener', (1.65 * math.cos(angle), .87, 3 + 1.65 * math.sin(angle)), .055, .035, 'Paint_Yellow', projector, 6)
    # The full hologram uses open luminous geometry, avoiding a Unity-only alpha shader.
    remove_names('Globe_Blockout', 'Beam_Blockout')
    glow_shader = next(n for n in mats['Glow_Cyan'].node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    for link in list(glow_shader.inputs['Alpha'].links):
        mats['Glow_Cyan'].node_tree.links.remove(link)
    glow_shader.inputs['Alpha'].default_value = 1
    for latitude in (-60, -30, 0, 30, 60):
        angle = math.radians(latitude)
        ring('Globe_Latitude', (0, 5.5 + 1.34 * math.sin(angle), 3),
             1.34 * math.cos(angle), 'Glow_Cyan', globe, thickness=.012)
    for longitude in range(0, 180, 30):
        a = math.radians(longitude)
        ring('Globe_Longitude', (0, 5.5, 3), 1.34, 'Glow_Cyan', globe,
             normal=(math.cos(a), 0, math.sin(a)), thickness=.012)
    def globe_point(lon, lat, radius=1.37):
        lon, lat = math.radians(lon), math.radians(lat)
        return (radius * math.cos(lat) * math.sin(lon), 5.5 + radius * math.sin(lat),
                3 - radius * math.cos(lat) * math.cos(lon))
    continents = [
        [(-110, 55), (-85, 65), (-50, 48), (-63, 28), (-82, 12), (-92, 30), (-120, 40)],
        [(-78, 10), (-48, -3), (-38, -15), (-62, -52), (-73, -28)],
        [(-15, 33), (13, 38), (42, 13), (32, -8), (17, -34), (3, -17), (-16, 7)],
        [(0, 45), (30, 65), (80, 55), (125, 47), (118, 15), (93, 5), (75, 27), (38, 34)],
        [(112, -13), (145, -15), (153, -30), (130, -40), (114, -29)],
    ]
    for points in continents:
        pipe('Globe_Continent_Outline', [globe_point(*p) for p in points], .034, 'Glow_Cyan', globe, closed=True)
    for longitude, latitude in ((-55, 25), (45, -12)):
        p = globe_point(longitude, latitude, 1.41)
        normal = (p[0], p[1] - 5.5, p[2] - 3)
        ring('Globe_Target_Reticle', p, .13, 'Glow_Cyan', globe, normal=normal, thickness=.022, segments=16)
    for name, normal in (('Orbit_Ring_A', (.3, 1, .6)), ('Orbit_Ring_B', (1, .35, -.4))):
        ob = ring(name, (0, 5.5, 3), 1.46, 'Glow_Cyan', globe, normal=normal, thickness=.025, segments=64)
        ob['orbit'] = name
    for i in range(12):
        a = 2 * math.pi * i / 12
        pipe('Hologram_Projection_Ray', [(.22 * math.cos(a), 1.01, 3 + .22 * math.sin(a)),
                                      (1.02 * math.cos(a), 4.05, 3 + 1.02 * math.sin(a))],
             .016, 'Glow_Cyan', globe)
    ring('Hologram_Beam_Top', (0, 4.05, 3), 1.02, 'Glow_Cyan', globe, thickness=.015)
    # The right terminal keeps the four limbs visibly separated.
    for tag in ('Head', 'Body', 'Arm_A', 'Arm_B', 'Leg_A', 'Leg_B'):
        remove_names('Diagram_' + tag)
    for z in (-3.78, 3.78):
        box('Terminal_Frame_Vertical', (16.34, 4.5, z), (.18, .2, 4.9), 'MetalDark', terminal)
    for height in (2.05, 6.89):
        box('Terminal_Frame_Horizontal', (16.34, height, 0), (.18, 7.7, .16), 'MetalDark', terminal)
    for tag, y, z, depth, height in (
        ('Head', 6.1, 0, .65, .55), ('Torso', 5.0, 0, 1.1, 1.35),
        ('Left_Arm', 4.95, -1.55, .72, 1.65), ('Right_Arm', 4.95, 1.55, .72, 1.65),
        ('Left_Leg', 3.15, -.78, .72, 1.35), ('Right_Leg', 3.15, .78, .72, 1.35),
    ):
        box('Screen_Robot_' + tag, (16.4, y, z), (.1, depth, height), 'MetalDark', terminal)
        if 'Arm' in tag or 'Leg' in tag:
            box('Screen_Limb_Highlight', (16.33, y + height * .23, z), (.035, depth * .72, .16), 'Glow_Cyan', terminal)
    for z in (-2.5, 2.5):
        for height in (3.2, 5.2):
            box('Screen_Status_Bar', (16.39, height, z), (.05, .9, .08), 'Sign', terminal)
            box('Screen_Status_Bar', (16.39, height - .2, z), (.05, .6, .045), 'Glow_Cyan', terminal)
    for z in (-1.8, -.6, .6, 1.8):
        cylinder('Console_Selection_Key', (14.55, 1.23, z), .18, .06, 'Paint_Yellow' if z < 0 else 'Glow_Cyan', terminal, 8)
        box('Console_Readout', (14.8, 1.225, z), (.38, .5, .025), 'Screen', terminal)
    for z in (-2.35, 2.35):
        box('Console_Side_Trim', (14.6, .68, z), (1.2, .12, 1), 'Metal', terminal)
    remove_names('Sofa_Base', 'Sofa_Seat', 'Sofa_Back_Facing_PositiveX', 'Lounge_Low_Table', 'Lounge_Rug',
                 *(ob.name for ob in list(scene.objects) if ob.name.startswith('Sofa_Arm')))
    build_bench()
    box('Lounge_Rug', (-11.8, .018, 0), (5.2, 7, .036), 'Fabric_Red', sofa)
    for z in (-3.3, 3.3):
        box('Rug_Border', (-11.8, .039, z), (4.95, .12, .008), 'MetalDark', sofa)
    for x in (-14.2, -9.4):
        box('Rug_Border', (x, .039, 0), (.12, 6.6, .008), 'MetalDark', sofa)
    box('Lounge_Table_Top', (-10.45, .73, 0), (1.5, 3.4, .14), 'Wood', sofa)
    for x in (-10.98, -9.92):
        for z in (-1.4, 1.4):
            box('Lounge_Table_Leg', (x, .33, z), (.14, .14, .66), 'MetalDark', sofa)
    # Bay has a catwalk, tubular rails, braces and painted hazard blocks.
    remove_names('Bay_Warning_Block')
    hazard_strip(bay, -4, 4, 8.15, 8.7, y=.11)
    for x in (-4.5, 4.5):
        box('Bay_Pillar_Armour', (x, 6, 8.44), (.65, .15, 10.9), 'MetalDark', bay)
        for height in (1, 4, 10.4):
            box('Bay_Pillar_Warning', (x, height, 8.33), (.72, .05, .26), 'Paint_Yellow', bay)
        box('Bay_Base_Shoe', (x, .3, 9.4), (.98, 2, .6), 'MetalDark', bay)
        end = x - math.copysign(.8, x)
        rod('Bay_Service_Brace', (x, 6.7, 10), (end, 5.7, 10), .22, 'Metal', bay)
    for x in (-3.75, -2.25, -.75, .75, 2.25, 3.75):
        rod('Catwalk_Stanchion', (x, 8.7, 10.52), (x, 9.6, 10.52), .075, 'Metal', bay)
    for height in (9.05, 9.6):
        pipe('Catwalk_Railing', [(-3.9, height, 10.52), (3.9, height, 10.52)], .045, 'Paint_Yellow', bay)
    for x in (-3, -2, -1, 0, 1, 2, 3):
        box('Catwalk_Deck_Slat', (x, 8.695, 11), (.065, .85, .04), 'MetalDark', bay)
    # Shop sells movesets. Its rear standing space stays empty for the future keeper.
    remove_names('Shop_Awning')
    for i in range(8):
        x0, x1 = -15 + .75 * i, -15 + .75 * (i + 1)
        points = [(x0, 4.5, 7.5), (x1, 4.5, 7.5), (x1, 5, 10.5), (x0, 5, 10.5),
                  (x0, 4.38, 7.5), (x1, 4.38, 7.5), (x1, 4.88, 10.5), (x0, 4.88, 10.5)]
        mesh('Awning_Stripe', points, [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1),
                                      (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)],
             'Fabric_Red' if i % 2 == 0 else 'Sign', shop)
        box('Awning_Valance', ((x0 + x1) / 2, 4.24, 7.53), (.74, .06, .28),
            'Fabric_Red' if i % 2 == 0 else 'Sign', shop)
    box('Shop_Countertop', (-12, 2.7, 7.9), (6, .8, .16), 'Wood', shop)
    box('Shop_Kickplate', (-12, .2, 7.45), (5.9, .08, .3), 'MetalDark', shop)
    for x in (-13.98, -12, -10.02):
        box('Shop_Recess_Panel', (x, 1.4, 7.46), (1.78, .065, 1.9), 'MetalDark', shop)
        box('Shop_Wood_Inlay', (x, 1.4, 7.4), (1.58, .06, 1.7), 'Wood', shop)
    sign('MOVESETS', (-12, 1.45, 7.35), .34, shop)
    remove_names('WC_Door_Ajar_Blockout', 'WC_Bowl_Blockout', 'WC_Tank_Blockout')
    box('WC_Fixed_Leaf',(14,2.5,8.53),(2.94,.16,4.98),'MetalDark',wc)
    profile_solid('WC_Pressed_Panel', [(12.67,.24),(15.33,.24),(15.33,3.75),
                  (15.05,4.03),(12.67,4.03)],8.38,8.45,'Metal',wc)
    box('WC_Kick_Plate',(14,.57,8.36),(2.42,.04,.48),'MetalDark',wc)
    box('WC_Latch_Plate',(14.99,2.16,8.35),(.20,.06,.55),'MetalDark',wc)
    box('WC_Lever',(14.86,2.21,8.29),(.36,.08,.075),'Paint_Yellow',wc)
    for x in (12.55,15.45):
        box('WC_Jamb',(x,2.5,8.36),(.12,.16,5),'MetalDark',wc)
    # Coffee machine has a real tray, spouts, cups and readable illuminated controls.
    box('Coffee_Worktop', (8, 2.21, 10.5), (3, 1.5, .12), 'Wood', coffee)
    box('Coffee_Machine_Fascia', (8, 2.75, 10.26), (1.1, .08, .65), 'Metal', coffee)
    box('Coffee_Readout', (8, 2.91, 10.2), (.3, .03, .18), 'Screen', coffee)
    box('Coffee_Drip_Tray', (8, 2.3, 10.02), (1.1, .5, .08), 'MetalDark', coffee)
    for x in (7.62, 7.8, 8, 8.2, 8.38):
        box('Coffee_Tray_Slat', (x, 2.35, 10.02), (.045, .4, .025), 'Metal', coffee)
    for x in (7.75, 8.25):
        box('Coffee_Brew_Head',(x,2.83,10.12),(.29,.28,.15),'Metal',coffee)
        cylinder('Coffee_Nozzle',(x,2.725,10.025),.042,.06,'MetalDark',coffee,12)
        build_cup(x)
    for x in (7.7, 8.3):
        box('Coffee_Counter_Inset', (x, 1.15, 9.72), (.95, .06, 1.55), 'MetalDark', coffee)
    # Real triangular flags follow a sagging cord. No rectangular stand-in flags remain.
    remove_names(*(ob.name for ob in list(scene.objects) if ob.name.startswith('Flag_Blockout')))
    scene.objects['Lobby_Plaque'].location = Vector(xyz(0, 12.5, 9.34)) - bunting.location
    scene.objects['Lobby_Plaque'].dimensions = (6, .08, 1)
    scene.objects['LOBBY_Label'].location = Vector(xyz(0, 12.5, 9.292)) - bunting.location
    cord = []
    for i in range(31):
        x = -14.975 + 29.95 * i / 30
        cord.append((x, 12.97 - .24 * (1 - (x / 14.975) ** 2), 9.34))
    pipe('Bunting_Sagging_Cord', cord, .018, 'MetalDark', bunting)
    for x in (-14.975, 14.975):
        ceiling.append(rod('Bunting_Ceiling_Hook', (x, 13, 9.34), (x, 13.65, 9.34), .08, 'MetalDark', shell))
    for i, x in enumerate((-14.2, -12.3, -10.4, -8.5, -6.6, -4.7, 4.7, 6.6, 8.5, 10.4, 12.3, 14.2)):
        y = 12.97 - .24 * (1 - (x / 14.975) ** 2)
        points = [(x - .65, y, 9.32), (x + .65, y, 9.32), (x, y - .65, 9.32),
                  (x - .65, y, 9.345), (x + .65, y, 9.345), (x, y - .65, 9.345)]
        mesh('Bunting_Triangular_Flag', points, [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)],
             ('Fabric_Red', 'Paint_Yellow', 'Sign')[i % 3], bunting)
    # Two requested crate sizes share one asset file, with individually named children.
    for name, size in (('Crate_1p5', 1.5), ('Crate_1', 1)):
        core = scene.objects[name]
        core.dimensions = (size - .16,) * 3
        core.data.materials.clear()
        core.data.materials.append(mats['Metal'])
        bpy.context.view_layer.objects.active = core
        core.select_set(True)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        core.select_set(False)
    for center, size in (((-16, 0, -9), 1.5), ((-14.5, 0, -9), 1)):
        x, _, z = center
        half = size / 2
        for sx in (-1, 1):
            for sz in (-1, 1):
                box('Crate_Corner_Frame', (x + sx * (half - .07), half, z + sz * (half - .07)),
                    (.14, .14, size), 'MetalDark', crates)
        for height in (.1, size - .1):
            box('Crate_Front_Rail', (x, height, z - half + .04), (size, .08, .12), 'MetalDark', crates)
            box('Crate_Back_Rail', (x, height, z + half - .04), (size, .08, .12), 'MetalDark', crates)
        box('Crate_Recessed_Front', (x, half, z - half + .042), (size * .7, .035, size * .6), 'MetalDark', crates)
        box('Crate_Yellow_Band', (x, size * .7, z - half + .02), (size * .92, .025, .13), 'Paint_Yellow', crates)
        box('Crate_Latch', (x, half, z - half + .03), (.16, .06, .2), 'Metal', crates)
    bpy.context.view_layer.update()
    for ob in scene.objects:
        if ob.parent == crates and ob.type == 'MESH':
            points = [ob.matrix_world @ Vector(corner) for corner in ob.bound_box]
            ob['variant'] = 'Crate_1p5' if sum(p.x for p in points) / len(points) < -15.1 else 'Crate_1'
    build_earth()
    requested_layout_details()


def area(name, pos, energy, size, target):
    light = bpy.data.lights.new(name, 'AREA')
    light.energy = energy
    light.shape = 'DISK'
    light.size = size
    ob = bpy.data.objects.new(name, light)
    scene.collection.objects.link(ob)
    ob.location = xyz(*pos)
    ob.rotation_euler = (Vector(xyz(*target)) - ob.location).to_track_quat('-Z', 'Y').to_euler()
    return ob


def render(view, pos, target, hidden=(), ortho=None):
    for ob in hidden:
        ob.hide_render = True
    camera.location = xyz(*pos)
    camera.rotation_euler = (Vector(xyz(*target)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    if view == 'top':
        camera.rotation_euler = (0, 0, math.pi)
    # Reflect camera X to present Unity's handedness: Unity -X is screen-left.
    camera.scale.x = -1
    camera.data.type = 'ORTHO' if ortho else 'PERSP'
    camera.data.ortho_scale = ortho or 40
    camera.data.lens = 13 if view == 'player' else 42
    scene.render.resolution_x = 1440
    scene.render.resolution_y = 1000 if view == 'top' else 900
    scene.render.filepath = str(PREVIEW / f'{NAME}_{view}.png')
    if not SKIP_RENDER and (ONLY_VIEW is None or ONLY_VIEW == view):
        bpy.ops.render.render(write_still=True)
    for ob in hidden:
        ob.hide_render = False


def export_assets():
    """Triangulate export copies, consolidate static pieces, then verify FBX round trips."""
    bpy.context.view_layer.update()
    depsgraph = bpy.context.evaluated_depsgraph_get()
    payload = {}
    for key, parent in groups.items():
        if key.startswith('PREVIEW_ONLY'):
            continue
        parts = []
        for ob in scene.objects:
            if ob.parent != parent or ob.type not in ('MESH', 'CURVE', 'FONT'):
                continue
            evaluated = ob.evaluated_get(depsgraph)
            data = evaluated.to_mesh()
            if not data:
                continue
            parts.append({
                'name': ob.name, 'orbit': ob.get('orbit'), 'variant': ob.get('variant'),
                'lift': ob.get('lift'),
                'display': ob.get('display'), 'holo_role': ob.get('holo_role'),
                'vertices': [ob.matrix_world @ vert.co for vert in data.vertices],
                'faces': [tuple(poly.vertices) for poly in data.polygons],
                'material_names': [mat.name for mat in data.materials],
                'material_indices': [poly.material_index for poly in data.polygons],
                'smooth': [poly.use_smooth for poly in data.polygons],
                'uv': [[tuple(data.uv_layers.active.data[i].uv) if data.uv_layers.active else (0,0)
                        for i in poly.loop_indices] for poly in data.polygons],
            })
            evaluated.to_mesh_clear()
        payload[key] = parts
    export_scene = bpy.data.scenes.new('TEMP_Export_Verification')
    export_scene.unit_settings.system = 'METRIC'
    export_scene.unit_settings.scale_length = 1
    export_scene.render.fps = 30
    export_scene.frame_start, export_scene.frame_end = 1, 121
    bpy.context.window.scene = export_scene
    report = {'stage': STAGE, 'blender': bpy.app.version_string,
              'size_order': 'width, depth, height (metres)',
              'coordinate_mapping': 'Unity (x,y,z) -> Blender (x,-z,y)',
              'unity_fbx_x_compensation': True,
              'hologram_shader': 'Nsc/Lobby/Hologram',
              'hologram_vertex_data': 'COLOR.r=mask, COLOR.g=role/4, COLOR.b=orbit direction, UV3=centreXY, UV4=centreZ',
              'player_camera_unity': [0, 5, -10.5], 'assets': []}
    source_names = [NAME, *payload]
    # Blender names are global across scenes; keep exact file/root names on export copies.
    renamed = []
    for key in source_names:
        ob = bpy.data.objects.get(key)
        if ob:
            ob.name = key + '_EditableSource'
            renamed.append((ob, key))
    try:
        for asset_name in source_names:
            subset = payload if asset_name == NAME else {asset_name: payload[asset_name]}
            has_orbit = any(part['orbit'] for parts in subset.values() for part in parts)
            shop_lift = asset_name == 'Prop_ShopBooth'
            export_scene.frame_end = 31 if shop_lift else 121
            all_vertices = [vert for parts in subset.values() for part in parts for vert in part['vertices']]
            low = Vector(tuple(min(v[i] for v in all_vertices) for i in range(3)))
            high = Vector(tuple(max(v[i] for v in all_vertices) for i in range(3)))
            pivot = Vector((0, 0, 0)) if asset_name == NAME else Vector(((low.x + high.x) / 2, (low.y + high.y) / 2, low.z))
            exported_root = bpy.data.objects.new(asset_name, None)
            export_scene.collection.objects.link(exported_root)
            names, tris = set(), 0
            animated = False
            for key, parts in subset.items():
                batches = [('Geometry', [part for part in parts if not part['orbit'] and not part['lift']
                                        and not part['display']])]
                batches.extend((part['orbit'], [part]) for part in parts if part['orbit'])
                for tag, label in (('lift','Shop_Shutter'),('display','TV_Display')):
                    selected = [part for part in parts if part[tag]]
                    if selected:
                        batches.append((label,selected))
                if key == 'Prop_Crate':
                    batches = [(variant, [part for part in parts if part['variant'] == variant])
                               for variant in ('Crate_1p5', 'Crate_1')]
                for suffix, batch in batches:
                    if not batch:
                        continue
                    orbit = suffix.startswith('Orbit_')
                    lift = suffix == 'Shop_Shutter' and shop_lift
                    origin = Vector(xyz(*GLOBE_CENTER)) if orbit else pivot
                    variant = suffix.startswith('Crate_')
                    vertices, faces, indices, material_names, smooth, uv_faces = [], [], [], [], [], []
                    effect_faces = []
                    for part in batch:
                        offset = len(vertices)
                        # Unity's FBX reader reflects X. Bake the inverse reflection into geometry,
                        # including winding, so Unity station positions match the design coordinates.
                        vertices.extend((-v.x + origin.x, v.y - origin.y, v.z - origin.z - (2.2 if lift else 0))
                                        for v in part['vertices'])
                        faces.extend(tuple(v + offset for v in reversed(face)) for face in part['faces'])
                        smooth.extend(part['smooth'])
                        uv_faces.extend(list(reversed(uv)) for uv in part['uv'])
                        role = part['holo_role']
                        effect_faces.extend([(role,tuple(Vector(GLOBE_CENTER)-Vector((origin.x,origin.z,-origin.y))),
                                              1 if part['orbit']=='Orbit_Ring_A' else 0)]
                                            *len(part['faces']))
                        for face_index in part['material_indices']:
                            mat_name = part['material_names'][face_index]
                            if mat_name not in material_names:
                                material_names.append(mat_name)
                            indices.append(material_names.index(mat_name))
                    data = bpy.data.meshes.new(key + '_' + suffix)
                    data.from_pydata(vertices, [], faces)
                    for mat_name in material_names:
                        data.materials.append(mats[mat_name])
                    for poly, index, smooth_face in zip(data.polygons, indices, smooth):
                        poly.material_index = index
                        poly.use_smooth = smooth_face
                    uv_layer = data.uv_layers.new(name='UVMap')
                    for poly, face_uvs in zip(data.polygons, uv_faces):
                        for loop_index, uv_coord in zip(poly.loop_indices, face_uvs):
                            uv_layer.data[loop_index].uv = uv_coord
                    data.uv_layers.new(name='LightmapUV')
                    centre_xy = data.uv_layers.new(name='HoloCentreXY')
                    centre_z = data.uv_layers.new(name='HoloCentreZ')
                    color_layer = data.color_attributes.new(name='HoloMask',type='FLOAT_COLOR',domain='CORNER')
                    data.color_attributes.active_color_index = 0
                    for poly,(role,centre_value,orbit_direction) in zip(data.polygons,effect_faces):
                        for index in poly.loop_indices:
                            color_layer.data[index].color = (0,0,0,1) if role is None else (1,role/4,orbit_direction,1)
                            if role is not None:
                                centre_xy.data[index].uv = centre_value[:2]
                                centre_z.data[index].uv = (centre_value[2],0)
                    bm = bmesh.new()
                    bm.from_mesh(data)
                    bmesh.ops.triangulate(bm, faces=list(bm.faces))
                    degenerate = [face for face in bm.faces if face.calc_area() < 1e-10]
                    if degenerate:
                        bmesh.ops.delete(bm, geom=degenerate, context='FACES')
                    bm.to_mesh(data)
                    bm.free()
                    data.update()
                    ob = bpy.data.objects.new(key + '_' + suffix, data)
                    export_scene.collection.objects.link(ob)
                    ob.parent = exported_root
                    if lift:
                        animated = True
                        ob.location.z = 0
                        ob.keyframe_insert(data_path='location',frame=1)
                        ob.location.z = 2.2
                        ob.keyframe_insert(data_path='location',frame=31)
                    if orbit:
                        # Runtime motion is shader-driven and needs no Animator/controller.
                        ob.location = origin - pivot
                        ob.location.x *= -1
                    assert (orbit or lift or ob.location.length == 0) and tuple(ob.scale) == (1, 1, 1)
                    assert all(len(poly.vertices) == 3 and poly.area > 1e-10 for poly in data.polygons)
                    tris += len(data.polygons)
                    names.update(material_names)
            assert tris <= 80000 and names <= set(palette), (asset_name, tris, names)
            export_scene.frame_set(31 if shop_lift else 1)
            bpy.context.view_layer.update()
            for ob in export_scene.objects:
                ob.select_set(True)
            bpy.context.view_layer.objects.active = exported_root
            path = OUT / (asset_name + '.fbx')
            bpy.ops.export_scene.fbx(
                filepath=str(path), use_selection=True, object_types={'MESH', 'EMPTY'},
                axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
                bake_space_transform=True, apply_unit_scale=True, global_scale=1,
                use_mesh_modifiers=True, mesh_smooth_type='FACE', use_triangles=True,
                colors_type='LINEAR', prioritize_active_color=True,
                bake_anim=animated, bake_anim_use_all_actions=False,
                bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                bake_anim_simplify_factor=0, add_leaf_bones=False, embed_textures=False,
            )
            for ob in list(export_scene.objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            # Reimport every delivered FBX; validate exported data rather than just the source.
            bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
            bpy.context.view_layer.update()
            imported_meshes = [ob for ob in export_scene.objects if ob.type == 'MESH']
            imported_vertices = [ob.matrix_world @ vert.co for ob in imported_meshes for vert in ob.data.vertices]
            imported_low = Vector(tuple(min(v[i] for v in imported_vertices) for i in range(3)))
            imported_high = Vector(tuple(max(v[i] for v in imported_vertices) for i in range(3)))
            actual_size = imported_high - imported_low
            expected_size = high - low
            assert (actual_size - expected_size).length < .004, (asset_name, actual_size, expected_size)
            expected_low = Vector((-high.x + pivot.x, low.y - pivot.y, low.z - pivot.z))
            assert (imported_low - expected_low).length < .004, (asset_name, imported_low, expected_low)
            actual_tris = sum(len(poly.vertices) - 2 for ob in imported_meshes for poly in ob.data.polygons)
            assert actual_tris == tris, (asset_name, actual_tris, tris)
            assert any(ob.name == asset_name and ob.parent is None for ob in export_scene.objects), asset_name
            assert not any('PREVIEW_ONLY' in ob.name or ob.type in ('LIGHT', 'CAMERA') for ob in export_scene.objects)
            # FBX import may suffix shared Blender material datablock names; FBX slots keep the original names.
            report['assets'].append({
                'file': path.name, 'triangles': tris,
                'size_m': [round(v, 4) for v in expected_size],
                'materials': sorted(names), 'mesh_count': len(imported_meshes),
                'assembly_pivot_unity': [round(pivot.x, 4), round(pivot.z, 4), round(-pivot.y, 4)],
                'orbit_animation_seconds': 0,
                'orbit_shader_motion': has_orbit,
                'shutter_animation_seconds': 1 if shop_lift else 0,
                'crate_variants_m': [1.5, 1] if asset_name == 'Prop_Crate' else [],
                'tv_display_mesh': 'Prop_PartTerminal_TV_Display' if asset_name in (NAME,'Prop_PartTerminal') else None,
                'roundtrip_verified': True,
            })
            print('FBX_VERIFIED', json.dumps(report['assets'][-1]), flush=True)
            for ob in list(export_scene.objects):
                bpy.data.objects.remove(ob, do_unlink=True)
        assert report['assets'][0]['triangles'] == sum(item['triangles'] for item in report['assets'][1:])
        assert report['assets'][0]['size_m'] == [36, 24, 14]
        (ROOT / 'tools/blender/Lobby_Room_report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    finally:
        bpy.context.window.scene = scene
        bpy.data.scenes.remove(export_scene)
        for ob, key in renamed:
            ob.name = key
    return report


if STAGE not in ('preview', 'full'):
    raise ValueError(STAGE)

PREVIEW.mkdir(parents=True, exist_ok=True)
if bpy.app.background:
    bpy.ops.wm.read_factory_settings(use_empty=True)
# A separate scene preserves anything already open in interactive Blender.
scene = bpy.data.scenes.new(NAME + '_Preview')
bpy.context.window.scene = scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.render.engine = 'CYCLES'
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.render.fps = 30
scene.render.image_settings.file_format = 'PNG'
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = 'Standard'
scene.world = bpy.data.worlds.new(NAME + '_World')
scene.world.use_nodes = True
world_shader = next(n for n in scene.world.node_tree.nodes if n.type == 'BACKGROUND')
world_shader.inputs['Color'].default_value = (.2, .25, .34, 1)
world_shader.inputs['Strength'].default_value = .5

palette = {
    'Metal': '6B7380', 'MetalDark': '2B2F36', 'Floor': '3A4048',
    'Paint_Yellow': 'F2B705', 'Glow_Cyan': '4FD8FF', 'Screen': '070B10' if FULL else '2EA3FF',
    'Fabric_Red': 'C8423A', 'Wood': '8A5A3C', 'Sign': 'FFFFFF',
}
mats = {key: material(key, value, emission=.65 if key == 'Glow_Cyan' or (key == 'Screen' and not FULL) else 0)
        for key, value in palette.items()}
root = bpy.data.objects.new(NAME, None)
scene.collection.objects.link(root)
groups = {}

shell = group('Hangar_Shell')
floor = box('Floor_36x24', (0, -.15, 0), (36, 24, .3), 'Floor', shell)
walls = {
    'front': box('Wall_Front_CLOSED', (0, 7, -11.8), (36, .4, 14), 'Metal', shell),
    'back': box('Wall_Back_CLOSED', (0, 7, 11.8), (36, .4, 14), 'Metal', shell),
    'left': box('Wall_Left_CLOSED', (-17.8, 7, 0), (.4, 23.2, 14), 'MetalDark', shell),
    'right': box('Wall_Right_CLOSED', (17.8, 7, 0), (.4, 23.2, 14), 'MetalDark', shell),
}
wall_details = {side: [] for side in walls}
door = box('Entrance_Closed_8m', (0, 4, -11.56), (12, .08, 8), 'MetalDark', shell)
ceiling = []
for z in (-7, 0, 7):
    ceiling.append(box('Ceiling_Beam', (0, 13.65, z), (35.2, .65, .7), 'MetalDark', shell))
    ceiling.append(box('Ceiling_Light', (0, 13.27, z), (16, .5, .06), 'Glow_Cyan', shell))
side_details = {-17.55: [], 17.55: []}
for x in (-17.55, 17.55):
    for z in (-8, 0, 8):
        side_details[x].append(box('Wall_Structure', (x, 7, z), (.3, .6, 14), 'Metal', shell))
    side_details[x].append(box('Wall_Light_Band', (x, 9.5, 0), (.05, 22, .2), 'Glow_Cyan', shell))
# Broad route indicators, leaving the entire spawn rectangle free of props.
if FULL:
    build_guidance()
else:
    box('Route_Centre', (0, .015, -2.1), (.16, 6.8, .03), 'Glow_Cyan', shell)
    for x in (-6.25, 6.25):
        box('Route_Side', (x, .015, -3.9), (12.5, .16, .03), 'Glow_Cyan', shell)
    for x in (-12.5, 12.5):
        box('Route_Station', (x, .015, -1.8), (.16, 4.2, .03), 'Glow_Cyan', shell)

projector = group('Prop_MissionProjector', (0, 0, 3))
cylinder('Projector_Base', (0, .22, 3), 2, .44, 'MetalDark', projector)
cylinder('Projector_Upper', (0, .65, 3), 1.8, .42, 'Metal', projector)
cylinder('Projection_Lens', (0, .93, 3), 1.5, .14, 'Glow_Cyan', projector)
globe = group('Prop_HoloGlobe', (0, 4, 3))
sphere('Globe_Blockout', (0, 5.5, 3), 1.5, 'Glow_Cyan', globe)
# The beam is a single coarse cone; wire globe and rings wait for Stage 2.
glow = mats['Glow_Cyan']
glow.surface_render_method = 'DITHERED'
object_info = glow.node_tree.nodes.new('ShaderNodeObjectInfo')
glow_shader = next(n for n in glow.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
glow.node_tree.links.new(object_info.outputs['Alpha'], glow_shader.inputs['Alpha'])
bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=.55, radius2=1.25, depth=3,
                                location=xyz(0, 2.5, 3))
beam = finish(bpy.context.object, 'Beam_Blockout', 'Glow_Cyan', globe)
beam.color = (1, 1, 1, .12)

terminal = group('Prop_PartTerminal', (15.5, 0, 0))
box('Terminal_Wall_Block', (16.8, 3.5, 0), (.4, 8, 7), 'Metal', terminal)
box('Terminal_Screen', (16.55, 4.5, 0), (.12, 7.6, 4.7), 'Screen', terminal)
box('Terminal_Console', (14.6, .6, 0), (1.2, 5, 1.2), 'MetalDark', terminal)
box('Terminal_Console_Top', (14.6, 1.18, 0), (1.2, 5, .04), 'Glow_Cyan', terminal)
# Large diagram blocks: torso, head and four separate limbs, no interface detail.
for tag, y, z, depth, height in (
    ('Head', 6, 0, .65, .6), ('Body', 4.8, 0, 1.15, 1.45),
    ('Arm_A', 4.8, -1.25, .65, 1.6), ('Arm_B', 4.8, 1.25, .65, 1.6),
    ('Leg_A', 3.1, -.65, .65, 1.25), ('Leg_B', 3.1, .65, .65, 1.25),
):
    box('Diagram_' + tag, (16.44, y, z), (.08, depth, height), 'MetalDark', terminal)

sofa = group('Prop_Sofa', (-15.5, 0, 0))
box('Sofa_Base', (-15.5, .35, 0), (2, 6, .7), 'MetalDark', sofa)
box('Sofa_Seat', (-15.4, .83, 0), (1.8, 5.6, .4), 'Fabric_Red', sofa)
box('Sofa_Back_Facing_PositiveX', (-16.25, 1.05, 0), (.5, 6, .7), 'Fabric_Red', sofa)
for z in (-2.8, 2.8):
    box('Sofa_Arm', (-15.5, 1.05, z), (2, .4, .7), 'Fabric_Red', sofa)
box('Lounge_Rug', (-12.9, .02, 0), (3.6, 7, .04), 'Fabric_Red', sofa)
box('Lounge_Low_Table', (-11.9, .4, 0), (1.5, 3.4, .8), 'Wood', sofa)

bay = group('Prop_RobotBay', (0, 0, 10))
box('Bay_Floor', (0, .04, 10), (10, 4, .08), 'MetalDark', bay)
for x in (-4.5, 4.5):
    box('Bay_Pillar', (x, 6.5, 10), (1, 3, 13), 'Metal', bay)
box('Bay_Top_Beam', (0, 12.5, 10), (10, 1.2, 1), 'MetalDark', bay)
box('Bay_Catwalk', (0, 8.5, 11), (8, 1, .35), 'Metal', bay)
box('Bay_Warning_Block', (0, .1, 8.3), (8, .4, .08), 'Paint_Yellow', bay)

shop = group('Prop_ShopBooth', (-12, 0, 9))
box('Shop_Counter', (-12, 1.35, 7.8), (6, .6, 2.7), 'Wood', shop)
for x in (-14.8, -9.2):
    box('Shop_Post', (x, 2.35, 9), (.4, .4, 4.7), 'Metal', shop)
box('Shop_Awning', (-12, 4.65, 9), (6, 3, .7), 'Fabric_Red', shop)
box('Shop_Sign', (-12, 4, 7.49), (3.3, .1, .8), 'MetalDark', shop)
sign('SHOP', (-12, 4, 7.42), .65, shop)

wc = group('Prop_ToiletBooth', (14, 0, 10))
for x in (12.6, 15.4):
    box('WC_Side', (x, 2.5, 10), (.2, 3, 5), 'Metal', wc)
box('WC_Back', (14, 2.5, 11.4), (2.6, .2, 5), 'Metal', wc)
box('WC_Top', (14, 4.9, 10), (3, 3, .2), 'Metal', wc)
box('WC_Door_Ajar_Blockout', (14.65, 2, 8.9), (1.25, .16, 4), 'MetalDark', wc)
cylinder('WC_Bowl_Blockout', (14, .6, 10.3), .55, .6, 'Sign', wc, 12)
box('WC_Tank_Blockout', (14, 1, 10.9), (.9, .35, 1.3), 'Sign', wc)
box('WC_Plaque', (14, 4.5, 8.45), (2, .1, .7), 'MetalDark', wc)
sign('WC', (14, 4.5, 8.38), .6, wc)

coffee = group('Prop_CoffeeCorner', (8, 0, 10.5))
box('Coffee_Counter', (8, 1.1, 10.5), (3, 1.5, 2.2), 'Wood', coffee)
box('Coffee_Machine_Blockout', (8, 2.65, 10.7), (1.2, .8, .9), 'MetalDark', coffee)
box('Coffee_Sign', (8, 3.65, 10.5), (3, .15, .7), 'MetalDark', coffee)
sign('COFFEE', (8, 3.65, 10.39), .5, coffee)

bunting = group('Prop_Bunting', (0, 10.5, 11.5))
# Place the central sign on the bay beam so the bay does not obscure it.
box('Lobby_Plaque', (0, 12.5, 9.33), (6, .1, 1), 'MetalDark', bunting)
sign('LOBBY', (0, 12.5, 9.26), .85, bunting)
for x in (-14, -11, -8, -5, 5, 8, 11, 14):
    box('Flag_Blockout', (x, 11 + abs(x) * .035, 11.5), (1.4, .1, .7),
        'Fabric_Red' if int(abs(x)) % 2 else 'Paint_Yellow', bunting)

crates = group('Prop_Crate', (-16, 0, -9))
box('Crate_1p5', (-16, .75, -9), (1.5, 1.5, 1.5), 'Metal', crates)
box('Crate_1', (-14.5, .5, -9), (1, 1, 1), 'Paint_Yellow', crates)

if FULL:
    full_details()
    verify_detail_surfaces()

# Preview reference only: not the existing pilot and never included in a future FBX.
reference = group('PREVIEW_ONLY_PlayerScale', (0, 0, -7.5))
cylinder('Scale_Capsule_Body', (0, 1.75, -7.5), .65, 2.2, 'Sign', reference)
sphere('Scale_Capsule_Bottom', (0, .65, -7.5), .65, 'Sign', reference)
sphere('Scale_Capsule_Top', (0, 2.85, -7.5), .65, 'Sign', reference)

# Small deterministic checks for scale, station placements and the closed shell.
assert len(walls) == 4 and all(not ob.hide_render for ob in walls.values())
if not FULL:
    assert tuple(round(v, 4) for v in floor.dimensions) == (36, 24, .3)
assert tuple(projector.location) == xyz(0, 0, 3)
assert tuple(terminal.location) == xyz(15.5, 0, 0)
assert tuple(sofa.location) == xyz(-15.5, 0, 0)
assert abs(2.85 + .65 - 3.5) < .0001
assert not any(ob.modifiers for ob in scene.objects if ob.type == 'MESH')
assert {mat.name for ob in scene.objects if ob.type == 'MESH'
        for mat in ob.data.materials} == set(palette)
assert -12 < -7.5 - 3 < 12
for ob in scene.objects:
    if ob.type != 'MESH' or ob.parent in (shell, reference):
        continue
    points = [ob.matrix_world @ Vector(corner) for corner in ob.bound_box]
    xmin, xmax = min(v.x for v in points), max(v.x for v in points)
    zmin, zmax = min(-v.y for v in points), max(-v.y for v in points)
    assert not (xmin < 6 and xmax > -6 and zmin < -5 and zmax > -10), ob.name

area('Key_Softbox', (0, 12, -2), 5000, 18, (0, 0, 0))
area('Front_Fill', (0, 10, -10), 2500, 12, (0, 3, 5))
area('Back_Fill', (0, 12, 10), 3000, 10, (0, 2, 0))
camera = bpy.data.objects.new('PREVIEW_ONLY_Camera', bpy.data.cameras.new('Preview_Camera'))
scene.collection.objects.link(camera)
scene.camera = camera
camera.data.clip_end = 200
if FULL:
    export_report = export_assets()
render('front', (-30, 28, -32), (0, 6, 1),
       hidden=(walls['front'], walls['left'], *([] if FULL else [door]),
               *wall_details['front'], *wall_details['left'], *side_details[-17.55], *ceiling), ortho=55)
render('top', (0, 52, .01), (0, 0, 0), hidden=ceiling, ortho=41)
render('player', (0, 5, -10.5), (0, 2, 3))
if FULL:
    render('controls', (9,8.5,-8), (0,4.2,2.4),
           hidden=(walls['front'],walls['right'],*wall_details['front'],*wall_details['right'],
                   *side_details[17.55],*ceiling,
                   *(ob for ob in scene.objects if ob.parent in (terminal,reference))),ortho=19)

triangles = export_report['assets'][0]['triangles'] if FULL else sum(
    sum(len(p.vertices) - 2 for p in ob.data.polygons)
    for ob in scene.objects if ob.type == 'MESH' and ob.parent != reference)
assert triangles < 80000, triangles
print('PREVIEW_VALIDATION', json.dumps({
    'stage': STAGE, 'mesh_triangles': triangles, 'room_m': [36, 24, 14],
    'walls': 4, 'capsule_height_m': 3.5, 'player_camera_unity': [0, 5, -10.5],
    'materials': list(palette), 'fbx_exported': FULL,
}))
# Preserve all four walls in the editable scene after the cutaway renders.
bpy.context.preferences.filepaths.save_version = 0
bpy.context.preferences.filepaths.file_preview_type = 'NONE'
if bpy.app.background:
    bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/blender' / (NAME + '.blend')))
