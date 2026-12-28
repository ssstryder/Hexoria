"""Two seamless backgrounds. Noise is generated periodic, envelopes are circular."""
import numpy as np

from dsp import (Bus, SR, db, eq, eq_loop, fades, lufs, master, reverb, rng_for, room,
                 samples, smooth_noise_loop)

LOUDNESS = -26.0


def wide_noise(n, rng, bands, width=0.7):
    """Stereo noise loop, partly shared by both ears so it has a centre."""
    mid, sides = rng.normal(size=n), rng.normal(size=(n, 2))
    x = mid[:, None] * np.sqrt(1 - width) + sides * np.sqrt(width)
    x = eq_loop(x, *bands)
    return x / x.std()


def swell(n, centre, rise, fall, power=1.0):
    """One circular bump: slow rise to `centre` (s), exponential fall after it."""
    t = (np.arange(n) / SR - centre + n / SR / 2) % (n / SR) - n / SR / 2
    up = np.exp(-(np.minimum(t, 0) / rise) ** 2)
    down = np.exp(-np.maximum(t, 0) / fall) * (1 + np.maximum(t, 0) / fall)
    return (up * down) ** power


def cry(rng, pitch=1.0, length=0.55):
    """One call of a distant gull: a nasal tone that jumps up and slides down."""
    n = samples(length)
    u = np.arange(n) / n
    f = pitch * np.interp(u, [0, .12, .3, 1], [760, 1180, 1120, 690]) * (1 + 0.012 * np.sin(2 * np.pi * 27 * u * length))
    ph = 2 * np.pi * np.cumsum(f) / SR + rng.uniform(0, 6)
    y = np.sin(ph) + 0.7 * np.sin(2 * ph + 1) + 0.4 * np.sin(3 * ph + 2) + 0.15 * np.sin(4 * ph)
    y *= np.sin(np.pi * u ** 0.6) ** 1.3 * (1 + 0.15 * eq(rng.normal(size=n), ("lp", 90)) * 8)
    return fades(eq(y, ("bp", 1700, 0.8), ("lp", 3000)), 0.02, 0.05)


def sea():
    """Nine uneven waves on sand: each one gathers (low), breaks (middle) and
    runs back through the sand (thin, fizzy, a little later)."""
    rng = rng_for("AMB_Sea")
    seconds = 46.0
    n = samples(seconds)
    low = wide_noise(n, rng, [("lp", 210), ("hp", 45), ("lp", 420)], 0.4)
    mid = wide_noise(n, rng, [("bp", 480, 0.5), ("lp", 1500)], 0.6)
    top = wide_noise(n, rng, [("bp", 1700, 0.45), ("lp", 4200)], 0.75)
    foam = wide_noise(n, rng, [("bp", 4300, 0.6), ("lp", 7500)], 0.9)
    # Bursting bubbles: sparse clicks through a high band pass.
    fizz = np.where(rng.random((n, 2)) < 260 / SR, rng.normal(size=(n, 2)), 0)
    fizz = eq_loop(fizz, ("bp", 3400, 0.8), ("lp", 7000))
    fizz /= fizz.std()

    e_low, e_mid, e_top, e_foam = (np.full((n, 2), v) for v in (0.13, 0.07, 0.035, 0.02))
    gaps = rng.uniform(3.9, 6.6, 9)
    at = np.cumsum(gaps * seconds / gaps.sum())
    for t in at:
        size = rng.uniform(0.5, 1.0)
        lean = np.array([1, 1]) + rng.uniform(-0.3, 0.3) * np.array([1, -1])
        rise, fall = rng.uniform(0.9, 1.5), rng.uniform(0.6, 1.0)
        e_low += np.outer(swell(n, t - 0.5, rise * 1.2, fall), lean) * size * 0.55
        e_mid += np.outer(swell(n, t, rise * 0.75, fall), lean) * size * 0.60
        e_top += np.outer(swell(n, t + 0.35, rise * 0.55, fall * 1.1), lean) * size * 0.42
        e_foam += np.outer(swell(n, t + 1.2, rise * 0.7, fall * 1.25), lean[::-1]) * size * 0.24
    wash = 1 + 0.10 * np.clip(smooth_noise_loop(n, rng, 1.5), -2.5, 2.5)[:, None]
    x = (low * e_low * 0.6 + mid * e_mid * 0.75 + top * e_top * 0.7) * wash
    x += foam * e_foam * 0.55 + fizz * np.maximum(e_foam - 0.02, 0) * 0.24

    # A gull, once per loop, far out at sea.
    birds = Bus(n, True)
    for dt, p, d, g in [(0, 1.0, .62, 1), (.78, 1.04, .5, .8), (1.42, .97, .42, .55)]:
        birds.add(cry(rng, p, d), 27.5 + dt, g, 0.55)
    far = reverb(birds.x, room(rng_for("shore"), 2.4, 0.05, 3000, 1500), True)
    x += (birds.x * 0.25 + far * 0.8) * 0.18
    return master(eq_loop(x, ("hp", 38)), LOUDNESS, lufs, -3)


