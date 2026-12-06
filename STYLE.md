# TombTrail – Grafikstil (Basis 32×32)

> Stand 2026-11-08 (Abend). Basis ist Lukes Entscheidung vom Abend des 2026-11-08: Kacheln **32×32 Pixel**. Am Morgen
> galt noch 64×64 (Fassung in Git, `6aea67e`); nach den ersten PixelLab-Bildern hat Luke umentschieden, weil nahtlose
> Übergangskacheln (Wang-Sets) im Standardmodus nur bei 16 und 32 px entstehen (1 Generierung, auch im Trial), bei 64 px
> nur im Pro-Modus (25 Generierungen, Tier 1). Gilt für alles, was neu entsteht; vor jedem Bild hier nachsehen,
> Abweichungen hier eintragen statt im Bild. Die Entscheidungen stehen in Abschnitt 9, jede mit Empfehlung; Luke hat die
> Empfehlungen am 2026-11-08 bestätigt, Entscheidung 13 hält den Wechsel fest. Belege zu PixelLab (Werkzeuge, Größen,
> Kosten) liegen im Vault unter `20 Wissen/PixelLab/`.

## 1. Richtung

TombTrail ist ein rundenbasierter Dungeon-Crawler in der Art von Stoneshard: düstere Fantasy, Dreck und Stein statt
Bonbonfarben, Figuren sind kleine, ernste Menschen und Monster, nichts ist niedlich. Alles ist Pixel-Art mit sichtbaren
Pixeln, ohne Weichzeichner und Verläufe. 32 px heißt klare Silhouetten und wenige Farben: ein Auge ist ein Pixel, ein
Gesicht eine Andeutung, Material entsteht aus drei bis vier Tönen und bewussten Pixelclustern, keine verwaisten
Einzelpixel.

Vorbilder: das Dungeon-Tileset im Projekt (`Assets/Sprites/dungeontiles-extended v1.1`, 0x72 „Dungeon Tileset II“) für
Palette, Blickwinkel und Stimmung; sein 16-px-Raster ist nicht mehr Maßstab, aber jeder alte Texel entspricht genau 2×2
neuen. Stoneshard für dunkle Böden, klare Umrisse und wenige kräftige Akzente (Blut, Gold, Zauber).

Einordnung, damit die Erwartung stimmt: Stoneshards Figuren sind laut Entwickler 20×36 px und werden bei 1080p 2-fach
gezeigt (Messung an Store-Screenshots; die Kachel ist nicht dokumentiert, geschätzt 48–52 px). Wir zeigen bei 1080p
ebenfalls 2-fach (Abschnitt 9), das Pixelkorn ist also gleich; unsere Kachel ist mit 32 px kleiner, unsere Figur im
32×32-Rahmen etwa 14×30 px, man sieht mit 30 Feldern Breite etwa anderthalbmal so viel Welt wie in Stoneshard. Einwand
des Agenten, festgehalten: Gegenüber 64 px halbiert sich das Detail je Kachel, Gesichter werden Andeutung; die
Stoneshard-Dichte träfe 48 px. Dafür gibt es Übergänge im Trial und Animation im günstigsten Band. Luke hat 32 gewählt,
PixelLab trägt es im Standardmodus, also 32.

## 2. Blickwinkel und Raster

- Ansicht: von oben mit Frontansicht. Böden zeigen die Draufsicht, Wände, Bäume, Häuser und Figuren Oberseite und
  Vorderseite, Wandoberseiten heller als Wandfronten; keine Isometrie, keine gemischten Projektionen. Unser Winkel ist
  steiler als das klassische 3/4 (PixelLab `low top-down`, ~20°), nämlich PixelLab `high top-down` (~35°), weil die
  Standard-Tilesets nur diesen Winkel zeichnen. Am 64-px-Bewohner geprüft: Gesichter bleiben lesbar; bei 32 px zeigt der
  erste 32-px-Bewohner, wie viel davon übrig ist (Abschnitt 9).
- Ein Spielfeld ist eine Kachel von **32×32 Pixeln** bei **32 Pixels per Unit** und im Spiel eine Welteinheit groß.
  Grid (Cell Size 1), Tile Anchor (0.5/0.5) und die Spiellogik rechnen in Zellen und bleiben unverändert.
- Licht kommt von **oben links**: helle Kanten oben und links, Schatten unten und rechts.
- Rahmen: Die Breite ist ein Kachelvielfaches, die Höhe Kachel plus Überstand in 16-px-Schritten (32, 48, 64).
  Überstand nur nach oben, nie nach unten oder zur Seite. Die Standfläche (Kontaktschatten) liegt auf der
  Rahmenunterkante, der Fuß 1 px darüber. Kein Sprite malt über seinen Rahmen hinaus.
- **Phase 1 (Testszene): alles in 32×32.** Figuren, Gegenstände, Bäume, Fels und Hauswände bleiben in ihrer Kachel.
  Überstehende Sprites (Figuren 32×48, Bäume 32×64) brauchen Y-Sortierung (Renderer2D Transparency Sort Mode Custom
  Axis (0, 1, 0), Sprite Sort Point Pivot, Hindernis-Tilemap auf Mode Individual) und kommen erst nach der Entscheidung
  in Abschnitt 9.
- Proportionen: eine Proportion für alle Humanoiden. Im 32×32-Rahmen 26–30 px Figurenhöhe mit etwa 4 Köpfen (Kopf 6–7
  px), gedrungen wie in Stoneshard. Bei PixelLab stehen die Proportionen im Beschreibungstext („stocky, about four heads
  tall“); der Parameter `proportions` wirkt nur in `create_character mode='standard'`, v3, pro und Pro Flash ignorieren
  ihn oder kennen ihn nicht.

### Größen im Projekt (32er-Raster)

| Art | Pixel | PPU | Skalierung | Pivot (Pixel) | Hinweis |
|---|---|---|---|---|---|
| Kachel (Boden, Wand, Hindernis) | 32×32 | 32 | 1 | Tile Anchor 0.5/0.5 | eine Kachel = ein Feld; ein Wang-Übergangsset sind 16 Kacheln (4×4-Sheet 128×128) |
| Figur (Spieler, Bewohner, Gegner) | 32×32 | 32 | 1 | (16, 16) | Alternative 32×48 für Humanoide siehe Abschnitt 9, dann für alle Humanoiden, nie gemischt |
| Gegenstand (Boden, Rucksack) | 32×32, Mehrfeld 32×(32·Felder) | 32 | 1 | (16, 16) | Bodenmarker skaliert der Code heute auf 0,7 Einheiten (`GameController.CreateGroundItem`); Skalierung 1 erst nach der Änderung aus Abschnitt 9 |
| Hindernis hoch (später) | 32×64 | 32 | 1 | (16, 16) | nur mit Y-Sortierung, nicht in Phase 1 |
| UI (Bestand) | Herz 32×32, EnemyInfoTab 64×64, InteractionLogTab 128×128 | 100 | – | – | Canvas 3840×2160, Match Height; Rucksackzelle 120 + 8 Lücke als flache Farbe ohne Sprite |

