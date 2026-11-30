"""The recolouring check of #1274, summed up: groups against the probe's shots over the variants of each shape.

    variants-fit.py <folder of variants-*.txt>

Each variants-<shape>.txt is the output of `LevelGen --playfile=` over the files recolour.py wrote for one shape
(<shape>-b0.json, the level as shipped, and <shape>-b<n>.json, its brick variants).
"""
import collections, glob, io, os, re, statistics, sys

sys.stdout.reconfigure(encoding='utf-8')
here = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(os.path.abspath(__file__))
row = re.compile(r'^\s+-\s+(\S+)-b(\d)\s+\S+\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\S+)\s+(\S+)')
shapes = collections.defaultdict(list)
for path in glob.glob(os.path.join(here, 'variants-*.txt')):
    for line in io.open(path, encoding='utf-8', errors='replace'):
        m = row.match(line)
        if not m or m.group(9) == '-': continue
        shapes[m.group(1)].append(dict(block=int(m.group(2)), balls=int(m.group(3)), groups=int(m.group(5)), cleared=int(m.group(6)),
                                       sagged=int(m.group(7)), shots=float(m.group(9))))


def fit(xs, ys):
    mx, my = statistics.mean(xs), statistics.mean(ys)
    b = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sum((x - mx) ** 2 for x in xs)
    a = my - b * mx
    st = sum((y - my) ** 2 for y in ys)
    return a, b, (1 - sum((y - (a + b * x)) ** 2 for x, y in zip(xs, ys)) / st) if st else float('nan')


every = []
for shape, rows in sorted(shapes.items()):
    bricks = sorted((r for r in rows if r['block']), key=lambda r: r['groups'])
    control = next(r for r in rows if not r['block'])
    a, b, r2 = fit([r['groups'] for r in bricks], [r['shots'] for r in bricks])
    order = sorted(bricks, key=lambda r: r['groups'])
    rising = all(order[i]['shots'] <= order[i + 1]['shots'] for i in range(len(order) - 1))
    print(f"{shape:8} {control['balls']:4d} balls  as shipped {control['groups']:2d} groups -> {control['shots']:g} shots | bricks: "
          + ', '.join(f"{r['groups']}->{r['shots']:g}" + (f" ({r['cleared']}/8 cleared)" if r['cleared'] < 8 else '') for r in bricks)
          + f" | {b:.2f} shots a group, R2 {r2:.2f}{'' if rising else ', not rising at every step'}")
    every += bricks
a, b, r2 = fit([r['groups'] for r in every], [r['shots'] for r in every])
print(f"all {len(every)} brick variants: shots = {a:.1f} + {b:.2f} x groups, R2 {r2:.2f}")
lo = [r for r in every if r['groups'] <= 12]; hi = [r for r in every if r['groups'] >= 30]
print(f"variants of 12 groups or fewer: median {statistics.median(r['shots'] for r in lo):g} shots (n={len(lo)}); of 30 or more: "
      f"{statistics.median(r['shots'] for r in hi):g} (n={len(hi)})")
