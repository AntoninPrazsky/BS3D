"""s3.py: the working generator, one dict of settings P -> cells, part"""
import sys, os, math, collections, heapq
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(os.path.dirname(HERE)))
from model import *
B, C, G, Y, R, O = BLUE, CYAN, GREEN, YELLOW, RED, ORANGE
BASE = dict(HALF=.58, GAP=1.5, POINT=.5, LOOSE=3, CRUMB=4, TURN=0, LEAVES=[], CURVES=[])
def curve_of(c, n=900):
    pts = []; s = 0
    for i in range(n+1):
        t = c.get('T', 1.4)*i/n; r = c['r']-c['p']*t
        if r < .6: break
        a = math.radians(c['a'])+2*math.pi*t; q = r*math.cos(a), r*math.sin(a)
        if pts: s += math.dist(q, pts[-1][:2])
        pts.append((*q, s))
    return pts
def way(pts, x, z, half):
    n = len(pts)-1; i = min(range(n+1), key=lambda j: (pts[j][0]-x)**2+(pts[j][1]-z)**2); d = math.hypot(x-pts[i][0], z-pts[i][1])
    if d <= half and 0 < i < n: return pts[i][2], d
    for i, j in ((0, 1), (n, n-1)):
        ux, uz = pts[i][0]-pts[j][0], pts[i][1]-pts[j][1]; l = math.hypot(ux, uz); ux /= l; uz /= l; a = (x-pts[i][0])*ux+(z-pts[i][1])*uz; b = abs((x-pts[i][0])*uz-(z-pts[i][1])*ux)
        if 0 <= a <= 6 and b <= half: return (pts[i][2]+(a if i else -a)), b
    return None
def leaf(p): return p.split('.')[0]
class Drawing:
    def __init__(s, P):
        s.P = P = {**BASE, **P}; s.begin = {}; s.pts = [curve_of(c) for c in P['CURVES']]; s.cells, s.part = {}, {}; s.col = {}
        for ci in range(len(s.pts)):
            s0 = 0
            for m, L in enumerate(P['LEAVES']):
                if L.get('on', 0) == ci: s.begin[m] = s0+L.get('at', 0); s0 = s.begin[m]+L['w']+P['GAP']
        best = {}
        for q in lattice():
            for m in range(len(P['LEAVES'])):
                f, d = s.where(q, m)
                if f is None or d > P['HALF']: continue
                nm = s.name(m, f, q[2]*S)
                if nm and not (q in best and best[q] <= d): s.part[q] = nm; s.cells[q] = s.ink(nm); best[q] = d
        s.apart(); s.heads(); s.trim(); s.tidy()
        for _ in range(P['TURN']): s.cells = {(-z+0., x+0., k): t for (x, z, k), t in s.cells.items()}; s.part = {(-z+0., x+0., k): t for (x, z, k), t in s.part.items()}
    def where(s, q, m):
        """the stripe coordinate of a cell on leaf m (0..n), and how far off the wall's middle it is"""
        L = s.P['LEAVES'][m]; ci = L.get('on', 0); key = ci, q[0], q[1]
        if key not in s.col: s.col[key] = way(s.pts[ci], q[0], q[1], 1.2)
        if s.col[key] is None: return None, 9
        w, d = s.col[key]; v = w-s.begin[m]-L['lean']*q[2]*S; return (v/L['w']*L['n'], d) if -.6 <= v <= L['w']+.6 else (None, 9)
    def name(s, m, f, y):
        L = s.P['LEAVES'][m]; N = L['n']
        if not 0 <= f <= N: return None
        i = min(N-1, int(f)); g = f/N; val = lambda k: L[k](g) if callable(L[k]) else L[k]; pt = s.P['POINT']*abs(f-i-.5)*2
        if y > val('hem')+.02: return None
        if i % 2 == 0: return f'{m}.a{i//2}' if y <= val('ya')-pt else f'{m}.f{i//2}'
        return f'{m}.b{i//2}' if y >= val('yb')+pt else None
    def ink(s, nm): m, r = nm.split('.'); I = s.P['LEAVES'][int(m)][r[0].upper()]; return I[int(r[1:]) % len(I)]
    def drop(s):
        h = held(s.cells)
        for q in [q for q in s.cells if q not in h]: del s.cells[q], s.part[q]
    def put(s, q, nm): s.part[q] = nm; s.cells[q] = s.ink(nm)
    def apart(s):
        for q in sorted(s.cells):
            for u in near(q):
                if q in s.cells and u in s.cells and leaf(s.part[u]) != leaf(s.part[q]): v = max(q, u, key=lambda a: (a[2], a)); del s.cells[v], s.part[v]
    def free(s, q, nm):
        """may the empty cell q belong to nm: it touches no other leaf and no other part of the same ink"""
        i = s.ink(nm); return all(leaf(s.part[u]) == leaf(nm) and (s.cells[u] != i or s.part[u] == nm) for u in near(q) if u in s.cells)
    def heads(s):
        """every A finger one group that reaches the glass: the scraps of its head go, and a line is led up along its middle"""
        for nm in sorted({p for p in s.part.values() if '.a' in p}):
            m, i = int(leaf(nm)), int(nm.split('.a')[1]); own = [q for q in s.cells if s.part[q] == nm]; gs = groups({q: 1 for q in own}); main = set(gs[-1][2])
            if len(gs) == 1 and any(q[2] == 0 for q in main): continue
            for _, _, g in gs[:-1]:
                for q in g: del s.cells[q], s.part[q]
            if any(q[2] == 0 for q in main): continue
            far = {q: 0 for q in main}; back = {}; edge = [(0, q) for q in main]; heapq.heapify(edge); end = None
            while edge:
                d, q = heapq.heappop(edge)
                if d > far[q]: continue
                if q[2] == 0: end = q; break
                for u in near(q):
                    if u in main or u[2] < 0 or u[2] > q[2]+0 or (u in s.cells and s.part[u] != nm) or not s.free(u, nm): continue
                    f, off = s.where(u, m)
                    if f is None: continue
                    e = d+1+(f-(2*i+.5))**2*2+off*2
                    if e < far.get(u, 9e9): far[u] = e; back[u] = q; heapq.heappush(edge, (e, u))
            while end in back: s.put(end, nm); end = back[end]
        s.drop()
    def trim(s):
        for _ in range(4):
            for q in sorted(s.cells, key=lambda q: -q[2]):
                if q in s.cells and q[2] > s.P.get('TRIMFROM', 3) and sum(u in s.cells for u in near(q)) < s.P['LOOSE']: del s.cells[q], s.part[q]
            s.drop()
    def tidy(s):
        for _ in range(14):
            by = collections.defaultdict(list)
            for q, p in s.part.items(): by[p].append(q)
            by = {p: [g for *_, g in groups({q: 1 for q in v})] for p, v in by.items()}; todo = sorted((len(g), p, g) for p, G in by.items() if len(G) > 1 for g in G[:-1])
            if not todo: break
            n, p, g = todo[0]; Gs = set(g); main = set(by[p][-1]); c = []
            for q in {u for v in Gs for u in near(v)}-Gs-main:
                if not any(u in main for u in near(q)): continue
                if q in s.cells:
                    if leaf(s.part[q]) == leaf(p) and all(s.cells.get(u) != s.ink(p) or s.part[u] == p for u in near(q)):
                        o = s.part[q]; c.append((len(groups({u: 1 for u in s.cells if s.part[u] == o and u != q}))-len(by[o]), 0, q))
                elif 0 <= q[2] < DEPTH and max(abs(q[0]), abs(q[1])) <= 7.5 and s.free(q, p): c.append((0, 1, q))
            c = [a for a in c if a[0] <= 0]
            if c: s.put(min(c)[2], p); continue
            t = collections.Counter(s.part[u] for q in Gs for u in near(q) if u in s.cells and s.part[u] != p and leaf(s.part[u]) == leaf(p))
            if t and not any(q[2] == 0 for q in Gs):
                to = max(sorted(t), key=t.get)
                for q in Gs: s.put(q, to)
            else:
                for q in Gs: del s.cells[q], s.part[q]
        s.drop()