Bestand, der ersetzt wird: Spieler 17×22 px (aus `dungeontileset-extended.png`, PPU 100), Traveler 10×16 px (PPU 72,73),
Fledermaus 16×11 px (PPU 100), alle mit Wurzel-Skalierung 5 und Sprite-Versatz y 0,05. Mit dem Ersatz einer Figur:
Skalierung 1, Versatz 0 (oder ein Vielfaches von 1/32 = 0,03125), PPU 32. Sonderfall Bewohner: Die 64-px-Fassung aus dem
Machbarkeitstest (`Assets/Sprites/Characters/Villager.png`, PPU 64, Skalierung 1, Rohdaten unter
`Art/PixelLab/Villager/`) bleibt in `Level1`, bis die 32-px-Fassung erzeugt ist (v3, 2 Generierungen, Freigabe offen);
sie füllt ein Feld, ihr Texel ist halb so groß wie der neue, ein bewusstes Übergangs-Mixel. Großmonster über zwei mal
zwei Felder gibt es erst, wenn die Spiellogik Vierfeld-Belegung kennt (Abschnitt 9).

## 3. Palette

Grundlage ist die Swatch des Dungeon-Tilesets (`dungeontileset-extended-palette.png`, 37 Farben). Das Tileset selbst
nutzt 70 Farben; 36 davon fehlen in der Swatch, darunter eine kühle Rampe für Stahl, Knochen und Untote, drei
Swatch-Farben kommen im Tileset gar nicht vor. Verbindlich (Entscheidung 3, Luke 2026-11-08): die 37 Swatch-Farben, die
kühle Rampe aus dem Tileset und die Erweiterung vom Bewohner (drei Oliv, drei warme Braun), zusammen 50. Sie liegen als
`Art/Palette.png` (10×5 Pixel, einer je Farbe) neben dieser Datei, die Materialrampen für PixelLab in `Art/Ramps/`
(`GrassSoil`, `Villager`, `BoneSteelRust`, `HouseWall`, `Tree`, `Water`, `CaveRock`). UI darf eigene Farben haben. Für
PixelLab: Hex-Liste im Parameter `palette` (nur Pro-Werkzeuge), PNG als `color_image` (pixflux) oder `palette_image`
(reduce_colors); Standard-Tilesets und v3 nehmen keine Palette, dort wirken nur Beschreibung und Nachbearbeitung.

| Gruppe | Farben |
|---|---|
| Rot, Rosa, Orange | `#f78697` `#dc4a7b` `#9f294e` `#62232f` `#da4e38` `#c56025` `#ee8e2e` |
| Violett | `#f0b3dd` `#c278d0` `#993970` `#5f2d56` `#8156aa` `#473579` `#5956bd` |
| Blau, Türkis | `#5698cc` `#417089` `#314152` `#72d6ce` `#3c9f9c` `#49a790` |
| Grün | `#97da3f` `#4ba747` `#3d734f` |
| Gelb, Beige, Haut | `#facb3e` `#fdf7ed` `#fccba3` `#d3bfa9` `#aa8d7a` |
| Braun | `#8f4029` `#775c55` `#38262d` |
| Grau, Schwarz | `#483b3a` `#3b3332` `#302c2b` `#2b2929` `#222222` `#0e0c0c` |
| Kühle Rampe aus dem Tileset (Ergänzung) | `#cae6f5` `#b6cbcf` `#414859` `#38607c` `#2b2f36` `#2a2a3a` `#1f1833` |
| Oliv und Leder vom Bewohner (Erweiterung 2026-11-08) | `#30452f` `#576a3d` `#7c904d` `#4c2a28` `#683d28` `#7d5731` |

Töne je Material bei 32 px: Hauptmaterial einer Figur oder eines Objekts 3 bis 4 inklusive Umrisston, Nebenmaterial
(Stamm, Klinge, Gurt) 2 bis 3, Böden ohne Umriss 3. Grün und Braun haben in der Swatch nur drei Töne; der Schatten kommt
dann aus Blau oder Grau (`#314152`, `#483b3a`). Befund vom 2026-11-08 am 64-px-Bewohner: Die Palette hatte keine Olivtöne
und keine warmen Lederbrauns, eine Reduktion darauf färbte Tuniken blaugrün; seit Entscheidung 3 gehören Oliv
(`#30452f #576a3d #7c904d`, Stoff) und Leder (`#4c2a28 #683d28 #7d5731`, Gurte, Stiefel, Holz) zur Palette, und
v3-Figuren werden mit `reduce_colors` darauf reduziert (Rampe `Villager.png`, 18 Farben).
Fehlt ein Ton, wird die Palette erweitert, nie ein Pixel außerhalb gesetzt. Vorschlag für die Außenwelt (Zuordnung des
Agenten, das erste Set prüft sie):

| Material | Schatten | Grund | Licht | Akzent |
|---|---|---|---|---|
| Gras | `#314152` | `#3d734f` | `#4ba747` | `#97da3f` (einzelne Halme), Erde `#38262d`, Steinchen `#775c55` |
| Weg, Erde | `#38262d` | `#775c55` | `#aa8d7a` | `#d3bfa9` (Steinchen) |
| Wasser | `#314152` | `#417089` | `#5698cc` | `#72d6ce` (Glanz) |
| Baum | Krone `#314152`, Stamm `#38262d` `#62232f` | Krone `#3d734f`, Stamm `#8f4029` | Krone `#4ba747`, Stamm `#775c55` | – |
| Fels, Klippe | `#2b2929` | `#3b3332` | `#483b3a` | Oberseite `#775c55`, heller als die Front |
| Höhlenboden | `#222222` | `#2b2929` | `#3b3332` | `#483b3a` (Kante); drei Töne reichen für ruhige Böden |
| Hauswand | Putz `#aa8d7a`, Balken `#38262d` | Putz `#d3bfa9`, Balken `#8f4029` | Putz `#fdf7ed` | Dach `#62232f`, Licht `#9f294e` |
| Knochen, Stahl | `#314152` `#483b3a` (kühl) | `#d3bfa9` | `#fdf7ed` | Glanz `#b6cbcf`, Rost `#8f4029` |

