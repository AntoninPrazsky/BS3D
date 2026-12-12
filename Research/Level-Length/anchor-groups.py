"""How many same-colour groups touch a level's anchor course: the shots a player needs to cut the whole
cluster off the glass by aiming at the top course alone (each shot matches one group; an anchor ball is
never orphaned). Glass (k == 2) is skipped: it takes the colour of the shot beside it.

usage: python anchor-groups.py <level.json> [...]"""
import json
import sys


def load(path):
    d = json.load(open(path, encoding="utf-8"))
    m = d["map"]
    b = m["b"]
    depth = len(b[0][0])
    offset = m["l"] - depth  # layout sits at the top of the field; even, so parity agrees
    cells = {}
    for x in range(len(b)):
        for z in range(len(b[x])):
            for i in range(depth):
                c = b[x][z][i]
                if c is not None:
                    cells[(x, z, i)] = (c["t"], c.get("k", 0))
    return cells, depth, offset


def neighbours(x, z, i, offset):
    for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        yield x + dx, z + dz, i
    shifted = (i + offset) % 2 == 1
    rng = (0, 1) if shifted else (-1, 0)
    for di in (-1, 1):
        for ax in rng:
            for az in rng:
                yield x + ax, z + az, i + di


def groups(cells, offset):
    seen = {}
    gid = 0
    for start, (t, k) in cells.items():
        if start in seen or k != 0:
            continue
        stack = [start]
        seen[start] = gid
        while stack:
            p = stack.pop()
            for q in neighbours(*p, offset):
                if q in cells and q not in seen and cells[q] == (t, 0):
                    seen[q] = gid
                    stack.append(q)
        gid += 1
    return seen, gid


if __name__ == "__main__":
  for path in sys.argv[1:]:
      cells, depth, offset = load(path)
      seen, n = groups(cells, offset)
      top = [p for p in cells if p[2] == depth - 1]
      anchor = {seen[p] for p in top if p in seen}
      colours = {cells[p][0] for p in top}
      print(f"{path.split('/')[-1]:28s} balls {len(cells):4d}  groups {n:3d}  anchor cells {len(top):3d}  "
            f"anchor groups {len(anchor):3d}  anchor colours {len(colours)}")
