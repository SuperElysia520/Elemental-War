# 重构前项目基线记录（U00b Baseline Metrics）

> **建立时间**：2026-11-30  
> **基线锚点**：基于 `unit-U00a2`（Commit `9e7c3fb`），零业务代码修改  
> **引擎与平台**：Unity `2022.3.62f3c1`（Windows Editor，URP + NGO + Input System `Both [activeInputHandler: 2]`）  
> **关联文档**：`Docs/RefactorAudit.md`、`Docs/CodingRules.md`

---

## 1. 正式场景与测试场景健康基线

通过 `EditorSceneManager.OpenScene` 逐一加载全部场景，遍历根节点与全部子层级（含非激活节点）统计 `Missing Script`、`Missing Prefab`，并对 3 个正式场景逐一实跑 Play Mode 推进 ≥ 15 帧验证：

| 场景路径 | 类型 | 根节点数 | 总对象数 | Missing Script | Missing Prefab | Play Mode 进入与帧推进 | 备注 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| `Assets/Scenes/Login.unity` | 正式 | 6 | 66 | **0** | **0** | **PASS**（推进 16 帧，0 业务报错） | 客户端构建首场景 |
| `Assets/Scenes/GameLobby.unity` | 正式 | 18 | 3,716 | **0** | **0** | **PASS**（未登录态由 `LoginSceneBootstrap` 守卫跳回 `Login`；登录态经 `UnifiedLobbyValidation` 完整推进） | 统一蓝白主页大厅 + Dedicated Server 首场景 |
| `Assets/Scenes/GamePVP.unity` | 正式 | 3 | 989 | **0** | **0** | **PASS**（推进 16 帧，0 业务报错） | 5v5 团队对抗主战斗场景（含 `GamePanel`、`RecordPanel`） |
| `Assets/Scenes/Test/Lobby.unity` | 测试 | 3 | 3 | **0** | **0** | Edit Mode 审计通过 | 挂载 `LobbyTestGUI`（位于同名 `GameObject 'LobbyTestGUI'`，`U09` 移除组件时保留宿主对象） |
| `Assets/Scenes/Test/NetTest.unity` | 测试 | 4 | 4 | **0** | **0** | Edit Mode 审计通过 | 含独立 `NetworkManager` 测试节点 |

> **已知工程级非业务日志基线**：因工程路径 `E:\Unity资产\FPS` 含中文字符，`com.unity.visualscripting@1.9.4` 在每次 Domain Reload 时抛出 2 条固定初始化异常（`BoltCoreConfiguration.LateInitialize` 与 `XmlDocumentation.BackgroundWork` 的 `Illegal byte sequence`）。项目既有校验器（如 `UnifiedLobbyValidation.cs:488`）已将其归类为 `baselineErrors`，重构前后均不计入业务回归错误。

---

## 2. 五项 Editor 自动化校验基线（全绿）

在未触发任何场景/预制体程序化重建菜单（遵守全局禁令）的前提下，完整执行项目内 5 套核心 Editor 校验套件：

| 序号 | 校验入口 | 校验范围 | 静态检查数 | Play Mode 运行时检查数 | 错误数 | 基线结论 |
| :---: | :--- | :--- | :---: | :---: | :---: | :---: |
| **1** | `DemoAlignmentRuntimeValidation.Run()` | `GamePVP` 移动、射击、探头+开镜（Lean+ADS）、死亡相机、多服装/枪械防穿模 | — | **84** | **0** | **PASS** |
| **2** | `UnifiedLobbyBuilder.Validate()` + `UnifiedLobbyValidation.Run()` | `Login → GameLobby` 登录、统一主页、好友/私聊/队聊/入队邀请、衣帽间、武器库、个人主页、建队/匹配/房间浏览 | **17** | **98** | **0** | **PASS** |
| **3** | `LobbyMvcValidation.Audit()` + `LobbyMvcValidation.Run()` | MVC 组合根、页面路由、模态弹窗与离线网关契约（统一主页下自动委托至 `UnifiedLobby` 校验链） | **17** | **98** | **0** | **PASS** |
| **4** | `PvpTacticalHudValidation.Run()` | `GamePVP` 双槽战术武器 HUD、换弹进度弧、`30+1` 膛内弹徽章、快慢机切换、主副武器切枪 | — | **10** | **0** | **PASS** |
| **5** | `SettingsPanelBuilder.Validate()` + `SettingsPanelBuilder.ValidateRuntime()` | 36 项设置行、5 个标签页、音量/画质/帧率/垂直同步持久化、按键冲突互换、切换/长按姿态锁存、动态准星 | **55** | **63** | **0** | **PASS** |

- **运行前置说明**：`SettingsRuntimeValidationProbe.cs:116` 会向未跟踪临时目录 `tmp/SettingsLegacy20261118/runtime-typography.txt` 追加字形统计，首次在新工作区运行 `SettingsPanelBuilder.ValidateRuntime()` 前需确保 `tmp/SettingsLegacy20261118` 目录存在。
- **附加旧脚本核查备注**：`LoginStartupValidation.cs` 未过滤上述 `VisualScripting` 中文路径异常且断言旧版空输入文案 `"请输入"`，属历史辅助脚本，不列入主干 5 项门禁；登录至大厅真实链路统一由第 2/3 项 `UnifiedLobbyValidation`（98 项检查）覆盖。

---

## 3. ParrelSync 双端（Host + Client）联机基线与强门禁矩阵

### 3.1 双端环境配置与实测握手结果

