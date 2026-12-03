
from PIL import Image
im = Image.open(r"C:\Users\Administrator\AppData\Local\Temp\modlens-dsh-paste\p-mLO2UE\paste.png").convert("RGB")
W,H=im.size; px=im.load(); cx,cy=W//2,H//2
# coarse map of center 220x160: classify each 4px cell by avg color
def cls(r,g,b):
    if r>225 and g>225 and b>225: return 'W'
    if r<60 and g<60 and b<60: return ' '
    if abs(r-g)<22 and abs(g-b)<22: return '.' if r>120 else ' '
    if r>g+35 and r>b+35: return 'R'
    if g>r+30 and g>b+20: return 'G'
    if b>r+30 and b>g+15: return 'B'
    if r>180 and g>140 and b<140: return 'Y'
    if r>120 and g<110 and b>90: return 'M'
    return '?'
for ry in range(-80,81,4):
    row=''
    for rx in range(-110,111,4):
        r=g=b=n=0
        for dy in range(4):
            for dx in range(4):
                p=px[cx+rx+dx,cy+ry+dy]; r+=p[0];g+=p[1];b+=p[2];n+=1
        row+=cls(r//n,g//n,b//n)
    print(f"{ry:+4d} {row}")
