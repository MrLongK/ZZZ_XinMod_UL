
from PIL import Image
from collections import deque
im = Image.open(r"C:\Users\Administrator\AppData\Local\Temp\modlens-dsh-paste\p-mLO2UE\paste.png").convert("RGB")
W,H=im.size; px=im.load(); cx,cy=W//2,H//2
def gold(r,g,b): return r>235 and 165<g<225 and 55<b<130
M=set()
for y in range(0,H,2):
    for x in range(0,W,2):
        if gold(*px[x,y]): M.add((x,y))
seen=set(); comps=[]
for p in list(M):
    if p in seen: continue
    q=deque([p]); seen.add(p); xs=[];ys=[]
    while q:
        x,y=q.popleft(); xs.append(x);ys.append(y)
        for dx,dy in ((4,0),(-4,0),(0,4),(0,-4)):
            n=(x+dx,y+dy)
            if n in M and n not in seen: seen.add(n);q.append(n)
    comps.append((len(xs),min(xs),max(xs),min(ys),max(ys)))
comps.sort(reverse=True)
for c in comps[:14]:
    n,x0,x1,y0,y1=c
    print(f"n={n} bbox=({x0},{y0})-({x1},{y1}) size~{x1-x0}x{y1-y0} centerRel=({(x0+x1)//2-cx},{(y0+y1)//2-cy})")
