"""g.py: the knot with its schedule. make(**p) -> cells, part, line.  Way along the knot in balls from each trough's middle (t), crests at +-lobe/2.
B: the belly's band edges (across the whole band); U, L: edges of the upper and lower line's pieces on a leg, from the belly to the crest's middle"""
from k import *
P0 = dict(R=4.2, r=2.1, TOP=.1, D=6.4, SPAN=112, ROUND=2.2, START=0, SKEW=0, hand=1, WIDE=2.3, THICK=1.4, FLAT=90, FROM=85, FULL=125, INWARD=-1, BWIDE=2.3, BTHICK=1.4,
          B=(-5, -2.5, 0, 2.5, 5), U=(8.5,), L=(7.5,), HZ=26, Q=0, LEAST=3, CRUMB=4, SLANT=0,
          INK=dict(U=(YELLOW, ORANGE), L=(BLUE, MAGENTA), B=(BLUE, YELLOW, MAGENTA, ORANGE)))
def smooth(x): x = max(0, min(1, x)); return x*x*(3-2*x)
def make(**over):
    p = dict(P0, **over); L = Line(torus(2, 3, p['R'], p['r'], 0, p['D'], p['SPAN'], p['ROUND'], p['START'], p['SKEW'], 1500, p['hand'])); lobe = L.length/3
    mid = [min((i for i in range(L.n) if L.lobe[i] == b), key=lambda i: abs(L.ph[i])) for b in range(3)]; c = {}
    for q in lattice(7.5):
        x, y, z = pos(q); i, u, v, w = L.at((x, y-p['TOP'], z))
        if abs(w) > 1: continue
        b = L.lobe[i]; t = (L.way[i]-L.way[mid[b]]+L.length/2) % L.length-L.length/2
        ta = t+p['SLANT']*u; a = math.radians(p['FLAT'])*smooth((abs(L.ph[i])-p['FROM'])/(p['FULL']-p['FROM']))*p['INWARD']; u, v = u*math.cos(a)+v*math.sin(a), v*math.cos(a)-u*math.sin(a)
        belly = p['B'][0] <= ta < p['B'][-1]; W, T = (p['BWIDE'], p['BTHICK']) if belly else (p['WIDE'], p['THICK'])
        if abs(u) <= W/2 and abs(v) <= T/2: c[q] = (b, t, u, v, ta)
    tidy(c, p['LEAST']); cells, part = {}, {}
    for q, (b, t, u, v, ta) in c.items():
        if p['B'][0] <= ta < p['B'][-1]: part[q] = f"B{b}.{sum(ta >= e for e in p['B'])-1}"
        else: s = 'U' if u > 0 else 'L'; side = '-' if t < 0 else '+'; part[q] = f"{s}{b}{side}{sum(abs(t) >= e for e in p[s])}"
    def ink(n):
        s, b = n[0], int(n[1]); I = p['INK'][s]
        if callable(I): return I(n)
        if s == 'B': return I[(int(n[3:])) % len(I)]
        m = len(p[s])+1; k = int(n[3:]); order = 2*m*b+(m-1-k if n[2] == '-' else m+k); return I[order % len(I)]
    for q, n in part.items(): cells[q] = ink(n)
    for q in set(cells)-held(cells): del cells[q], part[q]
    for _ in range(4):
        for size, _, g in groups(cells):
            if size < p['CRUMB']:
                k = collections.Counter(part[u] for q in g for u in near(q) if u in cells and u not in g)
                if k:
                    to = max(sorted(k), key=k.get)
                    for q in g: part[q] = to; cells[q] = ink(to)
    for _ in range(p['Q']): cells, part = [{(-z, x, k): v for (x, z, k), v in d.items()} for d in (cells, part)]
    return cells, part, L, p
def save(name, **over):
    cells, part, L, p = make(**over); write(f'{HERE}/{name}.json', cells, p['HZ']); g = groups(cells); W = [L.way[i] for i in range(L.n) if L.lobe[i] == 1 and abs(L.ph[i]) <= p['SPAN']]; H = max(W)-min(W)
    names = [sorted({part[q] for q in x[2]}) for x in g]; merged = [n for n in names if len(n) > 1]
    print(name, 'lobe', round(L.length/3, 1), 'hangs', round(H, 1), '|', len(cells), 'balls', len(g), 'groups', [x[0] for x in g], 'lowest', max(q[2] for q in cells), '| merged', merged, '| glass', dict(sorted(collections.Counter(part[q] for q in cells if q[2] == 0).items()))); return cells, part, L, p
