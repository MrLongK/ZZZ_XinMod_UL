#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""自绘《我的世界》风格附魔书图标（像素风，16x16 逻辑像素 → 128x128 NEAREST 放大）
产物: Mods/ZZZ_XinMod_UL/UIAtlases/ItemIconAtlas/xinEnchBookIcon.png
"""
import os
from PIL import Image

MOD = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
ICON_DIR = os.path.join(MOD, "UIAtlases", "ItemIconAtlas")
ICON_NAME = "xinEnchBookIcon.png"

# 调色板（MC 附魔书的紫金配色）
PAL = {
    ".": None,                 # 透明
    "D": (43, 27, 74, 255),    # 深紫（书脊/描边）
    "P": (99, 61, 156, 255),   # 主紫（封面）
    "p": (126, 87, 194, 255),  # 亮紫（封面高光）
    "W": (232, 226, 200, 255), # 米白（书页）
    "w": (198, 190, 160, 255), # 书页暗部
    "G": (255, 210, 74, 255),  # 金（符文/书扣）
    "g": (196, 148, 32, 255),  # 暗金
}

# 16x16 像素图：一本斜置的紫皮附魔书，封面金色符文，右侧露出书页
ART = [
    "................",
    "..DDDDDDDDDD....",
    ".DDPPPPPPPPPD...",
    ".DPPpppppppPPD..",
    ".DPpGGGGGGGpPD..",
    ".DPpGGpGpGGpPDDW",
    ".DPpGgGgGgGpPDDW",
    ".DPpGGpGpGGpPDDW",
    ".DPpGGGGGGGpPDDW",
    ".DPpppppppppPDDw",
    ".DPPPPPPPPPPPDWW",
    ".DDDDDDDDDDDDDWW",
    "..DGGDDDDDDDWWw.",
    "...ggGG.....WWw.",
    "......Ww...Ww...",
    "................",
]

def build():
    h = len(ART)
    w = len(ART[0])
    for row in ART:
        assert len(row) == w, "像素图行宽不一致"
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = img.load()
    for y, row in enumerate(ART):
        for x, ch in enumerate(row):
            c = PAL[ch]
            if c:
                px[x, y] = c
    # 保持像素锐利：NEAREST 放大到 128
    return img.resize((128, 128), Image.NEAREST)

def main():
    os.makedirs(ICON_DIR, exist_ok=True)
    out = os.path.join(ICON_DIR, ICON_NAME)
    # 铁律：图标名必须全局唯一 —— 先查重
    dup = []
    root = r"E:\Steam\steamapps\common\7 Days To Die"
    for base in (os.path.join(root, "Mods"), os.path.join(root, "Data", "ItemIcons")):
        if not os.path.isdir(base):
            continue
        for dirpath, _, files in os.walk(base):
            if ICON_NAME in files and os.path.abspath(dirpath) != os.path.abspath(ICON_DIR):
                dup.append(os.path.join(dirpath, ICON_NAME))
    if dup:
        print("!! 图标重名，已中止:", dup)
        return
    img = build()
    img.save(out)
    print("SAVED", out, img.size)

if __name__ == "__main__":
    main()
