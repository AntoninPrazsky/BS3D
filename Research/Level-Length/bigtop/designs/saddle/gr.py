import sys,math; sys.dont_write_bytecode=True
from s1 import *; import measure
def tell(c):
    for n,t,g in groups(c): print(f'{NAMES[t]}{n} k{min(q[2] for q in g)}-{max(q[2] for q in g)} at {math.degrees(math.atan2(sum(q[1] for q in g),sum(q[0] for q in g)))%360:.0f} r{math.hypot(sum(q[1] for q in g)/n,sum(q[0] for q in g)/n):.1f}', end=' | ')
    print()
if __name__=='__main__': tell(measure.load(sys.argv[1])[0])
