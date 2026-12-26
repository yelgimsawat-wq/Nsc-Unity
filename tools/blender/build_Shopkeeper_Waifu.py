"""Blockout preview for the lobby shopkeeper. Run with Blender 5.3 --background --python."""
from pathlib import Path
import math
import bpy
from mathutils import Vector

STAGE = "preview"
ROOT = Path(__file__).resolve().parents[2]
PREVIEW = ROOT / "Assets/_Game/Art/Models/Lobby/preview"

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

palette = {
    "Skin": (0.89, 0.64, 0.50, 1),
    "Hair": (0.227, 0.165, 0.133, 1),  # #3A2A22
    "Shirt": (0.92, 0.88, 0.77, 1),
    "Pants": (0.173, 0.227, 0.333, 1),  # #2C3A55
    "Hat": (0.847, 0.263, 0.231, 1),  # #D8433B
    "Shoes": (0.20, 0.23, 0.28, 1),
}

materials = {}
for name, color in palette.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = color
    materials[name] = mat

root = bpy.data.objects.new("Shopkeeper_Waifu", None)
bpy.context.collection.objects.link(root)

def finish(obj, name, material):
    obj.name = name
    obj.data.materials.append(materials[material])
    obj.parent = root
    return obj

def box(name, loc, size, material):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, name, material)

def sphere(name, loc, scale, material, segments=12, rings=6):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1, location=loc)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, name, material)

def cyl(name, loc, radius, depth, material, vertices=12, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=loc, rotation=rotation)
    return finish(bpy.context.object, name, material)

def wedge(name, vertices, material):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], [(0, 1, 2), (0, 2, 3), (0, 3, 1), (1, 3, 2)])
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, name, material)

# Blender -Y is the character's front; the pivot stays at the soles.
for side in (-1, 1):
    x = side * 0.28
    box("Shoe", (x, -0.11, 0.13), (0.43, 0.72, 0.26), "Shoes")
    box("Pant_Leg", (x, 0.02, 0.98), (0.47, 0.48, 1.48), "Pants")
    box("Pant_Cuff", (x, -0.01, 0.28), (0.48, 0.52, 0.16), "Pants")

box("Pants_Waist", (0, 0.02, 1.75), (1.03, 0.52, 0.28), "Pants")
box("Shirt_Torso", (0, 0, 2.39), (1.12, 0.60, 1.11), "Shirt")
box("Shirt_Collar_Left", (-0.19, -0.34, 2.93), (0.31, 0.08, 0.18), "Shirt")
box("Shirt_Collar_Right", (0.19, -0.34, 2.93), (0.31, 0.08, 0.18), "Shirt")
box("Shirt_Zipper", (0, -0.313, 2.34), (0.035, 0.018, 0.86), "Hair")
box("Wrench_Badge_Stem", (-0.34, -0.312, 2.53), (0.025, 0.02, 0.22), "Hair")
box("Wrench_Badge_Head", (-0.34, -0.312, 2.66), (0.13, 0.02, 0.025), "Hair")

for side in (-1, 1):
    x = side * 0.72
    box("Shirt_Sleeve", (x, 0, 2.74), (0.37, 0.50, 0.40), "Shirt")
    box("Bare_Arm", (x, 0, 2.15), (0.26, 0.30, 0.82), "Skin")
    sphere("Hand", (x, -0.03, 1.68), (0.18, 0.17, 0.20), "Skin", 8, 4)

box("Neck", (0, 0, 2.99), (0.24, 0.24, 0.22), "Skin")
sphere("Head", (0, -0.04, 3.39), (0.58, 0.45, 0.54), "Skin", 12, 6)
sphere("Hair_Cap", (0, 0.025, 3.70), (0.60, 0.46, 0.28), "Hair", 12, 4)
for side in (-1, 1):
    wedge("Hair_Side_Tuft", [(side*0.49,-0.25,3.75),(side*0.68,-0.22,3.57),
                              (side*0.54,-0.19,3.34),(side*0.40,-0.25,3.55)], "Hair")
    sphere("Eye_White", (side*0.22, -0.478, 3.40), (0.17, 0.025, 0.15), "Shirt", 8, 4)
    sphere("Eye_Iris", (side*0.22, -0.505, 3.40), (0.075, 0.012, 0.11), "Hair", 8, 4)
wedge("Hair_Bang", [(-0.12,-0.43,3.78),(0.18,-0.46,3.77),
                    (0.04,-0.49,3.47),(-0.14,-0.47,3.56)], "Hair")
box("Mouth", (0, -0.49, 3.17), (0.14, 0.012, 0.025), "Hair")

box("Hat_Crown", (0, 0.03, 3.93), (0.77, 0.55, 0.31), "Hat")
box("Hat_Brim", (0, -0.27, 3.79), (0.87, 0.28, 0.07), "Hat")
cyl("Hat_Round_Emblem", (0, -0.263, 3.95), 0.10, 0.025, "Shirt", 12,
    rotation=(math.pi/2, 0, 0))
cyl("Hat_Emblem_Center", (0, -0.282, 3.95), 0.045, 0.03, "Hair", 12,
    rotation=(math.pi/2, 0, 0))

if STAGE != "preview":
    raise RuntimeError("Full build and FBX export require approval of the preview.")

PREVIEW.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light = "STUDIO"
scene.display.shading.color_type = "MATERIAL"
scene.display.shading.show_shadows = True
scene.display.shading.show_cavity = True
scene.render.resolution_x = 1200
scene.render.resolution_y = 1200
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.camera = bpy.data.objects.new("Preview_Camera", bpy.data.cameras.new("Preview_Camera"))
bpy.context.collection.objects.link(scene.camera)
scene.camera.data.type = "ORTHO"
scene.camera.data.ortho_scale = 5.4

def render(tag, pos, look):
    scene.camera.location = pos
    scene.camera.rotation_euler = (Vector(look) - scene.camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = str(PREVIEW / f"Shopkeeper_Waifu_{tag}.png")
    bpy.ops.render.render(write_still=True)

render("front", (3.6, -7.2, 3.0), (0, 0, 2.0))
render("side", (6.8, -2.5, 3.0), (0, 0, 2.0))
print("SHOPKEEPER_PREVIEW_DONE height_m=4.085 no_fbx_export")
