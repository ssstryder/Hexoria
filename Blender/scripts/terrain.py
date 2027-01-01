"""Hex tiles. Pointy-top, corner radius 1 m, origin at the bottom centre, walkable top at TILE_TOP.

Kept clear on every tile so gameplay pieces fit without touching the art:
  * a disc of radius CLEARING around the centre, for the number token;
  * the sandstone rim, for roads and settlements.
"""
import math

from mathutils import Vector, noise

import landscape
import props
from meshkit import TAU, Kit, rng_for

TILE_TOP = 0.20
SEA_TOP = 0.09  # the sea itself is built in Unity, to fit each map
CLEARING = 0.33
SHEEP_SCALE = 1.5
STEPS_PER_LEG = 4  # points per straight walk, so that animals follow the slope

# What moves on each tile, filled while the tiles are made: name -> list of {model, ...}. Unity adds these to the prefabs.
LIFE = {}
RIM_INNER = 0.865
APOTHEM = math.sqrt(3) / 2


def corner(i, r=1.0, z=0.0):
    a = math.radians(30 + 60 * i)
    return Vector((r * math.cos(a), r * math.sin(a), z))


def hex_ring(r, z):
    return [corner(i, r, z) for i in range(6)]


def hex_radius(x, y):
    """0 at the centre, 1 on the border of the unit hex."""
    return max(abs(x * math.cos(math.radians(60 * i)) + y * math.sin(math.radians(60 * i))) for i in range(3)) / APOTHEM


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def relief_mask(x, y):
    """Relief fades out towards the rim and the token clearing."""
    return (1 - smooth(0.62, 0.84, hex_radius(x, y))) * smooth(CLEARING, CLEARING + 0.14, math.hypot(x, y))


def surface(kit, radius, z, height, color, n=9):
    """Triangulated hexagon with height(x, y) relief and a colour chosen per triangle."""
    for s in range(6):
        a, b = corner(s, radius / n), corner(s + 1, radius / n)

        def p(i, j):
            q = a * (i - j) + b * j
            return Vector((q.x, q.y, z + height(q.x, q.y)))

        for i in range(n):
            for j in range(i + 1):
                tris = [(p(i, j), p(i + 1, j), p(i + 1, j + 1))]
                if j < i:
                    tris.append((p(i, j), p(i + 1, j + 1), p(i, j + 1)))
                for tri in tris:
                    c = (tri[0] + tri[1] + tri[2]) / 3
                    name, t = color(c.x, c.y)
                    kit.face(tri, name, t)


def base(kit, side):
    """Bevelled body with a sandy foot that closes the joint between neighbouring tiles."""
    kit.rings([hex_ring(0.997, 0.0), hex_ring(0.997, 0.105), hex_ring(0.965, 0.125), hex_ring(0.965, 0.175),
               hex_ring(0.94, TILE_TOP), hex_ring(RIM_INNER, TILE_TOP)],
              side, [0.0, 0.7, 0.8, 0.55, 0.85, 0.75], cap_top=False, cap_bottom=True,
              colors=["sand", "sand", side, "sandstone", "sandstone"])


def patchy(seed, *names, scale=3.2, lo=0.35, hi=0.85):
    def pick(x, y):
        v = noise.noise(Vector((x * scale, y * scale, seed * 7.3)))
        fine = noise.noise(Vector((x * 9, y * 9, seed * 3.1)))
        index = min(len(names) - 1, max(0, int((v * 0.9 + 0.5) * len(names))))
        return names[index], lo + (hi - lo) * (0.5 + 0.5 * fine)
    return pick


def hills(seed, amount, scale=2.4):
    def h(x, y):
        return relief_mask(x, y) * amount * (0.5 + 0.5 * noise.noise(Vector((x * scale, y * scale, seed * 5.7))))
    return h


