# Stilpaket TombTrail

Feste Beigabe zu jedem PixelLab-Erzeugungsaufruf: Palette, Ankerbilder, Textbausteine, Werkzeug-Tabelle, Checkliste.
Die Regeln stehen in `STYLE.md` **8.6 „Stilpaket“** (dort auch Textbausteine, Werkzeug-Tabelle und Checkliste); diese
Datei listet nur, was in diesem Ordner liegt.

| Datei | Inhalt |
|---|---|
| `palette_hex.json` | 50 Hexwerte aus `Art/Palette.png`, für den Parameter `palette` der Pro-Werkzeuge |
| `Anchors/A1_FigureWarm.png` … `A4_ItemLong.png` | die vier Ankerbilder (`style_image`), Tabelle unten |
| `anchors_contact.png` | Kontaktblatt der vier Anker, Zoom 6, nearest neighbor |
| `check_stylepack.py` | Prüfskript (Pillow), siehe unten |

## Ankertabelle

| Anker | Datei | Rahmen | Farben | Auf Palette | Quelle | PixelLab-IDs |
|---|---|---|---|---|---|---|
| A1 Figur warm | `Anchors/A1_FigureWarm.png` | 32×32 | roh | Original, nicht auf Palette (Luke 2026-12-06) | `Art/PixelLab/Bram/rotations/south.png` | Char `38da00d4-3813-447c-8e28-9f9423f50dd0`; `reduce_colors` Job `fe8d5fdc-9331-4a86-adf4-f71e5153e8dd`, asset `ff387e99-beed-55c1-9392-538e8c319aa4` |
| A2 Figur kühl | `Anchors/A2_FigureCool.png` | 32×32 | 13 | 100 % (reduziert) | `Art/PixelLab/Skeleton/rotations/south.png` | Char `0eac39c5-0125-4f75-bc16-e80a3274a688`; `reduce_colors` Job `abe6710e-0600-42bc-97b1-b9f60a77c63b`, asset `8229b682-a737-5cf5-b3d1-7a2af641b50f` |
| A3 Gegenstand klein | `Anchors/A3_ItemSmall.png` | 32×32 | 10 | 100 % | `Assets/Sprites/Items/Ledger.png` | asset `038a6f06-19af-566f-9e07-6a152f3c4bd1` (Job `6cfd697e-f9a0-460b-ab86-9bfacd2ead3d`) |
| A4 Gegenstand lang | `Anchors/A4_ItemLong.png` | 32×64 | 8 | 100 % | `Assets/Sprites/Items/GuardianBlade.png` | asset `a22186ee-1db3-53cf-b482-4bae6cb530a5` |

Reserve für 32×32-Icons: `Assets/Sprites/Abilities/Brace.png` (asset `2df77817-b712-55b7-a4a1-bdc1f9b6be18`).
Ein `style_image` muss in die Ausgabeleinwand passen: A4 (32×64) nur für Leinwände ab 32×64.

## Reduzierte Anker A1 und A2 (Stand 2026-12-06)

**Entscheidung Luke 2026-12-06:** A1 ist das Original von Bram. Die Reduktion liegt als `Anchors/A1_FigureWarm_reduced.png`
nur zum Vergleich daneben. Grund: orange Haut; Pro Flash erzwingt die Palette ohnehin über `palette`.

Beide entstanden am 2026-12-06 mit `reduce_colors` (`palette_image` = `Art/Palette.png`, ohne Dithering, je 0,1
Generierungen) aus dem Südbild der Figur. Die Originale bleiben unverändert unter `Art/PixelLab/`.

- **A1 (Bram):** Silhouette, Gesicht und Umriss intakt. Die Hautfarbe verschiebt sich von Pfirsich zu fleckigem Orange
  (`#ee8e2e`, `#c56025` an den Armen), der Bart wird bräunlich statt grau. Als Anker brauchbar, Luke sieht Original
  und Reduktion nebeneinander (Plan-Schritt 2).
- **A2 (Skeleton):** Silhouette, Schädel und Waffe intakt; die Kapuze und die Schulterteile werden bläulicher
  (`#38607c`) statt graustahl.

Gilt eine Reduktion für Luke als zu schlecht, wird das Original der Anker (dann nicht auf der Palette; Pro Flash zwingt
die Pixel ohnehin per `palette` auf die Palette).

## Prüfskript

Aus dem Repo-Wurzelordner, Python mit `-I`, Pillow nötig:

```
python -I Art/StylePack/check_stylepack.py                        # Palette-JSON gegen Palette.png, vier Anker prüfen, Kontaktblatt schreiben
python -I Art/StylePack/check_stylepack.py --image a.png b.png    # beliebige PNGs: Alpha, Farbzahl, Anteil auf der Palette (Schwelle 95 %)
python -I Art/StylePack/check_stylepack.py --sheet aus.png a.png b.png --zoom 6   # eigenes Kontaktblatt
python -I Art/StylePack/check_stylepack.py --write-palette        # palette_hex.json aus Art/Palette.png neu erzeugen
```

Exitcode 0 = alles in Ordnung, 1 = eine Prüfung fällt durch.
