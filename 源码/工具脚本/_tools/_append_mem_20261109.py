
import io
p = r"D:\\我的资料\\Agent工作区\\七日杀MOD制作工作区\\MEMORY.md"
io.open(p, 'a', encoding='utf-8').write('\n' + io.open(r"D:\\我的资料\\Agent工作区\\七日杀MOD制作工作区\\_tools\\_mem_append_20261109.md", encoding='utf-8').read())
print('memory appended')
