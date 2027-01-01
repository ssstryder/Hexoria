"""Reusable props. Each function returns a Kit standing on z = 0 at the origin."""
import math

from mathutils import Matrix

from meshkit import TAU, Kit


def pine(rng, height=0.34, color="pine"):
    k = Kit()
    w = height * rng.uniform(0.30, 0.36)
    k.cone(5, w * 0.17, w * 0.13, 0, height * 0.25, "trunk", rot=rng.uniform(0, TAU))
    for lo, hi, r, t in ((0.16, 0.56, 1.0, 0.0), (0.38, 0.78, 0.76, 0.2), (0.62, 1.0, 0.5, 0.4)):
        k.cone(7, w * r, 0, height * lo, height * hi, color, rot=rng.uniform(0, TAU), t0=t, t1=t + 0.6, rng=rng,
               jitter=0.10, cap_bottom=True)
    return k


def broadleaf(rng, height=0.30, color="leaf"):
    k = Kit()
    k.cone(5, height * 0.07, height * 0.05, 0, height * 0.5, "trunk")
    k.blob(height * 0.30, color, z=height * 0.66, rng=rng, jitter=0.10, subdiv=2, squash=(1, 1, 0.95))
    a = rng.uniform(0, TAU)
    k.blob(height * 0.19, color, x=math.cos(a) * height * 0.2, y=math.sin(a) * height * 0.2, z=height * 0.5, rng=rng,
           jitter=0.12, subdiv=1)
    return k


def rock(rng, size=0.07, color="stone"):
    k = Kit()
    k.blob(size, color, z=size * 0.35, rng=rng, jitter=0.22, subdiv=1, squash=(1.15, 0.9, 0.75), rot=rng.uniform(0, TAU))
    return k


def bush(rng, size=0.055, color="leaf"):
    k = Kit()
    for i in range(3):
        a = TAU * i / 3 + rng.uniform(-0.4, 0.4)
        k.blob(size * rng.uniform(0.7, 1.0), color, x=math.cos(a) * size * 0.6, y=math.sin(a) * size * 0.6, z=size * 0.5,
               rng=rng, jitter=0.12, subdiv=1)
    return k


def grass_tuft(rng, size=0.04, color="grass3"):
    k = Kit()
    for _ in range(4):
        a, r = rng.uniform(0, TAU), rng.uniform(0, size * 0.4)
        k.cone(3, size * 0.14, 0, 0, size * rng.uniform(0.7, 1.2), color, x=math.cos(a) * r, y=math.sin(a) * r, rot=a,
               t0=0.2, t1=1.0)
    return k


def sheep(rng):
    """Body only, facing +Y. The head is a model of its own, so that it can go down to graze."""
    k = Kit()
    for x in (-0.028, 0.028):
        for y in (-0.016, 0.016):
            k.cone(4, 0.006, 0.006, 0, 0.035, "sheep_face", x=x, y=y)
    k.blob(0.043, "wool", z=0.058, rng=rng, jitter=0.07, subdiv=2, squash=(1.25, 0.88, 0.82))
    return Kit().add(k, rot=math.pi / 2)


SHEEP_NOSE, SHEEP_SIDE = 0.084, 0.040  # reach of a sheep ahead, and to each side
SHEEP_NECK = (0.040, 0.070)  # forward and up from the middle of the hooves


def sheep_head(rng):
    """Faces +Y. Origin at the neck, where it turns."""
    k, (fx, fz) = Kit(), SHEEP_NECK
    k.blob(0.02, "sheep_face", x=0.06 - fx, z=0.068 - fz, subdiv=1, squash=(1.15, 0.8, 1.0))
    k.blob(0.016, "wool", x=0.05 - fx, z=0.085 - fz, subdiv=1)
    for y in (-0.019, 0.019):
        k.blob(0.008, "sheep_face", x=0.052 - fx, y=y, z=0.076 - fz, subdiv=1, squash=(0.7, 1.3, 0.5))
    return Kit().add(k, rot=math.pi / 2)


def bird(rng, body="cream", tail="cream"):
    """Body in flight, facing +Y, about 0.1 long. Wings are separate models."""
    k = Kit()
    def ring(y, w, h, z=0.0):
        return [(w * math.cos(TAU * i / 6), y, z + h * math.sin(TAU * i / 6)) for i in range(6)]
    rows = [ring(-0.045, 0.004, 0.003), ring(-0.02, 0.011, 0.009), ring(0.012, 0.013, 0.012), ring(0.034, 0.009, 0.009, 0.003)]
    k.rings([list(reversed(r)) for r in rows], body, [0.4, 0.6, 0.8, 0.9], cap_bottom=True)
    for i in range(6):  # beak
        k.face([rows[-1][(i + 1) % 6], rows[-1][i], (0, 0.054, 0.001)], "wheat", 0.4)
    for z, flip in ((0.001, False), (-0.001, True)):
        fan = [(-0.004, -0.04, z), (-0.016, -0.072, z), (0.016, -0.072, z), (0.004, -0.04, z)]
        k.face(list(reversed(fan)) if flip else fan, tail, 0.5)
    return k


