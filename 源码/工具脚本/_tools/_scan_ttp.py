
import re, collections
p = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup\Juvupe Valley__My Game2__20261112_000244\Player\EOS_0002dc906dd54c9f9156ab2183d63528.ttp"
b = open(p, "rb").read()
# 7-bit 编码长度前缀 + ASCII 串：找出所有看起来是"键/名"的串
cands = collections.Counter()
for m in re.finditer(rb"([\x20-\x7e]{4,64})", b):
    s = m.group(1).decode("ascii", "ignore")
    if re.fullmatch(r"[A-Za-z][A-Za-z0-9_.:\-]{3,63}", s):
        cands[s] += 1
print("唯一 ASCII 串数:", len(cands))
keys = [s for s in cands if cands[s] <= 6 and (s.lower().startswith("xin") or "ench" in s.lower() or "meta" in s.lower() or "vuln" in s.lower())]
print("可疑 metadata 键:", keys[:20])
print("高频串（前 20）:", cands.most_common(20))
# 统计 tag 值：search for pattern  key-string  then int32 in 0..3
tags = collections.Counter()
for m in re.finditer(rb"\x03(?:[a-z]{3,6})\x00\x00\x00", b):
    pass
print("文件大小:", len(b))
