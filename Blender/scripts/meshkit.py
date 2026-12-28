"""Small mesh builder for flat-shaded, palette-coloured geometry. Units are metres, Z is up."""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import palette

TAU = math.tau
TEAM = "team"  # faces of this colour use the second material slot


class Kit:
    def __init__(self):
        self.faces = []  # (points, colour, [t per point], [(sway, phase) per point])

    # --- low level -------------------------------------------------------------------------------------------------
    def face(self, points, color, t=0.5):
        ts = list(t) if isinstance(t, (list, tuple)) else [t] * len(points)
        self.faces.append(([Vector(p) for p in points], color, ts, [(0.0, 0.0)] * len(points)))

    def add(self, other, x=0.0, y=0.0, z=0.0, rot=0.0, scale=1.0):
        m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot, 4, "Z") @ Matrix.Scale(scale, 4)
        return self.add_matrix(other, m)

    def add_matrix(self, other, m):
        for pts, color, ts, sway in other.faces:
            self.faces.append(([m @ p for p in pts], color, ts, sway))
        return self

    def rooted(self, bend, height, phase):
        """Lets the wind move this plant, which stands on z = 0: nothing at the foot, 'bend' (0 to 1) at 'height'."""
        self.faces = [(pts, color, ts, [(bend * min(1.0, max(0.0, p.z / height)) ** 1.5, phase) for p in pts])
                      for pts, color, ts, _ in self.faces]
        return self

    # --- primitives -------------------------------------------------------------------------------------------------
    def rings(self, rings, color, ts=None, cap_top=True, cap_bottom=False, colors=None):
        """Skins a stack of equal-length point rings, listed bottom to top and counter-clockwise from above."""
        n = len(rings[0])
        ts = ts or [i / max(1, len(rings) - 1) for i in range(len(rings))]
        for k in range(len(rings) - 1):
            c = colors[k] if colors else color
            for i in range(n):
                j = (i + 1) % n
                self.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], c,
                          [ts[k], ts[k], ts[k + 1], ts[k + 1]])
        if cap_top:
            self.face(rings[-1], colors[-1] if colors else color, ts[-1])
        if cap_bottom:
            self.face(list(reversed(rings[0])), colors[0] if colors else color, ts[0])

    def cone(self, n, r0, r1, z0, z1, color, x=0, y=0, rot=0.0, t0=0.0, t1=1.0, rng=None, jitter=0.0, cap_bottom=False):
        def ring(r, z):
            out = []
            for i in range(n):
                a = rot + TAU * i / n
                k = r * (1 + (rng.uniform(-jitter, jitter) if rng else 0))
                out.append((x + k * math.cos(a), y + k * math.sin(a), z))
            return out
        base = ring(r0, z0)
        if r1 <= 1e-5:
            for i in range(n):
                self.face([base[i], base[(i + 1) % n], (x, y, z1)], color, [t0, t0, t1])
            if cap_bottom:
                self.face(list(reversed(base)), color, t0)
        else:
            self.rings([base, ring(r1, z1)], color, [t0, t1], cap_bottom=cap_bottom)

    def box(self, sx, sy, sz, color, x=0, y=0, z=0, rot=0.0, taper=1.0, t0=0.1, t1=0.9, tilt=None):
        """Box standing on z."""
        def ring(k, h):
            return [Vector((px * sx / 2 * k, py * sy / 2 * k, h)) for px, py in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        part = Kit()
        part.rings([ring(1, 0), ring(taper, sz)], color, [t0, t1], cap_bottom=True)
        m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(rot, 4, "Z")
        if tilt is not None:
            m = m @ tilt
        self.add_matrix(part, m)

    def blob(self, radius, color, x=0, y=0, z=0, rng=None, jitter=0.0, subdiv=1, squash=(1, 1, 1), rot=0.0, flat_bottom=None):
        """Jittered icosphere centred on (x, y, z); squash scales each axis."""
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        cos, sin = math.cos(rot), math.sin(rot)
        for v in bm.verts:
            k = radius * (1 + (rng.uniform(-jitter, jitter) if rng else 0))
            px, py, pz = v.co.x * k * squash[0], v.co.y * k * squash[1], v.co.z * k * squash[2]
            v.co = (px * cos - py * sin, px * sin + py * cos, pz)
        h = radius * squash[2]
        for f in bm.faces:
            pts, ts = [], []
            for v in f.verts:
                pz = v.co.z if flat_bottom is None else max(v.co.z, flat_bottom)
                pts.append((x + v.co.x, y + v.co.y, z + pz))
                ts.append(0.5 + 0.5 * v.co.z / h)
            self.face(pts, color, ts)
        bm.free()

    # --- output -----------------------------------------------------------------------------------------------------
    def to_object(self, name, material, collection, team_material=None):
        """Team-coloured faces go to a second slot, after all others, so Unity's submeshes are always [palette, team]."""
        has_team = any(color == TEAM for _, color, _, _ in self.faces)
        if has_team and team_material is None:
            raise ValueError(f"{name} has team-coloured faces but no team material was given")
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.new("UVMap")
        # A second UV map tells the terrain shader how far the wind moves each point, and when.
        sways = any(weight > 0 for *_, sway in self.faces for weight, _ in sway)
        sway_layer = bm.loops.layers.uv.new("Sway") if sways else None
        for pts, color, ts, sway in self.faces:
            try:
                f = bm.faces.new([bm.verts.new(p) for p in pts])
            except ValueError:
                continue
            f.material_index = 1 if color == TEAM else 0
            for loop, t in zip(f.loops, ts):
                loop[uv_layer].uv = palette.uv(color, t)
            if sway_layer:
                for loop, value in zip(f.loops, sway):
                    loop[sway_layer].uv = value
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        if has_team:
            for i, f in enumerate(sorted(bm.faces, key=lambda f: f.material_index)):
                f.index = i
            bm.faces.sort()
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(material)
        if has_team:
            mesh.materials.append(team_material)
        mesh.shade_flat()
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        return obj


def rng_for(name):
    """Seeded per asset name, so rebuilding the library reproduces the same shapes."""
    return random.Random("hexoria:" + name)
