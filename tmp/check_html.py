# -*- coding: utf-8 -*-
import pathlib
import re
import sys

from lxml import html as LH

sys.stdout.reconfigure(encoding="utf-8")
path = pathlib.Path(sys.argv[1])
text = path.read_text(encoding="utf-8")
doc = LH.fromstring(text)

article = doc.xpath("//article")[0]
article_text = article.text_content()

print("== residual markdown ==")
for needle in ["**", "```", "|---", "| ---", "## ", "### ", "- [ ]", "- [x]"]:
    print(repr(needle), article_text.count(needle))

print("== inline code with backticks ==")
bad_code = [c.text_content() for c in article.xpath(".//code") if "`" in (c.text_content() or "")]
print("count", len(bad_code), bad_code[:5])

print("== headings ==")
ids = [h.get("id") for h in article.xpath(".//h2|.//h3|.//h4")]
print("headings", len(ids), "unique", len(set(ids)), "missing id", sum(1 for i in ids if not i))
for h in article.xpath(".//h2"):
    print("H2", h.get("id"), h.text_content().strip()[:70])

print("== tables ==")
bad_tables = []
for index, table in enumerate(article.xpath(".//table"), 1):
    th = table.xpath(".//thead/tr[1]/th")
    width = len(th)
    for row_index, tr in enumerate(table.xpath(".//tbody/tr"), 1):
        cells = tr.xpath("./td")
        if len(cells) != width:
            bad_tables.append((index, row_index, width, len(cells)))
print("tables", len(article.xpath(".//table")), "bad rows", len(bad_tables), bad_tables[:10])

print("== paragraphs with pipes ==")
pipe_paras = [p.text_content()[:100] for p in article.xpath(".//p") if "|" in p.text_content()]
print("count", len(pipe_paras), pipe_paras[:5])

print("== lists ==")
print("ul", len(article.xpath(".//ul")), "ol", len(article.xpath(".//ol")), "li", len(article.xpath(".//li")))
print("task lists", len(article.xpath('.//ul[contains(@class,"task-list")]')), "tasks", len(article.xpath('.//li[contains(@class,"task")]')))

print("== code blocks ==")
for pre in article.xpath(".//pre"):
    code = pre.xpath("./code")
    cls = code[0].get("class") if code else "?"
    print(cls, "chars", len(pre.text_content()))

print("== placeholders ==")
for needle in ["__TITLE__", "__CSS__", "__TOC__", "__BODY__", "__JS__", "__TOC_META__"]:
    print(needle, text.count(needle))

print("== internal anchors ==")
hrefs = [a.get("href") for a in doc.xpath('//nav[@id="toc"]//a')]
missing = [h for h in hrefs if not doc.xpath('//*[@id="%s"]' % h.lstrip("#"))]
print("toc links", len(hrefs), "missing targets", missing[:5])