def F(w, n, A, Bb, Ff, lean=.6, ya=6, yb=2.3, hem=8.5, **k): return dict(w=w, n=n, A=A, B=Bb, F=Ff, lean=lean, ya=ya, yb=yb, hem=hem, **k)
def shell(ws, cs, wd=1.8, **k): return [F(wd*n, n, *c, **k) for n, c in zip(ws, cs)]
ar = lambda hi, a: (lambda g: hi-a*math.sin(math.pi*g)**2)
def tell(n, cells, part, hz=24):
    g = groups(cells); write(f'{HERE}/{n}.json', cells, hz)
    print(n, len(cells), 'balls,', len(g), 'groups', [a for a, *_ in g], {NAMES[t]: (sum(u == t for _, u, _ in g), sum(t == u for u in cells.values())) for t in sorted(set(cells.values()))}, '| glass', sum(any(q[2] == 0 for q in c) for *_, c in g), '| leaves touch', touching(cells, {q: leaf(p) for q, p in part.items()}), '| deepest', max(q[2] for q in cells))
    by = collections.defaultdict(list)
    for a, t, c in g: by['+'.join(sorted({part[q].split('.')[1] for q in c})), leaf(part[c[0]])].append(a)
    for l in sorted({leaf(p) for p in part.values()}): print('   leaf', l, ' '.join(f"{p}:{'/'.join(map(str, v))}({sum(part[q] == l+'.'+p and q[2] == 0 for q in cells)})" for (p, m), v in sorted(by.items()) if m == l))
def go(names, V, look=True):
    for n in names: D = Drawing(V[n]); tell(n, D.cells, D.part)
    if look:
        import sketch as SK; sys.argv = ['x']+[f'{HERE}/{n}.json' for n in names]; SK.main()
