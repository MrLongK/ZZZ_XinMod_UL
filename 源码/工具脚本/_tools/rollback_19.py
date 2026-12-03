
"""一键回滚：把 82 件版本放回 Config，并清 item_modifiers 缓存。"""
import shutil, os
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
SAFE = W + r"\backups\display_unify_20261112\item_modifiers.xml.v82_full_before_delete"
CUR = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
CACHE = r"C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\XmlCache\item_modifiers.xml"
shutil.copyfile(SAFE, CUR)
if os.path.exists(CACHE):
    os.remove(CACHE)
import re
print("已回滚：Config 现有 %d 个 item_modifier；缓存已清" % len(re.findall(r'<item_modifier\s+name="', open(CUR, encoding='utf-8').read())))