def scatter(rng, count, gap, inner=CLEARING + 0.07, outer=0.77, taken=None, tries=4000):
    """Random spots inside the decoration zone, kept 'gap' apart."""
    taken = taken if taken is not None else []
    out = []
    while len(out) < count and tries > 0:
        tries -= 1
        x, y = rng.uniform(-1, 1), rng.uniform(-1, 1)
        if hex_radius(x, y) > outer or math.hypot(x, y) < inner:
            continue
        if any(math.hypot(x - a, y - b) < gap + g for a, b, g in taken):
            continue
        taken.append((x, y, gap * 0.5))
        out.append((x, y))
    return out


def live(tile, model, at=(0, 0, 0), route=None, **settings):
    """Notes a moving thing. Positions are in Blender axes."""
    entry = {"model": model, "at": _point(at), "route": [_point(p) for p in route or []], **settings}
    LIFE.setdefault(tile, []).append(entry)


def _point(p):
    return {"x": round(p[0], 4), "y": round(p[1], 4), "z": round(p[2], 4)}


def _to_segment(p, a, b):
    ax, ay, dx, dy = a[0], a[1], b[0] - a[0], b[1] - a[1]
    t = min(1.0, max(0.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / max(1e-9, dx * dx + dy * dy)))
    return math.hypot(ax + dx * t - p[0], ay + dy * t - p[1])


def walk(rng, start, reach, stops, side, turning, obstacles, outer=0.70, inner=CLEARING + 0.05):
    """
    A closed round of stops near the start, with straight legs. Obstacles are (x, y, radius). On a leg the walker needs 'side'
    to its left and right; at a stop it turns around, so everything within 'turning' must be free.
    """
    def roomy(p):
        return (hex_radius(*p) < outer and math.hypot(*p) > inner
                and all(math.dist(p, o[:2]) > o[2] + turning for o in obstacles))

    def free(a, b):
        for i in range(9):
            x, y = a[0] + (b[0] - a[0]) * i / 8, a[1] + (b[1] - a[1]) * i / 8
            if hex_radius(x, y) > outer or math.hypot(x, y) < inner:
                return False
        return all(_to_segment(o, a, b) > o[2] + side for o in obstacles)

    if not roomy(start):
        return []
    round_ = [start]
    for _ in range(600):
        if len(round_) == stops:
            break
        a, r = rng.uniform(0, TAU), rng.uniform(0.4, 1.0) * reach
        p = (start[0] + math.cos(a) * r, start[1] + math.sin(a) * r)
        if math.dist(p, round_[-1]) > 0.35 * reach and roomy(p) and free(round_[-1], p) and free(p, start):
            round_.append(p)
    return round_


def flock_rounds(rng, count, side, turning, obstacles):
    """One round per sheep. No two can ever touch, wherever each happens to be."""
    for _ in range(400):
        taken, rounds = list(obstacles), []
        for _ in range(count * 25):
            a, r = rng.uniform(0, TAU), rng.uniform(CLEARING + 0.06, 0.74)
            stops = walk(rng, (math.cos(a) * r, math.sin(a) * r), 0.20, 3, side, turning, taken)
            if len(stops) < 2:
                continue
            rounds.append(stops)
            if len(rounds) == count:
                return rounds
            for i, p in enumerate(stops):
                q = stops[(i + 1) % len(stops)]
                taken.append((p[0], p[1], turning))
                taken += [(p[0] + (q[0] - p[0]) * s / 6, p[1] + (q[1] - p[1]) * s / 6, side) for s in range(1, 6)]
    raise ValueError("the flock does not fit: use fewer or smaller sheep")


def on_ground(stops, height):
    """Cuts every leg of a closed round into STEPS_PER_LEG pieces that lie on the ground."""
    out = []
    for i, a in enumerate(stops):
        b = stops[(i + 1) % len(stops)]
        for s in range(STEPS_PER_LEG):
            x, y = a[0] + (b[0] - a[0]) * s / STEPS_PER_LEG, a[1] + (b[1] - a[1]) * s / STEPS_PER_LEG
            out.append((x, y, TILE_TOP + height(x, y)))
    return out


