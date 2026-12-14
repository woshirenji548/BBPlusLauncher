"""检查 XAML 里绑的事件处理器是否真的存在、参数签名对不对。

自定义控件（MyButton / MyIconButton / MyListItem）的 Click 是 EventHandler，
处理器必须是 (object, EventArgs)，写成 RoutedEventArgs 编译能过、运行时直接
"Failed to create a 'Click' from the text 'xxx'"。
"""
import glob
import re
import sys

XAML = glob.glob("*.xaml") + glob.glob("Pages/*.xaml") + glob.glob("Controls/*.xaml")
CS = glob.glob("*.cs") + glob.glob("Pages/*.cs") + glob.glob("Controls/*.cs")

code = "".join(open(f, encoding="utf-8").read() for f in CS)
sigs = {}
for m in re.finditer(
        r"(?:private|public|protected|internal)\s+(?:async\s+)?void\s+(\w+)\s*\(\s*object\s+\w+\s*,\s*([\w.]+)\s+\w+\s*\)",
        code):
    sigs[m.group(1)] = m.group(2)

# 自定义控件的 Click 是 EventHandler
CUSTOM = re.compile(r"<c:(MyButton|MyIconButton|MyListItem)\b[^>]*?Click=\"(\w+)\"", re.S)
problems = []

for f in XAML:
    txt = open(f, encoding="utf-8").read()
    for m in CUSTOM.finditer(txt):
        name = m.group(2)
        if name not in sigs:
            problems.append((f, name, "找不到这个方法"))
        elif sigs[name] not in ("EventArgs",):
            problems.append((f, name, "参数是 %s，应为 EventArgs" % sigs[name]))

for p in problems:
    print("✗ %s：%s —— %s" % p)
print("检查完毕：%d 个问题" % len(problems))
sys.exit(1 if problems else 0)
