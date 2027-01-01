"""Match pieces: roads, settlements, cities, the raider, dice and placement markers.

Faces coloured "team" are tinted with the owner's colour in Unity. Origins are at the base (z = 0), except the die's, which is
at its centre. Fronts face -Y (Unity -Z, towards the default camera).
"""
import math

from mathutils import Matrix, Vector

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


def tiled_roof(k, length, width, eave, rise, trim=TEAM):
    """Three overlapping courses of fired clay and a rounded ridge above a painted fascia."""
    k.box(length, width, .012, trim, z=eave-.012, t0=.55, t1=1)
    for sign in (-1, 1):
        for i, clay in enumerate(("clay", "clay2", "clay")):
            y = sign * width / 2
            y0, y1 = y * (3-i)/3, y * (2-i)/3
            lo, hi = eave + rise*i/3, eave + rise*(i+1)/3
            k.add(prism([(y0, lo), (y0, lo+.010), (y1, hi+.006), (y1, hi)],
                        -length/2, length/2, clay, .66+.13*i))
    rod(k, (-length/2, 0, eave+rise+.006), (length/2, 0, eave+rise+.006),
        .009, .009, "clay2", 7, .8, .9)


def cottage(length, width, eave, rise, rear_windows=True):
    """Whitewashed walls with a coloured soco, shutters and a recessed timber door."""
    k = Kit()
    x, y = length/2, width/2
    k.add(prism([(-y, 0), (y, 0), (y, eave), (0, eave+rise), (-y, eave)], -x, x, "wool", .97))
    k.box(length+.006, width+.006, .023, TEAM, t0=.5, t1=1)
    tiled_roof(k, length+.020, width+.018, eave, rise)
    k.box(.042, .009, .072, TEAM, y=-y, t0=.55, t1=.95)
    k.box(.027, .012, .062, "wood_dark", y=-y, t0=.12, t1=.5)
    for sign in (-1, 1):
        for side in ((-1, 1) if rear_windows else (-1,)):
            k.box(.033, .007, .034, TEAM, x=sign*x*.60, y=side*y, z=.039, t0=.65, t1=1)
            k.box(.014, .009, .027, "slate_dark", x=sign*x*.60, y=side*y, z=.043)
        k.box(.006, .030, .040, TEAM, x=sign*x, z=.039)
        k.box(.009, .016, .029, "wood_dark", x=sign*x, z=.045)
    return k


def chimney(k, x, y, z):
    """Algarve chimney with an open lantern and a conical clay hat."""
    k.box(.037, .037, .067, "wool", x=x, y=y, z=z, taper=.77, t0=.65, t1=1)
    k.box(.042, .042, .008, "cream", x=x, y=y, z=z+.065)
    for i in range(6):
        a = TAU*i/6
        k.cone(4, .005, .005, z+.073, z+.096, "wool", x=x+.015*math.cos(a), y=y+.015*math.sin(a))
    k.cone(8, .025, .004, z+.096, z+.118, "clay2", x=x, y=y, cap_bottom=True)