def sway(kit, height, rng):
    """How far the wind bends a plant of this height: tall ones most."""
    return kit.rooted(min(1.0, 0.25 + height * 1.6), height, rng.random())


def forest(name, seed, broad):
    rng, k = rng_for(name), Kit()
    base(k, "earth")
    h = hills(seed, 0.07)
    surface(k, RIM_INNER, TILE_TOP, h, patchy(seed, "forest_ground2", "forest_ground", "forest_ground"))
    # Pinhal litoral, with a timber pile beside the clearing.
    x, y = (.35, -.45) if seed == 1 else (-.34, -.46)
    k.add(props.log_pile(6, .22, .034), x, y, TILE_TOP + h(x,y) - .009, rot=.45)
    taken = [(x,y,.15)]
    for x, y in scatter(rng, 29, 0.058, inner=0.45, outer=0.80, taken=taken):
        z = TILE_TOP + h(x, y) - 0.005
        # Lower trees near the clearing keep the number readable from every side.
        size = 0.55 + 0.45 * smooth(0.44, 0.66, math.hypot(x, y))
        if rng.random() < broad:
            tall = size * rng.uniform(.31, .40)
            k.add(sway(landscape.umbrella_pine(rng, tall), tall, rng), x, y, z)
        elif rng.random() < .12:
            tall = size * rng.uniform(0.27, 0.36)
            k.add(sway(props.broadleaf(rng, tall, rng.choice(("leaf", "leaf", "leaf_warm"))), tall, rng), x, y, z)
        else:
            tall = size * rng.uniform(0.32, 0.50)
            k.add(sway(props.pine(rng, tall, rng.choice(("pine", "pine", "pine_light"))), tall, rng), x, y, z)
    for x, y in scatter(rng, 5, 0.04, taken=taken):
        k.add(props.rock(rng, rng.uniform(0.025, 0.045)), x, y, TILE_TOP + h(x, y))
    for x, y in scatter(rng, 6, 0.03, taken=taken, inner=CLEARING):
        k.add(props.bush(rng, 0.032, "leaf"), x, y, TILE_TOP + h(x, y))
    for i in range(2):
        live(name, "Songbird", (0.05 * i, -0.04 * i, TILE_TOP + 0.52 + 0.07 * i), radius=0.40 + 0.07 * i, speed=0.36)
    return k


