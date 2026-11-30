"""What a level's length follows (#1274): the columns of LevelGen's play table against its shots to a clear, and
against a player's own shots when a Stats.json is given.

    groups-vs-shots.py <play table> [<play table> ...] [--levels <Game/Levels/Levels.json> --stats <Stats.json>]

The tables are the output of `LevelGen --play` (any number of files: the set is usually played as six processes). A
player's Stats.json is that person's save and is never committed: it is named on the command line. Only boards with
one attempt that was a clear are read, because the file holds sums per board.
"""
import argparse, collections, io, json, re, statistics, sys

sys.stdout.reconfigure(encoding='utf-8')
parser = argparse.ArgumentParser()
parser.add_argument('tables', nargs='+')
parser.add_argument('--levels')
parser.add_argument('--stats')
args = parser.parse_args()

ROW = re.compile(r'^\s+(\d+)\s+(\S+)\s+(\S+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\S+)\s+(\S+)\s+(\S+)\s+(\d+)%\s+(\d+)%\s+(\d+)%')
rows = {}
for path in args.tables:
    for line in io.open(path, encoding='utf-8', errors='replace'):
        m = ROW.match(line.rstrip('\n'))
        if not m: continue
        g = m.groups()
        rows[int(g[0])] = dict(number=int(g[0]), name=g[1], block=g[2], balls=int(g[3]), colours=int(g[4]), groups=int(g[5]),
                               cleared=int(g[6]), sagged=int(g[7]), probe=None if g[9] == '-' else float(g[9]), person=None)
rows = [rows[k] for k in sorted(rows)]
print(f'{len(rows)} levels in the table, {sum(1 for r in rows if r["probe"] is not None)} with a clear')

if args.stats and args.levels:
    files = {e['name'].replace(' ', '_'): e['file'] for e in json.load(io.open(args.levels, encoding='utf-8-sig'))['levels']}
    shots = collections.defaultdict(list)
    for board in json.load(io.open(args.stats, encoding='utf-8-sig'))['levels']:
        if board['starts'] == 1 and board['clears'] == 1: shots[board['file']].append(board['shots'])
    for r in rows:
        own = shots.get(files.get(r['name']))
        if own: r['person'] = statistics.median(own)


def rank(v):
    order = sorted(range(len(v)), key=lambda i: v[i]); r = [0.0] * len(v); i = 0
    while i < len(order):
        j = i
        while j + 1 < len(order) and v[order[j + 1]] == v[order[i]]: j += 1
        for k in range(i, j + 1): r[order[k]] = (i + j) / 2.0
        i = j + 1
    return r


def spearman(a, b):
    ra, rb = rank(a), rank(b); ma, mb = statistics.mean(ra), statistics.mean(rb)
    num = sum((x - ma) * (y - mb) for x, y in zip(ra, rb))
    den = (sum((x - ma) ** 2 for x in ra) * sum((y - mb) ** 2 for y in rb)) ** 0.5
    return num / den if den else float('nan')


def fit(xs, ys):
    mx, my = statistics.mean(xs), statistics.mean(ys)
    b = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sum((x - mx) ** 2 for x in xs)
    a = my - b * mx
    miss = sorted(abs(y - (a + b * x)) for x, y in zip(xs, ys))
    r2 = 1 - sum((y - (a + b * x)) ** 2 for x, y in zip(xs, ys)) / sum((y - my) ** 2 for y in ys)
    return a, b, r2, miss[len(miss) // 2], miss[int(len(miss) * 0.9)]


for target in ('probe', 'person'):
    have = [r for r in rows if r[target] is not None]
    if len(have) < 10: continue
    print(f'\n{target} shots, n = {len(have)}')
    for feature in ('groups', 'balls', 'colours'):
        xs, ys = [r[feature] for r in have], [r[target] for r in have]
        a, b, r2, median, p90 = fit(xs, ys)
        print(f'  {feature:8} Spearman {spearman(xs, ys):+.2f}   shots = {a:5.1f} + {b:6.3f} x {feature:8} R2 {r2:.2f}, '
              f'median miss {median:.1f} shots, nine in ten within {p90:.1f}')
    per = sorted(r[target] / r['groups'] for r in have)
    print(f'  shots a group: median {statistics.median(per):.2f}, quartiles {per[len(per) // 4]:.2f} to {per[3 * len(per) // 4]:.2f}')

groups = sorted(r['groups'] for r in rows)
print(f"\ngroups in the set: median {statistics.median(groups):g}, quartiles {groups[len(groups) // 4]} to {groups[3 * len(groups) // 4]}, "
      f"most {groups[-1]}; {sum(1 for g in groups if g >= 30)} levels with 30 or more, {sum(1 for g in groups if g >= 45)} with 45 or more")
have = [r for r in rows if r['probe'] is not None]
a, b, *_ = fit([r['groups'] for r in have], [r['probe'] for r in have])
off = sorted(have, key=lambda r: r['probe'] - (a + b * r['groups']))
print('furthest under the line: ' + ', '.join(f"{r['name']} {r['groups']} groups {r['probe']:g} shots" for r in off[:6]))
print('furthest over the line:  ' + ', '.join(f"{r['name']} {r['groups']} groups {r['probe']:g} shots" for r in off[-6:]))