def wing(color="cream", tip="slate"):
    """Right wing, reaching along +X from the shoulder at the origin. Flat, modelled from both sides."""
    k = Kit()
    inner = [(0, -0.018, 0), (0.045, -0.016, 0.006), (0.045, 0.016, 0.006), (0, 0.016, 0)]
    outer = [(0.045, -0.016, 0.006), (0.098, -0.022, 0.0), (0.045, 0.016, 0.006)]
    for pts, c in ((inner, color), (outer, tip)):
        k.face(pts, c, 0.8)
        k.face([(x, y, z - 0.002) for x, y, z in reversed(pts)], c, 0.3)
    return k


def cloud(rng):
    """A small bank of cloud, flat underneath."""
    k = Kit()
    for x, y, r in ((0, 0, 0.075), (0.085, 0.012, 0.055), (-0.08, -0.008, 0.058), (0.145, 0.0, 0.034), (-0.14, 0.004, 0.036), (0.03, -0.04, 0.05)):
        k.blob(r, "snow", x=x, y=y, z=0.0, rng=rng, jitter=0.06, subdiv=2, squash=(1, 0.85, 0.75), flat_bottom=-r * 0.25)
    return k


MILL_HUB = (0.066, 0.245)  # forward (+Y) and up, where the sails turn


def windmill(rng):
    """Tower without its sails, which look towards +Y."""
    k = Kit()
    k.cone(8, 0.066, 0.045, 0.0, 0.20, "cream", t0=0.15, t1=0.8)
    k.cone(8, 0.070, 0.068, 0.0, 0.025, "stone", t0=0.2, t1=0.6)
    k.cone(8, 0.053, 0.053, 0.196, 0.21, "wood", t0=0.4, t1=0.7, cap_bottom=True)
    k.cone(8, 0.050, 0.0, 0.21, 0.285, "clay", t0=0.2, t1=0.9)
    k.box(0.030, 0.006, 0.052, "wood_dark", y=0.063, z=0.02)
    return k.add(_along_y(6, 0.008, 0.02, MILL_HUB[0], "wood_dark"), z=MILL_HUB[1])


def _along_y(n, r, y0, y1, color):
    part = Kit()
    part.cone(n, r, r, -y1, -y0, color, cap_bottom=True)
    return Kit().add_matrix(part, Matrix.Rotation(math.pi / 2, 4, "X"))


def mill_sails(rng):
    """Four sails around the origin, turning about Y."""
    k = _along_y(8, 0.014, -0.006, 0.010, "wood_dark")
    for i in range(4):
        arm = Kit()
        arm.box(0.008, 0.006, 0.165, "wood_dark", y=0.004)
        arm.box(0.042, 0.004, 0.120, "sail", x=0.022, y=0.005, z=0.040, t0=0.5, t1=0.9)
        for z in (0.068, 0.098, 0.128):
            arm.box(0.044, 0.007, 0.004, "wood", x=0.022, y=0.005, z=z)
        k.add_matrix(arm, Matrix.Rotation(TAU * i / 4, 4, "Y"))
    return k


def rails(length=0.44):
    """Track along X."""
    k = Kit()
    for i in range(8):
        k.box(0.014, 0.088, 0.008, "wood_dark", x=-length / 2 + length * (i + 0.5) / 8)
    for y in (-0.026, 0.026):
        k.box(length, 0.007, 0.010, "slate_dark", y=y, z=0.008, t0=0.4, t1=1.0)
    for x in (-length / 2, length / 2):
        k.box(0.014, 0.075, 0.030, "wood", x=x, z=0.004)
    return k


