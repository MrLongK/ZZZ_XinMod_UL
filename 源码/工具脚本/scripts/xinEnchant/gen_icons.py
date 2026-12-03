
# -*- coding: utf-8 -*-
"""生成 8 张附魔书图标：160x160 RGBA，16x16 逻辑像素 x10"""
import os
from PIL import Image

OUT = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\UIAtlases\ItemIconAtlas"
os.makedirs(OUT, exist_ok=True)
RIBBON = {"Red":(198,40,40),"Orange":(230,126,34),"Yellow":(241,196,15),"Green":(46,160,67),
          "Cyan":(38,180,200),"Blue":(52,102,208),"Purple":(142,68,173),"White":(236,240,241)}
DARK=(40,28,22,255); SPINE=(82,54,32,255); COVER=(120,82,48,255)
PAGE=(240,232,212,255); PAGE_L=(186,172,144,255); SPARK=(255,236,150,255)
TOP,BOT,L,R = 2,13,3,12          # 书体边框

def draw(color):
    img=Image.new("RGBA",(16,16),(0,0,0,0)); px=img.load(); rib=RIBBON[color]+(255,)
    for y in range(TOP,BOT+1):
        for x in range(L,R+1):
            if x in (L,R) or y in (TOP,BOT): px[x,y]=DARK
            elif x==L+1: px[x,y]=SPINE
            elif x in (R-1,R-1+1): px[x,y]=PAGE
            else: px[x,y]=COVER
    for y in (5,7,9,11):                       # 书口页纹
        px[R-1,y]=PAGE_L
    px[R,TOP]=SPARK                             # 右上高光
    for y in range(TOP,BOT+1):                  # 丝带横贯封面（配色一眼可辨）
        px[7,y]=rib; px[8,y]=rib
    for y in list(range(1,TOP))+list(range(BOT+1,16)):   # 丝带穿出并垂下
        px[7,y]=rib; px[8,y]=rib
    px[7,1]=SPARK; px[8,14]=DARK; px[7,15]=DARK
    for x in (6,9):                             # 丝带两侧暗线
        for y in list(range(1,TOP))+list(range(BOT+1,15)): px[x,y]=DARK
    return img.resize((160,160), Image.NEAREST)

for n in RIBBON:
    p=os.path.join(OUT,"xinEnchBook%s.png"%n); draw(n).save(p)
print("done", len(RIBBON))
