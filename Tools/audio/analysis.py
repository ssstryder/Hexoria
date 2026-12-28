"""Measures the finished files, since nobody listened while they were made.

`check` reads the WAV files back from disk and compares them with the limits below;
`check_notes` looks for every written melody note in the recording; `spectrogram`
draws a PNG with nothing but numpy (matplotlib is not needed).
"""
import struct
import zlib
from pathlib import Path

import numpy as np

import ambience
import effects
import music
from dsp import SR, lufs, mtof, punch, read_wav, samples, to_db
from score import PIECES, SCALE, review

LENGTH = {  # allowed duration in seconds
    "MUS_Menu": (70, 90), "MUS_Match_1": (90, 120), "MUS_Match_2": (90, 120), "MUS_Victory": (7, 10),
    "MUS_Defeat": (5, 8), "AMB_Sea": (40, 50), "AMB_Land": (40, 50), "SFX_DiceThrow": (.25, .5), "SFX_Beach": (.6, 1.1),
    "SFX_RaiderMove": (.6, .95), **{f"SFX_DiceHit_{i}": (.03, .15) for i in range(1, 5)}}


def bands_of(frames):
    """Energy in third-octave-like bands, in dB, for windowed mono frames."""
    size = frames.shape[-1]
    spec = np.abs(np.fft.rfft(frames * np.hanning(size))) ** 2
    f = np.fft.rfftfreq(size, 1 / SR)
    edges = 60 * 2 ** (np.arange(0, 25) / 3)
    out = [spec[..., (f >= a) & (f < b)].sum(axis=-1) for a, b in zip(edges, edges[1:]) if ((f >= a) & (f < b)).any()]
    return 10 * np.log10(np.stack(out, axis=-1) + 1e-7)


def seam(x, moments=None):
    """How unusual the wrap from the last sample to the first is within the file.

    Returns the jump over the seam relative to the largest ordinary step, and the
    percentile of the spectral change across the seam among other moments of the loop.
    Music starts on a bar line, where a new chord is struck, so it is compared with its
    other bar lines (`moments`, in seconds); ambience with 900 evenly spaced moments.
    """
    steps = np.abs(np.diff(x, axis=0)).max(axis=1)
    jump = np.abs(x[0] - x[-1]).max() / np.percentile(steps, 99.9)
    mono, size = x.mean(axis=1), 4096
    ring = np.concatenate([mono[-size:], mono, mono[:size]])
    at = np.linspace(0, len(mono), 900, endpoint=False).astype(int)   # at[0] is the seam
    if moments is not None:
        at = np.array([0] + [samples(m) % len(mono) for m in moments])
    before = np.stack([ring[a:a + size] for a in at])
    after = np.stack([ring[a + size:a + 2 * size] for a in at])
    change = np.abs(bands_of(after) - bands_of(before)).mean(axis=1)
    return jump, float((change[1:] < change[0]).mean() * 100)


def bar_lines(name):
    piece = PIECES[name]()
    return [piece.time(bar * piece.meter) for bar in range(1, len(piece.chords))]


def measure(path):
    x, rate = read_wav(path)
    name, group = path.stem, path.stem[:3]
    peak = np.abs(x).max()
    loop = group == "AMB" or name.startswith(("MUS_Menu", "MUS_Match"))
    loud = punch(x) if group == "SFX" else lufs(x)
    target = {"MUS": music.LOUDNESS, "AMB": ambience.LOUDNESS}.get(group) or effects.RECIPES[name][2]
    lead = np.argmax(np.abs(x).max(axis=1) > peak * 0.01) / rate * 1000
    row = dict(name=name, seconds=len(x) / rate, size=path.stat().st_size, peak=to_db(peak), loud=loud, miss=loud - target,
               dc=np.abs(x.mean(axis=0)).max(), lead=lead, end=to_db(np.abs(x[-44:]).max()), loop=loop)
    flags = []
    low, high = LENGTH.get(name, (0.02, 2.2))
    if rate != SR or x.shape[1] != (1 if group == "SFX" else 2):
        flags.append("FORMAT")
    if not low <= row["seconds"] <= high:
        flags.append("LENGTH")
    if row["peak"] > -1.0:
        flags.append("PEAK")
    if abs(row["miss"]) > 1.0:
        flags.append("LOUDNESS")
    if row["dc"] > 0.0005:
        flags.append("DC")
    if not loop and lead > 5:
        flags.append("LATE")
    if loop:
        row["jump"], row["change"] = seam(x, bar_lines(name) if group == "MUS" else None)
        if row["jump"] > 1.0 or row["change"] > 97:
            flags.append("SEAM")
    else:
        if row["end"] > -60:
            flags.append("END")
        if np.abs(x[0]).max() > 0.01:
            flags.append("START")
    row["flags"] = flags
    return row


