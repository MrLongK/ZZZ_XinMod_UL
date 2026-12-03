import io, os
W = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
io.open(os.path.join(W, "7DTD-MOD-SPEC.md"), "a", encoding="utf-8").write(io.open(os.path.join(W, "_tools", "_spec_append_deploy.md"), encoding="utf-8").read())
io.open(os.path.join(W, "MEMORY.md"), "a", encoding="utf-8").write("\n- **XinScopeNV v1.2.0 已部署（2026-11-09）**：BepInEx\\plugins\\XinScopeNV.dll 13312 B（md5 8d6bab…），自启抓日志确认 Loading [XinScopeNV 1.2.0] 后立即关闭；开关 CmdBuf=0 / IdleOff=1 / HidePip=1；待实测虚影是否消失。\n")
print("appended")