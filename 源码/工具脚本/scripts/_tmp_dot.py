
import sys, collections
from PIL import Image
im = Image.open(r"C:\\Users\\Administrator\\AppData\\Local\\Temp\\modlens-dsh-paste\\p-mLO2UE\\paste.png").convert("RGB")
W,H = im.size
print("size", W, H)
cx, cy = W//2, H//2
# scan center band for saturated pixels (dot likely colored)
px = im.load()
hits=[]
for y in range(max(0,cy-260), min(H,cy+260), 2):
    for x in range(max(0,cx-340), min(W,cx+340), 2):
        r,g,b = px[x,y]
        mx,mn = max(r,g,b), min(r,g,b)
        if mx-mn > 45 and mx > 110:
            hits.append((x-cx, y-cy, r,g,b))
print("saturated hits:", len(hits))
# cluster by rough color
def key(c):
    r,g,b=c
    if r>180 and 150<g<235 and b<120: return "yellow/gold"
    if r>150 and g<120 and b<120: return "red"
    if b>150 and r<140: return "blue"
    if g>150 and r<150 and b<150: return "green"
    return f"other({r},{g},{b})"
cnt = collections.Counter(key((h[2],h[3],h[4])) for h in hits)
print(cnt.most_common(12))
ys = sorted(hits, key=lambda h:(abs(h[0])+abs(h[1])))[:14]
for h in ys: print("near-center", h)
