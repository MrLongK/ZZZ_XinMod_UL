
import hashlib, os, datetime
for f in ["MEMORY.md", "7DTD-MOD-SPEC.md", "docs/会话总结_2026-11-15_夜间批次.md", "backups/_spec_draft_20261115.md"]:
    p = os.path.join(r"D:/我的资料/Agent工作区/七日杀MOD制作工作区", f)
    raw = open(p, "rb").read()
    print("%-38s %8d B  %5d 行  md5 %s  mtime %s" % (f, len(raw), raw.decode("utf-8").count("\n"),
          hashlib.md5(raw).hexdigest(), datetime.datetime.fromtimestamp(os.path.getmtime(p)).strftime("%Y-%m-%d %H:%M")))