Kühl heißt: Schattentöne aus Blau und Grau, warme Töne nur im Licht. Akzente (Blut, Gold, Zauber, Gift) kommen aus Rot,
Gelb, Violett und Grün und bleiben selten, damit sie auffallen.

## 4. Umrisse, Schattierung, Alpha

Gegenüber 16 px ändert sich wenig am Prinzip: Umriss bleibt 1 px, Töne wachsen von drei auf drei bis vier, Anti-Aliasing
innerhalb der Form bleibt sparsam (nur an langen Diagonalen und Kurven), Dithering bleibt Bodentextur.

- **Umriss:** 1 Pixel breit, dunkel, aus der Palette (`#0e0c0c` oder dunkelster Materialton), rundum an Figuren,
  Gegenständen und Hindernissen. Selektiver Umriss (zur Lichtseite aufgehellt) nur dort, wo der aufgehellte Ton dunkler
  bleibt als der dunkelste Boden der Szene, also in Höhle und Dungeon (`#222222` bis `#3b3332`); in der Außenwelt auf
  Gras und Weg bleibt der Umriss rundum dunkel. Innenlinien nur bei zu wenig Kontrast (Kopf/Hals, Arm/Rumpf). Kein
  Umriss, wo ein Objekt Boden oder Nachbar berührt, sonst schwebt es. 2 px nicht. Böden haben keinen Umriss.
- **Töne:** wie in Abschnitt 3. Form entsteht durch Cluster und Textur, nicht durch weitere Töne. Kein Pillow-Shading,
  kein Banding (parallel mitlaufende Kanten), keine Verläufe.
- **Dithering:** nur als Textur auf Böden, Wasser, Fels und großen Wandflächen, als 50-%-Schachbrett, nie zufällig, nie
  auf Figuren, Gesichtern, Metall oder Gegenständen. Deckt es mehr als die halbe Fläche, fehlt ein Palettenton.
- **Anti-Aliasing:** innerhalb der Form an langen Kurven und Diagonalen, wo die Palette einen Zwischenton hergibt (Umriss
  zu Fläche bei 4er-Rampen); bei 3er-Rampen bleibt die Kante hart. Sparsam, nie gegen den transparenten Hintergrund.
- **Alpha:** nur 0 oder 255. Keine halbtransparenten Pixel.
- **Lesbarkeit:** Begehbares ist flach und ruhig, Hindernisse haben Umriss und Höhe. Jede Figur muss auf einem
  einzigen Feld als Silhouette erkennbar sein (Test: Sprite schwarz füllen). Kontaktschatten wird eingebacken: flache
  Ellipse 1 bis 2 px hoch unter dem Fuß, nach rechts versetzt, nie unter die Rahmenkante. Wurfschatten von Wänden und
  Klippen liegen nicht im Sprite, sondern als eigene Kacheln auf der Schattenebene, höchstens eine Kachel lang, überall
  gleich lang. Fels und Bodenobjekte teilen Töne mit dem Boden, Figuren nicht. Gegner kühl und entsättigt, Bewohner
  warm. Gegenstände behalten den dunklen Umriss und bekommen innen an Ober- und linker Kante eine 1-px-Lichtkante.

## 5. Animation

Noch nicht festgelegt, bis dahin stehende Einzelbilder. Wenn Animation kommt: Idle mit 2 bis 4 Bildern, Laufen mit 4
bis 6, höchstens 10 Bilder je Sekunde, alle Bilder im selben Rahmen, Fußpunkt fest. PixelLab `animate_character` im
Template-Modus (`breathing-idle` 4, `walking-4-frames` 4, `walking` 6 Bilder) kostet 1 Generierung je Richtung bis zu
einer Leinwand von etwa 92 px und animiert alle Richtungen; 32×32 und 32×48 liegen damit sicher im günstigsten Band.
`mode='v3'` mit eigener Beschreibung kostet ceil(Breite·Höhe·Bilder/65536) je Richtung auf der erzeugten Leinwand, die
wachsen kann, und animiert ohne `directions` nur Süden.

## 6. Dateien und Import

- Quellen: PixelLab liefert PNG oder ZIP (Charakter: `rotations/<richtung>.png`, `animations/…`, `metadata.json`;
  Spritesheet: Sheet-PNG plus Layout-JSON mit `cell_size`, `columns`, Pivot `cell-center`; Tileset: Sheet-PNG plus
  Metadaten mit `bounding_box` je Kachel und `corners` NW/NE/SW/SE). Jedes Bild läuft vor dem Import durch Aseprite
  (Abschnitt 8.4); die `.aseprite` liegt neben dem `.png` oder die `.ase` direkt im Projekt (Importer installiert).
  Rohdaten (ZIP, JSON) nicht unter `Assets/`, sondern unter `Art/PixelLab/<Name>/` im Repo.
- Ablage: Kacheln neu in `Assets/Sprites/Tiles/` (Ordner anlegen), Figuren in `Assets/Sprites/Characters/`,
  Gegenstände in `Assets/Sprites/Items/`, Platzhalter in `Assets/Sprites/Placeholders/` (Kacheln darunter in `Tiles/`).
  Der Bestand liegt verstreut in `Assets/Sprites/`, `Assets/Sprites/TileMaps/` und
  `Assets/Sprites/dungeontiles-extended v1.1/` und zieht beim Ersatz um (`git mv` von PNG und Meta, die GUID bleibt, so
  halten Szene und Tile-Assets ihre Verweise). Dateinamen in PascalCase ohne Leerzeichen (`SilverRing.png`). Tile-Assets
  der Karten liegen in `Assets/Maps/Tiles/`, Legenden in `Assets/Maps/`.
- Import für alles Neue: Texture Type „Sprite (2D and UI)“, Pixels per Unit 32, Filter Mode „Point (no filter)“,
  Compression „None“, Mip Maps aus, Mesh Type „Full Rect“ (dann hängt die Bodenanzeige nicht vom gezeichneten Bereich
  ab), Max Size mindestens Sheet-Größe (2048 reicht für bis zu 4096 Kacheln), Pivot in Pixeln (Pivot Unit Mode Pixels):
  (16, 16) für 32×32, 32×48 und 32×64. Kachel-Sheets als Sprite Mode „Multiple“ mit 32×32-Raster, Figuren-Sheets mit
  der Rahmengröße der Figur, Wang-Sheets nach `bounding_box` schneiden.
- Ersetzt eine 32-px-Datei eine 16-px-Datei, muss die PPU im Import von 16 auf 32 (sonst wird die Kachel 2 Einheiten
  groß). Die Verknüpfungen bleiben beim Überschreiben erhalten.
