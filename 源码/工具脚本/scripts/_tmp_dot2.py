
from PIL import Image
im = Image.open(r"C:\Users\Administrator\AppData\Local\Temp\modlens-dsh-paste\p-mLO2UE\paste.png").convert("RGB")
W,H=im.size; px=im.load(); cx,cy=W//2,H//2
def yellowish(r,g,b): return r>200 and 150<g<230 and b<130 and r-b>110
pts=[(x,y) for y in range(0,H,1) for x in range(0,W,1) if yellowish(*px[x,y])]
print("yellow pts:", len(pts))
if pts:
    xs=[p[0] for p in pts]; ys=[p[1] for p in pts]
    print("bbox x",min(xs),max(xs),"y",min(ys),max(ys),"center-rel",(min(xs)+max(xs))//2-cx,(min(ys)+max(ys))//2-cy)
    # sample distinct colors
    import collections
    cc=collections.Counter(px[x,y] for x,y in pts)
    print(cc.most_common(8))
# also find bright red small dot candidates near exact center
def reddot(r,g,b): return r>150 and g<90 and b<90
rp=[(x,y) for y in range(cy-120,cy+120) for x in range(cx-160,cx+160) if reddot(*px[x,y])]
if rp:
    xs=[p[0] for p in rp]; ys=[p[1] for p in rp]
    print("red bbox rel", min(xs)-cx,max(xs)-cx, min(ys)-cy,max(ys)-cy, "n",len(rp))
    import collections; print(collections.Counter(px[x,y] for x,y in rp).most_common(5))
