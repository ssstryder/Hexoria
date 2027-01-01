"""Renders the board seen from above, for the page on the phones: every kind of region, and the pieces in the team colours.

    blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/phone_art.py

The pictures go to the page's own folder; the houses beside the players' names (ICO_Team) go to
Blender/card_renders, to be copied to the game's card art. A region covers SPAN units, a little more than its hexagon, so that trees at the
rim are not cut off; app.js uses the same number.
"""
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import card_art  # noqa: E402
import palette  # noqa: E402
import pieces  # noqa: E402
import props  # noqa: E402
import terrain  # noqa: E402
from meshkit import rng_for  # noqa: E402

OUT = os.path.join(card_art.ROOT, "Hexoria", "Assets", "StreamingAssets", "Phone")
SPAN = 2.2
REGIONS = {"timber": "HEX_Forest_02", "clay": "HEX_Quarry_01", "grain": "HEX_Farmland_01", "wool": "HEX_Pasture_01",
           "ore": "HEX_Mountain_01", "desert": "HEX_Desert_01"}
# The team colours of the game (MatchTheme), as a screen shows them.
TEAMS = [(.76, .17, .15), (.16, .42, .78), (.96, .66, .10), (.95, .92, .84), (.45, .22, .62), (.10, .60, .56)]


def linear(c):
    return tuple(((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c)


def region(model):
    kit = terrain.TILES[model](model)
    for i, part in enumerate(terrain.LIFE.get(model, [])):
        if part["model"] in ("MillSails", "Cart"):
            spot = part["at"]
            make = props.mill_sails if part["model"] == "MillSails" else props.cart
            kit.add(make(rng_for(model)), spot["x"], spot["y"], spot["z"], part["turn"], part.get("scale", 1))
            continue
        if part["model"].find("Sheep") < 0:
            continue
        sheep = props.sheep(rng_for(f"phone{i}"))
        sheep.add(props.sheep_head(rng_for(f"head{i}")), 0, *props.SHEEP_NECK)
        spot = part["at"]
        kit.add(sheep, spot["x"], spot["y"], spot["z"], i * 1.9, terrain.SHEEP_SCALE * 1.25)
    return kit


def photograph(scene, camera, name, size, span, pitch, middle):
    """pitch 90 looks straight down."""
    pitch = math.radians(pitch)
    camera.data.ortho_scale = span
    camera.rotation_euler = (math.pi / 2 - pitch, 0, 0)
    camera.location = (0, -math.cos(pitch) * 10, middle + math.sin(pitch) * 10)
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.image_settings.file_format = "WEBP"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.quality = 82
    scene.render.filepath = os.path.join(OUT, name + ".webp")
    bpy.ops.render.render(write_still=True)
    print("[phone]", name)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    image = palette.write_png(os.path.join(bpy.app.tempdir, "palette.png"))
    mat = card_art.material(image, "MAT_HexoriaPalette")
    scene, camera = card_art.studio()

    def show(kit, name, team, turn, *view):
        obj = kit.to_object(name, mat, scene.collection, team)
        obj.rotation_euler = (0, 0, math.radians(turn))
        photograph(scene, camera, name, *view)
        bpy.data.objects.remove(obj)

    plain = card_art.material(image, "MAT_Team", linear(TEAMS[0]))
    buildings_only = "--buildings-only" in sys.argv
    routes_only = "--routes-only" in sys.argv
    if not buildings_only and not routes_only:
        for kind, model in REGIONS.items():
            show(region(model), "HEX_" + kind, plain, 0, 300, SPAN, 90, 0)
        if "--terrain-only" in sys.argv:
            return
    if not buildings_only:
        show(pieces.raider("OBJ_Raider_01"), "PCE_Raider", plain, 0, 128, 0.52, 40, 0.18)
    for i, color in enumerate(TEAMS):
        team = card_art.material(image, f"MAT_Team{i}", linear(color))
        if not buildings_only:
            show(pieces.road("PCE_Road_01"), f"PCE_Road_{i}", team, 0, 160, 0.70, 90, 0)
        if routes_only:
            continue
        show(pieces.settlement("PCE_Settlement_01"), f"PCE_Settlement_{i}", team, 30, 112, 0.42, 45, 0.09)
        show(pieces.city("PCE_City_01"), f"PCE_City_{i}", team, 30, 128, 0.52, 45, 0.13)
        # The house beside a player's name in the game itself
        house = pieces.settlement("PCE_Settlement_01").to_object("house", mat, scene.collection, team)
        house.rotation_euler = (0, 0, math.radians(30))
        bpy.context.view_layer.update()
        scene.render.image_settings.file_format = "PNG"
        card_art.save(f"ICO_Team_{i}", card_art.shoot(scene, camera, house, card_art.ICON, 0.94, 32))
        bpy.data.objects.remove(house)


if __name__ == "__main__":
    main()
