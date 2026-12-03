
import re, collections
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache"
TTP = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup\Juvupe Valley__My Game2__20261112_000244\Player\EOS_0002dc906dd54c9f9156ab2183d63528.ttp"

# 1) 当前生效的物品名集合（items.xml + item_modifiers.xml 合并结果）
names = set()
for f in ("items.xml", "item_modifiers.xml"):
    txt = open(CACHE + "\\" + f, encoding="utf-8-sig", errors="replace").read()
    for m in re.finditer(r'<item(?:s)?\s|<item_modifier\s', txt):
        pass
    names |= set(re.findall(r'<(?:item|item_modifier)\s+name="([^"]+)"', txt))
print("当前物品/配件名总数:", len(names))
books = sorted(n for n in names if "xinMod_Ench" in n or "xinEnch" in n.lower())
print("当前附魔书类物品/配件:", len(books))

# 2) 存档里出现过的 xin 系名字
b = open(TTP, "rb").read()
strs = set(m.group(1).decode("ascii", "ignore") for m in re.finditer(rb"([A-Za-z0-9_\-]{6,64})", b))
xin_save = sorted(s for s in strs if s.lower().startswith("xin"))
print("存档里出现的 xin 系字符串:", len(xin_save))
missing = [s for s in xin_save if s not in names]
print("存档里出现过、但当前物品表没有的名字（前 25 个）:")
for s in missing[:25]:
    print("   ", s)
print("其中带 Ench 的:", [s for s in missing if "Ench" in s][:20])