# ---------------------------------------------------------------- songbirds
def chirp(points, rng, harmonic=0.12, flutter=0.0, rate=40.0):
    """A whistle that follows (second, hertz, level) points."""
    ts, fs, vs = (np.array(c, float) for c in zip(*points))
    t = np.arange(samples(ts[-1])) / SR
    f = np.exp(np.interp(t, ts, np.log(fs))) * (1 + flutter * np.sin(2 * np.pi * rate * t))
    k = np.hanning(samples(0.006))
    level = np.convolve(np.interp(t, ts, vs), k / k.sum(), "same")
    ph = 2 * np.pi * np.cumsum(f) / SR + rng.uniform(0, 6)
    y = (np.sin(ph) + harmonic * np.sin(2 * ph)) * level
    y *= 1 + 0.10 * np.interp(t, np.linspace(0, ts[-1], 12), rng.normal(size=12))
    return fades(y, 0.004, 0.006)


def join(parts):
    """Lay [(start, sound)] on one strip."""
    out = np.zeros(max(samples(t) + len(s) for t, s in parts))
    for t, s in parts:
        out[samples(t):samples(t) + len(s)] += s
    return out


def tit(rng):
    """Two-tone 'tea-cher' call, repeated a few times."""
    hi, parts, t = rng.uniform(4300, 4900), [], 0.0
    for _ in range(rng.integers(2, 5)):
        parts += [(t, chirp([(0, hi, 0), (.015, hi, 1), (.09, hi * .98, .8), (.11, hi * .97, 0)], rng)),
                  (t + .14, chirp([(0, hi * .77, 0), (.02, hi * .78, .8), (.13, hi * .76, .7), (.16, hi * .75, 0)], rng))]
        t += rng.uniform(0.34, 0.38)
    return join(parts)


def warbler(rng):
    """A quick falling ripple with a flourish at the end."""
    parts, t, f = [], 0.0, rng.uniform(5200, 6000)
    for i in range(rng.integers(8, 13)):
        d = rng.uniform(.05, .075)
        parts.append((t, chirp([(0, f * 1.16, 0), (d * .25, f * 1.08, 1), (d, f * .82, 0)], rng) * (.5 + .05 * i)))
        t, f = t + d + rng.uniform(.03, .05), f * rng.uniform(.945, .975)
    parts.append((t + .02, chirp([(0, f, 0), (.03, f * 1.3, 1), (.09, f * .9, .9), (.17, f * 1.25, 0)], rng)))
    return join(parts)


def blackbird(rng):
    """Low, fluty and unhurried, with a small scratchy twitter to finish."""
    parts, t = [], 0.0
    for _ in range(rng.integers(3, 6)):
        f, g, d = rng.uniform(1750, 2700), rng.uniform(.8, 1.25), rng.uniform(.12, .26)
        parts.append((t, chirp([(0, f, 0), (.03, f, 1), (d * .6, f * g, .9), (d, f * g * .97, 0)], rng, .06, .006, 22)))
        t += d + rng.uniform(.03, .11)
    for _ in range(4):
        f = rng.uniform(3800, 5600)
        parts.append((t, chirp([(0, f, 0), (.012, f * 1.2, .3), (.04, f * .8, 0)], rng)))
        t += .055
    return join(parts)


def finch(rng):
    """A short even trill."""
    f, gap = rng.uniform(3500, 4300), rng.uniform(.062, .08)
    count = rng.integers(7, 12)
    return join([(i * gap, chirp([(0, f * .86, 0), (.014, f * 1.1, 1), (.045, f * .92, 0)], rng) *
                  np.sin(np.pi * (i + 1) / (count + 1)) ** .5) for i in range(count)])


def land():
    """Light wind in the leaves and a handful of birds that rarely overlap."""
    rng = rng_for("AMB_Land")
    seconds = 48.0
    n = samples(seconds)
    gust = np.clip(0.62 + 0.17 * smooth_noise_loop(n, rng, 0.16) + 0.06 * smooth_noise_loop(n, rng, 0.6), 0.25, 1.1)
    # The leaves answer the wind a moment later, on each side at its own time.
    late = np.stack([np.roll(gust, samples(0.35)), np.roll(gust, samples(0.8))], axis=1)
    air = wide_noise(n, rng, [("bp", 260, 0.45), ("hp", 70), ("lp", 900)], 0.5)
    breeze = wide_noise(n, rng, [("bp", 850, 0.6), ("lp", 2200)], 0.7)
    leaves = wide_noise(n, rng, [("bp", 3300, 0.55), ("lp", 7500), ("hp", 1200)], 0.9)
    flutter = np.stack([np.clip(1 + 0.42 * smooth_noise_loop(n, rng, 9), 0.1, 2.6) for _ in range(2)], axis=1)
    x = air * gust[:, None] * 0.30 + breeze * late ** 1.4 * 0.20 + leaves * late ** 1.8 * flutter * 0.27

    birds = Bus(n, True)
    songs = [(2.6, blackbird, .9, -.55), (8.1, tit, .55, .6), (13.2, warbler, .45, .15), (17.4, blackbird, .5, .75),
             (22.9, finch, .5, -.75), (27.0, tit, .42, -.2), (31.8, blackbird, .85, -.5), (36.3, warbler, .35, .7),
             (40.4, finch, .42, .35), (44.6, tit, .45, .55)]
    for t, bird, level, pan in songs:
        birds.add(bird(rng), t + rng.uniform(-.4, .4), level, pan)
    trees = reverb(birds.x, room(rng_for("trees"), 1.3, 0.03, 4500, 2500), True)
    x += (birds.x * 0.5 + trees * 0.5) * 0.62
    return master(eq_loop(x, ("hp", 45)), LOUDNESS, lufs, -3)


AMBIENCE = {"AMB_Sea": sea, "AMB_Land": land}
