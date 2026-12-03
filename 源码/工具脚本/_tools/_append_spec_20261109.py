
import io
p = r"D:\\我的资料\\Agent工作区\\七日杀MOD制作工作区\\7DTD-MOD-SPEC.md"
txt = io.open(p, encoding='utf-8').read()
add = io.open(r"D:\\我的资料\\Agent工作区\\七日杀MOD制作工作区\\_tools\\_spec_append_20261109.md", encoding='utf-8').read()
io.open(p, 'a', encoding='utf-8').write('\n' + add)
print('appended, total chars', len(txt) + len(add))
