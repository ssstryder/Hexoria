"""Match pieces: roads, settlements, cities, the raider, dice and placement markers.

Faces coloured "team" are tinted with the owner's colour in Unity. Origins are at the base (z = 0), except the die's, which is
at its centre. Fronts face -Y (Unity -Z, towards the default camera).
"""
import math

from mathutils import Matrix, Vector

import props
from meshkit import TAU, TEAM, Kit, rng_for

QUARTER = math.pi / 2


# --- shared parts -----------------------------------------------------------------------------------------------------
def prism(profile, x0, x1, color, t=0.5, end_color=None, end_t=None, ts=None):
    """Extrudes a convex (y, z) outline along X. ts gives one shade per side."""
    n = len(profile)
    if sum(profile[i][0] * profile[(i + 1) % n][1] - profile[(i + 1) % n][0] * profile[i][1] for i in range(n)) < 0:
        profile = profile[::-1]
        ts = ts and [ts[(n - 2 - i) % n] for i in range(n)]
    k = Kit()
    for i in range(n):
        (ya, za), (yb, zb) = profile[i], profile[(i + 1) % n]
        k.face([(x0, ya, za), (x0, yb, zb), (x1, yb, zb), (x1, ya, za)], color, ts[i] if ts else t)
    end_color, end_t = end_color or color, t if end_t is None else end_t
    k.face([(x1, y, z) for y, z in profile], end_color, end_t)
    k.face([(x0, y, z) for y, z in reversed(profile)], end_color, end_t)
    return k


