"""h.py: three swags, one line. Swag i has its own two inks; its line runs up both legs, over the crest and down the neighbour's leg, and closes the whole band there: the FOOT."""
from g import *
P1 = dict(R=4.6, r=2.5, TOP=.1, D=6.9, SPAN=112, ROUND=2.2, START=0, SKEW=0, hand=1, WIDE=2.3, THICK=1.4, FLAT=90, FROM=85, FULL=125, INWARD=-1, BWIDE=2.3, BTHICK=1.4, SLANT=.6,
          OWN=4.2, FOOT=2.4, BANDS=4, A=(-5, .8, 6.4), BB=(-5, .8, 6.4), HZ=26, Q=0, LEAST=3, CRUMB=4, AU=True, FAM=((RED, ORANGE), (YELLOW, WHITE), (BLUE, CYAN)))
def make(**over):
    p = dict(P1, **over); L = Line(torus(2, 3, p['R'], p['r'], 0, p['D'], p['SPAN'], p['ROUND'], p['START'], p['SKEW'], 1500, p['hand'])); lobe = L.length/3; half = lobe/2
    mid = [min((i for i in range(L.n) if L.lobe[i] == b), key=lambda i: abs(L.ph[i])) for b in range(3)]; c = {}; full = p['OWN']+p['FOOT']
    for q in lattice(7.5):
        x, y, z = pos(q); i, u, v, w = L.at((x, y-p['TOP'], z))
        if abs(w) > 1: continue
        b = L.lobe[i]; t = (L.way[i]-L.way[mid[b]]+L.length/2) % L.length-L.length/2
        ta = t+p['SLANT']*u; a = math.radians(p['FLAT'])*smooth((abs(L.ph[i])-p['FROM'])/(p['FULL']-p['FROM']))*p['INWARD']; u, v = u*math.cos(a)+v*math.sin(a), v*math.cos(a)-u*math.sin(a)
        W, T = (p['BWIDE'], p['BTHICK']) if abs(ta) < full else (p['WIDE'], p['THICK'])
        if abs(u) <= W/2 and abs(v) <= T/2: c[q] = (b, t, u, v, ta)
    tidy(c, p['LEAST']); cells, part = {}, {}
    for q, (b, t, u, v, ta) in c.items():
        if abs(ta) < p['OWN']: part[q] = f"m{b}.{int((ta+p['OWN'])/(2*p['OWN'])*p['BANDS'])}"; continue
        cr = b if t > 0 else (b-1) % 3; x = t-half if t > 0 else t+half                          # which crest, and how far from its middle: negative on swag cr's side
        if abs(ta) < full: line = 'b' if ta > 0 else 'a'                                         # a foot: the neighbour's line across the whole band
        else: line = 'a' if (u > 0) == p['AU'] else 'b'
        e = p['A'] if line == 'a' else p['BB']; xx = x if line == 'a' else -x; part[q] = f"{line}{cr}.{sum(xx >= v for v in e)}"
    def ink(n):
        i, k = int(n[1]), int(n[3:]); f = p['FAM'][i if n[0] != 'b' else (i+1) % 3]; return f[(k+(1 if n[0] == 'm' else 0 if n[0] == 'a' else 1)) % 2]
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
    print(name, 'lobe', round(L.length/3, 1), 'hangs', round(H, 1), '|', len(cells), 'balls', len(g), 'groups', [x[0] for x in g], 'lowest', max(q[2] for q in cells), '| merged', merged, '| glass', dict(sorted(collections.Counter(part[q] for q in cells if q[2] == 0).items())))
    print('   by ink', {NAMES[t]: (sum(x[1] == t for x in g), sum(v == t for v in cells.values())) for t in sorted(set(cells.values()))}); return cells, part, L, p
V = dict(h1={}, h2=dict(AU=False), h3=dict(OWN=3.3, FOOT=2.6, BANDS=3), h4=dict(FAM=((RED, MAGENTA), (YELLOW, WHITE), (BLUE, CYAN)), SLANT=0))
if __name__ == '__main__':
    for n in sys.argv[1:] or V: save(n, **V[n])
