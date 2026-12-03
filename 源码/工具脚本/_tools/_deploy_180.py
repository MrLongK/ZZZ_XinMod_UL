
import hashlib, os, shutil, time
GAME = r"E:\Steam\steamapps\common\7 Days To Die"
src = os.path.join(GAME, r"Mods\ZZZ_XinMod_UL\plugins\XinScopeNV.dll")
new = os.path.join(GAME, r"BepInEx\plugins\XinScopeNV.dll.new")
dst = os.path.join(GAME, r"BepInEx\plugins\XinScopeNV.dll")
def md5(p):
    h = hashlib.md5()
    with open(p,'rb') as f:
        for b in iter(lambda: f.read(65536), b''): h.update(b)
    return h.hexdigest()
print('dst before:', md5(dst), os.path.getsize(dst))
print('new       :', md5(new), os.path.getsize(new))
bak = dst + '.bak_' + time.strftime('%Y%m%d_%H%M%S')
shutil.copy2(dst, bak)
shutil.copy2(new, dst)
os.remove(new)
print('dst after :', md5(dst), os.path.getsize(dst))
log = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_autodeploy_scopenv.log"
open(log, 'a', encoding='utf-8').write("[%s] manual deploy v1.8.0: bak=%s size=%d md5=%s\n" % (
    time.strftime('%Y-%m-%d %H:%M:%S'), os.path.basename(bak), os.path.getsize(dst), md5(dst)))
print('deployed, .new removed')
