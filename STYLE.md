# TombTrail – Grafikstil (Entwurf)

> Stand 2026-11-08, Entwurf des Agenten, noch nicht abgenommen. Gilt für alle Sprites, Kacheln und Platzhalter, die neu
> entstehen. Vor jedem neuen Bild zuerst hier nachsehen, Abweichungen hier eintragen statt im Bild.

## 1. Richtung

TombTrail ist ein rundenbasierter Dungeon-Crawler in der Art von Stoneshard: düstere Fantasy, Dreck und Stein statt
Bonbonfarben, Figuren sind kleine, ernste Menschen und Monster, nichts ist niedlich. Alles ist handgemalte Pixel-Art
mit sichtbaren Pixeln, ohne Weichzeichner und ohne Verläufe.

Vorbilder, an denen sich der Blick orientiert:
- Das Dungeon-Tileset im Projekt (`Assets/Sprites/dungeontiles-extended v1.1`, 0x72 „Dungeon Tileset II“): Böden
  von oben, Wände und Figuren leicht von vorn, 16-Pixel-Raster, gedeckte Palette.
- Stoneshard für Stimmung und Lesbarkeit: dunkle Böden, klare Umrisse, wenige kräftige Akzente (Blut, Gold, Zauber).

## 2. Blickwinkel und Raster

- Ansicht: von oben mit leichter Frontansicht. Böden zeigen die Draufsicht, Wände, Bäume, Häuser und Figuren zeigen
  ihre Vorderseite. Keine Isometrie.
- Ein Spielfeld ist eine Kachel von **16×16 Pixeln** und im Spiel eine Welteinheit groß.
- Licht kommt von **oben links**: helle Kanten oben und links, Schatten unten und rechts.
- Hindernisse (Wände, Bäume, Fels, Häuser) dürfen nach oben über ihre Kachel hinausragen, nie nach unten oder zur
  Seite, sonst verdecken sie Nachbarfelder.

### Größen im Projekt

| Art | Pixel | Pixels per Unit | Hinweis |
|---|---|---|---|
| Kachel (Boden, Wand) | 16×16 | 16 | eine Kachel = ein Feld |
| Figur (Spieler, Bewohner, Gegner) | 17×22, Rahmen 16×16 bei Platzhaltern | 100 | Figuren sind im Spiel 5-fach skaliert, damit sie ein Feld füllen (Erbe aus den ersten Szenen, bleibt vorerst so) |
| Gegenstand (Bodenanzeige, Rucksack) | 16×16, Mehrfeldgegenstände 16×(16·Felder) | 100 | das Spiel passt die Anzeige am Boden selbst ein |
| UI-Element (Herz, Rucksackfeld) | 32×32 | 100 | Canvas rechnet mit 3840×2160 |

Neue Figuren bekommen vorerst denselben Maßstab wie der Spieler (17×22 bei 100 PPU, Skalierung 5), auch wenn das
krumm ist. Der Maßstab wird später in einem eigenen Schritt vereinheitlicht, nicht nebenbei.

## 3. Palette

Grundlage ist die Palette des Dungeon-Tilesets (`dungeontileset-extended-palette.png`, 37 Farben). Lukes eigene
Sprites (`Weopons.png`, `DarkDungeon.png`) nutzen sie schon überwiegend. Neue Bilder nehmen nur diese Farben, UI darf
eigene Farben haben.

| Gruppe | Farben |
|---|---|
| Rot, Rosa, Orange | `#f78697` `#dc4a7b` `#9f294e` `#62232f` `#da4e38` `#c56025` `#ee8e2e` |
| Violett | `#f0b3dd` `#c278d0` `#993970` `#5f2d56` `#8156aa` `#473579` `#5956bd` |
| Blau, Türkis | `#5698cc` `#417089` `#314152` `#72d6ce` `#3c9f9c` `#49a790` |
| Grün | `#97da3f` `#4ba747` `#3d734f` |
| Gelb, Beige, Haut | `#facb3e` `#fdf7ed` `#fccba3` `#d3bfa9` `#aa8d7a` |
| Braun | `#8f4029` `#775c55` `#38262d` |
| Grau, Schwarz | `#483b3a` `#3b3332` `#302c2b` `#2b2929` `#222222` `#0e0c0c` |

Vorschlag für die Außenwelt (gilt für Platzhalter und als Ausgangspunkt für echte Kacheln):

| Material | Grund | Zweiter Ton | Akzent |
|---|---|---|---|
| Gras | `#3d734f` | `#4ba747` | – |
| Weg, Erde | `#775c55` | `#aa8d7a` | – |
| Wasser | `#417089` | `#5698cc` | `#72d6ce` (Glanz) |
| Baum | Krone `#3d734f`, dunkel `#314152` | Stamm `#8f4029` | – |
| Fels, Klippe | `#483b3a` | `#3b3332` | `#775c55` (Kante) |
| Höhlenboden | `#302c2b` | `#2b2929` | – |
| Hauswand | Putz `#d3bfa9` | Balken `#8f4029` | Dach `#62232f` |