def block(k, sx, sy, sz, color, x=0, y=0, z=0, rot=0.0, bevel=0.005, t=0.7):
    """Paving stone: a box with a chamfered top."""
    def ring(b, h):
        return [(px * (sx / 2 - b), py * (sy / 2 - b), h) for px, py in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    part = Kit()
    part.rings([ring(0, 0), ring(0, sz - bevel), ring(bevel, sz)], color, [t - 0.45, t - 0.15, t], cap_bottom=True)
    k.add(part, x, y, z, rot)


def rod(k, a, b, r0, r1, color, n=5, t0=0.3, t1=0.7):
    """Tapered rod between two points."""
    a, b = Vector(a), Vector(b)
    part = Kit()
    part.cone(n, r0, r1, 0, (b - a).length, color, t0=t0, t1=t1, cap_bottom=True)
    k.add_matrix(part, Matrix.Translation(a) @ (b - a).to_track_quat("Z", "Y").to_matrix().to_4x4())


def gable_house(length, width, eave, ridge, wall, rng, overhang=0.012, courses=3, thick=0.014, ridge_color="wood_dark"):
    """House body with its ridge along X and a shingled team-colour roof."""
    k = Kit()
    hw, hl = width / 2, length / 2
    k.add(prism([(-hw, 0), (hw, 0), (hw, eave), (0, ridge), (-hw, eave)], -hl, hl, wall, 0.6, end_t=0.8))
    slope = (ridge - eave) / hw
    out = hw + overhang
    for s in (-1, 1):
        foot, top = Vector((s * out, eave - slope * overhang)), Vector((0, ridge))
        normal = Vector((s * (ridge - eave), hw)).normalized()
        for i in range(courses):
            a, b = foot.lerp(top, i / courses), foot.lerp(top, (i + 1) / courses)
            # Each course is thicker at its lower edge, so the roof steps like shingles.
            outline = [a, a + normal * thick, b + normal * thick * 0.35, b]
            shade = 0.25 + 0.65 * i / max(1, courses - 1) + rng.uniform(-0.05, 0.05)
            k.add(prism([tuple(p) for p in outline], -hl - overhang, hl + overhang, TEAM, shade, end_t=0.25))
    cap = 0.007
    k.add(prism([(-cap, ridge), (cap, ridge), (cap * 0.6, ridge + thick * 1.1), (-cap * 0.6, ridge + thick * 1.1)],
                -hl - overhang - 0.004, hl + overhang + 0.004, ridge_color, 0.8))
    return k


def window(k, x, y, z, rot, w=0.022, h=0.028):
    """Lit window in a dark frame. rot = 0 faces -Y."""
    part = Kit()
    part.box(w + 0.010, 0.006, h + 0.010, "wood_dark", z=-0.005, t0=0.4, t1=0.7)
    part.box(w, 0.010, h, "wheat", t0=0.7, t1=1.0)
    k.add(part, x, y, z, rot)


def door(k, x, y, z, rot, w=0.032, h=0.052, color="wood"):
    part = Kit()
    part.add(prism([(-w / 2 - 0.006, 0), (w / 2 + 0.006, 0), (w / 2 + 0.006, h * 0.75), (0, h + 0.008),
                    (-w / 2 - 0.006, h * 0.75)], -0.004, 0.004, "wood_dark", 0.6), rot=-QUARTER)
    part.add(prism([(-w / 2, 0), (w / 2, 0), (w / 2, h * 0.72), (0, h), (-w / 2, h * 0.72)], -0.007, 0.007, color, 0.6), rot=-QUARTER)
    k.add(part, x, y, z, rot)


def spire(k, n, r, z0, z1, x, y, rot=0.0, flare=1.35):
    """Pointed team-colour roof with a flared skirt."""
    mid = z0 + (z1 - z0) * 0.22
    k.cone(n, r * flare, r * 0.86, z0, mid, TEAM, x=x, y=y, rot=rot, t0=0.35, t1=0.65, cap_bottom=True)
    k.cone(n, r * 0.86, 0, mid, z1, TEAM, x=x, y=y, rot=rot, t0=0.65, t1=1.0)


# --- player pieces ----------------------------------------------------------------------------------------------------
def road(name):
    """Runs along X. A paved way: two staggered rows of flagstones in the team colour between dark kerbs, and a pennant
    that shows the owner where trees or mountains hide the paving."""
    rng, k = rng_for(name), Kit()
    length, half = 0.66, 0.076
    def ring(b, z):
        x, y, c = length / 2 - b, half - b, 0.030
        return [(-x + c, -y, z), (x - c, -y, z), (x, -y + c, z), (x, y - c, z), (x - c, y, z), (-x + c, y, z),
                (-x, y - c, z), (-x, -y + c, z)]
    k.rings([ring(0, 0), ring(0, 0.016), ring(0.006, 0.022)], "slate_dark", [0.0, 0.3, 0.5], cap_bottom=True)

    def row(count, start, end, y, depth, height, color, shade, spread, gap, wobble=0.0):
        """Stones of uneven length side by side along X."""
        sizes = [rng.uniform(0.75, 1.25) for _ in range(count)]
        unit = (end - start - gap * (count - 1)) / sum(sizes)
        x = start
        for size in sizes:
            w = size * unit
            block(k, w, depth, height + rng.uniform(-0.002, 0.002), color, x=x + w / 2, y=y, z=0.018,
                  rot=rng.uniform(-wobble, wobble), t=shade + rng.uniform(-spread, spread))
            x += w + gap

    edge = length / 2
    for side in (-1, 1):
        row(7, -edge + 0.034, edge - 0.034, side * (half - 0.012), 0.017, 0.026, "slate", 0.55, 0.2, 0.004, 0.03)
    # The joints of the two rows never meet, as a mason would lay them.
    row(6, -edge + 0.016, edge - 0.016, -0.0268, 0.0500, 0.020, TEAM, 0.86, 0.13, 0.005)
    row(7, -edge + 0.016, edge - 0.016, 0.0268, 0.0500, 0.020, TEAM, 0.86, 0.13, 0.005)
    # Pennant on the far kerb
    x, y = 0.0, half - 0.010
    k.box(0.030, 0.026, 0.040, "slate", x=x, y=y, z=0.016, taper=0.8, t0=0.2, t1=0.9)
    rod(k, (x, y, 0.05), (x, y, 0.190), 0.0052, 0.0045, "wood_dark", 6)
    k.cone(6, 0.009, 0.0, 0.188, 0.204, "bronze", x=x, y=y, t0=0.6, t1=1.0, cap_bottom=True)
    for z in (0.124, 0.182):    # two halves, below and above the notch, make the swallowtail
        outline = [(x + 0.003, z), (x + 0.086, z), (x + 0.062, 0.153), (x + 0.003, 0.153)]
        flag = prism(outline, -0.003, 0.003, TEAM, 0.95, end_t=0.92)
        k.add(flag, 0, y, 0, rot=-QUARTER)
    return k


def settlement(name):
    rng, k = rng_for(name), Kit()
    ground = 0.018
    # Footing: one slab per part of the house and a small yard
    block(k, 0.232, 0.146, ground, "stone", y=0.036, t=0.75)
    block(k, 0.102, 0.112, ground - 0.001, "stone", x=0.040, y=-0.076, t=0.7)
    block(k, 0.120, 0.090, ground - 0.004, "stone", x=-0.052, y=-0.070, rot=0.06, t=0.6)
    # Main house, ridge along X
    house = gable_house(0.205, 0.120, 0.085, 0.178, "cream", rng)
    for x in (-0.1025, 0.1025):
        for y in (-0.06, 0.06):
            house.box(0.013, 0.013, 0.082, "wood", x=x, y=y)
        house.box(0.008, 0.120, 0.010, "wood", x=x, z=0.080)
        house.box(0.008, 0.010, 0.085, "wood", x=x, z=0.085)
    house.box(0.212, 0.127, 0.016, "stone", t0=0.2, t1=0.6)
    door(house, -0.052, -0.060, 0.012, 0)
    window(house, -0.1025, -0.030, 0.038, -QUARTER)
    window(house, 0.1025, 0.026, 0.038, QUARTER)
    window(house, -0.05, 0.060, 0.038, math.pi)
    window(house, 0.05, 0.060, 0.038, math.pi)
    k.add(house, 0, 0.036, ground)
    # Front wing, ridge along Y
    wing = gable_house(0.110, 0.080, 0.070, 0.130, "cream", rng, overhang=0.010, courses=2)
    for y in (-0.04, 0.04):
        wing.box(0.012, 0.012, 0.068, "wood", x=-0.055, y=y)
    wing.box(0.008, 0.080, 0.009, "wood", x=-0.055, z=0.066)
    wing.box(0.114, 0.086, 0.016, "stone", t0=0.2, t1=0.6)
    window(wing, -0.055, 0, 0.026, -QUARTER, 0.026, 0.028)
    k.add(wing, 0.040, -0.064, ground, rot=QUARTER)
    # Chimney on the back slope
    k.box(0.034, 0.034, 0.135, "stone", x=-0.060, y=0.068, z=0.095, taper=0.86, t0=0.2, t1=0.9)
    k.box(0.038, 0.038, 0.010, "slate_dark", x=-0.060, y=0.068, z=0.228, t0=0.3, t1=0.4)
    k.add(props.log_pile(3, 0.055, 0.0095), -0.082, -0.080, ground - 0.004, rot=0.35)
    k.add(props.barrel(), -0.023, -0.058, ground - 0.004, scale=0.55)
    return k


def city(name):
    rng, k = rng_for(name), Kit()
    ground = 0.022
    k.cone(12, 0.209, 0.202, 0, ground, "slate", rot=TAU / 24, t0=0.0, t1=0.6, cap_bottom=True)
    # Curtain wall: eight sides, the gate faces -Y
    def ring(r, z):
        return [(r * math.cos(TAU * (i + 0.5) / 8), r * math.sin(TAU * (i + 0.5) / 8), z) for i in range(8)]
    wall_top = 0.095
    k.rings([ring(0.196, ground), ring(0.188, wall_top), ring(0.168, wall_top), ring(0.168, ground)], "sandstone",
            [0.15, 0.7, 0.9, 0.3], cap_top=False)
    k.face(ring(0.170, ground + 0.004), "stone", 0.5)
    for i in range(8):
        a = TAU * i / 8
        side = Matrix.Rotation(a, 4, "Z")
        for off in (-0.045, 0, 0.045):
            if i == 6 and off == 0:
                continue
            merlon = Kit()
            merlon.box(0.020, 0.023, 0.020, "sandstone", x=0.178 * math.cos(TAU / 16), y=off, t0=0.6, t1=1.0)
            k.add_matrix(merlon, Matrix.Translation((0, 0, wall_top)) @ side)
    # Gatehouse
    k.box(0.082, 0.040, 0.112, "stone", y=-0.170, z=ground, t0=0.2, t1=0.9, taper=0.95)
    door(k, 0, -0.1905, ground, 0, 0.040, 0.066, "wood")
    for x in (-0.028, 0, 0.028):
        k.box(0.017, 0.038, 0.016, "stone", x=x, y=-0.170, z=ground + 0.112, t0=0.7, t1=1.0)
    # Great hall, ridge along X
    hall = gable_house(0.170, 0.115, 0.125, 0.212, "cream", rng, ridge_color="bronze")
    hall.box(0.176, 0.121, 0.055, "stone", t0=0.2, t1=0.7)
    for x in (-0.085, 0.085):
        for y in (-0.0575, 0.0575):
            hall.box(0.013, 0.013, 0.122, "stone", x=x, y=y, t0=0.2, t1=0.8)
    for x in (-0.052, 0, 0.052):
        window(hall, x, -0.0575, 0.070, 0, 0.018, 0.034)
        window(hall, x, 0.0575, 0.070, math.pi, 0.018, 0.034)
    window(hall, 0.085, 0, 0.105, QUARTER, 0.024, 0.040)
    k.add(hall, 0.050, -0.030, ground)
    # Keep
    kx, ky = -0.070, 0.055
    k.cone(8, 0.072, 0.060, ground, 0.265, "stone", x=kx, y=ky, rot=TAU / 16, t0=0.1, t1=0.85)
    k.cone(8, 0.060, 0.074, 0.265, 0.283, "stone", x=kx, y=ky, rot=TAU / 16, t0=0.4, t1=0.7)
    k.cone(8, 0.074, 0.074, 0.283, 0.305, "stone", x=kx, y=ky, rot=TAU / 16, t0=0.7, t1=1.0)
    spire(k, 8, 0.066, 0.303, 0.425, kx, ky, TAU / 16, flare=1.28)
    k.cone(5, 0.009, 0.0, 0.415, 0.452, "bronze", x=kx, y=ky, t0=0.6, t1=1.0, cap_bottom=True)
    for z in (0.120, 0.205):
        window(k, kx, ky - 0.0625 + (z - 0.12) * 0.05, z, 0, 0.016, 0.032)
    window(k, kx - 0.0610, ky, 0.200, -QUARTER, 0.016, 0.032)
    # Round turret
    tx, ty = 0.092, 0.092
    k.cone(8, 0.046, 0.040, ground, 0.205, "sandstone", x=tx, y=ty, rot=TAU / 16, t0=0.1, t1=0.8)
    spire(k, 8, 0.042, 0.203, 0.300, tx, ty, TAU / 16)
    # Long banner down the keep's left front
    banner = Kit()
    banner.add(prism([(-0.019, 0.0), (0, 0.018), (0, 0.105), (-0.019, 0.105)], -0.003, 0.003, TEAM, 0.85), rot=-QUARTER)
    banner.add(prism([(0.019, 0.0), (0, 0.018), (0, 0.105), (0.019, 0.105)], -0.003, 0.003, TEAM, 0.85), rot=-QUARTER)
    banner.box(0.050, 0.010, 0.007, "bronze", z=0.103)
    a = -3 * math.pi / 4
    k.add(banner, kx + 0.0665 * math.cos(a), ky + 0.0665 * math.sin(a), 0.140, rot=a + QUARTER)
    return k


# --- neutral objects --------------------------------------------------------------------------------------------------
def raider(name):
    rng, k = rng_for(name), Kit()
    k.cone(20, 0.098, 0.100, 0, 0.012, "wood_dark", t0=0.0, t1=0.3, cap_bottom=True)
    k.cone(20, 0.100, 0.094, 0.012, 0.020, "crimson", t0=0.5, t1=0.8)
    k.cone(20, 0.094, 0.090, 0.020, 0.028, "slate_dark", t0=0.1, t1=0.25)
    # Cloak: a hunched, ragged bell
    n = 12
    def ring(rx, ry, cy, z, ragged=0.0):
        out = []
        for i in range(n):
            a = TAU * i / n
            d = ragged if i % 2 else 0.0
            out.append((rx * (1 + d * 2.5) * math.cos(a), cy + ry * (1 + d * 2.5) * math.sin(a), z + d * 0.18))
        return out
    k.rings([ring(0.072, 0.066, 0.004, 0.027, 0.06), ring(0.058, 0.052, 0.006, 0.110), ring(0.056, 0.046, 0.002, 0.185),
             ring(0.052, 0.040, -0.004, 0.245), ring(0.022, 0.020, 0.006, 0.278)], "sheep_face", [0.0, 0.2, 0.3, 0.4, 0.5])
    # Mantle over the shoulders, with a torn hem
    k.rings([ring(0.070, 0.055, -0.004, 0.196, 0.10), ring(0.060, 0.047, -0.004, 0.246), ring(0.024, 0.022, 0.006, 0.280)],
            "crimson", [0.05, 0.45, 0.6], cap_bottom=True)
    # Hood: lofted from the face opening to a drooping point behind
    def cowl(w, h, y, z, lean=0.0):
        return [(px * w, y + lean * pz, z + pz * h) for px, pz in
                ((-0.55, -0.9), (0.55, -0.9), (1.0, -0.1), (0.72, 0.62), (0, 1.05), (-0.72, 0.62), (-1.0, -0.1))]
    loops = [cowl(0.027, 0.034, -0.026, 0.312, 0.016), cowl(0.037, 0.045, -0.050, 0.312, 0.018), cowl(0.043, 0.053, -0.006, 0.319, 0.004),
             cowl(0.032, 0.038, 0.032, 0.310), cowl(0.011, 0.012, 0.064, 0.286)]
    shades = [0.0, 0.9, 0.65, 0.4, 0.2]
    for a in range(4):
        for i in range(7):
            j = (i + 1) % 7
            k.face([loops[a][j], loops[a][i], loops[a + 1][i], loops[a + 1][j]], "sheep_face",
                   [shades[a], shades[a], shades[a + 1], shades[a + 1]])
    k.face(loops[0], "sheep_face", 0.0)
    k.face(loops[-1][::-1], "sheep_face", 0.2)
    for s in (-1, 1):
        k.box(0.015, 0.010, 0.0055, "wheat", x=s * 0.012, y=-0.027, z=0.309, t0=0.9, t1=1.0, tilt=Matrix.Rotation(-s * 0.4, 4, "Y"))
    # Spear and pennant
    foot, tip = Vector((0.076, -0.030, 0.026)), Vector((0.082, -0.022, 0.392))
    hand = foot.lerp(tip, 0.50)
    rod(k, foot, tip, 0.0060, 0.0055, "wood", n=6)
    rod(k, tip - Vector((0, 0, 0.012)), tip + Vector((0, 0, 0.006)), 0.010, 0.010, "bronze", n=6)
    blade = Kit()
    blade.cone(4, 0.006, 0.017, 0.0, 0.018, "ore", t0=0.4, t1=0.8, cap_bottom=True)
    blade.cone(4, 0.017, 0, 0.018, 0.056, "ore", t0=0.8, t1=1.0)
    k.add_matrix(blade, Matrix.Translation(tip + Vector((0, 0, 0.004))) @ Matrix.Diagonal((1, 0.45, 1, 1)))
    px, py = tip.x, tip.y
    strips = [[(0.0, 0.372), (0.062, 0.360), (0.050, 0.346), (0.0, 0.345)], [(0.0, 0.345), (0.050, 0.346), (0.072, 0.330), (0.0, 0.322)],
              [(0.0, 0.322), (0.044, 0.327), (0.034, 0.306), (0.0, 0.300)]]
    for s, t in zip(strips, (0.95, 0.75, 0.6)):
        k.add(prism([(-x, z) for x, z in s], -0.0025, 0.0025, "crimson", t), px, py, 0, rot=QUARTER)
    # Arms
    for s, h in ((1, hand), (-1, Vector((-0.074, -0.052, 0.178)))):
        shoulder = Vector((s * 0.040, -0.008, 0.236))
        rod(k, shoulder, h, 0.017, 0.021, "sheep_face", n=6, t0=0.6, t1=0.3)
        k.blob(0.0125, "wood_dark", h.x, h.y, h.z, subdiv=1)
    # Curved blade, held low on the other side
    grip = Vector((-0.074, -0.052, 0.178))
    sabre = Kit()
    outer = [(0.012, 0.0), (0.030, 0.032), (0.036, 0.066), (0.026, 0.104), (0.0, 0.136)]
    inner = [(-0.006, 0.004), (0.008, 0.036), (0.012, 0.066), (0.010, 0.094)]
    for i in range(3):
        sabre.add(prism([outer[i], outer[i + 1], inner[i + 1], inner[i]], -0.003, 0.003, "ore", 0.75 + 0.08 * i))
    sabre.add(prism([outer[3], outer[4], inner[3]], -0.003, 0.003, "ore", 1.0))
    sabre.box(0.012, 0.034, 0.008, "bronze", y=0.003, z=-0.004)
    k.add_matrix(sabre, Matrix.Translation(grip + Vector((0, 0, -0.010))) @ Matrix.Rotation(-QUARTER, 4, "Z")
                 @ Matrix.Rotation(math.radians(155), 4, "X"))
    return k


PIPS = {1: [(0, 0)], 2: [(-1, -1), (1, 1)], 3: [(-1, -1), (0, 0), (1, 1)], 4: [(-1, -1), (1, -1), (1, 1), (-1, 1)],
        5: [(-1, -1), (1, -1), (1, 1), (-1, 1), (0, 0)], 6: [(-1, -1), (-1, 0), (-1, 1), (1, -1), (1, 0), (1, 1)]}
# Unity (x, y, z) = Blender (x, z, y), so these are Unity +Y, -Y, +Z, -Z, +X, -X.
DIE_FACES = {1: (0, 0, 1), 6: (0, 0, -1), 2: (0, 1, 0), 5: (0, -1, 0), 3: (1, 0, 0), 4: (-1, 0, 0)}


def die(name):
    """Origin at the centre. Rounded edges; the pips are drilled in."""
    k = Kit()
    half, r = 0.11, 0.024
    flat = half - r
    cell = flat * 2 / 3
    body = "cream"
    for value, axis in DIE_FACES.items():
        w = Vector(axis)
        u = Vector((0, 1, 0)) if abs(w.x) else Vector((1, 0, 0))
        v = w.cross(u)
        def at(a, b, depth=0.0):
            return u * a + v * b + w * (half - depth)
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                cx, cy, h = i * cell, j * cell, cell / 2
                square = [(cx - h, cy - h), (cx + h, cy - h), (cx + h, cy + h), (cx - h, cy + h)]
                if (i, j) not in PIPS[value]:
                    k.face([at(*p) for p in square], body, 0.85)
                    continue
                pr = 0.0215
                hole = [(cx + pr * math.cos(TAU * (q + 0.5) / 8), cy + pr * math.sin(TAU * (q + 0.5) / 8)) for q in range(8)]
                # Side q of the square runs beside hole edge (first[q], first[q] + 1).
                for q, first in enumerate((5, 7, 1, 3)):
                    a, b = first, (first + 1) % 8
                    k.face([at(*square[q]), at(*square[(q + 1) % 4]), at(*hole[b]), at(*hole[a])], body, 0.85)
                    k.face([at(*square[(q + 1) % 4]), at(*hole[(b + 1) % 8]), at(*hole[b])], body, 0.85)
                low = [(cx + (x - cx) * 0.72, cy + (y - cy) * 0.72) for x, y in hole]
                for q in range(8):
                    p = (q + 1) % 8
                    k.face([at(*hole[q]), at(*hole[p]), at(*low[p], 0.007), at(*low[q], 0.007)], "sheep_face", 0.0)
                k.face([at(*p, 0.007) for p in low], "sheep_face", 0.15)

    def outward(points, t):
        a, b, c = (Vector(p) for p in points[:3])
        k.face(points if (b - a).cross(c - b).dot(sum((Vector(p) for p in points), Vector())) > 0 else points[::-1], body, t)

    axes = [Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))]
    for i in range(3):  # edges, in two facets
        along, p, q = axes[i], axes[(i + 1) % 3], axes[(i + 2) % 3]
        for sp in (-1, 1):
            for sq in (-1, 1):
                arc = [p * sp, (p * sp + q * sq).normalized(), q * sq]
                centre = (p * sp + q * sq) * flat
                for s in range(3):
                    x0, x1 = -flat + s * cell, -flat + (s + 1) * cell
                    for m in range(2):
                        outward([centre + along * x0 + arc[m] * r, centre + along * x1 + arc[m] * r,
                                 centre + along * x1 + arc[m + 1] * r, centre + along * x0 + arc[m + 1] * r], 1.0)
    for sx in (-1, 1):  # corners
        for sy in (-1, 1):
            for sz in (-1, 1):
                d = [axes[0] * sx, axes[1] * sy, axes[2] * sz]
                c = sum(d, Vector()) * flat
                m = [(d[i] + d[(i + 1) % 3]).normalized() for i in range(3)]
                for tri in ((d[0], m[0], m[2]), (d[1], m[1], m[0]), (d[2], m[2], m[1]), (m[0], m[1], m[2])):
                    outward([c + p * r for p in tri], 1.0)
    return k