def farmland(name, seed, spin):
    """Ploughed plots around the clearing, with crop rows, hedges and hay bales."""
    rng, k = rng_for(name), Kit()
    base(k, "earth")
    surface(k, RIM_INNER, TILE_TOP, lambda x, y: 0, patchy(seed, "soil", lo=0.45, hi=0.8))
    plots = 5
    for p in range(plots):
        a0 = spin + TAU * p / plots
        mid = a0 + math.pi / plots
        row_dir = mid + (math.pi / 2 if p % 2 else 0)
        dx, dy = math.cos(row_dir), math.sin(row_dir)
        nx, ny = -dy, dx
        crop = ("wheat", "wheat2", "wheat")[p % 3]

        def inside(x, y):
            turn = (math.atan2(y, x) - a0) % TAU
            r = math.hypot(x, y)
            gap = 0.035 / max(r, 0.1)
            return gap < turn < TAU / plots - gap and r > CLEARING + 0.03 and hex_radius(x, y) < 0.80

        if p == 3:
            continue  # one plot is already harvested; bales go here
        step, cell = 0.052, 0.045
        for i in range(-20, 21):
            for j in range(-22, 23):
                x = nx * i * step + dx * j * cell
                y = ny * i * step + dy * j * cell
                if not inside(x, y):
                    continue
                hgt = 0.075 + 0.022 * noise.noise(Vector((x * 6, y * 6, seed)))
                stalks = Kit()
                stalks.box(cell * 1.02, step * 0.66, hgt, crop, taper=0.72, t0=0.0, t1=0.8 + rng.uniform(-0.15, 0.2))
                # One phase for the whole field: neighbouring boxes must not part.
                k.add(stalks.rooted(0.5, hgt, 0.0), x, y, TILE_TOP, rot=row_dir)
    a = spin + TAU * 3 / plots + math.pi / plots
    # Poppies at the edges of the cut wheat.
    for offset in (-.46, .42):
        for j in range(5):
            r = .41 + j*.043
            angle = a + offset + .023*math.sin(5*j)
            x, y = math.cos(angle)*r, math.sin(angle)*r
            k.cone(4,.007,.004,TILE_TOP,TILE_TOP+.048,"leaf",x=x,y=y)
            k.cone(6,.009,.021,TILE_TOP+.045,TILE_TOP+.061,"crimson",x=x,y=y)
    # A windmill stands on the harvested plot and looks outward.
    mx, my = math.cos(a) * 0.575, math.sin(a) * 0.575
    mill = props.windmill(rng)
    # Whitewash and an Alentejo blue stripe below the sails.
    mill.cone(8,.072,.069,.001,.031,"ocean2")
    mill.cone(8,.063,.062,.055,.064,"ocean2")
    for side in (-1,1):
        mill.box(.007,.027,.039,"ocean",x=side*.056,z=.091)
        mill.box(.009,.015,.025,"wood_dark",x=side*.056,z=.097)
    k.add(mill, mx, my, TILE_TOP, rot=a - math.pi / 2, scale=1.45)
    hub, up = (0.575 + props.MILL_HUB[0] * 1.45), props.MILL_HUB[1] * 1.45
    live(name, "MillSails", (math.cos(a) * hub, math.sin(a) * hub, TILE_TOP + up), turn=a - math.pi / 2, scale=1.45)
    for r, off in ((0.44, -0.30), (0.45, 0.28), (0.66, -0.26)):
        k.add(props.hay_bale(rng), math.cos(a + off) * r, math.sin(a + off) * r, TILE_TOP, rot=rng.uniform(0, TAU))
    k.add(props.fence(rng, 0.30), math.cos(a) * 0.735, math.sin(a) * 0.735, TILE_TOP, rot=a + math.pi / 2)
    k.add(sway(props.broadleaf(rng, 0.23, "leaf"), 0.23, rng), math.cos(a + 0.42) * 0.62, math.sin(a + 0.42) * 0.62, TILE_TOP)
    return k


def pasture(name, seed, flock):
    rng, k = rng_for(name), Kit()
    base(k, "earth")
    h = hills(seed, 0.11, 2.0)
    surface(k, RIM_INNER, TILE_TOP, h, patchy(seed, "grass2", "grass", scale=1.6, lo=0.4, hi=0.75))
    taken = []
    a = rng.uniform(0, TAU)
    for i in range(3):
        b = a + i * 0.52
        x, y = math.cos(b) * 0.66, math.sin(b) * 0.66
        # Four independently angled groups of capstones.
        angles = [rng.uniform(-.11, .11) for _ in range(4)]
        turn = b + math.pi / 2
        k.add(landscape.field_wall(x, y, turn, h, angles, rng_for(f"{name}-wall-{i}")), x, y, TILE_TOP, rot=turn)
        taken.append((x, y, 0.12))
    fences = [(x + s * -math.sin(b), y + s * math.cos(b), 0.03) for i in range(3) for b in (a + i * 0.52,)
              for x, y in ((math.cos(b) * 0.66, math.sin(b) * 0.66),) for s in (-0.16, -0.08, 0, 0.08, 0.16)]
    trees = scatter(rng, 2, 0.10, inner=0.56, taken=taken)  # farther in they would hide the number
    bushes = scatter(rng, 3, 0.05, taken=taken)
    for x, y in trees:
        tall = rng.uniform(0.24, 0.3)
        k.add(sway(props.broadleaf(rng, tall, "leaf"), tall, rng), x, y, TILE_TOP + h(x, y) - 0.005)
    for x, y in bushes:
        k.add(props.bush(rng, 0.04, "leaf"), x, y, TILE_TOP + h(x, y))
    obstacles = fences + [(x, y, 0.05) for x, y in trees + bushes]
    for stops in flock_rounds(rng, flock, props.SHEEP_SIDE * SHEEP_SCALE, props.SHEEP_NOSE * SHEEP_SCALE, obstacles):
        x, y = stops[0]
        live(name, "Sheep", (x, y, TILE_TOP + h(x, y)), on_ground(stops, h), steps=STEPS_PER_LEG, scale=SHEEP_SCALE)
    for x, y in scatter(rng, 26, 0.03, taken=taken, inner=CLEARING):
        k.add(props.grass_tuft(rng, 0.04).rooted(0.28, 0.045, rng.random()), x, y, TILE_TOP + h(x, y) - 0.003)
    return k


