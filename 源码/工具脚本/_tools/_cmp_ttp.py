
import os
UL = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves_AutoBackup"
def rd(p):
    with open(p, "rb") as f: return f.read()
a = rd(UL + r"\Juvupe Valley__My Game2__20261112_000244\Player\EOS_0002dc906dd54c9f9156ab2183d63528.ttp")
b = rd(UL + r"\Juvupe Valley__My Game2__20261112_175821\Player\EOS_0002dc906dd54c9f9156ab2183d63528.ttp")
print("00:02 大小 %d | 17:58 大小 %d" % (len(a), len(b)))
print("00:02 前 32 字节:", a[:32].hex())
print("17:58 前 32 字节:", b[:32].hex())
n = min(len(a), len(b))
i = next((k for k in range(n) if a[k] != b[k]), None)
print("首个不同字节偏移:", i, "占比 %.1f%%" % (100.0 * (i or 0) / n))
if i is not None:
    print("  00:02 上下文:", a[max(0, i-16):i+16].hex())
    print("  17:58 上下文:", b[max(0, i-16):i+16].hex())
print("尾部是否一致（最后 64 字节）:", a[-64:] == b[-64:])
