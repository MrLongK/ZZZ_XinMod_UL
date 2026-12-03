
import io
TARGET = r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL\Config\item_modifiers.xml"
txt = io.open(TARGET, encoding='utf-8').read()
start = txt.find('\t\t<!-- 夜视（2026-11-09 修正）：必须由「开镜」驱动')
end = txt.find('-->', start) + 3
assert start > 0 and end > start
inner = txt[start:end]
txt = txt[:start] + txt[end:].lstrip('\n')
# 把说明搬到元素外（生成器不保留元素内注释，元素外的会保留）
anchor = '\t\t<!-- 2026-11-09 · 机制部分（含 '
pos = txt.find(anchor)
assert pos > 0
outer = ('\t\t<!-- 夜视触发（2026-11-09）：必须由「开镜」驱动，不能靠手动激活。\n'
         '\t\t     原版 modArmorNightVision 挂 onSelfItemActivate —— 该事件只在玩家对配件 ItemValue 手动 toggle 时发出\n'
         '\t\t     （可激活物品池 UIRadialSystem:421981-422002；配件 Activated 默认 0）⇒ 装镜后要按 F 才亮。\n'
         '\t\t     本件改挂 onSelfAimingGunStart/Stop：EntityPlayerLocal.SetMoveState 在瞄准状态切换处\n'
         '\t\t     FireEvent(onSelfAimingGunStart/Stop)（反编译 :135138-135148），经 Inventory.FireEvent（:152878-152888）\n'
         '\t\t     → ItemValue.FireEvent 转发到全部 Modifications（:163740-163753），故枪上的本配件收得到。\n'
         '\t\t     效果本体仍是原版 ModifyScreenEffect effect_name="NightVision"\n'
         '\t\t     （→ WorldEnvironment.SetNightVision → nightVisionBrightness，:514645-514647 / :318992）。 -->\n')
txt = txt[:pos] + outer + txt[pos:]
io.open(TARGET, 'w', encoding='utf-8', newline='').write(txt)
import xml.etree.ElementTree as ET
ET.parse(TARGET)
print('ok, removed inner comment %d chars, added outer block' % len(inner))
