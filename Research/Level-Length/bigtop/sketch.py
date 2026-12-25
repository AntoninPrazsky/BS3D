"""sketch.py <level.json> [<more.json> ...]: a quick picture of a level as the gun sees it, from eight bearings an eighth of the round apart
(top row 0, 45, 90, 135 degrees, bottom row 180 to 315), beside each file as <name>.sketch.png. A few seconds, no game: use it
for every draft, and look.ps1 (the real game) for the ones worth keeping. The bar under each picture is the line a ball may not cross."""
import sys, math, zlib, struct, os
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import measure, model as M
RGB = {1:(214,26,30),2:(30,150,50),3:(48,84,190),4:(236,226,200),5:(20,190,170),6:(214,20,160),7:(240,190,20),8:(30,30,34),9:(240,120,20),10:(120,70,35),11:(120,135,150),12:(24,34,100),13:(120,125,30),'glass':(200,225,235)}
W, H, F = 340, 330, 330
def draw(c, bearing):
    px = bytearray((38, 30, 34) * (W*H)); a = math.radians(bearing); s, co = math.sin(a), math.cos(a)
    eye = (0, -13.5, 18.5); aim = (0, -5.0, 0); f = [aim[i]-eye[i] for i in range(3)]; n = math.hypot(*f); f = [v/n for v in f]
    r = (1, 0, 0); u = (0, -f[2], f[1])                                  # the camera's right and up (it looks along -z and up)
    def proj(p):
        d = [p[i]-eye[i] for i in range(3)]; z = sum(d[i]*f[i] for i in range(3)); return W/2+F*d[0]/z, H/2-F*(d[1]*u[1]+d[2]*u[2])/z, z
    balls = []
    for (x, z, k), t in c.items(): X, Z = x*co-z*s, x*s+z*co; balls.append((*proj((X, -k*M.S-.5, Z)), t))
    for X in range(-90, 91):                                               # the line, 17 courses under the glass, on the axis
        sx, sy, _ = proj((X/10, -17*M.S-1, 0)); i = (int(sy)*W+int(sx))*3
        if 0 <= sx < W and 0 <= sy < H: px[i:i+3] = bytes((230, 40, 40))
    for sx, sy, z, t in sorted(balls, key=lambda b: -b[2]):
        R = F*.5/z; col = RGB[t]; fog = max(.45, min(1, 1.25-(z-14)/22))
        for y in range(max(0, int(sy-R)), min(H, int(sy+R)+2)):
            for x in range(max(0, int(sx-R)), min(W, int(sx+R)+2)):
                dx, dy = (x-sx)/R, (y-sy)/R; q = dx*dx+dy*dy
                if q < 1:
                    l = fog*(.42+.58*max(0, (math.sqrt(1-q)*.6-dy*.6-dx*.35))) if q < .86 else fog*.25; i = (y*W+x)*3
                    px[i:i+3] = bytes(min(255, int(v*l*1.15)) for v in col)
    return px
def main():
    for path in sys.argv[1:]:
        c, _ = measure.load(path); tiles = [draw(c, b) for b in range(0, 360, 45)]; raw = bytearray()
        for row in range(2):
            for y in range(H):
                raw.append(0)
                for t in tiles[row*4:row*4+4]: raw += t[y*W*3:(y+1)*W*3]
        ch = lambda k, d: struct.pack('>I', len(d))+k+d+struct.pack('>I', zlib.crc32(k+d)); out = os.path.splitext(path)[0]+'.sketch.png'
        open(out, 'wb').write(b'\x89PNG\r\n\x1a\n'+ch(b'IHDR', struct.pack('>IIBBBBB', W*4, H*2, 8, 2, 0, 0, 0))+ch(b'IDAT', zlib.compress(bytes(raw), 6))+ch(b'IEND', b'')); print(out)
if __name__ == '__main__': main()