# --- player pieces ----------------------------------------------------------------------------------------------------
def road(name):
    """Rossio-style calcada along X, with continuous team kerbs and a pennant."""
    rng, k = rng_for(name), Kit()
    length, half = 0.66, 0.076
    def ring(b, z):
        x, y, c = length / 2 - b, half - b, 0.030
        return [(-x + c, -y, z), (x - c, -y, z), (x, -y + c, z), (x, y - c, z), (x - c, y, z), (-x + c, y, z),
                (-x, y - c, z), (-x, -y + c, z)]
    k.rings([ring(0, 0), ring(0, 0.016), ring(0.006, 0.022)], "slate_dark", [0.0, 0.3, 0.5], cap_bottom=True)

    # Broad coloured edges read as a single route even at the six-player zoom.
    for side in (-1, 1):
        block(k, .608, .045, .029, TEAM, y=side*.052, z=.016, bevel=.003, t=1)
    # Alternating limestone and basalt. Each strip shares its wave boundary with its neighbour.
    count = 32
    for i in range(count):
        x0 = -.31 + i*.62/count
        x1 = x0 + .62/count - .0009

        def course(x):
            offset = .013 * math.sin(x * TAU * 3 / .62)
            return (-.030, offset-.010, offset+.010, .030)

        left, right = course(x0), course(x1)
        for j, stone in enumerate(("cream", "sheep_face", "cream")):
            z = .039 + rng.uniform(-.0006, .0006)
            outline = [(x0,left[j]), (x1,right[j]), (x1,right[j+1]), (x0,left[j+1])]
            k.rings([[(x,y,h) for x,y in outline] for h in (.021,z)], stone,
                    [.1, rng.uniform(.72, 1) if j != 1 else .08])
    for side in (-1, 1):
        block(k, .024, .100, .024, TEAM, x=side*.315, z=.018, bevel=.003, t=1)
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
    k = Kit()
    block(k, .248, .214, .021, TEAM, t=1)
    block(k, .215, .178, .008, "cream", z=.021, bevel=.003)
    k.add(cottage(.186, .112, .106, .052), y=.018, z=.029)
    chimney(k, -.061, .041, .132)
    # A two-step doorstep and paired terracotta planters.
    k.box(.061, .043, .008, "stone", y=-.060, z=.029)
    for x in (-.075, .075):
        k.cone(7, .012, .018, .029, .054, "clay2", x=x, y=-.063)
        k.blob(.018, "leaf", x=x, y=-.063, z=.059)
    return k


def bell_tower():
    k = Kit()
    k.box(.101, .101, .228, "wool", t0=.72, t1=1)
    k.box(.108, .108, .029, TEAM, t0=.65, t1=1)
    k.box(.116, .116, .015, TEAM, z=.221, t0=.6, t1=1)
    # Open belfry with four piers and a flared brass bell, visible from every side.
    for i in range(4):
        side = Kit()
        side.box(.019, .019, .074, "wool", x=.041, y=-.041, z=.236)
        side.box(.025, .006, .067, TEAM, y=-.051, z=.119)
        side.box(.013, .008, .053, "slate_dark", y=-.052, z=.126)
        for sign in (-1, 1):
            arch = [(sign*.032, .277), (sign*.022, .296), (0, .303), (0, .311), (sign*.032, .311)]
            side.add(prism(arch, .032, .050, "wool", .95), rot=-QUARTER)
        k.add(side, rot=i*QUARTER)
    k.cone(8, .028, .015, .253, .293, "bronze", t0=1, t1=.75, cap_bottom=True)
    k.cone(8, .031, .026, .252, .260, "wheat", cap_bottom=True)
    k.cone(6, .007, .007, .244, .313, "wood_dark")
    k.box(.118, .118, .013, "cream", z=.310)
    # Faceted, team-coloured cupola with a gilt finial.
    for z, top, r, end in ((.323, .343, .063, .056), (.343, .371, .056, .035), (.371, .390, .035, .009)):
        k.cone(8, r, end, z, top, TEAM, rot=TAU/16, t0=.62, t1=1)
    k.blob(.012, "wheat", z=.397)
    return k


def city(name):
    k = Kit()
    k.cone(16, .209, .205, 0, .025, TEAM, t0=.48, t1=1, cap_bottom=True)
    k.cone(16, .177, .174, .025, .031, "cream", t0=.55, t1=.94)
    # Calçada diamonds across the public square.
    for i in range(-2, 1):
        k.box(.024, .024, .002, "slate_dark", x=i*.037, y=-.117, z=.031, rot=QUARTER/2)
    k.add(bell_tower(), -.086, .054, .031)
    k.add(cottage(.164, .100, .144, .045), .050, .062, .031)
    k.add(cottage(.130, .086, .098, .039), .077, -.062, .031, rot=QUARTER)
    k.add(cottage(.133, .081, .092, .039, rear_windows=False), -.066, -.046, .031, scale=.93)
    return k


