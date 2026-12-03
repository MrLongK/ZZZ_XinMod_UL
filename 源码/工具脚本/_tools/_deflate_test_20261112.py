# -*- coding: utf-8 -*-
import os, zlib, hashlib
Q = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\region_fix_20261112"
B = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy"
def payload_of(p, i=None):
    raw = open(p, "rb").read()
    H = raw[4096:8192]
    i = 15 * 32 + 23
    off = __import__("struct").unpack("<h", H[4*i:4*i+2])[0]
    ln = H[4*i+3]
    if off < 3: return None, 0
    s = off * 4096
    dlen = __import__("struct").unpack("<i", raw[s:s+4])[0]
    return raw[s+16:s+16+dlen], dlen
cands = [
 ("19:03", os.path.join(B, "Saves_AutoBackup", "Juvupe Valley__My Game3__20261112_190308", "Region", "r.-2.-2.7rg")),
 ("19:35", r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\snap_20261112_1942_清理临时存档前\Saves\Juvupe Valley\My Game3\Region\r.-2.-2.7rg"),
 ("19:55", os.path.join(Q, "r.-2.-2.7rg.FIXED1955")),
]
def trydef(pay, tag):
    body = pay[8:]
    for wbits in (15, -15):
        for cut in (0, 4):
            d = zlib.decompressobj(wbits)
            try:
                out = d.decompress(body[cut:])
                eof = d.eof
                print("%-6s ttc=%r ver=%d wbits=%d cut=%d 解出=%d eof=%s unused=%d" % (tag, pay[:4], __import__("struct").unpack("<I", pay[4:8])[0], wbits, cut, len(out), eof, len(d.unused_data)))
                return out
            except Exception as e:
                print("%-6s wbits=%d cut=%d 解压异常 %r" % (tag, wbits, cut, e))
    return None
for tag, p in cands:
    pay, dlen = payload_of(p)
    if pay is None:
        print(tag, "无有效表项"); continue
    out = trydef(pay, tag)
    if out is not None:
        print("   md5(out)=%s  头 32 字节=%s" % (hashlib.md5(out).hexdigest()[:12], out[:32].hex()))
u = open(os.path.join(Q, "error_backup_-40_-48.uncomp.bak"), "rb").read()
print("uncomp.bak size=%d md5=%s 头32=%s" % (len(u), hashlib.md5(u).hexdigest()[:12], u[:32].hex()))
c = open(os.path.join(Q, "error_backup_-40_-48.comp.bak"), "rb").read()
print("comp.bak   size=%d md5=%s 头32=%s" % (len(c), hashlib.md5(c).hexdigest()[:12], c[:32].hex()))