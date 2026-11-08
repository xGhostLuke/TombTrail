# TombTrail – Grafikstil (Basis 64×64)

> Stand 2026-11-08, von Luke abgenommen. Basis ist Lukes Entscheidung vom 2026-11-08: Wechsel auf 64×64-Pixel-Kacheln,
> weil PixelLab (pixellab.ai) 64 px nativ erzeugt. Gilt für alles, was neu entsteht; vor jedem Bild hier nachsehen,
> Abweichungen hier eintragen statt im Bild. Die Entscheidungen stehen in Abschnitt 9, jede mit Empfehlung; Luke hat am
> 2026-11-08 die Empfehlungen bestätigt, sie gelten. Belege zu PixelLab (Werkzeuge, Größen, Kosten) liegen im Vault
> unter `20 Wissen/PixelLab/`.

## 1. Richtung

TombTrail ist ein rundenbasierter Dungeon-Crawler in der Art von Stoneshard: düstere Fantasy, Dreck und Stein statt
Bonbonfarben, Figuren sind kleine, ernste Menschen und Monster, nichts ist niedlich. Alles ist Pixel-Art mit sichtbaren
Pixeln, ohne Weichzeichner und Verläufe. 64 px heißt mehr Platz für Material und Mimik, nicht „kleine Fotos“: wenige
Farben, bewusste Pixelcluster, keine verwaisten Einzelpixel.

Vorbilder: das Dungeon-Tileset im Projekt (`Assets/Sprites/dungeontiles-extended v1.1`, 0x72 „Dungeon Tileset II“) für
Palette, Blickwinkel und Stimmung; sein 16-px-Raster ist nicht mehr Maßstab. Stoneshard für dunkle Böden, klare Umrisse
und wenige kräftige Akzente (Blut, Gold, Zauber).

Einordnung, damit die Erwartung stimmt: Stoneshards Figuren sind laut Entwickler 20×36 px und werden bei 1080p 2-fach
gezeigt (Messung an Store-Screenshots; die Kachel ist nicht dokumentiert, geschätzt 48–52 px). Bei 1× ist unser Pixelkorn
halb so groß wie in Stoneshard, bei 2× gleich groß; dafür ist unser Feld bei 2× etwa ein Viertel größer als Stoneshards,
man sieht weniger Welt. Das Korn regelt der Zoom (Abschnitt 9), die Sichtweite die Kachelgröße. Einwand des Agenten,
festgehalten: Die Stoneshard-Dichte wäre mit 48×48 bei 2× genauer getroffen, 64 px ist feiner und kostet je Bild mehr
Arbeit. Luke hat 64 gewählt, PixelLab trägt es, also 64.

## 2. Blickwinkel und Raster

- Ansicht: von oben mit Frontansicht. Böden zeigen die Draufsicht, Wände, Bäume, Häuser und Figuren Oberseite und
  Vorderseite, Wandoberseiten heller als Wandfronten; keine Isometrie, keine gemischten Projektionen. Unser Winkel ist
  steiler als das klassische 3/4 (PixelLab `low top-down`, ~20°), nämlich PixelLab `high top-down` (~35°), weil die
  Standard-Tilesets nur diesen Winkel zeichnen. Das erste Testbild entscheidet, ob Gesichter dabei lesbar bleiben; sonst
  alles auf `low top-down` und Kacheln nur im Pro-Modus (Abschnitt 9).
- Ein Spielfeld ist eine Kachel von **64×64 Pixeln** bei **64 Pixels per Unit** und im Spiel eine Welteinheit groß.
  Grid (Cell Size 1), Tile Anchor (0.5/0.5) und die Spiellogik rechnen in Zellen und bleiben unverändert.
- Licht kommt von **oben links**: helle Kanten oben und links, Schatten unten und rechts.
- Rahmen: Die Breite ist ein Kachelvielfaches, die Höhe Kachel plus Überstand in 32-px-Schritten (64, 96, 128).
  Überstand nur nach oben, nie nach unten oder zur Seite. Die Standfläche (Kontaktschatten) liegt auf der
  Rahmenunterkante, der Fuß 1 bis 2 px darüber. Kein Sprite malt über seinen Rahmen hinaus.
