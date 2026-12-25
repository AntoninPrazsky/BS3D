"""cuts6.py <level.json> <one|two|three|save>: the judge's own re-hang, for any level: singles and all pairs, third cuts from the worst twelve pairs, then what the next cut saves by glass steps. Readings kept in memo-<level>.pkl so it runs in parts."""
import sys, os, re, time, shutil, subprocess, itertools, pickle, math
from concurrent.futures import ThreadPoolExecutor
sys.dont_write_bytecode = True; J = os.path.dirname(os.path.abspath(__file__)); K = os.path.dirname(J); sys.path.insert(0, K)
import measure, model as M
P = os.path.abspath(sys.argv[1]); B = os.path.splitext(os.path.basename(P))[0]; c, d = measure.load(P); hz = d['softness']['hz']; gs = M.groups(c); n = len(gs); MF = f'{J}/memo-{B}.pkl'
memo = pickle.load(open(MF, 'rb')) if os.path.exists(MF) else {}; T0 = time.time(); LIMIT = 520
def hang(files):
    lock = measure.slot('probe', 4)
    try: r = measure.probe(files, 1, 9, 1)
    finally: lock.close()
    return [(float(v[15]) if v[15] != '-' else 9, int(v[7])) for v in r]
def after(s0, *g):
    s = set().union(*g); left = {q: t for q, t in s0.items() if q not in s}; h = M.held(left); return {q: t for q, t in left.items() if q in h}
def neutral(s): return {(x, z, k): 1+int(round((x+k/2)+2*(z+k/2)+3*k)) % 13 for x, z, k in s}
def run(states):
    keys = [frozenset(s) for s in states]; memo[frozenset()] = (9, 0); todo = [k for k in dict.fromkeys(keys) if k not in memo]; w = f'{J}/w-{B}-{os.getpid()}'
    for a in range(0, len(todo), 96):
        if time.time()-T0 > LIMIT: print(f'STOPPED at the time limit, {len(todo)-a} states to go: run again'); shutil.rmtree(w, ignore_errors=True); sys.exit(3)
        jobs = []
        for i, k in enumerate(todo[a:a+96]): os.makedirs(f'{w}/{i}', exist_ok=True); f = f'{w}/{i}/B1-9.json'; M.write(f, neutral(k), hz); jobs.append((k, f))
        ch = [x for x in (jobs[q::4] for q in range(4)) if x]
        with ThreadPoolExecutor(4) as pool:
            for x, r in zip(ch, pool.map(lambda x: hang([f for _, f in x]), ch)):
                for (k, _), v in zip(x, r): memo[k] = v
        pickle.dump(memo, open(MF, 'wb'))
    shutil.rmtree(w, ignore_errors=True); return [memo[k] for k in keys]
name = lambda g: f'{M.NAMES[g[1]]}{g[0]}@{min(k[2] for k in g[2])}-{max(k[2] for k in g[2])}/{math.degrees(math.atan2(sum(k[1] for k in g[2]), sum(k[0] for k in g[2]))) % 360:.0f}'
nm = [name(g) for g in gs]; cut = lambda s: after(c, *(gs[i][2] for i in s)); lab = lambda s: '+'.join(nm[i] for i in s)
one = [(i,) for i in range(n)]; two = list(itertools.combinations(range(n), 2))
def told(tag, S):
    r = run([cut(s) for s in S]); v = sorted((x, l, s) for (x, l), s in zip(r, S))
    print(f'{B} {tag}: {len(v)}, within 1 of the line {sum(x < 1 for x, *_ in v)}, under it {sum(x < 0 for x, *_ in v)}, over 1 under {sum(x < -1 for x, *_ in v)}, over 2 under {sum(x < -2 for x, *_ in v)}, LOST at once {sum(l for _, l, _ in v)}'); print('   worst', '; '.join(f'{lab(s)} {x:.1f}{" LOST" if l else ""}' for x, l, s in v[:8])); sys.stdout.flush(); return v
sys.stdout.reconfigure(line_buffering=True); print(B, 'as drawn', run([c])[0]); v1 = told('singles', one); v2 = told('pairs', two)
if sys.argv[2] in ('three', 'save'):
    three = list(dict.fromkeys(tuple(sorted(s+(i,))) for _, _, s in v2[:12] for i in range(n) if i not in s)); v3 = told('thirds', three)
if sys.argv[2] == 'save':
    low = [v for v in v1+v2+v3 if v[0] < 0]; seen = set(); pick = []
    for x, l, s in sorted(low):
        key = frozenset(cut(s))
        if key not in seen: seen.add(key); pick.append((x, l, s))
    print('distinct states under the line', len(pick)); S = [(x, l, s, cut(s)) for x, l, s in pick]; G = [M.groups(st) for *_, st in S]
    run([after(st, g[2]) for (*_, st), gg in zip(S, G) for g in gg]); bad = {k: [] for k in range(6)}
    for (x, l, s, st), gg in zip(S, G):
        r = run([after(st, g[2]) for g in gg]); o = []
        for k in range(6):
            ok = [g for (y, _), g in zip(r, gg) if y-.6*k >= 0]; o.append((len(ok), len({g[1] for g in ok})))
            if o[-1][1] < 2: bad[k].append((x, s, o[-1]))
        if len(s) < 3 or x < v3[14][0]: w = min(zip(r, gg), key=lambda a: a[0][0]); print(f'  {x:5.1f} {lab(s)} | saving cuts/colours by glass steps 0-5: '+' '.join(f'{a}/{b}c' for a, b in o)+f' | worst next {name(w[1])} {w[0][0]:.1f}{" LOST" if w[0][1] else ""}')
    for k in range(6): print(f'  glass {k} steps down: {len(bad[k])} of {len(S)} have no saving shot in two colours, {sum(o[0] == 0 for *_, o in bad[k])} none at all')
print(f'{time.time()-T0:.0f} s')
