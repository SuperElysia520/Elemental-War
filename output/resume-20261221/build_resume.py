# -*- coding: utf-8 -*-
"""Build a one-page, ATS-friendly enhanced resume from the user's original DOCX.

The original file is never modified. Its photo, page geometry, theme and base
fonts are retained; the body copy and visual hierarchy are rebuilt.
"""

from copy import deepcopy
from pathlib import Path

from docx import Document
from docx.enum.text import WD_TAB_ALIGNMENT
from docx.opc.constants import RELATIONSHIP_TYPE as RT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Emu, Pt, RGBColor


SOURCE = Path(r"D:\zly\desktop\张澜耀_Unity游戏客户端开发 - 副本.docx")
OUTPUT = Path(r"D:\zly\desktop\张澜耀_Unity游戏客户端开发_项目增强版.docx")

# Palette: deep navy for structure, restrained blue for links/dates, gold for
# a small accent. Body copy stays near-black for comfortable reading/printing.
NAVY = "17365D"
BLUE = "1F628E"
GOLD = "B8892E"
TEXT = "202C39"
MUTED = "526477"
RULE = "B7C9D9"

BODY_PT = 8.55
LEAD_PT = 8.55
LINE_PT = 12.05


def rgb(hex_string: str) -> RGBColor:
    return RGBColor.from_string(hex_string)


def style_run(run, size=BODY_PT, bold=None, color=TEXT, italic=None):
    """Set run properties directly; CJK and Latin glyphs keep their own fonts."""
    run.font.size = Pt(size)
    run.font.name = "Arial"
    run._element.get_or_add_rPr().rFonts.set(qn("w:eastAsia"), "微软雅黑")
    if bold is not None:
        run.bold = bold
    if italic is not None:
        run.italic = italic
    if color:
        run.font.color.rgb = rgb(color)
    return run


def add_text(paragraph, text, **kwargs):
    return style_run(paragraph.add_run(text), **kwargs)


def set_borders(paragraph, **edges):
    """Add WordprocessingML borders in schema order.

    Each keyword is an edge name (top/left/bottom/right); each value is
    (size_eighths_pt, color, space_pt).
    """
    p_pr = paragraph._p.get_or_add_pPr()
    p_bdr = p_pr.find(qn("w:pBdr"))
    if p_bdr is None:
        p_bdr = OxmlElement("w:pBdr")
        # pBdr precedes shd/tabs/spacing/ind in CT_PPr.
        p_pr.insert_element_before(
            p_bdr,
            "w:shd",
            "w:tabs",
            "w:spacing",
            "w:ind",
            "w:jc",
            "w:rPr",
        )
    for edge in ("top", "left", "bottom", "right"):
        if edge not in edges:
            continue
        size, color, space = edges[edge]
        element = OxmlElement(f"w:{edge}")
        element.set(qn("w:val"), "single")
        element.set(qn("w:sz"), str(size))
        element.set(qn("w:space"), str(space))
        element.set(qn("w:color"), color)
        p_bdr.append(element)


def shade(paragraph, fill):
    p_pr = paragraph._p.get_or_add_pPr()
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill)
    # shd follows pBdr and precedes tabs/spacing in CT_PPr.
    p_pr.insert_element_before(
        shd,
        "w:tabs",
        "w:spacing",
        "w:ind",
        "w:jc",
        "w:rPr",
    )


