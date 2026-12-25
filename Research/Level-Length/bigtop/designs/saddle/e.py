from d import *
W5=(6.75,5.75,4.75,3.75,2.75); W4=(6.75,5.5,4.25,3.0)
if __name__=='__main__':
    make('e1',edges=W4,low=8.4,spl=None,tw=5.4,m=2.7)
    make('e2',edges=W5,low=8.4,spl=None,tw=5.4,m=2.7)
    make('e3',edges=W5,low=8.4,sph=None,spl=None,tw=5.4,m=2.7,flip=(1,0))
    make('e4',edges=W4,low=8.4,spl=YELLOW,tw=5.4,m=2.7)