Akzente (Blut, Gold, Zauber, Gift) kommen aus Rot, Gelb, Violett und Grün und bleiben selten, damit sie auffallen.

## 4. Umrisse, Schattierung, Alpha

- **Umriss:** Figuren, Gegenstände und Hindernisse haben einen 1 Pixel breiten dunklen Umriss (`#0e0c0c` oder die
  dunkelste Farbe des Materials). Böden haben keinen Umriss, sie laufen nahtlos ineinander.
- **Töne:** höchstens drei Töne je Material (Grund, Licht, Schatten). Kein Pillow-Shading (Schatten rundherum), keine
  Verläufe.
- **Dithering:** nur auf Böden und Wasser, sparsam, nie auf Figuren.
- **Alpha:** nur 0 oder 255. Keine halbtransparenten Pixel, kein Anti-Aliasing an Kanten.
- **Lesbarkeit:** Begehbares ist flach und ruhig, Hindernisse haben Umriss und Höhe. Gegner sind kühl und entsättigt,
  Bewohner warm. Gegenstände am Boden bekommen eine helle Kante, damit sie auf dunklem Grund zu sehen sind.

## 5. Animation

Noch nicht festgelegt. Bis dahin sind alle Sprites stehende Einzelbilder. Wenn Animation kommt: Idle mit 2 bis 4
Bildern, Laufen mit 4 Bildern, höchstens 10 Bilder je Sekunde, alle Bilder im selben Rahmen.

## 6. Dateien und Import

- Quellen entstehen in Aseprite. Entweder liegt die `.aseprite`/`.ase` direkt im Projekt (der Aseprite-Importer ist
  installiert, so arbeitet das Dungeon-Tileset) oder die `.aseprite` liegt neben dem exportierten `.png`.
- Ablage: `Assets/Sprites/<Thema>/`, Kacheln in `Assets/Sprites/Tiles/`, Platzhalter in `Assets/Sprites/Placeholders/`.
  Dateinamen in PascalCase ohne Leerzeichen (`SilverRing.png`, `Traveler.png`).
- Importeinstellungen: Texture Type „Sprite (2D and UI)“, Pixels per Unit wie in der Tabelle oben, Filter Mode
  „Point (no filter)“, Compression „None“, Mip Maps aus. Kacheln als Sprite Mode „Multiple“ mit 16×16-Raster.
- Ein Platzhalter wird ersetzt, indem die Datei überschrieben wird. Die Verknüpfungen im Projekt bleiben erhalten.

## 7. Platzhalter

Platzhalter sind flache Flächen in den Palettenfarben des Materials mit einem einfachen Muster (Tupfer, Streifen),
damit Gras, Weg und Wasser auf einen Blick unterscheidbar sind. Sie halten sich an Abschnitt 4 (Böden ohne Umriss,
Hindernisse mit Umriss) und an die Größen aus Abschnitt 2. Zu jedem Platzhalter gibt es einen Prompt im Vault
(`Doku/TombTrail – Offene Fragen.md`), damit das echte Bild später passt.

Bestand, der (noch) nicht zur Palette passt: `basic asset pack` (Untote, 49 Farben, fremdes Pack) und die UI-Grafiken.
Bleibt so, bis die Figuren ohnehin neu gezeichnet werden.

## 8. Prompt-Vorlage (Englisch, für Bildgeneratoren)

```
Pixel art {tile | character sprite | item icon}, {W}x{H} pixels, transparent background, {subject}, top-down view with
a slight front-facing tilt, muted dark-fantasy palette limited to these colors: {hex list of the material}, light from
the top left, flat shading with at most three tones per material, {1 px dark outline | seamless tile without outline},
no anti-aliasing, no gradients, crisp pixels, in the style of a 16-bit dungeon tileset.
```

Beispiele für die Außenwelt:
- Gras: `Pixel art tile, 16x16 pixels, short dry grass on dark soil with a few lighter blades, seamless tile without outline, colors #3d734f #4ba747 #302c2b, ...`
- Baum: `Pixel art tile, 16x24 pixels, transparent background, a gnarled dark pine seen from the front, round dense crown, short trunk at the bottom center, 1 px dark outline, colors #3d734f #314152 #8f4029 #0e0c0c, ...`
- Skelett: `Pixel art character sprite, 17x22 pixels, transparent background, front-facing idle pose, a brittle skeleton warrior with a rusted blade, hollow eyes, 1 px dark outline, colors #fdf7ed #d3bfa9 #775c55 #0e0c0c, ...`

## 9. Offen (Luke entscheidet)

- Palette so übernehmen oder eine andere (zum Beispiel eine bekannte 32-Farben-Palette)?
- Blickwinkel „oben mit leichter Front“ bestätigen.
- Figuren-Maßstab (17×22 bei 100 PPU, 5-fach) bleibt vorerst, Vereinheitlichung als eigener Schritt?
- Sprache dieser Datei: Deutsch mit englischen Prompts, oder ganz Englisch wie der Code?