- **Phase 1 (Testszene): alles in 64×64.** Figuren, Gegenstände, Bäume, Fels und Hauswände bleiben in ihrer Kachel.
  Überstehende Sprites (Figuren 64×96, Bäume 64×128) brauchen Y-Sortierung (Renderer2D Transparency Sort Mode Custom
  Axis (0, 1, 0), Sprite Sort Point Pivot, Hindernis-Tilemap auf Mode Individual) und kommen erst nach der Entscheidung
  in Abschnitt 9.
- Proportionen: eine Proportion für alle Humanoiden. Im 64×64-Rahmen 52–58 px Figurenhöhe mit etwa 4 Köpfen (Kopf 13–14
  px), gedrungen wie in Stoneshard. Bei PixelLab stehen die Proportionen im Beschreibungstext („stocky, about four heads
  tall“); der Parameter `proportions` wirkt nur in `create_character mode='standard'`, v3, pro und Pro Flash ignorieren
  ihn oder kennen ihn nicht.

### Größen im Projekt (64er-Raster)

| Art | Pixel | PPU | Skalierung | Pivot (Pixel) | Hinweis |
|---|---|---|---|---|---|
| Kachel (Boden, Wand, Hindernis) | 64×64 | 64 | 1 | Tile Anchor 0.5/0.5 | eine Kachel = ein Feld; ein Wang-Übergangsset sind 16 Kacheln |
| Figur (Spieler, Bewohner, Gegner) | 64×64 | 64 | 1 | (32, 32) | Alternative 64×96 für Humanoide siehe Abschnitt 9, dann für alle Humanoiden, nie gemischt |
| Gegenstand (Boden, Rucksack) | 64×64, Mehrfeld 64×(64·Felder) | 64 | 1 | (32, 32) | Bodenmarker skaliert der Code heute auf 0,7 Einheiten (`GameController.CreateGroundItem`); Skalierung 1 erst nach der Änderung aus Abschnitt 9 |
| Hindernis hoch (später) | 64×128 | 64 | 1 | (32, 32) | nur mit Y-Sortierung, nicht in Phase 1 |
| UI (Bestand) | Herz 32×32, EnemyInfoTab 64×64, InteractionLogTab 128×128 | 100 | – | – | Canvas 3840×2160, Match Height; Rucksackzelle 120 + 8 Lücke als flache Farbe ohne Sprite |

Bestand, der ersetzt wird: Spieler 17×22 px (aus `dungeontileset-extended.png`, PPU 100), Villager und Traveler 10×16 px
(PPU 72,73), Fledermaus 16×11 px (PPU 100), alle mit Wurzel-Skalierung 5 und Sprite-Versatz y 0,05. Mit dem Ersatz einer
Figur: Skalierung 1, Versatz 0 (oder ein Vielfaches von 1/64 = 0,015625), PPU 64. Großmonster über zwei mal zwei Felder
gibt es erst, wenn die Spiellogik Vierfeld-Belegung kennt (Abschnitt 9).

## 3. Palette

Grundlage ist die Swatch des Dungeon-Tilesets (`dungeontileset-extended-palette.png`, 37 Farben). Das Tileset selbst
nutzt 70 Farben; 36 davon fehlen in der Swatch, darunter eine kühle Rampe für Stahl, Knochen und Untote, drei
Swatch-Farben kommen im Tileset gar nicht vor. Verbindlich bis zur Entscheidung in Abschnitt 9: die 37 Swatch-Farben plus
diese kühle Rampe, zusammen 44. Sie liegen als `Art/Palette.png` (11×4 Pixel, einer je Farbe) neben dieser Datei, die
Materialrampen für PixelLab in `Art/Ramps/` (`GrassSoil`, `Villager`, `BoneSteelRust`). UI darf eigene Farben haben. Für
PixelLab: Hex-Liste im Parameter `palette`, PNG als `color_image` (pixflux) oder `palette_image` (reduce_colors).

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

Töne je Material: Hauptmaterial einer Figur oder eines Objekts 4 bis 5 inklusive Umrisston, Nebenmaterial (Stamm,
Klinge, Gurt) mindestens 3, Böden ohne Umriss 3 bis 4. Grün und Braun haben in der Swatch nur drei Töne; der Schatten
kommt dann aus Blau oder Grau (`#314152`, `#483b3a`). Fehlt trotzdem ein Ton, wird die Palette erweitert (Abschnitt 9),
nie ein Pixel außerhalb gesetzt. Vorschlag für die Außenwelt (Zuordnung des Agenten, das erste Bild prüft sie):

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

