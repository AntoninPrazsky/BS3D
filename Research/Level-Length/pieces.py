"""The separately hanging pieces of a level file: connected bodies of touching balls (centres 1.0 apart), each with
its balls, its colours and how many of its balls stand on the top course (the glass's).

    pieces.py <level.json>
"""
import collections, io, json, sys

level = json.load(io.open(sys.argv[1], encoding='utf-8-sig'))
balls = [c for col in level['map']['b'] for cell in col for c in cell if c is not None]
top = max(b['y'] for b in balls)
index = collections.defaultdict(list)
for n, b in enumerate(balls):
    index[(round(b['x'] * 2), round(b['z'] * 2), round(b['y'] * 1.41421356 * 2))].append(n)


def near(n):
    b = balls[n]
    kx, kz, ky = round(b['x'] * 2), round(b['z'] * 2), round(b['y'] * 1.41421356 * 2)
    for dx in range(-2, 3):
        for dz in range(-2, 3):
            for dy in (-2, 0, 2):
                for m in index.get((kx + dx, kz + dz, ky + dy), ()):
                    if m == n: continue
                    o = balls[m]
                    d2 = (o['x'] - b['x']) ** 2 + (o['y'] - b['y']) ** 2 + (o['z'] - b['z']) ** 2
                    if abs(d2 - 1.0) < 0.02: yield m


seen, pieces = set(), []
for n in range(len(balls)):
    if n in seen: continue
    seen.add(n); todo = [n]; piece = []
    while todo:
        a = todo.pop(); piece.append(a)
        for m in near(a):
            if m not in seen: seen.add(m); todo.append(m)
    pieces.append(piece)

print(f'{len(balls)} balls in {len(pieces)} separately hanging pieces')
for piece in sorted(pieces, key=len, reverse=True):
    colours = collections.Counter(balls[n]['t'] for n in piece)
    anchors = sum(1 for n in piece if abs(balls[n]['y'] - top) < 1e-3)
    xs = [balls[n]['x'] for n in piece]; zs = [balls[n]['z'] for n in piece]; ys = [balls[n]['y'] for n in piece]
    print(f'  {len(piece):4} balls, {anchors:2} on the glass, x {min(xs):4.1f}..{max(xs):4.1f} z {min(zs):4.1f}..{max(zs):4.1f} '
          f'y {min(ys):4.1f}..{max(ys):4.1f}, colours {dict(sorted(colours.items()))}')
