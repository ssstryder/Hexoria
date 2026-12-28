"""Harbour, tokens, highlight frames, scenery and everything that moves."""
import math

import props
import terrain
from meshkit import TAU, Kit, rng_for
from terrain import SEA_TOP, TILE_TOP, hex_ring


def harbor(name):
    """Origin: midpoint of the coastal edge at z = 0. The sea lies towards +Y; the edge runs along X."""
    rng, k = rng_for(name), Kit()
    deck = TILE_TOP - 0.035
    # Main pier
    for i in range(9):
        k.box(0.20 + rng.uniform(-0.012, 0.012), 0.043, 0.016, rng.choice(("wood", "wood_light")), y=0.05 + i * 0.049, z=deck,
              rot=rng.uniform(-0.03, 0.03))
    for y in (0.08, 0.27, 0.45):
        for x in (-0.095, 0.095):
            k.cone(6, 0.014, 0.013, 0.0, deck + 0.055, "wood_dark", x=x, y=y)
    # Two gangways that reach the corners this harbour serves
    for s in (-1, 1):
        steps = 6
        for i in range(steps):
            f = i / (steps - 1)
            k.box(0.052, 0.09, 0.014, rng.choice(("wood", "wood_light")), x=s * (0.12 + f * 0.31), y=0.10 - f * 0.055,
                  z=deck + 0.002, rot=-s * 0.18)
        k.cone(6, 0.012, 0.011, 0.0, deck + 0.05, "wood_dark", x=s * 0.27, y=0.125)
    k.add(props.crate(), 0.05, 0.36, deck + 0.016, rot=0.3)
    k.add(props.crate(0.045), 0.045, 0.30, deck + 0.016, rot=-0.2)
    k.add(props.barrel(), -0.055, 0.40, deck + 0.016)
    k.add(props.barrel(), -0.06, 0.33, deck + 0.016)
    terrain.live(name, "Boat", (0.27, 0.36, SEA_TOP - 0.012), turn=0.25, scale=1.25)  # it rides the waves
    return k


def plaque(name):
    """Floating sign that carries a harbour's ratio. Origin at the waterline."""
    k = Kit()
    k.cone(24, 0.235, 0.235, -0.02, 0.028, "wood_dark", t0=0.2, t1=0.7)
    k.cone(24, 0.235, 0.215, 0.028, 0.042, "bronze", t0=0.5, t1=0.9)
    k.cone(24, 0.200, 0.200, 0.040, 0.046, "cream", t0=0.6, t1=0.75)
    return k


def number_token(name):
    k = Kit()
    k.cone(28, 0.232, 0.245, 0.0, 0.012, "bronze", t0=0.2, t1=0.6)
    k.cone(28, 0.245, 0.245, 0.012, 0.030, "bronze", t0=0.6, t1=0.8)
    k.cone(28, 0.245, 0.228, 0.030, 0.042, "bronze", t0=0.8, t1=1.0)
    k.cone(28, 0.212, 0.212, 0.040, 0.046, "cream", t0=0.6, t1=0.8)
    return k


def hex_frame(name):
    """Thin raised border that sits on a tile's rim to mark hover or selection. Uses its own material."""
    k = Kit()
    outer, inner, top = hex_ring(0.955, 0.0), hex_ring(0.88, 0.0), 0.016
    outer_t, inner_t = hex_ring(0.945, top), hex_ring(0.89, top)
    for i in range(6):
        j = (i + 1) % 6
        k.face([outer[i], outer[j], outer_t[j], outer_t[i]], "cream", 0.5)
        k.face([outer_t[i], outer_t[j], inner_t[j], inner_t[i]], "cream", 0.9)
        k.face([inner_t[i], inner_t[j], inner[j], inner[i]], "cream", 0.5)
    return k


def reef(name):
    """Rocks breaking the surface, each in a ring of foam. Origin on the water."""
    rng, k = rng_for(name), Kit()
    for x, y, size in ((0.0, 0.05, 0.10), (0.19, -0.08, 0.065), (-0.17, -0.11, 0.075), (-0.06, 0.25, 0.05)):
        k.cone(8, size * 1.5, size * 1.3, -0.03, 0.012, "foam", x=x, y=y, rng=rng, jitter=0.15)
        k.add(props.rock(rng, size, "slate"), x, y, 0.0)
    return k


def _prop(maker):
    return lambda n: maker(rng_for(n))


OBJECTS = {
    "BLD_Harbor_01": harbor,
    "OBJ_HarborPlaque_01": plaque,
    "OBJ_NumberToken_01": number_token,
    "OBJ_HexFrame_01": hex_frame,
    "ENV_Reef_01": reef,
    "RES_Timber_01": _prop(props.res_timber),
    "RES_Clay_01": _prop(props.res_clay),
    "RES_Grain_01": _prop(props.res_grain),
    "RES_Wool_01": _prop(props.res_wool),
    "RES_Ore_01": _prop(props.res_ore),
    "ENV_PineTree_01": _prop(lambda r: props.pine(r, 0.36, "pine")),
    "ENV_PineTree_02": _prop(lambda r: props.pine(r, 0.28, "pine_light")),
    "ENV_BroadleafTree_01": _prop(lambda r: props.broadleaf(r, 0.30, "leaf")),
    "ENV_BroadleafTree_02": _prop(lambda r: props.broadleaf(r, 0.26, "leaf_warm")),
    "ENV_Rock_01": _prop(lambda r: props.rock(r, 0.07, "stone")),
    "ENV_Bush_01": _prop(lambda r: props.bush(r)),
    "ENV_Sheep_01": _prop(props.sheep),
    "ENV_SheepHead_01": _prop(props.sheep_head),
    "ENV_Gull_01": _prop(lambda r: props.bird(r, "cream", "snow")),
    "ENV_GullWing_01": lambda n: props.wing("cream", "slate"),
    "ENV_Eagle_01": _prop(lambda r: props.bird(r, "wood_dark", "cream")),
    "ENV_EagleWing_01": lambda n: props.wing("wood", "wood_dark"),
    "ENV_Songbird_01": _prop(lambda r: props.bird(r, "crimson", "slate_dark")),
    "ENV_SongbirdWing_01": lambda n: props.wing("crimson", "slate_dark"),
    "ENV_Cloud_01": _prop(props.cloud),
    "ENV_MillSails_01": _prop(props.mill_sails),
    "ENV_Cart_01": _prop(props.cart),
    "ENV_Tumbleweed_01": _prop(props.tumbleweed),
    "ENV_Fence_01": _prop(lambda r: props.fence(r, 0.33)),
    "ENV_HayBale_01": _prop(props.hay_bale),
    "ENV_Cactus_01": _prop(lambda r: props.cactus(r, 0.2)),
    "ENV_Barrel_01": lambda n: props.barrel(),
    "ENV_Crate_01": lambda n: props.crate(),
    "ENV_Boat_01": lambda n: props.boat(),
}
