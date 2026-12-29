# 自定义房间邀请好友 · 普通成员视角

[参考图](01-member-invite.png) 由内置图像生成工具基于项目的[普通成员视角截图](../custom-room-20261222/unity-02-guest.png)生成。图中的邀请入口、筛选和倒计时是设计提案。

## 生成提示词

```text
Use case: ui-mockup. Edit the supplied image 1, my Unity game's custom room screenshot, to create ONE finished widescreen 16:9 game UI reference in Simplified Chinese. It is the exact same screen, now seen as a regular member 小雨 with the new "邀请好友" dialog open on top. Output the whole full-bleed 16:9 screenshot, sharp flat 2D UI at 1920x1080 proportions. No annotations, watermark, browser, phone frame, or mockup presentation.

Background: preserve image 1's flat blue-white low poly training yard, exact full-width blue navigation bar, red and blue team panels, their 5 rows per team, original names and avatars, and bottom map strip. In the top bar, keep "自定义房间", "星野的练习房", "房间号 628415" with copy icon. In the empty space to the right of the room number, add a clearly readable white person-plus icon and "邀请好友" with a short yellow underline for the active tool, then a thin white divider, then a door exit icon and "离开房间" at far right. No settings gear. Keep 星野 as 房主 in red slot 01. Red slot 02 小雨 should have a small blue "我" tab next to the name, pale yellow highlighted row. Lower left red team button is now "当前阵营" with a check mark. Blue team button "切换至蓝队". Lower right status "等待房主开始", smaller "开赛前可自由换边". Preserve rest. Put an even translucent cool-navy dim layer over the game below the top bar, keeping the two teams clearly recognizable behind the dialog. Let the top bar stay bright.

FOCAL POINT: a single large centered opaque warm-white invitation dialog in the project's existing graphic style, covering the central VS and overlapping inner portions of the two team boards. Bounds about 50% of screen width and 74% screen height, centered from y=14% to y=88%. Clean straight edges with a single chamfer cut at bottom right, subtle cool drop shadow. Bright saturated cobalt blue #006FDD header, one short yellow vertical slash at left, large rounded bold white Chinese title "邀请好友", small two-person glyph followed by "房间人数 5/10" aligned near the right and a clear white X close icon at far right. A very subtle darker blue angular pattern at the right of the header only. Precise clean graphic shapes like a real game, neatly aligned.
Inside, horizontal toolbar on white: two text tabs on the left, selected bold blue "全部好友" with short blue underline, unselected muted navy "可邀请 (2)" beside it, on right a pale ice-blue inset search field with magnifying glass icon and placeholder "搜索昵称 / UID".
Below are EXACTLY FIVE evenly spaced, airy rows separated by fine pale blue horizontal rules. Left aligned distinct colorful square anime or animal profile portraits. To the right of each avatar a bold navy name, and below the name a small colored presence dot and smaller status label. At the far right, align all action buttons on the same vertical axis, approximately 175 by 60 px in 1080p. Active buttons are bright flat sunny yellow #FFE34C with a chamfered bottom-right corner, small dark navy paper plane send icon and bold navy "邀请". Precisely these rows from top to bottom:
1. White-haired anime portrait, name "初雪", green dot "大厅", yellow send icon button "邀请".
2. Orange tabby cat portrait, name "橘子汽水", green dot "大厅", identical yellow send icon button "邀请".
3. Dark blue-haired portrait, name "北辰", green dot "大厅", a muted light-blue disabled rectangle with blue check mark and "已邀请 01:36".
4. The same avatar as red player 03 in reference, name "柚子", red dot "红队", muted blue-gray text "已在房间" at right, no active button.
5. Monochrome gray fox avatar, name "晚风", gray dot "离线", muted gray text "不可邀请" at right, no active button.
At bottom inside the dialog a narrow pale blue footer with small blue info circle icon and one line of medium size blue text exactly "房间成员均可邀请好友，邀请在 2 分钟内有效". No other actions or text.
Important: this is a polished bright anime FPS game's crisp functional overlay matching the supplied original UI closely. Use its same heavy round simplified Chinese sans-serif typeface, deep navy #193B69 ink, consistent precise spacing and comfortable optical hierarchy, restrained flat colors. Keep all text legible and correctly spelled, especially “邀请好友”. Do not add a second large headline, any extra page, feature, 3D characters, callout, keyboard hints or decorations.
```
