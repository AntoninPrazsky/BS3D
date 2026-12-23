"""How much of a level the best few shots can take: the largest share of its balls that one, two, three... shots bring
down, whatever they are dealt and wherever they aim.
Usage: cheapest-shots.py [--shots=N] [--beam=N] <level.json> [<level.json> ...]

The owner on the Bellows (#1389, 2026-12-23): aiming high, a few shots brought down most of the map at once and only the
ceiling's plate was left, so the level felt too simple. The play probe fires what it is dealt and reports a median, which
hides a line a player finds and repeats; this looks for that line.

A landing is any empty cell beside a ball that empty cells join to the outside. It colours the glass it touches, the
whole body, as BallsMap.ColourTransparentGroup does; its group of three or more goes, and what is then tied to nothing
on the glass course falls. It is an upper bound: no aim, no deal, no physics. The search keeps the --beam best states
after every shot, so past the first shot a figure can only be too small. Levels run side by side, one process each."""
import json, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

GLASS = 2
DEAD = {4}      # stone matches nothing


def load(path):
    level = json.load(open(path, encoding='utf-8-sig'))
    cells = {}
    for plane in level['map']['b']:
        for column in plane:
            for l, ball in enumerate(column):
                if ball is not None:
                    cells[(round(ball['x'] * 2), round(ball['z'] * 2), l)] = \
                        'glass' if ball.get('k') == GLASS else ball.get('t')
    return level['name'], cells


def near(c):
    x, z, l = c
    return ((x + 2, z, l), (x - 2, z, l), (x, z + 2, l), (x, z - 2, l),
            (x + 1, z + 1, l + 1), (x + 1, z - 1, l + 1), (x - 1, z + 1, l + 1), (x - 1, z - 1, l + 1),
            (x + 1, z + 1, l - 1), (x + 1, z - 1, l - 1), (x - 1, z + 1, l - 1), (x - 1, z - 1, l - 1))


def landings(cells, top):
    """The empty cells beside a ball that a path of empty cells joins to the outside."""
    xs = [c[0] for c in cells]; zs = [c[1] for c in cells]; low = min(c[2] for c in cells) - 1
    x0, x1, z0, z1 = min(xs) - 3, max(xs) + 3, min(zs) - 3, max(zs) + 3
    parity = {}
    for x, z, l in cells: parity.setdefault(l % 2, (x % 2, z % 2))
    a = parity.get(low % 2) or tuple(1 - p for p in parity[1 - low % 2])
    start = next((x, z, low) for x in (x0, x0 + 1) for z in (z0, z0 + 1) if (x % 2, z % 2) == a)
    seen, edge, found = {start}, [start], []
    while edge:
        c = edge.pop()
        touches = False
        for n in near(c):
            if n in cells: touches = True
            elif n not in seen and x0 <= n[0] <= x1 and z0 <= n[1] <= z1 and low <= n[2] <= top:
                seen.add(n); edge.append(n)
        if touches: found.append(c)
    return found


def shoot(cells, cell, colour, top):
    """What is left after a shot, or None when it takes nothing."""
    glass, edge = set(), [cell]
    while edge:
        for n in near(edge.pop()):
            if n not in glass and cells.get(n) == 'glass': glass.add(n); edge.append(n)
    group, edge = {cell}, [cell]
    while edge:
        for n in near(edge.pop()):
            if n not in group and (n in glass or cells.get(n) == colour): group.add(n); edge.append(n)
    if len(group) < 3: return None
    left = {c for c in cells if c not in group}
    held = {c for c in left if c[2] == top}
    edge = list(held)
    while edge:
        for n in near(edge.pop()):
            if n in left and n not in held: held.add(n); edge.append(n)
    return frozenset(held)


def measure(job):
    path, shots, beam = job
    name, cells = load(path)
    top, whole = max(c[2] for c in cells), len(cells)
    states, line = [frozenset(cells)], []
    for _ in range(shots):
        after = set()
        for state in states:
            if not state: continue
            now = {c: cells[c] for c in state}
            tried = set()
            colours = {t for t in now.values() if t != 'glass'}
            for cell in landings(now, top):
                beside = {now[n] for n in near(cell) if n in now}
                for colour in (colours if 'glass' in beside else beside & colours):
                    # Landings that touch the same balls of the colour and the glass are one shot
                    key = (colour, frozenset(n for n in near(cell) if n in now and now[n] in (colour, 'glass')))
                    if key in tried: continue
                    tried.add(key)
                    left = shoot(now, cell, colour, top)
                    if left is not None: after.add(left)
        if not after: break
        states = sorted(after, key=len)[:beam]
        line.append(100 * (whole - len(states[0])) / whole)
    return f'{name:<12} {whole:>5}  ' + ' '.join(f'{p:5.0f} %' for p in line)


if __name__ == '__main__':
    options = dict(a[2:].split('=') for a in sys.argv[1:] if a.startswith('--'))
    files = [a for a in sys.argv[1:] if not a.startswith('--')]
    shots, beam = int(options.get('shots', 4)), int(options.get('beam', 6))
    print(f'{"level":<12} {"balls":>5}  ' + ' '.join(f'{n:>3} sh.' for n in range(1, shots + 1)))
    with ProcessPoolExecutor(max_workers=8) as pool:
        for row in pool.map(measure, [(f, shots, beam) for f in files]): print(row, flush=True)
