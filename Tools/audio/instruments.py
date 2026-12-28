"""The instruments. Each function returns one mono note (or phrase) near unit level."""
import numpy as np
from scipy import signal

from dsp import SR, curve, eq, fades, mtof, samples, timeline


# ---------------------------------------------------------------- plucked strings
def string(midi, dur, vel, rng, t60=3.0, bright=0.6, pick=0.18, damp=0.16):
    """Karplus-Strong string written as one recursive filter.

    The loop holds a delay line, a three-tap low pass (the string losing its highs)
    and an all-pass that supplies the fractional delay, so it is in tune.
    `bright` is the decay time at 3 kHz; after `dur` a finger damps the string. High
    strings are made a little quieter, or the ear would find them far too loud.
    """
    f = float(mtof(midi))
    period = SR / f
    whole = int(period - 1.35)
    frac = period - 1 - whole
    a = (1 - frac) / (1 + frac)
    w = 2 * np.pi * min(max(3000.0, 4.5 * f), 9000.0) / SR
    lost = 1 - 10 ** (-3 / (f * bright))
    b = float(np.clip(lost / (2 * (1 - np.cos(w))), 0.004, 0.25))
    w0 = 2 * np.pi * f / SR
    g = min(10 ** (-3 / (f * t60)) / (1 - 2 * b * (1 - np.cos(w0))), 0.99995)

    n = samples(dur + damp * 6)
    x = np.zeros(n)
    width = max(int(SR * (0.00125 - 0.0009 * vel) * (1.0 if midi < 74 else 0.6)), 5)
    x[:width] = np.hanning(width + 2)[1:-1] * 30 / width
    grain = min(int(period), n)
    x[:grain] += rng.normal(size=grain) * 0.10 * np.hanning(grain + 2)[1:-1]
    comb = max(int(period * (pick + rng.uniform(-0.02, 0.02))), 2)
    x[comb:] -= x[:-comb].copy()

    loop = np.convolve([b, 1 - 2 * b, b], [a, 1.0])
    den = np.zeros(whole + 4)
    den[0], den[1] = 1.0, a
    den[whole:whole + 4] -= g * loop
    y = signal.lfilter([1.0, a], den, x)
    t = np.arange(n) / SR
    y *= np.where(t < dur, 1.0, np.exp(-(t - dur) / damp))
    return fades(y * 10 ** (-0.011 * (midi - 60)) / 6.0, 0.0003, 0.02)


def lute(midi, dur, vel, rng):
    """A double course: two gut strings a few cents and milliseconds apart."""
    one = string(midi + rng.normal(0, 0.015), dur, vel, rng, 2.6, 0.45, 0.14)
    two = string(midi + 0.03 + rng.normal(0, 0.015), dur, vel * 0.9, rng, 2.2, 0.38, 0.17)
    lag = samples(rng.uniform(0.003, 0.009))
    y = np.zeros(max(len(one), len(two) + lag))
    y[:len(one)] += one
    y[lag:lag + len(two)] += two * 0.5
    return y * vel


def harp(midi, dur, vel, rng):
    """Softer and longer than the lute, plucked near the middle of the string."""
    return string(midi + rng.normal(0, 0.01), dur, vel * 0.55, rng, 4.2, 0.55, 0.38, 0.28) * vel


# ---------------------------------------------------------------- flute
def flute(notes, rng):
    """A whole breath: `notes` is [(start, duration, midi, velocity)], seconds from
    the phrase start. Pitch glides between notes and the tone brightens with breath."""
    end = notes[-1][0] + notes[-1][1]
    n = samples(end + 0.35)
    t = np.arange(n) / SR
    pitch, amp, vib = np.full(n, float(notes[0][2])), np.zeros(n), np.zeros(n)
    chiff = np.zeros(n)
    for i, (at, dur, midi, vel) in enumerate(notes):
        last = i + 1 == len(notes)
        s = samples(at)
        pitch[s:] = midi
        u = t[s:] - at
        attack = 0.075 if i == 0 else 0.05
        bloom = 0.82 + 0.18 * np.sin(np.pi * np.clip(u / max(dur, 0.3), 0, 1))
        shape = vel * bloom * (1 - (1.0 if i == 0 else 0.38) * np.exp(-u / attack * 2.2))
        amp[s:] = shape * (1 if not last else np.where(u < dur - 0.06, 1, np.exp(-(u - dur + 0.06) / 0.07)))
        vib[s:] = np.clip((u - 0.3) / 0.5, 0, 1) * min(dur / 1.2, 1)
        chiff[s:] += vel * np.exp(-u / 0.03) * np.minimum(u / 0.006, 1)
    glide = np.hanning(samples(0.045))
    glide /= glide.sum()
    pad = len(glide)
    pitch = np.convolve(np.pad(pitch, pad, mode="edge"), glide, "same")[pad:-pad]
    amp = np.convolve(np.pad(amp, pad), np.hanning(samples(0.012)) / (np.hanning(samples(0.012)).sum()), "same")[pad:-pad]
    rate = 4.7 + 0.35 * np.sin(2 * np.pi * 0.23 * t + rng.uniform(0, 6))
    wobble = np.sin(2 * np.pi * np.cumsum(rate) / SR)
    drift = np.interp(t, np.arange(0, end + 1.2, 0.25), rng.normal(0, 0.025, len(np.arange(0, end + 1.2, 0.25))))
    scoop = -0.28 * np.exp(-t / 0.035)
    f = mtof(pitch + 0.13 * vib * wobble + drift + scoop)
    phase = 2 * np.pi * np.cumsum(f) / SR
    loud = amp * (1 + 0.09 * vib * wobble)
    y = np.sin(phase) + 0.26 * loud * np.sin(2 * phase + 0.4) + 0.17 * loud * np.sin(3 * phase + 1.1)
    y += 0.05 * loud ** 2 * np.sin(4 * phase + 2.0) + 0.025 * loud ** 2 * np.sin(5 * phase)
    air = eq(rng.normal(size=n), ("bp", 2100, 0.6), ("lp", 5200))
    y = y * loud + air * (0.045 * loud + 0.10 * chiff)
    return fades(y * 0.5, 0.002, 0.05)