# --- neutral objects --------------------------------------------------------------------------------------------------
def raider(name):
    rng, k = rng_for(name), Kit()
    k.cone(20, 0.098, 0.100, 0, 0.012, "wood_dark", t0=0.0, t1=0.3, cap_bottom=True)
    k.cone(20, 0.100, 0.094, 0.012, 0.020, "crimson", t0=0.5, t1=0.8)
    k.cone(20, 0.094, 0.090, 0.020, 0.028, "slate_dark", t0=0.1, t1=0.25)
    # A highwayman in a pleated shepherd's cape, facing the board camera.
    def fold(radius, z, depth, lean):
        return [(radius * (1 if i%2 else .86) * math.cos(i*TAU/16),
                 lean + depth * (1 if i%2 else .86) * math.sin(i*TAU/16), z) for i in range(16)]

    k.rings([fold(.092,.028,.080,.012), fold(.088,.046,.078,.012),
             fold(.062,.194,.058,.004), fold(.077,.244,.056,0), fold(.034,.278,.032,0)],
            "sheep_face", [.12,.65,.16,.93,.35], colors=["wood_dark","sheep_face","sheep_face","sheep_face"])
    # Red kerchief and loose tails over the charcoal cape.
    k.cone(10,.064,.043,.245,.288,"crimson", y=-.006, t0=.45,t1=1)
    for x,z in ((-.045,.148),(-.012,.179)):
        k.add(prism([(-.018,.26),(.018,.26),(x,z)],-.005,.005,"crimson",.91), y=-.061,rot=-QUARTER)
    k.blob(.016,"bronze",y=-.069,z=.25)
    k.cone(10,.043,.048,.278,.364,"wood_dark",y=-.007)
    k.cone(10,.045,.049,.283,.306,"crimson",y=-.009,t0=.55,t1=1)
    for side in (-1,1):
        k.box(.016,.011,.007,"cream",x=side*.018,y=-.052,z=.316,
              tilt=Matrix.Rotation(-side*.2,4,"Y"))

    # Wide felt brim, scarlet ribbon and brass buckle, visible even from above.
    hat = Kit()
    hat.cone(16,.108,.11,0,.009,"sheep_face",t0=.12,t1=.78,cap_bottom=True)
    hat.cone(16,.11,.105,.009,.014,"wood_dark",t0=.55,t1=.86)
    hat.cone(12,.065,.052,.014,.078,"sheep_face",t0=.22,t1=.93)
    hat.cone(12,.067,.062,.015,.037,"crimson",t0=.7,t1=1)
    hat.box(.026,.01,.019,"bronze",y=-.062,z=.016)
    hat.box(.014,.007,.009,"wood_dark",y=-.067,z=.021)
    k.add_matrix(hat, Matrix.Translation((0,-.006,.352)) @ Matrix.Rotation(-.105,4,"Y")
                 @ Matrix.Rotation(-.37,4,"X"))

    # Walking staff and a tied purse instead of military equipment.
    for side in (-1,1):
        hand = (side*.087,-.062,.204 if side == 1 else .184)
        rod(k,(side*.048,0,.235),hand,.023,.019,"sheep_face",6)
        k.blob(.019,"wood_dark",*hand)
    rod(k,(.074,-.052,.024),(.096,-.068,.3),.009,.008,"wood",7)
    k.blob(.014,"bronze",.096,-.068,.3)
    k.blob(.049,"hay",-.087,-.061,.119,rng=rng,jitter=.06,subdiv=2,squash=(.93,.84,1.08))
    k.cone(8,.022,.035,.157,.186,"hay",x=-.087,y=-.061,t0=.3,t1=.99)
    k.cone(8,.028,.028,.158,.167,"wood_dark",x=-.087,y=-.061)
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
