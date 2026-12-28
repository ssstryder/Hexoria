"""Makes Apresentacao/Hexoria.html, a page about the game in one single file with its pictures, fonts and video inside.
Also makes Build/Page, the same page for a web address: index.html with the video as a file beside it, because online pages have a size limit.

    python3 Tools/page/build.py        needs Pillow, and Video/Hexoria_gameplay_leve_720p.mp4
"""
import base64, io, json, re
import shutil
from pathlib import Path
from PIL import Image

HERE = Path(__file__).parent
ROOT = HERE.parent.parent
PHONE = ROOT / "Hexoria/Assets/StreamingAssets/Phone"
CARDS = ROOT / "Hexoria/Assets/Art/Cards"


def data(kind, content):
    return f"data:{kind};base64,{base64.b64encode(content).decode()}"


def picture(path, width):
    image = Image.open(path)
    if image.width > width:
        image = image.resize((width, round(image.height * width / image.width)), Image.LANCZOS)
    out = io.BytesIO()
    image.save(out, "WEBP", quality=84, method=6)
    return data("image/webp", out.getvalue())


def phone(name):
    return data("image/webp", (PHONE / f"{name}.webp").read_bytes())


def cost(names):
    words = {"Timber": "madeira", "Clay": "barro", "Grain": "trigo", "Wool": "lã", "Ore": "minério"}
    return "".join(f'<img src="{phone("ICO_" + n)}" alt="{words[n]}">' for n in names.split())


def shore(options):
    """The coast between sea and land, cut along the edges of hexagons."""
    side = "bottom" if "bottom" in options else "top"
    corners = [(0, 0), (52, 0), (78, 1), (130, 1)]    # flat, down, flat, up: the outline of a row of hexagons
    line = lambda high, low: " ".join(f"{n * 156 + x},{low if deep else high}" for n in range(26) for x, deep in corners)
    points, foam = line(14, 45), line(4, 35)
    return (f'<svg class="shore {side}" viewBox="0 0 1440 46" preserveAspectRatio="xMidYMin slice" aria-hidden="true">'
            f'<polygon fill="#dcebe6" points="0,0 {points} 4020,0"/><polygon fill="#113648" points="0,0 {foam} 4020,0"/></svg>')


def online(page):
    out = ROOT / "Build/Page"
    out.mkdir(parents=True, exist_ok=True)
    about = ("Página em português sobre o Hexoria, um jogo de tabuleiro em 3D de recursos e estratégia para 2 a 6 pessoas. Mostra um vídeo de uma "
             "partida, as regras, as cartas, os mapas e como se joga com o telemóvel. Também dá para lançar os dados numa pequena ilha.")
    page = page.replace("</title>", f'</title>\n<meta name="claude:search" content="{about}">', 1)
    page = page.replace(' id="film" ', ' id="film" src="partida.mp4" ', 1)
    page, cut = re.subn(r'<script type="text/plain" id="film-data">.*?</script>\n?', "", page, flags=re.S)
    assert cut == 1
    (out / "index.html").write_text(page)
    shutil.copyfile(ROOT / "Video/Hexoria_gameplay_leve_720p.mp4", out / "partida.mp4")
    print(f"Build/Page/index.html: {(out / 'index.html').stat().st_size / 1e6:.1f} MB")


def main():
    span = re.search(r"SPAN\s*=\s*([\d.]+)", (PHONE / "app.js").read_text()).group(1)
    used = [f"HEX_{n}" for n in ("timber", "clay", "grain", "wool", "ore", "desert")] + ["PCE_Raider"]
    used += [f"PCE_{p}_{t}" for p in ("Settlement", "City", "Road") for t in range(3)]
    used += [f"CARD_{n}" for n in ("Timber", "Clay", "Grain", "Wool", "Ore")]
    make = {
        "font": lambda n: data("font/ttf", (PHONE / f"{n}.ttf").read_bytes()),
        "img": lambda n: picture(HERE / "pictures" / f"{n}.png" if n.startswith("phone") else HERE / "pictures" / f"{n}.jpg", 1920 if n == "island" else 1280 if n == "poster" else 560),
        "card": lambda n: picture(CARDS / f"CARD_{n}.png", 460),
        "phone": phone, "cost": cost, "shore": shore,
    }
    page = (HERE / "page.html").read_text()
    page = page.replace('<meta name="description">', '<meta name="description" content="Hexoria: um jogo de tabuleiro em 3D para 2 a 6 pessoas. Regras, cartas e vídeo.">')
    page = re.sub(r"\{\{(\w+):([^}]+)\}\}", lambda m: make[m[1]](m[2]), page)
    page = page.replace("{{span}}", span).replace("{{pictures}}", json.dumps({n: phone(n) for n in used}))
    online(page)
    page = page.replace("{{video}}", base64.b64encode((ROOT / "Video/Hexoria_gameplay_leve_720p.mp4").read_bytes()).decode())
    assert "{{" not in page.split('id="film-data"')[0], "a placeholder was left over"
    out = ROOT / "Apresentacao/Hexoria.html"
    out.parent.mkdir(exist_ok=True)
    out.write_text(page)
    print(f"{out.relative_to(ROOT)}: {out.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