def peak(kit, rng, x, y, r, height, snow=0.62):
    n = 8
    turn = rng.uniform(0, TAU)
    spokes = [rng.uniform(0.82, 1.18) for _ in range(n)]
    levels = [0.0, 0.28, 0.52, 0.74, 0.92]
    rings = []
    for lv in levels:
        width = r * (1 - lv) ** 0.85
        lean = lv * r * 0.12
        rings.append([(x + lean + width * spokes[i] * rng.uniform(0.92, 1.08) * math.cos(turn + TAU * i / n),
                       y + width * spokes[i] * rng.uniform(0.92, 1.08) * math.sin(turn + TAU * i / n),
                       TILE_TOP - 0.01 + height * lv + (rng.uniform(-0.05, 0.05) * height if 0 < lv < 0.9 else 0))
                      for i in range(n)])
    apex = (x + r * 0.12, y, TILE_TOP + height)
    for lv in range(len(levels)):
        for i in range(n):
            j = (i + 1) % n
            snowy = levels[lv] + rng.uniform(-0.09, 0.09) > snow - 0.12
            color = "snow" if snowy else rng.choice(("slate", "slate", "slate_dark", "stone"))
            t0, t1 = (0.55, 1.0) if snowy else (levels[lv] * 0.9, levels[lv] * 0.9 + 0.3)
            if lv == len(levels) - 1:
                kit.face([rings[lv][i], rings[lv][j], apex], color, [t0, t0, t1])
            else:
                # Two triangles per quad, alternating the diagonal, for a chiselled look.
                a, b, c, d = rings[lv][i], rings[lv][j], rings[lv + 1][j], rings[lv + 1][i]
                split = ((a, b, c), (a, c, d)) if (i + lv) % 2 else ((a, b, d), (b, c, d))
                for tri in split:
                    kit.face(tri, color, [t1 if q in (c, d) else t0 for q in tri])


