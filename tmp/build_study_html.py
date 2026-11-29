#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 docs/技术栈学习路线.md 转成单文件、可离线阅读的 HTML。"""
from __future__ import annotations

import html
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
SRC = ROOT / "docs" / "技术栈学习路线.md"
OUT = pathlib.Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / "docs" / "技术栈学习路线.html"

CJK_RE = re.compile(r"[\u3400-\u9fff\uf900-\ufaff\u3000-\u303f\uff00-\uffef]")


def esc(text: str) -> str:
    return html.escape(text, quote=False)


def is_cjk(ch: str) -> bool:
    return bool(CJK_RE.match(ch))


def plain(text: str) -> str:
    text = re.sub(r"`([^`]*)`", r"\1", text)
    text = re.sub(r"\*\*(.*?)\*\*", r"\1", text)
    text = re.sub(r"(?<!\*)\*(?!\*)(.*?)(?<!\*)\*(?!\*)", r"\1", text)
    text = re.sub(r"\[([^\]]+)\]\([^)]+\)", r"\1", text)
    return text.strip()


def inline(text: str, link: bool = True) -> str:
    """处理行内 code、加粗、斜体、链接；先保护 code，避免被二次转义。"""
    tokens: list[str] = []

    def code_repl(match: re.Match[str]) -> str:
        tokens.append("<code>" + esc(match.group(1)) + "</code>")
        return "\x00%d\x00" % (len(tokens) - 1)

    text = re.sub(r"`([^`]*)`", code_repl, text)
    text = esc(text)
    text = re.sub(r"\*\*(.+?)\*\*", r"<strong>\1</strong>", text)
    text = re.sub(r"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", r"<em>\1</em>", text)
    if link:
        text = re.sub(
            r"\[([^\]]+)\]\(([^)]+)\)",
            lambda m: '<a href="%s">%s</a>' % (html.escape(m.group(2), quote=True), m.group(1)),
            text,
        )
    for index, token in enumerate(tokens):
        text = text.replace("\x00%d\x00" % index, token)
    return text


def split_cells(row: str) -> list[str]:
    """按 | 拆表格单元格，忽略 code span 里的 |。"""
    raw = row.strip()
    if raw.startswith("|"):
        raw = raw[1:]
    if raw.endswith("|"):
        raw = raw[:-1]
    cells: list[str] = []
    current: list[str] = []
    in_code = False
    for ch in raw:
        if ch == "`":
            in_code = not in_code
            current.append(ch)
        elif ch == "|" and not in_code:
            cells.append("".join(current).strip())
            current = []
        else:
            current.append(ch)
    cells.append("".join(current).strip())
    return cells


def is_separator(row: str) -> bool:
    cells = split_cells(row)
    if len(cells) < 2:
        return False
    return all(re.fullmatch(r":?-{3,}:?", cell) for cell in cells)


def is_table_start(lines: list[str], index: int) -> bool:
    if index + 1 >= len(lines):
        return False
    if not lines[index].strip().startswith("|"):
        return False
    return is_separator(lines[index + 1].strip())


def join_paragraph(parts: list[str]) -> str:
    out = ""
    for part in parts:
        part = part.strip()
        if not part:
            continue
        if not out:
            out = part
        elif is_cjk(out[-1]) or is_cjk(part[0]):
            out += part
        else:
            out += " " + part
    return out


def render_table(header: list[str], rows: list[list[str]]) -> str:
    if not header:
        return ""
    width = len(header)
    head = "".join("<th>%s</th>" % inline(cell) for cell in header)
    body_parts: list[str] = []
    for row in rows:
        cells = row + [""] * max(0, width - len(row))
        body_parts.append("<tr>%s</tr>" % "".join("<td>%s</td>" % inline(cell) for cell in cells[:width]))
    return (
        '<div class="table-wrap"><table><thead><tr>%s</tr></thead><tbody>%s</tbody></table></div>'
        % (head, "".join(body_parts))
    )