- Sobald ein Sprite nach oben übersteht (Abschnitt 2): Y-Sortierung einschalten, vorher nicht nötig.
- Bestand gegen diese Regel: Compression „Compressed“ bei `dungeontileset-extended.png`, `Weopons.png`,
  `heart_32x32.png`, `shadowmapSprites.png`, `DarkDungeon.png`, `EnemyInfoTab.png`, `InteractionLogTab.png`,
  `dungeontileset-extended-palette.png` und dem gesamten `basic asset pack` (dort zusätzlich Filter Bilinear oder
  Trilinear). Vor Vergleichsbildern auf „None“ und „Point“ stellen; der `basic asset pack` bleibt ausgenommen, bis er
  ersetzt wird (Abschnitt 7).

## 7. Übergang und Platzhalter

- Alte 16-px-Assets bleiben, bis ihr Ersatz da ist; neue 16-px-Bilder entstehen nicht mehr. Neue Platzhalter sind 32 px
  groß, flache Flächen in den Palettenfarben des Materials mit einfachem Muster (Tupfer, Streifen), nach Abschnitt 4; zu
  jedem gehört ein Prompt im Vault (`Doku/TombTrail – Offene Fragen.md`). Stand: sieben Platzhalterkacheln der
  Open-World-Karte (Gras, Weg, Höhlenboden, Wasser, Fels, Baum, Hauswand) in `Assets/Sprites/Placeholders/Tiles/`.
- Mixels vermeiden: Pixel verschiedener Größe im selben Bild oder derselben Tilemap sind verboten. Neue Sprites haben
  Skalierung 1 und PPU 32, keine krummen Faktoren, auch Verkleinern ist verboten. Mit der Pixel-Perfect-Kamera
  (Abschnitt 9) erscheint ein neuer Texel bei 1080p als 2×2 Bildschirmpixel, ein alter 16-px-Texel als 4×4: Solange alt
  und neu nebeneinander stehen, ist der Dichteunterschied (ein alter Texel = 2×2 neue) sichtbar und bewusst
  vorübergehend; der 64-px-Bewohner (ein Texel = ein Bildschirmpixel) ebenso.
- Zwischenlösungen (beschrieben, nicht beschlossen, Empfehlung B): (B) alte Texturen behalten, Kacheln bei PPU 16, alte
  Figuren auf Skalierung 1 mit PPU geteilt durch 5 (Spieler und Fledermaus 100 → 20, Traveler 72,73 → 14,55); sieht aus
  wie heute, kostet nichts, hält alle Referenzen. (A) alte Kacheln 2-fach Nearest Neighbor hochskalieren (Aseprite
  Sprite Size 200 %, nearest), Import mit PPU 32; rendert identisch, kostet 4-fachen Speicher, neue GUIDs (Tilemaps neu
  malen); mit 32 px deutlich billiger als bei 64, aber die Tilemaps von `Level1` müssten neu gemalt werden. Nie
  bilinear, nie krumm. PixelLabs `/v2/resize` (zeichnet neu, nur REST oder Aseprite-Erweiterung) höchstens an
  Lieblingsstücken testen, sonst neu erzeugen.
- Bestand, der (noch) nicht zur Palette passt: `basic asset pack` (Untote, 49 Farben) und die UI-Grafiken; bleibt, bis
  die Figuren ohnehin neu entstehen.

## 8. Erzeugung mit PixelLab

### 8.1 Werkzeuge je Bildart (MCP-Server `https://api.pixellab.ai/mcp`, Doku `api.pixellab.ai/mcp/docs`, täglich neu erzeugt)

| Bildart | Werkzeug | Größe | Palette als Eingabe | Kosten (Generierungen) |
|---|---|---|---|---|
| Übergang zweier Böden, 16 Wang-Kacheln | `create_topdown_tileset` `mode='standard'` | **16 oder 32 px** (pixen, immer `high top-down`, Rand rund oder `shape_style='square'`); 64 px nur `mode='pro'` (Tier 1+, kein Trial) | keine (Standard lehnt `palette` ab); pro `palette` | **Standard 1**; pro 15 bis 32 px, 25 bei 64 px |
| Einzelkacheln, bis 16 Varianten je Aufruf | `create_tiles_pro` (Tier 1+) | 16–128 px; `tile_view='top-down'` für flache Böden | `palette` | 10 bis 64 px, flache Böden 15 |
| Figur, 8 Richtungen | `create_character` `mode='v3'` | `size` quadratisch 16–256; aus eigener Südreferenz = Referenzmaß | keine, danach `reduce_colors` | 2 bei 16–90 px (also 32); aus Referenz 1 |
| Figur mit Palettenzwang | `create_character_pro_flash` | 16–256 in 4er-Schritten, immer 8 Richtungen | `palette` | 6 bis 88 px |
| Gegenstand, Hindernis, Einzelbild | `create_image_pixflux` | 16–400 px je Seite, Fläche mindestens 32×32 (32×32 geht), Transparenz bis 200×200 | `color_image` (Paletten-PNG) | 1 |
| Reparatur eines Bereichs | `inpaint_image_pro_flash` | Quellbild bis 256 px, Maske reines Schwarz/Weiß | – | 5 bis 96 px längste Seite, 6 bei 100–208 |
| Nachbearbeitung | `reduce_colors`, `correct_pixelart` | zusammen höchstens 512×512 Pixel je Aufruf (256 Frames à 32×32) | `palette_image` | 0,1 je Aufruf |

Parameter: `view` ist der Kamerawinkel (`low top-down`, `high top-down`, `side`) bei Figuren, Objekten, pixflux und dem
Pro-Wang-Tileset; `create_tiles_pro` hat stattdessen `tile_view` für die Kacheldicke. `outline`: `single color black
outline`, `single color outline`, `selective outline`, `lineless`. `shading`: `flat shading` bis `detailed shading`, bei
pixflux zusätzlich `highly detailed shading`. `detail`: `low detail`, `medium detail`, `high detail` (create_character)
beziehungsweise `highly detailed` (pixflux, Tilesets). Pro ignoriert diese weichen Parameter, v3 ignoriert `shading` und
`proportions`. Standard-Tilesets zeichnen immer `high top-down`, nehmen `lower_description` und `upper_description`
(zwei Terrains je Set, Ketten über `lower_base_tile_id`/`upper_base_tile_id`, Standard zeichnet die geteilte Kachel
nahezu, nicht byte-gleich nach) und `transition_size` 0 für flache Übergänge. Größe, Winkel und Palette sind Parameter,
nicht Prompt-Text. `create_character` hat keinen Seed: Eine Serie hält den Look nur über einen Stilanker (`style_image`
bei Pro Flash oder das abgenommene Südbild als v3-Referenz). 4 Richtungen gibt es nur bei v3 mit eigener Referenz oder
im Standardmodus, Pro Flash liefert immer 8.

