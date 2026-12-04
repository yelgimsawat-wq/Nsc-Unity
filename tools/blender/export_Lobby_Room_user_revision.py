"""Export the user's saved Blender revision without modifying their source scene.

blender --background tools/blender/Lobby_Room_revision3_user.blend \
  --python tools/blender/export_Lobby_Room_user_revision.py
"""
from pathlib import Path

import bpy


HERE = Path(__file__).resolve().parent
builder_path = HERE / 'build_Lobby_Room.py'
# Reuse the approved FBX layout, axis conversion, and round-trip checks. The
# builder's scene creation starts at this marker, so only its helpers run here.
builder = builder_path.read_text(encoding='utf-8').split('PREVIEW.mkdir(parents=True', 1)[0]
scope = {'__file__': str(builder_path), '__name__': 'lobby_room_builder_helpers'}
exec(compile(builder, str(builder_path), 'exec'), scope)

scene = bpy.data.scenes['Lobby_Room_Revision3_Preview']
bpy.context.window.scene = scene
scope['scene'] = scene
scope['root'] = scene.objects['Lobby_Room.004']
scope['STAGE'] = 'full'

groups = {
    obj.name.split('.')[0]: obj
    for obj in scene.objects
    if obj.parent == scope['root'] and obj.type == 'EMPTY'
    and not obj.name.startswith('PREVIEW_ONLY')
}
scope['groups'] = groups
scope['mats'] = {
    name: bpy.data.materials[name]
    for name in ('Wall', 'Floor', 'Rug', 'Fabric_Red', 'Wood', 'MetalDark',
                 'Metal', 'Paint_Yellow', 'Glow_Cyan', 'Screen', 'Sign')
}

# These three meshes were sculpted by the user outside the generated hierarchy.
# Include them in the wardrobe export while leaving the five separate white
# pillows to their existing Prop_Extras.fbx source.
for name in ('Plane.005', 'Plane.006', 'Plane.007'):
    obj = scene.objects[name]
    world = obj.matrix_world.copy()
    obj.parent = groups['Prop_Wardrobe']
    obj.matrix_world = world

# The user's three hangers are still in the Blender scene, but two ended up
# parented to spare wardrobe groups outside the exported room hierarchy.
# Bring those existing shapes into the same FBX as the rail and shirts.
for name in ('Hanger_Hook.001', 'Hanger_Hook.002'):
    obj = scene.objects[name]
    world = obj.matrix_world.copy()
    obj.parent = groups['Prop_Wardrobe']
    obj.matrix_world = world

report = scope['export_assets']()
print('USER_REVISION_EXPORTED', len(report['assets']), flush=True)

scope['camera'] = scene.camera
front_wall = next(o for o in scene.objects if o.name.split('.')[0] == 'Wall_Front')
right_wall = next(o for o in scene.objects if o.name.split('.')[0] == 'Wall_Right')
ceiling = tuple(o for o in scene.objects if o.name.split('.')[0] in
                ('Ceiling_Light_Housing', 'Ceiling_Light_Diffuser', 'Ceiling_Halo'))
scope['PREVIEW'].mkdir(parents=True, exist_ok=True)
scope['render']('front', (32, 29, -38), (-1, 3, 1),
                hidden=(front_wall, right_wall, *ceiling), ortho=46)
scope['render']('top', (0, 48, .001), (0, 0, 0), hidden=ceiling, ortho=45)
scope['render']('player', (0, 5, -13), (0, 4, 5))
scope['render']('shop', (1, 4, -8), (-14, 2.5, -6))
scope['render']('tv_wall', (10, 5, 5), (0, 5.4, 13.65))

def in_exported_room(obj):
    while obj:
        if obj == scope['root']:
            return True
        obj = obj.parent
    return False

# The source scene also contains a spare unmaterialed shirt over the red one.
# Keep that working copy out of this FBX-focused detail render.
working_copies = tuple(obj for obj in scene.objects
                       if obj.type in {'MESH', 'CURVE', 'FONT'}
                       and not in_exported_room(obj))
scope['render']('wardrobe', (8.5, 4.5, 6.6), (13, 3, 6.6),
                hidden=working_copies, ortho=4)