Gegenüber 16 px ändert sich der Grad, nicht das Prinzip: Umriss bleibt 1 px, Töne wachsen von drei auf vier bis fünf,
Anti-Aliasing innerhalb der Form wird von verboten zu Pflicht, Dithering bleibt Bodentextur.

- **Umriss:** 1 Pixel breit, dunkel, aus der Palette (`#0e0c0c` oder dunkelster Materialton), rundum an Figuren,
  Gegenständen und Hindernissen. Selektiver Umriss (zur Lichtseite aufgehellt) nur dort, wo der aufgehellte Ton dunkler
  bleibt als der dunkelste Boden der Szene, also in Höhle und Dungeon (`#222222` bis `#3b3332`); in der Außenwelt auf
  Gras und Weg bleibt der Umriss rundum dunkel. Innenlinien nur bei zu wenig Kontrast (Kopf/Hals, Arm/Rumpf). Kein
  Umriss, wo ein Objekt Boden oder Nachbar berührt, sonst schwebt es. 2 px nicht. Böden haben keinen Umriss.
- **Töne:** wie in Abschnitt 3. Form entsteht durch Cluster und Textur, nicht durch weitere Töne. Kein Pillow-Shading,
  kein Banding (parallel mitlaufende Kanten), keine Verläufe.
- **Dithering:** nur als Textur auf Böden, Wasser, Fels und großen Wandflächen, als 50-%-Schachbrett, nie zufällig, nie
  auf Figuren, Gesichtern, Metall oder Gegenständen. Deckt es mehr als die halbe Fläche, fehlt ein Palettenton.
- **Anti-Aliasing:** innerhalb der Form an Kurven und Diagonalen Pflicht, wo die Palette einen Zwischenton hergibt
  (Umriss zu Fläche, 4er- und 5er-Rampen); bei 3er-Rampen bleibt die Kante hart, bis die Palette erweitert ist. Sparsam,
  nie gegen den transparenten Hintergrund.
- **Alpha:** nur 0 oder 255. Keine halbtransparenten Pixel.
- **Lesbarkeit:** Begehbares ist flach und ruhig, Hindernisse haben Umriss und Höhe. Jede Figur muss auf einem
  einzigen Feld als Silhouette erkennbar sein (Test: Sprite schwarz füllen). Kontaktschatten wird eingebacken: flache
  Ellipse 2 bis 3 px hoch unter dem Fuß, nach rechts versetzt, nie unter die Rahmenkante. Wurfschatten von Wänden und
  Klippen liegen nicht im Sprite, sondern als eigene Kacheln auf der Schattenebene, höchstens eine Kachel lang, überall
  gleich lang. Fels und Bodenobjekte teilen Töne mit dem Boden, Figuren nicht. Gegner kühl und entsättigt, Bewohner
  warm. Gegenstände behalten den dunklen Umriss und bekommen innen an Ober- und linker Kante eine 1-px-Lichtkante.

## 5. Animation

Noch nicht festgelegt, bis dahin stehende Einzelbilder. Wenn Animation kommt: Idle mit 2 bis 4 Bildern, Laufen mit 4
bis 6, höchstens 10 Bilder je Sekunde, alle Bilder im selben Rahmen, Fußpunkt fest. PixelLab `animate_character` im
Template-Modus (`breathing-idle` 4, `walking-4-frames` 4, `walking` 6 Bilder) kostet 1 Generierung je Richtung bis zu
einer Leinwand von etwa 92 px und animiert alle Richtungen; 64×64 bleibt damit sicher im günstigsten Band, 64×96
vielleicht nicht (Quittung lesen). `mode='v3'` mit eigener Beschreibung kostet ceil(Breite·Höhe·Bilder/65536) je
Richtung auf der erzeugten Leinwand, die wachsen kann, und animiert ohne `directions` nur Süden.

## 6. Dateien und Import

- Quellen: PixelLab liefert PNG oder ZIP (Charakter: `rotations/<richtung>.png`, `animations/…`, `metadata.json`;
  Spritesheet: Sheet-PNG plus Layout-JSON mit `cell_size`, `columns`, Pivot `cell-center`; Tileset: Sheet-PNG plus
  Metadaten mit `bounding_box` je Kachel und `corners` NW/NE/SW/SE). Jedes Bild läuft vor dem Import durch Aseprite
  (Abschnitt 8.4); die `.aseprite` liegt neben dem `.png` oder die `.ase` direkt im Projekt (Importer installiert).
  Rohdaten (ZIP, JSON) nicht unter `Assets/`, sondern unter `Art/PixelLab/` im Repo.