Welche Teile des Stilpakets (Anker, Textbausteine, Rampen) jedes Werkzeug bekommt: siehe 8.6.

### 8.2 Ablauf

1. Luke richtet den MCP ein: `claude mcp add -s user -t http pixellab https://api.pixellab.ai/mcp -H "Authorization:
   Bearer <Token>"`. Scope `user` oder `local`, nie `project` (das schreibt eine `.mcp.json` ins Repo). Der Token bleibt
   bei Luke, nie in Vault, Git oder dieser Datei; vor jedem Commit prüfen, dass keine `.mcp.json` mit Token im Repo liegt.
   Der Token kommt von pixellab.ai, nicht aus der Anthropic-Konsole; eine laufende Session liest einen neuen Token erst
   im nächsten Chat.
2. Der Agent ruft zuerst `get_balance` auf (Credits, Abo-Generierungen, Status trial/active), vor Pro-Flash-Aufrufen
   `get_pro_flash_capabilities` (kostenlos, exakter Preis).
3. Jeder Prompt geht vor der Erzeugung an Luke: Werkzeug, Parameter, Beschreibung, erwartete Kosten einschließlich
   Nachbearbeitung (`reduce_colors`, `correct_pixelart` je 0,1) und geplanter Animation. Erzeugt wird erst nach seinem Ja,
   Werkzeuge ab 10 Generierungen nur mit ausdrücklicher Kostenbestätigung; was nicht vorgelegt war, wird neu vorgelegt.
4. Der Aufruf liefert eine Job-ID; warten mit `wait_for_jobs` (Timeout unter 60 s) oder dem passenden `get_*`, dann
   Download (ohne Authentifizierung, die UUID ist der Schlüssel). Referenzbilder per URL oder `get_upload_url`, nie als
   großes Inline-Base64. Fehlgeschlagene Jobs kosten nichts, abgebrochene laufende schon. Der Trial führt nur einen Job
   gleichzeitig aus, der zweite Aufruf bekommt 429: nacheinander starten.
5. Nachbearbeitung: `reduce_colors` mit `palette_image` = Materialrampe oder Projektpalette, alle Richtungen oder Frames
   eines Satzes in einem Aufruf (eine gemeinsame Palette, höchstens 512×512 Pixel), bei Bedarf `correct_pixelart`
   (strength 0,1); dann Aseprite (8.4) und Import (6). Befund 2026-11-08 am 64-px-Bewohner (v3): Die 12er-Materialrampe
   färbt die Tunika blaugrün, und auch die 44er-Projektpalette verliert Oliv- und Ledertöne; bis zur Entscheidung über
   eine Erweiterung der Palette (Abschnitt 9) bleiben v3-Figuren roh, `reduce_colors` entfällt.
6. Machbarkeitsnachweis (2026-11-08, noch bei 64 px): Graskachel aus pixflux durchgefallen (runder Erdfleck statt
   Fläche), Bewohner aus v3 gelungen; daraus der Wechsel auf 32 px. Erster Test bei 32 px: ein Wang-Set Gras/Erde im
   Standardmodus (1 Generierung, belegt zugleich, dass Standard-Tilesets im Trial laufen) und der Bewohner neu als v3 mit
   `size` 32 (2). Luke beurteilt beides im Spiel bei Zoom 2, dann kommt die Serie.
   Ergebnis (2026-11-08 spät): Standard-Sets laufen im Trial; „short dry grass on dark soil“ kam braun heraus
   (die Prompt-Automatik liest „dry“ und „soil“ als Erde), „dark green grass“ grün; der Bewohner bei 32 px ist
   lesbar und auf die erweiterte Palette reduziert (14 Farben). Danach Wasser/Gras (gekettet), Höhlenboden/Fels
   (`transition_size` 0,25), Hauswand und Baum erzeugt; die Legende zeigt die Vollkacheln der Sets, die
   Übergangskacheln warten auf die Eckzuordnung (Entscheidung 9, Plan Schritt 8).

### 8.3 Kosten (Plan-Karten pixellab.ai, Stand 2026-11, ohne Gewähr)

Free Trial: 40 schnelle Generierungen, danach 5 langsame je Tag (höchstens 20 gesammelt), keine Kreditkarte, Bilder bis
200×200. Belegt ausgeschlossen: Map-Tools, Pro-Tilesets („not a trial“), Räume, laut Website auch Tiles Pro und Texture.
Der MCP läuft im Trial (`get_balance` am 2026-11-08: trial, 40 Generierungen; nach dem Machbarkeitsnachweis 36,9) und
führt dort nur einen Job gleichzeitig aus (Tier 0); ob Pro-Modi im Trial laufen, zeigt erst ein Testaufruf.
Tier 1 „Pixel Apprentice“ 12 USD/Monat mit 2.000 Generierungen (bis 320×320, Tilesets, Pro-Modi, Räume), Tier 2 „Pixel
Artisan“ 24 USD mit 5.000, Tier 3 „Pixel Architect“ 50 USD mit 10.000; „Some tools use more than one generation per
image.“ 32 px kostet bei Standardmodellen wie 16 px (1 Generierung), Standard-Wang-Sets 1 bei 16 und 32 px. Bei
Pro-Werkzeugen hängt es vom Tool ab: Pro-Figuren (10 bis 85 px) und Pro-Bilder (10 bei 43–64 px) liegen im günstigsten
Band, das Pro-Wang-Tileset kostet 15 bis 32 px und 25 bei 64 px, `create_tiles_pro` 10 bis 64 px und 15 bei flachem
Top-down. Rückerstattung abzüglich Zahlungsgebühren (5 % + 0,50 USD), solange weniger als 50 Generierungen genutzt
sind, Antrag binnen 30 Tagen. Ob ungenutzte Abo-Generierungen verfallen, ist nicht dokumentiert.

### 8.4 Nachbearbeitung in Aseprite (Pflicht vor dem Import)

Sprite > Color Mode > Indexed mit geladener Projektpalette, Alpha hart auf 0 oder 255, verwaiste Pixel und Banding
entfernen, Umriss auf 1 px, Standfläche auf die Rahmenunterkante, Blickwinkel gegen Nachbarbilder prüfen, Pivot in
Pixeln. Nichts skalieren außer ganzzahlig Nearest Neighbor (Abschnitt 7). Fehlt Aseprite, prüft der Agent Alpha,
Farbzahl, Rahmen und Kachelung per Skript und meldet, was offen bleibt.