def render_code(code: str, lang: str) -> str:
    label = {"text": "代码 / 伪代码", "csharp": "C#", "json": "JSON", "js": "JavaScript"}.get(lang, lang or "代码")
    lang_attr = html.escape(lang or "text", quote=True)
    return (
        '<div class="code-block"><div class="code-head"><span class="lang">%s</span>'
        '<button class="copy-btn" type="button">复制</button></div>'
        '<pre><code class="language-%s">%s</code></pre></div>'
        % (esc(label), lang_attr, esc(code))
    )


def starts_block(lines: list[str], index: int) -> bool:
    line = lines[index]
    stripped = line.strip()
    if not stripped:
        return True
    if stripped.startswith("```"):
        return True
    if stripped == "---":
        return True
    if stripped.startswith(">"):
        return True
    if re.match(r"^#{1,4}\s+", line):
        return True
    if re.match(r"^\s*[-*]\s+", line):
        return True
    if re.match(r"^\s*\d+\.\s+", line):
        return True
    if is_table_start(lines, index):
        return True
    return False


def convert(markdown: str) -> tuple[str, str, list[tuple[int, str, str]]]:
    lines = markdown.splitlines()
    total = len(lines)
    body: list[str] = []
    toc: list[tuple[int, str, str]] = []
    title = "FPS 项目技术栈全景学习路线"
    heading_index = 0
    index = 0

    while index < total:
        line = lines[index]
        stripped = line.strip()

        if not stripped:
            index += 1
            continue

        # 一级标题作为页面 hero 标题，不在正文里重复。
        if re.match(r"^#\s+", line) and not re.match(r"^##\s+", line):
            title = plain(re.sub(r"^#\s+", "", line))
            index += 1
            continue

        if stripped.startswith("```"):
            lang = stripped[3:].strip()
            index += 1
            code_lines: list[str] = []
            while index < total and not lines[index].strip().startswith("```"):
                code_lines.append(lines[index])
                index += 1
            index += 1  # 跳过结束 fence
            body.append(render_code("\n".join(code_lines), lang))
            continue

        heading = re.match(r"^(#{1,4})\s+(.*)$", line)
        if heading:
            level = len(heading.group(1))
            text = heading.group(2).strip()
            heading_index += 1
            heading_id = "sec-%d" % heading_index
            body.append(
                '<h%d id="%s" class="h%d">%s<a class="anchor" href="#%s" aria-label="本节链接">#</a></h%d>'
                % (level, heading_id, level, inline(text), heading_id, level)
            )
            if level in (2, 3):
                toc.append((level, heading_id, plain(text)))
            index += 1
            continue

        if stripped == "---":
            body.append("<hr>")
            index += 1
            continue

        if is_table_start(lines, index):
            header = split_cells(lines[index].strip())
            index += 2
            rows: list[list[str]] = []
            while index < total and lines[index].strip().startswith("|"):
                if not is_separator(lines[index].strip()):
                    rows.append(split_cells(lines[index].strip()))
                index += 1
            body.append(render_table(header, rows))
            continue

        # 任务清单 - [ ] / - [x]
        task_match = re.match(r"^\s*-\s*\[([ xX])\]\s+(.*)$", line)
        if task_match:
            items: list[tuple[bool, str]] = []
            while index < total:
                match = re.match(r"^\s*-\s*\[([ xX])\]\s+(.*)$", lines[index])
                if not match:
                    break
                items.append((match.group(1).lower() == "x", match.group(2)))
                index += 1
            body.append('<ul class="task-list">')
            for checked, text in items:
                box = '<input type="checkbox" disabled%s>' % (" checked" if checked else "")
                body.append('<li class="task">%s<span>%s</span></li>' % (box, inline(text)))
            body.append("</ul>")
            continue

        # 无序清单
        if re.match(r"^\s*[-*]\s+", line):
            items = []
            while index < total:
                match = re.match(r"^\s*[-*]\s+(.*)$", lines[index])
                if not match:
                    break
                items.append(match.group(1))
                index += 1
            body.append("<ul>")
            for item in items:
                body.append("<li>%s</li>" % inline(item))
            body.append("</ul>")
            continue

        # 有序清单
        ordered = re.match(r"^\s*(\d+)\.\s+(.*)$", line)
        if ordered:
            items = []
            start = int(ordered.group(1))
            while index < total:
                match = re.match(r"^\s*(\d+)\.\s+(.*)$", lines[index])
                if not match:
                    break
                items.append(match.group(2))
                index += 1
            attr = ' start="%d"' % start if start != 1 else ""
            body.append("<ol%s>" % attr)
            for item in items:
                body.append("<li>%s</li>" % inline(item))
            body.append("</ol>")
            continue

        # 引用块
        if stripped.startswith(">"):
            quote_lines: list[str] = []
            while index < total and lines[index].strip().startswith(">"):
                quote_lines.append(re.sub(r"^\s*>\s?", "", lines[index]).strip())
                index += 1
            body.append("<blockquote><p>%s</p></blockquote>" % "<br>".join(inline(q) for q in quote_lines))
            continue

        # 普通段落
        paragraph: list[str] = []
        while index < total and not starts_block(lines, index):
            paragraph.append(lines[index])
            index += 1
        if paragraph:
            body.append("<p>%s</p>" % inline(join_paragraph(paragraph)))
        else:
            # 兜底：避免任何一行被静默丢弃。
            body.append("<p>%s</p>" % inline(line))
            index += 1

    return title, "\n".join(body), toc