def cart(rng):
    """Mine cart heaped with clay, rolling along Y. Stands on the rails at z = 0."""
    k = Kit()
    for y in (-0.024, 0.024):
        for x in (-0.026, 0.026):
            wheel = Kit()
            wheel.cone(8, 0.012, 0.012, -0.004, 0.004, "slate_dark", t0=0.3, t1=0.8, cap_bottom=True)
            k.add_matrix(wheel, Matrix.Translation((x, y, 0.012)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    def ring(w, l, z):
        return [(-w, -l, z), (w, -l, z), (w, l, z), (-w, l, z)]
    k.rings([ring(0.022, 0.032, 0.016), ring(0.034, 0.046, 0.058)], "wood", [0.2, 0.8], cap_bottom=True)
    k.rings([ring(0.036, 0.048, 0.054), ring(0.036, 0.048, 0.061)], "bronze", [0.3, 0.8], cap_bottom=True)
    for x, y, r in ((0, 0, 0.028), (0.012, 0.022, 0.019), (-0.01, -0.023, 0.020)):
        k.blob(r, "clay", x=x, y=y, z=0.062, rng=rng, jitter=0.15, subdiv=1, squash=(1, 1, 0.7))
    return k


TUMBLEWEED_RADIUS = 0.042


def tumbleweed(rng):
    """A ball of dry twigs around the origin."""
    k = Kit()
    k.blob(TUMBLEWEED_RADIUS * 0.72, "wood_light", rng=rng, jitter=0.2, subdiv=1)
    for i in range(22):
        axis = Matrix.Rotation(rng.uniform(0, TAU), 4, "Z") @ Matrix.Rotation(math.acos(rng.uniform(-1, 1)), 4, "Y")
        twig = Kit()
        twig.box(0.004, 0.004, TUMBLEWEED_RADIUS * 0.75, rng.choice(("hay", "wood", "wood_light")), z=TUMBLEWEED_RADIUS * 0.3)
        k.add_matrix(twig, axis @ Matrix.Rotation(rng.uniform(-0.5, 0.5), 4, "X"))
    return k


def fence(rng, length=0.3):
    k = Kit()
    posts = max(2, round(length / 0.1) + 1)
    for i in range(posts):
        x = -length / 2 + length * i / (posts - 1)
        k.box(0.014, 0.014, 0.075, "wood", x=x, rot=rng.uniform(-0.15, 0.15), taper=0.85)
    for z in (0.028, 0.053):
        k.box(length, 0.008, 0.011, "wood_light", z=z)
    return k


def barrel():
    k = Kit()
    r = [(0.024, 0), (0.031, 0.02), (0.032, 0.033), (0.031, 0.046), (0.024, 0.066)]
    rings = [[(q * math.cos(TAU * i / 9), q * math.sin(TAU * i / 9), z) for i in range(9)] for q, z in r]
    k.rings(rings, "wood", [0.1, 0.4, 0.6, 0.8, 1.0], colors=["bronze", "wood", "wood", "bronze"])
    return k


def crate(size=0.06):
    k = Kit()
    k.box(size, size, size, "wood_light")
    b = size * 0.16
    for sx in (-1, 1):
        for sy in (-1, 1):
            k.box(b, b, size * 1.04, "wood", x=sx * size * 0.46, y=sy * size * 0.46)
    for z in (0, size * 0.88):
        for s in (-1, 1):
            k.box(size * 1.04, b, b, "wood", y=s * size * 0.46, z=z)
            k.box(b, size * 1.04, b, "wood", x=s * size * 0.46, z=z)
    return k


def hay_bale(rng):
    k = Kit()
    n, r, l = 10, 0.042, 0.075
    part = Kit()
    part.cone(n, r, r, -l / 2, l / 2, "hay", t0=0.35, t1=0.75, rng=rng, jitter=0.04, cap_bottom=True)
    k.add_matrix(part, Matrix.Translation((0, 0, r * 0.96)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    return k


def log_pile(count=6, length=0.15, r=0.02):
    k = Kit()
    row, x, z, left = 3, 0, r, count
    while left > 0 and row > 0:
        for i in range(min(row, left)):
            part = Kit()
            part.cone(7, r, r, -length / 2, length / 2, "trunk", t0=0.6, t1=0.6, cap_bottom=True)
            # Pale cut ends, a hair proud of the bark.
            part.cone(7, r * 0.8, r * 0.8, length / 2, length / 2 + 0.002, "wood_light", t0=0.9, t1=0.9)
            part.cone(7, r * 0.8, r * 0.8, -length / 2 - 0.002, -length / 2, "wood_light", t0=0.9, t1=0.9, cap_bottom=True)
            y = (i - (row - 1) / 2) * r * 2.02
            k.add_matrix(part, Matrix.Translation((0, y, z)) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
        left -= row
        row -= 1
        z += r * 1.75
    return k


def brick_stack(rng, layers=3, across=3):
    k = Kit()
    bx, by, bz = 0.052, 0.026, 0.020
    for layer in range(layers):
        for i in range(across):
            offset = (i - (across - 1) / 2) * by * 1.12
            args = dict(z=layer * bz * 1.05, t0=0.25, t1=0.95)
            color = rng.choice(("clay", "clay2", "clay"))
            if layer % 2 == 0:
                k.box(bx * 1.6, by, bz, color, y=offset, **args)
            else:
                k.box(by, bx * 1.6, bz, color, x=offset, **args)
    return k


def cactus(rng, height=0.17):
    k = Kit()
    r = height * 0.12
    k.cone(7, r, r * 0.9, 0, height * 0.88, "cactus", t0=0.0, t1=0.8)
    k.cone(7, r * 0.9, r * 0.35, height * 0.88, height, "cactus", t0=0.8, t1=1.0)
    side = rng.choice((-1, 1))
    for s, z, h in ((side, 0.36, 0.34), (-side, 0.52, 0.26)):
        k.box(r * 2.2, r * 1.1, r * 1.1, "cactus", x=s * r * 1.5, z=height * z, t0=0.4, t1=0.6)
        k.cone(6, r * 0.62, r * 0.4, height * z, height * (z + h), "cactus", x=s * r * 2.4, t0=0.4, t1=1.0, cap_bottom=True)
    return k


def boat():
    """Small sailing boat, bow towards +Y."""
    k = Kit()
    def ring(w, z, bow, stern):
        return [(-w * 0.75, stern, z), (w * 0.75, stern, z), (w, -0.02, z), (w * 0.72, bow * 0.62, z), (0, bow, z),
                (-w * 0.72, bow * 0.62, z), (-w, -0.02, z)]
    # Painted fishing hull, sheer rising at the prow and a gold strake.
    def sheer(z):
        return [(x, y, z + max(0, y-.05)*.34 + max(0, -y-.05)*.18)
                for x, y, _ in ring(.051, z, .137, -.096)]
    k.rings([ring(.028, 0, .085, -.075), sheer(.035), sheer(.043), sheer(.055)],
            "ocean", [.15, .95, .95, .8], colors=["ocean", "wheat", "crimson"], cap_top=False)
    for y in (-.055, .061):
        k.box(.082, .016, .006, "wood", y=y, z=.042)
    k.face(ring(.042, .036, .107, -.086), "wood_light", .6)
    k.cone(5, 0.006, 0.004, 0.03, 0.27, "wood_dark", y=0.02)
    # The sail billows to +X; both sides are modelled so it needs no two-sided material.
    top, a, b, belly = (0, 0.018, 0.255), (0, 0.022, 0.085), (0.012, -0.095, 0.09), (0.034, -0.03, 0.14)
    for tri in ((top, belly, a), (a, belly, b), (b, belly, top)):
        k.face(tri, "sail", [0.9, 0.7, 0.4])
        k.face(tuple(reversed(tri)), "sail", [0.4, 0.5, 0.6])
    k.box(0.006, 0.125, 0.006, "wood_dark", x=0.004, y=-0.04, z=0.083)
    return k


# --- resource tokens: the 3D symbol of each resource ------------------------------------------------------------------
def res_timber(rng):
    return log_pile(6, 0.17, 0.024)


def res_clay(rng):
    return brick_stack(rng, 4, 3)


def res_grain(rng):
    k = Kit()
    for i in range(11):
        a = TAU * i / 10
        lean = 0.0 if i == 10 else 0.05
        x, y = math.cos(a) * lean, math.sin(a) * lean
        # Stalks cross at the tie, giving a sheaf silhouette.
        tilt = Matrix.Rotation(0 if i == 10 else -0.2, 4, (-math.sin(a), math.cos(a), 0))
        part = Kit()
        part.cone(4, 0.006, 0.006, -0.06, 0.07, "hay", t0=0.2, t1=0.7)
        part.cone(5, 0.006, 0.019, 0.07, 0.092, "wheat", t0=0.4, t1=0.7)
        part.cone(5, 0.019, 0, 0.092, 0.15, "wheat", t0=0.7, t1=1.0)
        k.add_matrix(part, Matrix.Translation((x * 0.35, y * 0.35, 0.062)) @ tilt.inverted())
    k.cone(9, 0.030, 0.030, 0.058, 0.074, "rope", cap_bottom=True)
    return k


def res_wool(rng):
    k = Kit()
    for x, y, z, r in ((0, 0, 0.06, 0.058), (0.05, 0.012, 0.045, 0.043), (-0.048, 0.018, 0.045, 0.044),
                       (0.008, -0.05, 0.042, 0.04), (0.0, 0.05, 0.045, 0.042)):
        k.blob(r, "wool", x=x, y=y, z=z, rng=rng, jitter=0.06, subdiv=2)
    return k


def res_ore(rng):
    k = Kit()
    k.blob(0.07, "slate", z=0.042, rng=rng, jitter=0.2, subdiv=1, squash=(1.1, 1, 0.8))
    for i in range(5):
        a = TAU * i / 5 + rng.uniform(-0.3, 0.3)
        part = Kit()
        h = rng.uniform(0.06, 0.09)
        part.cone(5, 0.016, 0.017, 0, h * 0.6, "ore", t0=0.1, t1=0.6)
        part.cone(5, 0.017, 0, h * 0.6, h, "ore", t0=0.6, t1=1.0)
        tilt = Matrix.Rotation(0.5, 4, (-math.sin(a), math.cos(a), 0))
        k.add_matrix(part, Matrix.Translation((math.cos(a) * 0.03, math.sin(a) * 0.03, 0.055)) @ tilt)
    return k
