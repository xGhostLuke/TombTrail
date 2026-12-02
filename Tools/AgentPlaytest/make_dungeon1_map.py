# Writes Assets/Maps/Dungeon1.txt (40x25, three chambers) and checks that every walkable cell is reachable from @.
# usage: python -I Tools/AgentPlaytest/make_dungeon1_map.py <target file>
import sys
W,H=40,25
g=[['#']*W for _ in range(H)]
def rect(r0,r1,c0,c1,ch='_'):
    for r in range(r0,r1+1):
        for c in range(c0,c1+1): g[r][c]=ch
rect(3,9,2,11)          # chamber 1: entrance hall
rect(6,6,12,16)         # corridor 1 -> 2
rect(2,12,17,28)        # chamber 2: ossuary
rect(13,15,26,26)       # corridor 2 -> 3
rect(16,22,18,37)       # chamber 3: crypt
for r,c in [(5,20),(5,25),(9,20),(9,25),(18,24),(20,24),(18,31),(20,31)]: g[r][c]='#'
put={(2,6):'<',(3,6):'@',(9,11):'c',(3,27):'s',(11,18):'s',(7,23):'s',(11,27):'c',(17,29):'s',(21,29):'s',(19,35):'G'}
for (r,c),ch in put.items():
    assert g[r][c] in '_#',(r,c); g[r][c]=ch
rows=[''.join(x) for x in g]
# reachability from @
start=(3,6); seen={start}; todo=[start]
while todo:
    r,c=todo.pop()
    for dr,dc in((1,0),(-1,0),(0,1),(0,-1)):
        n=(r+dr,c+dc)
        if n not in seen and rows[n[0]][n[1]]!='#': seen.add(n); todo.append(n)
walk=[(r,c) for r in range(H) for c in range(W) if rows[r][c]!='#']
assert len(seen)==len(walk),(len(seen),len(walk))
for r in range(H):
    for c in range(W):
        if (r in(0,H-1) or c in(0,W-1)): assert rows[r][c]=='#'
head=["// TombTrail dungeon 1 (\"The Low Chapel\" of the lore), 40x25. Row 0 is the north edge. Build it with the menu TombTrail > Build Map From Text.",
"// Terrain: # rock   _ cave floor. Three chambers: entrance hall (west), ossuary (north), crypt (south-east).",
"// Markers: < stairs up to OpenWorld   @ player start   s skeleton   c bat   G crypt guardian"]
open(sys.argv[1],'w',newline='\n').write('\n'.join(head+rows)+'\n')
print('\n'.join(rows)); print('walkable',len(walk))