### 8.5 Prompt-Vorlage (Englisch)

Die festen Textbausteine (CORE, FIGURE, ITEM), Anker und die Checkliste je Aufruf stehen in 8.6; diese Vorlage zeigt die Parameter je Bildart.

```
tool: create_topdown_tileset mode=standard (two terrains) | create_image_pixflux | create_character mode=v3 |
      create_character_pro_flash
size: 32x32 (tile, item, character) | 32x64 (tall obstacle, later), no_background: true | false for floor tiles;
      tile_size 32 for tilesets
view: high top-down (one value for every asset), direction: south
outline: lineless (floors, water, transitions) | single color black outline (characters, items, obstacles);
         selective outline only for dungeon sets
shading: medium shading, detail: medium detail (standard tools only; v3 and pro ignore them)
palette: hex list of the material ramp (pro flash, pro tileset, tiles pro) | color_image = PNG of the material ramp
         (pixflux) | none for v3 and standard tilesets, then reduce_colors with palette_image if the colours drift
description: "{subject}, dark fantasy dungeon crawler, muted earthy colours, light from the top left, crisp pixels,
three to four tones on the main material, no gradients, no dithering on characters, hard transparent edges,
{stocky figure about four heads tall | flat ground texture filling the whole square edge to edge, even coverage,
no border, no vignette, no central object}"
```

Beispiele:
- Gras und Erde (Übergang): `create_topdown_tileset`, `mode` standard, `tile_size` 32, `transition_size` 0,
  `shape_style` round, `detail` medium detail, `shading` medium shading, `lower_description` „dark soil with small
  stones, dark fantasy, muted earthy colours“, `upper_description` „short dry grass with a few lighter blades, dark
  fantasy, muted earthy colours“. 16 Kacheln als 128×128-Sheet, Zuordnung über `corners` (Abschnitt 9, Rule Tile oder
  Dual Grid). Weitere Sets hängen über `lower_base_tile_id` an: Erde → Weg, Gras → Wasser, Höhlenboden → Fels.
- Einzelner Boden ohne Übergang (Höhlenboden, Hauswand): `create_image_pixflux`, 32×32, `no_background` false,
  `outline` lineless, `color_image` = Materialrampe, `init_image` = flacher Platzhalter der Kachel mit
  `init_image_strength` 120, „flat ground texture filling the whole square edge to edge, rough dark cave floor of
  cracked stone and grit, even coverage, no border, no vignette, no central object“. Grund (Test 2026-11-08 bei 64 px):
  Mit „seamless floor tile“ zeichnete pixflux einen runden Erdfleck mit Grasecken, die Palette stimmte. Vorher 3×3 im
  Raster prüfen.
- Baum (Phase 1, in der Kachel): `create_image_pixflux`, 32×32, `no_background` true, `outline` single color black
  outline, `color_image` = Krone und Stamm (`#314152 #3d734f #4ba747 #38262d #62232f #8f4029 #775c55 #0e0c0c`), „a
  gnarled dark pine, three-quarter top-down, crown top and front visible, short trunk at the bottom centre with no outline
  at the ground contact“.
- Skelett: `create_character` mode v3, `size` 32, `view` high top-down, 8 Richtungen, „a brittle skeleton warrior with a
  rusted blade, hollow eye sockets, stocky, about four heads tall, idle pose, 1 px dark outline“ (Hexwerte im Text sind
  nur Hinweis); `reduce_colors` erst nach der Palettenentscheidung, also 2 Generierungen.

### 8.6 Stilpaket (feste Beigabe zu jedem Erzeugungsaufruf)

Das Stilpaket bündelt, was dieser Datei nach 1 bis 4 und 8.1 bis 8.5 ohnehin gilt, und ergänzt vier Ankerbilder, feste
Textbausteine, eine Werkzeug-Tabelle und eine Checkliste. Damit sieht jede neue Grafik aus wie die abgenommenen. Es gilt
für **Neues**; der Bestand (Bram, Tamsin, Wenna, Tallyman, Traveler, Skeleton) bleibt, wie er ist (Entscheidung Luke
2026-12-06: die Palette gilt für Neues). Ablage und Prüfskript: `Art/StylePack/` (siehe dortige `README.md`).

#### Inhalt

| Teil | Quelle | Ort |
|---|---|---|
| Richtung, Winkel, Raster, Umriss, Alpha | Abschnitte 1, 2, 4 | bleibt dort |
| Palette, 50 Farben | `Art/Palette.png` | zusätzlich `Art/StylePack/palette_hex.json` (Array mit 50 Hexwerten, für den Parameter `palette`; das Skript prüft, dass beide gleich sind) |
| Materialrampen | `Art/Ramps/*.png` (7 Stück) | bleiben dort; Rampen für Gegenstände (höchstens 16 Farben) kommen mit der Serie dazu |
| Ankerbilder | siehe unten | `Art/StylePack/Anchors/` |
| Textbausteine, Werkzeug-Tabelle, Checkliste | dieser Abschnitt | hier |
| Ablauf, Kosten, Prompt-Vorlage | 8.2, 8.3, 8.5 | bleiben dort |

#### Ankerbilder (als `style_image`)

Luke hat die PixelLab-Grafik am 2026-12-02 im Editor gespielt („Test lief sehr gut, alle Grafiken gut“); die Anker sind
daraus gewählt. Alle vier liegen als Kopie in `Art/StylePack/Anchors/` (Originale unter `Art/PixelLab/` und
`Assets/Sprites/Items/` bleiben unberührt).

| Anker | Datei | Quelle | Warum |
|---|---|---|---|
| **A1 Figur warm** | `A1_FigureWarm.png` (32×32) | `Art/PixelLab/Bram/rotations/south.png` (Char-ID `38da00d4-3813-447c-8e28-9f9423f50dd0`), Original (Luke 2026-12-06: die Reduktion machte die Haut orange; `palette` erzwingt die Farben) | gedrungen, vier Köpfe, kräftiger Umriss, warme Haut und Leder; dem Ritter am nächsten |
| **A2 Figur kühl** | `A2_FigureCool.png` (32×32) | `Art/PixelLab/Skeleton/rotations/south.png` (Char-ID `0eac39c5-0125-4f75-bc16-e80a3274a688`), per `reduce_colors` auf die Palette gebracht | Stahl, Knochen, entsättigt; für Gegner und die Rüstung des Ritters |
| **A3 Gegenstand klein** | `A3_ItemSmall.png` (32×32) | `Assets/Sprites/Items/Ledger.png` (asset `038a6f06-19af-566f-9e07-6a152f3c4bd1`) | 10 Farben, 100 % Palette, Umriss und Lichtkante, ein Violett-Akzent |
| **A4 Gegenstand lang** | `A4_ItemLong.png` (32×64) | `Assets/Sprites/Items/GuardianBlade.png` (asset `a22186ee-1db3-53cf-b482-4bae6cb530a5`) | 8 Farben, Metall mit Lichtkante; nur für Leinwände ab 32×64 |

