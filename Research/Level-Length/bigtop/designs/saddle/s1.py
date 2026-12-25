import os, sys, math, collections
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(os.path.dirname(HERE)))
from model import *
def sheet(depth, plan, ink, h=.6, keep=4, top=0):
    """cells within h (measured across the sheet) of the surface depth(x,z), inside plan(x,z); ink(x,z,y)->colour"""
    c = {}
    for q in lattice():
        x, y, z = pos(q)
        if not plan(x, z): continue
        Y = depth(x, z); e = .01; gx = (depth(x+e, z)-Y)/e; gz = (depth(x, z+e)-Y)/e
        if abs(y-Y)/math.sqrt(1+gx*gx+gz*gz) <= h: c[q] = ink(x, z, y)
    return c
def trim(c, n=4):
    while True:
        b = [q for q in c if q[2] and sum(u in c for u in near(q)) < n]
        if not b: break
        for q in b: del c[q]
    for q in set(c)-held(c): del c[q]
    return c
def save(n, c, hz=20):
    write(f'{HERE}/{n}.json', c, hz); g = groups(c); print(n, len(c), 'balls', len(g), 'groups', [a for a, *_ in g], 'anchors', sum(q[2] == 0 for q in c), 'low', max(q[2] for q in c)); return n
