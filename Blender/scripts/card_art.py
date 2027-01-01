"""Renders the pictures on the cards and the small symbols of the interface from the models of the asset library.

    blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/card_art.py -- [--only Timber,Patrol] [--sheet out.png]

Every picture is rendered without a background. The field behind it (colour, hexagon, shadow) is painted here with numpy,
so changing a colour does not need a new model.
"""
import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import board_objects  # noqa: E402
import palette  # noqa: E402
import pieces  # noqa: E402
import props  # noqa: E402
from meshkit import Kit, rng_for  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
# Not the game's own folder: most pictures there are painted now, and a render must not replace them by accident.
OUT = os.path.join(ROOT, "Blender", "card_renders")
CARD = (384, 512)
ICON = (128, 128)
CREAM = (0.965, 0.925, 0.845)
TEAM = (0.62, 0.13, 0.09, 1.0)

# name: (maker, field colour, turn in degrees)
RESOURCES = {
    "Timber": (props.res_timber, (0.24, 0.43, 0.25), 32),
    "Clay": (props.res_clay, (0.72, 0.36, 0.22), 28),
    "Grain": (props.res_grain, (0.88, 0.64, 0.20), 0),
    "Wool": (props.res_wool, (0.52, 0.66, 0.36), 15),
    "Ore": (props.res_ore, (0.36, 0.46, 0.63), 10),
}


def hexagon(kit, r, z0, z1, color, side):
    ring = lambda q, z: [(q * math.cos(math.tau * i / 6), q * math.sin(math.tau * i / 6), z) for i in range(6)]
    kit.rings([ring(r, z0), ring(r, z1 - 0.012)], side, cap_top=False)
    kit.rings([ring(r, z1 - 0.012), ring(r - 0.012, z1)], color)


def stage(top, side):
    kit = Kit()
    hexagon(kit, 0.42, -0.10, 0.0, top, side)
    return kit


def patrol(rng):
    kit = stage("dune", "sandstone")
    kit.add(pieces.raider("OBJ_Raider_01"), scale=1.55)
    for x, y, s in ((-0.27, 0.06, 0.10), (0.27, 0.10, 0.12), (0.20, -0.20, 0.06), (-0.2, -0.2, 0.05)):
        kit.add(props.rock(rng, s, "stone"), x, y)
    kit.add(props.grass_tuft(rng, .15, "leaf_warm"), -.18, .2)
    return kit


def landmark(rng):
    kit = stage("grass", "earth")
    kit.add(pieces.city("PCE_City_01"), rot=0.5, scale=1.45)
    for x, y in ((-0.3, 0.0), (0.3, 0.08), (-0.2, 0.24), (0.18, 0.27)):
        kit.add(props.broadleaf(rng, 0.17, "leaf"), x, y)
    for x, y in ((0.27, -0.16), (-0.25, -0.2), (0.02, -0.32)):
        kit.add(props.bush(rng, 0.04), x, y)
    return kit


def road_crew(rng):
    kit = stage("grass2", "earth")
    for i in (-0.5, 0.5):
        kit.add(pieces.road("PCE_Road_01"), i * 0.315, -0.195, 0, 0, 0.46)
    kit.add(props.cart(rng), -0.13, 0.08, 0, -0.9, 2.7)
    kit.add(props.log_pile(6, 0.17, 0.024), 0.22, 0.15, 0, 0.3, 1.35)
    kit.add(props.barrel(), -0.32, -0.08, scale=1.9)
    kit.add(props.brick_stack(rng, 3, 3), 0.245, -0.045, 0, 0.6, 1.15)
    return kit


def windfall(rng):
    kit = stage("grass3", "earth")
    kit.add(props.crate(0.19), -0.15, 0.13, 0, 0.2)
    kit.add(props.crate(0.16), 0.14, 0.17, 0, -0.3)
    kit.add(props.res_wool(rng), 0.14, 0.16, 0.16, 0, 1.45)
    kit.add(props.res_grain(rng), -0.15, 0.12, 0.19, 0, 1.75)
    kit.add(props.res_ore(rng), 0.22, -0.08, 0, 0.4, 1.6)
    kit.add(props.res_timber(rng), -0.20, -0.13, 0, 0.6, 1.5)
    kit.add(props.res_clay(rng), 0.03, -0.24, 0, 0.3, 1.45)
    return kit


def levy(rng):
    kit = stage("sand", "sandstone")
    kit.add(props.cart(rng), 0.08, 0.06, 0, 0.7, 3.5)
    kit.add(props.crate(0.17), -0.24, 0.07, 0, 0.3)
    kit.add(props.crate(0.12), -0.23, 0.07, 0.17, 0.7)
    kit.add(props.barrel(), -0.13, -0.21, scale=2.5)
    kit.add(props.barrel(), 0.01, -0.28, scale=2.0)
    kit.add(props.hay_bale(rng), 0.25, -0.18, 0, 0.5, 1.7)
    return kit