Reserve für 32×32-Icons: `Assets/Sprites/Abilities/Brace.png` (asset `2df77817-b712-55b7-a4a1-bdc1f9b6be18`).
Ein `style_image` muss **in** die Ausgabeleinwand passen, ein größeres wird abgelehnt: A4 (32×64) geht nicht für 32×32.
`create_character_pro_flash` und `create_object_pro_flash` nehmen **ein** `style_image`; `create_image_pro_from_style`
nimmt 1 bis 4, die größte Seite bestimmt die quadratische Leinwand (nur 32×32-Anker halten sie bei 32). Ein neues Bild
wird nur nach Lukes Ja Ankerbild.

#### Textbausteine (Englisch)

```
CORE   = "dark fantasy dungeon crawler, muted earthy colours, light from the top left, crisp pixels,
          three to four tones on the main material, 1 px dark outline, no gradients, no dithering,
          hard transparent edges"
FIGURE = "{subject}, stocky, about four heads tall, idle pose, empty hands unless stated, " + CORE
ITEM   = "game item icon of {subject}, centred in the frame, nothing else, no hands, no figure,
          no ground shadow, " + CORE
```

Regeln: Das Motiv steht vorn, kurz (ein Satz). Winkel, Größe, Umriss und Palette sind **Parameter**, nicht Text (8.1).
Die Verbote aus `WRITING.md` gelten auch für Beschreibungen (kein „hero“, „adventurer“; der Spieler ist *pledged
knight*). Kinder kommen nicht vor.

#### Welches Werkzeug bekommt was

| Werkzeug | Textbaustein | Palette | Stilanker | Standard-Parameter | Kosten bei 32 px |
|---|---|---|---|---|---|
| `create_character_pro_flash` | FIGURE | `palette` = 50 Hex (`palette_hex.json`), `max_colors` 16 | `style_image` A1 (Bewohner, Spieler) oder A2 (Gegner) | 32×32, `view` high top-down, `template_id` mannequin, 8 Richtungen | 6 |
| `create_object_pro_flash` | ITEM | `palette` = Rampe, höchstens 16 Farben | `style_image` A3 (32×32) oder A4 (ab 32×64) | `n_directions` 1, `view` side (aufrecht) oder high top-down (flach) | 5 |
| `create_character` v3 | FIGURE | keine; danach `reduce_colors` | keiner (nur für eine neue Fassung derselben Figur: deren Südbild als Referenz, nicht für neue Figuren) | `size` 32, 8 Richtungen, `outline` single color black outline | 2 (+0,1) |
| `create_image_pixflux` | ITEM | `color_image` = Rampe, höchstens 16 Farben | keiner (`init_image` nur für Böden) | 32×32 oder 32×64, `no_background` true, `outline` single color black outline, `view` wie oben | 1 |
| `create_image_pro_from_style` | ITEM als `style_description` | `palette` = Rampe | `style_images` A3 und Brace (beide 32×32, höchstens 4) | `no_background` true | 10 für 64 Kandidaten, nur für ganze Serien gleicher Art |
| `create_topdown_tileset` standard, `create_tiles_pro` | wie 8.5 | Pro: `palette` | keiner | unverändert | 1 / 10 bis 15 |
| `reduce_colors`, `correct_pixelart` | – | `palette_image` = `Art/Palette.png` oder Rampe | – | zusammen höchstens 512×512 je Aufruf | 0,1 |

Bei Gegenständen nie die volle 50er-Palette als Farbvorgabe: Mit ihr scheiterte das Brace-Icon (Figur statt Schild,
verrauscht; `Art/PixelLab/Icon_Brace/metadata.json`). Immer eine Rampe mit höchstens 16 Farben.

#### Checkliste je Aufruf

1. `get_balance` (kostenlos), Kosten des Aufrufs gegen den Stand halten.
2. Bildart in der Tabelle oben suchen, Werkzeug und Zeile übernehmen.
3. Textbaustein füllen (Motiv ein Satz, Englisch, ohne Verbotswörter).
4. Rampe wählen: aus `Art/Ramps/` oder höchstens 16 Farben aus `palette_hex.json`; bei Gegenständen nie die volle Palette.
5. Anker anhängen, Passung prüfen (Anker höchstens so groß wie die Leinwand); Referenzbild per URL oder `get_upload_url`
   (kostenlos), nie als großes Base64.
6. Werkzeug, **alle** Parameter, Beschreibung und Kosten (mit Nachbearbeitung) an Luke; erzeugen erst nach seinem Ja
   (8.2 Punkt 3, ab 10 Generierungen ausdrückliche Kostenbestätigung).
7. Nach dem Download per Skript prüfen: `python -I Art/StylePack/check_stylepack.py --image <Datei>` (Alpha nur 0 oder 255,
   mindestens 95 % der Pixel auf der Palette, sonst `reduce_colors`; Gegenstände höchstens 16 Farben, Figuren höchstens
   24 prüft man an der ausgegebenen Farbzahl); Kontaktblatt mit Zoom 6 neben dem Anker:
   `python -I Art/StylePack/check_stylepack.py --sheet <aus.png> <Anker> <neu> --zoom 6`.
8. `PROMPT.txt` in `Art/PixelLab/<Name>/` (Format wie bei `Ledger`: Werkzeug, Datum, IDs, Parameter, Prompt, Kosten).
9. Import erst nach Lukes Abnahme (6, 8.4).

## 9. Entscheidungen (Luke entscheidet, Empfehlung steht jeweils zuerst)

Abgenommen am 2026-11-08 (Luke: „beim Style gelten deine Empfehlungen“) für die 64-px-Fassung; am Abend Wechsel auf
32×32 (Entscheidung 13), die Empfehlungen zu 1 bis 7, 9, 11 und 12 gelten sinngemäß mit den Zahlen dieser Fassung; 8 ist
vertagt; 10 ist teils geklärt. Umgesetzt für 32 px: 1 (Pixel Perfect Camera in `Level1`, PPU 32, Referenz 960×540), 3
(`Art/Palette.png`), Platzhalterkacheln und Legende der Open-World-Karte.