def add_hyperlink(paragraph, url, display, size=8.35):
    """Add a real external hyperlink with the same typography as the footer."""
    part = paragraph.part
    rid = part.relate_to(url, RT.HYPERLINK, is_external=True)
    hyperlink = OxmlElement("w:hyperlink")
    hyperlink.set(qn("r:id"), rid)
    new_run = OxmlElement("w:r")
    r_pr = OxmlElement("w:rPr")
    r_fonts = OxmlElement("w:rFonts")
    r_fonts.set(qn("w:ascii"), "Arial")
    r_fonts.set(qn("w:hAnsi"), "Arial")
    r_fonts.set(qn("w:eastAsia"), "微软雅黑")
    r_pr.append(r_fonts)
    color = OxmlElement("w:color")
    color.set(qn("w:val"), BLUE)
    r_pr.append(color)
    sz = OxmlElement("w:sz")
    sz.set(qn("w:val"), str(int(round(size * 2))))
    r_pr.append(sz)
    sz_cs = OxmlElement("w:szCs")
    sz_cs.set(qn("w:val"), str(int(round(size * 2))))
    r_pr.append(sz_cs)
    # No underline: link colour alone carries affordance in this print layout.
    u = OxmlElement("w:u")
    u.set(qn("w:val"), "none")
    r_pr.append(u)
    new_run.append(r_pr)
    text = OxmlElement("w:t")
    text.text = display
    new_run.append(text)
    hyperlink.append(new_run)
    paragraph._p.append(hyperlink)
    return hyperlink


doc = Document(str(SOURCE))
section = doc.sections[0]
USABLE_WIDTH = section.page_width - section.left_margin - section.right_margin

# Keep paragraphs 0–2 (the first contains the original floating ID photo),
# remove only the old body copy, then rebuild it using the retained theme.
for old_paragraph in list(doc.paragraphs)[3:]:
    old_paragraph._element.getparent().remove(old_paragraph._element)

assert len(doc.paragraphs) == 3
name_p, intent_p, contact_p = doc.paragraphs

# ------------------------------ Masthead ---------------------------------
# There are two runs in the name paragraph: the drawing-bearing run stays
# untouched; the second run is the name text.
name_run = name_p.runs[-1]
assert name_run.text == "张澜耀"
style_run(name_run, size=22, bold=True, color=NAVY)
name_p.paragraph_format.space_before = Pt(0)
name_p.paragraph_format.space_after = Pt(0.8)
name_p.paragraph_format.line_spacing = 1.0

intent_p.clear()
style_run(
    intent_p.add_run("意向岗位：Unity 游戏客户端开发　｜　2028 届本科"),
    size=10.1,
    bold=True,
    color=BLUE,
)
intent_p.paragraph_format.space_before = Pt(0)
intent_p.paragraph_format.space_after = Pt(1.2)
intent_p.paragraph_format.line_spacing = 1.0

contact_p.clear()
style_run(
    contact_p.add_run("183-8199-0185　｜　3213236125@qq.com"),
    size=8.6,
    color=MUTED,
)
contact_p.paragraph_format.space_before = Pt(0)
contact_p.paragraph_format.space_after = Pt(3.5)
contact_p.paragraph_format.line_spacing = 1.0

# --------------------------- Profile highlight ----------------------------
profile = doc.add_paragraph()
profile.paragraph_format.left_indent = Pt(5)
profile.paragraph_format.right_indent = Pt(4)
profile.paragraph_format.first_line_indent = Pt(0)
profile.paragraph_format.space_before = Pt(2.8)
profile.paragraph_format.space_after = Pt(0)
profile.paragraph_format.line_spacing = Pt(12.3)
profile.paragraph_format.keep_together = True
set_borders(profile, left=(26, GOLD, 8))
shade(profile, "F3F7FB")
add_text(profile, "个人优势", size=8.9, bold=True, color=NAVY)
add_text(profile, "　", size=8.9, color=RULE)
add_text(
    profile,
    "2028 届信息安全本科 · 2 段 Unity 客户端实习。独立完成 5V5 联机 FPS 的客户端、"
    "Dedicated Server 与后端，贯通“登录云档案—组队匹配—专服对局—战绩结算”；"
    "兼具角色、镜头与 UI 表现力，以及网络同步、后端一致性经验，能独立交付可运行的"
    "客户端、专服与后端产物。",
    size=8.7,
    color=TEXT,
)