def build_toc(toc: list[tuple[int, str, str]]) -> str:
    entries: list[dict] = []
    for level, heading_id, text in toc:
        if level == 2:
            entries.append({"id": heading_id, "text": text, "children": []})
        elif level == 3 and entries:
            entries[-1]["children"].append({"id": heading_id, "text": text})

    parts: list[str] = ['<ul class="toc-root">']
    for entry in entries:
        parts.append('<li class="toc-item">')
        parts.append('<a class="toc-h2" href="#%s">%s</a>' % (entry["id"], esc(entry["text"])))
        if entry["children"]:
            parts.append('<ul class="toc-sub">')
            for child in entry["children"]:
                parts.append('<li><a class="toc-h3" href="#%s">%s</a></li>' % (child["id"], esc(child["text"])))
            parts.append("</ul>")
        parts.append("</li>")
    parts.append("</ul>")
    return "".join(parts)


CSS = r"""
:root{
  --bg:#f2f5fa;
  --card:#ffffff;
  --ink:#0f172a;
  --muted:#64748b;
  --line:#e2e8f0;
  --blue:#2563eb;
  --blue-dark:#1d4ed8;
  --cyan:#0891b2;
  --amber:#b45309;
  --code:#0b1220;
  --shadow:0 24px 70px rgba(15,23,42,.09);
  --radius:18px;
}
*{box-sizing:border-box}
html{scroll-behavior:smooth}
body{
  margin:0;
  background:
    radial-gradient(900px 480px at 8% -10%,rgba(37,99,235,.10),transparent 60%),
    radial-gradient(700px 420px at 100% 0%,rgba(8,145,178,.08),transparent 55%),
    var(--bg);
  color:var(--ink);
  font-family:"Segoe UI","PingFang SC","Hiragino Sans GB","Microsoft YaHei","Source Han Sans SC",sans-serif;
  font-size:16px;
  line-height:1.85;
  -webkit-font-smoothing:antialiased;
  text-rendering:optimizeLegibility;
}
a{color:var(--blue);text-underline-offset:3px}
::selection{background:#bfdbfe;color:#0f172a}

#progress{
  position:fixed;left:0;top:0;height:3px;width:0;z-index:100;
  background:linear-gradient(90deg,#2563eb,#06b6d4);
  box-shadow:0 0 12px rgba(37,99,235,.55);
}

.hero{
  position:relative;overflow:hidden;color:#eaf2ff;
  background:
    radial-gradient(900px 460px at 12% 18%,rgba(37,99,235,.34),transparent 55%),
    radial-gradient(700px 420px at 88% 0%,rgba(34,211,238,.20),transparent 48%),
    linear-gradient(135deg,#060b14 0%,#0b1a2e 52%,#113451 100%);
  padding:74px 24px 58px;
}
.hero::before{
  content:"";position:absolute;inset:0;pointer-events:none;opacity:.55;
  background-image:
    linear-gradient(rgba(148,197,255,.055) 1px,transparent 1px),
    linear-gradient(90deg,rgba(148,197,255,.055) 1px,transparent 1px);
  background-size:44px 44px;
  mask-image:linear-gradient(to bottom,rgba(0,0,0,.9),transparent 92%);
}
.hero-inner{position:relative;z-index:1;max-width:1180px;margin:0 auto}
.eyebrow{
  display:inline-flex;align-items:center;gap:9px;
  font-size:12px;letter-spacing:.18em;text-transform:uppercase;color:#93c5fd;font-weight:600;
}
.eyebrow::before{content:"";width:26px;height:2px;background:#38bdf8;border-radius:2px}
.hero h1{
  margin:16px 0 14px;max-width:980px;
  font-size:clamp(30px,4.4vw,54px);line-height:1.22;letter-spacing:-.02em;
  font-weight:750;color:#f8fbff;
  text-wrap:balance;
}
.hero .subtitle{
  margin:0 0 14px;font-size:clamp(16px,1.6vw,20px);color:#b9d3f2;font-weight:500;
}
.hero .lead{
  max-width:820px;margin:0;color:#c6d7ee;font-size:15px;line-height:1.85;
}
.chips{display:flex;flex-wrap:wrap;gap:9px;margin:24px 0 28px}
.chip{
  display:inline-flex;align-items:center;gap:6px;
  border:1px solid rgba(147,197,253,.26);background:rgba(59,130,246,.13);
  color:#dbeafe;border-radius:999px;padding:6px 12px;font-size:12.5px;line-height:1.4;
  backdrop-filter:blur(6px);
}
.chip::before{content:"";width:5px;height:5px;border-radius:50%;background:#38bdf8;flex:none}
.hero-actions{display:flex;flex-wrap:wrap;gap:12px}
.btn{
  display:inline-flex;align-items:center;justify-content:center;gap:8px;
  height:42px;padding:0 18px;border-radius:10px;border:1px solid transparent;
  font-family:inherit;font-size:14px;font-weight:600;cursor:pointer;
  transition:transform .15s ease,background .15s ease,border-color .15s ease;
}
.btn:hover{transform:translateY(-1px)}
.btn.primary{background:#2f7cf6;color:#fff;box-shadow:0 10px 26px rgba(47,124,246,.35)}
.btn.primary:hover{background:#4a8df8}
.btn.ghost{background:rgba(255,255,255,.06);color:#e2e8f0;border-color:rgba(255,255,255,.22)}
.btn.ghost:hover{background:rgba(255,255,255,.12)}

.layout{
  max-width:1400px;margin:0 auto;padding:36px 24px 72px;
  display:grid;grid-template-columns:300px minmax(0,1fr);gap:32px;align-items:start;
}

.sidebar{
  position:sticky;top:22px;max-height:calc(100vh - 44px);
  display:flex;flex-direction:column;
  background:rgba(255,255,255,.92);border:1px solid var(--line);
  border-radius:var(--radius);box-shadow:0 12px 34px rgba(15,23,42,.06);
  padding:18px 16px 14px;backdrop-filter:blur(10px);z-index:5;
}
.toc-head{display:flex;align-items:baseline;justify-content:space-between;gap:8px;padding:0 6px 10px}
.toc-head strong{font-size:15px;letter-spacing:.02em}
.toc-head span{font-size:11.5px;color:var(--muted);white-space:nowrap}
.toc-filter{
  width:100%;height:36px;border:1px solid var(--line);border-radius:9px;
  background:#f8fafc;padding:0 11px;font-family:inherit;font-size:13px;color:var(--ink);
  outline:none;margin-bottom:10px;transition:border-color .15s,box-shadow .15s;
}
.toc-filter:focus{border-color:#93c5fd;box-shadow:0 0 0 3px rgba(59,130,246,.13)}
#toc{overflow:auto;margin:0 -6px;padding:0 6px;scrollbar-width:thin}
#toc ul{list-style:none;margin:0;padding:0}
#toc .toc-root > li{margin:2px 0}
#toc a{
  display:block;padding:6px 10px;border-left:2px solid transparent;border-radius:0 8px 8px 0;
  color:#334155;text-decoration:none;font-size:13.2px;line-height:1.5;
  transition:background .12s,color .12s,border-color .12s;
}
#toc a:hover{background:#f1f5f9;color:#0f172a}
#toc a.active{background:#eff6ff;color:var(--blue-dark);border-left-color:var(--blue);font-weight:600}
#toc .toc-sub{margin:2px 0 7px 12px;border-left:1px solid #e8eef7;padding-left:7px}
#toc .toc-sub a{font-size:12.4px;color:#64748b;padding:4px 8px}
#toc .toc-sub a.active{color:var(--blue-dark)}
#toc .match-hidden{display:none}
.sidebar-foot{margin-top:10px;padding:10px 6px 0;border-top:1px solid #eef2f7;color:#94a3b8;font-size:11.5px;line-height:1.6}

.doc{
  min-width:0;background:var(--card);border:1px solid var(--line);
  border-radius:var(--radius);box-shadow:var(--shadow);
  padding:52px 58px 46px;
}
.doc > *:first-child{margin-top:0}
.doc h2{
  position:relative;font-size:clamp(22px,2.3vw,30px);line-height:1.36;font-weight:720;
  margin:58px 0 18px;padding:0 0 0 16px;border-left:6px solid var(--blue);
  scroll-margin-top:22px;letter-spacing:-.01em;
}
.doc h2:first-of-type{margin-top:0}
.doc h3{
  font-size:20px;line-height:1.45;font-weight:680;color:#111c33;
  margin:38px 0 12px;padding-bottom:8px;border-bottom:1px solid var(--line);
  scroll-margin-top:22px;
}
.doc h4{
  font-size:16px;font-weight:700;color:#1e3a8a;letter-spacing:.01em;
  margin:26px 0 8px;scroll-margin-top:22px;
}
.doc .anchor{
  margin-left:8px;color:#cbd5e1;text-decoration:none;font-weight:400;
  opacity:0;transition:opacity .15s,color .15s;
}
.doc h2:hover .anchor,.doc h3:hover .anchor,.doc h4:hover .anchor{opacity:1}
.doc .anchor:hover{color:var(--blue)}
.doc p{margin:12px 0;color:#1e293b}
.doc strong{color:#081226;font-weight:680}
.doc em{color:#334155}
.doc code{
  font-family:"Cascadia Code","JetBrains Mono","SFMono-Regular",Consolas,"Liberation Mono",monospace;
  font-size:.88em;background:#eef4ff;color:#1e3a8a;
  padding:.13em .38em;border-radius:5px;border:1px solid #dbe7fb;white-space:break-spaces;
}
.doc kbd{font-family:inherit;font-size:.85em;background:#f1f5f9;border:1px solid #cbd5e1;border-bottom-width:2px;border-radius:5px;padding:1px 6px}
.doc ul,.doc ol{margin:12px 0;padding-left:1.5em}
.doc li{margin:6px 0;padding-left:.1em}
.doc li::marker{color:#94a3b8}
.doc hr{border:0;border-top:1px dashed #cbd5e1;margin:36px 0}
.doc a{font-weight:500}

.doc blockquote{
  margin:18px 0;padding:16px 20px;border-left:4px solid #3b82f6;border-radius:0 12px 12px 0;
  background:linear-gradient(135deg,#eff6ff 0%,#f8fbff 100%);
  color:#1e3a5f;box-shadow:inset 0 0 0 1px rgba(59,130,246,.06);
}
.doc blockquote p{margin:0;color:inherit;font-size:14.5px;line-height:1.85}

.doc .table-wrap{
  margin:18px 0;border:1px solid var(--line);border-radius:12px;
  overflow:auto;box-shadow:0 1px 0 rgba(15,23,42,.02);
  scrollbar-width:thin;
}
.doc table{width:100%;border-collapse:collapse;font-size:14px;line-height:1.68;min-width:540px}
.doc thead th{
  background:#0f172a;color:#e2e8f0;text-align:left;font-weight:600;
  padding:12px 14px;white-space:nowrap;border-bottom:1px solid #1e293b;
}
.doc tbody td{padding:11px 14px;border-top:1px solid var(--line);vertical-align:top;color:#334155}
.doc tbody tr:nth-child(even){background:#f8fafc}
.doc tbody tr:hover{background:#eff6ff}
.doc tbody td:first-child{color:#0f172a;font-weight:520}

.doc ul.task-list{list-style:none;padding-left:0;margin:14px 0}
.doc ul.task-list li.task{
  display:flex;align-items:flex-start;gap:10px;margin:8px 0;padding:0;
  color:#334155;
}
.doc ul.task-list input[type="checkbox"]{
  flex:none;width:15px;height:15px;margin:.46em 0 0;accent-color:var(--blue);
}

.code-block{
  position:relative;margin:18px 0;border-radius:12px;overflow:hidden;
  background:var(--code);border:1px solid #1e293b;
  box-shadow:0 14px 30px rgba(2,6,23,.16);
}
.code-head{
  display:flex;align-items:center;justify-content:space-between;gap:12px;
  padding:8px 14px;background:#101c2f;border-bottom:1px solid #1e293b;
  color:#93a4bd;font-size:11.5px;letter-spacing:.05em;
}
.code-head .lang{font-family:"Cascadia Code",Consolas,monospace;text-transform:uppercase}
.copy-btn{
  appearance:none;border:1px solid rgba(148,163,184,.28);background:rgba(148,163,184,.08);
  color:#cbd5e1;border-radius:6px;padding:3px 9px;font-family:inherit;font-size:11.5px;
  cursor:pointer;transition:background .15s,color .15s;
}
.copy-btn:hover{background:rgba(148,163,184,.18);color:#fff}
.code-block pre{margin:0;padding:18px 20px;overflow:auto;color:#dbeafe;font-size:13.2px;line-height:1.75;scrollbar-width:thin}
.code-block code{
  background:none;border:0;padding:0;color:inherit;font-size:inherit;
  font-family:"Cascadia Code","JetBrains Mono",Consolas,"Liberation Mono",monospace;
  white-space:pre;
}

#topBtn{
  position:fixed;right:24px;bottom:26px;width:44px;height:44px;border-radius:50%;
  border:1px solid var(--line);background:#fff;color:#334155;font-size:18px;line-height:1;
  box-shadow:0 10px 24px rgba(15,23,42,.16);cursor:pointer;z-index:50;
  opacity:0;pointer-events:none;transform:translateY(10px);transition:opacity .2s,transform .2s;
}
#topBtn.show{opacity:1;pointer-events:auto;transform:none}
#topBtn:hover{background:#f1f5f9}

.doc-footer{
  max-width:980px;margin:26px auto 0;padding:0 6px;
  color:#94a3b8;font-size:12px;text-align:center;line-height:1.8;
}
.doc-footer code{font-size:11.5px;background:#eef2f7;border-color:#e2e8f0;color:#64748b}

@media (max-width:1100px){
  .layout{grid-template-columns:1fr;padding:24px 16px 56px;gap:18px}
  .sidebar{position:static;max-height:none;order:-1}
  #toc{max-height:250px}
  .doc{padding:38px 30px}
  .hero{padding:52px 20px 44px}
}
@media (max-width:640px){
  body{font-size:15.5px}
  .hero{padding:42px 16px 36px}
  .hero h1{font-size:29px}
  .chips{gap:7px}
  .chip{font-size:11.5px;padding:5px 10px}
  .layout{padding:16px 10px 44px}
  .doc{padding:26px 18px 32px;border-radius:14px}
  .doc h2{font-size:22px;margin-top:44px}
  .doc h3{font-size:18px}
  .doc table{font-size:13px;min-width:480px}
  .doc thead th,.doc tbody td{padding:9px 10px}
  .code-block pre{font-size:12.2px;padding:14px}
  #topBtn{right:14px;bottom:16px}
}
@media print{
  body{background:#fff;font-size:10.5pt;line-height:1.6}
  #progress,.sidebar,.hero-actions,.chips,#topBtn,.copy-btn,.anchor{display:none!important}
  .hero{background:#fff!important;color:#000;padding:0 0 16px;border-bottom:2px solid #000}
  .hero::before{display:none}
  .hero h1{font-size:24pt;color:#000}
  .hero .eyebrow{color:#333}
  .hero .subtitle,.hero .lead{color:#222}
  .layout{display:block;max-width:none;padding:0;margin:0}
  .doc{border:0;box-shadow:none;border-radius:0;padding:0}
  .doc h2{break-after:avoid;border-left:4px solid #000;padding-left:10px;margin-top:22pt}
  .doc h3,.doc h4{break-after:avoid}
  .doc table,.doc pre,.doc blockquote{break-inside:avoid}
  .doc a{color:#000;text-decoration:none}
  .doc code{background:#f2f2f2;color:#111;border-color:#ddd}
  .code-block{border:1px solid #bbb;box-shadow:none}
  .code-head{background:#eee;color:#333;border-color:#ccc}
  .code-block pre{background:#f8f8f8;color:#111}
  .code-block code{color:#111}
  @page{margin:16mm 14mm}
}
"""

