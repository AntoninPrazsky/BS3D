"""Measures a level file against what the owner's verdicts say.  measure.py <level.json> [--shots=36 --step=7] [--deals=16] [--rest=<state.json>,...]
Prints the shape, the best few shots' take, the play probe's row at that budget, and the gates it fails. --rest adds how far
sockets hang open at rest, for the level and for the state files named (the level with parts already shot away)."""
from concurrent.futures import ThreadPoolExecutor
import sys, os, json, re, subprocess, shutil, time, msvcrt, collections
sys.dont_write_bytecode = True
K = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, K)
REPO = os.path.dirname(os.path.dirname(os.path.dirname(K)))
LEVELGEN = f'{REPO}/Tools/LevelGen/bin/Release/net10.0/LevelGen.dll'          # dotnet build Tools\\LevelGen -c Release
TESTS = f'{REPO}/Tests/BS3D.Tests/bin/Release/net10.0/BS3D.Tests.dll'        # dotnet build Tests\\BS3D.Tests -c Release, for --rest=
def probe(files, shots, step, deals):
    """The play probe's rows for these files, in columns: [7] lost at the line, [15] the closest the lowest ball came to it."""
    out = subprocess.run(['dotnet', LEVELGEN, '--playfile='+','.join(files), f'--pressure={shots},{step}', f'--deals={deals}'], capture_output=True, text=True).stdout
    r = [l.replace('%', '').split() for l in out.splitlines() if re.match(r'^ +- \S', l)]
    if len(r) != len(files): raise SystemExit('PROBE FAILED '+out[-800:])
    return r
import model as M
def slot(kind, n):
    """Waits for one of n places, so that agents measuring at once do not overload the machine."""
    os.makedirs(f'{K}/locks', exist_ok=True)
    while True:
        for i in range(n):
            f = open(f'{K}/locks/{kind}{i}', 'a+')
            try: f.seek(0); msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1); return f
            except OSError: f.close()
        time.sleep(1)
def load(path):
    d = json.load(open(path, encoding='utf-8-sig')); c = {}
    for P in d['map']['b']:
        for C in P:
            for l, b in enumerate(C):
                if b: k = len(C)-1-l; c[b['x']-M.GRID/2, b['z']-M.GRID/2, k] = b['t'] if b.get('k') != 2 else 'glass'
    top = min(q[2] for q in c); return {(x, z, k-top): t for (x, z, k), t in c.items()}, d
if __name__ == '__main__':
    a = [x for x in sys.argv[1:] if not x.startswith('--')]; o = dict(x[2:].split('=', 1) for x in sys.argv[1:] if x.startswith('--'))
    if not a: sys.exit(__doc__)
    path = os.path.abspath(a[0]); shots = int(o.get('shots', 36)); step = int(o.get('step', round(shots/5))); deals = o.get('deals', '16')
    c, d = load(path); g = M.groups(c); fail = []
    col = collections.Counter(t for _, t, _ in g); print(os.path.basename(path), len(c), 'balls,', len(g), 'groups, of under 3 balls:', sum(n < 3 for n, *_ in g), '| anchors', sum(q[2] == 0 for q in c), '| lowest course', max(q[2] for q in c), '| hz', d.get('softness', {}).get('hz'))
    print('  groups by colour:', ', '.join(f'{M.NAMES[t] if t != "glass" else t} {n} ({sum(v == t for v in c.values())} balls)' for t, n in col.most_common()), '| sizes', [n for n, *_ in g])
    files = ','.join([path] + [os.path.abspath(f) for f in o.get('rest', '').split(',') if f])
    def cheap(): return subprocess.run([sys.executable, '-B', f'{REPO}/Research/Level-Length/cheapest-shots.py', '--shots=5', path], capture_output=True, text=True).stdout.strip().splitlines()[-1]
    def play():
        lock = slot('probe', 4)
        try: return probe([path], shots, step, deals)[0]
        finally: lock.close()
    def rest():
        if 'rest' not in o: return ''
        lock = slot('rest', 2)
        try: return subprocess.run(['dotnet', 'vstest', TESTS, '--TestCaseFilter:FullyQualifiedName~TheReportSaysWhichSocketsHangOpenAtRest', '--logger:console;verbosity=detailed'], capture_output=True, text=True, env=dict(os.environ, BS3D_REST_STRETCH='1', BS3D_SHOT_PUSH_LEVELS=files)).stdout
        finally: lock.close()
    with ThreadPoolExecutor(3) as pool: r, p, t = [f.result() for f in [pool.submit(cheap), pool.submit(play), pool.submit(rest)]]
    take = [int(v) for v in re.findall(r'(\d+) %', r)]; print('  best 1 to 5 shots take', take, '% of the balls')
    if take[0] > 15: fail.append(f'one shot takes {take[0]} % (15 at most)')
    if take[4] > 50: fail.append(f'five shots take {take[4]} % (50 at most)')
    n = int(deals)
    v = dict(cleared=int(p[6]), line_lost=int(p[7]), out=int(p[8]), median=p[9], range=p[10], nowhere=int(p[12]), hidden=int(p[13]), top=int(p[14]), line=float(p[15]), calls=float(p[16]), swing=float(p[17]), swings=float(p[18]), haul=float(p[19]), tail=float(p[20]) if p[20] != '-' else 99)
    print(f'  play probe, {n} deals at {shots} shots and the glass every {step}:', ', '.join(f'{k} {x}' for k, x in v.items()))
    if v['line'] > -1: fail.append(f"no threat: the lowest ball came no nearer than {v['line']} (promoted ones go 2 to 4 UNDER, that is -2 to -4)")
    if v['calls'] < 1: fail.append(f"{v['calls']} close calls a deal (promoted ones 1.4 to 2.6)")
    if v['line_lost'] > n*.38: fail.append(f"{v['line_lost']} of {n} deals lost at the line (6 of 16 at most)")
    if v['out'] > n*.19: fail.append(f"{v['out']} of {n} out of shots (3 of 16 at most: raise the budget or lose groups)")
    if v['tail'] > 5: fail.append(f"{v['tail']} shots of cleaning up at the end (5 at most; the promoted ones 1 to 5)")
    if v['nowhere'] > 6: fail.append(f"{v['nowhere']} % of rounds with nowhere to go")
    if sum(k < 3 for k, *_ in g): fail.append('groups of one or two balls')
    if 'rest' in o:
        for l in t.splitlines():
            m = re.match(r'^ (\S+)\s+(?:\S.*?\s+)?(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d\.\d+)\s', l)
            if m:
                print(f'  at rest: {m[1]:<22} widest socket {m[7]} of a ball open ({m[5]} over a twentieth, {m[6]} over a tenth)')
                if float(m[7]) > (.05 if m[1] == os.path.splitext(os.path.basename(path))[0] else .16): fail.append(f'{m[1]}: a socket {m[7]} open (0.05 as drawn, 0.16 with parts gone)')
    print('  GATES:', 'all passed' if not fail else 'FAILED - ' + '; '.join(fail))
