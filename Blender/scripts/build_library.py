"""Builds the asset library, saves it as a .blend, exports one FBX per asset and renders a contact sheet.

    blender --background --factory-startup --python-exit-code 1 --python Blender/scripts/build_library.py -- [--no-preview]
"""
import json
import math
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import board_objects  # noqa: E402
import palette  # noqa: E402
import pieces  # noqa: E402
import terrain  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
ART = os.path.join(ROOT, "Hexoria", "Assets", "Art")
TRIANGLE_BUDGET = {"HEX": 9000, "BLD": 4000, "ENV": 1500, "OBJ": 1000, "RES": 1500, "PCE": 1500}
FOLDERS = {"HEX": "Terrain", "BLD": "Buildings", "ENV": "Environment", "OBJ": "Props", "RES": "Resources",
           "PCE": "Pieces"}


TEAM_PREVIEW = (0.05, 0.22, 0.85, 1.0)  # Unity tints MAT_Team per player; this is only for renders


def material(image, name="MAT_HexoriaPalette", tint=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.8
    color = tex.outputs["Color"]
    if tint:
        mix = nodes.new("ShaderNodeVectorMath")
        mix.operation = "MULTIPLY"
        mix.inputs[1].default_value = tint[:3]
        links.new(color, mix.inputs[0])
        color = mix.outputs[0]
    links.new(color, bsdf.inputs["Base Color"])
    return mat


def export(obj, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="Z", axis_up="Y",
        bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE",
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


def check(obj):
    prefix = obj.name.split("_")[0]
    tris = len(obj.data.polygons)
    problems = []
    if tris > TRIANGLE_BUDGET[prefix]:
        problems.append(f"{tris} triangles is over the {prefix} budget of {TRIANGLE_BUDGET[prefix]}")
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    if prefix == "HEX" and (max(abs(min(ys)), max(ys)) > 1.0 or max(abs(min(xs)), max(xs)) > terrain.APOTHEM + 0.001):
        problems.append("geometry leaves the hex footprint")
    if prefix == "PCE":
        slots = [m.name if m else None for m in obj.data.materials]
        order = [p.material_index for p in obj.data.polygons]
        if slots != ["MAT_HexoriaPalette", "MAT_Team"] or set(order) != {0, 1}:
            problems.append(f"a piece needs faces in both MAT_HexoriaPalette and MAT_Team, found slots {slots}, used {sorted(set(order))}")
        elif order != sorted(order):
            problems.append("team faces must come after the palette faces")
    return tris, problems


def preview(objects, path):
    scene = bpy.context.scene
    cols = 7
    for i, obj in enumerate(objects):
        full_size = obj.name[:3] in ("HEX", "BLD")
        obj.location = ((i % cols) * 2.1, -(i // cols) * 2.1, 0)
        k = 1.0 if full_size else min(3.2, 1.9 / max(obj.dimensions))  # small assets are enlarged to fill their cell
        obj.scale = (k, k, k)
    rows = math.ceil(len(objects) / cols)
    cam = bpy.data.objects.new("CAM", bpy.data.cameras.new("CAM"))
    scene.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = cols * 2.15
    cx, cy = (cols - 1) * 1.05, -(rows - 1) * 1.05
    pitch = math.radians(38)
    cam.rotation_euler = (pitch, 0, 0)
    cam.location = (cx, cy - math.sin(pitch) * 30, math.cos(pitch) * 30)
    sun = bpy.data.objects.new("SUN", bpy.data.lights.new("SUN", "SUN"))
    sun.data.energy, sun.data.angle = 3.5, 0.05
    sun.rotation_euler = (0.75, 0.25, 0.7)
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("W")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
    scene.camera = cam
    scene.render.engine = "BLENDER_EEVEE"
    scene.view_settings.view_transform = "Standard"
    scene.render.resolution_x, scene.render.resolution_y = 1960, int(1960 * rows * 2.1 * math.cos(pitch) / (cols * 2.15)) + 80
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(os.path.join(ART, "Textures"), exist_ok=True)
    image = palette.write_png(os.path.join(ART, "Textures", "TEX_HexoriaPalette.png"))
    mat, team = material(image), material(image, "MAT_Team", TEAM_PREVIEW)

    objects, manifest, failed = [], {}, False
    for name, maker in {**terrain.TILES, **board_objects.OBJECTS, **pieces.PIECES}.items():
        prefix = name.split("_")[0]
        folder = FOLDERS[prefix]
        coll = bpy.data.collections.get(folder)
        if coll is None:
            coll = bpy.data.collections.new(folder)
            bpy.context.scene.collection.children.link(coll)
        obj = maker(name).to_object(name, mat, coll, team)
        tris, problems = check(obj)
        for p in problems:
            failed = True
            print(f"[library] PROBLEM {name}: {p}")
        manifest[name] = {"folder": folder, "triangles": tris}
        objects.append(obj)

    if failed:
        print("[library] nothing was exported; fix the problems above first")
        sys.exit(1)
    only = set(sys.argv[sys.argv.index("--only")+1].split(",")) if "--only" in sys.argv else None
    if only and only.difference(manifest):
        raise ValueError(f"Unknown models: {only.difference(manifest)}")
    for obj in objects:
        if not only or obj.name in only:
            export(obj, os.path.join(ART, "Models", FOLDERS[obj.name.split("_")[0]], obj.name + ".fbx"))

    with open(os.path.join(ROOT, "Blender", "asset_manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    # Unity adds the moving things to the prefabs of these models; see HexoriaLifeBuilder.
    models = [{"name": name, "parts": parts} for name, parts in terrain.LIFE.items()]
    with open(os.path.join(ART, "Models", "life.json"), "w") as f:
        json.dump({"models": models}, f, indent=1)
    if "--no-preview" not in sys.argv:
        preview(objects, os.path.join(ROOT, "Blender", "previews", "library.png"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Blender", "HexoriaLibrary.blend"))
    print("[library] built", len(objects), "assets;", sum(m["triangles"] for m in manifest.values()), "triangles")


if __name__ == "__main__":
    main()