# ------------------------------ Builders ---------------------------------
def section_heading(title, before=5.0, after=2.0):
    p = doc.add_paragraph()
    pf = p.paragraph_format
    pf.left_indent = Pt(4.2)
    pf.right_indent = Pt(0)
    pf.first_line_indent = Pt(0)
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    pf.line_spacing = Pt(14.0)
    pf.keep_with_next = True
    # Thin cool-blue rule across the page + a short gold accent at the left.
    set_borders(p, left=(22, GOLD, 4), bottom=(5, RULE, 1))
    add_text(p, title, size=10.5, bold=True, color=NAVY)
    return p


def role_line(parts, date, before=1.0, after=0.25):
    """One-line organization/role left, right-tabbed date in blue."""
    p = doc.add_paragraph()
    pf = p.paragraph_format
    pf.left_indent = Pt(0)
    pf.right_indent = Pt(0)
    pf.first_line_indent = Pt(0)
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    pf.line_spacing = Pt(13.5)
    pf.keep_with_next = True
    pf.tab_stops.add_tab_stop(USABLE_WIDTH, WD_TAB_ALIGNMENT.RIGHT)
    for text, opts in parts:
        add_text(p, text, **opts)
    p.add_run("\t")
    add_text(p, date, size=8.65, bold=False, color=BLUE)
    return p


def plain_line(lead, body, before=0, after=0.3, indent=0, size=8.38):
    p = doc.add_paragraph()
    pf = p.paragraph_format
    pf.left_indent = Pt(indent)
    pf.right_indent = Pt(0)
    pf.first_line_indent = Pt(0)
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    pf.line_spacing = Pt(11.65)
    pf.keep_with_next = False
    if lead:
        add_text(p, lead, size=size, bold=True, color=NAVY)
    add_text(p, body, size=size, bold=False, color=MUTED if lead else TEXT)
    return p


def bullet(lead, body, after=0.55):
    """Hanging bullet with a bold navy lead-in and dark body text."""
    p = doc.add_paragraph()
    pf = p.paragraph_format
    pf.left_indent = Pt(14.2)
    pf.right_indent = Pt(0)
    pf.first_line_indent = Pt(-8.1)
    pf.space_before = Pt(0)
    pf.space_after = Pt(after)
    pf.line_spacing = Pt(LINE_PT)
    pf.tab_stops.add_tab_stop(Pt(14.2), WD_TAB_ALIGNMENT.LEFT)
    add_text(p, "•\t", size=9.6, bold=True, color=BLUE)
    add_text(p, lead, size=LEAD_PT, bold=True, color=NAVY)
    add_text(p, body, size=BODY_PT, bold=False, color=TEXT)
    return p


# ----------------------------- Education ---------------------------------
section_heading("教育经历", before=5.2, after=1.8)
role_line(
    [
        ("绵阳师范学院", dict(size=9.15, bold=True, color=NAVY)),
        ("　｜　信息安全 · 本科", dict(size=9.0, bold=False, color=TEXT)),
    ],
    "2024.08 – 2028.08",
)
plain_line(
    "主修课程：",
    "数据结构与算法、数据库原理、C# 程序设计应用、操作系统、计算机网络",
    after=0.2,
    size=8.35,
)

# ----------------------------- Internships -------------------------------
section_heading("实习经历", before=4.6, after=1.6)
role_line(
    [
        ("上海视初文化科技有限公司", dict(size=9.05, bold=True, color=NAVY)),
        ("　｜　Unity 游戏开发实习生", dict(size=9.0, bold=True, color=BLUE)),
    ],
    "2026.09 – 2026.11",
)
plain_line(
    "项目背景：",
    "四人第一人称联机派对游戏，围绕道具交互、财物争夺与睡眠博弈；协助主程负责 Buff 模块与 UI 迭代。",
    after=0.75,
    size=8.36,
)
bullet(
    "配置驱动 Buff：",
    "基于配置表实现添加、叠层、持续时间刷新与到期移除，处理优先级及互斥规则，为道具造成的角色属性变化提供统一入口。",
)
bullet(
    "属性管线与解耦：",
    "将 Buff 运行时规则与 Unity 组件分离，统一加法、乘法与覆盖类修饰，按“基础值 + 修饰值”计算最终属性，避免不同道具重复编写修改逻辑。",
)
bullet(
    "业务 UI 与多语言：",
    "参与大厅、房间、战斗 HUD 与结算界面迭代，完成玩家信息、排名展示和房间密码显隐；接入中英文切换、房间名多语言校验及长文本布局适配。",
    after=0.9,
)

