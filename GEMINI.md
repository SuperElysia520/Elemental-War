# FPS 项目专属记忆与规则

## 局内外所有 UI 保护与修改规范（全局硬约束）

本规则适用于项目内的**全部局外 UI 与全部局内 UI**，包括但不限于：
- **局外 UI（登录、起名、大厅及各子页面）**：
  - 场景：`Assets/Scenes/Login.unity`、`Assets/Scenes/GameLobby.unity` 中的全部 UI 节点与预制体实例
  - 预制体：`Assets/Resource/UI/Setting/SettingsPanel.prefab`、`Assets/Resources/Customization/Wardrobe.prefab`、`Assets/Resources/Customization/WeaponArsenal.prefab` 及大厅社交/组队/房间/生涯资料等所有界面
  - 编辑器构建/同步脚本：`Assets/Editor/SettingsPanelBuilder.cs`、`Assets/Editor/SettingsUpgradeSynchronizer.cs`、`Assets/Editor/SettingsLobbyStyle.cs`、`Assets/Editor/SettingsPrivacyPageBuilder.cs`、`Assets/Editor/UnifiedLobbyBuilder.cs` 等
- **局内 UI（对局 HUD、聊天、计分板、武器栏、遥测条、局内设置等）**：
  - 场景：`Assets/Scenes/GamePVP.unity` 中的全部 UI 节点与预制体实例
  - 预制体：`Assets/Resources/UI/PvpDarkTacticalHud.prefab`、`Assets/Resources/UI/PvpDarkScoreboard.prefab`、`Assets/Resources/UI/PvpTacticalWeaponHud.prefab`、`Assets/Resources/UI/PvpMatchTelemetryHud.prefab`、`Assets/Resources/UI/PvpInMatchSettingsPanel.prefab` 等
- **共享设置与样式配置**：`Assets/Scripts/UI/Settings/SettingsSchema.cs`、`Assets/Scripts/UI/Hud/PvpDarkGlassTheme.cs` 及各 UI 样式脚本

### 1. 修改任何局内外 UI 前必须提前告知并获得确认
- **任何会修改、重建、同步或在局内/局外任何 UI 中增删改内容的动作，动手前必须先向用户明确说明准备改什么、影响哪些预制体/场景与具体节点，并等待用户确认后再执行。**
- 修改某一块 UI 时，**严禁顺带静默调用**任何会写回其他未授权 UI 预制体或场景的构建器方法（如 `SettingsPanelBuilder.UpgradeKeysAndPrivacy()`、`SettingsPanelBuilder.ApplyLobbyStyle()` 等）。

### 2. 严禁破坏现有局内外 UI 样式
- **修改局内外任何 UI 时，严禁破坏现有 UI 样式**；未涉及的现有节点属性（字体、字号、颜色、坐标、锚点、尺寸、圆角、图标大小、层级顺序等）必须 **100% 保持原样**。
- 严禁运行会批量覆盖现有样式参数的重置或重排脚本。

### 3. 新增或调整内容必须严格遵循现有局内外 UI 样式
- 在局内或局外 UI 中添加新元素、新行或新面板时，**必须先读取目标预制体/场景最新的实测样式数据**（优先直接原样克隆同界面已调好的标准节点，再仅修改必要的业务 ID、文案与事件绑定），严格与当前局内外 UI 的**字体、字号、颜色、位置、锚点、尺寸及间距**保持一致。

---

## 附：局外大厅设置 `SettingsPanel.prefab` 实测样式基准（修改前仍须以预制体最新实时数据为准）
- **左侧导航页签 (`Stage/Navigation/Tab1..Tab6`)**：
  - 按钮尺寸：`292 × 96`，纵向步进间距 `116`（起始 `y = -12`）
  - 页签图标 (`Icon`)：`anchoredPosition = (30, -20)`，`sizeDelta = (60, 60)`
  - 页签标题 (`Chinese`)：字体 `Assets/Resource/UI/Fonts/鸿蒙HarmonyOS_Sans_SC_Bold_爱给网_aigei_com.ttf`，字号 `40`，`anchoredPosition = (106, -12)`，`sizeDelta = (170, 72)`
- **内容区分区标题 (`Viewport/Content/Section*/Chinese`)**：
  - 容器高度：`50`
  - 标题文本：字体 `Assets/Resource/UI/Fonts/锐字云字库粗圆体GBK_爱给网_aigei_com.ttf`，字号 `33`，`anchoredPosition = (22, -3)`，`sizeDelta = (700, 44)`
- **常规设置行 (`GRAPHICS` / `AUDIO` / `CONTROLS` / `KEYBINDINGS` / `PRIVACY`)**：
  - 行尺寸：`1443 × 92`（`LayoutElement` 高度 `92`）
  - 左侧主标题 (`Label`)：字体 `锐字云字库粗圆体GBK_爱给网_aigei_com.ttf`，字号 `28`，`anchoredPosition = (22, -25)`，`sizeDelta = (735, 42)`
  - 右侧控件容器 (`Control`)：`anchoredPosition = (775, -19)`，`sizeDelta = (650, 54)`
  - 控件内文字（滑条 `Value` / 开关 `Value` / 键帽 `Keycap/Label` / 下拉框）：字体 `锐字云字库粗圆体GBK_爱给网_aigei_com.ttf`，字号 `25`（分段选项文字为 `23`）
- **准心页右侧参数紧凑行 (`CROSSHAIR/Viewport/Content/CrosshairEditor/Parameters/*`)**：
  - 行尺寸：`700 × 64`
  - 左侧标题 (`Label`)：字体 `锐字云字库粗圆体GBK_爱给网_aigei_com.ttf`，字号 `21`，`anchoredPosition = (22, -13)`（无副标题行 `(22, -9)`），`sizeDelta = (292, 42)`
