"""Prueft das TombTrail-Stilpaket und erzeugt das Kontaktblatt der Anker.

Aufruf (Python mit -I, Pillow noetig), aus dem Repo-Wurzelordner oder von ueberall:

    python -I Art/StylePack/check_stylepack.py                 # pruefen und Kontaktblatt schreiben
    python -I Art/StylePack/check_stylepack.py --write-palette # palette_hex.json aus Art/Palette.png neu schreiben
    python -I Art/StylePack/check_stylepack.py --image a.png b.png   # beliebige PNGs gegen die Palette pruefen
    python -I Art/StylePack/check_stylepack.py --sheet out.png a.png b.png [--zoom 6]  # eigenes Kontaktblatt

Pruefungen (Checkliste 7 in STYLE.md 8.6): Alpha nur 0 oder 255, Anteil der deckenden Pixel auf der Palette,
Farbanzahl, Rahmen. Exitcode 0 = alles gut, 1 = mindestens eine Pruefung faellt durch.
"""
import json
import sys
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "Art" / "StylePack"
PALETTE_PNG = ROOT / "Art" / "Palette.png"
PALETTE_JSON = PACK / "palette_hex.json"
ANCHORS = [
    # (Datei, Rahmen, Mindestanteil auf der Palette in %)
    # A1 ist das Original von Bram (Luke, 2026-12-06): die Reduktion machte die Haut orange,
    # Pro Flash zwingt die Pixel ohnehin per `palette` auf die Palette.
    ("A1_FigureWarm.png", (32, 32), 0.0),
    ("A2_FigureCool.png", (32, 32), 100.0),
    ("A3_ItemSmall.png", (32, 32), 100.0),
    ("A4_ItemLong.png", (32, 64), 100.0),
]
SHEET = PACK / "anchors_contact.png"
ZOOM = 6


def pixels(im):
    return list(zip(*[iter(im.convert("RGBA").tobytes())] * 4))


def hexof(rgb):
    return "#%02x%02x%02x" % tuple(rgb[:3])


def palette_from_png():
    im = Image.open(PALETTE_PNG).convert("RGBA")
    seen, out = set(), []
    for px in pixels(im):  # Reihenfolge: Zeile fuer Zeile
        if px[3] == 0:
            continue
        h = hexof(px)
        if h not in seen:
            seen.add(h)
            out.append(h)
    return out


def check_palette_json():
    ok = True
    from_png = palette_from_png()
    if not PALETTE_JSON.exists():
        print("FEHLER palette_hex.json fehlt")
        return False, set(from_png)
    from_json = json.loads(PALETTE_JSON.read_text(encoding="utf-8"))
    same = set(from_json) == set(from_png) and len(from_json) == len(set(from_json))
    print("palette_hex.json: %d Farben, Palette.png: %d Farben, gleich: %s"
          % (len(from_json), len(from_png), "ja" if same else "NEIN"))
    if not same:
        print("  nur in JSON: %s" % sorted(set(from_json) - set(from_png)))
        print("  nur in PNG:  %s" % sorted(set(from_png) - set(from_json)))
        ok = False
    if len(from_png) != 50:
        print("FEHLER Palette.png hat %d statt 50 Farben" % len(from_png))
        ok = False
    return ok, set(from_png)


def check_image(path, pal, size=None, max_colors=None, min_pct=100.0):
    """Gibt (ok, Textzeile) zurueck."""
    im = Image.open(path).convert("RGBA")
    px = pixels(im)
    alphas = sorted({p[3] for p in px})
    opaque = [p for p in px if p[3] == 255]
    on = sum(1 for p in opaque if hexof(p) in pal)
    pct = 100.0 * on / len(opaque) if opaque else 0.0
    colors = len({hexof(p) for p in opaque})
    alpha_ok = set(alphas) <= {0, 255}
    size_ok = size is None or im.size == size
    pal_ok = pct >= min_pct
    col_ok = max_colors is None or colors <= max_colors
    ok = alpha_ok and size_ok and pal_ok and col_ok
    off = sorted({hexof(p) for p in opaque if hexof(p) not in pal})
    line = "%-22s %dx%d  Alpha %s  Farben %d  auf Palette %d/%d = %.1f %%  %s" % (
        Path(path).name, im.size[0], im.size[1], alphas, colors, on, len(opaque), pct, "OK" if ok else "FEHLT")
    if not size_ok:
        line += "  (Rahmen soll %dx%d sein)" % size
    if off:
        line += "  ausserhalb: %s" % ", ".join(off[:8])
    return ok, line


def contact_sheet(paths, out, zoom=ZOOM, labels=None):
    imgs = [Image.open(p).convert("RGBA") for p in paths]
    pad, label_h = 8, 14
    w = sum(i.width * zoom for i in imgs) + pad * (len(imgs) + 1)
    h = max(i.height for i in imgs) * zoom + pad * 2 + label_h
    sheet = Image.new("RGBA", (w, h), (0x2b, 0x29, 0x29, 255))  # Palettenfarbe #2b2929 als Grund
    d = ImageDraw.Draw(sheet)
    x = pad
    for k, im in enumerate(imgs):
        big = im.resize((im.width * zoom, im.height * zoom), Image.NEAREST)
        sheet.alpha_composite(big, (x, pad + label_h))
        d.rectangle([x - 1, pad + label_h - 1, x + big.width, pad + label_h + big.height], outline=(0x48, 0x3b, 0x3a, 255))
        d.text((x, pad - 2), (labels[k] if labels else Path(paths[k]).stem)[:18], fill=(0xd3, 0xbf, 0xa9, 255))
        x += big.width + pad
    sheet.save(out)
    print("Kontaktblatt: %s (%dx%d, Zoom %d, nearest)" % (out, sheet.width, sheet.height, zoom))


def main(argv):
    if "--write-palette" in argv:
        PALETTE_JSON.write_text(json.dumps(palette_from_png(), indent=2) + "\n", encoding="utf-8")
        print("geschrieben:", PALETTE_JSON)
        return 0
    if "--sheet" in argv:
        args = list(argv)
        zoom = ZOOM
        if "--zoom" in args:
            k = args.index("--zoom")
            zoom = int(args[k + 1])
            del args[k:k + 2]
        rest = args[args.index("--sheet") + 1:]
        contact_sheet(rest[1:], rest[0], zoom)
        return 0
    ok_pal, pal = check_palette_json()
    if "--image" in argv:
        files = argv[argv.index("--image") + 1:]
        results = [check_image(f, pal, min_pct=95.0) for f in files]
    else:
        results = [check_image(PACK / "Anchors" / n, pal, size=s, min_pct=m) for n, s, m in ANCHORS]
    for _, line in results:
        print(line)
    ok = ok_pal and all(r[0] for r in results)
    if "--image" not in argv and all((PACK / "Anchors" / n).exists() for n, _, _ in ANCHORS):
        contact_sheet([PACK / "Anchors" / n for n, _, _ in ANCHORS], SHEET)
    print("ERGEBNIS: %s" % ("alles in Ordnung" if ok else "mindestens eine Pruefung faellt durch"))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
