
import hashlib, os, shutil, time
GAME = r"E:\Steam\steamapps\common\7 Days To Die"
src  = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\plugins\XinScopeNV.dll")
new  = os.path.join(GAME, r"BepInEx\plugins\XinScopeNV.dll.new")
dst  = os.path.join(GAME, r"BepInEx\plugins\XinScopeNV.dll")
log  = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_autodeploy_scopenv.log"

def md5(p):
    h = hashlib.md5()
    with open(p, 'rb') as f:
        for b in iter(lambda: f.read(65536), b''): h.update(b)
    return h.hexdigest()

print("before: dst md5 =", md5(dst), "| src md5 =", md5(src))
# 1) 备份现有（旧版）
bak = dst + ".bak_" + time.strftime("%Y%m%d_%H%M%S")
shutil.copy2(dst, bak)
# 2) 用 mod 产物（最新构建）覆盖
shutil.copy2(src, dst)
# 3) 删掉 .new
if os.path.exists(new): os.remove(new)
line = "[%s] manual deploy: bak=%s  dst_md5=%s  src_md5=%s  size=%d" % (
    time.strftime("%Y-%m-%d %H:%M:%S"), os.path.basename(bak), md5(dst), md5(src), os.path.getsize(dst))
open(log, 'a', encoding='utf-8').write(line + "\n")
print("after : dst md5 =", md5(dst))
print("ok, sizes:", os.path.getsize(dst), "| .new exists:", os.path.exists(new))
print("log:", line)