- **主工程（Host 端）**：`E:\Unity资产\FPS`（`ClonesManager.IsClone() == false`）
- **克隆工程（Client 端）**：`E:\Unity资产\FPS_clone_0`
  - 标识与参数：`.clone` 存在，`.parrelsyncarg` = `"client"`（`ClonesManager.IsClone() == true`）
  - 目录映射：`Assets`、`ProjectSettings` 均为 NTFS Junction（`ReparsePoint = true`）；`Packages/manifest.json` 已通过 `ParrelSync.ValidateCopiedFoldersIntegrity.ValidateFolder` 与主工程完全同步一致。
- **双端 NGO 实跑握手验收（`GamePVP.unity`，`UnityTransport 127.0.0.1:17892`）**：
  - 主编辑器启动 `StartHost()` 并生成 `0:Blue:Host_Validator`（`RifleGirl_PVP_Net`）；
  - `FPS_clone_0` 编辑器独立进程启动 `StartClient()` 自动接入，服务器为其生成 `1:Red:Client_Clone0`；
  - 双端 `ConnectedClientsIds.Count == 2`，Client 端实测同步到完整 2 名跨进程 `PvpPlayerCombat` 实例（`["0:Blue:Host_Validator", "1:Red:Client_Clone0"]`），`TeamValue`、`DisplayNameValue`、`CharacterAppearanceData`、`PvpLoadoutData` 网络变量跨进程同步零报错。

### 3.2 单端校验 vs 必须双端（Host + Client）跑的门禁矩阵

> **硬性门禁规则**：任何依赖网络多端同步、RPC 转发、跨端命中判定或房间/队伍状态复制的重构单元，**必须在 `FPS`（Host）+ `FPS_clone_0`（Client）双端环境下完成联机验证后方可进入验收**，严禁仅凭单端 Host 自测放行。

| 验证类别 | 适用校验 / 探针 | 适用重构单元 | 验收最低环境要求 |
| :--- | :--- | :--- | :--- |
| **单端离线可跑** | `SettingsPanelValidation`、`UnifiedLobbyValidation`、`PvpTacticalHudValidation`、`DemoAlignmentRuntimeValidation` | 纯本地配置/数据/UI/死代码清理单元（如 `U01`–`U03`、`U05`、`U07`–`U12`、`U15`–`U19`、`U21`–`U23`、`U25`–`U29`、`U32`、`U34a`、`U35`–`U37`） | 主编辑器单端编译 + 对应离线 Play Mode 校验全绿 |
| **必须双端联机跑（Host + Client）** | `ParrelSync` 双编辑器联机（`FPS` Host + `FPS_clone_0` Client），以及按需配合 `PvpMigrationSmokeProbe` / `LobbyMatchmakingSmokeProbe` | 涉及网络同步、伤害权威、玩家注册表、千行网络类拆分的全部单元：**`U04`、`U06`、`U13`、`U14`、`U20`、`U24`、`U30`、`U31`、`U33`、`U34b`、`U38`** | **必须拉起 `FPS` + `FPS_clone_0` 双端联机**：验证双端连接、远端角色移动/姿态/换装同步、跨端命中扣血与爆头倍率、HUD/计分板/队友名牌双端一致、退房清理零残留 |

---

## 4. `GamePVP` 战斗帧 Profiler 性能基线（重构前）

### 4.1 采集口径

- **采样环境**：Unity `2022.3.62f3c1` Windows Editor Play Mode，场景 `Assets/Scenes/GamePVP.unity`，`QualitySettings.vSyncCount = 0`、`Application.targetFrameRate = -1`、`Time.captureFramerate = 60`（固定逻辑步长 `16.67 ms`，预热 35 帧后连续采集 **60 帧 = 1.00 秒游戏时间**）。
- **采样探针**：`ProfilerRecorder(ProfilerCategory.Memory, "GC Allocated In Frame")` 与 `ProfilerRecorder(ProfilerCategory.Internal, "Main Thread")`。
- **说明**：Editor Play Mode 下 `GC Allocated In Frame` 包含 Unity Editor 宿主每帧固定轮询开销（约 `102.3 KB/帧`，见待机基线）；评估业务热路径优化收益时，同时对比**绝对值**与**相对待机基线的增量（Δ vs Idle）**。

### 4.2 实测数据表

| 采样工况（60 帧窗口） | 总 GC 分配 | 帧均 GC 分配 | 单帧峰值 GC | 相对待机 GC 增量（Δ/帧） | 主线程均值耗时 | 主线程 P95 耗时 | 主线程峰值耗时 | 工况说明与关键归因 |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **持枪静止待机**（`IdleHoldWeapon_60f`） | 6,137,778 B | **102,296.3 B**（~99.9 KB） | 114,061 B | 基线（`0 B`） | **9.031 ms** | 9.744 ms | 11.194 ms | 本地 `RifleGirl_PVP_Net` + `PvpGameHudUI` + `PvpTacticalWeaponHud` 激活待机 |
| **持续连射命中受击盒**（`CombatAutoFireHit_60f`） | 7,415,276 B | **123,587.9 B**（~120.7 KB） | **199,199 B** | **+21,291.6 B/帧**（每发约 **+116.1 KB**） | **11.064 ms** | 13.958 ms | **35.937 ms** | 6m 距离步枪全自动连射 11 发全部命中红方靶标（造成伤害 `312.2`）；主要来自弹道/血花 `Instantiate`、`RaycastAll`/数组分配与 HUD 字符串拼接 |
| **按住 Tab 打开计分板**（`ScoreboardHeldTab_60f`） | 6,263,866 B | **104,397.8 B**（~102.0 KB） | **149,915 B** | **+2,101.5 B/帧** | **9.011 ms** | 10.083 ms | 12.839 ms | 2 名活跃玩家下 `PvpScoreboardUI.RefreshRows()` 每帧调用 `FindObjectsOfType<PvpPlayerCombat>()` 返回新数组 + `Kills/Deaths/HeadshotRate.ToString()` 字符串分配 |
