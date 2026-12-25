"""settle.py file...: how far the lowest ball sinks by itself after the level opens (the probe without a shot)"""
import sys, os, re, subprocess
sys.dont_write_bytecode = True; J = os.path.dirname(os.path.abspath(__file__)); K = os.path.dirname(J); sys.path.insert(0, K)
import measure, model as M, shutil
F = [os.path.abspath(a) for a in sys.argv[1:]]; w = f'{J}/ws'; G = []
for i, f in enumerate(F):
    c, d = measure.load(f); os.makedirs(f'{w}/{i}', exist_ok=True); M.write(f'{w}/{i}/B1-9.json', {q: 1+int(round((q[0]+q[2]/2)+2*(q[1]+q[2]/2)+3*q[2])) % 13 for q in c}, d['softness']['hz']); G.append((f'{w}/{i}/B1-9.json', 13.2-max(q[2] for q in c)*M.S))
lock = measure.slot('probe', 4)
r = measure.probe([g for g, _ in G], 1, 9, 1); lock.close()
for f, (g, y), v in zip(F, G, r): print(os.path.basename(f), 'drawn', round(y, 2), 'above the line, comes to', v[15], '-> sinks', round(y-float(v[15]), 2))
shutil.rmtree(w)
