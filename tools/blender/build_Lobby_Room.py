"""Lobby assets. Run: blender --background --python tools/blender/build_Lobby_Room.py"""
from pathlib import Path
import json
import math
import sys

import bpy
import bmesh
from mathutils import Vector


STAGE = "preview"
# Preserve the approved production geometry while previewing only revision 3.
FULL = STAGE in ("preview", "full")
SKIP_RENDER = '--skip-render' in sys.argv
ONLY_VIEW = sys.argv[sys.argv.index('--view')+1] if '--view' in sys.argv else None
GLOBE_CENTER = (0, 4.6, 3)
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


def remove_names(*names):
    for name in names:
        ob = scene.objects.get(name)
        if ob:
            bpy.data.objects.remove(ob, do_unlink=True)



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
    rim = math_node('MULTIPLY',fresnel.outputs[0],.26)
    water_alpha = math_node('ADD',rim.outputs[0],.025)
    mix = nodes.new('ShaderNodeMixRGB')
    links.new(ocean.outputs[0],mix.inputs[0])
    mix.inputs[1].default_value = (.30,.30,.30,1)
    links.new(water_alpha.outputs[0],mix.inputs[2])
    mix_wire = nodes.new('ShaderNodeMixRGB')
    links.new(wire.outputs[0],mix_wire.inputs[0])
    links.new(mix.outputs[0],mix_wire.inputs[1])
    mix_wire.inputs[2].default_value = (.43,.43,.43,1)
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
    camera.data.lens = 13 if view == 'player' else 24 if view == 'tv_wall' else 42
    scene.render.resolution_x = 1440
    scene.render.resolution_y = 1000 if view == 'top' else 900
    scene.render.filepath = str(PREVIEW / f'{NAME}_{view}.png')
    if not SKIP_RENDER and (ONLY_VIEW is None or ONLY_VIEW == view):
        # Publish a complete image so Unity cannot import a partially written PNG.
        import os
        import time
        bpy.ops.render.render(write_still=False)
        temporary=PREVIEW / f'.{NAME}_{view}.pending'
        bpy.data.images['Render Result'].save_render(str(temporary),scene=scene)
        for attempt in range(10):
            try:
                os.replace(temporary,scene.render.filepath)
                break
            except PermissionError:
                if attempt==9:
                    raise
                time.sleep(.25)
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
                'material_names': [mat.name.split('.')[0] for mat in data.materials],
                'material_indices': [poly.material_index for poly in data.polygons],
                'smooth': [poly.use_smooth for poly in data.polygons],
                'wall_colors': [[tuple(data.color_attributes['WallGradient'].data[i].color) for i in poly.loop_indices] for poly in data.polygons] if 'WallGradient' in data.color_attributes else None,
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
              'player_camera_unity': [0, 5, -13], 'assets': []}
    source_names = [NAME, *(key for key, parts in payload.items() if parts)]
    # Blender names are global across scenes; keep exact file/root names on export copies.
    renamed = []
    for key in source_names:
        ob = bpy.data.objects.get(key)
        if ob:
            ob.name = key + '_EditableSource'
            renamed.append((ob, key))
    try:
        for asset_name in source_names:
            subset = {k:v for k,v in payload.items() if k not in ('Prop_HoloGlobe','Prop_HoloBeam')} if asset_name == NAME else {asset_name: payload[asset_name]}
            has_orbit = any(part['orbit'] for parts in subset.values() for part in parts)
            shop_lift = asset_name == 'Prop_ShopBooth'
            export_scene.frame_end = 31 if shop_lift else 121
            all_vertices = [vert for parts in subset.values() for part in parts for vert in part['vertices']]
            low = Vector(tuple(min(v[i] for v in all_vertices) for i in range(3)))
            high = Vector(tuple(max(v[i] for v in all_vertices) for i in range(3)))
            # Functional centres match the placement coordinates in the lounge spec.
            # Sofa uses its arc centre and the shop uses the centre of its frontage.
            pivot = Vector((0, 0, 0)) if asset_name == NAME else groups[asset_name].location.copy()
            if asset_name=='Prop_HoloGlobe':
                pivot=Vector(xyz(*GLOBE_CENTER))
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
                    wall_colors=[]
                    for part in batch:
                        offset = len(vertices)
                        # Unity's FBX reader reflects X. Bake the inverse reflection into geometry,
                        # including winding, so Unity station positions match the design coordinates.
                        vertices.extend((-v.x + origin.x, v.y - origin.y, v.z - origin.z - (4.35 if lift else 0))
                                        for v in part['vertices'])
                        faces.extend(tuple(v + offset for v in reversed(face)) for face in part['faces'])
                        smooth.extend(part['smooth'])
                        uv_faces.extend(list(reversed(uv)) for uv in part['uv'])
                        role = part['holo_role']
                        wall_colors.extend([list(reversed(c)) for c in part['wall_colors']] if part['wall_colors'] else [None]*len(part['faces']))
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
                    for poly,(role,centre_value,orbit_direction),wall_face in zip(data.polygons,effect_faces,wall_colors):
                        for corner,index in enumerate(poly.loop_indices):
                            color_layer.data[index].color = wall_face[corner] if wall_face is not None else ((0,0,0,1) if role is None else (1,role/4,orbit_direction,1))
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
                        ob.location.z = 4.35
                        ob.keyframe_insert(data_path='location',frame=31)
                    if orbit:
                        # Runtime motion is shader-driven and needs no Animator/controller.
                        ob.location = origin - pivot
                        ob.location.x *= -1
                    assert (orbit or lift or ob.location.length == 0) and tuple(ob.scale) == (1, 1, 1)
                    assert all(len(poly.vertices) == 3 and poly.area > 1e-10 for poly in data.polygons)
                    tris += len(data.polygons)
                    names.update(material_names)
            assert tris <= 80000 and names <= {
                'Wall','Floor','Rug','Fabric_Red','Wood','MetalDark','Glow_Cyan','Screen','Sign','Metal','Paint_Yellow'
            }, (asset_name, tris, names)
            export_scene.frame_set(31 if shop_lift else 1)
            bpy.context.view_layer.update()
            for ob in export_scene.objects:
                ob.select_set(True)
            bpy.context.view_layer.objects.active = exported_root
            path = OUT / (asset_name + '.fbx')
            temporary=OUT/('.'+asset_name+'.pending.fbx')
            bpy.ops.export_scene.fbx(
                filepath=str(temporary), use_selection=True, object_types={'MESH', 'EMPTY'},
                axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
                bake_space_transform=True, apply_unit_scale=True, global_scale=1,
                use_mesh_modifiers=True, mesh_smooth_type='FACE', use_triangles=True,
                colors_type='LINEAR', prioritize_active_color=True,
                bake_anim=animated, bake_anim_use_all_actions=False,
                bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                bake_anim_simplify_factor=0, add_leaf_bones=False, embed_textures=False,
            )
            import os
            os.replace(temporary,path)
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
                'tv_display_mesh': 'Prop_TV_TV_Display' if asset_name in (NAME,'Prop_TV') else None,
                'roundtrip_verified': True,
            })
            print('FBX_VERIFIED', json.dumps(report['assets'][-1]), flush=True)
            for ob in list(export_scene.objects):
                bpy.data.objects.remove(ob, do_unlink=True)
        assert report['assets'][0]['triangles'] == sum(item['triangles'] for item in report['assets'][1:] if item['file'] not in ('Prop_HoloGlobe.fbx','Prop_HoloBeam.fbx'))
        assert report['assets'][0]['triangles']+sum(a['triangles'] for a in report['assets'] if a['file'] in ('Prop_HoloGlobe.fbx','Prop_HoloBeam.fbx'))<=80000
        report['room_interior_m']=[28,28,12]
        report['combined_excludes_globe']=True
        (ROOT / 'tools/blender/Lobby_Room_report.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    finally:
        bpy.context.window.scene = scene
        bpy.data.scenes.remove(export_scene)
        for ob, key in renamed:
            ob.name = key
    return report



def reuse_original_assets(include_globe):
    """Copy the original shop and Earth meshes from their preserved Blender source."""
    for key,value in (('Metal','6B7380'),('Paint_Yellow','F2B705')):
        if key not in mats:
            palette[key]=value
            mats[key]=material(key,value)
    source_path=ROOT/'tools/blender/Lobby_Room.blend'
    with bpy.data.libraries.load(str(source_path),link=False) as (src,dst):
        dst.scenes=[name for name in src.scenes if name=='Lobby_Room_Preview']
    original=dst.scenes[0]
    source_objects=list(original.objects)
    bpy.context.window.scene=original
    original.frame_set(1)
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get()
    records=[]
    for ob in original.objects:
        if not ob.parent or ob.type not in ('MESH','CURVE','FONT'):
            continue
        is_shop=False  # Revision 3 models the relocated shop directly below.
        is_globe=ob.parent.name.split('.')[0]=='Prop_HoloGlobe'
        is_console=ob.parent.name.split('.')[0]=='Prop_MissionProjector'
        if not is_shop and not (include_globe and (is_globe or is_console)):
            continue
        if ob.get('holo_role')==4:
            continue
        evaluated=ob.evaluated_get(deps)
        data=bpy.data.meshes.new_from_object(evaluated)
        for v in data.vertices:
            v.co=ob.matrix_world@v.co
        records.append((ob.name,data,dict(ob.items()),'shop' if is_shop else 'console' if is_console else 'globe'))
    bpy.context.window.scene=scene
    if include_globe:
        remove_names('Existing_Globe_3m_Envelope')
        globe_parent=group('Prop_HoloGlobe',GLOBE_CENTER)
        extent=max(abs(v.co.x) for _,data,_,kind in records if kind=='globe' for v in data.vertices)
        globe_scale=1.5/extent
    bpy.context.view_layer.update()
    for name,data,properties,kind in records:
        for v in data.vertices:
            if kind=='shop':
                x,y,z=v.co.x,v.co.z,-v.co.y
                v.co=xyz(-8.5+(x+12),y,13.8+(z-8.3))
            elif kind=='globe':
                v.co=(v.co-Vector(xyz(0,6.4,3)))*globe_scale+Vector(xyz(*GLOBE_CENTER))
        for i,mat in enumerate(data.materials):
            base=mat.name.split('.')[0]
            if base not in mats:
                # The reused shop's original metal is part of its unchanged design.
                palette[base]='F2B705' if base=='Paint_Yellow' else '6B7380'
                mats[base]=material(base,palette[base])
            data.materials[i]=mats[base]
        ob=bpy.data.objects.new(name,data)
        scene.collection.objects.link(ob)
        ob.parent=shop if kind=='shop' else table if kind=='console' else globe_parent
        ob.matrix_parent_inverse=ob.parent.matrix_world.inverted()
        ob.color=(0,0,0,1)
        for key in ('lift','orbit','holo_role'):
            if key in properties:
                ob[key]=properties[key]
        if kind=='globe':
            ob.color=(1,ob['holo_role']/4,1 if ob.get('orbit')=='Orbit_Ring_A' else 0,1)
    bpy.data.scenes.remove(original)
    for ob in source_objects:
        if ob.users==0:
            bpy.data.objects.remove(ob)
    if include_globe:
        configure_hologram_preview()


def curved_upholstery(name,outline,start,end,parent,cap_depth=.07):
    """Loft a closed upholstered cross-section around a common circular centre."""
    count=max(12,round((end-start)/1.6))
    vertices=[]
    middle_radius=sum(r for r,h in outline)/len(outline)
    middle_height=sum(h for r,h in outline)/len(outline)
    angles=[start,start+.35]+[start+.8+(end-start-1.6)*i/count for i in range(count+1)]+[end-.35,end]
    for k,angle in enumerate(angles):
        rounding=.91 if k in (0,len(angles)-1) else .975 if k in (1,len(angles)-2) else 1
        t=math.radians(angle)
        for radius,height in outline:
            r=middle_radius+(radius-middle_radius)*rounding
            h=middle_height+(height-middle_height)*rounding
            vertices.append((r*math.sin(t),h,3-r*math.cos(t)))
    n=len(outline)
    faces=[tuple(reversed(range(n)))]
    for row in range(len(angles)-1):
        for j in range(n):
            a=row*n+j
            b=row*n+(j+1)%n
            faces.append((a,b,b+n,a+n))
    faces.append(tuple(range(len(vertices)-n,len(vertices))))
    return solid_mesh(name,vertices,faces,'Fabric_Red',parent,True)


def lounge_sofa():
    for ob in list(sofa.children):
        if ob.name.startswith(('Sofa_Seat','Sofa_Back','Sofa_Arm','Loose_Cushion')):
            bpy.data.objects.remove(ob,do_unlink=True)
    seat=[(6.06,.83),(6.005,.89),(6.0,1.03),(6.04,1.11),(6.14,1.17),
          (6.40,1.195),(6.95,1.20),(7.39,1.185),(7.60,1.15),(7.66,1.06),
          (7.66,.89),(7.60,.82)]
    back=[(7.74,1.19),(7.68,1.25),(7.68,1.46),(7.71,1.66),(7.75,1.94),
          (7.81,2.26),(7.84,2.36),(7.90,2.40),(7.97,2.36),(8.0,2.26),
          (8.0,1.30),(7.96,1.19)]
    for i in range(5):
        start,end=-60+i*24+.23,-60+(i+1)*24-.23
        curved_upholstery('Sofa_Tailored_Seat',seat,start,end,sofa)
        curved_upholstery('Sofa_Reclined_Back',back,start,end,sofa)
        # A single seam follows the seat's waterfall edge.
        pts=[(6.07*math.sin(math.radians(t)),1.125,3-6.07*math.cos(math.radians(t)))
             for t in [start+.9+(end-start-1.8)*j/14 for j in range(15)]]
        pipe('Seat_Welt',pts,.008,'Fabric_Red',sofa)
    arm=[(6.03,.82),(6.00,1.36),(6.05,1.52),(6.2,1.58),
         (7.64,1.89),(7.85,1.94),(7.98,1.90),(8.0,.82)]
    curved_upholstery('Sofa_End_Arm',arm,-62,-60.1,sofa)
    curved_upholstery('Sofa_End_Arm',arm,60.1,62,sofa)


def lounge_tv():
    remove_names('TV_Storage_Cabinet','TV_Frame','TV_Screen')
    # Five open bays with full depth; front drawers occupy alternate bays.
    box('Cabinet_Plinth',(0,.12,12),(10.7,2,.24),'MetalDark',tv)
    box('Cabinet_Bottom',(0,.29,12),(11,2.2,.14),'Wood',tv)
    box('Cabinet_Worktop',(0,1.72,12),(11,2.2,.16),'Wood',tv)
    box('Cabinet_Back',(0,.99,13.03),(10.75,.14,1.30),'Wood',tv)
    for x in (-5.43,-3.28,-1.10,1.10,3.28,5.43):
        box('Cabinet_Divider',(x,.99,12),(.14,2.06,1.30),'Wood',tv)
    for x in (-4.34,0,4.34):
        for h in (.67,1.30):
            box('Storage_Drawer',(x,h,10.94),(2.0,.12,.56),'Wood',tv)
            box('Drawer_Grip',(x,h+.13,10.856),(.60,.06,.055),'MetalDark',tv)
    for x in (-2.19,2.19):
        box('Open_Bay_Shelf',(x,1.05,12),(2.03,2.03,.10),'Wood',tv)
        for i in range(4):
            case=box('Cabinet_Game_Case',(x-.65+i*.23,.69,11.39),(.17,.73,.65),
                     ('Rug','Fabric_Red','Wall','Sign')[i],tv)
            box('Case_Spine_Label',(x-.65+i*.23,.76,11.014),(.12,.01,.20),'Sign',tv)
        box('Media_Receiver',(x,1.30,11.65),(1.63,1.0,.30),'MetalDark',tv)
        box('Media_Status',(x-.57,1.30,11.14),(.10,.016,.045),'Glow_Cyan',tv)
    # The display is a dedicated renderer with 0..1 UVs for the game's RenderTexture.
    screen=mesh('TV_Screen',[(-5.2,2.475,12.17),(5.2,2.475,12.17),
                            (5.2,8.325,12.17),(-5.2,8.325,12.17)],
                [(0,3,2,1)],'Screen',tv)
    screen['display']=True
    uv=screen.data.uv_layers.new(name='UVMap')
    for loop in screen.data.loops:
        uv.data[loop.index].uv=((0,0),(1,0),(1,1),(0,1))[loop.vertex_index]
    box('TV_Back',(0,5.4,12.37),(10.58,.30,6.0),'MetalDark',tv)
    for x in (-5.25,5.25):
        box('TV_Vertical_Bezel',(x,5.4,12.17),(.10,.12,6.0),'MetalDark',tv)
    for y in (2.43,8.37):
        box('TV_Horizontal_Bezel',(0,y,12.17),(10.4,.12,.09),'MetalDark',tv)
    box('TV_Power_Indicator',(4.91,2.43,12.102),(.045,.012,.022),'Glow_Cyan',tv)
    for ob in list(tv.children):
        if ob.name.startswith('TV_Speaker'):
            x=ob.matrix_world.translation.x
            for height,radius in ((2.08,.17),(2.35,.075)):
                driver=cylinder('Speaker_Driver',(x,height,11.299),radius,.025,'Wall',tv,20)
                driver.rotation_euler.x=math.pi/2
                ring('Speaker_Surround',(x,height,11.277),radius,'MetalDark',tv,
                     normal=(0,0,1),thickness=.012,segments=20)
    # Move every cabinet detail with its case; mount the display independently.
    bpy.context.view_layer.update()
    for ob in tv.children:
        if ob.name.startswith(('TV_','Speaker_')) or ob.name.startswith(('Cabinet_','Case_','Storage_','Drawer_','Open_Bay_','Media_')):
            if ob.get('display') or ob.name.startswith(('TV_Back','TV_Vertical_Bezel','TV_Horizontal_Bezel','TV_Power_Indicator')):
                continue
            ob.location += Vector(xyz(0,0,.90))
    for ob in tv.children:
        if ob.get('display') or ob.name.startswith(('TV_Back','TV_Vertical_Bezel','TV_Horizontal_Bezel','TV_Power_Indicator')):
            ob.location += Vector(xyz(0,0,1.48))
    box('TV_Wall_Mount_Plate',(0,5.4,13.88),(6.9,.15,4.2),'MetalDark',tv)
    for x in (-5.38,5.38):
        box('TV_Mount_Rail',(x,5.4,13.84),(.22,.28,4.3),'Metal',tv)
        for y in (3.55,7.25):
            box('TV_Mount_Bracket',(x,y,13.82),(.34,.32,.18),'MetalDark',tv)


def lounge_table():
    remove_names('Table_Underside','Table_Wood_Top','Table_Luminous_Hatch','Round_Rug')
    cylinder('Round_Rug',(0,.017,3),4.5,.034,'Rug',table,96)
    ring('Woven_Rug_Border',(0,.037,3),4.35,'Sign',table,thickness=.008,segments=96)
    for ob in list(clutter.children):
        if ob.name.startswith(('Table_','Game_Controller_Blockout')):
            bpy.data.objects.remove(ob,do_unlink=True)
    beam_parent=group('Prop_HoloBeam',(0,0,3))
    bpy.context.view_layer.update()
    beam=lathe('Projector_Soft_Beam',(0,0,3),[(1.20,.36),(3.13,1.24)],'Glow_Cyan',beam_parent,64)
    beam['holo_role']=4
    beam.color=(1,1,0,1)
    for face in beam.data.polygons:
        face.use_smooth=True
    uv=beam.data.uv_layers.new(name='UVMap')
    for loop in beam.data.loops:
        vertex=loop.vertex_index
        uv.data[loop.index].uv=((vertex%64)/64,vertex//64)


def lounge_doors():
    for name,x,label in (('Prop_HangarDoor',-8.5,'BAY'),('Prop_ToiletDoor',8.5,'WC')):
        parent=groups[name]
        for ob in list(parent.children):
            if ob.name.startswith(('Door_Frame','Door_Leaf')) or (ob.type=='FONT' and ob.data.body=='BAY'):
                bpy.data.objects.remove(ob,do_unlink=True)
        for dx in (-1.52,1.52):
            box('Door_Jamb',(x+dx,3,13.8),(.16,.3,6),'MetalDark',parent)
        box('Door_Header',(x,5.90,13.8),(2.88,.3,.20),'MetalDark',parent)
        box('Door_Threshold',(x,.04,13.8),(2.88,.3,.08),'MetalDark',parent)
        if x<0:
            for side in (-1,1):
                box('Hangar_Sliding_Leaf',(x+side*.72,2.95,13.80),(1.42,.16,5.72),'Wall',parent)
                profile_solid('Hangar_Pressed_Panel',[(x+side*.12,.48),(x+side*1.25,.48),
                   (x+side*1.25,4.95),(x+side*.93,5.25),(x+side*.12,5.25)],
                   13.68,13.71,'MetalDark',parent)
        else:
            box('WC_Closed_Leaf',(x,2.95,13.8),(2.87,.16,5.72),'Wall',parent)
            box('WC_Inset_Panel',(x,2.80,13.70),(2.46,.04,4.55),'MetalDark',parent)
            box('WC_Face_Panel',(x,2.91,13.667),(2.32,.026,4.20),'Wall',parent)
            box('WC_Kickplate',(x,.48,13.646),(2.31,.016,.43),'MetalDark',parent)
            box('WC_Latch_Plate',(x+.98,2.64,13.63),(.21,.05,.48),'MetalDark',parent)
            box('WC_Handle',(x+.86,2.67,13.58),(.34,.06,.065),'Sign',parent)
            remove_names('Palette_Panel')


def lounge_walls():
    remove_names('Floor')
    mesh('Floor', [(-14,0,-14),(14,0,-14),(14,0,14),(-14,0,14)],
         [(0,3,2,1)],'Floor',shell)
    remove_names('Shop_Niche_Floor')
    mesh('Shop_Niche_Floor',[(-17.35,0,-9.2),(-14,0,-9.2),(-14,0,-2.8),(-17.35,0,-2.8)],
         [(0,3,2,1)],'Floor',shell)
    # Vertex-colour gradient, evaluated at world height in Blender and preserved in FBX.
    wall_material=mats['Wall']
    bsdf=next(n for n in wall_material.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    attr=wall_material.node_tree.nodes.new('ShaderNodeVertexColor')
    attr.layer_name='WallGradient'
    wall_material.node_tree.links.new(attr.outputs['Color'],bsdf.inputs['Base Color'])
    for ob in list(scene.objects):
        if ob.type!='MESH' or mats['Wall'] not in ob.data.materials[:]:
            continue
        layer=ob.data.color_attributes.new(name='WallGradient',type='FLOAT_COLOR',domain='CORNER')
        for loop in ob.data.loops:
            h=(ob.matrix_world@ob.data.vertices[loop.vertex_index].co).z
            t=max(0,min(1,h/12))
            low=(.10,.13,.30)
            high=(.022,.018,.095)
            layer.data[loop.index].color=tuple(a*(1-t)+b*t for a,b in zip(low,high))+(1,)
    for side in (-1,1):
        box('Wall_Baseboard',(side*13.96,.18,0),(.07,28,.36),'MetalDark',shell)
    for z,spans in ((-13.96,((-14,-1.6),(1.6,14))),
                    (13.96,((-14,-11.6),(-5.4,14)))):
        for a,b in spans:
            box('Wall_Baseboard',((a+b)/2,.18,z),(b-a,.07,.36),'MetalDark',shell)
    # Star silhouettes are flat geometry with fixed irregular spacing.
    for side in (-1,1):
        for j in range(15):
            z=-12.1+j*1.71
            height=7.3+(j*1.47%3.9)
            size=.045+(j%4)*.021
            x=side*13.987
            vertices=[(x,height+size,z),(x,height+size*.19,z+size*.19),
                      (x,height,z+size),(x,height-size*.19,z+size*.19),
                      (x,height-size,z),(x,height-size*.19,z-size*.19),
                      (x,height,z-size),(x,height+size*.19,z-size*.19)]
            mesh('Wall_Star',vertices,[tuple(range(8)) if side<0 else tuple(reversed(range(8)))],'Sign',shell)
    for j in range(19):
        x=-12.5+j*1.38
        h=9.15+(j*.61%2.45)
        r=.04+(j%3)*.026
        mesh('Back_Wall_Star',[(x,h+r,13.986),(x+r,h,13.986),
                              (x,h-r,13.986),(x-r,h,13.986)],[(0,1,2,3)],'Sign',shell)
    remove_names('Ceiling_Round_Light')
    ceiling.clear()
    ceiling.append(cylinder('Ceiling_Light_Housing',(0,11.86,1),3.12,.28,'MetalDark',shell,64))
    ceiling.append(cylinder('Ceiling_Light_Diffuser',(0,11.70,1),2.92,.04,'Sign',shell,64))
    ceiling.append(ring('Ceiling_Halo',(0,11.67,1),3.03,'Glow_Cyan',shell,thickness=.025,segments=64))


def finish_clutter():
    from mathutils import Matrix
    original=list(clutter.children)
    def at(ob,detail):
        detail.matrix_world=ob.matrix_world@detail.matrix_world
        return detail
    for ob in original:
        name=ob.name
        if ob.type!='MESH':
            continue
        w,d,h=ob.dimensions
        if any(tag in name for tag in ('Game_Case','Game_Pile','Game_Case_Pile','Unpacked_Game','Shelf_Flat_Game','Shelf_Game','Shelf_Top_Game')):
            # The simple game box becomes a folded case with a spine and title plate.
            at(ob,box('Case_Spine',(w/2-.018,0,0),(.035,d*.90,h*.84),'MetalDark',clutter))
            if h<.2:
                at(ob,box('Case_Cover_Inset',(0,h/2+.004,0),(w*.77,d*.74,.008),'Wall',clutter))
                at(ob,box('Case_Title_Block',(-w*.18,h/2+.010,-d*.20),(w*.31,d*.06,.004),'Sign',clutter))
            else:
                at(ob,box('Case_Spine_Title',(0,h*.12,-d/2-.004),(w*.70,.008,h*.28),'Sign',clutter))
        if any(tag in name for tag in ('Snack_Box','Snack_Carton','Snack_Packet','Cabinet_Snack','Unpacked_Carton','Shelf_Top_Box')):
            at(ob,box('Package_Colour_Band',(0,0,-d/2-.004),(w*.70,.008,h*.44),'Rug',clutter))
            at(ob,box('Package_Label',(0,h*.06,-d/2-.009),(w*.43,.004,h*.18),'Sign',clutter))
            at(ob,box('Carton_Closure',(0,h/2+.002,0),(.07,d,.004),'Sign',clutter))
        if 'Controller' in name:
            outline=[(-.50,-.36),(-.35,-.52),(-.14,-.35),(.14,-.35),(.35,-.52),
                     (.50,-.36),(.48,.23),(.29,.48),(-.29,.48),(-.48,.23)]
            pts=[(x*w,height,z*d) for height in (-h*.40,h*.32) for x,z in outline]
            n=len(outline)
            faces=[tuple(range(n)),tuple(range(n,2*n))]
            faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
            body=solid_mesh('Controller_Sculpted_Body',pts,faces,'MetalDark',clutter)
            bevel(body,.016,2)
            at(ob,body)
            for u in (-w*.19,w*.14):
                at(ob,cylinder('Controller_Thumbstick',(u,h*.40,-d*.08),w*.07,.035,'Wall',clutter,12))
            at(ob,box('Controller_Dpad',(w*-.28,h*.34,d*.20),(w*.21,d*.065,.015),'Sign',clutter))
            at(ob,box('Controller_Dpad',(w*-.28,h*.34,d*.20),(w*.065,d*.26,.015),'Sign',clutter))
            for u,v in ((.25,.12),(.35,.20),(.25,.29),(.15,.20)):
                at(ob,cylinder('Controller_Button',(w*u,h*.35,d*v),w*.035,.02,'Rug',clutter,8))
            bpy.data.objects.remove(ob,do_unlink=True)
        if 'Drink' in name or name=='Shelf_Drink':
            radius=w/2
            # Hollow tumbler profile with a closed underside and an inner floor.
            profile=[(-h/2,0),(-h/2,radius*.76),(-h/2+.025,radius*.88),
                     (h/2-.025,radius),(h/2,radius*.98),(h/2,radius-.022),
                     (-h/2+.055,radius*.70),(-h/2+.045,0)]
            cup=lathe('Hollow_Drink_Tumbler',(0,0,0),profile,'Sign',clutter,24)
            for face in cup.data.polygons:
                face.use_smooth=True
            at(ob,cup)
            at(ob,cylinder('Drink_Surface',(0,h*.19,0),radius-.028,.005,'Wood',clutter,24))
            bpy.data.objects.remove(ob,do_unlink=True)
        if 'Spare_Cushion' in name:
            cushion=box('Soft_Spare_Cushion',(0,0,0),(w,d,h),
                        ob.data.materials[0].name.split('.')[0],clutter,bevel_width=.13,segments=3)
            for face in cushion.data.polygons:
                face.use_smooth=True
            at(ob,cushion)
            bpy.data.objects.remove(ob,do_unlink=True)
        if name.startswith('Plant_Pot'):
            pot=lathe('Ceramic_Planter',(0,0,0),[(-.5,0),(-.5,.40),(-.44,.45),
                 (.43,.56),(.50,.56),(.50,.50),(.36,.49),(.32,0)],'Wood',clutter,24)
            at(ob,pot)
            at(ob,cylinder('Planter_Soil',(0,.34,0),.49,.015,'MetalDark',clutter,24))
            for j in range(7):
                theta=j*math.tau/7+.17
                length=.91+(j%3)*.25
                tip=Vector((.60*math.cos(theta),.60*math.sin(theta),.65+length))
                base=Vector((.13*math.cos(theta),.13*math.sin(theta),.38))
                middle=base.lerp(tip,.58)
                across=Vector((-math.sin(theta),math.cos(theta),0))*(.18+(j%2)*.04)
                verts=[base,middle+across,tip,middle-across,middle+Vector((0,0,.085))]
                leaf=mesh('Planter_Folded_Leaf',[(p.x,p.z,-p.y) for p in verts],
                          [(0,1,4),(1,2,4),(2,3,4),(3,0,4),
                           (0,3,2,1)],'Rug',clutter)
                at(ob,leaf)
            bpy.data.objects.remove(ob,do_unlink=True)
        if name.startswith('Plant_Crown'):
            bpy.data.objects.remove(ob,do_unlink=True)
        if name.startswith('Floor_Lamp_Shade'):
            shade=lathe('Reading_Lamp_Shade',(0,0,0),[(-.35,.63),(.35,.44),(.35,.412),
                       (-.35,.598),(-.35,.63)],'Sign',clutter,32)
            at(ob,shade)
            at(ob,sphere('Reading_Lamp_Bulb',(0,0,0),.15,'Glow_Cyan',clutter,16,8,True))
            bpy.data.objects.remove(ob,do_unlink=True)


def revised_layout():
    from mathutils import Matrix
    bpy.context.view_layer.update()
    entrance=groups['Prop_HangarDoor']
    old=Vector(xyz(-8.5,0,13.8))
    new=Vector(xyz(0,0,-13.8))
    move=Matrix.Translation(new)@Matrix.Rotation(math.pi,4,'Z')@Matrix.Translation(-old)
    transforms=[(ob,move@ob.matrix_world) for ob in entrance.children]
    entrance.location=new
    bpy.context.view_layer.update()
    for ob,world in transforms:
        ob.matrix_world=world
    # Keep a three-metre aisle around the restored, wider command console.
    centre=Vector(xyz(0,0,3))
    enlarge=Matrix.Translation(centre)@Matrix.Diagonal((1.10,1.10,1,1))@Matrix.Translation(-centre)
    for ob in sofa.children:
        ob.matrix_world=enlarge@ob.matrix_world
    # The existing unpacked boxes occupy the new shop frontage; move only that cluster.
    for ob in clutter.children:
        if ob.name.startswith(('Open_Supply_Box','Unpacked_Carton','Box_Content','Floor_Game_Case','Unpacked_Game_Pile')):
            ob.location+=Vector(xyz(23,0,0))
        if ob.name.startswith(('Game_Case_Pile','Small_Game_Pile','Loose_Game_Case',
                               'Cabinet_','Unsorted_Game_Case')):
            ob.location+=Vector(xyz(0,0,.9))
    wardrobe=group('Prop_Wardrobe')
    # An open suit bay and a pressed sliding panel share one structural carcass.
    for side in (-1,1):
        panel=profile_solid('Wardrobe_Side',[(side*1.90,.12),(side*1.74,.12),
            (side*1.74,4.54),(side*1.90,4.54)],-.88,.91,'MetalDark',wardrobe)
    box('Wardrobe_Back',(0,2.34,.87),(3.48,.08,4.44),'Wood',wardrobe)
    box('Wardrobe_Plinth',(0,.12,0),(3.8,1.82,.24),'MetalDark',wardrobe)
    profile_solid('Wardrobe_Crown',[(-1.90,4.54),(-1.90,4.64),(-1.68,4.82),
        (1.68,4.82),(1.90,4.64),(1.90,4.54)],-.91,.91,'MetalDark',wardrobe)
    box('Wardrobe_Divider',(0,2.42,.02),(.10,1.64,4.24),'MetalDark',wardrobe)
    box('Wardrobe_Bay_Shelf',(.90,1.02,0),(1.64,1.68,.12),'Wood',wardrobe)
    for h in (.47,.81):
        box('Wardrobe_Drawer',(.90,h,-.83),(1.60,.12,.29),'Wall',wardrobe)
        box('Wardrobe_Drawer_Pull',(.90,h+.04,-.91),(.48,.045,.045),'Sign',wardrobe)
    profile_solid('Wardrobe_Sliding_Panel',[(-1.70,.28),(-.20,.28),(-.09,.41),
        (-.09,4.35),(-.24,4.47),(-1.56,4.47),(-1.70,4.31)],-.98,-.89,'Wall',wardrobe)
    profile_solid('Wardrobe_Panel_Inset',[(-1.52,.56),(-.30,.56),(-.30,4.16),
        (-.43,4.29),(-1.52,4.29)],-.996,-.984,'MetalDark',wardrobe)
    for h in (.78,.88,.98):
        box('Wardrobe_Louvre',(-.91,h,-1.012),(.93,.018,.025),'Sign',wardrobe)
    box('Wardrobe_Recessed_Pull',(-.38,2.42,-1.016),(.12,.03,.50),'Sign',wardrobe)
    for h in (.26,4.49):
        box('Wardrobe_Slide_Track',(0,h,-.91),(3.45,.10,.045),'MetalDark',wardrobe)
    rail=cylinder('Wardrobe_Hanging_Rail',(.90,4.03,.10),.035,1.60,'Sign',wardrobe,12)
    rail.rotation_euler.y=math.pi/2
    for i,(cx,mat) in enumerate(((.51,'Fabric_Red'),(1.27,'Rug'))):
        z=.06+i*.11
        pipe('Suit_Hanger',[(cx-.30,3.62,z),(cx,3.91,z),(cx+.30,3.62,z),(cx-.30,3.62,z)],.018,'Sign',wardrobe)
        pipe('Hanger_Hook',[(cx,3.91,z),(cx+.05,4.06,z),(cx,4.10,z),(cx-.05,4.06,z)],.018,'Sign',wardrobe)
        outline=[(cx-.18,3.69),(cx-.39,3.54),(cx-.47,3.03),(cx-.27,2.98),
                 (cx-.23,3.26),(cx-.22,2.18),(cx+.22,2.18),(cx+.23,3.26),
                 (cx+.27,2.98),(cx+.47,3.03),(cx+.39,3.54),(cx+.18,3.69),
                 (cx+.10,3.52),(cx-.10,3.52)]
        outline=[(cx+(x-cx)*.72,h) for x,h in outline]
        coat=profile_solid('Crew_Jacket',outline,z-.11,z+.11,mat,wardrobe)
        bevel(coat,.025,1)
        box('Jacket_Zipper',(cx,2.89,z-.127),(.025,.014,1.25),'MetalDark',wardrobe)
        for side in (-1,1):
            box('Jacket_Pocket',(cx+side*.13,2.58,z-.132),(.13,.022,.17),'MetalDark',wardrobe)
    bpy.context.view_layer.update()
    transform=Matrix.Translation(Vector(xyz(12.85,0,7.5)))@Matrix.Rotation(math.pi/2,4,'Z')
    transforms=[(ob,transform@ob.matrix_world) for ob in wardrobe.children]
    wardrobe.location=xyz(12.85,0,7.5)
    bpy.context.view_layer.update()
    for ob,world in transforms:
        ob.matrix_world=world


def revision3_shop():
    # Opening on the left wall, with the shopkeeper standing behind the counter.
    box('Shop_Outer_Deck',(-15.7,.12,-6),(3.30,6.35,.24),'MetalDark',shop)
    box('Shop_Rear_Wall',(-17.34,2.48,-6),(.18,6.35,4.96),'MetalDark',shop)
    # A single closed mesh joins the two uprights and the shutter housing.
    # The sharp inner opening has no bevels or corner gaps.
    outer=[(-9.23,0),(-2.77,0),(-2.77,4.99),(-9.23,4.99)]
    inner=[(-8.98,.08),(-3.02,.08),(-3.02,4.59),(-8.98,4.59)]
    ring_vertices=[(x,y,z) for x in (-13.82,-14.24)
                   for outline in (outer,inner) for z,y in outline]
    ring_faces=[]
    for edge in range(4):
        nxt=(edge+1)%4
        ring_faces.extend(((edge,nxt,4+nxt,4+edge),
                           (8+nxt,8+edge,12+edge,12+nxt),
                           (edge,8+edge,8+nxt,nxt),
                           (4+nxt,12+nxt,12+edge,4+edge)))
    solid_mesh('Shop_Integrated_Frame',ring_vertices,ring_faces,'MetalDark',shop)
    for z in (-9.13,-2.87):
        box('Shop_Side_Return',(-15.69,2.48,z),(3.28,.18,4.96),'MetalDark',shop)
    for z in (-9.01,-2.99):
        box('Shop_Frame_Light',(-13.794,2.40,z),(.024,.025,4.23),'Glow_Cyan',shop)
    box('Shop_Ceiling',(-15.70,4.88,-6),(3.36,6.45,.20),'MetalDark',shop)
    box('Shop_Fascia',(-13.786,4.85,-6),(.035,5.50,.09),'Sign',shop)
    box('Shop_Fascia_Light',(-13.764,4.69,-6),(.022,5.80,.024),'Glow_Cyan',shop)
    box('Shop_Counter',(-15.32,1.48,-6),(.74,5.68,.24),'MetalDark',shop)
    box('Shop_Counter_Front',(-14.94,.84,-6),(.16,5.68,1.45),'Metal',shop)
    box('Shop_Counter_Edge',(-14.84,1.61,-6),(.04,5.48,.034),'Glow_Cyan',shop)
    for z in (-7.72,-6,-4.28):
        box('Shop_Counter_Panel',(-14.84,.83,z),(.025,1.52,1.15),'MetalDark',shop)
    shutter=box('Shop_Shutter',(-13.88,2.37,-6),(.10,5.87,4.35),'Metal',shop)
    shutter['lift']=True
    shutter.hide_render=True  # Open state reveals the counter in stage-one review.
    shutter.hide_set(True)


def revision3_cleanup():
    forbidden=('Loose_Cushion','Robot_Sign_Plaque','Robot_Icon_',
       'Hangar_Door_Light','Colour_Selector_Base','Suit_Palette_Button',
       'Palette_Status_Light','Mirror_Frame','Mirror_Placeholder',
       'Suit_Selection_Marker','Palette_Panel')
    for ob in list(scene.objects):
        if ob.type=='FONT' or ob.name.startswith(forbidden):
            bpy.data.objects.remove(ob,do_unlink=True)
    assert not any(ob.type=='FONT' for ob in scene.objects)
    assert not any(ob.name.startswith(forbidden) for ob in scene.objects)
    assert not any(ob.type=='MESH' and any(m.name.startswith('Glow_Cyan') for m in ob.data.materials)
                   for ob in groups['Prop_HangarDoor'].children)


def lounge_details():
    lounge_sofa()
    lounge_tv()
    lounge_table()
    lounge_doors()
    revised_layout()
    revision3_shop()
    finish_clutter()
    bpy.context.view_layer.update()
    lounge_walls()
    revision3_cleanup()


def write_unity_materials(report):
    """Keep material names, GUIDs and FBX remaps consistent without scene files."""
    import re
    import uuid
    import os
    def publish(path,text):
        temporary=path.with_name('.'+path.name+'.pending')
        temporary.write_text(text,encoding='utf-8')
        os.replace(temporary,path)
    def guid_for(path):
        meta=Path(str(path)+'.meta')
        if meta.exists():
            found=re.search(r'^guid: (\w+)',meta.read_text(),re.M)
            if found:
                return found.group(1)
        return uuid.uuid5(uuid.NAMESPACE_URL,'Nsc/Lobby/'+str(path.relative_to(OUT))).hex
    folder=OUT/'Materials'
    shader_path=OUT/'Shaders/LobbyWall.shader'
    wall_guid=guid_for(shader_path)
    publish(Path(str(shader_path)+'.meta'),
        'fileFormatVersion: 2\nguid: '+wall_guid+
        '\nShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    template=(folder/'Floor.mat').read_text()
    # A previous build's template may already have changed colours; replace each named property.
    material_guids={}
    for name,hex_color in palette.items():
        path=folder/(name+'.mat')
        material_guids[name]=guid_for(path)
        if name=='Glow_Cyan':
            continue
        source=path.read_text() if path.exists() else template
        source=re.sub(r'  m_Name: [^\n]*','  m_Name: '+name,source,count=1)
        values=[int(hex_color[i:i+2],16)/255 for i in (0,2,4)]
        if name=='Wall':
            source=re.sub(r'm_Shader: \{[^}]+\}',f'm_Shader: {{fileID: 4800000, guid: {wall_guid}, type: 3}}',source,count=1)
            values=[1,1,1]
        color='{r: %.8f, g: %.8f, b: %.8f, a: 1}'%tuple(values)
        for property_name in ('_BaseColor','_Color'):
            source=re.sub(r'(- '+property_name+r': )\{[^}]+\}',lambda m:m.group(1)+color,source)
        emission=values if name=='Screen' else [0,0,0]
        emission_text='{r: %.8f, g: %.8f, b: %.8f, a: 1}'%tuple(emission)
        source=re.sub(r'(- _EmissionColor: )\{[^}]+\}',lambda m:m.group(1)+emission_text,source)
        if name=='Screen':
            source=source.replace('m_ValidKeywords: []','m_ValidKeywords:\n  - _EMISSION')
        source=re.sub(r'(- _Smoothness: )[^\n]+',r'\g<1>'+('0.42' if name=='Screen' else '0.08'),source)
        publish(path,source)
        meta=Path(str(path)+'.meta')
        if not meta.exists():
            publish(meta,'fileFormatVersion: 2\nguid: '+material_guids[name]+
                '\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    importer_template=(OUT/'Prop_Sofa.fbx.meta').read_text()
    for asset in report['assets']:
        path=OUT/asset['file']
        meta=Path(str(path)+'.meta')
        source=meta.read_text() if meta.exists() else importer_template
        source=re.sub(r'^guid: \w+', 'guid: '+guid_for(path), source, count=1, flags=re.M)
        mapping='  externalObjects:\n'
        for name in asset['materials']:
            mapping+='  - first:\n      type: UnityEngine:Material\n      assembly: UnityEngine.CoreModule\n      name: '+name+'\n'
            mapping+='    second: {fileID: 2100000, guid: '+material_guids[name]+', type: 2}\n'
        start=source.index('  externalObjects:')
        end=source.index('  materials:',start)
        source=source[:start]+mapping+source[end:]
        source=re.sub(r'generateSecondaryUV: \d+', 'generateSecondaryUV: '+('0' if asset['file']=='Prop_HoloGlobe.fbx' else '1'),source)
        publish(meta,source)


# The crew lounge replaces the hangar. Existing modeling/export functions above
# retain the source designs needed for the approved full-build stage.

PREVIEW.mkdir(parents=True, exist_ok=True)
if bpy.app.background:
    bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.data.scenes.new(NAME + '_LoungePreview')
bpy.context.window.scene = scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.render.engine = 'CYCLES'
scene.cycles.samples = 16
scene.cycles.use_denoising = True
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.view_transform = 'Standard'
scene.world = bpy.data.worlds.new('Lounge_World')
scene.world.use_nodes = True
background = next(n for n in scene.world.node_tree.nodes if n.type == 'BACKGROUND')
background.inputs['Color'].default_value = (.35,.40,.55,1)
background.inputs['Strength'].default_value = .6
palette = {'Wall':'343B70','Floor':'B9C6D6','Rug':'4FB6E0','Fabric_Red':'D8434F',
           'Wood':'8A5A3C','MetalDark':'2B2F36','Glow_Cyan':'4FD8FF',
           'Screen':'2EA3FF','Sign':'FFFFFF'}
mats = {key:material(key,value,emission=.25 if key in ('Glow_Cyan','Screen') else 0)
        for key,value in palette.items()}
root = bpy.data.objects.new(NAME,None)
scene.collection.objects.link(root)
groups = {}
shell = group('Room_Shell')
box('Floor',(0,-.10,0),(28,28,.20),'Floor',shell)
walls = {
    'front':box('Wall_Front',(0,6,-14.15),(28.6,.3,12),'Wall',shell),
    'back':box('Wall_Back',(0,6,14.15),(28.6,.3,12),'Wall',shell),
    'right':box('Wall_Right',(14.15,6,0),(.3,28,12),'Wall',shell),
}
# One manifold wall mesh surrounds the shop opening without seams between pieces.
wall_vertices=[(x,y,z) for x in (-14.3,-14.0)
               for y in (0,4.95,12) for z in (-14,-9.2,-2.8,14)]
wall_front=[(0,1,5,4),(2,3,7,6),
            (4,5,9,8),(5,6,10,9),(6,7,11,10)]
wall_faces=list(wall_front)+[tuple(i+12 for i in reversed(face)) for face in wall_front]
edge_counts={}
for face in wall_front:
    for a,b in zip(face,face[1:]+face[:1]):
        key=tuple(sorted((a,b)))
        edge_counts[key]=edge_counts.get(key,0)+1
for a,b in edge_counts:
    if edge_counts[(a,b)]==1:
        wall_faces.append((a,b,b+12,a+12))
walls['left']=solid_mesh('Wall_Left_Continuous',wall_vertices,wall_faces,'Wall',shell)
box('Shop_Niche_Back',(-17.45,2.5,-6),(.3,6.4,5),'Wall',shell)
for z in (-9.2,-2.8):
    box('Shop_Niche_Return',(-15.75,2.5,z),(3.4,.3,5),'Wall',shell)
box('Shop_Niche_Top',(-15.75,5.08,-6),(3.6,6.7,.16),'Wall',shell)
ceiling = [cylinder('Ceiling_Round_Light',(0,11.8,1),3.0,.14,'Sign',shell,48)]

tv = group('Prop_TV',(0,0,12))
box('TV_Storage_Cabinet',(0,.9,12),(11,2.2,1.8),'Wood',tv)
box('TV_Frame',(0,5.4,12.35),(10.7,.3,6.1),'MetalDark',tv)
box('TV_Screen',(0,5.4,12.18),(10.4,.025,5.85),'Screen',tv)
for x in (-5.0,5.0):
    box('TV_Speaker',(x,2.14,11.62),(.62,.62,.68),'MetalDark',tv)

table = group('Prop_RoundTable',(0,0,3))
cylinder('Round_Rug',(0,.015,3),4.5,.03,'Rug',table,64)
cylinder('Table_Underside',(0,.54,3),2.43,.08,'MetalDark',table,48)
cylinder('Table_Wood_Top',(0,.59,3),2.5,.06,'Wood',table,48)
cylinder('Table_Luminous_Hatch',(0,.625,3),1.6,.01,'Glow_Cyan',table,48)
# The thin tabletop leaves its underside empty for the separately loaded globe.
# A primitive sphere only marks the existing globe's new size in this blockout.
globe = group('PREVIEW_ONLY_ExistingGlobeEnvelope',(0,3.0,3))
sphere('Existing_Globe_3m_Envelope',(0,3.0,3),1.5,'Glow_Cyan',globe,24,12)

sofa = group('Prop_Sofa',(0,0,3))
bpy.context.view_layer.update()
# Five broad cylindrical sectors establish the curved sofa's seat proportions.
def sofa_sector(name, inner, outer, bottom, top, start, end, mat, segments):
    vertices=[]
    for height in (bottom,top):
        for radius in (inner,outer):
            for i in range(segments+1):
                angle=math.radians(start+(end-start)*i/segments)
                vertices.append((radius*math.sin(angle),height,3-radius*math.cos(angle)))
    stride=segments+1
    faces=[]
    for i in range(segments):
        faces.extend([(i,i+1,stride+i+1,stride+i),
                      (2*stride+i,3*stride+i,3*stride+i+1,2*stride+i+1),
                      (i,2*stride+i,2*stride+i+1,i+1),
                      (stride+i,stride+i+1,3*stride+i+1,3*stride+i)])
    faces.extend([(0,stride,3*stride,2*stride),
                  (segments,2*stride+segments,3*stride+segments,stride+segments)])
    return solid_mesh(name,vertices,faces,mat,sofa)

sofa_sector('Sofa_Base',6.03,7.97,0,.8,-60,60,'MetalDark',30)
for i in range(5):
    start=-60+i*24+.12
    end=-60+(i+1)*24-.12
    sofa_sector('Sofa_Seat',6,8,.8,1.2,start,end,'Fabric_Red',6)
    sofa_sector('Sofa_Back',7.7,8,1.2,2.4,start,end,'Fabric_Red',6)
assert sum(ob.name.startswith('Sofa_Seat') for ob in sofa.children)==5
bpy.context.view_layer.update()
for ob in sofa.children:
    if ob.name.startswith('Sofa_Seat'):
        for vertex in ob.data.vertices:
            point=ob.matrix_world@vertex.co
            radius=math.hypot(point.x,-point.y-3)
            assert abs(radius-6)<.001 or abs(radius-8)<.001
for degrees in (-60,60):
    angle=math.radians(degrees)
    ob=box('Sofa_Arm',(7*math.sin(angle),1.4,3-7*math.cos(angle)),
           (.36,2,1.0),'Fabric_Red',sofa)
    ob.rotation_euler.z=-angle
for degrees in (-43,-18,39):
    angle=math.radians(degrees)
    ob=box('Loose_Cushion',(7.24*math.sin(angle),1.62,3-7.24*math.cos(angle)),
           (.86,.35,.82),'Rug',sofa)
    ob.rotation_euler.z=-angle+math.radians(17 if degrees<0 else -21)

for name,x,label in (('Prop_HangarDoor',-8.5,'BAY'),('Prop_ToiletDoor',8.5,'WC')):
    door=group(name,(x,0,13.8))
    box('Door_Frame',(x,3,13.8),(3.2,.3,6),'MetalDark',door)
    box('Door_Leaf',(x,2.95,13.62),(2.83,.04,5.6),'Wall',door)
    sign(label,(x,5.3,13.58),.65,door)
    if x>0:
        box('Mirror_Frame',(11.3,2.75,13.8),(1.65,.16,4.7),'MetalDark',door)
        box('Mirror_Placeholder',(11.3,2.75,13.70),(1.48,.03,4.5),'Sign',door)
        box('Palette_Panel',(11.3,2.7,13.63),(1.1,.08,.65),'Glow_Cyan',door)
        cylinder('Suit_Selection_Marker',(8.5,.012,10.8),.7,.024,'Rug',door,32)

# Load the original source meshes, so repeated exports cannot transform an export twice.
shop = group('Prop_ShopBooth',(-14,0,-6))
reuse_original_assets(include_globe=FULL)
clutter=group('Prop_Clutter')
# Clutter stays in grouped wall-side pockets; the table-to-sofa aisle is empty.
def clutter_box(name,pos,size,mat,angle=0):
    ob=box(name,pos,size,mat,clutter)
    ob.rotation_euler.z=math.radians(angle)
    return ob

# The cabinet is mid-use: two uneven piles, a few loose cases, and an empty patch.
for i in range(6):
    clutter_box('Game_Case_Pile',(-3.7+(.06 if i%2 else -.05),1.85+i*.10,11.43+(i%3)*.035),
                (1.07,.67,.10),('Rug','Wall','Sign','Fabric_Red')[i%4],[-9,5,12,-2,17,3][i])
for i in range(2):
    clutter_box('Small_Game_Pile',(-2.02,1.85+i*.10,11.8),
                (.78,.53,.10),('Sign','Rug')[i],i*21-13)
clutter_box('Loose_Game_Case',(-.93,1.86,11.27),(.86,.58,.12),'Fabric_Red',29)
clutter_box('Cabinet_Snack_Box',(-2.65,2.055,12.38),(.51,.43,.51),'Rug',-16)
cylinder('Cabinet_Drink',(-.02,2.07,11.72),.17,.54,'Sign',clutter,16)
clutter_box('Cabinet_Controller',(2.8,1.92,11.25),(.69,.38,.24),'MetalDark',-32)
clutter_box('Unsorted_Game_Case',(4.02,1.85,11.92),(.82,.61,.10),'Rug',-11)

# Table clutter concentrates near the occupied seats, clear of the central hatch.
for x,z,angle in ((-.67,4.94,-32),(1.91,3.60,11)):
    clutter_box('Game_Controller_Blockout',(x,.73,z),(.55,.34,.22),'MetalDark',angle)
for x,z,height in ((.15,5.12,.55),(1.90,2.22,.42)):
    cylinder('Table_Drink',(x,.62+height/2,z),.16,height,'Sign',clutter,16)
clutter_box('Table_Snack_Packet',(-1.83,.73,2.27),(.52,.42,.22),'Fabric_Red',38)
clutter_box('Table_Loose_Case',(-1.98,.66,3.33),(.36,.60,.08),'Rug',-14)

# One low shelf sits off-centre on the left wall.
x,z=-12.8,2.1
for height in (.10,1.25,2.4):
    clutter_box('Clutter_Shelf',(x,height,z),(1.25,3.7,.16),'Wood')
for dz in (-1.75,1.75):
    clutter_box('Shelf_End',(x,1.25,z+dz),(1.25,.15,2.35),'Wood')
for i in range(4):
    clutter_box('Shelf_Game_Case',(x,.67,z-1.25+i*.24),(.84,.18,.98),
                ('Rug','Fabric_Red','Wall','Sign')[i],0)
for i in range(3):
    clutter_box('Shelf_Flat_Game_Pile',(x-.06,.24+i*.12,z+1.07),
                (.87,.68,.12),('Wall','Sign','Rug')[i],i*6-7)
clutter_box('Shelf_Snack_Carton',(x,1.70,z-1.15),(.88,.68,.72),'Fabric_Red',-6)
clutter_box('Shelf_Low_Carton',(x,1.53,z+.23),(.77,.93,.40),'Sign',9)
cylinder('Shelf_Drink',(x,1.60,z+1.26),.21,.54,'Rug',clutter,16)
for i in range(4):
    clutter_box('Shelf_Top_Game_Pile',(x,2.53+i*.10,z+.85-i*.025),
                (.84,.67,.10),('Rug','Wall','Fabric_Red','Sign')[i],13-i*7)
clutter_box('Shelf_Top_Box',(x,2.79,z-.63),(.99,.85,.62),'Wood',-7)

# Partly unpacked boxes form a broad irregular cluster on the right.
def open_carton(name,x,z,width,depth,height,angle):
    pieces=[]
    pieces.append(clutter_box(name+'_Bottom',(x,.06,z),(width,depth,.12),'Wood'))
    for side in (-1,1):
        pieces.append(clutter_box(name+'_Side',(x+side*(width/2-.06),height/2,z),
                                  (.12,depth,height),'Wood'))
        pieces.append(clutter_box(name+'_End',(x,height/2,z+side*(depth/2-.06)),
                                  (width-.24,.12,height),'Wood'))
    # Folded flaps lie on the floor, exposing the empty box interior.
    for side in (-1,1):
        pieces.append(clutter_box(name+'_Flap',(x+side*(width/2+.22),.04,z),
                                  (.44,depth,.08),'Wood'))
    pivot=Vector(xyz(x,0,z))
    from mathutils import Matrix
    rot=Matrix.Rotation(math.radians(angle),4,'Z')
    bpy.context.view_layer.update()
    for ob in pieces:
        ob.matrix_world=Matrix.Translation(pivot)@rot@Matrix.Translation(-pivot)@ob.matrix_world

open_carton('Open_Supply_Box',11.65,5.9,1.4,1.62,.95,-17)
clutter_box('Unpacked_Carton',(12.70,.36,8.12),(1.0,.94,.72),'Sign',26)
clutter_box('Unpacked_Carton',(11.18,.43,8.91),(.92,1.30,.86),'Wood',-11)
clutter_box('Box_Content',(11.64,.38,5.93),(.70,.63,.52),'Rug',-10)
clutter_box('Floor_Game_Case',(11.27,.07,4.12),(.82,.58,.14),'Fabric_Red',34)
for i in range(3):
    clutter_box('Unpacked_Game_Pile',(12.88,.06+i*.12,3.49),
                (.78,.55,.12),('Rug','Sign','Wall')[i],[-26,9,-5][i])

# Cushions are tossed apart rather than repeated stacks.
for x,z,w,d,h,angle,mat in ((-11.15,5.18,1.2,.94,.40,31,'Fabric_Red'),
                           (-12.42,5.89,.92,1.08,.44,-19,'Rug'),
                           (11.6,-4.53,1.13,.94,.42,42,'Wall')):
    clutter_box('Spare_Cushion',(x,h/2,z),(w,d,h),mat,angle)
clutter_box('Game_Case_By_Cushion',(12.45,.055,-5.36),(.74,.49,.11),'Sign',-23)

for x,z,height in ((-11.7,10.2,2.8),(12.6,-1.0,1.9)):
    cylinder('Plant_Pot',(x,.5,z),.56,1.0,'Wood',clutter,12)
    sphere('Plant_Crown',(x,1+(height-1)/2,z),.76,'Rug',clutter,12,8).scale.z=(height-1)/1.52

# A single reading lamp serves the loose cushion beside the sofa.
x,z=12.75,-3.36
cylinder('Floor_Lamp_Foot',(x,.08,z),.55,.16,'MetalDark',clutter,20)
cylinder('Floor_Lamp_Stem',(x,1.60,z),.075,2.88,'MetalDark',clutter,12)
cylinder('Floor_Lamp_Shade',(x,3.12,z),.63,.70,'Sign',clutter,16)

clutter_box('Crew_Noticeboard',(-13.8,5.2,3.1),(.12,4.0,2.4),'Wood')
for height,z,width,height_size,tilt,mat in ((5.62,1.68,.76,.74,12,'Sign'),
        (4.88,2.29,.69,1.03,-9,'Rug'),(5.72,3.25,.96,.71,-14,'Fabric_Red'),
        (4.78,4.12,.82,.80,7,'Sign'),(5.63,4.48,.46,.44,19,'Rug')):
    ob=clutter_box('Pinned_Notice',(-13.72,height,z),(.035,width,height_size),mat)
    ob.rotation_euler.x=math.radians(tilt)

if FULL:
    lounge_details()

reference=group('PREVIEW_ONLY_PlayerScale',(0,0,-9.5))
cylinder('Player_Capsule',(0,1.75,-9.5),.65,2.2,'Sign',reference)
sphere('Capsule_Bottom',(0,.65,-9.5),.65,'Sign',reference)
sphere('Capsule_Top',(0,2.85,-9.5),.65,'Sign',reference)
assert len(walls)==4
assert 6*1.10-3.55>=3 if FULL else 6-2.5>=3
assert 14-8*math.sin(math.pi/3)>.3+3  # side aisle exceeds 3 m
bpy.context.view_layer.update()
for ob in scene.objects:
    if ob.type!='MESH' or ob.parent in (shell,reference):
        continue
    vs=[ob.matrix_world@Vector(v) for v in ob.bound_box]
    x0,x1=min(p.x for p in vs),max(p.x for p in vs)
    z0,z1=min(-p.y for p in vs),max(-p.y for p in vs)
    assert not (x0<6 and x1>-6 and z0<-8 and z1>-12),ob.name
    if ob.parent==clutter:
        y0=min(p.z for p in vs)
        if y0<.5:
            assert all(math.hypot(p.x,-p.y-3)>9.8 for p in vs),ob.name
if STAGE == 'full' and '--live-review' not in sys.argv:
    export_report=export_assets()
    write_unity_materials(export_report)

area('Lounge_Soft_Light',(0,10,1),1600,12,(0,0,3))
area('Lounge_Front_Fill',(0,8,-9),800,10,(0,2,5))
camera=bpy.data.objects.new('PREVIEW_ONLY_Camera',bpy.data.cameras.new('LoungeCamera'))
scene.collection.objects.link(camera)
scene.camera=camera
camera.data.clip_end=200
render('front',(32,29,-38),(-1,3,1),hidden=(walls['front'],walls['right'],*ceiling),ortho=46)
render('top',(0,48,.001),(0,0,0),hidden=ceiling,ortho=45)
render('player',(0,5,-13),(0,4,5))
render('shop',(1,4,-8),(-14,2.5,-6))
render('tv_wall',(10,5,5),(0,5.4,13.65))
bpy.context.preferences.filepaths.save_version=0
bpy.context.preferences.filepaths.file_preview_type='NONE'
if '--live-review' not in sys.argv:
    import os
    destination=ROOT/'tools/blender'/('Lobby_Room_full.blend' if STAGE=='full' else 'Lobby_Room_preview.blend')
    temporary=destination.with_name('.'+destination.name)
    bpy.ops.wm.save_as_mainfile(filepath=str(temporary))
    os.replace(temporary,destination)
print('LOUNGE_VALIDATION',STAGE,len(scene.objects),'objects')
