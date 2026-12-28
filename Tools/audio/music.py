"""Turns a score into sound: plays every part, balances the tracks, adds the room."""
import numpy as np

import instruments as ins
from dsp import Bus, db, eq_loop, fades, lufs, master, reverb, rng_for, room, samples
from score import PIECES

LOUDNESS = -20.0

# part: (level against the lead in LU, pan, reverb send, timing scatter in s, equaliser)
TRACKS = {
    "flute":     (0.0, 0.12, 0.42, 0.010, [("hp", 180), ("high", 5000, 0.7, -3)]),
    "flute2":    (-8.0, -0.22, 0.50, 0.012, [("hp", 180), ("high", 4500, 0.7, -4)]),
    "lute":      (-2.0, -0.28, 0.26, 0.008, [("hp", 90), ("peak", 210, 1.2, 3), ("peak", 420, 1.5, 2), ("high", 5500, 0.7, -3)]),
    "harp":      (-4.0, 0.30, 0.34, 0.007, [("hp", 55), ("peak", 160, 0.9, 2), ("high", 5000, 0.7, -4)]),
    "harp_high": (0.0, 0.08, 0.42, 0.010, [("hp", 150), ("peak", 700, 0.8, 1.5), ("high", 5000, 0.7, -4)]),
    "strings":   (-7.5, 0.0, 0.40, 0.020, [("hp", 48), ("peak", 280, 0.7, -2), ("lp", 3800)]),
    "bell":      (-9.0, 0.35, 0.45, 0.004, [("hp", 200)]),
    "drums":     (-9.0, -0.05, 0.22, 0.005, [("hp", 50)]),
}
# In the match pieces the harmony steps forward and nothing pokes out.
BALANCE = {
    "MUS_Match_1": {"harp_high": -1.0, "harp": -3.0, "strings": -4.5, "flute": -5.0},
    "MUS_Match_2": {"lute": 0.0, "harp": -5.0, "strings": -6.0, "flute": -2.5, "drums": -11.0},
    "MUS_Victory": {"lute": -1.5, "strings": -6.0, "drums": -7.0},
    "MUS_Defeat": {"lute": -6.0, "harp": -2.0, "strings": -5.0, "drums": -12.0},
}


def breaths(notes):
    """Split a wind line where it rests, so that each phrase is one breath."""
    phrase = []
    for note in sorted(notes, key=lambda n: n.start):
        if phrase and note.start > phrase[-1].start + phrase[-1].beats + 0.01:
            yield phrase
            phrase = []
        phrase.append(note)
    if phrase:
        yield phrase


def play(piece, part, notes, bus, rng):
    _, pan, _, scatter, _ = TRACKS[part]
    if part.startswith("flute"):
        for phrase in breaths(notes):
            t0 = piece.time(phrase[0].start) + rng.normal(0, scatter)
            line = []
            for i, n in enumerate(phrase):
                at = piece.time(n.start) - piece.time(phrase[0].start) + (rng.normal(0, scatter * 0.6) if i else 0)
                line.append([max(at, 0), 0, n.midi, float(np.clip(n.vel * rng.normal(1, 0.03), 0, 1))])
            end = piece.time(phrase[-1].start + phrase[-1].beats) - piece.time(phrase[0].start)
            for a, b in zip(line, line[1:]):
                a[1] = b[0] - a[0]
            line[-1][1] = end - line[-1][0]
            bus.add(ins.flute(line, rng), t0, 1.0, pan)
        return
    for n in notes:
        t = piece.time(n.start) + float(np.clip(rng.normal(0, scatter), -2 * scatter, 2 * scatter))
        dur = piece.time(n.start + n.beats) - piece.time(n.start)
        vel = float(np.clip(n.vel * rng.normal(1, 0.05), 0.05, 1))
        release = 0.7
        if not piece.loop and n.start + n.beats >= piece.beats - 0.1:
            # The last chord is let go, not stopped: strings fade, plucked notes ring.
            dur += piece.tail
            if part == "strings":
                dur, release = dur * 0.35, dur * 0.65
        if part == "strings":
            for i, player in enumerate(ins.bowed(n.midi, dur, vel, rng, release=release)):
                bus.add(player, t - 0.10, 1.0, (i - 2) * 0.3 + (0.15 if n.midi < 50 else -0.1))
        elif part == "lute":
            bus.add(ins.lute(n.midi, dur + 0.08, vel, rng), t, 1.0, pan)
        elif part == "bell":
            bus.add(ins.bell(n.midi, vel, rng, 2.4, 0.8), t, 1.0, pan)
        else:
            # Low strings of a harp stand on one side, high ones on the other.
            bus.add(ins.harp(n.midi, dur + 0.05, vel, rng), t, 1.0, pan + (n.midi - 60) * 0.008)


def render(name):
    piece, rng = PIECES[name](), rng_for(name)
    n = samples(piece.seconds)
    spare = 0 if piece.loop else samples(0.5)
    ir = room(rng_for("hall"))
    dry, wet = np.zeros((n + spare, 2)), np.zeros((n + spare, 2))
    parts = dict(sorted(piece.parts.items()))
    if piece.drums:
        parts["drums"] = piece.drums
    for part, notes in parts.items():
        level, pan, send, scatter, bands = TRACKS[part]
        level = BALANCE.get(name, {}).get(part, level)
        bus = Bus(n + spare, piece.loop)
        if part == "drums":
            for beat, kind, vel in notes:
                bus.add(ins.frame_drum(vel * rng.normal(1, 0.06), rng, kind),
                        piece.time(beat) + rng.normal(0, scatter), 1.0, pan + (0.1 if kind == "tek" else 0))
        else:
            play(piece, part, notes, bus, rng)
        bus.eq(*bands)
        bus.x *= db(level - lufs(bus.x)) * 0.05
        dry += bus.x
        wet += bus.x * send
    mix = dry + reverb(wet, ir, piece.loop)
    if piece.loop:
        mix = eq_loop(mix, ("hp", 32), ("low", 160, 0.7, -1.0))
        return master(mix, LOUDNESS, lufs)
    mix = fades(mix[:n], 0.0005, 1.3 if name == "MUS_Victory" else 1.1)
    # A short cue is judged by its body, not by its long fade; gating does that.
    return master(mix, LOUDNESS, lufs)
