"""Erzeugt die Textkarte der Open-World-Testszene (80x50) und prueft die Erreichbarkeit aller Ziele.
Aufruf: python -I Tools/AgentPlaytest/make_openworld_map.py <Zieldatei>
"""
import sys
from collections import deque

W, H = 80, 50
g = [["." for _ in range(W)] for _ in range(H)]


def put(c, r, ch):
    g[r][c] = ch


def rect(c0, r0, c1, r1, ch):
    for r in range(r0, r1 + 1):
        for c in range(c0, c1 + 1):
            g[r][c] = ch


# Rand
for c in range(W):
    g[0][c] = "#"
    g[H - 1][c] = "#"
for r in range(H):
    g[r][0] = "#"
    g[r][W - 1] = "#"

# Wald im Norden, deterministisch gestreut
for r in range(2, 15):
    for c in range(2, 57):
        if (c * 7 + r * 13 + (c * r) % 11) % 7 < 3:
            g[r][c] = "T"
# Lichtungen
rect(8, 5, 12, 8, ".")
rect(28, 7, 33, 10, ".")
rect(38, 3, 41, 5, ".")
rect(43, 3, 47, 6, ".")
# Schneisen zu den Lichtungen
for c in range(12, 18):
    g[8][c] = "."
for c in range(33, 39):
    g[6][c] = "."
for c in range(38, 44):
    g[5][c] = "."

# Wiese oestlich des Dorfs mit einzelnen Baeumen
for r in range(15, 37):
    for c in range(27, 59):
        if g[r][c] == "." and (c * 5 + r * 3) % 19 == 0:
            g[r][c] = "T"

# Dorf: Platz, vier Haeuser
rect(9, 20, 25, 30, ",")
rect(11, 21, 14, 23, "=")
rect(20, 21, 23, 23, "=")
rect(11, 27, 14, 29, "=")
rect(20, 27, 23, 29, "=")

# Wege: nach Norden in den Wald, nach Osten zur Hoehle, nach Sueden zum See
for r in range(9, 20):
    g[r][17] = ","
for c in range(17, 30):
    g[9][c] = ","
for r in range(5, 9):
    g[r][29] = ","
for c in range(26, 60):
    g[25][c] = ","
for r in range(31, 41):
    g[r][17] = ","

# See im Suedosten
for r in range(H):
    for c in range(W):
        if ((c - 50) / 11.0) ** 2 + ((r - 42) / 4.5) ** 2 <= 1:
            g[r][c] = "~"

# Einzelne Baeume im Sueden
for r in range(37, 48):
    for c in range(2, 40):
        if g[r][c] == "." and (c * 11 + r * 7) % 13 == 0:
            g[r][c] = "T"

# Vereinzelte Baeume auf allem freien Gras, damit keine leeren Flaechen bleiben
for r in range(1, H - 1):
    for c in range(1, W - 1):
        if g[r][c] == "." and (c * 13 + r * 17) % 23 == 0:
            g[r][c] = "T"

# Hoehle im Osten: Fels mit drei Raeumen
rect(60, 8, 78, 40, "#")
rect(62, 22, 68, 28, "_")   # Eingangshalle
rect(60, 25, 61, 25, "_")   # Eingang
rect(65, 15, 65, 21, "_")   # Gang nach Norden
rect(62, 10, 70, 14, "_")   # Nordraum
rect(69, 25, 72, 25, "_")   # Gang nach Osten
rect(73, 20, 77, 30, "_")   # Ostraum
put(78, 21, ">")            # Treppe nach Dungeon1 in der Ostwand, vom Ostraum aus ueber (77, 21) erreichbar

# Figuren
put(17, 25, "P")
put(19, 25, "D")
put(15, 22, "V")
put(42, 24, "R")
# Neue Bewohner (Plan Tarnwick, Schritt 9) auf freien Wegfeldern neben den Haeusern
put(18, 22, "W")   # Wenna Rook, Haendlerin
put(15, 28, "M")   # Bram Coldwell, Schmied
put(19, 28, "K")   # Tamsin Hale, zaehlt die Ritter
for c, r in [(10, 6), (30, 8), (45, 4), (40, 4), (35, 20), (50, 30)]:
    put(c, r, "b")
# Ring-Bat (Prefab-Variante mit dem Silberring): suedlich des Dorfs, der Bewohner sagt "fled south"
put(25, 42, "B")
for c, r in [(64, 12), (68, 11), (75, 22), (75, 28)]:
    put(c, r, "s")

# Erreichbarkeit vom Start aus
passable = set(".,_PVRWMKDbBs")
start = next((c, r) for r in range(H) for c in range(W) if g[r][c] == "P")
seen = {start}
queue = deque([start])
while queue:
    c, r = queue.popleft()
    for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        n = (c + dc, r + dr)
        if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and g[n[1]][n[0]] in passable:
            seen.add(n)
            queue.append(n)
targets = [(c, r, g[r][c]) for r in range(H) for c in range(W) if g[r][c] in "VRWMKDbBs"]
stairs = next((c, r) for r in range(H) for c in range(W) if g[r][c] == ">")
targets.append((stairs[0], stairs[1], ">"))
# Die Treppe ist begehbar fuer den Wechsel, aber kein Feld des Wegenetzes: erreichbar heisst, ein Nachbarfeld ist es.
seen_or_next = seen | {(stairs[0], stairs[1])} if any((stairs[0] + dc, stairs[1] + dr) in seen for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1))) else seen
unreachable = [t for t in targets if (t[0], t[1]) not in seen_or_next]
cells = sum(1 for r in range(H) for c in range(W) if g[r][c] in passable)

header = [
    "// TombTrail open world test map, 80x50. Row 0 is the north edge. Build it with the menu TombTrail > Build Map From Text.",
    "// Terrain: # rock   T tree   ~ water   . grass   , path   _ cave floor   = house wall",
    "// Markers: P player start   b bat   B bat with the villager's ring   s skeleton   D training dummy   V Oswin   R Fenn   W Wenna   M Bram   K Tamsin (villagers: spawns of the prefabs under Assets/Prefabs/Npcs, npcId in the prefab)   > stairs down to Dungeon1",
]
with open(sys.argv[1], "w", newline="\n") as f:
    f.write("\n".join(header) + "\n")
    for row in g:
        f.write("".join(row) + "\n")

print("Ziele:", len(targets), "unerreichbar:", unreachable)
print("begehbare Felder:", cells, "von", W * H)
for i, row in enumerate(g):
    print("%2d %s" % (i, "".join(row)))