- Ablage: Kacheln neu in `Assets/Sprites/Tiles/` (Ordner anlegen), Figuren in `Assets/Sprites/Characters/`,
  Gegenstände in `Assets/Sprites/Items/`, Platzhalter in `Assets/Sprites/Placeholders/`. Der Bestand liegt verstreut in
  `Assets/Sprites/`, `Assets/Sprites/TileMaps/` und `Assets/Sprites/dungeontiles-extended v1.1/` und zieht beim Ersatz
  um. Dateinamen in PascalCase ohne Leerzeichen (`SilverRing.png`).
- Import für alles Neue: Texture Type „Sprite (2D and UI)“, Pixels per Unit 64, Filter Mode „Point (no filter)“,
  Compression „None“, Mip Maps aus, Mesh Type „Full Rect“ (dann hängt die Bodenanzeige nicht vom gezeichneten Bereich
  ab), Max Size mindestens Sheet-Größe (2048 reicht für bis zu 1024 Kacheln), Pivot in Pixeln (Pivot Unit Mode Pixels):
  (32, 32) für 64×64, 64×96 und 64×128. Kachel-Sheets als Sprite Mode „Multiple“ mit 64×64-Raster, Figuren-Sheets mit
  der Rahmengröße der Figur, Wang-Sheets nach `bounding_box` schneiden.
- Ersetzt eine 64-px-Datei eine 16-px-Datei, muss die PPU im Import von 16 auf 64 (sonst wird die Kachel 4 Einheiten
  groß). Die Verknüpfungen bleiben beim Überschreiben erhalten.
- Sobald ein Sprite nach oben übersteht (Abschnitt 2): Y-Sortierung einschalten, vorher nicht nötig.
- Bestand gegen diese Regel: Compression „Compressed“ bei `dungeontileset-extended.png`, `Weopons.png`,
  `heart_32x32.png`, `shadowmapSprites.png`, `DarkDungeon.png`, `EnemyInfoTab.png`, `InteractionLogTab.png`,
  `dungeontileset-extended-palette.png` und dem gesamten `basic asset pack` (dort zusätzlich Filter Bilinear oder
  Trilinear). Vor Vergleichsbildern auf „None“ und „Point“ stellen; der `basic asset pack` bleibt ausgenommen, bis er
  ersetzt wird (Abschnitt 7).

## 7. Übergang und Platzhalter

- Alte 16-px-Assets bleiben, bis ihr Ersatz da ist; neue 16-px-Bilder entstehen nicht mehr. Neue Platzhalter sind 64 px
  groß, flache Flächen in den Palettenfarben des Materials mit einfachem Muster (Tupfer, Streifen), nach Abschnitt 4; zu
  jedem gehört ein Prompt im Vault (`Doku/TombTrail – Offene Fragen.md`).
- Mixels vermeiden: Pixel verschiedener Größe im selben Bild oder derselben Tilemap sind verboten. Neue Sprites haben
  Skalierung 1 und PPU 64, keine krummen Faktoren (heute 5,625× bei 1080p, 7,5× bei 1440p, 11,25× bei 4K zwischen
  Kachel und Bildschirm, 1,25× zwischen Figur und Kachel), auch Verkleinern ist verboten. Solange alt und neu
  nebeneinander stehen, ist der Dichteunterschied (ein alter Texel = 4×4 neue) sichtbar und bewusst vorübergehend.
- Zwischenlösungen (beschrieben, nicht beschlossen, Empfehlung B): (B) alte Texturen behalten, Kacheln bei PPU 16, alte
  Figuren auf Skalierung 1 mit PPU geteilt durch 5 (Spieler und Fledermaus 100 → 20, Villager und Traveler 72,73 →
  14,55); sieht aus wie heute, kostet nichts, hält alle Referenzen. (A) alte Kacheln 4-fach Nearest Neighbor
  hochskalieren (Aseprite Sprite Size 400 %, nearest), Import mit PPU 64; rendert identisch, kostet 16-fachen Speicher,
  Max Size 4096, neue GUIDs (Tilemaps neu malen). Nie bilinear, nie krumm. PixelLabs `/v2/resize` (zeichnet neu, nur
  REST oder Aseprite-Erweiterung) höchstens an Lieblingsstücken testen, sonst neu erzeugen.
