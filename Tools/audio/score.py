"""The compositions: only notes here, no sound.

All five pieces share the D major family (with C natural borrowed from D mixolydian)
and one small motif: long - short - longer, the rhythm 1, 1/2, 1 1/2 in three-four.
The menu theme states it, the match pieces hint at it, victory makes it a fanfare
and defeat turns it downwards.

Melody text: "D5:1 F#5:.5 | -:3" means note:beats, "-" is a rest, "|" a bar line.
"""
from dataclasses import dataclass, field

import numpy as np

STEP = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
SCALE = {2, 4, 6, 7, 9, 11, 1, 0}  # D major plus the borrowed C natural


def pitch(name):
    """'F#4' -> 66. Middle C is C4 = 60."""
    return 12 * (int(name[-1]) + 1) + STEP[name[0]] + name.count("#")


CHORDS = {  # root pitch class, then intervals: third (or sus), fifth
    "D": (2, 4, 7), "G": (7, 4, 7), "A": (9, 4, 7), "C": (0, 4, 7),
    "Bm": (11, 3, 7), "Em": (4, 3, 7), "F#m": (6, 3, 7), "Asus": (9, 5, 7),
}


@dataclass
class Chord:
    name: str
    start: float
    beats: float
    bass: int          # pitch class of the bass note
    root: int
    third: int         # interval above the root
    fifth: int

    @property
    def tones(self):
        return {self.root, (self.root + self.third) % 12, (self.root + self.fifth) % 12}


@dataclass
class Note:
    start: float       # in beats
    beats: float
    midi: int
    vel: float
    lead: bool = False  # a melody note, held to stricter checks


