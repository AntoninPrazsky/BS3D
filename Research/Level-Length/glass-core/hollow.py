"""The owner's glass-core idea (#1290): what is left of a dense body once its inside is gone, as level files.

Usage: hollow.py <Game/Levels/Eleven.json> <out dir>

Writes six bodies cut from the Onion for the Game to hang (BS3D.exe level=Onion levelfile=<file> userdata=<scratch>)
and LevelGen --sagfile= to play:
  Solid    the onion as it is
  Skin     a closed skin two balls thick
  Cage     the skin slit into eight gores
  Strips   the gores cut free at the bottom pole
  Petals   the free gores, each hung from the cap by one ball
  Ribbons  the free gores from a skin one ball thick

Measured 2026-12-02: none of them stretches. The closed skin hangs as the same sphere, and the gores of every kind
close their slits and jam against each other (skin-cage-strips.jpg, petals-ribbons.jpg, the Game at rest).
"""
import copy, json, math, os, sys

src, out = sys.argv[1], sys.argv[2]
level = json.load(open(src, encoding='utf-8'))
cells = level['map']['b']

balls = []
for x, plane in enumerate(cells):
    for z, column in enumerate(plane):
        for l, ball in enumerate(column):
            if ball is not None:
                shift = 0.5 if l % 2 else 0.0
                balls.append((x, z, l, x + shift, l / math.sqrt(2), z + shift))

xs = [b[3] for b in balls]; ys = [b[4] for b in balls]; zs = [b[5] for b in balls]
cx, cy, cz = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, (min(zs) + max(zs)) / 2
top = max(b[2] for b in balls); bottom = min(b[2] for b in balls)
radius = (max(ys) - min(ys)) / 2
print('balls', len(balls), 'levels', bottom, 'to', top, 'radius', round(radius, 2), 'centre', round(cx, 2), round(cz, 2))

SKIN = 1.7          # how thick the skin is
GORES = 8
SLIT = 0.75         # half the width of a slit, in cells
CAP = 2             # levels against the glass left whole
FOOT = 3            # levels at the bottom pole cut off the free strips


def variant(name, keep):
    copyOf = copy.deepcopy(level)
    copyOf['name'] = name
    kept = 0
    for (x, z, l, px, py, pz) in balls:
        if keep(l, px - cx, py - cy, pz - cz): kept += 1
        else: copyOf['map']['b'][x][z][l] = None
    json.dump(copyOf, open(os.path.join(out, name + '.json'), 'w', encoding='utf-8'))
    print(name, kept)


def skin(l, dx, dy, dz):
    return l >= top - CAP + 1 or math.sqrt(dx * dx + dy * dy + dz * dz) >= radius - SKIN


def slit(l, dx, dy, dz):
    if l >= top - CAP + 1: return False
    r = math.hypot(dx, dz)
    angle = math.atan2(dz, dx) + 0.03
    sector = 2 * math.pi / GORES
    off = abs((angle % sector) - sector / 2)        # 0 at a gore's middle, sector/2 at its edge
    return (sector / 2 - off) * r < SLIT


variant('Solid', lambda l, dx, dy, dz: True)
variant('Skin', skin)
variant('Cage', lambda l, dx, dy, dz: skin(l, dx, dy, dz) and not slit(l, dx, dy, dz))
variant('Strips', lambda l, dx, dy, dz: skin(l, dx, dy, dz) and not slit(l, dx, dy, dz) and (l >= bottom + FOOT))


# Petals: the free strips, each hung from the cap by ONE ball (a hinge) on the level under the cap
hinge = top - CAP
sector = 2 * math.pi / GORES
best = {}
for (x, z, l, px, py, pz) in balls:
    dx, dy, dz = px - cx, py - cy, pz - cz
    if l != hinge or not skin(l, dx, dy, dz) or slit(l, dx, dy, dz): continue
    angle = math.atan2(dz, dx) + 0.03
    gore = int((angle % (2 * math.pi)) // sector)
    off = abs((angle % sector) - sector / 2)
    if gore not in best or off < best[gore][0]: best[gore] = (off, (x, z, l))
hinges = {v[1] for v in best.values()}
cellOf = {(round(px - cx, 3), round(py - cy, 3), round(pz - cz, 3)): (x, z, l) for (x, z, l, px, py, pz) in balls}


def petals(l, dx, dy, dz):
    if l == hinge: return cellOf[(round(dx, 3), round(dy, 3), round(dz, 3))] in hinges
    return skin(l, dx, dy, dz) and not slit(l, dx, dy, dz) and l >= bottom + FOOT


variant('Petals', petals)


# Ribbons: the same gores from a skin ONE ball thick, to see whether a single layer hangs down like cloth
def thin(l, dx, dy, dz):
    return l >= top - CAP + 1 or math.sqrt(dx * dx + dy * dy + dz * dz) >= radius - 0.95


variant('Ribbons', lambda l, dx, dy, dz: thin(l, dx, dy, dz) and not slit(l, dx, dy, dz) and (l >= bottom + FOOT))