- Bestand, der (noch) nicht zur Palette passt: `basic asset pack` (Untote, 49 Farben) und die UI-Grafiken; bleibt, bis
  die Figuren ohnehin neu entstehen.

## 8. Erzeugung mit PixelLab

### 8.1 Werkzeuge je Bildart (MCP-Server `https://api.pixellab.ai/mcp`, Doku `api.pixellab.ai/mcp/docs`, täglich neu erzeugt)

| Bildart | Werkzeug | Größe | Palette als Eingabe | Kosten (Generierungen) |
|---|---|---|---|---|
| Übergang zweier Böden, 16 Wang-Kacheln | `create_topdown_tileset` | Standard 16/32 px; **64 px nur `mode='pro'`** (Tier 1+, kein Trial) | nur pro (`palette`) | Standard 1; pro 25 bei 64 px |
| Einzelkacheln, bis 16 Varianten je Aufruf | `create_tiles_pro` (Tier 1+) | 16–128 px; `tile_view='top-down'` für flache Böden | `palette` | 10 bei 64 px, flache Böden 15 |
| Figur, 8 Richtungen | `create_character` `mode='v3'` | `size` quadratisch 16–256; aus eigener Südreferenz = Referenzmaß | keine, danach `reduce_colors` | 2 bei 64 px; aus Referenz 1 |
| Figur mit Palettenzwang | `create_character_pro_flash` | 16–256 in 4er-Schritten, immer 8 Richtungen | `palette` | 6 bei 64 px |
| Gegenstand, Hindernis, Einzelbild | `create_image_pixflux` | 16–400 px je Seite, Fläche mindestens 32×32, Transparenz bis 200×200 | `color_image` (Paletten-PNG) | 1 |
| Reparatur eines Bereichs | `inpaint_image_pro_flash` | Quellbild bis 256 px, Maske reines Schwarz/Weiß | – | 5 bis 96 px längste Seite, 6 bei 100–208 |
| Nachbearbeitung | `reduce_colors`, `correct_pixelart` | zusammen höchstens 512×512 Pixel je Aufruf (64 Frames à 64×64) | `palette_image` | 0,1 je Aufruf |

Parameter: `view` ist der Kamerawinkel (`low top-down`, `high top-down`, `side`) bei Figuren, Objekten, pixflux und dem
Pro-Wang-Tileset; `create_tiles_pro` hat stattdessen `tile_view` für die Kacheldicke. `outline`: `single color black
outline`, `single color outline`, `selective outline`, `lineless`. `shading`: `flat shading` bis `detailed shading`, bei
pixflux zusätzlich `highly detailed shading`. `detail`: `low detail`, `medium detail`, `high detail` (create_character)
beziehungsweise `highly detailed` (pixflux, Tilesets). Pro ignoriert diese weichen Parameter, v3 ignoriert `shading` und
`proportions`. Standard-Tilesets zeichnen immer `high top-down`. Größe, Winkel und Palette sind Parameter, nicht
Prompt-Text. `create_character` hat keinen Seed: Eine Serie hält den Look nur über einen Stilanker (`style_image` bei
Pro Flash oder das abgenommene Südbild als v3-Referenz). 4 Richtungen gibt es nur bei v3 mit eigener Referenz oder im
Standardmodus, Pro Flash liefert immer 8.

### 8.2 Ablauf

1. Luke richtet den MCP ein: `claude mcp add -s user -t http pixellab https://api.pixellab.ai/mcp -H "Authorization:
   Bearer <Token>"`. Scope `user` oder `local`, nie `project` (das schreibt eine `.mcp.json` ins Repo). Der Token bleibt
   bei Luke, nie in Vault, Git oder dieser Datei; vor jedem Commit prüfen, dass keine `.mcp.json` mit Token im Repo liegt.
2. Der Agent ruft zuerst `get_balance` auf (Credits, Abo-Generierungen, Status trial/active), vor Pro-Flash-Aufrufen
   `get_pro_flash_capabilities` (kostenlos, exakter Preis).
