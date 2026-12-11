"""The ink table of a torus knot drawn by LevelGen (Knot, #1278): which of a knot's arcs touch each other on the built
lattice, and a colouring of the arcs in which no two touching arcs share an ink.

A knot touches itself where its loop passes its own far side, so no formula on the arc number colours it: the table is
solved against the contacts the cells actually have. This reproduces LevelEmitter's polar frame (axis n/2, the odd field
level shifted half a cell), KnotDistance's nearest-sample arcs and BallsMap's neighbour rule, then backtracks.

Usage: python Tools/LevelGen/knot-inks.py P Q MAJOR MINOR RISE TUBE ARCS DEPTH FIELD INKS
  Knot's KNOT_INKS:        python Tools/LevelGen/knot-inks.py 3 4 3.4 1.6 3.6 1.15 24 14 18 4
  (solved at a tube of 1.15 and kept at 1.0: a thinner tube only drops touches, so the table still holds)
  The trefoil before #1278: python Tools/LevelGen/knot-inks.py 2 3 2.6 1.6 3.6 1.15 12 12 18 3
Check the result on the generated level: its standing groups must equal ARCS (one group an arc)."""
import sys, math
import numpy as np

P, Q = int(sys.argv[1]), int(sys.argv[2])
MAJOR, MINOR, RISE, TUBE = map(float, sys.argv[3:7])
ARCS, DEPTH, FIELD, INKS = map(int, sys.argv[7:11])
N, SAMPLES = 15, 1440
axis = (N - 1) * 0.5 + 0.5
offset = FIELD - DEPTH

t = np.arange(SAMPLES) * (2 * math.pi / SAMPLES)
R = MAJOR + MINOR * np.cos(Q * t)
curve = np.stack([R * np.cos(P * t), RISE * np.sin(Q * t), R * np.sin(P * t)], axis=1)

cells = {}
for i in range(DEPTH):
    shift = 0.5 if (i + offset) % 2 else 0.0
    y = (i - (DEPTH - 1)) / math.sqrt(2) + RISE
    for x in range(N):
        for z in range(N):
            p = np.array([x + shift - axis, y, z + shift - axis])
            d2 = ((curve - p) ** 2).sum(axis=1)
            s = int(d2.argmin())
            if d2[s] <= TUBE * TUBE:
                cells[(x, z, i)] = int(round(s * ARCS / SAMPLES)) % ARCS

def neighbours(x, z, i):
    for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        yield (x + dx, z + dz, i)
    odd = (i + offset) % 2 == 1
    for di in (-1, 1):
        for a in ((0, 1) if odd else (-1, 0)):
            for b in ((0, 1) if odd else (-1, 0)):
                yield (x + a, z + b, i + di)

adj = {a: set() for a in range(ARCS)}
for c, a in cells.items():
    for n in neighbours(*c):
        b = cells.get(n)
        if b is not None and b != a:
            adj[a].add(b); adj[b].add(a)

top = sorted({a for (x, z, i), a in cells.items() if i == DEPTH - 1})
xs = [c[0] for c in cells]; zs = [c[2] for c in cells]
print(f"balls {len(cells)}, x {min(xs)}..{max(xs)}, levels {min(zs)}..{max(zs)}, anchor arcs {top}")
nonloop = sorted((a, b) for a in adj for b in adj[a] if a < b and (b - a) % ARCS not in (1, ARCS - 1))
print(f"touches between arcs that are not loop neighbours: {len(nonloop)} {nonloop}")

# Colour: backtracking, balanced, in loop order
size = {a: sum(1 for v in cells.values() if v == a) for a in range(ARCS)}
ink = [-1] * ARCS
count = [0] * INKS
def solve(k):
    if k == ARCS: return True
    order = sorted(range(INKS), key=lambda c: count[c])
    for c in order:
        if all(ink[b] != c for b in adj[k]):
            ink[k] = c; count[c] += size[k]
            if solve(k + 1): return True
            ink[k] = -1; count[c] -= size[k]
    return False
if solve(0):
    print("INKS", ink, "balls per ink", count)
else:
    print("no colouring with", INKS, "inks")
