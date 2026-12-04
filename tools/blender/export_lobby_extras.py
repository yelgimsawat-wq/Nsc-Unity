"""
ส่งออก "ของที่ผู้ใช้วางเพิ่มเอง" ในไฟล์ห้องล็อบบี้ (เช่นหมอนบนโซฟา) เป็น Prop_Extras.fbx ให้ Unity

ของเพิ่ม = วัตถุ MESH ที่อยู่ชั้นบนสุดของ scene (ไม่มี parent) — ห้องของ Codex อยู่ใต้ empty Lobby_Room* ทั้งหมดจึงไม่ติดมา
พิกัดในไฟล์เป็นแบบเดียวกับ build_Lobby_Room.py: Unity (x,y,z) = Blender (x,-z,y)
Unity กลับแกน X ตอนอ่าน FBX จึงกลับ X ในตัว mesh ก่อน (และกลับลำดับจุดของหน้า) แบบเดียวกับ Codex — วางที่ (0,0,0) ในฉากแล้วตรงตำแหน่ง

รัน:
  blender --background "C:/Users/<you>/Documents/lobby.blend" --python tools/blender/export_lobby_extras.py
ไม่ระบุ scene = ใช้ scene ที่ active ตอนเซฟไฟล์
"""
import os
import sys
import bpy

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..',
                   'Assets', '_Game', 'Art', 'Models', 'Lobby', 'Prop_Extras.fbx')
DEFAULT_MATERIAL = 'Sign'   # ไม่มีวัสดุ = ใช้สีขาวของ Codex (Unity จับคู่ตามชื่อ)

scene = bpy.context.scene
depsgraph = bpy.context.evaluated_depsgraph_get()
extras = [o for o in scene.objects if o.parent is None and o.type == 'MESH' and not o.hide_render
          and not o.name.startswith('PREVIEW_ONLY')]
if not extras:
    sys.exit('[export_lobby_extras] ไม่มีของที่วางเพิ่ม (MESH ชั้นบนสุด)')

vertices, faces, smooth, mat_index, mat_names = [], [], [], [], []
for ob in extras:
    data = ob.evaluated_get(depsgraph).to_mesh()
    offset = len(vertices)
    vertices.extend(((-v.x, v.y, v.z) for v in ((ob.matrix_world @ vert.co) for vert in data.vertices)))
    names = [m.name.split('.')[0] if m else DEFAULT_MATERIAL for m in data.materials] or [DEFAULT_MATERIAL]
    names = [DEFAULT_MATERIAL if n == 'Material' else n for n in names]   # วัสดุเปล่าของ Blender
    for poly in data.polygons:
        faces.append(tuple(offset + i for i in reversed(poly.vertices)))
        smooth.append(poly.use_smooth)
        name = names[min(poly.material_index, len(names) - 1)]
        if name not in mat_names:
            mat_names.append(name)
        mat_index.append(mat_names.index(name))
    print(f'[export_lobby_extras] + {ob.name} ({len(data.polygons)} faces)')
    ob.evaluated_get(depsgraph).to_mesh_clear()

mesh = bpy.data.meshes.new('Prop_Extras_Geometry')
mesh.from_pydata(vertices, [], faces)
for name in mat_names:
    mesh.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name))
for poly, index, s in zip(mesh.polygons, mat_index, smooth):
    poly.material_index = index
    poly.use_smooth = s
mesh.update()
root = bpy.data.objects.new('Prop_Extras', None)
ob = bpy.data.objects.new('Prop_Extras_Geometry', mesh)
ob.parent = root
# รันแบบ --background ไม่มีหน้าต่าง: ใส่ชั่วคราวใน scene เดิม เลือกเฉพาะสองตัวนี้แล้วส่งออก (ไม่เซฟไฟล์ .blend)
for o in scene.objects:
    o.select_set(False)
scene.collection.objects.link(root)
scene.collection.objects.link(ob)
root.select_set(True)
ob.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(
    filepath=os.path.abspath(OUT), use_selection=True, object_types={'MESH', 'EMPTY'},
    axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=True, apply_unit_scale=True, global_scale=1,
    use_mesh_modifiers=True, mesh_smooth_type='FACE', use_triangles=True)
print(f'[export_lobby_extras] wrote {os.path.abspath(OUT)} — {len(extras)} objects, {len(faces)} faces, materials {mat_names}')