3. Jeder Prompt geht vor der Erzeugung an Luke: Werkzeug, Parameter, Beschreibung, erwartete Kosten einschließlich
   Nachbearbeitung (`reduce_colors`, `correct_pixelart` je 0,1) und geplanter Animation. Erzeugt wird erst nach seinem Ja,
   Werkzeuge ab 10 Generierungen nur mit ausdrücklicher Kostenbestätigung; was nicht vorgelegt war, wird neu vorgelegt.
4. Der Aufruf liefert eine Job-ID; warten mit `wait_for_jobs` (Timeout unter 60 s) oder dem passenden `get_*`, dann
   Download (ohne Authentifizierung, die UUID ist der Schlüssel). Referenzbilder per URL oder `get_upload_url`, nie als
   großes Inline-Base64. Fehlgeschlagene Jobs kosten nichts, abgebrochene laufende schon.
5. Nachbearbeitung: `reduce_colors` mit `palette_image` = Materialrampe oder Projektpalette, alle Richtungen oder Frames
   eines Satzes in einem Aufruf (eine gemeinsame Palette, höchstens 512×512 Pixel), bei Bedarf `correct_pixelart`
   (strength 0,1); dann Aseprite (8.4) und Import (6). Befund 2026-11-08 am Bewohner (v3): Die 12er-Materialrampe
   färbt die Tunika blaugrün, und auch die 44er-Projektpalette verliert Oliv- und Ledertöne; bis zur Entscheidung über
   eine Erweiterung der Palette (Abschnitt 3, Offene Fragen im Vault) bleiben v3-Figuren roh, `reduce_colors` entfällt.
6. Mit dem Trial erst ein Machbarkeitsnachweis: eine Graskachel (pixflux, 1) und eine Figur (v3, 2 + 0,1). Luke
   beurteilt Lesbarkeit und Winkel im Spiel bei ganzzahligem Zoom, dann kommt die Serie. 64-px-Übergangskacheln erst mit
   Tier 1.

### 8.3 Kosten (Plan-Karten pixellab.ai, Stand 2026-11, ohne Gewähr)

Free Trial: 40 schnelle Generierungen, danach 5 langsame je Tag (höchstens 20 gesammelt), keine Kreditkarte, Bilder bis
200×200. Belegt ausgeschlossen: Map-Tools, Pro-Tilesets („not a trial“), Räume, laut Website auch Tiles Pro und Texture.
Der MCP läuft im Trial (`get_balance` am 2026-11-08: trial, 40 Generierungen) und führt dort nur einen Job gleichzeitig
aus (Tier 0, der zweite Aufruf bekommt 429); ob Pro-Modi im Trial laufen, zeigt erst ein Testaufruf.
Tier 1 „Pixel Apprentice“ 12 USD/Monat mit 2.000 Generierungen (bis 320×320, Tilesets, Pro-Modi, Räume), Tier 2 „Pixel
Artisan“ 24 USD mit 5.000, Tier 3 „Pixel Architect“ 50 USD mit 10.000; „Some tools use more than one generation per
image.“ 64 px kostet bei Standardmodellen wie 16 px (1 Generierung). Bei Pro-Werkzeugen hängt es vom Tool ab: Pro-Figuren
(10 bis 85 px) und Pro-Bilder (10 bei 43–64 px) liegen im günstigsten Band, das 64-px-Wang-Tileset im teuersten (25
statt 15 bis 32 px), `create_tiles_pro` 10 bei 64 px und 15 bei flachem Top-down. Rückerstattung abzüglich
Zahlungsgebühren (5 % + 0,50 USD), solange weniger als 50 Generierungen genutzt sind, Antrag binnen 30 Tagen. Ob
ungenutzte Abo-Generierungen verfallen, ist nicht dokumentiert.

### 8.4 Nachbearbeitung in Aseprite (Pflicht vor dem Import)

Sprite > Color Mode > Indexed mit geladener Projektpalette, Alpha hart auf 0 oder 255, verwaiste Pixel und Banding
entfernen, Umriss auf 1 px, Standfläche auf die Rahmenunterkante, Blickwinkel gegen Nachbarbilder prüfen, Pivot in
Pixeln. Nichts skalieren außer ganzzahlig Nearest Neighbor (Abschnitt 7).

### 8.5 Prompt-Vorlage (Englisch)

