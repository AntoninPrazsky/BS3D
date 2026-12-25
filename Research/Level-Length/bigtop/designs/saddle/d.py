from s1 import *
from gr import tell
def ring(x,z): return max(abs(x),abs(z))
def make(name,edges=(6.75,5.5,4.25,3.0),eye=1.75,m=2.8,low=9.0,h=.6,hi=(RED,WHITE),lo=(BLUE,CYAN),r=YELLOW,rl=None,sph=YELLOW,spl=YELLOW,tip=RED,tw=6.3,keep=3,s=-1,hz=20,plan=None,soften=0,flip=(0,0),q=0,say=False):
    """edges: inner bound of the rim, then of each ring. sph/spl: rib along the diagonal of the high/low lobes. soften: rounds the low corners"""
    t=7.5; a=(low-m)/t**2
    def ink(x,z,y):
        n=ring(x,z); g=x*z*s
        if g>0 and tip and abs(x)>=tw and abs(z)>=tw: return tip
        if n>edges[0] or (plan and not plan(abs(x)+.75,abs(z)+.75)): return (rl or r) if g>0 else r
        rib=(spl if g>0 else sph)
        if rib and abs(abs(x)-abs(z))<.4: return rib
        i=sum(n<=e for e in edges)-1
        return (lo if g>0 else hi)[(i+(flip[g>0] if abs(x)>abs(z) else 0))%2]
    c=sheet(lambda x,z:m+s*a*x*z,lambda x,z:ring(x,z)>eye and (not plan or plan(abs(x),abs(z))),ink,h)
    c=trim(c,keep)
    for _ in range(q): c={(-z,x,k):v for (x,z,k),v in c.items()}
    save(name,c,hz); 
    if say: tell(c)
    return c
if __name__=='__main__':
    make('d1',tw=6.4,say=True)
    make('d2',edges=(6.75,5.75,4.75,3.75,2.75),sph=None,spl=None,tw=5.9,say=True)
    make('d3',edges=(6.75,5.5,4.25,3.0),spl=None,tw=5.9,lo=(BLUE,CYAN),say=True)
    make('d4',edges=(6.75,5.25,3.5),eye=1.75,tw=5.9,spl=None,sph=None,say=True)
