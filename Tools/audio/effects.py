"""Short, dry, tactile effects. Materials first, then one recipe per effect.

Tuned effects use only D major pentatonic (D E F# A B), so they agree with the music
and with each other however they overlap. The loudness beside each recipe is the
loudest 100 ms (K-weighted), chosen by role: a dice hit speaks louder than a click.
"""
import numpy as np

import instruments as ins
from dsp import SR, curve, db, eq, fades, fft, master, punch, rng_for, samples
from score import pitch

RECIPES = {}   # file name -> (function, variant, loudness)


def effect(level, variants=0):
    """Register a recipe under its function name: SFX_Name or SFX_Name_1.._n."""
    def register(make):
        for v in range(1, variants + 1) if variants else [0]:
            RECIPES[f"SFX_{make.__name__}" + (f"_{v}" if v else "")] = (make, v, level)
        return make
    return register


# ---------------------------------------------------------------- materials
def layer(*parts):
    """Mix (start, sound, gain) tuples on one strip."""
    out = np.zeros(max(samples(t) + len(s) for t, s, _ in parts))
    for t, s, g in parts:
        out[samples(t):samples(t) + len(s)] += s * g
    return out


def unit(x):
    return x / max(np.abs(x).max(), 1e-9)


def body(ratios, f0, t60, rng, contact, tilt, fade, spread=0.03):
    """A small struck object. High partials are weaker (tilt) and die sooner (fade)."""
    r = np.array(ratios)
    amps = r ** -tilt * rng.uniform(0.7, 1.3, len(r))
    return unit(fades(ins.modal(f0 * r, amps, t60 * r ** -fade, t60 * 1.3, rng, contact, spread), 0.0003, 0.01))


def wood(f0, rng, t60=0.11, contact=0.0009, tilt=0.7):
    knock = body([1, 1.58, 2.24, 2.76, 3.62, 4.9, 6.1], f0, t60, rng, contact, tilt, 0.75)
    tick = noise(0.012, rng, ("bp", min(f0 * 5, 6000), 0.7)) * np.exp(-np.arange(samples(0.012)) / SR / 0.002)
    return layer((0, knock, 1), (0, fades(tick, 0.0003, 0.004), 0.16))


def stone(f0, rng, t60=0.08, contact=0.0005):
    knock = body([1, 1.34, 1.79, 2.31, 2.9, 3.7, 4.6, 5.9], f0, t60, rng, contact, 0.5, 0.4, 0.05)
    grit = noise(0.05, rng, ("bp", 2600, 0.6)) * np.exp(-np.arange(samples(0.05)) / SR / 0.009)
    return layer((0, knock, 1), (0, fades(grit, 0.0003, 0.01), 0.3))


def coin(f0, rng, t60=0.28):
    ring = body([1, 1.73, 2.33, 2.41, 3.05], f0, t60, rng, 0.00012, 0.5, 0.5, 0.012)
    return layer((0, ring, 1), (0.0004, body([1, 1.51], f0 * 0.47, 0.05, rng, 0.0004, 0.4, 0.4), 0.35))


def thud(f0, rng, t60=0.16, weight=0.5):
    """Weight landing on a table: a low push that drops slightly in pitch."""
    t = np.arange(samples(t60 * 1.2)) / SR
    ph = 2 * np.pi * (f0 * t + f0 * 0.35 * 0.02 * (1 - np.exp(-t / 0.02)))
    low = np.sin(ph) * np.exp(-6.9 * t / t60)
    dust = noise(t60 * 1.2, rng, ("lp", 420), ("hp", 70))[:len(t)] * np.exp(-6.9 * t / (t60 * 0.6))
    return unit(fades(low + dust * weight, 0.0012, 0.02))


def noise(dur, rng, *bands):
    return unit(eq(rng.normal(size=samples(dur) + 400), *bands)[400:])


def sweep(dur, centre, level, rng, width=0.45):
    """Moving noise: a bank of band passes whose loudness follows a centre (Hz) curve."""
    n = samples(dur)
    fc = curve(n, [(t, np.log2(f)) for t, f in centre])
    y = np.zeros(n)
    for f in 2 ** np.arange(6.5, 13.2, 0.5):
        band = eq(rng.normal(size=n + 400), ("bp", f, 2.2))[400:]
        y += band / band.std() * np.exp(-0.5 * ((np.log2(f) - fc) / width) ** 2)
    return unit(y * curve(n, level))


