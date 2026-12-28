# Makes body.glb, the model the in-game tests put on the test boss: a round bird of plain shapes, whose parts hang on each other and
# are moved by actions with the names CBC plays by itself. Also an example of what a boss mod's model needs.
#
#   blender --background --python TestBoss/Models/make-body.py
import math
import os

import bpy

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30


def material(name, color, alpha=1.0, glow=False):
    made = bpy.data.materials.new(name)
    made.use_nodes = True
    surface = made.node_tree.nodes["Principled BSDF"]
    surface.inputs["Base Color"].default_value = (*color, 1)
    surface.inputs["Alpha"].default_value = alpha
    if alpha < 1:
        made.surface_render_method = "BLENDED"
    if glow:
        surface.inputs["Emission Color"].default_value = (*color, 1)
        surface.inputs["Emission Strength"].default_value = 1
    return made


BLACK = material("Black", (0.02, 0.025, 0.05))
BLUE = material("Blue", (0.02, 0.12, 0.5))
WHITE = material("White", (0.85, 0.87, 0.95))
GOLD = material("Gold", (0.9, 0.45, 0.03))
EYE = material("Eye", (1, 0.15, 0.05), glow=True)
SHELL = material("Shell", (0.3, 0.7, 1), alpha=0.35)


def picture(name, size, pixel):
    """A material with a picture; pixel(x, y) gives the colour, with y up"""
    made = bpy.data.images.new(name, size, size)
    made.pixels = [part for y in range(size) for x in range(size) for part in (*pixel(x / size, y / size), 1)]
    made.pack()
    look = material(name, (1, 1, 1))
    node = look.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = made
    look.node_tree.links.new(node.outputs["Color"], look.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    return look


# Red over green, with a white corner at the top left: it is seen at once when a picture is upside down or mirrored
BADGE = picture("Badge", 32, lambda x, y: (1, 1, 1) if x < 0.3 and y > 0.7 else (0.9, 0.1, 0.1) if y > 0.5 else (0.1, 0.7, 0.2))


def part(name, make, look, at=(0, 0, 0), size=(1, 1, 1), turn=(0, 0, 0), parent=None):
    make()
    made = bpy.context.object
    made.name = name
    # The shape is made as big as it is to be, so the part itself is at rest at 1: what hangs on it isn't stretched
    made.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    made.location = at
    made.rotation_euler = [math.radians(angle) for angle in turn]
    made.data.materials.append(look)
    made.parent = parent
    return made


def ball():
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=1)
    bpy.ops.object.shade_smooth()


def cone():
    bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=1, depth=2)


def plate():
    bpy.ops.mesh.primitive_plane_add(size=2)


def box():
    bpy.ops.mesh.primitive_cube_add(size=2)


# Its front is -Y, Blender's own front view
body = part("Body", ball, BLACK, size=(1, 1.35, 0.9))
part("Belly", ball, WHITE, at=(0, -0.25, -0.12), size=(0.86, 1.12, 0.83), parent=body)
head = part("Head", ball, BLACK, at=(0, -1.35, 0.45), size=(0.62, 0.62, 0.58), parent=body)
part("Beak", cone, GOLD, at=(0, -0.85, -0.05), size=(0.2, 0.2, 0.42), turn=(90, 0, 0), parent=head)
for side in (-1, 1):
    which = "L" if side > 0 else "R"
    part("Eye" + which, ball, EYE, at=(side * 0.36, -0.36, 0.26), size=(0.14, 0.14, 0.14), parent=head)
wings = []
for side in (-1, 1):
    which = "L" if side > 0 else "R"
    wing = part("Wing" + which, box, BLUE, at=(side * 0.8, 0, 0.25), size=(0.9, 0.55, 0.07), parent=body)
    # It turns where it is fastened
    for corner in wing.data.vertices:
        corner.co.x += side * 0.8
    part("Feather" + which, box, WHITE, at=(side * 1.35, 0.1, -0.02), size=(0.45, 0.4, 0.08), parent=wing)
    wings.append((side, wing))
tail = part("Tail", box, BLUE, at=(0, 1.2, 0.1), size=(0.28, 0.8, 0.06), parent=body)
for corner in tail.data.vertices:
    corner.co.y += 0.7
# Flat on its back, seen from above with its top towards the tail
part("Badge", plate, BADGE, at=(0, 0.35, 0.93), size=(0.4, 0.4, 1), parent=body)
shell = part("Shell", ball, SHELL, size=(1.9, 2.2, 1.3), parent=body)


def action(name, moves):
    """moves: (part, "location"/"rotation_euler"/"scale", [(second, value), ...])"""
    made = bpy.data.actions.new(name)
    made.use_fake_user = True
    for there, what, keys in moves:
        data = there.animation_data or there.animation_data_create()
        rest = tuple(getattr(there, what))
        data.action = made
        for second, value in keys:
            setattr(there, what, value)
            there.keyframe_insert(what, frame=round(second * 30))
        setattr(there, what, rest)
    # The export takes the actions that are on a track of each part ("Push Down" in the Action editor)
    for there in dict.fromkeys(there for there, _, _ in moves):
        data = there.animation_data
        slot = data.action_slot
        data.action = None
        strip = data.nla_tracks.new()
        strip.name = name
        strip = strip.strips.new(name, 0, made)
        strip.action_slot = slot


def flap(times, high, low):
    return [(wing, "rotation_euler", [(at, (0, -side * math.radians(high if i % 2 == 0 else low), 0)) for i, at in enumerate(times)]) for side, wing in wings]


action("Idle", flap([0, 0.5, 1], 25, -20) + [(tail, "rotation_euler", [(0, (0.1, 0, 0)), (0.5, (-0.1, 0, 0)), (1, (0.1, 0, 0))])])
action("Rage", flap([0, 0.15, 0.3], 60, -45))
action("Spawn", [(body, "scale", [(0, (0.05, 0.05, 0.05)), (0.7, (1.2, 1.2, 1.2)), (1, (1, 1, 1))])])
action("Hit", [(head, "rotation_euler", [(0, (0, 0, 0)), (0.1, (0.5, 0, 0)), (0.3, (0, 0, 0))])])
action("Skull", [(body, "rotation_euler", [(0, (0, 0, 0)), (0.5, (0, math.pi, 0)), (1, (0, 2 * math.pi, 0))])])
action("Death", [(body, "scale", [(0, (1, 1, 1)), (0.4, (1.3, 1.3, 1.3)), (2, (0.01, 0.01, 0.01))]),
                 (body, "rotation_euler", [(0, (0, 0, 0)), (2, (0, 0, 12))])])

target = os.path.join(os.path.dirname(os.path.abspath(__file__)), "body.glb")
bpy.ops.export_scene.gltf(filepath=target, export_format="GLB", export_yup=True, export_animation_mode="ACTIONS")
print("Made", target, os.path.getsize(target), "bytes")