# ---------------------------------------------------------------- strings
def bowed(midi, dur, vel, rng, attack=0.45, release=0.7, warm=950.0):
    """A small section of low strings. Returns five players to place in the room."""
    f0 = float(mtof(midi))
    size = 4096
    k = np.arange(1, max(int(4200 / f0), 2) + 1)
    level = k ** -1.15 * np.exp(-k * f0 / warm)
    ph = np.arange(size + 1) / size * 2 * np.pi
    table = (level[:, None] * np.sin(k[:, None] * ph)).sum(axis=0)
    table /= np.sqrt((table ** 2).mean()) * 3
    n = samples(dur + release)
    t = np.arange(n) / SR
    env = curve(n, [(0, 0), (attack, 0.9), (max(dur * 0.6, attack + 0.05), 1.0),
                    (max(dur, attack + 0.1), 0.85), (max(dur, attack + 0.1) + release, 0)])
    players = []
    for i in range(5):
        cents = np.array([-7, 5, -2, 8, 1])[i] + rng.normal(0, 1.2)
        vib = 0.045 * np.sin(2 * np.pi * rng.uniform(4.3, 5.3) * t + rng.uniform(0, 6)) * np.clip(t / 1.2, 0, 1)
        slow = 0.03 * np.sin(2 * np.pi * rng.uniform(0.15, 0.5) * t + rng.uniform(0, 6))
        turns = np.cumsum(f0 * 2 ** ((cents / 100 + vib + slow) / 12)) / SR + rng.uniform()
        tone = np.interp((turns % 1.0) * size, np.arange(size + 1), table)
        players.append(tone * env * vel * 0.4)
    return players


# ---------------------------------------------------------------- struck things
def modal(freqs, amps, t60s, dur, rng, contact=0.0006, spread=0.0):
    """Struck body: decaying partials convolved with the short push of the contact.
    A longer contact is a softer mallet and removes the highs, as in reality."""
    t = timeline(dur)
    y = np.zeros(len(t))
    for f, a, d in zip(freqs, amps, t60s):
        f = f * (1 + rng.normal(0, spread))
        if f < SR * 0.45:
            y += a * np.exp(-6.908 * t / d) * np.sin(2 * np.pi * f * t)
    w = max(samples(contact), 2)
    push = np.hanning(w + 2)[1:-1]
    return signal.fftconvolve(y, push / push.sum())[:len(t)]


def frame_drum(vel, rng, kind="dum"):
    """Skin on a wooden hoop: 'dum' in the middle, 'tek' near the rim."""
    t = timeline(0.9 if kind == "dum" else 0.35)
    f0 = 78 if kind == "dum" else 176
    ratios = np.array([1, 1.594, 2.136, 2.296, 2.653, 2.918, 3.156, 3.5])
    if kind == "dum":
        amps, decay = [1, .42, .22, .12, .1, .06, .04, .03], 0.55
    else:
        amps, decay = [.25, .5, .6, .5, .45, .4, .3, .3], 0.16
    y = np.zeros(len(t))
    for r, a in zip(ratios, amps):
        bend = 0.05 * 0.03 * (1 - np.exp(-t / 0.03))
        y += a * np.exp(-6.9 * t / (decay / r ** 0.7)) * np.sin(
            2 * np.pi * f0 * r * (t + bend) * (1 + rng.normal(0, 0.002)))
    skin = eq(rng.normal(size=len(t)), ("bp", 420 if kind == "dum" else 1900, 0.7))
    y += skin * np.exp(-t / (0.012 if kind == "dum" else 0.018)) * (0.35 if kind == "dum" else 0.6)
    return fades(eq(y, ("lp", 2600 if kind == "dum" else 5200)) * vel, 0.0015, 0.05)


BELL = np.array([0.5, 1.0, 1.19, 1.504, 2.0, 2.52, 2.66, 3.01, 4.02, 5.12])


def bell(midi, vel, rng, dur=1.6, soft=0.5):
    """Small warm bell with the partials of a real cast bell (hum, prime, tierce...).
    The minor tierce is kept low so the bell blends with major harmony."""
    f = float(mtof(midi))
    amps = np.array([.35, 1, .10, .22, .42, .12, .1, .12, .09, .04]) * BELL ** (-0.9 * soft)
    t60 = dur * np.array([1.25, 1.0, .7, .6, .6, .4, .35, .33, .25, .18])
    y = modal(f * BELL, amps, t60, dur * 1.25, rng, 0.0004 + 0.0012 * soft, 0.0012)
    y += 0.5 * modal([f * 1.0022, f * 2.004], [.6, .2], [dur, dur * .5], dur * 1.25, rng, 0.0012)
    return fades(y * vel * 0.5, 0.0004, 0.08)