def check_notes(name, path):
    """Is each melody note really there and in tune? Compares the level at the written
    pitch with its surroundings, and sums energy outside the scale."""
    piece, (x, _) = PIECES[name](), read_wav(path)
    mono, size = x.mean(axis=1), 16384
    if piece.loop:
        mono = np.concatenate([mono, mono[:SR * 4]])
    found, total, cents = 0, 0, []
    f = np.fft.rfftfreq(size * 4, 1 / SR)
    for notes in piece.parts.values():
        for n in notes:
            if not n.lead or n.beats * 60 / piece.bpm < 0.3:
                continue
            a = samples(piece.time(n.start) + 0.04)
            cut = mono[a:a + min(size, samples(n.beats * 60 / piece.bpm))]
            spec = np.abs(np.fft.rfft(cut * np.hanning(len(cut)), size * 4))
            f0 = float(mtof(n.midi))
            near = (f > f0 * 2 ** (-.6 / 12)) & (f < f0 * 2 ** (.6 / 12))
            around = (f > f0 * 2 ** (-3 / 12)) & (f < f0 * 2 ** (3 / 12))
            top = np.argmax(spec * near)
            total += 1
            off = 1200 * np.log2(f[top] / f0)
            if spec[top] > 2.5 * np.median(spec[around]) and abs(off) < 30:
                found += 1
                cents.append(off)
    size = 16384
    frames = np.stack([mono[i:i + size] for i in range(0, len(mono) - size, size // 2)])
    power = (np.abs(np.fft.rfft(frames * np.hanning(size))) ** 2).sum(axis=0)
    f = np.fft.rfftfreq(size, 1 / SR)
    ok = (f > 130) & (f < 1000)
    pcs = np.round(12 * np.log2(f[ok] / 440) + 69).astype(int) % 12
    outside = power[ok][~np.isin(pcs, list(SCALE))].sum() / power[ok].sum()
    return found, total, float(np.median(np.abs(cents))) if cents else 0.0, outside


def check(folder):
    """Print the table; returns the number of problems."""
    folder, problems = Path(folder), 0
    wanted = [("Music", n) for n in PIECES] + [("Ambience", n) for n in ambience.AMBIENCE] + [("SFX", n) for n in effects.RECIPES]
    print(f"{'file':<18}{'sec':>8}{'KB':>8}{'peak':>8}{'loud':>8}{'miss':>7}{'DC':>10}{'lead ms':>9}{'end dB':>8}{'seam jump':>11}{'change %':>10}  result")
    for group, name in wanted:
        path = folder / group / f"{name}.wav"
        if not path.exists():
            print(f"{name:<18} MISSING")
            problems += 1
            continue
        r = measure(path)
        problems += len(r["flags"])
        loop = f"{r['jump']:>11.3f}{r['change']:>10.0f}" if r["loop"] else f"{'-':>11}{'-':>10}"
        print(f"{name:<18}{r['seconds']:>8.3f}{r['size'] / 1000:>8.0f}{r['peak']:>8.1f}{r['loud']:>8.1f}{r['miss']:>7.1f}{r['dc']:>10.6f}"
              f"{r['lead']:>9.1f}{r['end']:>8.0f}{loop}  {' '.join(r['flags']) or 'ok'}")
    print("\nmusic: written notes against the recording")
    for name in PIECES:
        path = folder / "Music" / f"{name}.wav"
        if not path.exists():
            continue
        clashes = review(PIECES[name]())
        found, total, cents, outside = check_notes(name, path)
        bad = len(clashes) + (found < 0.9 * total) + (outside > 0.06)
        problems += bad
        print(f"  {name:<14} melody notes found {found}/{total}, typically {cents:.1f} cents off, "
              f"energy outside the scale {outside * 100:.1f}%, clashes on paper {len(clashes)}  {'FAILED' if bad else 'ok'}")
        for line in clashes:
            print("     ", line)
    print(f"\n{problems} problem(s)")
    return problems


# ---------------------------------------------------------------- pictures
def write_png(path, rgb):
    h, w, _ = rgb.shape
    raw = b"".join(b"\0" + row.tobytes() for row in rgb.astype(np.uint8))
    chunk = lambda kind, data: struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) +
                     chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def spectrogram(x, width=1400, height=480, low=50, high=14000, size=4096):
    """Log-frequency spectrogram (80 dB range) with the waveform above it. Thin lines
    mark every octave of A from 55 Hz."""
    mono = np.pad(x.mean(axis=1), size // 2)
    at = np.linspace(0, len(mono) - size, width).astype(int)
    spec = np.abs(np.fft.rfft(np.stack([mono[a:a + size] for a in at]) * np.hanning(size), size * 2)) + 1e-6
    rows = np.geomspace(high, low, height)
    position = rows / (SR / (size * 2))
    i = position.astype(int)
    u = position - i
    level = 20 * np.log10(spec[:, i] * (1 - u) + spec[:, i + 1] * u).T
    v = np.clip((level - level.max() + 80) / 80, 0, 1)[..., None]
    stops = np.array([[8, 8, 24], [70, 25, 100], [190, 60, 80], [250, 160, 60], [255, 250, 210]], float)
    k = np.minimum((v * 4).astype(int), 3)[..., 0]
    image = stops[k] + (stops[k + 1] - stops[k]) * (v * 4 - k[..., None])
    for octave in 55 * 2.0 ** np.arange(0, 8):
        image[np.argmin(np.abs(rows - octave))] = image[np.argmin(np.abs(rows - octave))] * .7 + 50
    wave = np.zeros((90, width, 3)) + 16
    block = np.array_split(np.abs(x).max(axis=1), width)
    peak = max(b.max() for b in block)
    for c, b in enumerate(block):
        half = int(43 * b.max() / peak)
        wave[45 - half:46 + half, c] = (230, 190, 120)
    return np.concatenate([wave, image])


def pictures(folder, out):
    out = Path(out)
    out.mkdir(parents=True, exist_ok=True)
    for path in sorted(Path(folder).glob("*/*.wav")):
        x, _ = read_wav(path)
        if path.stem.startswith("SFX"):
            write_png(out / f"{path.stem}.png", spectrogram(x, 420, 300, size=min(1024, len(x))))
        else:
            write_png(out / f"{path.stem}.png", spectrogram(x))
    print("pictures in", out)
