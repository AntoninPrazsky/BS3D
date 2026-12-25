"""k.py: the closed line and its band, for drafts. curve(...) gives samples; band(...) fills cells with (lobe, way, strand)"""
import os, sys, math, collections
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); K = os.path.dirname(os.path.dirname(HERE)); sys.path.insert(0, K)
from model import *
def sub(a, b): return [a[i]-b[i] for i in range(3)]
def dot(a, b): return sum(a[i]*b[i] for i in range(3))
def cross(a, b): return [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]
def unit(a): n = math.sqrt(dot(a, a)) or 1e-9; return [v/n for v in a]
def torus(P=2, Q=3, R=4.8, r=2.6, TOP=.7, D=7.6, SPAN=150, ROUND=2.0, START=0, SKEW=0, n=1200, hand=1):
    """P rounds of the axis, Q crests. Phase 0 is a trough: depth TOP+D there, TOP from SPAN degrees of phase on. SKEW turns the crests against the swell of the radius."""
    out = []
    for i in range(n):
        f = i/n; ph = (Q*f*360+180) % 360-180; a = math.radians(START)+hand*2*math.pi*P*f; rho = R+r*math.sin(math.radians(ph+SKEW))
        out.append((rho*math.cos(a), TOP+D*max(0, 1-abs(ph/SPAN)**ROUND), rho*math.sin(a), ph, int(Q*f+.5) % Q))
    return out
class Line:
    def __init__(s, pts):
        s.p = [q[:3] for q in pts]; s.ph = [q[3] for q in pts]; s.lobe = [q[4] for q in pts]; n = len(pts); s.n = n; s.way = [0]
        for i in range(n): s.way.append(s.way[-1]+math.dist(s.p[i], s.p[(i+1) % n]))
        s.length = s.way[-1]; s.t = [unit(sub(s.p[(i+1) % n], s.p[i-1])) for i in range(n)]
        s.out = []; s.up = []
        for i in range(n):
            x, y, z = s.p[i]; rad = unit((x, 0, z)); d = dot(rad, s.t[i]); o = unit([rad[j]-d*s.t[i][j] for j in range(3)]); w = cross(o, s.t[i])
            if w[1] > 0: w = [-v for v in w]
            s.out.append(o); s.up.append(w)          # outwards, and across the band towards the glass
    def at(s, q):
        i = min(range(0, s.n, 3), key=lambda i: math.dist(q, s.p[i])); i = min((j % s.n for j in range(i-3, i+4)), key=lambda j: math.dist(q, s.p[j]))
        d = sub(q, s.p[i]); return i, dot(d, s.up[i]), dot(d, s.out[i]), dot(d, s.t[i])
def band(line, WIDE=2.2, THICK=1.3, strands=2, twist=0, reach=7.5, shape='box'):
    """cell -> (sample, strand 0 the upper, how far across, how far out)"""
    c = {}
    for q in lattice(reach):
        i, u, v, w = line.at(pos(q))
        if abs(w) > 1: continue
        if twist: a = math.pi*twist*line.way[i]/line.length; u, v = u*math.cos(a)+v*math.sin(a), v*math.cos(a)-u*math.sin(a)
        if shape == 'box': ok = abs(u) <= WIDE/2 and abs(v) <= THICK/2
        else: ok = math.hypot(u/WIDE, v/THICK) <= .5
        if ok: c[q] = (i, min(strands-1, max(0, int((.5-u/WIDE)*strands))), u, v)
    return c
def tidy(cells, least=3):
    while True:
        bad = [q for q in cells if sum(u in cells for u in near(q)) < least]
        if not bad: return
        for q in bad: del cells[q]
def quarter(cells, n):
    for _ in range(n % 4): cells = {(-z, x, k): v for (x, z, k), v in cells.items()}
    return cells