def mountain(name, seed, layout):
    rng, k = rng_for(name), Kit()
    base(k, "slate_dark")
    h = hills(seed, 0.06, 4.0)
    surface(k, RIM_INNER, TILE_TOP, h, patchy(seed, "slate", "stone", scale=2.6, lo=0.4, hi=0.75))
    taken = []
    for angle, dist, r, height in layout:
        x, y = math.cos(angle) * dist, math.sin(angle) * dist
        peak(k, rng, x, y, r, height)
        taken.append((x, y, r * 0.9))
    # Granite waymarks (mariolas) and exposed ore on the Estrela trails.
    for i, (x, y) in enumerate(scatter(rng, 7, .066, taken=taken)):
        if i < 3:
            z = TILE_TOP + h(x,y) - .016
            for j in range(5):
                r = .067 - j*.011
                k.cone(6,r,r*.79,z,z+.044,"stone" if j%2 else "slate_dark",x=x,y=y,rot=j*.65)
                z += .042
            if i != 0:
                continue
            k.cone(5,.015,.015,z-.001,z+.059,"wood_dark",x=x,y=y)
            k.box(.068,.015,.017,"wheat",x=x,y=y,z=z+.022)
            k.box(.068,.015,.017,"crimson",x=x,y=y,z=z+.039)
            continue
        tall = rng.uniform(0.15, 0.22)
        k.add(sway(props.pine(rng, tall, "pine"), tall, rng), x, y, TILE_TOP + h(x, y) - 0.005)
    for x, y in scatter(rng, 9, 0.03, taken=taken, inner=CLEARING):
        k.add(props.rock(rng, rng.uniform(0.025, 0.05), rng.choice(("ore", "slate_dark"))), x, y, TILE_TOP + h(x, y))
    # Clouds hang on the shoulders of the two highest peaks, and an eagle circles above everything.
    for angle, dist, r, height in sorted(layout, key=lambda peak_: -peak_[3])[:2]:
        live(name, "Cloud", (math.cos(angle) * (dist + 0.03), math.sin(angle) * (dist + 0.03), TILE_TOP + height * 0.74),
             radius=0.09, speed=0.03, turn=angle, scale=1.15)
    live(name, "Eagle", (0, 0, TILE_TOP + max(p[3] for p in layout) + 0.16), radius=0.46, speed=0.22)
    return k


def quarry(name, seed, spin):
    """Terraced clay banks around the clearing, with stacked bricks and a handcart track."""
    rng, k = rng_for(name), Kit()
    base(k, "clay3")
    surface(k, RIM_INNER, TILE_TOP, hills(seed, 0.03, 4.0), patchy(seed, "clay", lo=0.35, hi=0.8))
    taken = []
    for angle, dist, r, steps in ((0.2, 0.58, 0.235, 4), (1.15, 0.60, 0.20, 3), (2.25, 0.59, 0.22, 4), (3.35, 0.61, 0.16, 2)):
        a = spin + angle
        x, y = math.cos(a) * dist, math.sin(a) * dist
        taken.append((x, y, r * 0.95))
        n, turn = 7, rng.uniform(0, TAU)
        spokes = [rng.uniform(0.86, 1.10) for _ in range(n)]
        z, width = TILE_TOP - 0.01, r
        for s in range(steps):
            top = z + rng.uniform(0.05, 0.075)

            def ring(w, zz):
                return [(x + w * spokes[i] * math.cos(turn + TAU * i / n), y + w * spokes[i] * math.sin(turn + TAU * i / n), zz)
                        for i in range(n)]
            k.rings([ring(width, z), ring(width * 0.93, top)], "clay", [0.1, 0.95],
                    colors=[("clay", "clay3", "clay2", "clay")[s % 4]])
            z, width = top, width * 0.72
    a = spin + 4.45
    k.add(landscape.pottery(), math.cos(a)*.56, math.sin(a)*.56, TILE_TOP+.007, rot=a+math.pi/2)
    taken.append((math.cos(a)*.56, math.sin(a)*.56, .194))
    for r, off, rot in ((.59, .43, 1.1), (.59, -.43, 0.0)):
        x, y = math.cos(a + off) * r, math.sin(a + off) * r
        k.add(props.brick_stack(rng, rng.choice((3, 4)), 3), x, y, TILE_TOP + 0.008, rot=rot, scale=1.2)
        taken.append((x, y, 0.07))
    a = spin + 5.35
    x, y = math.cos(a) * 0.58, math.sin(a) * 0.58
    # A cart goes back and forth on a short track.
    k.add(props.rails(), x, y, TILE_TOP + 0.012, rot=a + math.pi / 2)
    ends = [(x + s * 0.155 * -math.sin(a), y + s * 0.155 * math.cos(a), TILE_TOP + 0.030) for s in (-1, 1)]
    live(name, "Cart", ends[0], ends, steps=1, turn=a)
    taken += [(x + s * -math.sin(a), y + s * math.cos(a), 0.05) for s in (-0.2, -0.1, 0, 0.1, 0.2)]
    for x, y in scatter(rng, 9, 0.03, taken=taken, inner=CLEARING):
        k.add(props.rock(rng, rng.uniform(0.022, 0.042), rng.choice(("clay", "clay3"))), x, y, TILE_TOP)
    return k


