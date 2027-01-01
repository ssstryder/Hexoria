"""List assets and package evidence from the local project. No network or user paths."""
import csv
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "Hexoria"
FONTS = {"IBMPlex": "IBMPlex-OFL.txt", "YoungSerif": "YoungSerif-OFL.txt",
         "InstrumentSans": "InstrumentSans-OFL.txt", "LiberationSans": "LiberationSans - OFL.txt"}


def evidence(file):
    path = file.relative_to(ROOT).as_posix()
    if file.suffix == ".ttf":
        for prefix, license_name in FONTS.items():
            if file.name.startswith(prefix) and file.with_name(license_name).exists():
                return "Fonte", license_name
    if path.startswith("Hexoria/Assets/TextMesh Pro/"):
        return "TextMesh Pro", "Ver pacote Unity"
    if file.suffix == ".wav":
        return "Áudio", "Tools/audio/build_audio.py"
    if file.suffix == ".fbx":
        return "Modelo", "Blender/asset_manifest.json"
    if file.suffix in (".mp4", ".mov", ".webm"):
        return "Vídeo", "Rever fontes e autorizações"
    if file.name in {"Hexoria.png", "Hexoria.ico", "SetupMark.png", "SetupSide.png"}:
        return "Marca provisória", "Landing/assets/hexoria.svg + Tools/build-brand.ps1"
    if file.suffix in (".cs", ".py", ".js", ".mjs", ".shader", ".hlsl", ".cginc"):
        return "Código", "Rever histórico de autoria"
    return "Conteúdo", "Rever proveniência"


def inventory():
    for folder in ("Hexoria/Assets", "Landing", "Tools", "Video", "Blender/scripts"):
        for file in sorted((ROOT / folder).rglob("*")):
            if not file.is_file() or file.suffix in (".meta", ".pyc") or "__pycache__" in file.parts:
                continue
            if file.relative_to(ROOT).parts[:3] in (("Tools", "Simulation", "bin"), ("Tools", "Simulation", "obj")):
                continue
            kind, note = evidence(file)
            with file.open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            yield kind, file.relative_to(ROOT).as_posix(), digest, note

    cache = {}
    for manifest in (UNITY / "Library/PackageCache").glob("*/package.json"):
        package = json.loads(manifest.read_text("utf-8-sig"))
        cache[package["name"], package["version"]] = manifest.parent
    lock = json.loads((UNITY / "Packages/packages-lock.json").read_text("utf-8"))
    for name, info in sorted(lock["dependencies"].items()):
        version = info["version"]
        folder = cache.get((name, version))
        notices = sorted(f.name for f in folder.iterdir() if f.is_file() and
                         f.suffix.lower() in (".md", ".txt") and
                         f.name.lower().startswith(("license", "third party", "notice"))) if folder else []
        yield "Pacote Unity", name, version, ", ".join(notices) or "Confirmar avisos na distribuição Unity"


if __name__ == "__main__":
    with (ROOT / "Docs/INVENTARIO.csv").open("w", encoding="utf-8-sig", newline="") as output:
        writer = csv.writer(output, lineterminator="\n")
        writer.writerow(["Categoria", "Caminho ou pacote", "SHA-256 ou versão", "Referência para revisão"])
        writer.writerows(inventory())