def grains(dur, rate, bands, level, rng, length=0.004):
    """Many tiny contacts: straw, sand, paper fibres, sparks. `rate` per second."""
    n = samples(dur)
    env = curve(n, level)
    hits = np.where(rng.random(n) < rate * env / SR, rng.normal(size=n) * (0.4 + 0.6 * rng.random(n)), 0)
    k = samples(length)
    grain = rng.normal(size=k) * np.exp(-np.arange(k) / k * 5)
    y = eq(np.convolve(hits, grain)[:n], *bands)
    return unit(y * np.sqrt(env)) if np.abs(y).max() > 0 else y


def pluck(note, rng, vel=0.6, dur=0.3):
    """The soft string under every resource."""
    return unit(ins.string(pitch(note), dur, vel * 0.7, rng, 1.5, 0.35, 0.3, 0.12))


def convolve(x, ir):
    """Echo x with an impulse response of unit energy; keeps the whole tail."""
    n = len(x) + len(ir)
    size = fft.next_fast_len(n, real=True)
    return fft.irfft(fft.rfft(x, size) * fft.rfft(ir / np.sqrt((ir ** 2).sum()), size), size)[:n]


def finish(x, level, rng, wet=0.10):
    """A touch of the table's room, trimmed silence, fades and level."""
    t = np.arange(samples(0.22)) / SR
    ir = eq(rng.normal(size=len(t)), ("lp", 3800), ("hp", 250)) * np.exp(-6.9 * t / 0.2) * np.minimum(t / 0.004, 1)
    y = np.concatenate([x, np.zeros(len(ir))]) + convolve(x, ir) * wet
    y = eq(y, ("hp", 45))
    loud = np.abs(y) > np.abs(y).max() * db(-52)
    y = y[max(np.argmax(np.abs(y) > np.abs(y).max() * db(-46)) - 20, 0):len(y) - np.argmax(loud[::-1])]
    y = fades(y, 0.0006, min(0.03, len(y) / SR * 0.25))
    y = master(y, level, punch)
    window = np.hanning(len(y))      # no offset left by a cut low tail or the limiter
    return y - window * y.sum() / window.sum()


# ---------------------------------------------------------------- interface
@effect(-25)
def Click(v, rng):
    return layer((0, wood(920, rng, 0.05, 0.0007), 1), (0, thud(210, rng, 0.05, 0.2), 0.35))


@effect(-24)
def Open(v, rng):
    """A small wooden lid opens: rub, then two rising taps."""
    rub = sweep(0.16, [(0, 700), (0.16, 1900)], [(0, .35), (.08, 1), (.16, 0)], rng)
    return layer((0, rub, .22), (0.0, wood(430, rng, 0.08), .6), (0.095, wood(645, rng, 0.10), .8))


@effect(-24.5)
def Close(v, rng):
    rub = sweep(0.12, [(0, 1700), (0.12, 600)], [(0, .4), (.05, 1), (.12, 0)], rng)
    return layer((0, rub, .22), (0.0, wood(610, rng, 0.07), .4), (0.085, wood(385, rng, 0.10), .9), (0.085, thud(140, rng, 0.08), .5))


@effect(-26)
def Select(v, rng):
    return layer((0, wood(1180, rng, 0.045, 0.0011, 1.0), .8), (0.0, pluck("A5", rng, .4, .12), .35))


@effect(-23)
def Refused(v, rng):
    knock = lambda f: layer((0, wood(f, rng, 0.10, 0.0028, 1.3), 1), (0, thud(105, rng, 0.11, .3), .7))
    return layer((0, knock(236), 1), (0.125, knock(210), .85))


@effect(-20)
def Turn(v, rng):
    return layer((0, ins.bell(pitch("A5"), .7, rng, 1.1, .9), 1), (0.13, ins.bell(pitch("D6"), .6, rng, 1.2, .9), .75))


@effect(-27)
def Clock(v, rng):
    return layer((0, wood(1450, rng, 0.035, 0.0008, .9), 1), (0.0, wood(520, rng, 0.06, 0.0012), .45))


