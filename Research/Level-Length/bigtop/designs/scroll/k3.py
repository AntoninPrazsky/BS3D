from s3 import *
c3 = [((B,), (C,), (Y,)), ((G,), (C,), (Y,)), ((B,), (G,), (Y,))]
fl = lambda A, Bb, Ff, **k: F(12, 7, A, Bb, Ff, **{**dict(hem=9.2, ya=6.4, on=1, lean=.5), **k})
two = [dict(r=7.2, p=2.4, a=0, T=1.3), dict(r=2.9, p=.7, a=60, T=1.0)]
def lev(ws=(5, 7, 5), cs=c3, sh={}, fm={}, fi=((Y,), (R,), (O,)), cu=two, **P): return dict(CURVES=cu, LEAVES=shell(ws, cs, **{**dict(hem=ar(8.5, 1.6), ya=ar(6.2, 1.2)), **sh})+[fl(*fi, **fm)], **P)
V = {}
V['L1'] = lev()
V['L2'] = lev(sh=dict(hem=ar(8.5, 1.3), ya=ar(6.4, 1.0), yb=2.0), fm=dict(hem=9.2, ya=6.6, yb=2.0))
if __name__ == '__main__': go(sys.argv[1:] or list(V), V)