role_line(
    [
        ("重庆不再犹豫网络科技有限公司", dict(size=9.05, bold=True, color=NAVY)),
        ("　｜　Unity 游戏客户端开发实习生", dict(size=9.0, bold=True, color=BLUE)),
    ],
    "2026.05 – 2026.08",
    before=2.0,
)
plain_line(
    "工作内容：",
    "基于 Unity/C# 与公司现有框架参与功能模块和 UI 系统迭代，负责角色数据、游戏状态与界面反馈的联动。",
    after=0.75,
    size=8.36,
)
bullet(
    "状态同步与战斗反馈：",
    "实现角色蓄气状态的数据监听、进度同步、视觉与音效反馈，保证战斗信息及时呈现；完成对应接口联调与缺陷维护。",
)
bullet(
    "ModelShow 与协作交付：",
    "参与角色展示模块开发，完成模型加载、展示控制与界面交互，支撑角色详情及养成；配合策划、美术、服务端和测试完成需求评审、资源验收与版本交付。",
    after=0.9,
)

# ----------------------------- Flagship project --------------------------
section_heading("项目经历", before=4.6, after=1.6)
role_line(
    [
        ("Elemental War", dict(size=9.15, bold=True, color=NAVY)),
        ("　｜　5V5 二次元 FPS", dict(size=9.05, bold=True, color=BLUE)),
        ("（独立开发）", dict(size=8.9, bold=False, color=TEXT)),
    ],
    "2026.03 – 至今",
)
stack = plain_line(
    "技术栈：",
    "Unity 2022.3 · URP · C# · Netcode for GameObjects · Unity Transport · ASP.NET Core / .NET 10",
    after=1.2,
    size=8.22,
)
# Stack is context, not a lead-in label; keep it lighter than the bullets.
for run in stack.runs[1:]:
    run.font.color.rgb = rgb(MUTED)

bullet(
    "全链路架构：",
    "独立负责 Unity 客户端、Windows 无头专服与 ASP.NET Core 后端，打通“登录/云档案 → 组队匹配/自定义房 → 专服对局 → 生涯战绩”完整闭环；以接口、事件和组合根隔离网络、规则与视图，面向多房并发落地客户端、专服、后端三端交付。",
)
bullet(
    "账号与云服务：",
    "实现注册登录、九位 UID、外观/配装云存档、好友社交与战绩服务；采用 PBKDF2（210,000 次迭代 + 随机盐）、仅存令牌摘要、60 秒一次性专服票据、revision 乐观并发与幂等结算保护一致性，并加入请求限流、HTTPS 证书固定和原子落盘。",
)
bullet(
    "匹配与调度：",
    "设计“房主—成员—准备—排队—预约专服—入场”状态机，支持 2–5 人队伍、房名与密码、动态等待估计和失败回滚；通过 UDP 探活选择真实空闲端口，保持队伍完整并随机分配红蓝阵营，避免并发重复占服。",
)
bullet(
    "权威战斗与预测对账：",
    "服务端校验开火序列号、射速、弹药与合法方向，以解析弹道和 ≤25 ms 子步扫掠检测处理初速、重力、阻力、距离衰减及爆头倍率；客户端进行开火与命中表现预测，通过有界 FIFO 账本对权威回包去重、对预测倒地预演并超时回滚，兼顾跟手反馈与一致性。",
)
bullet(
    "角色与武器表现：",
    "在同一具全身骨架上融合本地第一人称与远端第三人称，基于 Unity Humanoid/Animator IK 实现双手持枪、瞄准眼距与近裁面约束；实现突击步枪、狙击枪、手枪及多类瞄具的切枪、换弹、开镜与后坐力反馈，并落地分部位衣柜、染色、双视角试穿及云端配装。",
)
bullet(
    "训练场与工程化：",
    "基于真实战斗链路构建本地 Host 靶场，提供固定/巡逻人形靶、机械翻转靶、压枪弹道墙与实时命中率、爆头率、3 秒滑窗 DPS，并支持整备台快捷换枪与配件组合；配套 Editor 校验、打包脚本及真实服务进程集成测试，105 项断言全部通过。",
    after=0.8,
)