# ---------------------------------------------------------------- dice and board
@effect(-23)
def DiceThrow(v, rng):
    """Two dice in cupped hands: eight or so uneven rattles, muffled by the palms."""
    parts, t = [], 0.0
    while t < 0.27:
        parts.append((t, wood(rng.uniform(1250, 2100), rng, 0.035, 0.0006), rng.uniform(.4, 1) * (1 - t)))
        t += rng.uniform(.018, .045)
    x = layer(*parts, (0, noise(0.3, rng, ("bp", 700, .6)) * curve(samples(.3), [(0, .5), (.1, 1), (.3, 0)]), .10))
    return eq(x, ("lp", 3600), ("peak", 900, 1, 4))


@effect(-19, 4)
def DiceHit(v, rng):
    """A die on felt: the click of the die, the give of the cloth, the wood below."""
    f = [1720, 1490, 1930, 1610][v - 1]
    parts = [(0, wood(f, rng, 0.035, 0.0007 + .0002 * (v % 2)), .8), (0, thud([165, 140, 185, 152][v - 1], rng, 0.075, .8), .9),
             (0, wood([400, 350, 455, 378][v - 1], rng, 0.05, 0.0018), .6)]
    if v in (2, 4):   # these two land on an edge and tip over
        parts.append(([.032, .021][v // 2 - 1], wood(f * 1.13, rng, 0.03), .4))
    x = layer(*parts)
    return fades(x[:samples(0.095)], 0.0003, 0.03)


@effect(-18, 4)
def TileLand(v, rng):
    f = [255, 228, 282, 241][v - 1]
    slap = [.007, .012, .009, .016][v - 1]    # the far edge touches a moment later
    return layer((0, wood(f, rng, 0.15, 0.0015), .8), (0, thud([92, 84, 101, 88][v - 1], rng, 0.17, .5), 1),
                 (slap, wood(f * 1.9, rng, 0.07, 0.0009), .4),
                 (.0, grains(.05, 1500, [("bp", 2400, .8)], [(0, 1), (.05, 0)], rng), .07))


@effect(-21, 2)
def Harbor(v, rng):
    f = [560, 640][v - 1]
    return layer((0, wood(f, rng, 0.09, 0.0013, 1.1), 1), (0, wood(f * .5, rng, 0.10, 0.0022, 1.2), .55), (.028 + .012 * v, wood(f * 1.5, rng, 0.05), .22))


@effect(-23)
def Beach(v, rng):
    """Sand slides away as water rises through it."""
    sand = grains(0.8, 5200, [("bp", 3600, .7), ("lp", 7000)], [(0, .3), (.18, 1), (.5, .35), (.8, 0)], rng, .003)
    water = sweep(0.85, [(0, 380), (.45, 1300), (.85, 700)], [(0, .25), (.4, 1), (.85, 0)], rng, .7)
    drops = [(t, fades(np.sin(2 * np.pi * (f * u + f * 3 * u ** 2)) * np.exp(-u / .014), .001, .01), g)
             for t, f, g in zip(rng.uniform(.12, .55, 7), rng.uniform(420, 950, 7), rng.uniform(.10, .24, 7))
             for u in [np.arange(samples(.07)) / SR]]
    return layer((0, sand, .40), (0, water, .85), *drops)


@effect(-19, 2)
def Road(v, rng):
    """Planks laid side by side."""
    f = [(420, 505, 395), (465, 380, 540)][v - 1]
    gap = [(0, .085, .19), (0, .11, .175)][v - 1]
    planks = [(t, wood(a, rng, 0.11, 0.0011), g) for t, a, g in zip(gap, f, (.7, .8, 1))]
    return layer(*planks, (gap[-1], thud(120, rng, 0.12, .4), .6))


@effect(-18)
def Settlement(v, rng):
    tap = lambda f: layer((0, wood(f, rng, 0.07, 0.0006), 1), (0, stone(2300, rng, 0.03), .18))
    return layer((0, tap(690), .62), (.135, tap(735), .7), (.33, wood(290, rng, 0.15, 0.0016), .8), (.33, thud(96, rng, 0.2, .5), 1),
                 (.342, wood(560, rng, 0.08), .3))


@effect(-17)
def City(v, rng):
    set_down = layer((0, stone(410, rng, 0.13, .0011), .8), (0, thud(72, rng, 0.28, .6), 1.1), (.017, stone(660, rng, 0.08), .35),
                     (.02, grains(.22, 900, [("bp", 2000, .8)], [(0, 1), (.22, 0)], rng), .13))
    return layer((0, set_down, 1), (.15, ins.bell(pitch("D5"), .8, rng, 1.5, 1.0), .52), (.27, ins.bell(pitch("A5"), .6, rng, 1.2, 1.0), .26))


# ---------------------------------------------------------------- resources: material + pluck
@effect(-21)
def Timber(v, rng):
    """Two logs knock and roll against each other."""
    return layer((0, wood(310, rng, 0.14, 0.0013), .8), (.065, wood(372, rng, 0.12, 0.0011), .55), (.115, wood(335, rng, 0.08), .25),
                 (.03, pluck("D5", rng), .30))


@effect(-21)
def Clay(v, rng):
    """A wet slap and the dull ring of a pot."""
    slap = eq(noise(.09, rng, ("bp", 520, .7)), ("lp", 1100)) * np.exp(-np.arange(samples(.09)) / SR / .018)
    pot = body([1, 1.52, 2.05, 2.7], 760, 0.10, rng, 0.0012, .8, .4)
    return layer((0, fades(unit(slap), .001, .02), .8), (0, thud(150, rng, 0.09, .6), .6), (.045, pot, .32), (.03, pluck("A4", rng), .32))


@effect(-21)
def Grain(v, rng):
    """Two swishes of ripe ears."""
    ears = grains(.34, 5200, [("bp", 4600, .7), ("hp", 1800)], [(0, .5), (.05, 1), (.13, .12), (.2, .8), (.34, 0)], rng, .005)
    return layer((0, ears, .62), (.03, pluck("E5", rng), .32))


@effect(-21)
def Wool(v, rng):
    """Hardly a sound at all: a soft press into fleece."""
    puff = noise(.24, rng, ("bp", 380, .6), ("lp", 900)) * curve(samples(.24), [(0, .15), (.045, 1), (.24, 0)])
    return layer((0, unit(puff), .8), (0, thud(118, rng, 0.12, .3), .35), (.03, pluck("F#5", rng, .35), .30))


@effect(-21)
def Ore(v, rng):
    """A pick on rock, with a few chips falling."""
    clink = body([1, 1.47, 2.09, 2.56, 3.4], 2350, 0.20, rng, 0.00025, .6, .6, .02)
    chips = [(t, stone(f, rng, .035, .0004), g) for t, f, g in ((.085, 1900, .26), (.13, 2300, .18), (.19, 2050, .11))]
    return layer((0, clink, .42), (0, stone(880, rng, 0.07), .7), *chips, (.03, pluck("B5", rng), .28))


# ---------------------------------------------------------------- cards and people
def paper(rng, dur=.2, up=True):
    f = (1500, 4200) if up else (3800, 1300)
    slide = sweep(dur, [(0, f[0]), (dur, f[1])], [(0, .3), (dur * .45, 1), (dur, 0)], rng, .6)
    fibres = grains(dur, 3800, [("bp", 3800, .7)], [(0, .4), (dur * .5, 1), (dur, 0)], rng, .002)
    return unit(slide * .7 + fibres * .5)


def flick(rng, f=1900):
    """A stiff card snapping flat."""
    snap = noise(.03, rng, ("bp", f, .7), ("lp", 6500)) * np.exp(-np.arange(samples(.03)) / SR / .005)
    return layer((0, unit(fades(snap, .0004, .01)), 1), (0, thud(230, rng, .05, .5), .5))


@effect(-22)
def CardBuy(v, rng):
    return layer((0, paper(rng, .19), .7), (.175, flick(rng), .9))


@effect(-21)
def CardPlay(v, rng):
    shimmer = [(.12 + .055 * i, ins.bell(pitch(n), .5, rng, .9, .8), .80 - .06 * i)
               for i, n in enumerate(("D6", "F#6", "A6", "B6", "D7"))]
    return layer((0, paper(rng, .13), .55), (.115, flick(rng, 1700), .5), *shimmer)


@effect(-18)
def RaiderMove(v, rng):
    rush = sweep(.56, [(0, 130), (.4, 520), (.56, 210)], [(0, .12), (.4, 1), (.56, 0)], rng, .55)
    cloak = grains(.5, 900, [("bp", 900, .7)], [(0, .2), (.36, 1), (.5, 0)], rng, .01)
    return layer((0, rush, .62), (0, cloak, .10), (.5, thud(62, rng, 0.26, .8), 1), (.5, wood(172, rng, 0.14, .0025, 1.2), .5))


@effect(-21)
def Steal(v, rng):
    """A quick snatch, and one coin that gives the thief away."""
    grab = sweep(.15, [(0, 900), (.15, 3300)], [(0, .3), (.1, 1), (.15, 0)], rng, .5)
    return layer((0, grab, .6), (.125, coin(4100, rng, .16), .42), (.13, pluck("B4", rng, .5, .2), .36), (.20, pluck("F#4", rng, .5, .25), .36))


@effect(-23)
def Discard(v, rng):
    return layer((0, paper(rng, .17, False), .6), (.13, flick(rng, 1300), .6), (.19, flick(rng, 1100), .4))


@effect(-20)
def Offer(v, rng):
    """'Hello?': a rising fourth, A to D, wood and string together."""
    call = lambda n, d: layer((0, pluck(n, rng, .7, d), 1), (0, body([1, 3.95, 9.2], 440 * 2 ** ((pitch(n) - 69) / 12), .22, rng, .0012, 1.2, .9, .001), .5))
    return layer((0, call("A4", .2), .85), (.15, call("D5", .45), 1))


@effect(-20)
def Trade(v, rng):
    coins = [(t, coin(f, rng, d), g) for t, f, d, g in ((0, 3350, .16, .60), (.055, 3900, .2, .52), (.10, 3600, .26, .42))]
    return layer(*coins, (.10, pluck("D5", rng, .65, .6), .75), (.115, pluck("F#5", rng, .6, .6), .6), (.10, pluck("D4", rng, .6, .6), .5))


@effect(-22.5)
def Declined(v, rng):
    """The offer's interval turned down, muted: no hard feelings."""
    return layer((0, pluck("B4", rng, .4, .12), .8), (0, wood(300, rng, .08, .002, 1.2), .35), (.15, pluck("F#4", rng, .35, .22), .9),
                 (.15, wood(250, rng, .08, .002, 1.2), .35))


@effect(-18)
def Title(v, rng):
    """The music's own motif: D, F#, then a longer A."""
    note = lambda n, d: layer((0, pluck(n, rng, .9, d), .8), (0, pluck(n[:-1] + str(int(n[-1]) - 1), rng, .8, d), .5), (0, ins.bell(pitch(n), .7, rng, d * 1.8, .8), .45))
    return layer((0, note("D5", .25), .85), (.17, note("F#5", .2), .8), (.30, note("A5", .8), 1), (.30, pluck("D4", rng, .8, .9), .5),
                 (.30, ins.frame_drum(.5, rng), .35))


@effect(-21, 3)
def Firework(v, rng):
    """Far away over the water: a round pop, then sparks raining down."""
    f, long = [(125, .75), (104, .95), (148, .6)][v - 1]
    pop = noise(.16, rng, ("lp", [900, 700, 1150][v - 1]), ("hp", 80)) * np.exp(-np.arange(samples(.16)) / SR / .03)
    sparks = grains(long, [95, 70, 130][v - 1], [("bp", [4300, 3700, 5000][v - 1], .8)], [(0, .0), (.10, 1), (long * .5, .5), (long, 0)], rng, .006)
    fizz = noise(long, rng, ("bp", 5200, .8)) * curve(samples(long), [(0, 0), (.12, 1), (long, 0)])
    x = layer((0, fades(unit(pop), .001, .03), .8), (0, thud(f, rng, .2, .5), .8), (.05, sparks, .75), (.05, fizz, .07))
    t = np.arange(samples(.7)) / SR   # the bay answers
    ir = eq(rng.normal(size=len(t)), ("lp", 1600), ("hp", 150)) * np.exp(-6.9 * t / .6) * np.minimum(t / .05, 1)
    return layer((0, eq(x, ("lp", 7000)), 1), (0, convolve(x, ir), .22))


def render(name):
    make, variant, level = RECIPES[name]
    rng = rng_for(name)
    return finish(make(variant, rng), level, rng)