JS = r"""
(function(){
  var progress = document.getElementById('progress');
  var topBtn = document.getElementById('topBtn');
  var headings = Array.prototype.slice.call(document.querySelectorAll('.doc h2[id], .doc h3[id]'));
  var tocLinks = Array.prototype.slice.call(document.querySelectorAll('#toc a'));
  var linkById = {};
  tocLinks.forEach(function(a){
    var id = a.getAttribute('href').slice(1);
    linkById[id] = a;
  });
  var ticking = false;

  function setActive(id){
    tocLinks.forEach(function(a){ a.classList.remove('active'); a.removeAttribute('aria-current'); });
    var link = linkById[id];
    if(link){ link.classList.add('active'); link.setAttribute('aria-current','true'); }
  }

  function update(){
    var doc = document.documentElement;
    var max = doc.scrollHeight - doc.clientHeight;
    if(progress){ progress.style.width = (max > 0 ? (doc.scrollTop / max) * 100 : 0) + '%'; }
    if(topBtn){ topBtn.classList.toggle('show', doc.scrollTop > 600); }

    var current = headings.length ? headings[0] : null;
    for(var i=0;i<headings.length;i++){
      if(headings[i].getBoundingClientRect().top <= 140){ current = headings[i]; }
      else { break; }
    }
    if(current && current.id){ setActive(current.id); }
    ticking = false;
  }

  function onScroll(){
    if(!ticking){ ticking = true; window.requestAnimationFrame(update); }
  }
  window.addEventListener('scroll', onScroll, {passive:true});
  window.addEventListener('resize', onScroll);
  update();

  if(topBtn){
    topBtn.addEventListener('click', function(){ window.scrollTo({top:0, behavior:'smooth'}); });
  }
  var startBtn = document.getElementById('startBtn');
  if(startBtn){
    startBtn.addEventListener('click', function(){
      var first = document.querySelector('.doc h2');
      if(first){ first.scrollIntoView({behavior:'smooth', block:'start'}); }
    });
  }
  var printBtn = document.getElementById('printBtn');
  if(printBtn){ printBtn.addEventListener('click', function(){ window.print(); }); }

  var filter = document.getElementById('tocFilter');
  if(filter){
    filter.addEventListener('input', function(){
      var q = filter.value.trim().toLowerCase();
      var items = Array.prototype.slice.call(document.querySelectorAll('#toc li'));
      items.forEach(function(li){ li.classList.remove('match-hidden'); });
      if(!q){ return; }
      items.forEach(function(li){
        var a = li.querySelector(':scope > a');
        if(!a){ return; }
        if(a.textContent.toLowerCase().indexOf(q) === -1){ li.classList.add('match-hidden'); }
      });
      // 父级 h2 如果有匹配的子项，不能隐藏。
      Array.prototype.slice.call(document.querySelectorAll('#toc .toc-root > li')).forEach(function(li){
        var visible = Array.prototype.slice.call(li.querySelectorAll('a')).some(function(a){
          return !a.closest('li').classList.contains('match-hidden');
        });
        if(!visible){ li.classList.add('match-hidden'); }
      });
    });
  }

  // 代码块复制按钮（file:// 下也有兜底）。
  Array.prototype.slice.call(document.querySelectorAll('.copy-btn')).forEach(function(btn){
    btn.addEventListener('click', function(){
      var block = btn.closest('.code-block');
      var code = block ? block.querySelector('pre') : null;
      if(!code){ return; }
      var text = code.innerText;
      function done(){
        var old = btn.textContent;
        btn.textContent = '已复制';
        window.setTimeout(function(){ btn.textContent = old; }, 1400);
      }
      if(navigator.clipboard && navigator.clipboard.writeText){
        navigator.clipboard.writeText(text).then(done).catch(function(){ fallback(); });
      } else { fallback(); }
      function fallback(){
        var ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        document.body.appendChild(ta);
        ta.select();
        try { document.execCommand('copy'); done(); } catch(e) { btn.textContent = '复制失败'; }
        document.body.removeChild(ta);
      }
    });
  });
})();
"""