@dataclass
class Piece:
    name: str
    bpm: float
    meter: int
    chords: list
    level: list                     # dynamics, one value per bar
    loop: bool = True
    tail: float = 0.0               # seconds after the last beat, one-shots only
    rubato: float = 0.035           # seconds of give and take inside each phrase
    parts: dict = field(default_factory=dict)   # instrument -> notes
    drums: list = field(default_factory=list)   # (beat, kind, velocity)

    def __post_init__(self):
        found, at = [], 0.0
        for text in self.chords:
            name, _, bass = text.partition("/")
            root, third, fifth = CHORDS[name]
            found.append(Chord(name, at, self.meter, pitch(bass + "0") % 12 if bass else root,
                               root, third, fifth))
            at += self.meter
        self.chords, self.beats = found, at
        assert len(self.level) == len(found), (self.name, len(self.level), len(found))

    @property
    def seconds(self):
        return self.beats * 60 / self.bpm + self.tail

    def time(self, beat):
        """Beats to seconds. Every 8 bars move on a little, then settle back."""
        phrase = 8 * self.meter
        return beat * 60 / self.bpm - self.rubato * np.sin(2 * np.pi * (beat % phrase) / phrase)

    def loudness(self, beat):
        """Dynamics between bars are gradual, and circular in loops."""
        n = len(self.level)
        at = beat / self.meter - 0.5
        i, u = int(np.floor(at)), at - np.floor(at)
        pick = (lambda k: self.level[k % n]) if self.loop else (lambda k: self.level[min(max(k, 0), n - 1)])
        return pick(i) * (1 - u) + pick(i + 1) * u

    def chord_at(self, beat):
        return self.chords[int(beat // self.meter) % len(self.chords)]

    def add(self, part, *notes):
        self.parts.setdefault(part, []).extend(notes)

    def melody(self, part, first_bar, text, vel=0.8, shift=0, lead=True):
        """Write a line. The first beat is leaned on, short notes are lighter and
        each phrase rises towards its highest note."""
        bars = [b.split() for b in text.split("|")]
        line, at = [], first_bar * self.meter
        for i, bar in enumerate(bars):
            pairs = [t.split(":") for t in bar]
            total = sum(float(d) for _, d in pairs)
            assert abs(total - self.meter) < 1e-6, (self.name, part, first_bar + i, total)
            for name, d in pairs:
                if name != "-":
                    line.append((at, float(d), pitch(name) + shift))
                at += float(d)
        top, low = max(m for *_, m in line), min(m for *_, m in line)
        for at, d, m in line:
            v = vel * (0.86 + 0.14 * (m - low) / max(top - low, 1))
            v *= 1.0 if at % self.meter == 0 else 0.9 if d >= 1 else 0.8
            self.add(part, Note(at, d, m, v * self.loudness(at), lead))


def near(pc, low):
    """Lowest note of a pitch class at or above `low`."""
    return low + (pc - low) % 12


# ---------------------------------------------------------------- accompaniment
def arpeggio(piece, bars, pattern, vel=0.6, part="harp", low=38, ring=1.0):
    """Broken chords. `pattern` is [(beat, tone, accent)]; tones count up the chord:
    0 bass, 1 fifth, 2 octave, 3 tenth, 4 twelfth, 5 double octave."""
    for bar in bars:
        c = piece.chords[bar]
        root = near(c.root, low)
        tones = [near(c.bass, low - 2), root + c.fifth, root + 12, root + 12 + c.third,
                 root + 12 + c.fifth, root + 24]
        for beat, tone, accent in pattern:
            at = c.start + beat
            # Strings ring until the harmony changes, then a hand damps them.
            piece.add(part, Note(at, (c.beats - beat) * ring, tones[tone],
                                 vel * accent * piece.loudness(at)))


def strings(piece, bars, vel=0.6, voices=2, low=50, bass=True):
    """Sustained chords. Upper voices move as little as possible and always keep the
    third; notes shared by neighbouring chords are held."""
    lines = [[] for _ in range(voices + bass)]
    before = None
    for bar in bars:
        c = piece.chords[bar]
        options = sorted(m for m in range(low, low + 16) if m % 12 in c.tones)
        third = (c.root + c.third) % 12
        best = None
        for i, a in enumerate(options):
            for b in options[i + 1:]:
                if third not in (a % 12, b % 12) or b - a < 3 or b - a > 10:
                    continue
                move = abs(a - before[0]) + abs(b - before[1]) if before else abs(a - low - 4) + abs(b - low - 9)
                if best is None or move < best[0]:
                    best = (move, a, b)
        before = best[1:]
        chord = ([near(c.bass, 36)] if bass else []) + list(before[-voices:])
        for line, m in zip(lines, chord):
            if line and line[-1].midi == m and line[-1].start + line[-1].beats == c.start and line[-1].beats < 2 * c.beats:
                line[-1].beats += c.beats
            else:
                line.append(Note(c.start, c.beats, m, vel * piece.loudness(c.start + c.beats / 2)))
    for line in lines:
        piece.add("strings", *line)


def strum(piece, bars, beats, vel=0.4, low=57, part="lute"):
    """Soft three-note lute chords on the light beats."""
    for bar in bars:
        c = piece.chords[bar]
        for beat, accent in beats:
            at = c.start + beat
            for i, m in enumerate(sorted(near(pc, low) for pc in c.tones)):
                piece.add(part, Note(at + 0.02 * i, 0.9, m, vel * accent * (1 - 0.08 * i) * piece.loudness(at)))


def drum(piece, bars, pattern, vel=0.6):
    for bar in bars:
        for beat, kind, accent in pattern:
            at = bar * piece.meter + beat
            piece.drums.append((at, kind, vel * accent * piece.loudness(at)))


# ---------------------------------------------------------------- the pieces
def menu():
    """Intro 4, theme 8, theme 8 (fuller), middle 8 (lute sings, in E minor),
    theme 8 (everyone), coda 4 that leans on the dominant and leads back."""
    theme = "D G D/F# A Bm C G D".split()
    middle = "Em Bm G D Em C G A".split()
    p = Piece("MUS_Menu", 92, 3, "D G D A".split() + theme * 2 + middle + theme + "Bm C G A".split(),
              [.76, .74, .72, .70] + [.70, .72, .72, .70, .75, .78, .74, .72] +
              [.80, .84, .84, .82, .88, .94, .90, .82] + [.66, .66, .70, .70, .76, .80, .84, .84] +
              [.92, .96, .96, .92, .98, 1.0, .96, .86] + [.78, .75, .73, .72])

    opening = "D5:1 F#5:.5 A5:1.5 | B5:1 A5:.5 G5:1.5 | F#5:1 E5:.5 D5:1.5 | E5:2.5 -:.5 | "
    question = "F#5:1 D5:.5 B5:1.5 | A5:1 G5:.5 E5:1.5 | D5:1 E5:.5 G5:1.5 | F#5:2.5 -:.5"
    answer = "F#5:1 G5:.5 A5:.5 B5:1 | C6:1 B5:.5 G5:1.5 | B5:1 A5:.5 G5:.5 E5:1 | D5:2.5 -:.5"
    p.melody("lute", 2, "-:1 D4:.5 F#4:1.5 | E4:2.5 -:.5", .55)
    p.melody("flute", 4, opening + question, .80)
    p.melody("flute", 12, opening + answer, .88)
    p.melody("lute", 20, "G4:1 A4:.5 B4:1.5 | F#4:2 D4:1 | G4:1 B4:.5 D5:1.5 | A4:2.5 -:.5 | "
                         "B4:1 G4:.5 E4:1.5 | E5:1 D5:.5 C5:1.5 | B4:1 D5:.5 G5:1.5 | F#5:1 E5:2", .95)
    p.melody("flute", 24, "G5:3 | G5:2.5 -:.5 | B5:3 | A5:2.5 -:.5", .55)
    p.melody("flute", 28, opening + answer, .95)
    p.melody("lute", 28, opening + answer, .72, shift=-12)
    p.melody("flute2", 28, "A4:1 D5:.5 F#5:1.5 | G5:1 F#5:.5 D5:1.5 | D5:1 C#5:.5 A4:1.5 | C#5:2.5 -:.5 | "
                           "D5:1 E5:.5 F#5:.5 F#5:1 | G5:1 G5:.5 E5:1.5 | G5:1 F#5:.5 D5:.5 B4:1 | A4:2.5 -:.5", .6)
    p.melody("lute", 36, "F#4:1 D4:.5 B4:1.5 | A4:1 G4:.5 E4:1.5 | D4:1 E4:.5 G4:1.5 | E4:2.5 -:.5", .75)

    rolling = [(0, 0, 1), (.5, 1, .6), (1, 2, .75), (1.5, 3, .85), (2, 2, .65), (2.5, 1, .55)]
    rising = [(0, 0, 1), (.5, 2, .6), (1, 3, .75), (1.5, 4, .85), (2, 3, .65), (2.5, 2, .55)]
    open_ = [(0, 0, 1), (1, 1, .6), (1.5, 3, .8), (2.5, 2, .5)]
    arpeggio(p, range(0, 12), rolling)
    arpeggio(p, range(12, 20), rising)
    arpeggio(p, range(20, 28), open_)
    arpeggio(p, range(28, 36), rising, .65)
    arpeggio(p, range(36, 40), rolling)
    strum(p, range(12, 20), [(1, .8), (2, .6)], .34)
    strings(p, range(2, 40), .6)
    drum(p, range(12, 20), [(0, "dum", 1), (1.5, "tek", .6)])
    drum(p, range(24, 28), [(0, "dum", .7)])
    drum(p, range(28, 36), [(0, "dum", 1), (1.5, "tek", .65), (2.5, "tek", .4)])
    drum(p, [36, 37], [(0, "dum", .7)])
    return p


def match_1():
    """Harp and warm strings in D: slow four-four, long silences, one low flute line."""
    p = Piece("MUS_Match_1", 60, 4,
              "D D G D Bm G Em A D C G D Bm F#m G A G D/F# Em D C G Asus A".split(),
              [.6, .62, .65, .66, .7, .72, .7, .66, .7, .74, .72, .7, .74, .78, .8, .74,
               .7, .72, .72, .68, .66, .66, .62, .58])
    p.melody("harp_high", 1, "A5:1 F#5:1 D5:2 | -:4 | F#5:1.5 E5:.5 D5:2 | -:4 | -:1 B5:1 A5:.5 G5:1.5 | -:4 | "
                             "E5:1 C#5:1 E5:2 | -:4 | G5:1.5 E5:.5 G5:2 | -:4 | A5:2 F#5:2 | -:4 | "
                             "A5:2 F#5:2 | -:2 B4:1 D5:1 | E5:4", .75)
    p.melody("flute", 16, "G4:4 | A4:3.5 -:.5 | B4:4 | A4:3 -:1", .6)
    p.melody("harp_high", 19, "-:2 F#5:1 D5:1 | E5:1.5 G5:.5 E5:2 | D5:1 B4:1 D5:2 | E5:1 D5:3 | C#5:4", .65)
    a, b = [(0, 0, 1), (1, 1, .6), (2, 3, .7)], [(0, 0, 1), (1.5, 1, .55), (2.5, 2, .5), (3, 3, .65)]
    c, d = [(0, 0, 1), (2, 3, .65)], [(0, 0, 1), (1, 2, .55), (2, 3, .7), (3, 1, .5)]
    for bar, pattern in enumerate([b, a, d, a, b, c, d, a, d, c, b, a, d, c, b, c, a, a, d, c, d, a, c, c]):
        arpeggio(p, [bar], pattern, .6)
    strings(p, range(24), .6)
    return p


def match_2():
    """Lute and a low flute in E dorian, slow three-four, a drum far away."""
    p = Piece("MUS_Match_2", 66, 3,
              ("Em A Em D G D A Em  Em G D A Bm G D Em  G D A Bm G D A A "
               "Em A Em D G Bm A Em  G A Bm Bm G A Em Em").split(),
              [.6] * 2 + [.66] * 6 + [.7, .72, .74, .72, .68, .68, .66, .62] +
              [.68, .7, .72, .74, .78, .8, .76, .7] + [.64, .64, .68, .7, .74, .74, .7, .64] +
              [.7, .74, .78, .72, .66, .64, .6, .58])
    p.melody("lute", 2, "B4:1 G4:.5 E4:1.5 | F#4:2 A4:1 | B4:2.5 -:.5 | -:3 | C#5:1 E5:.5 C#5:1.5 | B4:3", .8)
    p.melody("flute", 8, "E5:2 G5:1 | D5:2.5 -:.5 | F#5:1.5 E5:.5 D5:1 | E5:2.5 -:.5", .62)
    p.melody("lute", 13, "G4:1 B4:.5 D5:1.5 | A4:2 F#4:1 | G4:3 | -:3 | D5:1 A4:.5 F#4:1.5 | -:3 | "
                         "F#4:1 B4:.5 D5:1.5", .75)
    p.melody("flute", 20, "G5:2.5 -:.5 | F#5:2 D5:1 | E5:2 C#5:1 | E5:2.5 -:.5", .62)
    p.melody("lute", 26, "E4:1 G4:.5 B4:1.5 | A4:2 F#4:1 | D5:2 B4:1 | D5:1 B4:.5 F#4:1.5 | A4:1 C#5:.5 A4:1.5 | G4:3", .8)
    p.melody("flute", 32, "B4:2 D5:1 | E5:2.5 -:.5 | F#5:2 D5:1 | B4:2.5 -:.5", .6)
    p.melody("lute", 37, "C#5:1 B4:.5 A4:1.5 | G4:3", .7)
    a, b = [(0, 0, 1), (1, 1, .55), (2, 3, .6)], [(0, 0, 1), (1.5, 2, .5)]
    c, d = [(0, 0, .9)], [(0, 0, 1), (1, 2, .55), (1.5, 3, .6)]
    for bar, pattern in enumerate([a, b, c, b, d, a, b, c, a, b, d, b, c, b, a, c, d, b, a, b,
                                   a, d, b, c, a, b, c, b, d, b, a, c, a, d, b, c, a, b, c, c]):
        arpeggio(p, [bar], pattern, .55, low=40)
    strings(p, range(4, 40), .5, low=52)
    drum(p, list(range(8, 12)) + list(range(20, 24)) + list(range(32, 36)), [(0, "dum", .6)])
    drum(p, [9, 11, 21, 23, 33], [(1.5, "tek", .35)])
    return p


def victory():
    """The motif as a fanfare: D, C, G, D, with a harp run into the last chord."""
    p = Piece("MUS_Victory", 126, 3, "D C G D D".split(), [.85, .9, .95, 1.0, 1.0], loop=False, tail=1.6, rubato=0)
    tune = "D5:.5 F#5:.5 A5:2 | C6:1 B5:.5 G5:1.5 | B5:1 A5:.5 G5:.5 B5:1 | D6:3 | "
    p.melody("flute", 0, tune.replace("D6:3 | ", "D6:3"), .95)
    p.melody("lute", 0, tune + "-:3", .9, shift=-12)
    p.melody("flute2", 0, "A4:.5 D5:.5 F#5:2 | G5:1 G5:.5 E5:1.5 | G5:1 F#5:.5 D5:.5 G5:1 | F#5:3", .65)
    arpeggio(p, range(3), [(0, 0, 1), (.5, 2, .6), (1, 3, .75), (1.5, 4, .85), (2, 3, .65), (2.5, 2, .55)], .7)
    for i, m in enumerate("D3 F#3 A3 D4 F#4 A4 D5 F#5 A5 D6".split()):
        p.add("harp", Note(9 + i * .16, 6 - i * .16, pitch(m), .5 + .03 * i))
    p.add("harp", Note(9, 6, pitch("D2"), .8))
    strum(p, range(3), [(0, 1), (1, .7), (1.5, .8)], .5)
    strings(p, range(5), .75)
    p.parts["bell"] = [Note(0, 3, pitch("D5"), .35), Note(9, 6, pitch("D5"), .7), Note(10.5, 4, pitch("A5"), .4),
                       Note(12, 3, pitch("D6"), .35)]
    drum(p, range(3), [(0, "dum", 1), (1, "tek", .6), (1.5, "dum", .7), (2, "tek", .6), (2.5, "tek", .5)], .8)
    p.drums += [(8.5 + i * .125, "tek", .35 + .1 * i) for i in range(4)]
    p.drums += [(9, "dum", 1.0), (10.5, "dum", .6), (12, "dum", .8)]
    return p


def defeat():
    """The motif falling, then a held breath and a major chord: lost, but at peace."""
    p = Piece("MUS_Defeat", 84, 3, "Bm G D".split(), [.8, .7, .6], loop=False, tail=1.0, rubato=0)
    p.melody("flute", 0, "F#5:1 D5:.5 B4:1.5 | B4:1 A4:.5 G4:1.5 | F#4:3", .75)
    p.melody("lute", 0, "F#4:1 D4:.5 B3:1.5 | -:3 | -:3", .5)
    arpeggio(p, [0, 1], [(0, 0, 1), (.5, 1, .55), (1, 2, .65), (1.5, 3, .7), (2.25, 2, .5)], .6)
    for i, m in enumerate("D2 A2 D3 F#3 A3 D4".split()):
        p.add("harp", Note(6 + i * .22, 3.6 - i * .2, pitch(m), .6 - .04 * i))
    strings(p, range(3), .65)
    p.drums = [(0, "dum", .5), (6, "dum", .4)]
    return p


PIECES = {"MUS_Menu": menu, "MUS_Match_1": match_1, "MUS_Match_2": match_2,
          "MUS_Victory": victory, "MUS_Defeat": defeat}


# ---------------------------------------------------------------- the music theory check
def review(piece):
    """Look for clashes on paper. Returns a list of problems.

    * every note must belong to the scale;
    * a melody note of 1.5 beats or more must be a chord tone (or an accented note
      that then resolves by step);
    * no two notes of different parts may rub a semitone (or a minor ninth) for more
      than half a beat; whole tones are allowed only between melody and accompaniment.
    """
    problems = []
    notes = [(part, n) for part, ns in piece.parts.items() for n in ns]
    for part, n in notes:
        if n.midi % 12 not in SCALE:
            problems.append(f"{part} beat {n.start:g}: {n.midi} outside the scale")
        # A long note is judged against every chord it is held through.
        at = n.start + 1e-6
        end = n.start + n.beats
        while at < (end if piece.loop else min(end, piece.beats)) - 1e-6:
            chord = piece.chord_at(at)
            if n.midi % 12 not in chord.tones | {chord.bass} and (n.beats >= 1.5 or not n.lead):
                problems.append(f"{part} beat {n.start:g}: {n.midi} is not in {chord.name}")
            at += piece.meter
    for i, (pa, a) in enumerate(notes):
        for pb, b in notes[i + 1:]:
            both = min(a.start + a.beats, b.start + b.beats) - max(a.start, b.start)
            gap = abs(a.midi - b.midi)
            if gap in (1, 13) and both > 0.55:
                problems.append(f"{pa}/{pb} beat {max(a.start, b.start):g}: semitone {a.midi}-{b.midi} for {both:g}")
            if gap == 2 and both > 0.55 and a.lead and b.lead:
                problems.append(f"{pa}/{pb} beat {max(a.start, b.start):g}: two melodies a tone apart {a.midi}-{b.midi}")
    return problems