1. **Kamera und Bildausschnitt.** Empfehlung: Pixel Perfect Camera (im URP 17.4 enthalten) auf die Hauptkamera, Assets
   PPU 32, Referenz 960×540, Crop Frame None, Grid Snapping Pixel Snapping. Ergebnis: 1080p Zoom 2 mit 30×16,9 Feldern
   (eine Kachel ist 64 Bildschirmpixel, Orthographic Size 8,4375, derselbe Ausschnitt, den Luke am 2026-11-08 bei 64 px
   abgenommen hat), 1440p Zoom 2 mit 40×22,5 Feldern (Orthographic Size 11,25), 4K Zoom 4 mit 30×16,9 Feldern. Luke
   spielt auf 1080p; Referenz 960×540 von Luke am 2026-11-08 bestätigt („passt perfekt“). Alternativen waren: Referenz
   1280×720 (1080p Zoom 1, 60×34 Felder, Pixelkorn 1, zu fein) oder StretchFill
   mit RetroAA als Notlösung (weich, verletzt Abschnitt 1 und 7). Ohne die Komponente würde 32-px-Art bei Orthographic
   Size 6 krumm skaliert (2,8125×). Die Komponente regelt seit dem 2026-11-08 die Orthographic Size, der alte Wert 6 gilt
   nur noch ohne sie; Nebelradius 5 füllt bei 1080p 11 von 30 Feldern Breite, Gegner-Sichtweite 10 passt ins Bild.
2. **Figurenrahmen.** Empfehlung 32×32 für alle Figuren (günstigstes Band bei PixelLab, keine Sortierungsänderung).
   Alternative 32×48 für alle Humanoiden (6 Köpfe, Y-Sortierung nötig).
3. **Palette.** Entschieden (Luke, 2026-11-08, „passt perfekt“ zur Empfehlung): 37 Swatch-Farben, die kühle Rampe aus
   dem Tileset und die Erweiterung vom Bewohner, drei Olivtöne (`#30452f #576a3d #7c904d`) und drei warme Brauntöne
   (`#4c2a28 #683d28 #7d5731`), zusammen 50; v3-Figuren werden darauf reduziert. Alternativen waren: nur 37, oder
   Resurrect 64 übernehmen.
4. **Blickwinkel.** Empfehlung `high top-down` für alles (Standard-Tilesets zeichnen nur diesen Winkel). Am 64-px-Bewohner
   geprüft: Gesicht und Haltung lesbar. Der erste 32-px-Bewohner zeigt, ob die Andeutung reicht; sonst `low top-down`
   nur für Figuren, Kacheln bleiben `high top-down` (leichter Bruch, den viele 32-px-Spiele haben).
5. **Umriss.** Empfehlung 1 px einfarbig dunkel überall; selektiver Umriss nur später für Dungeon-Sätze.
6. **Übergang.** Empfehlung Option B (alte Texturen behalten, alte Figuren PPU/5 bei Skalierung 1). Alternativen: A
   (2-fach hochskalieren, mit 32 px günstig, aber Tilemaps neu malen) oder das Dungeon-Set komplett ersetzen.
7. **Gegenstände und UI.** Bodenanzeige ohne die 0,7-Skalierung (Faktor 1, Codeänderung), Mehrfeldgegenstände bekommen
   ein eigenes 32×32-Bodensprite; Rucksackzelle von 120 auf 136 bei Lücke 8 (Icon 128 UI-px = 2× bei 1080p, 4× bei 4K)
   und Fenster breiter als 528 UI-px. Empfehlung vorerst: UI bleibt Nicht-Pixel-Art und darf krumm skalieren; ganzzahlige
   UI (Canvas Constant Pixel Size, Faktor nach Bildschirmhöhe) erst, wenn Icons im Rucksack stören.
8. **Großmonster 2×2 Felder.** Nicht in dieser Phase; braucht Vierfeld-Belegung in der Spiellogik.
9. **Unity-Import der Wang-Ecksets.** Wird mit dem ersten Standard-Set gebraucht: Rule Tile (Unity 2D Tilemap Extras)
   oder Dual-Grid-Skript; PixelLab liefert nur Godot- und Python-Anleitungen, die Metadaten (`corners` je Kachel)
   reichen für die Zuordnung. Legende und `MapSource` gibt es, der Kacheltausch ist ein Tausch in der Legende.
10. **Trial prüfen, bevor geplant wird.** Stand 2026-11-08: `get_balance` meldet `subscription: trial`, nach dem
    Machbarkeitsnachweis 36,9 von 40 Generierungen, 0 USD Guthaben, Tagesbonus 5 (greift erst, wenn die 40 aufgebraucht
    sind, füllt nachts auf bis 20). Der MCP läuft im Trial, ohne Code, ein Job gleichzeitig. `palette` und `max_colors`
    verlangen bei `create_character` und `create_topdown_tileset` den Pro-Modus. Standard-Tilesets (pixen) tragen laut
    Werkzeugdoku keinen Trial-Vorbehalt, nur Pro („not a trial“); der erste Aufruf belegt es. Ob Generierungen verfallen,
    zeigt erst die Zeit.
11. **Spieler-Sprite.** Empfehlung: eigene 32-px-Datei (PPU 32, Compression None) statt weiter aus dem Tileset-PNG.
12. **Sprache dieser Datei.** Deutsch mit englischen Prompts (Empfehlung) oder ganz Englisch wie der Code.
13. **Kachelgröße 32×32 (Luke, 2026-11-08 Abend).** Grund: Wang-Übergangssets im Standardmodus (1 Generierung, Trial)
    gibt es nur bei 16 und 32 px; bei 64 px nur Pro für 25 Generierungen und 12 USD/Monat, und das pixflux-Gras hatte
    gezeigt, dass Einzelbilder keine nahtlosen Böden liefern. Folgen: Kamera-Referenz 960×540 bei PPU 32 (gleicher
    Ausschnitt auf 1080p), Platzhalter und Import auf 32 px, der 64-px-Bewohner bleibt bis zur 32-px-Fassung als
    Übergangs-Mixel, Rahmenstufen 32/48/64, Töne 3 bis 4. Der Agent ist einverstanden; Vorbehalt festgehalten: Detail je
    Kachel halbiert, Gesichter werden Andeutung, die Stoneshard-Dichte träfe 48 px (dort gibt es aber keine
    Standard-Sets). Die 64-px-Fassung dieser Datei steht in Git (`6aea67e`).