```
tool: create_image_pixflux | create_character mode=v3 | create_character_pro_flash | create_topdown_tileset mode=pro
size: 64x64 (tile, item, character) | 64x128 (tall obstacle, later), no_background: true | false for floor tiles
view: high top-down (one value for every asset), direction: south
outline: lineless (floors, water, transitions) | single color black outline (characters, items, obstacles);
         selective outline only for dungeon sets
shading: medium shading, detail: medium detail (standard tools only; v3 and pro ignore them)
palette: hex list of the material ramp (pro flash, pro tileset, tiles pro) | color_image = PNG of the material ramp
         (pixflux) | none for v3, then reduce_colors with palette_image
description: "{subject}, dark fantasy dungeon crawler, muted earthy colours, light from the top left, crisp pixels,
four to five tones on the main material, no gradients, no dithering on characters, hard transparent edges,
{stocky figure about four heads tall | flat ground texture filling the whole square edge to edge, even coverage,
no border, no vignette, no central object}"
```

Beispiele:
- Gras: `create_image_pixflux`, 64×64, `no_background` false, `outline` lineless, `color_image` = Rampe Gras und Erde
  (`#314152 #3d734f #4ba747 #97da3f #38262d #775c55`), `init_image` = flacher Platzhalter der Kachel mit
  `init_image_strength` 120, „flat ground texture filling the whole square edge to edge, short dry grass on dark soil, a
  few lighter blades and small stones, even coverage, no border, no vignette, no central object“. Grund (Test
  2026-11-08): Mit „seamless floor tile“ zeichnete pixflux einen runden Erdfleck mit Grasecken, die Palette stimmte.
  Nahtlos garantiert nur das Wang-Set; pixflux-Kacheln vorher 3×3 im Raster prüfen.
- Baum (Phase 1, in der Kachel): `create_image_pixflux`, 64×64, `no_background` true, `outline` single color black
  outline, `color_image` = Krone und Stamm (`#314152 #3d734f #4ba747 #38262d #62232f #8f4029 #775c55 #0e0c0c`), „a
  gnarled dark pine, three-quarter top-down, crown top and front visible, short trunk at the bottom centre with no outline
  at the ground contact“.
- Skelett: `create_character` mode v3, `size` 64, `view` high top-down, 8 Richtungen, „a brittle skeleton warrior with a
  rusted blade, hollow eye sockets, stocky, about four heads tall, idle pose, 1 px dark outline“ (Hexwerte im Text sind
  nur Hinweis); danach `reduce_colors` mit `palette_image` Knochen, Stahl, Rost (`#fdf7ed #d3bfa9 #483b3a #314152
  #b6cbcf #2b2929 #3b3332 #775c55 #8f4029 #0e0c0c`), zusammen 2 + 0,1 Generierungen.

## 9. Entscheidungen (Luke entscheidet, Empfehlung steht jeweils zuerst)

Abgenommen am 2026-11-08 (Luke: „beim Style gelten deine Empfehlungen“): Die Empfehlungen zu 1 bis 7, 9, 11 und 12
gelten; 8 ist vertagt; 10 ist teils geklärt (der MCP läuft im Trial, 40 Generierungen, siehe dort). Umgesetzt: 1 (Pixel
Perfect Camera in `Level1`, Bildausschnitt von Luke abgenommen) und 3 (`Art/Palette.png`).

1. **Kamera und Bildausschnitt.** Empfehlung: Pixel Perfect Camera (im URP 17.4 enthalten) auf die Hauptkamera, Assets
   PPU 64, Referenz 1280×720, Crop Frame None, Grid Snapping Pixel Snapping. Ergebnis: 1080p Zoom 1 mit 30×16,9
   Feldern (eine Kachel ist 64 Bildschirmpixel statt heute 90), 1440p Zoom 2 und 4K Zoom 3 mit 20×11,25 Feldern.
   Alternativen: Referenz 960×540 (1080p Zoom 2, nur 15×8,4 Felder, kaum mehr als der Nebelradius 5), StretchFill mit
   RetroAA als Notlösung (1,5×, weich, verletzt Abschnitt 1 und 7). Ohne Änderung wird 64-px-Art bei 1080p 1,406×
   skaliert, Pixel springen zwischen 1 und 2 Bildschirmpixeln, das sieht schlechter aus als heute. Danach Nebelradius 5
   und Gegner-Sichtweite 10 prüfen. Gesetzt am 2026-11-08 in `Level1`; die Komponente regelt seitdem die Orthographic
   Size, der alte Wert 6 gilt nur noch ohne sie. Bei 1080p ist der Sichtkreis des Nebels 11 Felder breit in einem Fenster
   von 30×17 Feldern. Luke hat den Ausschnitt am 2026-11-08 abgenommen und würde sogar weiter rauszoomen. Grenze: Bei
   1080p ist Zoom 1 die Untergrenze, darunter würden Pixel verschluckt; mehr Welt gäbe es nur mit kleineren Kacheln oder
   auf 1440p, wenn die Referenz auf 1920×1080 steht (dann 40×22,5 Felder bei Zoom 1, 4K zeigt 30×17 bei Zoom 2, 1080p
   bleibt gleich). Offen, bis Luke sagt, auf welcher Auflösung er spielt.