def main() -> None:
    markdown = SRC.read_text(encoding="utf-8")
    title, body, toc = convert(markdown)
    toc_html = build_toc(toc)
    h2_count = sum(1 for level, _, _ in toc if level == 2)
    h3_count = sum(1 for level, _, _ in toc if level == 3)
    toc_meta = "%d 章 · %d 节" % (h2_count, h3_count)

    html_doc = """<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="light">
<meta name="description" content="FPS 项目技术栈全景学习路线：从 Unity 基础、单机 FPS、UI/渲染，到 NGO 联机、专用服务器、UGS 与 ASP.NET Core 后端。">
<title>__TITLE__</title>
<style>
__CSS__
</style>
</head>
<body>
<div id="progress" aria-hidden="true"></div>

<header class="hero">
  <div class="hero-inner">
    <div class="eyebrow">Unity FPS · Tech Stack Roadmap</div>
    <h1>__TITLE__</h1>
    <p class="subtitle">从“能跑”到“能改、能写、能设计”的项目学习地图</p>
    <p class="lead">覆盖 129 个运行时脚本、41 个编辑器工具、NGO 专用服务器、UGS 云档案与 ASP.NET Core 后端；每一层都给出对应文件、练习与验收标准。</p>
    <div class="chips" aria-label="项目关键信息">
      <span class="chip">Unity 2022.3.62f3c1</span>
      <span class="chip">URP 14.0.12</span>
      <span class="chip">NGO 1.15.1</span>
      <span class="chip">.NET 10</span>
      <span class="chip">8 个 Level · 12 周</span>
      <span class="chip">1540 行原稿</span>
    </div>
    <div class="hero-actions">
      <button class="btn primary" id="startBtn" type="button">开始阅读 <span aria-hidden="true">↓</span></button>
      <button class="btn ghost" id="printBtn" type="button">打印 / 导出 PDF</button>
    </div>
  </div>
</header>

<div class="layout">
  <aside class="sidebar" aria-label="章节目录">
    <div class="toc-head"><strong>目录</strong><span>__TOC_META__</span></div>
    <input class="toc-filter" id="tocFilter" type="search" placeholder="筛选章节…" aria-label="筛选章节">
    <nav id="toc">__TOC__</nav>
    <div class="sidebar-foot">提示：Ctrl / Cmd + P 可直接打印为 PDF；代码块右上角可一键复制。</div>
  </aside>

  <main>
    <article class="doc">
__BODY__
    </article>
    <footer class="doc-footer">
      单文件离线版 · 内容来自 <code>docs/技术栈学习路线.md</code> · 可直接分享或打印
    </footer>
  </main>
</div>

<button id="topBtn" type="button" aria-label="回到顶部">↑</button>
<script>
__JS__
</script>
</body>
</html>
"""
    html_doc = (
        html_doc.replace("__TITLE__", esc(title))
        .replace("__CSS__", CSS)
        .replace("__TOC_META__", toc_meta)
        .replace("__TOC__", toc_html)
        .replace("__BODY__", body)
        .replace("__JS__", JS)
    )
    OUT.write_text(html_doc, encoding="utf-8")
    print("wrote", OUT)
    print("bytes", OUT.stat().st_size)
    print("toc", h2_count, "h2", h3_count, "h3")
    print("body chars", len(body))


if __name__ == "__main__":
    main()
