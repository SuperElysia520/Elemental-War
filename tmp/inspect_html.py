# -*- coding: utf-8 -*-
import pathlib
import sys

from lxml import html as LH

sys.stdout.reconfigure(encoding="utf-8")
path = pathlib.Path(sys.argv[1])
text = path.read_text(encoding="utf-8")
print("length", len(text))
for marker in ['id="toc"', "本周任务", "task-list", "toc-root"]:
    index = text.find(marker)
    print(marker, index)
index = text.find('id="toc"')
print("--- TOC AREA ---")
print(text[max(0, index - 200):index + 1200])
index = text.find("本周任务")
print("--- TASK AREA ---")
print(text[max(0, index - 100):index + 900])

doc = LH.fromstring(text)
print("counts h2/h3/h4", len(doc.xpath("//h2")), len(doc.xpath("//h3")), len(doc.xpath("//h4")))
print("tables/pre", len(doc.xpath("//table")), len(doc.xpath("//pre")))
print("toc anchors", len(doc.xpath('//nav[@id="toc"]//a')))
print("checkboxes", len(doc.xpath('//input[@type="checkbox"]')))
print("task li", len(doc.xpath('//li[contains(@class,"task")]')))
print("first h2", doc.xpath("//h2")[0].text_content()[:100])
print("last h2", doc.xpath("//h2")[-1].text_content()[:100])
