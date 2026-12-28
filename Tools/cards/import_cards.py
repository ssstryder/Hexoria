"""Puts painted cards into the game. The background outside the rounded corners becomes transparent, and the cards in
TEXTS get the right rule, because the painted one was wrong. Nothing else changes.

    python3 Tools/cards/import_cards.py <folder with resources/ and development/>      (needs Pillow)
    python3 Tools/cards/import_cards.py --backs <picture with both backs side by side>
    python3 Tools/cards/import_cards.py --texts       only prints the corrected rules on the cards in the game (importing does it too)
    python3 Tools/cards/import_cards.py --phone       only makes the small copies for the phones again (the others do it too)
"""
import pathlib
import shutil
import sys

import numpy
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ASSETS = pathlib.Path(__file__).resolve().parents[2] / "Hexoria/Assets"
OUT = ASSETS / "Art/Cards"
PHONE = ASSETS / "StreamingAssets/Phone"
# folder: names, size in the game, margin around the card and corner radius as parts of the width
SETS = {
    "resources": ("Timber Clay Grain Wool Ore", (768, 1024), 0.004, 0.082),
    "development": ("Patrol Landmark RoadCrew Windfall Levy", (492, 800), 0.012, 0.085),
}
# back: its place in the 1536 x 1024 picture
BACKS = {"CARD_Back": (121, 56, 739, 940), "CARD_BackDevelopment": (800, 56, 1418, 940)}
# rules that were painted wrong; the words follow the other cards, which are in Portuguese
TEXTS = {
    "CARD_Levy": ("Escolhe um recurso.", "Cada adversário", "dá-te até 2 desses."),
    "CARD_Patrol": ("Move o ladrão e rouba", "1 recurso a um jogador", "desse hexágono."),
}
TEXT_BOX = (84, 590, 420, 690)  # where the painted rule is, on a card of 492 x 800
TEXT_FONT = ("/System/Library/Fonts/Supplemental/PTSerif.ttc", 0)  # PT Serif (OFL), the closest to the painted letters
TEXT_SIZE, TEXT_NARROW, TEXT_LINE, TEXT_MIDDLE, TEXT_INK = 35, 0.92, 43, (246, 646), (34, 23, 18)


def write_rule(name):
    """Takes the painted letters off the parchment and prints the right rule in their place."""
    card = Image.open(OUT / f"{name}.png").convert("RGBA")
    alpha = card.getchannel("A")
    pixels = numpy.asarray(card.convert("RGB")).astype(float)
    x0, y0, x1, y1 = TEXT_BOX
    # the letters are everything darker than the parchment, with their soft edge
    dark = numpy.zeros(pixels.shape[:2], numpy.uint8)
    dark[y0:y1, x0:x1] = (pixels[y0:y1, x0:x1].mean(axis=2) < 200) * 255
    letters = numpy.asarray(Image.fromarray(dark).filter(ImageFilter.MaxFilter(9))) > 0
    # fill them with the parchment around them, weighted by distance
    known = (~letters).astype(float)
    known[:y0 - 6], known[y1 + 6:], known[:, :x0 - 6], known[:, x1 + 6:] = 0, 0, 0, 0

    def soft(plane):
        reach = numpy.exp(-0.5 * (numpy.arange(-45, 46) / 14.0) ** 2)
        for axis in (0, 1):
            plane = numpy.apply_along_axis(lambda line: numpy.convolve(line, reach, "same"), axis, plane)
        return plane

    weight = numpy.maximum(soft(known), 1e-6)
    for c in range(3):
        pixels[..., c] = numpy.where(letters, soft(pixels[..., c] * known) / weight, pixels[..., c])
    card = Image.fromarray(pixels.round().clip(0, 255).astype(numpy.uint8))

    # the letters are drawn four times as large and made smaller, for clean edges
    font = ImageFont.truetype(TEXT_FONT[0], TEXT_SIZE * 4, index=TEXT_FONT[1])
    lines = TEXTS[name]
    for i, line in enumerate(lines):
        wide = Image.new("L", (int(font.getlength(line)) + 40, TEXT_SIZE * 8), 0)
        ImageDraw.Draw(wide).text((20, TEXT_SIZE * 5), line, 255, font, anchor="ls", stroke_width=2)
        ink = wide.resize((round(wide.width * TEXT_NARROW / 4), wide.height // 4), Image.LANCZOS)
        base = TEXT_MIDDLE[1] + (i - (len(lines) - 1) / 2) * TEXT_LINE + TEXT_SIZE * 0.3
        card.paste(TEXT_INK, (round(TEXT_MIDDLE[0] - ink.width / 2), round(base - TEXT_SIZE * 1.25)), ink)
    card.putalpha(alpha)
    card.save(OUT / f"{name}.png")
    print(name, "rule corrected")


def save(card, name, size, margin, radius):
    w, h = size
    mask = Image.new("L", (w * 4, h * 4), 0)
    m, r = margin * w * 4, radius * w * 4
    ImageDraw.Draw(mask).rounded_rectangle((m, m, w * 4 - m, h * 4 - m), r, fill=255)
    card = card.convert("RGB").resize(size, Image.LANCZOS)
    card.putalpha(mask.resize(size, Image.LANCZOS))
    card.save(OUT / f"{name}.png")
    print(name)


def phone():
    """The page on the phones loads small copies of the pictures, and the fonts."""
    for picture in sorted(OUT.glob("*.png")):
        if picture.name.startswith("ICO_Team"):
            continue  # the page has its own pictures of the houses
        image = Image.open(picture).convert("RGBA")
        if picture.name.startswith("CARD_"):
            image.thumbnail((400, 420), Image.LANCZOS)
        image.save(PHONE / f"{picture.stem}.webp", quality=84)
    for font in ("YoungSerif-Regular", "InstrumentSans-Regular", "InstrumentSans-Bold"):
        shutil.copyfile(ASSETS / f"Art/Fonts/{font}.ttf", PHONE / f"{font}.ttf")


def main():
    if sys.argv[1] == "--phone":
        return
    if sys.argv[1] == "--texts":
        for name in TEXTS:
            write_rule(name)
        return
    if sys.argv[1] == "--backs":
        picture = Image.open(sys.argv[2])
        for name, box in BACKS.items():
            save(picture.crop(box), name, (560, 800), 0.004, 0.088)
        return
    source = pathlib.Path(sys.argv[1])
    for folder, (names, size, margin, radius) in SETS.items():
        for name in names.split():
            save(Image.open(source / folder / f"CARD_{name}.png"), f"CARD_{name}", size, margin, radius)
    for name in TEXTS:
        write_rule(name)


main()
phone()