def dice_tray(name):
    k = Kit()
    n, floor = 36, 0.030
    def ring(r, z):
        return [(r * math.cos(TAU * i / n), r * math.sin(TAU * i / n), z) for i in range(n)]
    def band(a, b, color, ta, tb, stave=0.0):
        for i in range(n):
            j, d = (i + 1) % n, stave * (1 if (i // 3) % 2 else -1)
            k.face([a[i], a[j], b[j], b[i]], color, [ta + d, ta + d, tb + d, tb + d])
    k.face(ring(0.585, 0)[::-1], "wood_dark", 0.2)
    band(ring(0.585, 0), ring(0.612, 0.020), "wood", 0.1, 0.4, 0.06)
    band(ring(0.612, 0.020), ring(0.620, 0.026), "bronze", 0.5, 0.7)
    band(ring(0.620, 0.026), ring(0.620, 0.040), "bronze", 0.7, 0.8)
    band(ring(0.620, 0.040), ring(0.612, 0.046), "bronze", 0.8, 1.0)
    band(ring(0.612, 0.046), ring(0.608, 0.062), "wood", 0.5, 0.7, 0.06)
    band(ring(0.608, 0.062), ring(0.596, 0.070), "wood", 0.75, 0.85, 0.06)
    band(ring(0.596, 0.070), ring(0.562, 0.070), "wood", 0.8, 0.8, 0.08)
    band(ring(0.562, 0.070), ring(0.550, 0.062), "wood", 0.7, 0.6, 0.06)
    band(ring(0.550, 0.062), ring(0.530, floor), "wood", 0.4, 0.1, 0.04)
    band(ring(0.530, floor), ring(0.514, floor), "bronze", 0.7, 0.7)
    # Lining with a tone-on-tone hexagon, all flat at the floor height
    lining, outer = "pine", ring(0.514, floor)
    def hexagon(r):
        return [(r * math.cos(TAU * i / 6), r * math.sin(TAU * i / 6), floor) for i in range(6)]
    big, small = hexagon(0.400), hexagon(0.380)
    for i in range(6):
        j = (i + 1) % 6
        k.face([big[i]] + [outer[(i * 6 + s) % n] for s in range(7)] + [big[j]], lining, 0.30)
        k.face([big[i], big[j], small[j], small[i]], lining, 0.62)
    k.face(small, lining, 0.30)
    # Bronze clasps over the rim
    for i in range(6):
        clasp = Kit()
        clasp.box(0.052, 0.070, 0.008, "bronze", x=0.579, z=0.068, t0=0.5, t1=0.9, taper=0.9)
        clasp.cone(6, 0.011, 0.006, 0.076, 0.082, "bronze", x=0.579, t0=0.8, t1=1.0)
        k.add(clasp, rot=TAU * (i + 0.5) / 6)
    return k


def _marker(outline, height=0.020, bevel=0.006, hole=None):
    """Flat glowing slab. outline(d) returns the footprint shrunk by d; hole(d) the opening grown by d."""
    k = Kit()
    def ring(shape, d, z):
        return [(x, y, z) for x, y in shape(d)]
    loops = [ring(outline, 0, 0), ring(outline, 0, height - bevel), ring(outline, bevel, height)]
    if not hole:
        k.rings(loops, "cream", [0.4, 0.6, 0.9], cap_bottom=True)
        return k
    loops += [ring(hole, bevel, height), ring(hole, 0, height - bevel), ring(hole, 0, 0), loops[0]]
    k.rings(loops, "cream", [0.4, 0.6, 0.9, 0.9, 0.6, 0.4, 0.4], cap_top=False)
    return k


def site_marker(name):
    def circle(r):
        return [(r * math.cos(TAU * i / 32), r * math.sin(TAU * i / 32)) for i in range(32)]
    return _marker(lambda d: circle(0.130 - d), hole=lambda d: circle(0.092 + d))


def road_marker(name):
    """Runs along X."""
    def capsule(d):
        r, c = 0.045 - d, 0.250 - 0.045
        return [((c if i <= 8 else -c) + r * math.cos(a), r * math.sin(a))
                for i, a in ((i, -QUARTER + math.pi * (i if i <= 8 else i - 1) / 8) for i in range(18))]
    return _marker(capsule)


PIECES = {
    "PCE_Road_01": road,
    "PCE_Settlement_01": settlement,
    "PCE_City_01": city,
    "OBJ_Raider_01": raider,
    "OBJ_Die_01": die,
    "OBJ_DiceTray_01": dice_tray,
    "OBJ_SiteMarker_01": site_marker,
    "OBJ_RoadMarker_01": road_marker,
}
