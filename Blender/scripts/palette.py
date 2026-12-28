"""Hexoria master palette. Every model shares one gradient texture, so the whole board can use one material.

Each colour is a column; V runs from its shaded tone (bottom) to its lit tone (top).
Append new colours at the end: inserting one shifts the UVs of every exported model.
"""
COLUMNS = 64
WIDTH, HEIGHT = 512, 64

COLORS = [
    # name            shaded    lit
    ("sandstone",     "B08F62", "DEC596"),
    ("sand",          "C9A56B", "EBD3A0"),
    ("earth",         "5E4632", "8A6A4A"),
    ("stone",         "5B6068", "8D939B"),
    ("slate",         "474F5B", "78828F"),
    ("slate_dark",    "363D48", "596370"),
    ("snow",          "C9D6E2", "FAFCFF"),
    ("forest_ground", "4A6B3A", "6B8C4B"),
    ("forest_ground2","3F5E35", "5C7E44"),
    ("pine",          "1F4A35", "3F7A4E"),
    ("pine_light",    "2C5C3A", "5A9455"),
    ("leaf",          "3E6E35", "7FA94E"),
    ("leaf_warm",     "6B7A2E", "B3AE4C"),
    ("trunk",         "4B3324", "7A573B"),
    ("grass",         "6C9148", "9DBA68"),
    ("grass2",        "618643", "8FAF5E"),
    ("grass3",        "7B9F52", "B0C97A"),
    ("soil",          "7A5432", "A67A4B"),
    ("wheat",         "C08A2C", "F2CC62"),
    ("wheat2",        "A97623", "E3B54A"),
    ("hay",           "B98A3A", "E8C772"),
    ("clay",          "8E432B", "C96F48"),
    ("clay2",         "A3533A", "DB8A60"),
    ("clay3",         "743422", "AD5A3B"),
    ("dune",          "CFA765", "F0D79F"),
    ("dune2",         "C0955A", "E6C88C"),
    ("cactus",        "3F6B47", "76A067"),
    ("wood",          "6A472B", "A97B4E"),
    ("wood_light",    "8E6A43", "CDA673"),
    ("wood_dark",     "3A281C", "5E4330"),
    ("wool",          "D8D0C2", "FBF7EE"),
    ("sheep_face",    "2E2A2A", "4A4444"),
    ("cream",         "E3D6BC", "FAF2DF"),
    ("bronze",        "7A5530", "C2915A"),
    ("ocean",         "123B5C", "2B7796"),
    ("ocean2",        "17466B", "3585A5"),
    ("ocean3",        "0F324F", "226587"),
    ("foam",          "A9D3DC", "E6F5F4"),
    ("sail",          "D9CCB4", "FBF3E1"),
    ("ore",           "4E5A78", "9AB0D6"),
    ("rope",          "9C8258", "CDB587"),
    ("team",          "A8A8A8", "FFFFFF"),  # greyscale: drawn with MAT_Team, which tints it with the owner's colour
    ("crimson",       "5A1218", "B02A2A"),
]
INDEX = {name: i for i, (name, _, _) in enumerate(COLORS)}


def uv(name, t):
    t = min(1.0, max(0.0, t))
    return ((INDEX[name] + 0.5) / COLUMNS, 0.06 + 0.88 * t)


def _rgb(hexcode):
    return [int(hexcode[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]


def write_png(path):
    """Writes the texture through Blender, so no extra Python packages are needed."""
    import bpy
    pixels = []
    cell = WIDTH // COLUMNS
    for y in range(HEIGHT):
        t = y / (HEIGHT - 1)
        for x in range(WIDTH):
            i = x // cell
            if i < len(COLORS):
                a, b = _rgb(COLORS[i][1]), _rgb(COLORS[i][2])
                pixels.extend([a[k] + (b[k] - a[k]) * t for k in range(3)] + [1.0])
            else:
                pixels.extend([1.0, 0.0, 1.0, 1.0])  # unused cells are magenta, so a wrong UV is obvious
    image = bpy.data.images.new("TEX_HexoriaPalette", WIDTH, HEIGHT, alpha=False)
    image.pixels = pixels
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()
    return image