# ----------------------------- Skills ------------------------------------
section_heading("专业技能", before=4.3, after=1.6)
bullet(
    "C# 与架构：",
    "熟悉面向对象、接口、泛型、委托与事件、协程；具备常用设计模式、事件驱动、组合根、数据驱动及 MVC/MVVM 实践，关注 GC、对象池与热路径分配控制，重视模块解耦与可维护性。",
)
bullet(
    "Unity 客户端：",
    "熟悉引擎生命周期、Prefab、场景管理、UGUI、TextMeshPro、Animator/Humanoid IK、CharacterController、物理与粒子；掌握向量、四元数、射线检测和插值，能独立完成 Gameplay 与界面开发。",
)
bullet(
    "资源与工程化：",
    "具备 Addressables/AssetBundle 异步加载、xLua 热更新、移动端包体与加载优化、Editor 工具链和自动化 CI 构建经验；熟练使用 Unity Profiler、Frame Debugger、Git 与 IDE 调试定位问题。",
)
bullet(
    "网络与后端：",
    "熟悉 Netcode for GameObjects、Unity Transport、RPC、NetworkVariable、NetworkList、NetworkTransform 及 Dedicated Server；具备权威战斗、状态同步、预测对账与 ASP.NET Core REST、持久化、鉴权/限流、HTTPS 实践经验。",
    after=1.4,
)

# ----------------------------- Portfolio footer ---------------------------
section_heading("作品链接", before=4.0, after=1.4)
links = doc.add_paragraph()
links.paragraph_format.left_indent = Pt(0)
links.paragraph_format.right_indent = Pt(0)
links.paragraph_format.space_before = Pt(0)
links.paragraph_format.space_after = Pt(0)
links.paragraph_format.line_spacing = Pt(12.0)
add_text(links, "GitHub　", size=8.35, bold=True, color=NAVY)
add_hyperlink(links, "https://github.com/SuperElysia520/Elemental-War", "github.com/SuperElysia520/Elemental-War")
add_text(links, "　｜　", size=8.35, color=RULE)
add_text(links, "B 站实机 Demo　", size=8.35, bold=True, color=NAVY)
add_hyperlink(links, "https://www.bilibili.com/video/BV1Bg8Q6pEc9/", "bilibili.com/video/BV1Bg8Q6pEc9")

# Document metadata helps the user recognise this as a distinct revision.
doc.core_properties.title = "张澜耀｜Unity 游戏客户端开发简历（项目增强版）"
doc.core_properties.subject = "求职简历｜Unity 游戏客户端开发｜2028 届"
doc.core_properties.author = "张澜耀"
doc.core_properties.keywords = "Unity, C#, 游戏客户端, 网络同步, Dedicated Server, ASP.NET Core"

OUTPUT.parent.mkdir(parents=True, exist_ok=True)
doc.save(str(OUTPUT))
print(f"saved: {OUTPUT} ({OUTPUT.stat().st_size} bytes)")
print(f"paragraphs: {len(doc.paragraphs)}; tables: {len(doc.tables)}; section usable width: {Emu(USABLE_WIDTH).cm:.3f} cm")
