"""The lattice of a Big Top level, for drawing one in Python. Import it, fill `cells` and `part`, call write().

A cell is (x, z, k): k is the course counted DOWN from the glass (0 touches the glass, 13 is the lowest of a 14 deep layout);
x and z are measured from the axis and are whole on even k and a half over on odd k. World height under the glass is k*S.
A cell touches four on its own course (x+-1, z+-1, no diagonals) and four on the course above and below (x+-.5, z+-.5).
Balls are one unit across. The gun stands 17.5 out from the axis, a little under the layout, and walks all the way round.
"""
import json, math, collections, os
GRID, DEPTH, FIELD, S = 19, 14, 18, math.sqrt(.5)
RED, GREEN, BLUE, WHITE, CYAN, MAGENTA, YELLOW, BLACK, ORANGE, BROWN, SLATE, NAVY, OLIVE = range(1, 14)
NAMES = 'x red green blue white cyan magenta yellow black orange brown slate navy olive'.split()

def lattice(reach=7.5, depth=DEPTH):
    """Every cell a layout may use: |x|,|z| <= reach (7.5 leaves two free cells to the field's wall)."""
    for k in range(depth):
        o = [i if k % 2 == 0 else i + .5 for i in range(-10, 11)]
        for x in o:
            for z in o:
                if max(abs(x), abs(z)) <= reach: yield x, z, k
def near(q):
    x, z, k = q
    return [(x+1, z, k), (x-1, z, k), (x, z+1, k), (x, z-1, k)] + [(x+a, z+b, k+f) for a in (-.5, .5) for b in (-.5, .5) for f in (-1, 1)]
def cell(at, k):
    """The cell coordinate nearest a line on course k, mirrored about the axis so both sides hang alike."""
    a = abs(at); c = math.floor(a + .5) if k % 2 == 0 else math.floor(a) + .5
    return -c if at < 0 else c
def seg(p, a, b):
    """Distance of p from the straight piece a-b, and how far along it (0..1) the nearest point stands."""
    ab = [b[i]-a[i] for i in range(3)]; L = sum(v*v for v in ab) or 1e-9
    t = max(0, min(1, sum((p[i]-a[i])*ab[i] for i in range(3))/L)); return math.dist(p, [a[i]+t*ab[i] for i in range(3)]), t
def curve(p, pts):
    best = (9e9, 0); n = len(pts)-1
    for i in range(n):
        d, t = seg(p, pts[i], pts[i+1])
        if d < best[0]-1e-9: best = (d, (i+t)/n)
    return best
def pos(q): return (q[0], q[2]*S, q[1])          # world (x, down, z), for seg and curve
def held(c):
    """The cells joined to the glass (k = 0). Whatever is not held falls at once: never write it."""
    h = {q for q in c if q[2] == 0}; e = list(h)
    while e:
        for q in near(e.pop()):
            if q in c and q not in h: h.add(q); e.append(q)
    return h
def groups(cells):
    """Same-colour groups as (balls, colour, [cells]), smallest first: what one shot can take."""
    seen = set(); out = []
    for c in cells:
        if c in seen: continue
        seen.add(c); e = [c]; g = [c]
        while e:
            for q in near(e.pop()):
                if q in cells and q not in seen and cells[q] == cells[c]: seen.add(q); e.append(q); g.append(q)
        out.append((len(g), cells[c], g))
    return sorted(out, key=lambda g: g[:2])
def touching(cells, part, allowed=()):
    """Pairs of parts that touch and are not in `allowed` (pairs of name prefixes): two hung pieces must have air between."""
    bad = collections.Counter()
    for q in cells:
        for u in near(q):
            if u in cells and q < u and part[q] != part[u]:
                a, b = sorted((part[q], part[u]))
                if not any((a.startswith(x) and b.startswith(y)) or (a.startswith(y) and b.startswith(x)) for x, y in allowed): bad[a, b] += 1
    return dict(bad)
def write(path, cells, hz, damping=.6, kinds=None):
    """Writes the level file. hz is the lattice's spring: 13 is soft, 16 to 24 firmer. kinds: {cell: 2} makes a glass ball."""
    loose = len(cells) - len(held(cells))
    if loose: raise SystemExit(f'{loose} balls hang on nothing')
    b = [[[None]*DEPTH for _ in range(GRID)] for _ in range(GRID)]
    for (x, z, k), t in cells.items():
        l = DEPTH-1-k; sh = .5 if l % 2 else 0; ix, iz = round(x+GRID/2-sh), round(z+GRID/2-sh)
        ball = {'x': ix+sh, 'y': round(l*S, 6), 'z': iz+sh, 't': t}
        if kinds and (x, z, k) in kinds: ball['k'] = kinds[x, z, k]
        b[ix][iz][l] = ball
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    json.dump({'format': 'bs3d-level', 'version': 2, 'name': os.path.splitext(os.path.basename(path))[0], 'author': 'BS3D', 'sky': 13,
               'scene': 'circus', 'music': 'bigtop', 'balls': 'wool', 'map': {'sx': GRID, 'sz': GRID, 'l': FIELD, 'b': b},
               'softness': {'hz': hz, 'damping': damping}}, open(path, 'w', encoding='utf-8'))