2. **Figurenrahmen.** Empfehlung 64×64 für alle Figuren (nativ bei PixelLab, Animation im günstigsten Band, keine
   Sortierungsänderung). Alternative 64×96 für alle Humanoiden (6 Köpfe, Y-Sortierung nötig, Animationskosten unklar).
3. **Palette.** Empfehlung: 37 Swatch-Farben plus die kühle Rampe aus dem Tileset (44). Alternativen: nur 37, oder
   Resurrect 64 übernehmen. Entscheidung vor der ersten Serie, weil Prompts und `palette_image` davon abhängen.
4. **Blickwinkel.** Empfehlung `high top-down` für alles; das Machbarkeitsbild prüft, ob Gesichter lesbar bleiben.
   Sonst `low top-down`, dann Kacheln nur im Pro-Modus. Geprüft am 2026-11-08 am Bewohner (v3, 64 px): Gesicht und
   Haltung lesbar, der Winkel bleibt.
5. **Umriss.** Empfehlung 1 px einfarbig dunkel überall; selektiver Umriss nur später für Dungeon-Sätze.
6. **Übergang.** Empfehlung Option B (alte Texturen behalten, alte Figuren PPU/5 bei Skalierung 1). Alternativen: A
   (4-fach hochskalieren) oder das Dungeon-Set komplett ersetzen.
7. **Gegenstände und UI.** Bodenanzeige ohne die 0,7-Skalierung (Faktor 1, Codeänderung), Mehrfeldgegenstände bekommen
   ein eigenes 64×64-Bodensprite; Rucksackzelle von 120 auf 136 bei Lücke 8 (Icon 128 UI-px = 1× bei 1080p, 2× bei 4K)
   und Fenster breiter als 528 UI-px. Empfehlung vorerst: UI bleibt Nicht-Pixel-Art und darf krumm skalieren; ganzzahlige
   UI (Canvas Constant Pixel Size, Faktor nach Bildschirmhöhe) erst, wenn Icons im Rucksack stören.
8. **Großmonster 2×2 Felder.** Nicht in dieser Phase; braucht Vierfeld-Belegung in der Spiellogik.
9. **Unity-Import der Wang-Ecksets.** Dual-Grid-Skript oder Rule Tile; PixelLab liefert nur Godot- und
   Python-Anleitungen. Vorher Legende und `MapSource` anlegen, dann ist der Kacheltausch ein Tausch in der Legende.
10. **Trial prüfen, bevor geplant wird.** Läuft der MCP im Trial? Sind Standard-Tilesets 16/32 px im Trial nutzbar?
    Braucht der Trial einen Code aus dem FAQ-Video? Lehnt `create_character` v3 `palette` ab? Verfallen Generierungen?
    Stand 2026-11-08 (neuer Chat, Token von pixellab.ai): `get_balance` meldet `subscription: trial`, 40 von 40
    Generierungen übrig, 0 USD Guthaben, Tagesbonus 5 (greift erst, wenn die 40 aufgebraucht sind, füllt nachts auf
    bis 20). Der MCP läuft also im Trial, ohne Code. `palette` und `max_colors` verlangen laut Werkzeugdoku bei
    `create_character` den Pro-Modus, v3 lehnt sie ab, deshalb `reduce_colors` danach. Ob Tilesets im Trial laufen und
    ob Generierungen verfallen, zeigt erst der jeweilige Aufruf.
11. **Spieler-Sprite.** Empfehlung: eigene 64-px-Datei (PPU 64, Compression None) statt weiter aus dem Tileset-PNG.
12. **Sprache dieser Datei.** Deutsch mit englischen Prompts (Empfehlung) oder ganz Englisch wie der Code.