SCENES = {
    "Patrol": (patrol, (0.42, 0.24, 0.27)),
    "Landmark": (landmark, (0.80, 0.56, 0.27)),
    "RoadCrew": (road_crew, (0.29, 0.47, 0.50)),
    "Windfall": (windfall, (0.35, 0.50, 0.33)),
    "Levy": (levy, (0.44, 0.36, 0.55)),
}

# symbols only
PIECES = {
    "Road": (lambda rng: pieces.road("PCE_Road_01"), 35),
    "Settlement": (lambda rng: pieces.settlement("PCE_Settlement_01"), 30),
    "City": (lambda rng: pieces.city("PCE_City_01"), 30),
}


def material(image, name, tint=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    shader = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = 0.85
    color = tex.outputs["Color"]
    if tint:
        mix = nodes.new("ShaderNodeVectorMath")
        mix.operation = "MULTIPLY"
        mix.inputs[1].default_value = tint[:3]
        links.new(color, mix.inputs[0])
        color = mix.outputs[0]
    links.new(color, shader.inputs["Base Color"])
    return mat


def studio():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.color_mode = "RGBA"
    camera = bpy.data.objects.new("CAM", bpy.data.cameras.new("CAM"))
    camera.data.type = "ORTHO"
    scene.collection.objects.link(camera)
    scene.camera = camera
    for energy, rotation, color in ((4.2, (0.75, 0.1, -0.75), (1, 0.94, 0.85)), (1.1, (0.9, 0, 1.2), (0.75, 0.86, 1))):
        sun = bpy.data.objects.new("SUN", bpy.data.lights.new("SUN", "SUN"))
        sun.data.energy, sun.data.angle, sun.data.color = energy, 0.08, color
        sun.rotation_euler = rotation
        scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.8, 0.9, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.65
    return scene, camera


def shoot(scene, camera, obj, size, fill, pitch):
    """Renders one object, framed by its outline, and returns its pixels with row 0 at the bottom."""
    pitch = math.radians(pitch)
    right, up = Vector((1, 0, 0)), Vector((0, math.sin(pitch), math.cos(pitch)))
    points = [obj.matrix_world @ v.co for v in obj.data.vertices]
    us, vs = [p.dot(right) for p in points], [p.dot(up) for p in points]
    aspect = size[0] / size[1]
    height = max(max(vs) - min(vs), (max(us) - min(us)) / aspect) / fill
    back = Vector((0, -math.cos(pitch), math.sin(pitch)))
    camera.data.ortho_scale = max(height, height * aspect)
    camera.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    camera.location = right * (max(us) + min(us)) / 2 + up * (max(vs) + min(vs)) / 2 + back * 10
    scene.render.resolution_x, scene.render.resolution_y = size
    path = os.path.join(tempfile.gettempdir(), f"hexoria-card-{os.getpid()}.png")
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(path, check_existing=False)
    pixels = np.array(image.pixels[:], dtype=np.float32).reshape(size[1], size[0], 4)
    bpy.data.images.remove(image)
    os.remove(path)
    return pixels


def blur(a, r):
    kernel = np.ones(2 * r + 1) / (2 * r + 1)
    for _ in range(3):
        a = np.apply_along_axis(lambda m: np.convolve(m, kernel, "same"), 0, a)
        a = np.apply_along_axis(lambda m: np.convolve(m, kernel, "same"), 1, a)
    return a


def over(base, color, alpha):
    return base * (1 - alpha[..., None]) + np.asarray(color) * alpha[..., None]


def hex_distance(size, center):
    y, x = np.mgrid[0:size[1], 0:size[0]].astype(np.float32)
    x, y = np.abs(x - center[0]), np.abs(y - center[1])
    return np.maximum(x, x * 0.5 + y * 0.8660254)  # flat left and right, a point at the top


def field(size, tint, center, radius, medal):
    """The painted ground of a card: a tint that lightens upwards, rings of hexagons, and a hexagon to stand on."""
    y = np.linspace(0, 1, size[1], dtype=np.float32)[:, None, None]
    ground = np.broadcast_to(np.asarray(tint) * (0.80 + 0.32 * y), (size[1], size[0], 3)).copy()
    d = hex_distance(size, center)
    for k, r in enumerate((1.22, 1.46, 1.74, 2.06)):
        ring = np.clip(3.0 - np.abs(d - radius * r), 0, 1) * (0.20 - 0.035 * k)
        ground = over(ground, CREAM, ring)
    edge = np.clip(radius - d + 0.5, 0, 1)
    inner = np.clip(radius * 0.94 - d + 0.5, 0, 1)
    ground = over(ground, CREAM, edge)
    return over(ground, medal, inner)


def place(ground, picture, shift, strength=0.34):
    alpha = picture[..., 3]
    shadow = blur(np.roll(alpha, shift, axis=(0, 1)), 7) * strength
    ground = over(ground, (0.12, 0.09, 0.07), shadow)
    return over(ground, picture[..., :3], alpha)


def back():
    """The side of a card that gives nothing away."""
    ink, bronze = (0.085, 0.13, 0.165), (0.76, 0.57, 0.35)
    ground = np.broadcast_to(np.asarray(ink), (CARD[1], CARD[0], 3)).astype(np.float32).copy()
    d = hex_distance(CARD, (CARD[0] / 2, CARD[1] / 2))
    for k in range(10):
        r = CARD[0] * (0.12 + 0.10 * k)
        ground = over(ground, bronze, np.clip((5 if k == 2 else 2.5) - np.abs(d - r), 0, 1) * (0.95 if k == 2 else 0.32))
    return over(ground, bronze, np.clip(CARD[0] * 0.10 - d + 0.5, 0, 1))


def save(name, pixels):
    h, w = pixels.shape[:2]
    if pixels.shape[2] == 3:
        pixels = np.dstack([pixels, np.ones((h, w))])
    image = bpy.data.images.new(name, w, h, alpha=True)
    image.pixels.foreach_set(np.clip(pixels, 0, 1).astype(np.float32).ravel())
    image.filepath_raw, image.file_format = os.path.join(OUT, name + ".png"), "PNG"
    image.save()
    if "--publish" in sys.argv:
        assets = os.path.join(ROOT, "Hexoria", "Assets")
        image.filepath_raw = os.path.join(assets, "Art", "Cards", name + ".png")
        image.save()
        settings = bpy.context.scene.render.image_settings
        previous = settings.file_format, settings.quality
        settings.file_format, settings.quality = "WEBP", 90
        image.save_render(os.path.join(assets, "StreamingAssets", "Phone", name + ".webp"))
        settings.file_format, settings.quality = previous
    bpy.data.images.remove(image)
    print("[cards]", name)
    return pixels


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set(args[args.index("--only") + 1].split(",")) if "--only" in args else None
    wanted = lambda name: only is None or name in only
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    image = palette.write_png(os.path.join(tempfile.gettempdir(), "hexoria-card-palette.png"))
    mat, team = material(image, "MAT_HexoriaPalette"), material(image, "MAT_Team", TEAM)
    scene, camera = studio()
    made = []

    def build(kit, name, turn):
        obj = kit.to_object(name, mat, scene.collection, team)
        obj.rotation_euler = (0, 0, math.radians(turn))
        bpy.context.view_layer.update()
        return obj

    for name, (maker, tint, turn) in RESOURCES.items():
        if not wanted(name):
            continue
        obj = build(maker(rng_for(f"RES_{name}_01")), name, turn)
        save("ICO_" + name, shoot(scene, camera, obj, ICON, 0.94, 30))
        center, radius = (CARD[0] / 2, CARD[1] * 0.5), CARD[0] * 0.40
        picture = shoot(scene, camera, obj, CARD, 0.60, 30)
        medal = np.asarray(CREAM) * 0.90 + np.asarray(tint) * 0.10
        made.append(save("CARD_" + name, place(field(CARD, tint, center, radius, medal), picture, (-12, 8))))
        bpy.data.objects.remove(obj)

    for name, (maker, tint) in SCENES.items():
        if not wanted(name):
            continue
        obj = build(maker(rng_for("CARD_" + name)), name, 0)
        center, radius = (CARD[0] / 2, CARD[1] * 0.56), CARD[0] * 0.38
        picture = shoot(scene, camera, obj, CARD, 0.92, 30)
        light = np.clip(np.asarray(tint) * 1.0 + 0.30, 0, 1)
        made.append(save("CARD_" + name, place(field(CARD, tint, center, radius, light), picture, (-14, 6))))
        bpy.data.objects.remove(obj)

    for name, (maker, turn) in PIECES.items():
        if not wanted(name):
            continue
        obj = build(maker(rng_for("ICO_" + name)), name, turn)
        save("ICO_" + name, shoot(scene, camera, obj, ICON, 0.94, 32))
        bpy.data.objects.remove(obj)

    if wanted("Back"):
        made.append(save("CARD_Back", back()))
    if "--sheet" in args and made:
        sheet = np.concatenate(made, axis=1)
        out = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0], alpha=True)
        out.pixels.foreach_set(np.clip(sheet, 0, 1).astype(np.float32).ravel())
        out.filepath_raw, out.file_format = args[args.index("--sheet") + 1], "PNG"
        out.save()


if __name__ == "__main__":
    main()