def desert(name, seed):
    rng, k = rng_for(name), Kit()
    base(k, "dune2")

    def dunes(x, y):
        ridge = 1 - abs(math.sin(x * 3.4 + y * 1.5 + 1.2 * noise.noise(Vector((x * 2, y * 2, seed)))))
        return relief_mask(x, y) * 0.10 * smooth(0.0, 1.0, ridge)
    surface(k, RIM_INNER, TILE_TOP, dunes, patchy(seed, "dune", lo=0.45, hi=0.9), n=12)
    taken = []
    # Algarve dunes. Keep the four old obstacle centres for the rolling scrub.
    for x, y in scatter(rng, 4, .16, taken=taken):
        height = rng.uniform(.20,.30)
        turn = rng.choice((-1, 1)) * rng.uniform(0, TAU)
        beach = rng_for(f"beach-{x}")
        for i in range(6):
            a = turn + i * TAU / 6
            u, v = x + .057*math.cos(a), y + .057*math.sin(a)
            k.add(props.grass_tuft(beach, height*.37, "leaf_warm" if i%2 else "hay"),
                  u,v,TILE_TOP+dunes(u,v)-.012,rot=a)
    x, y = -.42, .40
    k.add(landscape.coastal_arch(rng), x, y, TILE_TOP+.004, rot=.64)

    taken.append((x, y, 0.13))
    for x, y in scatter(rng, 7, 0.05, taken=taken):
        k.add(props.rock(rng, rng.uniform(0.025, 0.05), "sandstone"), x, y, TILE_TOP + dunes(x, y))
    obstacles = [(x, y, 0.06) for x, y, _ in taken] + [(-0.42, 0.40, 0.14)]
    for start in ((0.44, -0.22), (-0.30, -0.42), (0.10, 0.52)):
        stops = walk(rng, start, 0.42, 5, 0.045, 0.045, obstacles, outer=0.76)
        if len(stops) >= 4:
            live(name, "Tumbleweed", start + (TILE_TOP + dunes(*start),), on_ground(stops, dunes), steps=STEPS_PER_LEG)
            break
    else:
        raise ValueError("no free round for the tumbleweed: move the starting points")
    return k


def _ring_of_peaks(turn, sizes):
    return [(turn + TAU * i / len(sizes), 0.565, r, h) for i, (r, h) in enumerate(sizes)]


TILES = {
    "HEX_Forest_01": lambda n: forest(n, 1, 0.35),
    "HEX_Forest_02": lambda n: forest(n, 2, 0.60),
    "HEX_Farmland_01": lambda n: farmland(n, 3, 0.3),
    "HEX_Farmland_02": lambda n: farmland(n, 4, 1.4),
    "HEX_Pasture_01": lambda n: pasture(n, 5, 5),
    "HEX_Pasture_02": lambda n: pasture(n, 6, 4),
    "HEX_Mountain_01": lambda n: mountain(n, 7, _ring_of_peaks(0.5, [(0.26, 0.66), (0.19, 0.38), (0.24, 0.54), (0.17, 0.30), (0.21, 0.44)])),
    "HEX_Mountain_02": lambda n: mountain(n, 8, _ring_of_peaks(1.3, [(0.25, 0.60), (0.17, 0.32), (0.22, 0.48), (0.24, 0.56), (0.16, 0.28)])),
    "HEX_Quarry_01": lambda n: quarry(n, 9, 0.0),
    "HEX_Quarry_02": lambda n: quarry(n, 10, 2.1),
    "HEX_Desert_01": lambda n: desert(n, 11),
}
