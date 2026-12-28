#!/usr/bin/env python3
"""Builds every sound of HEXORIA from nothing but numpy and scipy.

    python3 build_audio.py [out folder]            render all files
    python3 build_audio.py [out folder] --check    measure the files already there
    python3 build_audio.py --only SFX_Ore,MUS_Menu render some files
    python3 build_audio.py --pictures FOLDER       draw spectrograms of the files there

Modules: score (compositions), instruments, music (mixing), ambience, effects,
analysis (checks), dsp (shared tools). Each file has its own fixed random seed taken
from its name, so the result is identical on every run and in any order.
"""
import os

for _name in ("OPENBLAS_NUM_THREADS", "OMP_NUM_THREADS", "VECLIB_MAXIMUM_THREADS"):
    os.environ.setdefault(_name, "1")   # six processes already share the machine

import argparse
import sys
import time
from multiprocessing import get_context
from pathlib import Path

import ambience
import analysis
import effects
import music
from dsp import write_wav
from score import PIECES

DEFAULT = Path(__file__).resolve().parents[2] / "Hexoria" / "Assets" / "Audio"
WORKERS = 6


def render(job):
    group, name, out = job
    start = time.time()
    if group == "Music":
        sound = music.render(name)
    elif group == "Ambience":
        sound = ambience.AMBIENCE[name]()
    else:
        sound = effects.render(name)
    write_wav(Path(out) / group / f"{name}.wav", sound)
    return name, len(sound), time.time() - start


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("out", nargs="?", default=DEFAULT, type=Path)
    parser.add_argument("--check", action="store_true", help="measure only, exit code 1 on problems")
    parser.add_argument("--only", default="", help="comma separated file names")
    parser.add_argument("--pictures", metavar="FOLDER", help="draw spectrograms only")
    args = parser.parse_args()
    if args.pictures:
        return analysis.pictures(args.out, args.pictures)
    if args.check:
        return 1 if analysis.check(args.out) else 0

    # Longest jobs first, so that no worker is left alone with one at the end.
    jobs = [("Music", n) for n in PIECES] + [("Ambience", n) for n in ambience.AMBIENCE] + [("SFX", n) for n in effects.RECIPES]
    only = set(filter(None, args.only.split(",")))
    if only - {n for _, n in jobs}:
        parser.error(f"unknown: {', '.join(sorted(only - {n for _, n in jobs}))}")
    jobs = [(g, n, str(args.out)) for g, n in jobs if not only or n in only]
    for group in {g for g, *_ in jobs}:
        (args.out / group).mkdir(parents=True, exist_ok=True)
    start = time.time()
    with get_context("spawn").Pool(min(WORKERS, len(jobs))) as pool:
        for name, n, took in pool.imap_unordered(render, jobs):
            print(f"{name:<18}{n / 44100:7.2f} s   rendered in {took:.1f} s")
    print(f"{len(jobs)} files in {time.time() - start:.1f} s -> {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
