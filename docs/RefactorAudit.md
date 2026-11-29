# Unity FPS 项目重构审计报告（只读诊断）

> **诊断范围说明**：本次仅对工程做只读静态诊断，**未修改、创建或删除任何文件**。经核查，`Assets/Scripts` 下共 **133 个 `.cs` 文件**（总计 **25,672 行**），无任何 `.asmdef` 程序集定义文件；其中超过 300 行硬约束的文件共 **24 个**（最高单文件达 **2,208 行**）。

---

## 一、按目录文件清单（133 个文件）

### 🔴 超过 300 行的超标文件单独汇总（共 24 个）

| 序号 | 文件路径 | 行数 | 超标倍数（按 300 行上限） |
| :--- | :--- | ---: | :--- |
| 1 | 🔴 **[Assets/Scripts/Lobby/LobbyManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs)** | **2208** | 7.36x |
| 2 | 🔴 **[Assets/Scripts/Player/PvpFullBodyController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs)** | **1352** | 4.51x |
| 3 | 🔴 **[Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs)** | **1129** | 3.76x |
| 4 | 🔴 **[Assets/Scripts/Player/PlayerController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs)** | **1048** | 3.49x |
| 5 | 🔴 **[Assets/Scripts/Lobby/LobbyMenuUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs)** | **1000** | 3.33x |
| 6 | 🔴 **[Assets/Scripts/Player/PvpPlayerCombat.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs)** | **912** | 3.04x |
| 7 | 🔴 **[Assets/Scripts/Player/PvpLoadoutCombat.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs)** | **800** | 2.67x |
| 8 | 🔴 **[Assets/Scripts/UI/Mvc/LobbySocialView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs)** | **734** | 2.45x |
| 9 | 🔴 **[Assets/Scripts/UI/Mvc/WeaponArsenalView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs)** | **692** | 2.31x |
| 10 | 🔴 **[Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs)** | **653** | 2.18x |
| 11 | 🔴 **[Assets/Scripts/PvpWeapons/PvpWeaponRig.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponRig.cs)** | **578** | 1.93x |
| 12 | 🔴 **[Assets/Scripts/Player/FirstPersonViewmodel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs)** | **576** | 1.92x |
| 13 | 🔴 **[Assets/Scripts/Lobby/LanDiscovery.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs)** | **507** | 1.69x |
| 14 | 🔴 **[Assets/Scripts/Lobby/LobbyState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyState.cs)** | **495** | 1.65x |
| 15 | 🔴 **[Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs)** | **493** | 1.64x |
| 16 | 🔴 **[Assets/Scripts/Account/AccountClient.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs)** | **438** | 1.46x |
| 17 | 🔴 **[Assets/Scripts/UI/PvpGameHudUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs)** | **436** | 1.45x |
| 18 | 🔴 **[Assets/Scripts/Player/PlayerWeapon.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs)** | **435** | 1.45x |
| 19 | 🔴 **[Assets/Scripts/Lobby/MultiplayerLobbyUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs)** | **347** | 1.16x |
| 20 | 🔴 **[Assets/Scripts/UI/Mvc/LobbyController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyController.cs)** | **344** | 1.15x |
| 21 | 🔴 **[Assets/Scripts/Customization/RifleGirlAppearance.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/RifleGirlAppearance.cs)** | **326** | 1.09x |
| 22 | 🔴 **[Assets/Scripts/Player/PlayerNetworkSync.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs)** | **326** | 1.09x |
| 23 | 🔴 **[Assets/Scripts/Account/LoginSceneController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs)** | **319** | 1.06x |
| 24 | 🔴 **[Assets/Scripts/Customization/CharacterCustomizationUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs)** | **308** | 1.03x |

---

### 1.1 `Assets/Scripts/` 根目录（1 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/ButtonBig.cs](file:///e:/Unity资产/FPS/Assets/Scripts/ButtonBig.cs) | 26 | UI 按钮鼠标悬停放大至 1.1 倍、移出恢复原缩放的指针事件组件。 |

### 1.2 `Assets/Scripts/Account/`（7 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| 🔴 **[Assets/Scripts/Account/AccountClient.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs)** | **438** | 全局常驻账号客户端单例，负责登录注册、云档案读写、票据申请、HTTPS 证书指纹校验及专用服票据/生涯 HTTP 接口。 |
| [Assets/Scripts/Account/AccountClient.Social.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.Social.cs) | 23 | `AccountClient` 分部类扩展，提供 `/api/social` 鉴权 JSON POST 请求协程。 |
| [Assets/Scripts/Account/AccountServiceSettings.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountServiceSettings.cs) | 93 | 账号后端配置 `ScriptableObject`，管理客户端/专用服 URL、超时、环境变量覆盖及证书指纹校验参数。 |
| [Assets/Scripts/Account/GameStartProfileLoader.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/GameStartProfileLoader.cs) | 70 | 大厅启动档案加载器，复用已认证档案或重新拉取云端档案，失败时跳回登录场景。 |
| [Assets/Scripts/Account/LoginSceneBootstrap.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneBootstrap.cs) | 55 | 登录与大厅场景静态引导器，监听场景加载自动挂载 `GameStartProfileLoader` 并提供带消息返回登录页入口。 |
| 🔴 **[Assets/Scripts/Account/LoginSceneController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs)** | **319** | 登录场景控制器，编排注册检查、登录、首次起名、档案拉取、大厅场景异步加载及状态事件分发。 |
| [Assets/Scripts/Account/PvpCareerReporter.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Account/PvpCareerReporter.cs) | 62 | 定义生涯结算数据结构，并实现专用服本地磁盘队列定时重试上报生涯战绩的协程组件。 |

### 1.3 `Assets/Scripts/Base/`（6 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Base/EnemyBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs) | 249 | PVE 敌人基类，混合实现 NavMesh 追击、状态机驱动、受击减速协程、扣血死亡、血花生成与头顶血条 UI 管理。 |
| [Assets/Scripts/Base/EnemyStateBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyStateBase.cs) | 46 | 敌人状态基类，进出状态时向 `MonoManager` 注册/注销每帧回调并提供动画完成度判断。 |
| [Assets/Scripts/Base/PlayerStateBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs) | 82 | 旧版玩家状态基类，向 `MonoManager` 注册每帧回调以计算重力、悬空切换、开镜与跳跃状态转换。 |
| [Assets/Scripts/Base/SingleMonoBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/SingleMonoBase.cs) | 24 | 泛型 `MonoBehaviour` 静态单例基类，维护公共静态字段 `instance`。 |
| [Assets/Scripts/Base/StateBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/StateBase.cs) | 23 | 状态机抽象状态基类，声明 `Init`/`Enter`/`Exit`/`Destory`（原拼写）/`Update` 生命周期接口。 |
| [Assets/Scripts/Base/UIBase.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs) | 96 | 旧版泛型单例 UI 面板基类，用协程驱动 `FadeIn`/`FadeOut` 动画及主菜单退出按钮显隐。 |

### 1.4 `Assets/Scripts/Combat/`（1 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Combat/DamageHitbox.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Combat/DamageHitbox.cs) | 24 | PVE 敌人部位受击盒组件，保存部位伤害倍率并惰性向父节点查找所属 `EnemyBase`。 |

### 1.5 `Assets/Scripts/Customization/`（12 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Customization/AccountCharacterPreview.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/AccountCharacterPreview.cs) | 49 | 监听 `AccountClient.ProfileChanged` 将当前账号外观同步应用到菜单/大厅展示角色模型。 |
| 🔴 **[Assets/Scripts/Customization/CharacterCustomizationUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs)** | **308** | 纯代码构建的旧版全屏角色换装与配装面板，含离屏 3D 预览舞台、拖拽旋转与云端保存。 |
| [Assets/Scripts/Customization/DisplayNameRules.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/DisplayNameRules.cs) | 30 | 玩家昵称字符合法性与中英文混合长度（1–12）校验静态规则类。 |
| [Assets/Scripts/Customization/PlayerAvatarCatalog.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PlayerAvatarCatalog.cs) | 10 | 预设头像资源目录 `ScriptableObject`，按索引返回对应头像 `Sprite`。 |
| [Assets/Scripts/Customization/PlayerAvatarView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PlayerAvatarView.cs) | 27 | 玩家预设头像渲染视图组件，兼容 uGUI `Image` 与 UV 裁切 `RawImage`。 |
| [Assets/Scripts/Customization/PlayerProfileData.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PlayerProfileData.cs) | 154 | 定义云档案、外观、PVP 配装、个人资料、生涯战绩、UID 格式化及匹配准入名单等序列化数据结构。 |
| [Assets/Scripts/Customization/PresetAvatarUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PresetAvatarUI.cs) | 43 | 预设头像选择按钮组组件，根据账号与组队状态控制可用性并提交头像修改。 |
| [Assets/Scripts/Customization/PvpCharacterProfile.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PvpCharacterProfile.cs) | 34 | PVP 玩家网络外观与配装同步 `NetworkBehaviour`，同步 `NetworkVariable` 并驱动 `RifleGirlAppearance`。 |
| 🔴 **[Assets/Scripts/Customization/RifleGirlAppearance.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/RifleGirlAppearance.cs)** | **326** | `RifleGirl` 角色外观表现组件，处理套装/脸型/配色切换、模块化衣柜网格渲染与本地第一人称手臂裁剪切换。 |
| [Assets/Scripts/Customization/WardrobeGeometry.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WardrobeGeometry.cs) | 111 | 衣柜部位拆分网格配置 `ScriptableObject` 及负责蒙皮网格替换与属性块着色的 `WardrobeRenderer`。 |
| [Assets/Scripts/Customization/WardrobeItems.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WardrobeItems.cs) | 78 | 衣柜 8 部位槽位枚举、位压缩编解码及新旧服装预设兼容转换静态规则类。 |
| [Assets/Scripts/Customization/WeaponLoadoutRules.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WeaponLoadoutRules.cs) | 294 | 武器三套预设与瞄具/枪口/下挂配件的位压缩编解码及属性修正系数计算工具类。 |

### 1.6 `Assets/Scripts/Enemy/` 及 `State/`（5 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Enemy/ZombieEnemy.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/ZombieEnemy.cs) | 29 | 丧尸具体敌人类，继承 `EnemyBase` 并将 `EnemyState` 枚举映射到四个具体状态类。 |
| [Assets/Scripts/Enemy/State/ZombieAttackState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/State/ZombieAttackState.cs) | 12 | 丧尸攻击状态半成品，仅播放 `"Attack"` 动画，无伤害判定且从未被其它状态切入。 |
| [Assets/Scripts/Enemy/State/ZombieDeadState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/State/ZombieDeadState.cs) | 24 | 丧尸死亡状态，播放死亡动画并在动画播放完毕后调用 `Clear()` 销毁敌人。 |
| [Assets/Scripts/Enemy/State/ZombieIdleState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/State/ZombieIdleState.cs) | 22 | 丧尸待机状态，清零寻路速度并在玩家超出最小攻击距离时切入 `Move` 状态。 |
| [Assets/Scripts/Enemy/State/ZombieMoveState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/State/ZombieMoveState.cs) | 25 | 丧尸追击状态，驱动 `NavMeshAgent` 追击玩家并在进入攻击距离后切回 `Idle`。 |

### 1.7 `Assets/Scripts/Lobby/` 及 `Editor/`（16 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Lobby/DedicatedServerBootstrap.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/DedicatedServerBootstrap.cs) | 118 | 专用服命令行参数解析与自动加载大厅启动 NGO Dedicated Server 的静态引导器。 |
| [Assets/Scripts/Lobby/GameFlowScenes.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/GameFlowScenes.cs) | 25 | 登录、大厅、PVP 场景名常量定义及 Build Settings 场景可用性校验工具类。 |
| 🔴 **[Assets/Scripts/Lobby/LanDiscovery.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs)** | **507** | 专用服 UDP 房间状态广播响应器与客户端多端口轮询发现、超时剔除及房间缓存组件。 |
| 🔴 **[Assets/Scripts/Lobby/LobbyManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs)** | **2208** | 联机大厅与专用服全局总控上帝类，包揽连接审批、票据鉴权、匹配/自定义建房、场景切换、出生点生成玩家及生涯结算。 |
| 🔴 **[Assets/Scripts/Lobby/LobbyMenuUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs)** | **1000** | 旧版自定义 PVP 房间面板，含房间列表浏览、空闲服轮询建房及纯代码生成的 5v5 选队选角界面。 |
| 🔴 **[Assets/Scripts/Lobby/LobbyState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyState.cs)** | **495** | 房间权威网络状态 `NetworkBehaviour`，同步房间成员外观配装、选队开局 RPC、团队比分与赛后回大厅倒计时。 |
| [Assets/Scripts/Lobby/LobbyTestGUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyTestGUI.cs) | 108 | 基于 `OnGUI` 的早期局域网建房/加房/开局调试界面。 |
| [Assets/Scripts/Lobby/LobbyUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs) | 217 | 早期简易 uGUI/TMP 大厅面板，轮询展示房间与成员文本并提供基础房间操作。 |
| 🔴 **[Assets/Scripts/Lobby/MultiplayerLobbyUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs)** | **347** | 过渡版多人大厅首页控制器，编排组队、房间列表、角色换装弹窗及退队退房流程。 |
| [Assets/Scripts/Lobby/PartyLobbyClient.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs) | 218 | 5 人组队与匹配 HTTP 轮询客户端，匹配成功后自动驱动 `LobbyManager` 连接专用服。 |
| [Assets/Scripts/Lobby/PartyLobbyUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyUI.cs) | 164 | 过渡版 5 人小队面板与公开队伍列表 UI 组件。 |
| [Assets/Scripts/Lobby/PartyMemberSlot.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyMemberSlot.cs) | 31 | 小队成员槽位视图组件，展示成员昵称、房主标记、准备状态、头像与 3D 角色外观。 |
| [Assets/Scripts/Lobby/RoomEntryUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/RoomEntryUI.cs) | 29 | 公开队伍/房间列表单行卡片视图组件。 |
| [Assets/Scripts/Lobby/Editor/LobbySceneBuilder.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/LobbySceneBuilder.cs) | 75 | 一键生成 `LobbyState.prefab` 与早期大厅测试场景的编辑器构建工具。 |
| [Assets/Scripts/Lobby/Editor/PlayerNetworkPrefabBuilder.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/PlayerNetworkPrefabBuilder.cs) | 119 | 生成带 NGO 与 `PvpPlayerCombat` 配置的 PVP 网络玩家预制体并注册到网络预制体表的编辑器工具。 |
| [Assets/Scripts/Lobby/Editor/ViewmodelPrefabBuilder.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/ViewmodelPrefabBuilder.cs) | 114 | 从第三方 FPS 包预制体提取清洗第一人称手臂并挂载 `FirstPersonViewmodel` 的编辑器工具。 |

### 1.8 `Assets/Scripts/Manager/`（3 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Manager/GameManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/GameManager.cs) | 8 | 空壳全局游戏管理器单例，仅暴露 `PlayerModel[]` 公共数组。 |
| [Assets/Scripts/Manager/MonoManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/MonoManager.cs) | 40 | 全局 `Update` 多播委托集中分发器单例，供旧版状态机每帧驱动使用。 |
| [Assets/Scripts/Manager/UIManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/UIManager.cs) | 11 | 空壳全局 UI 管理器单例，仅暴露 `WorldSpaceCanvas` 公共字段供敌人血条挂载。 |

### 1.9 `Assets/Scripts/NetTest/` 及 `Editor/`（3 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/NetTest/NetTestCube.cs](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestCube.cs) | 32 | 网络验证测试方块，服务端协程驱动圆周运动以测试 `NetworkTransform`。 |
| [Assets/Scripts/NetTest/NetTestManager.cs](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestManager.cs) | 80 | 网络验证管理器，按 ParrelSync 克隆标识自动启动 Host/Client 并生成测试方块。 |
| [Assets/Scripts/NetTest/Editor/NetTestSceneBuilder.cs](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/Editor/NetTestSceneBuilder.cs) | 96 | 一键构建 `NetTest` 场景与方块预制体的编辑器工具。 |

### 1.10 `Assets/Scripts/Player/` 及 `State/`（18 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| 🔴 **[Assets/Scripts/Player/FirstPersonViewmodel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs)** | **576** | 旧版第一人称独立手臂与枪模组件，负责冗余节点清理、全息瞄具居中修正、后坐力姿态与枪口抛壳表现。 |
| [Assets/Scripts/Player/HideInMultiplayer.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/HideInMultiplayer.cs) | 30 | 联机模式下自动停止并隐藏场景内置离线单机角色的辅助组件。 |
| [Assets/Scripts/Player/OwnerNetworkTransform.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/OwnerNetworkTransform.cs) | 13 | 客户端 Owner 权威同步的 `NetworkTransform` 派生组件。 |
| 🔴 **[Assets/Scripts/Player/PlayerController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs)** | **1048** | 旧版第一人称总控单例，混杂输入、相机、弹道后坐力、移动速度、多角色切换、准星查找、音效及本地射击预测。 |
| [Assets/Scripts/Player/PlayerModel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs) | 280 | 旧版角色模型与状态机宿主，管理 `CharacterController`/`NavMeshAgent`、瞄准 Rig 权重与根运动合成。 |
| 🔴 **[Assets/Scripts/Player/PlayerNetworkSync.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs)** | **326** | 旧版联机玩家同步器（新版角色上仅负责挂载队友头顶名牌），同步状态参数并转发射击/换弹 RPC。 |
| [Assets/Scripts/Player/PlayerWeapnBullet.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapnBullet.cs) | 22 | 旧版刚体飞行曳光弹视觉组件（类名原拼写为 `Weapn`），定时自毁。 |
| 🔴 **[Assets/Scripts/Player/PlayerWeapon.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs)** | **435** | 旧版武器组件，处理弹匣换弹协程、散布计算、对 `EnemyBase` 的射线伤害及 2D/3D 枪声混音。 |
| [Assets/Scripts/Player/PvpEnemyOutline.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpEnemyOutline.cs) | 110 | PVP 敌方角色描边组件，克隆子级蒙皮/静态网格并赋予背面扩张描边材质。 |
| 🔴 **[Assets/Scripts/Player/PvpFullBodyController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs)** | **1352** | 新版 PVP 全身一体化控制器，集成本地输入、移动/下蹲/探头物理、网络姿态同步、全身动画与双臂 IK、相机震屏及移动音效。 |
| [Assets/Scripts/Player/PvpHeadHitbox.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpHeadHitbox.cs) | 44 | PVP 球形头部受击触发器，每帧 `LateUpdate` 跟随角色头部骨骼。 |
| 🔴 **[Assets/Scripts/Player/PvpLoadoutCombat.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs)** | **800** | 新版 PVP 双槽武器战斗网络组件，负责服务器权威弹药/切枪/换弹/分段弹道结算及客户端零延迟曳光弹与命中预测。 |
| 🔴 **[Assets/Scripts/Player/PvpPlayerCombat.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs)** | **912** | PVP 生命与战绩网络组件，管理权威扣血/击杀/延迟复活、旧版射线复核、预测伤害回滚去重及血花爆头音效表现。 |
| [Assets/Scripts/Player/PvpTeammateNameplate.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpTeammateNameplate.cs) | 93 | PVP 远端队友头顶世界空间名牌组件，纯代码创建 UI 并在 `LateUpdate` 朝向主相机。 |
| [Assets/Scripts/Player/State/PlayerAimingState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerAimingState.cs) | 87 | 旧版玩家开镜状态，受控时插值更新瞄准混合树参数并监听跳跃或松开右键切换状态。 |
| [Assets/Scripts/Player/State/PlayerHoverState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerHoverState.cs) | 46 | 旧版玩家悬空状态，落地帧根据输入切回 `Aiming`/`Move`/`Idle`。 |
| [Assets/Scripts/Player/State/PlayerIdleState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerIdleState.cs) | 48 | 旧版玩家待机状态，监听受控输入或非受控人机跟随距离以切换状态。 |
| [Assets/Scripts/Player/State/PlayerMoveState.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerMoveState.cs) | 99 | 旧版玩家移动状态，处理受控奔跑/冲刺过渡及非受控人机 NavMesh 跟随（误引入未加宏保护的 `using UnityEditor;`）。 |

### 1.11 `Assets/Scripts/PvpWeapons/`（6 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/PvpWeapons/PvpBallistics.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpBallistics.cs) | 60 | PVP 弹道静态数学工具类，提供含重力阻力的轨迹采样、非分配球体投射、固定散布与距离伤害衰减计算。 |
| [Assets/Scripts/PvpWeapons/PvpImpactEffects.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpImpactEffects.cs) | 85 | PVP 表面弹孔与受击粒子环形池管理器，在 `LateUpdate` 中维护粒子回收与骨骼跟随。 |
| [Assets/Scripts/PvpWeapons/PvpWeaponCatalog.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponCatalog.cs) | 21 | 按武器 ID 从 `Resources` 加载并静态缓存 `PvpWeaponDefinition` 的目录工具类。 |
| [Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs) | 167 | PVP 武器数值、弹道、后坐力、瞄具与音效序列配置 `ScriptableObject`（同文件含 5 个子配置类）。 |
| [Assets/Scripts/PvpWeapons/PvpWeaponModel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponModel.cs) | 176 | PVP 武器模型挂点与配件显隐视图组件，并负责运行时下挂激光束绘制。 |
| 🔴 **[Assets/Scripts/PvpWeapons/PvpWeaponRig.cs](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponRig.cs)** | **578** | PVP 双槽武器挂架表现组件，负责枪模实例化、开镜防穿模修正、弹簧后坐力/动作合成、分时音效与弹壳对象池抛射。 |

### 1.12 `Assets/Scripts/Testing/`（4 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| 🔴 **[Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs)** | **1129** | 编辑器 Play Mode 实机对齐验收探针，自建 NGO Host 注入虚拟输入验证瞄具对齐、防穿模、战斗与动画同步并输出截图报告。 |
| [Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs) | 140 | 双进程组队匹配冒烟探针，自动执行登录、建队匹配、进入 1v1 对局与跨进程文件对账。 |
| 🔴 **[Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs)** | **653** | 双进程端到端 PVP 联机验收探针，验证真实账号存档、房间发现、双端战斗计分复活及多视角截图。 |
| [Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs) | 151 | 设置系统实机验收探针，自动验证改键冲突、按住/切换锁存、下蹲防卡头、画质音量生效与准星同步。 |

### 1.13 `Assets/Scripts/UI/`（含根目录 11 个、`Mvc/` 26 个、`Settings/` 12 个，共 49 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/UI/EnemyHealthBarUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/EnemyHealthBarUI.cs) | 38 | 敌人世界空间血条视图组件（第 22 行 `void update()` 小写拼写错误导致朝向相机逻辑失效）。 |
| [Assets/Scripts/UI/ExcludeMouse.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/ExcludeMouse.cs) | 51 | UI 按钮躲避鼠标指针并弹性回位的趣味交互组件。 |
| [Assets/Scripts/UI/ExitMenuUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/ExitMenuUI.cs) | 37 | 退出游戏确认弹窗单例面板（继承 `UIBase<ExitMenuUI>`）。 |
| [Assets/Scripts/UI/InitialNamePanelView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/InitialNamePanelView.cs) | 48 | 首次登录角色起名输入面板视图。 |
| [Assets/Scripts/UI/LoginUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/LoginUI.cs) | 133 | 登录场景 UI 视图，绑定 `LoginSceneController` 事件切换各子面板并转发登录注册输入。 |
| [Assets/Scripts/UI/MainMenuUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs) | 143 | 旧版主菜单单例面板，负责进入多人大厅、自定义房、换装、提示页与退出菜单的跳转。 |
| 🔴 **[Assets/Scripts/UI/PvpGameHudUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs)** | **436** | PVP 局内主 HUD，查找绑定比分/血条/队友状态、动态创建退房与结算提示并驱动战术武器 HUD。 |
| [Assets/Scripts/UI/PvpScoreboardUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpScoreboardUI.cs) | 199 | PVP 局内计分板，按住 `Tab` 查找全场景玩家按阵营与击杀排序刷新战绩行。 |
| [Assets/Scripts/UI/PvpTacticalWeaponHudView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpTacticalWeaponHudView.cs) | 294 | 双槽位战术武器卡片与准星换弹进度弧 HUD 视图。 |
| [Assets/Scripts/UI/TipMenuUI.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/TipMenuUI.cs) | 78 | 通用提示弹窗单例面板（继承 `UIBase<TipMenuUI>`）。 |
| [Assets/Scripts/UI/TMPGlowControl.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/TMPGlowControl.cs) | 93 | TMP 文本鼠标悬停协程插值外发光与阴影开关特效组件。 |
| [Assets/Scripts/UI/Mvc/CharacterPreviewView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CharacterPreviewView.cs) | 76 | 旧版大厅角色离屏 `RenderTexture` 3D 预览舞台与拖拽旋转组件。 |
| [Assets/Scripts/UI/Mvc/CustomizationView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomizationView.cs) | 51 | 旧版大厅外观与配装箭头切换页面视图。 |
| [Assets/Scripts/UI/Mvc/CustomRoomController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomController.cs) | 148 | 大厅自定义专用服房间子控制器，负责房间发现、空闲服建房协程、加房选队与开局校验。 |
| [Assets/Scripts/UI/Mvc/CustomRoomView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomView.cs) | 79 | 大厅自定义 PVP 房间列表与红蓝双队槽位页面视图。 |
| 🔴 **[Assets/Scripts/UI/Mvc/LobbyController.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyController.cs)** | **344** | 统一大厅核心 MVC 控制器，编排页面栈导航、账号状态监控、组队匹配、衣柜/军械库保存及弹窗确认。 |
| [Assets/Scripts/UI/Mvc/LobbyDialogView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyDialogView.cs) | 33 | 大厅通用消息与确认模态框视图。 |
| [Assets/Scripts/UI/Mvc/LobbyIdentityView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyIdentityView.cs) | 17 | 大厅玩家格式化 UID 文本展示组件。 |
| [Assets/Scripts/UI/Mvc/LobbyModel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyModel.cs) | 104 | 大厅页面栈导航状态模型 `LobbyModel` 与外观配装草稿模型 `CustomizationModel`。 |
| [Assets/Scripts/UI/Mvc/LobbyPageView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyPageView.cs) | 70 | 大厅 MVC 页面抽象基类，管理按钮动作绑定、`CanvasGroup` 淡入与顶部身份栏刷新。 |
| [Assets/Scripts/UI/Mvc/LobbySocialStyle.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialStyle.cs) | 187 | 社交覆盖层纯代码 uGUI 控件构建静态样式工厂类。 |
| 🔴 **[Assets/Scripts/UI/Mvc/LobbySocialView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs)** | **734** | 大厅好友与聊天全屏系统，集成纯代码 UI 构建、后台轮询同步、好友管理、私聊/队聊与组队邀请。 |
| [Assets/Scripts/UI/Mvc/LobbyUIRoot.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyUIRoot.cs) | 102 | `GameLobby` 场景组合根，负责等待档案就绪、装配控制器、监听 `Esc` 返回及切换 3D 展示布景。 |
| [Assets/Scripts/UI/Mvc/PartyPanelView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/PartyPanelView.cs) | 27 | 独立 5 人小队页面视图。 |
| [Assets/Scripts/UI/Mvc/ProfileOverviewLayout.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/ProfileOverviewLayout.cs) | 74 | 个人主页响应式缩放及接管大厅 3D 相机对准角色半身像的布局组件。 |
| [Assets/Scripts/UI/Mvc/ProfilePanelView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/ProfilePanelView.cs) | 163 | 个人资料与生涯战绩页面视图，管理页签、头像选择、改名弹窗与签名性别提交。 |
| [Assets/Scripts/UI/Mvc/RoomListView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/RoomListView.cs) | 34 | 公开匹配小队浏览列表页面视图。 |
| [Assets/Scripts/UI/Mvc/RoomRowLayoutView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/RoomRowLayoutView.cs) | 32 | 房间列表行卡片按视口宽度等比缩放的布局组件。 |
| [Assets/Scripts/UI/Mvc/UnifiedLobbyIcon.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyIcon.cs) | 67 | 基于 `MaskableGraphic` 网格顶点绘制 13 种大厅几何矢量图标的图形组件。 |
| [Assets/Scripts/UI/Mvc/UnifiedLobbyLayout.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyLayout.cs) | 28 | 统一大厅主页按 1920×1080 等比缩放舞台并联动修正 3D 相机 FOV 的布局组件。 |
| [Assets/Scripts/UI/Mvc/UnifiedLobbyView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyView.cs) | 45 | 统一大厅主页视图，同屏呈现单人匹配入口与 5 人小队槽位状态。 |
| [Assets/Scripts/UI/Mvc/UnifiedLobbyWeaponPose.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyWeaponPose.cs) | 49 | 大厅展示角色主武器模型切换与双臂握持 `OnAnimatorIK` 驱动组件。 |
| [Assets/Scripts/UI/Mvc/WardrobeHandPose.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobeHandPose.cs) | 40 | 衣柜预览角色左手托枪或自然下垂的 `OnAnimatorIK` 驱动组件。 |
| [Assets/Scripts/UI/Mvc/WardrobePreview.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobePreview.cs) | 152 | 衣柜角色试穿 3D 离屏预览舞台组件，支持全身与第一人称手臂视角切换及拖拽旋转。 |
| [Assets/Scripts/UI/Mvc/WardrobeView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobeView.cs) | 141 | 模块化衣柜页面视图，管理 8 个服装部位、单品卡片、调色板采样及视角切换交互。 |
| 🔴 **[Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs)** | **493** | 军械库 3D 离屏预览舞台（含持枪 IK 组件），支持角色持枪/枪匠台/第一人称开镜三模式预览与配件视口投影。 |
| 🔴 **[Assets/Scripts/UI/Mvc/WeaponArsenalView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs)** | **692** | 军械库改装页面视图，管理预设与配件页签、六维属性换算及 CPU 逐像素绘制分划板与弹道分布图。 |
| [Assets/Scripts/UI/Settings/GameSettingsData.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsData.cs) | 154 | 游戏设置序列化数据类、字段反射定义 `SettingDefinition` 与静态元数据表 `SettingsSchema`。 |
| [Assets/Scripts/UI/Settings/GameSettingsService.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsService.cs) | 140 | 常驻设置单例服务，负责 `PlayerPrefs` 读写、画质/音量/分辨率应用、跨场景挂载音频/准星组件及合成点击音效。 |
| [Assets/Scripts/UI/Settings/SettingsAudioChannel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsAudioChannel.cs) | 28 | 监听设置变更按比例调节 `AudioSource` 音量的菜单/UI 音频通道组件。 |
| [Assets/Scripts/UI/Settings/SettingsCrosshairGraphic.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsCrosshairGraphic.cs) | 57 | 基于 `MaskableGraphic` 绘制多样式描边动态准星的矢量组件。 |
| [Assets/Scripts/UI/Settings/SettingsDropdown.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsDropdown.cs) | 18 | 扩展暴露下拉框展开状态 `IsExpanded` 的 `Dropdown` 子类。 |
| [Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs) | 35 | 局内全局动态准星视图，每帧读取本地玩家移动/开镜/射击状态驱动准星显隐与扩散。 |
| [Assets/Scripts/UI/Settings/SettingsPalette.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPalette.cs) | 15 | 设置面板与社交面板共用的静态 UI 色板常量类。 |
| [Assets/Scripts/UI/Settings/SettingsPanelView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs) | 251 | 设置主面板视图，管理五类页签、草稿校验、改键捕获冲突互换、分辨率倒计时回滚及准星预览。 |
| [Assets/Scripts/UI/Settings/SettingsPlayerInput.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPlayerInput.cs) | 209 | 将设置键位绑定应用到 `MyInputSystem` 并维护按住/切换锁存的输入封装类与平滑下蹲辅助类 `SettingsCrouch`。 |
| [Assets/Scripts/UI/Settings/SettingsRowView.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsRowView.cs) | 82 | 设置列表单行控件绑定与状态刷新视图组件。 |
| [Assets/Scripts/UI/Settings/SettingsShape.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsShape.cs) | 112 | 基于 `MaskableGraphic` 绘制圆角/斜切面板、圆环、网格及设置页签图标的矢量图形组件。 |
| [Assets/Scripts/UI/Settings/SettingsVideoAudioChannel.cs](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsVideoAudioChannel.cs) | 52 | 菜单背景 `VideoPlayer` 音量随设置实时同步的通道组件。 |

### 1.14 `Assets/Scripts/Utils/`（2 个文件）
| 路径 | 行数 | 一句话职责 |
| :--- | ---: | :--- |
| [Assets/Scripts/Utils/HeadAimTarget.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Utils/HeadAimTarget.cs) | 37 | 将鼠标屏幕射线投射到相机前方平面并平滑跟随的目标点组件。 |
| [Assets/Scripts/Utils/StateMachine.cs](file:///e:/Unity资产/FPS/Assets/Scripts/Utils/StateMachine.cs) | 66 | 基于类型字典缓存状态实例并管理状态切换与销毁的通用状态机类。 |

---

## 二、六类代码坏味道逐条定位

> 补充发现的 2 处高危正确性隐患（一并列出供第一阶段止血）：
> - [Assets/Scripts/Player/State/PlayerMoveState.cs:3](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerMoveState.cs#L3) — 运行时脚本顶层裸写 `using UnityEditor;`（以及 [PvpFullBodyController.cs:245](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs#L245)、[DemoAlignmentRuntimeProbe.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L9) 等未加 `#if UNITY_EDITOR`），会直接导致独立客户端打包编译失败。
> - [Assets/Scripts/UI/EnemyHealthBarUI.cs:22](file:///e:/Unity资产/FPS/Assets/Scripts/UI/EnemyHealthBarUI.cs#L22) — 生命周期方法误写为小写 `void update()`，导致敌人血条面向相机的旋转逻辑永远不会执行。

### 2.1 单个类承担 3 种以上职责（共 39 处）

- [Assets/Scripts/Account/AccountClient.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs#L10) — 单类混杂全局单例生命周期、登录态与内存档案存储、HTTP/证书指纹传输、昵称校验、专用服票据/生涯静态接口与社交请求 6 种职责。
- [Assets/Scripts/Account/LoginSceneController.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs#L15) — 单类混杂表单格式校验、登录注册异步业务编排、UI 状态机与光标时间缩放控制、异步切场景进度控制 4 种职责。
- [Assets/Scripts/Base/EnemyBase.cs:16](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L16) — 单类混杂 AI 索敌寻路、状态机托管、动画与受击减速协程、生命死亡碰撞体管理、血花实例化与头顶血条 UI 控制 6 种职责。
- [Assets/Scripts/Base/UIBase.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs#L7) — 单类混杂泛型静态单例、Animator 进出场状态轮询协程与跨类操控 `MainMenuUI` 退出按钮 3 种职责。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L7) — 单类混杂纯代码构建全屏 uGUI、离屏 3D 舞台烘焙取景与拖拽输入、编辑脏状态校验、云存档请求及大厅开局锁定判定 4 种职责。
- [Assets/Scripts/Customization/RifleGirlAppearance.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/RifleGirlAppearance.cs#L10) — 单类混杂预设套装换色、Resources 加载与衣柜渲染器编排、第一人称裁剪手臂网格切换与阴影控制、编辑器序列化初始化 4 种职责。
- [Assets/Scripts/Lobby/LanDiscovery.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L12) — 单类混杂专用服 UDP 监听回包、客户端多端口轮询与 DNS 解包、客户端房间缓存超时剔除与排序 3 种职责。
- [Assets/Scripts/Lobby/LobbyManager.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L15) — 2208 行上帝类，混杂 NGO 传输管理、专用服审批、账号票据兑换、匹配预约分队、开局配装同步、网络场景切换、基地查找与玩家/HUD 生成、生涯战绩落盘 8 种职责。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:13](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L13) — 1000 行大类，混杂房间列表渲染、空闲服建房轮询协程、纯代码构建 5v5 选队选角 UI、房主开局规则判定与面板导航动画 5 种职责。
- [Assets/Scripts/Lobby/LobbyState.cs:68](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyState.cs#L68) — 单类混杂大厅成员外观配装网络存储、选队开局 RPC 路由转发、局内团队击杀计分与赛后倒计时 3 种职责。
- [Assets/Scripts/Lobby/LobbyUI.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L11) — 单类混杂静态单例维护、每帧轮询拼接房间与成员文本表现、建房加房业务指令调度 3 种职责。
- [Assets/Scripts/Lobby/MultiplayerLobbyUI.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs#L9) — 单类混杂多子面板显隐导航、跨账号/组队/房间多源状态文案决策、退队退房与等待 NGO 关闭切场景协程 3 种职责。
- [Assets/Scripts/Lobby/PartyLobbyClient.cs:33](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L33) — 单类混杂单例寄生生命周期、组队 HTTP 轮询与命令串行队列、JSON 状态清洗、自动驱动 `LobbyManager` 进退对局 4 种职责。
- [Assets/Scripts/Lobby/PartyLobbyUI.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyUI.cs#L7) — 单类混杂小队槽位与大厅 3D 角色显隐控制、公开房间行对象池增删、组队匹配命令派发 3 种职责。
- [Assets/Scripts/Player/FirstPersonViewmodel.cs:8](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs#L8) — 单类混杂预制体节点清洗与配件筛选、动画参数驱动、全息瞄具几何居中对齐、程序化后坐力解算、粒子抛壳与音效播放 5 种职责。
- [Assets/Scripts/Player/PlayerController.cs:18](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L18) — 1048 行上帝类，混杂全局单例与角色切换、输入读取、相机与 FOV 控制、压枪后坐力、移动速度计算、身体隐藏与 Viewmodel 管理、准星查找显隐、脚步音效及开火预测 9 种职责。
- [Assets/Scripts/Player/PlayerModel.cs:18](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L18) — 单类混杂根运动物理合成、状态机宿主管理、基础动画切换、Animation Rigging 权重与重绑、人机 NavMesh 代理控制 5 种职责。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L11) — 单类混杂本地控制器接管裁剪、动画参数网络同步、开火换弹 RPC 转发、服务端射速复核调度与远端队友世界空间名牌 UI 挂载 5 种职责。
- [Assets/Scripts/Player/PlayerWeapon.cs:6](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs#L6) — 单类混杂武器数值配置、弹匣与换弹协程状态、散布计算与 PVE 射线扣血、曳光弹火花实例化、2D/3D 枪声混音 5 种职责。
- [Assets/Scripts/Player/PvpFullBodyController.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs#L11) — 1352 行上帝类，混杂键鼠输入、地面/斜坡/下蹲/探头物理移动、网络姿态同步与远端插值、全身动画状态、双臂 `OnAnimatorIK` 解算、主相机/震屏/死亡相机驱动、准星显隐与移动音效 8 种职责。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L7) — 800 行大类，混杂双槽弹药/换弹/切枪权威状态同步、连射散布与视线汇聚计算、服务端分段弹道模拟结算、客户端开火命中预测、曳光弹 `LineRenderer` 创建管理 5 种职责。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L12) — 912 行大类，混杂阵营昵称战绩同步、服务端扣血致死与大厅计分生涯上报、延迟复活与出生点校准、旧版射线复核、头部碰撞盒构建、客户端预测去重回滚及血花爆头音效表现 7 种职责。
- [Assets/Scripts/PvpWeapons/PvpWeaponModel.cs:5](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponModel.cs#L5) — 单类混杂武器挂点引用数据容器、瞄具/枪口/下挂显隐控制、运行时激光材质原语创建与物理射线测距绘制 3 种职责。
- [Assets/Scripts/PvpWeapons/PvpWeaponRig.cs:4](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponRig.cs#L4) — 578 行大类，混杂双槽枪模实例化、开镜近裁面防穿模修正、弹簧后坐力与动作姿态合成、机械动画与分时音效调度、粒子与刚体弹壳池抛射 5 种职责。
- [Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L15) — 单类混杂本地 NGO 场景搭建、虚拟输入注入与 12 项验收编排、骨骼瞄具几何采样与离屏截图编码、日志监听与报告退出控制 4 种职责。
- [Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs#L10) — 单类混杂命令行自举与日志监控、登录匹配进局全流程驱动、跨进程文件互锁对账与退出码控制 3 种职责。
- [Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs:14](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs#L14) — 单类混杂账号存档与进房网络驱动、局内开火计分复活测试、多相机 Canvas 重绑截图管线、跨进程同步与脱敏报告落盘 4 种职责。
- [Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs:14](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs#L14) — 单类混杂设置 UI 射线交互驱动、虚拟键盘注入与下蹲物理测试、画质音量断言与分页截图报告输出 3 种职责。
- [Assets/Scripts/UI/MainMenuUI.cs:6](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs#L6) — 单类混杂菜单按钮与过渡动画、档案加载等待与专用服判定、异步场景加载与全局光标/时间缩放控制、组队状态拦截规则 4 种职责。
- [Assets/Scripts/UI/PvpGameHudUI.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L7) — 单类混杂层级路径查找绑定、纯代码创建退房按钮/结算文本与子 HUD 加载、全场景玩家查找排序、比分弹药业务文案计算及网络退房调用 5 种职责。
- [Assets/Scripts/UI/PvpScoreboardUI.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpScoreboardUI.cs#L10) — 单类混杂 `Tab` 键输入监听、全场景玩家搜索分队排序、计分板列表 UI 绑定刷新 3 种职责。
- [Assets/Scripts/UI/Mvc/CharacterPreviewView.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CharacterPreviewView.cs#L7) — 单类混杂 UI 拖拽输入、离屏 3D 舞台相机灯光与 `RenderTexture` 生命周期、蒙皮烘焙包围盒相机取景计算 3 种职责。
- [Assets/Scripts/UI/Mvc/CustomRoomController.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomController.cs#L9) — 单类混杂 UDP 广播发现与建房轮询协程、选队上限与开局资格判定逻辑、直接读写具体 View 控件属性 3 种职责。
- [Assets/Scripts/UI/Mvc/LobbyController.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyController.cs#L9) — 单类混杂页面历史栈与弹窗编排、账号会话监控与档案版本冲突处理、组队匹配业务协调、外观军械库草稿管理与 3D 展示驱动 4 种职责。
- [Assets/Scripts/UI/Mvc/LobbySocialView.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L15) — 单类混杂纯代码构建全屏社交 UI、后台轮询协程与网络请求、JSON 解析与幂等状态管理、好友搜索排序业务、跨视图注入主页红点 5 种职责。
- [Assets/Scripts/UI/Mvc/LobbyUIRoot.cs:8](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyUIRoot.cs#L8) — 单类混杂专用服检测禁用 Canvas、档案等待与服务装配、`Esc` 输入监听与光标重置、多套 3D 展示布景与角色镜头切换 4 种职责。
- [Assets/Scripts/UI/Mvc/ProfilePanelView.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/ProfilePanelView.cs#L7) — 单类混杂多页签与改名弹窗 UI 控制、资料编辑脏状态与请求锁管理、KDA 与爆头率派生战绩计算格式化 3 种职责。
- [Assets/Scripts/UI/Mvc/WardrobePreview.cs:8](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobePreview.cs#L8) — 单类混杂拖拽输入响应、角色与步枪模型加载及 IK 挂载、第一人称蒙皮裁剪切换、双视角相机与动态 `RenderTexture` 管理 4 种职责。
- [Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs#L9) — 单类混杂拖拽限幅输入、程序化展台与双枪角色实例管理、三模式相机与持枪 IK 驱动、每帧激光束更新、3D 挂点视口投影与 RT 管理 5 种职责。
- [Assets/Scripts/UI/Mvc/WeaponArsenalView.cs:8](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs#L8) — 单类混杂改装页签与引线跟随交互、武器六维评分业务换算、CPU 光栅化生成瞄具分划板纹理、CPU 绘制后坐力弹道图纹理 4 种职责。
- [Assets/Scripts/UI/Settings/GameSettingsService.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsService.cs#L9) — 单类混杂常驻单例自举、`PlayerPrefs` JSON 持久化、画质/帧率/分辨率/音量硬件应用、跨场景屏蔽旧准星与挂载音频组件、正弦波合成点击音效 5 种职责。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L12) — 单类混杂页签与列表渲染、草稿比对与未保存弹窗、分辨率 15 秒自动回滚计时、`Update` 轮询键鼠改键与冲突互换、`LateUpdate` 准星扩散动画 5 种职责。
- [Assets/Scripts/UI/Settings/SettingsPlayerInput.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPlayerInput.cs#L9) — 单类混杂 `InputAction` 生命周期管理、动态改写 `MyInputSystem` 绑定、按住/切换输入锁存状态机及按键显示名格式化 3 种职责。

---

### 2.2 Update / FixedUpdate / LateUpdate（含每帧调用链）里的 GetComponent、Find、LINQ、new、字符串拼接、lambda（共 76 处）

- [Assets/Scripts/Base/EnemyBase.cs:140](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L140) — `Update` 射击受击链 `Hurt -> RecoverMoveSpeed` 每次受击执行 `new WaitForSeconds(delay)` 堆分配。
- [Assets/Scripts/Base/EnemyBase.cs:174](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L174) — `Update` 射击受击链 `Hurt` 每次受击调用未缓存的 `healthBar.GetComponent<EnemyHealthBarUI>()`。
- [Assets/Scripts/Base/EnemyBase.cs:186](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L186) — `Update` 射击致死帧 `Hurt` 调用未缓存的 `GetComponent<BoxCollider>()`。
- [Assets/Scripts/Base/EnemyStateBase.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyStateBase.cs#L19) — `MonoManager.Update` 内状态切换进入 `Enter` 时 `AddUpdateAction(Update)` 方法组隐式转换每次 `new Action` 委托（`Exit` 第 24 行同理）。
- [Assets/Scripts/Base/PlayerStateBase.cs:24](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs#L24) — `MonoManager.Update` 内玩家状态切换 `Enter` 时 `AddUpdateAction(Update)` 每次分配 `new Action` 委托（`Exit` 第 30 行同理）。
- [Assets/Scripts/Lobby/LanDiscovery.cs:253](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L253) — `Update -> ReceiveDedicatedPvpQueries` 调用 `UdpClient.Receive` 在堆上分配新 `byte[]` 数组。
- [Assets/Scripts/Lobby/LanDiscovery.cs:257](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L257) — `Update -> ReceiveDedicatedPvpQueries` 调用 `Encoding.UTF8.GetString` 分配新字符串。
- [Assets/Scripts/Lobby/LanDiscovery.cs:280](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L280) — `Update -> ReceiveDedicatedPvpQueries` 调用 `JsonUtility.ToJson` 分配 JSON 字符串。
- [Assets/Scripts/Lobby/LanDiscovery.cs:281](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L281) — `Update -> ReceiveDedicatedPvpQueries` 使用 `+` 拼接响应报文字符串并调用 `GetBytes` 分配新字节数组（第 288 行异常日志同样 `+` 拼接）。
- [Assets/Scripts/Lobby/LanDiscovery.cs:298](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L298) — `Update -> SendDedicatedPvpQueries` 轮询时重复调用 `Encoding.UTF8.GetBytes` 分配固定头部字节数组而未静态缓存。
- [Assets/Scripts/Lobby/LanDiscovery.cs:308](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L308) — `Update -> SendDedicatedPvpQueries` 端口循环中每次 `new IPEndPoint(...)` 堆分配引用类型对象（第 312 行还存在 `+` 字符串拼接与 `int` 装箱）。
- [Assets/Scripts/Lobby/LanDiscovery.cs:326](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L326) — `Update -> ReceiveDedicatedPvpResponses` 调用 `UdpClient.Receive` 分配 `byte[]`，并在 `HandleIncoming`（第 343、353 行）执行 `GetString` 与 `Substring` 分配。
- [Assets/Scripts/Lobby/LanDiscovery.cs:364](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L364) — `Update -> HandleIncoming` 每次收到房间心跳执行 `"PVP|" + remote.Address + ":" + payload.gamePort` 字符串拼接与装箱。
- [Assets/Scripts/Lobby/LanDiscovery.cs:390](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L390) — `Update -> HandleIncoming` 每次收到心跳包无条件执行 `new IPEndPoint(...)` 堆分配（第 367 行新房间执行 `new RoomEntry()`）。
- [Assets/Scripts/Lobby/LanDiscovery.cs:408](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L408) — `Update -> PruneStaleRooms` 在客户端房间发现开启期间**每帧无条件执行 `new List<string>()`** 堆分配。
- [Assets/Scripts/Lobby/LanDiscovery.cs:435](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L435) — `Update -> RefreshRoomList` 使用匿名 lambda `(a, b) => ...` 进行房间列表排序。
- [Assets/Scripts/Lobby/LobbyManager.cs:204](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L204) — `Update(L265) -> QueueCareerResult` 对局结算帧在 `Update` 链路中动态 `AddComponent<PvpCareerReporter>()`、`new CareerMatchResultData`、`new List<...>().ToArray()` 并做字符串 `+` 拼接。
- [Assets/Scripts/Lobby/LobbyUI.cs:185](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L185) — `Update(L76) -> RefreshRoomListView` 在浏览面板激活时**每帧执行 `new StringBuilder()`** 堆分配。
- [Assets/Scripts/Lobby/LobbyUI.cs:188](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L188) — `Update(L76) -> RefreshRoomListView` 每帧循环执行 `$"{r.currentPlayers}/{r.maxPlayers}人"`（以及第 189 行 `$"{r.roomName}..."`、第 191 行 `sb.ToString()`）字符串插值装箱与分配。
- [Assets/Scripts/Player/FirstPersonViewmodel.cs:446](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs#L446) — `PlayerController.Update -> SetAiming -> ApplyAttachmentVisibility` 开镜切换帧对全部子节点与渲染器名称循环调用 `.ToLowerInvariant()`（第 446、458、473 行）产生大量字符串分配。
- [Assets/Scripts/Player/FirstPersonViewmodel.cs:526](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs#L526) — `PlayerController.Update -> TryReload -> PlayReload` 访问 `controller.animationClips`（底层每次拷贝并返回新分配的 `AnimationClip[]` 数组）并在第 528 行循环调用 `ToLowerInvariant()`。
- [Assets/Scripts/Player/PlayerController.cs:227](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L227) — `Update` 切换受控模型时执行 `new SettingsCrouch(...)` 及其内部 `new Collider[32]` 堆分配。
- [Assets/Scripts/Player/PlayerController.cs:585](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L585) — `Update -> SwitchPlayerModel -> SetupLocalView` 调用 `GetComponent<PvpFullBodyController>()`、第 619 行 `GetComponent<FirstPersonViewmodel>()` 及第 671 行 `GetComponentsInChildren<Renderer>(true)` 数组分配。
- [Assets/Scripts/Player/PlayerController.cs:632](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L632) — `Update(L305) -> UpdatePvpCrosshairVisibility -> IsCurrentPlayerPvp` **每帧**调用未缓存的 `currentPlayerModel.GetComponent<PvpPlayerCombat>()`。
- [Assets/Scripts/Player/PlayerController.cs:642](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L642) — `Update(L305) -> ResolvePvpCrosshair` 在缺失 `"CrossHair"` 节点时会**每帧**调用 `GameObject.Find("CrossHair")`（第 648 行 `"CrossHairPoint"` 同理）。
- [Assets/Scripts/Player/PlayerController.cs:805](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L805) — `Update -> TryFire -> PredictPvpHitFeedback` 开火帧连续调用未缓存的 `GetComponent<PvpPlayerCombat>()`（第 805 行）、`GetComponent<PvpHeadHitbox>()`（第 832、864 行）与 `GetComponentInParent<PvpPlayerCombat>()`（第 853 行）。
- [Assets/Scripts/Player/PlayerController.cs:929](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L929) — `Update -> TryFire -> AutoReloadRoutine` 协程执行 `new WaitForSeconds(...)` 堆分配。
- [Assets/Scripts/Player/PlayerModel.cs:225](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L225) — `OnAnimatorMove`（每帧执行）**无条件每帧**调用未缓存的 `GetComponent<PvpFullBodyController>()`（`EnterAim` 第 254 行、`ExitAim` 第 266 行亦未缓存）。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:82](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L82) — `Update` **无条件每帧**调用未缓存的 `GetComponent<PvpFullBodyController>()`。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:295](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L295) — `Update(L80) -> SetupPvpTeammateNameplate` 在名牌就绪前每帧调用 `GetComponent<PvpPlayerCombat>()`（第 295、306 行）并在第 314、324 行访问 `FixedString64Bytes.ToString()` 分配新字符串。
- [Assets/Scripts/Player/PlayerWeapon.cs:201](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs#L201) — `Update` 换弹触发 `ReloadRoutine` 执行 `new WaitForSeconds(duration)` 堆分配。
- [Assets/Scripts/Player/PlayerWeapon.cs:382](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs#L382) — `Update` 开火 `PerformHitscan` 命中时调用未缓存的 `GetComponent<DamageHitbox>()` 与第 385 行 `GetComponentInParent<EnemyBase>()`。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:472](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L472) — `PvpFullBodyController.Update -> SetTrigger -> SpawnVisualTracerClamped` **每次开火直接 `new GameObject("PVP projectile trace").AddComponent<LineRenderer>()`**，几帧后销毁而未用对象池。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:509](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L509) — `Update(L650/L671) -> CastCombatSegment` 子弹与视觉曳光弹每帧分段推进中反复调用 `GetComponent<PvpHeadHitbox>()`（第 509、515、520 行）与 `GetComponentInParent<PvpPlayerCombat>()`（第 514 行）。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:708](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L708) — `Update -> SetTrigger -> TryResolvePointBlankOverlap` 开火帧贴身检测调用 `GetComponent<PvpHeadHitbox>()` 与第 716 行 `GetComponentInParent<PvpPlayerCombat>()`。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:247](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L247) — `Update` 回滚预测致死状态时调用未缓存的 `GetComponent<PvpFullBodyController>()` 与第 249 行 `GetComponent<PvpWeaponRig>()`。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:298](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L298) — Host 模式下 `Update -> Fire -> ProcessServerShot` 调用返回新数组的 `Physics.RaycastAll(...)` 及多处 `GetComponent`。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:619](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L619) — `Update -> ShowPredictedHitFeedback -> SpawnBloodImpact` 每次命中调用 `GetComponentsInChildren<ParticleSystem>(true)` 返回新分配数组（同链第 586、588、598、660、665 行含多处未缓存 `GetComponent`）。
- [Assets/Scripts/Player/PvpTeammateNameplate.cs:64](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpTeammateNameplate.cs#L64) — `PlayerNetworkSync.Update` 延迟初始化名牌时执行 `new[]` 数组分配（第 58 行）、字符串 `+` 拼接（第 64 行）与多次 `new GameObject`/`GetComponent`。
- [Assets/Scripts/Player/PvpTeammateNameplate.cs:84](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpTeammateNameplate.cs#L84) — `LateUpdate` 在 `m_LocalCamera` 为空时每帧调用 `Camera.main` 按 Tag 查找相机。
- [Assets/Scripts/PvpWeapons/PvpImpactEffects.cs:53](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpImpactEffects.cs#L53) — `Update` 预测命中触发 `Emit` 时，因 4 种表面混用同一环形槽位，类型不匹配时在战斗帧执行 `Destroy`、`Instantiate`、`new Entry` 与 `GetComponentsInChildren<ParticleSystem>(true)` 数组分配。
- [Assets/Scripts/PvpWeapons/PvpWeaponModel.cs:131](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponModel.cs#L131) — `Update -> TickLaser -> UpdateLaserBeam -> EnsureLaserVisual` 首次开激光帧在 `Update` 链内执行 `Shader.Find`、`new Material`、`new GameObject`、`CreatePrimitive` 与 `GetComponent`（[WeaponArsenalPreview.cs:201](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs#L201) 同样在 `Update` 调用此链）。
- [Assets/Scripts/PvpWeapons/PvpWeaponRig.cs:84](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponRig.cs#L84) — `OnAnimatorIK -> ConstrainAimPresentation` 切枪或换瞄具后开镜帧执行 `new MeshRenderer[0]` 与第 90 行 `GetComponentsInChildren<MeshRenderer>(true)` 数组分配。
- [Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs:50](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs#L50) — `Update` 及子方法 `Progress`（第 135 行）使用 `+` 拼接字符串并调用 `JsonUtility.ToJson`（[PvpMigrationSmokeProbe.cs:77](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs#L77) 同理）。
- [Assets/Scripts/UI/PvpGameHudUI.cs:221](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L221) — `Update(L128) -> UpdateSettlement` 在第 221–225 行多处使用 `+` 拼接比分与结算倒计时字符串并产生 `int` 装箱。
- [Assets/Scripts/UI/PvpGameHudUI.cs:301](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L301) — `Update(L132) -> RefreshTeamRoster`（本地玩家未生成前每帧执行，生成后每 0.25 秒执行）调用 `FindObjectsOfType<PvpPlayerCombat>()` 全场景遍历并分配新数组。
- [Assets/Scripts/UI/PvpGameHudUI.cs:324](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L324) — `Update(L132) -> RefreshTeamRoster` 使用匿名 lambda `(left, right) => ...` 对队友列表排序。
- [Assets/Scripts/UI/PvpGameHudUI.cs:369](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L369) — `Update(L138) -> UpdateRemainingBullets` **每帧**连续调用未缓存的 `GetComponent<PvpLoadoutCombat>()`（第 369 行）、`GetComponent<PvpWeaponRig>()`（第 372 行）、`GetComponent<PvpFullBodyController>()`（第 373 行），旧版回退分支每帧调用 `GetComponent<PlayerNetworkSync>()`（第 426 行）与 `GetComponent<PlayerModel>()`（第 429 行）。
- [Assets/Scripts/UI/PvpGameHudUI.cs:390](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L390) — `Update(L138) -> UpdateRemainingBullets` 回退分支每帧在第 390、391、397、434 行使用 `+`/`+=` 拼接弹药与射击模式字符串，并在第 403、405 行包含 `new GameObject` 与 `GetComponent<Text>()`。
- [Assets/Scripts/UI/PvpScoreboardUI.cs:127](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpScoreboardUI.cs#L127) — `Update(L80) -> RefreshRows` 按住 `Tab` 键期间**每帧**调用 `FindObjectsOfType<PvpPlayerCombat>()` 全场景遍历并分配数组。
- [Assets/Scripts/UI/PvpTacticalWeaponHudView.cs:152](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpTacticalWeaponHudView.cs#L152) — 由 `PvpGameHudUI.Update` 每帧驱动，状态变化帧在第 152、193、218、222 行使用 `+`/`+=` 拼接弹药与配件标签字符串。
- [Assets/Scripts/UI/Mvc/LobbySocialView.cs:148](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L148) — `Update` 定时启动 `Sync()` 协程，链路内执行 `new Dictionary<string, object>`（第 159、193 行）、闭包 lambda、多处 LINQ 查询（第 181、183、383–401 行）、`navigation.Find`（第 325 行）与大量字符串拼接。
- [Assets/Scripts/UI/Mvc/LobbyUIRoot.cs:66](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyUIRoot.cs#L66) — `Update` 按 `Esc` 调用 `Controller.Back()` 时创建闭包 lambda（[LobbyController.cs:136](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyController.cs#L136)），并在 `Present`（第 87 行）调用未缓存的 `homeView.GetComponent<UnifiedLobbyLayout>()`。
- [Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs#L25) — `LateUpdate` 本地玩家存活期间**每帧**调用未缓存的 `full.GetComponent<PvpPlayerCombat>()`。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:78](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L78) — `Update` 分辨率预览倒计时期间**每帧**无秒数缓存地执行 `"请确认画面显示正常。"+seconds+"..."` 字符串拼接与装箱。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:89](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L89) — `Update -> CaptureBinding` 改键帧使用 `+` 拼接键位路径、执行 LINQ `FirstOrDefault` + 闭包 lambda（第 236、239–240 行）。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:109](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L109) — `Update` 在设置面板打开期间**每帧**执行 LINQ + 闭包 lambda `tabButtons.Any(b => b.gameObject == EventSystem.current.currentSelectedGameObject)`。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:111](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L111) — `Update -> SelectTab` 切页时调用 `transform.Find("ActiveEdge")`（第 125 行）、`transform.Find("Icon")?.GetComponent<Graphic>()`（第 126 行）及字符串拼接（第 131–132 行）。
- [Assets/Scripts/Utils/StateMachine.cs:49](file:///e:/Unity资产/FPS/Assets/Scripts/Utils/StateMachine.cs#L49) — `MonoManager.Update` 首次切换到未缓存状态时执行 `new T()` 堆分配状态对象。
- *(附 `OnGUI` 每帧多趟热路径)*：[LobbyTestGUI.cs:27](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyTestGUI.cs#L27)（及第 58、79 行 `new StringBuilder`、`$"{...}"` 插值与 `new List<string>`）和 [NetTestManager.cs:78](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestManager.cs#L78) 在 `OnGUI` 中每帧多趟分配字符串。

---

### 2.3 事件订阅没有对应退订 / 匿名 lambda 订阅无法退订（共 42 处）

- [Assets/Scripts/Account/LoginSceneBootstrap.cs:18](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneBootstrap.cs#L18) — `Initialize` 订阅静态事件 `SceneManager.sceneLoaded += OnSceneLoaded`，运行期无对应退订逻辑。
- [Assets/Scripts/Base/EnemyBase.cs:68](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L68) — `Start` 通过状态机向 `MonoManager` 注册 `Update` 委托，但类内无 `OnDisable` 也无 `OnDestroy` 停止状态机，敌人被禁用或随场景销毁时会残留悬空委托。
- [Assets/Scripts/Base/PlayerStateBase.cs:24](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs#L24) — 配合 `PlayerModel.Start(L83)` 向 `MonoManager` 订阅 `Update`，仅在 `OnDestroy` 停止而无 `OnDisable` 退订，角色禁用后状态机仍在后台空转。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:51](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L51) — `Build` 中订阅 `account.StateChanged`、`ProfileChanged`（第 52 行）与 `boundLobby.OnLobbyChanged`（第 54 行），仅在 `OnDestroy` 退订，缺少 `OnDisable` 退订（面板复用隐藏期间持续回调）。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:91](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L91) — 对 `EventTrigger` 使用匿名 lambda `drag.callback.AddListener(data => ...)` 订阅拖拽事件，无法退订（第 298 行 `Button` 工厂方法同样使用匿名 lambda `AddListener(() => click())` 无退订）。
- [Assets/Scripts/Lobby/LobbyManager.cs:230](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L230) — `Start` 订阅 `SceneManager.sceneLoaded += OnLocalSceneLoaded`，仅在 `OnDestroy` 退订，缺少 `OnEnable`/`OnDisable` 成对管理。
- [Assets/Scripts/Lobby/LobbyManager.cs:358](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L358) — `SubscribeSceneLoadCompleted` 订阅 `OnLoadEventCompleted`，在 `RemoveNetworkCallbacks(L1655)` 关闭网络会话时漏掉了对应退订。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:90](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L90) — `Awake` 第 90–95 行对 6 个按钮执行 `onClick.AddListener(...)`，全类无任何 `RemoveListener`。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:503](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L503) — 动态房间列表、选角按钮（第 822 行）与选队槽位（第 911 行）均使用闭包匿名 lambda `AddListener(() => ...)`，无法退订。
- [Assets/Scripts/Lobby/LobbyUI.cs:41](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L41) — `Start` 第 41–45 行对 5 个按钮执行 `onClick.AddListener(...)`，无对应退订；且第 61–62 行 `OnEnable` 通过动态单例属性订阅事件而未缓存实例，`OnDisable` 存在漏退订风险。
- [Assets/Scripts/Lobby/PartyLobbyClient.cs:79](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L79) — `Awake` 订阅 `Account.ProfileChanged += OnProfileChanged`，仅在 `OnDestroy` 退订，未按 `OnEnable`/`OnDisable` 成对管理。
- [Assets/Scripts/Manager/MonoManager.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/MonoManager.cs#L11) — 维护全局多播委托 `updateAction`，但未在 `OnDisable`/`OnDestroy` 清空委托链。
- [Assets/Scripts/NetTest/NetTestManager.cs:53](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestManager.cs#L53) — `StartHost` 订阅 `NetworkManager.Singleton.OnServerStarted += OnServerStarted`，全类无退订。
- [Assets/Scripts/NetTest/NetTestManager.cs:66](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestManager.cs#L66) — `StartClient` 使用匿名 lambda `OnClientConnectedCallback += (id) => ...` 订阅全局网络单例事件，无法退订且永不退订。
- [Assets/Scripts/Player/PlayerController.cs:180](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L180) — `Awake` 创建 `SettingsPlayerInput` 订阅静态事件 `GameSettingsService.Changed`，在 `enabled = false` 停用旧控制器后未退订（仅 `OnDestroy` 释放）。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:58](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L58) — `OnNetworkSpawn` 订阅 `playerModel.weapon.onFire` 与 `onReloadStarted`（第 59 行），未缓存当时订阅的 `weapon` 引用且无 `OnDestroy` 兜底退订。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:123](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L123) — `OnNetworkSpawn` 订阅 `slot.OnValueChanged` 与 `health.IsDead.OnValueChanged`（第 124 行），仅在 `OnNetworkDespawn` 退订，缺少 `OnDestroy` 兜底退订。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:208](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L208) — **高危泄漏**：`OnNetworkSpawn` 订阅 `LobbyManager.Instance.CurrentLobby.OnChanged` 时未缓存该 `LobbyState` 引用，`OnNetworkDespawn(L232)` 重新读取 `CurrentLobby`，退房置空后原事件永远无法退订。
- [Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L73) — `Start` 协程订阅 `Application.logMessageReceived += ObserveLog` 缺少 `OnDisable`/`OnDestroy` 退订，且第 100 行使用匿名 lambda 订阅 `EditorApplication.delayCall`。
- [Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs#L25) — `Start` 订阅 `Application.logMessageReceived` 缺少 `OnDisable`/`OnDestroy` 兜底，且第 42 行与第 75 行（`view.CloseRequested += () => closed = true`）使用匿名 lambda 订阅无法退订。
- [Assets/Scripts/UI/ExitMenuUI.cs:14](file:///e:/Unity资产/FPS/Assets/Scripts/UI/ExitMenuUI.cs#L14) — `Awake` 中 `btnYes.onClick.AddListener` 与第 15 行 `btnNo.onClick.AddListener(() => ...)` 匿名 lambda 均无退订。
- [Assets/Scripts/UI/MainMenuUI.cs:26](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs#L26) — `Awake` 第 26–40 行对 10 个按钮调用 `AddListener`（其中第 29、40 行为匿名 lambda），全类无任何 `RemoveListener`。
- [Assets/Scripts/UI/PvpGameHudUI.cs:170](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L170) — `CreateLeaveMatchButton` 使用匿名闭包 lambda `m_LeaveMatchButton.onClick.AddListener(() => ...)`，无退订。
- [Assets/Scripts/UI/TipMenuUI.cs:40](file:///e:/Unity资产/FPS/Assets/Scripts/UI/TipMenuUI.cs#L40) — `Awake` 使用匿名 lambda `btnNo.onClick.AddListener(() => ...)`，无退订。
- [Assets/Scripts/UI/Mvc/CustomRoomView.cs:41](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomView.cs#L41) — `RenderRooms` 每次刷新动态卡片使用闭包匿名 lambda `AddListener`（第 41、46 行），无退订。
- [Assets/Scripts/UI/Mvc/LobbySocialStyle.cs:108](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialStyle.cs#L108) — 按钮工厂方法使用匿名闭包 `button.onClick.AddListener(() => action())`，导致社交面板全部按钮无法退订。
- [Assets/Scripts/UI/Mvc/LobbySocialView.cs:276](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L276) — 好友与聊天输入框在第 276、280、296、305、306 行全部使用匿名 lambda `AddListener` 订阅且无退订。
- [Assets/Scripts/UI/Mvc/WardrobeView.cs:40](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobeView.cs#L40) — `Awake` 第 40–46 行对部位栏、单品卡、色板及 7 个功能按钮全部使用匿名闭包 lambda `AddListener`，无退订。
- [Assets/Scripts/UI/Mvc/WeaponArsenalView.cs:101](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs#L101) — `Awake` 第 101–135 行对导轨、预设、武器卡、配件卡及 12 个操作按钮全部使用匿名闭包 lambda `AddListener`，无退订。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:48](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L48) — `Awake` 第 48–49 行使用匿名闭包 lambda 订阅页签/画质按钮，第 50–55 行对 6 个操作按钮 `AddListener`，均无 `RemoveListener` 退订。
- [Assets/Scripts/UI/Settings/SettingsRowView.cs:29](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsRowView.cs#L29) — `Bind` 第 29–39 行对分段按钮、滑块、开关、下拉框、改键按钮全部使用匿名闭包 lambda `AddListener`，无退订且重复 `Bind` 会叠加监听。
- *(附生命周期不对称项)*：[InitialNamePanelView.cs:17](file:///e:/Unity资产/FPS/Assets/Scripts/UI/InitialNamePanelView.cs#L17)、[CustomizationView.cs:23](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomizationView.cs#L23)、[LobbyDialogView.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyDialogView.cs#L15)、[LobbyPageView.cs:34](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyPageView.cs#L34)、[LobbySocialView.cs:96](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L96)、[ProfilePanelView.cs:37](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/ProfilePanelView.cs#L37)、[PresetAvatarUI.cs:21](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PresetAvatarUI.cs#L21)、[MultiplayerLobbyUI.cs:43](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs#L43)、[PartyLobbyUI.cs:27](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyUI.cs#L27)、[RoomEntryUI.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/RoomEntryUI.cs#L15)、[GameSettingsService.cs:40](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsService.cs#L40) 均在 `Awake`/`Initialize` 订阅而在 `OnDestroy` 退订，未遵循 `OnEnable` 订阅、`OnDisable` 退订规范。

---

### 2.4 跨模块直接引用具体类，而不是接口或事件（共 54 处核心耦合点）

- [Assets/Scripts/Account/AccountClient.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs#L19) — `Account` 直接引用 `Customization` 具体类 `AccountUid`、`PlayerProfileData`（第 24 行）与 `DisplayNameRules`（第 192 行）。
- [Assets/Scripts/Account/GameStartProfileLoader.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Account/GameStartProfileLoader.cs#L19) — `Account` 直接引用 `Lobby` 具体类 `DedicatedServerBootstrap`（[LoginSceneBootstrap.cs:17](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneBootstrap.cs#L17)、[PvpCareerReporter.cs:29](file:///e:/Unity资产/FPS/Assets/Scripts/Account/PvpCareerReporter.cs#L29) 同理）。
- [Assets/Scripts/Account/LoginSceneController.cs:144](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs#L144) — `Account` 直接引用 `Lobby` 具体类 `GameFlowScenes` 与 `Customization` 具体类 `DisplayNameRules`（第 178 行）。
- [Assets/Scripts/Base/EnemyBase.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L25) — `Base` 底层基类直接持有 `Player` 具体类 `PlayerModel`、访问 `Manager` 具体类 `UIManager`/`GameManager`（第 73、100 行）并直接操作 `UI` 具体视图 `EnemyHealthBarUI`（第 174 行）。
- [Assets/Scripts/Base/EnemyStateBase.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyStateBase.cs#L19) — `Base` 状态基类直接耦合 `Manager` 具体类 `MonoManager`。
- [Assets/Scripts/Base/PlayerStateBase.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs#L10) — `Base` 状态基类反向直接耦合 `Player` 具体类 `PlayerController`、`PlayerModel` 与 `Manager` 具体类 `MonoManager`。
- [Assets/Scripts/Base/UIBase.cs:94](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs#L94) — `Base` 抽象 UI 基类反向直接引用具体子类视图 `MainMenuUI.instance.btnExit`。
- [Assets/Scripts/Combat/DamageHitbox.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Combat/DamageHitbox.cs#L10) — `Combat` 受击盒直接绑定 `Base` 具体类 `EnemyBase` 而非统一受击接口，导致 PVE 与 PVP 受击体系割裂。
- [Assets/Scripts/Customization/AccountCharacterPreview.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/AccountCharacterPreview.cs#L10) — `Customization` 直接持有并调用 `Account` 具体类 `AccountClient`。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L10) — `Customization` 视图直接引用 `AccountClient`、`LobbyManager` 与 `LobbyState`（第 231 行）。
- [Assets/Scripts/Customization/PresetAvatarUI.cs:24](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PresetAvatarUI.cs#L24) — `Customization` 直接引用 `AccountClient` 与 `Lobby` 具体类 `PartyLobbyClient`。
- [Assets/Scripts/Customization/PvpCharacterProfile.cs:30](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PvpCharacterProfile.cs#L30) — `Customization` 直接 `GetComponent<PvpPlayerCombat>()` 引用 `Player` 具体战斗类。
- [Assets/Scripts/Customization/RifleGirlAppearance.cs:247](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/RifleGirlAppearance.cs#L247) — `Customization` 外观组件直接引用 `PvpWeapons` 具体类 `PvpWeaponModel`（[WeaponLoadoutRules.cs:280](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WeaponLoadoutRules.cs#L280) 直接引用 `PvpWeaponDefinition`）。
- [Assets/Scripts/Lobby/LobbyManager.cs:127](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L127) — `Lobby` 直接耦合 `Account`（`AccountClient`/`PvpCareerReporter`）、`Customization`（`PvpCharacterProfile` 第 1918 行）、`Player`（`PvpPlayerCombat` 第 190 行）与 `UI` 具体视图（`PvpGameHudUI`/`PvpScoreboardUI` 第 2075–2076 行）。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:298](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L298) — `Lobby` 视图直接操作 `UI` 模块另一个具体视图 `MainMenuUI.instance`。
- [Assets/Scripts/Lobby/MultiplayerLobbyUI.cs:215](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs#L215) — `Lobby` 视图直接调用 `AccountClient` 与 `Customization` 具体视图 `CharacterCustomizationUI.Show`（且与同目录 `PartyLobbyUI` 互相持有具体引用）。
- [Assets/Scripts/Lobby/PartyLobbyClient.cs:53](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L53) — `Lobby` 组队客户端直接耦合 `AccountClient`（[PartyLobbyUI.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyUI.cs#L19)、[PartyMemberSlot.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyMemberSlot.cs#L12)、[RoomEntryUI.cs:13](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/RoomEntryUI.cs#L13) 直接耦合 `PlayerAvatarView`/`RifleGirlAppearance`）。
- [Assets/Scripts/Manager/GameManager.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/GameManager.cs#L7) — `Manager` 直接持有 `Player` 具体视图组件数组 `PlayerModel[]`。
- [Assets/Scripts/Player/PlayerController.cs:119](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L119) — `Player` 直接耦合 `UI/Settings` 具体类 `SettingsPlayerInput`、`SettingsCrouch`、`GameSettingsService`（第 148–149、250 行）、`Manager` 具体类 `GameManager`（第 535 行），并与 `PlayerModel`/`PvpFullBodyController`/`PvpPlayerCombat` 双向耦合。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:194](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L194) — `Player` 直接耦合 `Lobby` 具体类 `LobbyManager`、`LobbyState` 并直接挂载世界空间视图 `PvpTeammateNameplate`（第 321 行）。
- [Assets/Scripts/Player/PlayerWeapon.cs:382](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs#L382) — `Player` 武器直接耦合 `Combat` 具体类 `DamageHitbox` 与 `Base` 具体类 `EnemyBase`（第 385 行）。
- [Assets/Scripts/Player/PvpFullBodyController.cs:54](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs#L54) — `Player` 直接耦合 `PvpWeapons`（`PvpWeaponRig`）、`Customization`（`RifleGirlAppearance`/`PvpCharacterProfile`）、`UI/Settings`（`SettingsPlayerInput`/`SettingsCrouch`/`GameSettingsService`），并在第 105 行直接持有旧版 `PlayerController` 读取音效配置。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L19) — `Player` 直接耦合 `PvpWeapons`（`PvpWeaponRig`/`PvpWeaponCatalog`/`PvpImpactEffects`）、`Customization`（`PvpCharacterProfile`/`WeaponLoadoutRules`）与 `Lobby`（`LobbyManager` 第 565 行）。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:183](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L183) — `Player` 直接耦合 `Customization`（`RifleGirlAppearance`）、`Lobby`（`LobbyManager`/`LobbyState` 第 192 行）与 `PvpWeapons`（`PvpWeaponRig` 第 249 行）。
- [Assets/Scripts/Player/PvpTeammateNameplate.cs:64](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpTeammateNameplate.cs#L64) — `Player` 名牌视图直接耦合 `LobbyState` 具体类。
- [Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs:70](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs#L70) — `PvpWeapons` 数据资产 `ScriptableObject` 反向直接引用 `Player` 具体视图类 `PlayerWeapon`（违反 Data 不依赖 View 原则）。
- [Assets/Scripts/PvpWeapons/PvpWeaponRig.cs:146](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponRig.cs#L146) — `PvpWeapons` 直接引用 `Customization` 具体类 `PvpLoadoutData` 与 `WeaponLoadoutRules`。
- [Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs:46](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L46) — 4 个 `Testing` 探针（含 [LobbyMatchmakingSmokeProbe.cs:57](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs#L57)、[PvpMigrationSmokeProbe.cs:34](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs#L34)、[SettingsRuntimeValidationProbe.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs#L19)）直接跨模块耦合 `Player`、`Lobby`、`Account`、`Customization`、`PvpWeapons`、`UI` 全部具体实现类。
- [Assets/Scripts/UI/ExitMenuUI.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/UI/ExitMenuUI.cs#L19) — View 直接引用另一个具体 View `MainMenuUI`（[TipMenuUI.cs:44](file:///e:/Unity资产/FPS/Assets/Scripts/UI/TipMenuUI.cs#L44) 同理）。
- [Assets/Scripts/UI/LoginUI.cs:5](file:///e:/Unity资产/FPS/Assets/Scripts/UI/LoginUI.cs#L5) — View 直接绑定 `Account` 具体控制器 `LoginSceneController` 并直接持有子 View `InitialNamePanelView`（第 13 行）。
- [Assets/Scripts/UI/MainMenuUI.cs:21](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs#L21) — View 直接耦合 `Account`（`GameStartProfileLoader`/`LoginSceneBootstrap`）、`Lobby`（`PartyLobbyClient`/`LobbyMenuUI`）、`Customization`（`CharacterCustomizationUI`）及同目录 `ExitMenuUI`/`TipMenuUI` 具体 View。
- [Assets/Scripts/UI/PvpGameHudUI.cs:37](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L37) — HUD View 直接引用 `Player` 6 个具体组件、`LobbyManager`/`LobbyState`、`PvpWeaponRig` 及子 View `PvpTacticalWeaponHudView`。
- [Assets/Scripts/UI/PvpScoreboardUI.cs:30](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpScoreboardUI.cs#L30) — 计分板 View 直接耦合 `Player` 具体组件 `PvpPlayerCombat` 与 `LobbyState`。
- [Assets/Scripts/UI/PvpTacticalWeaponHudView.cs:94](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpTacticalWeaponHudView.cs#L94) — 武器 HUD View 方法签名直接接收 `PvpLoadoutCombat`、`PvpWeaponRig`、`PvpFullBodyController` 具体组件而不是只读视图数据结构体。
- [Assets/Scripts/UI/Mvc/CustomRoomController.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomController.cs#L11) — 直接耦合 `LobbyUIRoot`、`CustomRoomView`、`LobbyManager`、`LanDiscovery`、`LobbyState` 具体类。
- [Assets/Scripts/UI/Mvc/LobbyController.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyController.cs#L11) — 控制器直接耦合 `LobbyUIRoot` 及其下属 10 个具体页面 View、`AccountClient`、`PartyLobbyClient`、`LobbyManager`、`LobbyState`，并在构造函数第 27 行直接 `new CustomRoomController`（违反依赖注入原则）。
- [Assets/Scripts/UI/Mvc/LobbyModel.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyModel.cs#L25) — 状态模型直接引用 `LanDiscovery.RoomEntry` 具体发现类。
- [Assets/Scripts/UI/Mvc/LobbyPageView.cs:21](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyPageView.cs#L21) — 页面基类及 `PartyPanelView`(L11)/`ProfilePanelView`(L10)/`RoomListView`(L11)/`UnifiedLobbyView`(L12) 直接持有跨模块具体 View `PlayerAvatarView`、`PartyMemberSlot`、`RoomEntryUI`。
- [Assets/Scripts/UI/Mvc/LobbySocialView.cs:51](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L51) — View 直接耦合 `AccountClient`、`PartyLobbyClient`、另一个具体 View `UnifiedLobbyView`（第 71 行）及 `UI/Settings` 的 `SettingsShape`/`SettingsPalette`。
- [Assets/Scripts/UI/Mvc/LobbyUIRoot.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyUIRoot.cs#L10) — 组合根直接持有全部具体 View、`RifleGirlAppearance`、`AccountClient`、`PartyLobbyClient`、`LobbyManager` 并在第 62 行直接 `new LobbyController`。
- [Assets/Scripts/UI/Mvc/UnifiedLobbyWeaponPose.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyWeaponPose.cs#L10) — 展示姿态 View 直接引用 `PvpWeaponModel`、`AccountClient` 与 `WeaponLoadoutRules`（[WardrobePreview.cs:16](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobePreview.cs#L16)、[WeaponArsenalPreview.cs:18](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs#L18) 直接耦合 `RifleGirlAppearance`/`PvpWeaponModel`）。
- [Assets/Scripts/UI/Mvc/WeaponArsenalView.cs:29](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs#L29) — View 直接引用同级具体 View `WardrobeView`、`WeaponArsenalPreview` 与 `PvpWeaponCatalog`。
- [Assets/Scripts/UI/Settings/GameSettingsData.cs:65](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsData.cs#L65) — 纯设置数据类反向直接调用输入控制类 `SettingsPlayerInput` 静态方法。
- [Assets/Scripts/UI/Settings/GameSettingsService.cs:31](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsService.cs#L31) — 设置服务直接耦合 `Lobby` 模块 `DedicatedServerBootstrap` 并挂载 3 个具体 View/Audio 组件。
- [Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs:20](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs#L20) — 准星 View 直接耦合 `Player` 模块具体类 `PvpFullBodyController`、`PlayerController` 与 `PvpPlayerCombat`。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L12) — `UI/Settings` 具体视图跨子模块继承 `UI/Mvc` 的 `LobbyPageView`，且与子项 `SettingsRowView`（[SettingsRowView.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsRowView.cs#L19)）双向直接持有具体类引用。

---

### 2.5 静态单例、FindObjectOfType、GameObject.Find（共 64 处）

- [Assets/Scripts/Account/AccountClient.cs:14](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs#L14) — 定义跨系统静态单例 `AccountClient.Instance` 与自举入口 `EnsureInstance()`（第 69 行）。
- [Assets/Scripts/Account/AccountClient.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs#L73) — 调用 `FindObjectOfType<AccountClient>()` 全场景查找实例。
- [Assets/Scripts/Account/GameStartProfileLoader.cs:37](file:///e:/Unity资产/FPS/Assets/Scripts/Account/GameStartProfileLoader.cs#L37) — 业务代码访问静态单例 `AccountClient.EnsureInstance()`（[LoginSceneController.cs:45](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs#L45) 同理）。
- [Assets/Scripts/Base/EnemyBase.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L73) — 跨模块访问静态单例 `UIManager.instance` 与第 100 行 `GameManager.instance`。
- [Assets/Scripts/Base/EnemyStateBase.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyStateBase.cs#L19) — 访问静态单例 `MonoManager.instance`（[PlayerStateBase.cs:17](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs#L17) 访问 `PlayerController.instance` 与第 23 行 `MonoManager.instance`）。
- [Assets/Scripts/Base/SingleMonoBase.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Base/SingleMonoBase.cs#L9) — 定义泛型静态单例基类及公共静态字段 `public static T instance`（第 11 行）。
- [Assets/Scripts/Base/UIBase.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs#L7) — 继承 `SingleMonoBase<T>` 使所有派生 UI 成为静态单例，并在第 94 行访问 `MainMenuUI.instance`。
- [Assets/Scripts/Customization/AccountCharacterPreview.cs:20](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/AccountCharacterPreview.cs#L20) — 访问跨系统静态单例 `AccountClient.EnsureInstance()`。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L9) — 定义静态单例字段 `current`，并在第 50、53 行访问 `AccountClient.EnsureInstance()` 与 `LobbyManager.Instance`。
- [Assets/Scripts/Customization/PresetAvatarUI.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PresetAvatarUI.cs#L19) — 访问跨系统静态单例 `AccountClient.Instance` 与 `PartyLobbyClient.Instance`（第 24、27–28、37–38 行）。
- [Assets/Scripts/Customization/WardrobeGeometry.cs:38](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WardrobeGeometry.cs#L38) — 调用 `host.Find(path)` 按硬编码层级路径查找蒙皮网格。
- [Assets/Scripts/Lobby/DedicatedServerBootstrap.cs:46](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/DedicatedServerBootstrap.cs#L46) — 访问静态单例 `LobbyManager.Instance`（第 56 行同）。
- [Assets/Scripts/Lobby/LobbyManager.cs:17](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L17) — 定义跨系统静态单例 `LobbyManager.Instance`，并在第 524、845、1424 行访问 `AccountClient` 单例（外加 29 处访问 NGO `NetworkManager.Singleton`）。
- [Assets/Scripts/Lobby/LobbyManager.cs:223](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L223) — `Start` 调用 `FindObjectOfType<UnityTransport>()` 查找传输层组件。
- [Assets/Scripts/Lobby/LobbyManager.cs:1979](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L1979) — 每次计算出生/重生点时调用 `GameObject.Find(baseName)` 查找红蓝基地物体。
- [Assets/Scripts/Lobby/LobbyManager.cs:2075](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L2075) — 进局切场景后调用 `GameObject.Find("GamePanel")` 与第 2076 行 `GameObject.Find("RecordPanel")` 查找 HUD 根节点。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:13](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L13) — 继承 `UIBase<LobbyMenuUI>` 单例，并在第 41 行访问 `LobbyManager.Instance`、第 298 行访问 `MainMenuUI.instance`。
- [Assets/Scripts/Lobby/LobbyState.cs:127](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyState.cs#L127) — 8 处反向访问静态单例 `LobbyManager.Instance`（第 127、311、319、326、333、340、380、387 行）。
- [Assets/Scripts/Lobby/LobbyTestGUI.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyTestGUI.cs#L11) — 访问静态单例 `LobbyManager.Instance`。
- [Assets/Scripts/Lobby/LobbyUI.cs:13](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L13) — 定义静态单例 `LobbyUI.Instance` 并在第 31 行访问 `LobbyManager.Instance`。
- [Assets/Scripts/Lobby/MultiplayerLobbyUI.cs:90](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs#L90) — 同时访问 `AccountClient`、`LobbyManager.Instance`（第 95 行）与 `PartyLobbyClient.Instance`（第 102 行）三个跨系统单例。
- [Assets/Scripts/Lobby/PartyLobbyClient.cs:35](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L35) — 定义静态单例 `PartyLobbyClient.Instance` / `EnsureInstance()`，并访问 `AccountClient.Instance`（第 53 行）与 `LobbyManager.Instance`（第 190 行）。
- [Assets/Scripts/Lobby/PartyLobbyUI.cs:35](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyUI.cs#L35) — 访问 `PartyLobbyClient.EnsureInstance()` 与 `AccountClient.EnsureInstance()`（第 36 行）。
- [Assets/Scripts/Manager/GameManager.cs:5](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/GameManager.cs#L5) — 继承 `SingleMonoBase<GameManager>` 静态单例（[MonoManager.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/MonoManager.cs#L9)、[UIManager.cs:8](file:///e:/Unity资产/FPS/Assets/Scripts/Manager/UIManager.cs#L8) 同理）。
- [Assets/Scripts/Player/PlayerController.cs:18](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L18) — 继承 `SingleMonoBase<PlayerController>` 静态单例，并在第 250 行访问 `GameSettingsService.Current`、第 535 行访问 `GameManager.instance`。
- [Assets/Scripts/Player/PlayerController.cs:642](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L642) — 调用 `GameObject.Find("CrossHair")` 与第 648 行 `GameObject.Find("CrossHairPoint")` 全局按名查找准星。
- [Assets/Scripts/Player/PlayerModel.cs:75](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L75) — 多处访问静态单例 `PlayerController.instance`（第 75、95–96、278 行）。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:97](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L97) — 访问 `PlayerController.instance` 与第 194 行跨模块静态单例 `LobbyManager.Instance`。
- [Assets/Scripts/Player/PvpFullBodyController.cs:116](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs#L116) — 定义静态单例属性 `PvpFullBodyController.LocalPlayer`，并在第 292 行访问 `PlayerController.instance`、第 498 行访问 `GameSettingsService.Current`。
- [Assets/Scripts/Player/PvpFullBodyController.cs:295](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpFullBodyController.cs#L295) — 调用 `GameObject.Find("CrossHair")` 与第 297 行 `GameObject.Find("CrossHairPoint")`。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:565](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L565) — 访问跨系统静态单例 `LobbyManager.Instance`。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:192](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L192) — 10 处访问 `LobbyManager.Instance`、第 663 行访问 `PvpFullBodyController.LocalPlayer`、第 669 与 894 行访问 `PlayerController.instance`。
- [Assets/Scripts/PvpWeapons/PvpImpactEffects.cs:20](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpImpactEffects.cs#L20) — 定义自建场景对象的隐藏静态单例 `private static PvpImpactEffects instance`。
- [Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs:834](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L834) — 第 834–846、932 行连续调用 `FindObjectsOfType<...>()` 查找并销毁场景组件。
- [Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs:84](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs#L84) — 调用 `FindObjectOfType<MultiplayerLobbyUI>(true)` 并访问 `AccountClient`/`PartyLobbyClient`/`LobbyManager` 单例。
- [Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs:141](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs#L141) — 第 141、194、360、362、476、511 行共 6 处调用 `FindObjectOfType` / `FindObjectsOfType`。
- [Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs:47](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs#L47) — 第 47、139、142 行共 4 处调用 `FindObjectOfType<...>()`，第 130 行调用 `transform.Find("Dropdown List")`。
- [Assets/Scripts/UI/ExitMenuUI.cs:6](file:///e:/Unity资产/FPS/Assets/Scripts/UI/ExitMenuUI.cs#L6) — 继承 `UIBase<ExitMenuUI>` 单例并在第 19 行访问 `MainMenuUI.instance`（[TipMenuUI.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/UI/TipMenuUI.cs#L10) 及第 44 行同理）。
- [Assets/Scripts/UI/MainMenuUI.cs:6](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs#L6) — 继承 `UIBase<MainMenuUI>` 单例并访问 `ExitMenuUI.instance`（第 44 行）、`TipMenuUI.instance`（第 80、95、109 行）、`PartyLobbyClient.Instance`（第 108 行）、`LobbyMenuUI.instance`（第 112 行）。
- [Assets/Scripts/UI/PvpGameHudUI.cs:71](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpGameHudUI.cs#L71) — 第 71、232、238、244、266、272 行大量使用 `transform.Find(...)` 硬编码路径查找 UI，第 141 行起 5 处访问 `LobbyManager.Instance`，第 301 行调用 `FindObjectsOfType<PvpPlayerCombat>()`。
- [Assets/Scripts/UI/PvpScoreboardUI.cs:86](file:///e:/Unity资产/FPS/Assets/Scripts/UI/PvpScoreboardUI.cs#L86) — 第 86、110 行使用 `transform.Find(...)` 查找列表，第 127 行调用 `FindObjectsOfType<PvpPlayerCombat>()`。
- [Assets/Scripts/UI/Mvc/LobbySocialView.cs:325](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L325) — 调用 `navigation.Find("Requests Badge")`。
- [Assets/Scripts/UI/Mvc/LobbyUIRoot.cs:53](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyUIRoot.cs#L53) — 连续调用 `AccountClient.EnsureInstance()`、`PartyLobbyClient.EnsureInstance()`（第 54 行）与 `LobbyManager.Instance`（第 61 行）（[UnifiedLobbyWeaponPose.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/UnifiedLobbyWeaponPose.cs#L19) 同样调用 `AccountClient.EnsureInstance()`）。
- [Assets/Scripts/UI/Mvc/WardrobePreview.cs:42](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobePreview.cs#L42) — 第 42、49 行调用 `Find("Hand_R_Socket")` / `Find("Left_Handle")`（[WardrobeView.cs:39](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WardrobeView.cs#L39)、[WeaponArsenalView.cs:99](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalView.cs#L99) 与第 269 行同样调用 `transform.Find`）。
- [Assets/Scripts/UI/Settings/GameSettingsService.cs:14](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsService.cs#L14) — 定义跨系统静态单例 `instance` 与全局静态可变状态 `GameSettingsService.Current`（被 `SettingsAudioChannel.cs:17`、`SettingsPanelView.cs:59`、`SettingsPlayerInput.cs:28`、`SettingsVideoAudioChannel.cs:16` 跨类直接访问）。
- [Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs:20](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsGameplayCrosshair.cs#L20) — 同时访问 `PvpFullBodyController.LocalPlayer`、`PlayerController.instance`（第 21 行）与 `GameSettingsService.Current`（第 15 行）三个静态全局入口。
- [Assets/Scripts/UI/Settings/SettingsPanelView.cs:125](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L125) — 第 125–126 行在 `SelectTab` 中调用 `transform.Find("ActiveEdge")` 与 `transform.Find("Icon")`。

---

### 2.6 公共字段被其它类随意改写（共 36 处运行时跨类改写链）

- [Assets/Scripts/Account/LoginSceneBootstrap.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneBootstrap.cs#L25) — 直接改写 `GameStartProfileLoader.ReuseAuthenticatedProfile` 公共字段（定义于 [GameStartProfileLoader.cs:15](file:///e:/Unity资产/FPS/Assets/Scripts/Account/GameStartProfileLoader.cs#L15)）。
- [Assets/Scripts/Base/PlayerStateBase.cs:47](file:///e:/Unity资产/FPS/Assets/Scripts/Base/PlayerStateBase.cs#L47) — 在第 47、52、78 行（以及 [PlayerHoverState.cs:24](file:///e:/Unity资产/FPS/Assets/Scripts/Player/State/PlayerHoverState.cs#L24)）跨类直接改写 `PlayerModel.verticalSpeed` 公共字段（定义于 [PlayerModel.cs:39](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L39)）。
- [Assets/Scripts/Base/SingleMonoBase.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Base/SingleMonoBase.cs#L11) — `public static T instance;` 未加访问保护，任意外部类可随时覆写全局单例引用。
- [Assets/Scripts/Base/UIBase.cs:94](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs#L94) — 穿透 `MainMenuUI` 公共字段 `public Button btnExit`（定义于 [MainMenuUI.cs:19](file:///e:/Unity资产/FPS/Assets/Scripts/UI/MainMenuUI.cs#L19)）直接修改其 GameObject 激活状态。
- [Assets/Scripts/Customization/CharacterCustomizationUI.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/CharacterCustomizationUI.cs#L73) — 第 73–82 行闭包直接改写 `CharacterAppearanceData`（6 个公共字段）与 `PvpLoadoutData`（3 个公共字段）（定义于 [PlayerProfileData.cs:7](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/PlayerProfileData.cs#L7) 与第 51 行）。
- [Assets/Scripts/Customization/WardrobeItems.cs:71](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WardrobeItems.cs#L71) — 第 71、74–75 行直接改写 `CharacterAppearanceData.wardrobeItems` 与 `wardrobeColors` 公共字段。
- [Assets/Scripts/Customization/WeaponLoadoutRules.cs:190](file:///e:/Unity资产/FPS/Assets/Scripts/Customization/WeaponLoadoutRules.cs#L190) — 第 190–276 行多处直接改写 `PvpLoadoutData` 与 `WeaponPresetEntry` 的全部公共字段。
- [Assets/Scripts/Enemy/State/ZombieIdleState.cs:11](file:///e:/Unity资产/FPS/Assets/Scripts/Enemy/State/ZombieIdleState.cs#L11) — 通过 `EnemyBase.navMeshAgent` 公共字段（定义于 [EnemyBase.cs:22](file:///e:/Unity资产/FPS/Assets/Scripts/Base/EnemyBase.cs#L22)）直接清零内部寻路速度。
- [Assets/Scripts/Lobby/LanDiscovery.cs:384](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L384) — 第 384–396 行直接改写对外暴露在 `Rooms` 列表中的 `RoomEntry`（[LanDiscovery.cs:74](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LanDiscovery.cs#L74)）全部 13 个公共可变字段。
- [Assets/Scripts/Lobby/LobbyManager.cs:196](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L196) — 第 196–206 行直接改写 `CareerPlayerResultData` 与 `CareerMatchResultData` 的全部公共字段（定义于 [PvpCareerReporter.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Account/PvpCareerReporter.cs#L9)）。
- [Assets/Scripts/Lobby/LobbyManager.cs:381](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L381) — 第 381、383、757、801 行跨类直接操作 `LobbyState` 未加 `readonly` 的公共 `NetworkVariable` 字段 `GameModeValue`、`MatchedSessionId`、`PvpIsPreparingMatch.Value`（定义于 [LobbyState.cs:76](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyState.cs#L76)–100）。
- [Assets/Scripts/Lobby/LobbyMenuUI.cs:455](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyMenuUI.cs#L455) — 与 [LobbyTestGUI.cs:34](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyTestGUI.cs#L34)、[LobbyUI.cs:169](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyUI.cs#L169)、[CustomRoomController.cs:132](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomController.cs#L132) 多处从外部直接改写 `LobbyManager` 公共状态。
- [Assets/Scripts/Lobby/MultiplayerLobbyUI.cs:52](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/MultiplayerLobbyUI.cs#L52) — 跨类直接改写 `UIBase` 暴露的公共字段 `roomMenu.show = false`（定义于 [UIBase.cs:9](file:///e:/Unity资产/FPS/Assets/Scripts/Base/UIBase.cs#L9)）。
- [Assets/Scripts/Lobby/PartyLobbyClient.cs:25](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L25) — 直接改写对外暴露对象树的公共字段 `state.party.match = null`（定义于 [PartyLobbyClient.cs:12](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/PartyLobbyClient.cs#L12)）。
- [Assets/Scripts/Lobby/Editor/LobbySceneBuilder.cs:59](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/LobbySceneBuilder.cs#L59) — 第 59–63 行直接改写 `LobbyManager` 的公共字段 `transport`、`lobbyStatePrefab`、`discovery`（定义于 [LobbyManager.cs:21](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/LobbyManager.cs#L21)–41）。
- [Assets/Scripts/Lobby/Editor/PlayerNetworkPrefabBuilder.cs:83](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/PlayerNetworkPrefabBuilder.cs#L83) — 直接改写 `PlayerNetworkSync.playerModel` 公共字段及第 92–98 行 `PvpPlayerCombat` 的 7 个公共表现字段。
- [Assets/Scripts/Lobby/Editor/ViewmodelPrefabBuilder.cs:78](file:///e:/Unity资产/FPS/Assets/Scripts/Lobby/Editor/ViewmodelPrefabBuilder.cs#L78) — 第 78–89 行直接改写 `FirstPersonViewmodel` 的 7 个公共字段（定义于 [FirstPersonViewmodel.cs:31](file:///e:/Unity资产/FPS/Assets/Scripts/Player/FirstPersonViewmodel.cs#L31)–49）。
- [Assets/Scripts/NetTest/Editor/NetTestSceneBuilder.cs:88](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/Editor/NetTestSceneBuilder.cs#L88) — 直接改写 `NetTestManager.cubePrefab` 公共字段（定义于 [NetTestManager.cs:23](file:///e:/Unity资产/FPS/Assets/Scripts/NetTest/NetTestManager.cs#L23)）。
- [Assets/Scripts/Player/PlayerController.cs:279](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L279) — 跨类直接改写 `PlayerModel.externalMoveVelocity` 公共字段（定义于 [PlayerModel.cs:59](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L59)）。
- [Assets/Scripts/Player/PlayerModel.cs:96](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerModel.cs#L96) — 跨类直接改写 `PlayerController.instance.currentPlayerModel = null` 公共字段（定义于 [PlayerController.cs:20](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerController.cs#L20)）。
- [Assets/Scripts/Player/PlayerNetworkSync.cs:102](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerNetworkSync.cs#L102) — 第 102–103 行跨类直接改写 `PlayerController.disableModelSwitching` 与 `PlayerController.currentPlayerModel` 两个公共字段。
- [Assets/Scripts/Player/PvpLoadoutCombat.cs:248](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpLoadoutCombat.cs#L248) — 跨类直接改写 `PlayerWeapon.bulletSpawnPoint = rig.Muzzle` 公共字段（定义于 [PlayerWeapon.cs:10](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PlayerWeapon.cs#L10)）。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:503](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L503) — 第 503、505 行跨实例直接自增攻击者暴露的 `attacker.Kills.Value++` 与 `attacker.HeadshotKills.Value++`。
- [Assets/Scripts/Player/PvpPlayerCombat.cs:876](file:///e:/Unity资产/FPS/Assets/Scripts/Player/PvpPlayerCombat.cs#L876) — 穿透 `m_NetworkSync.playerModel` 公共字段直接改写 `PlayerModel.externalMoveVelocity = Vector3.zero`。
- [Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/PvpWeapons/PvpWeaponDefinition.cs#L73) — `ApplyToLegacy` 第 73–80 行连续直接覆写 `PlayerWeapon` 的 `damage`、`range`、`bulletInterval`、`magazineSize` 等 8 个公共字段。
- [Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs:110](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/DemoAlignmentRuntimeProbe.cs#L110) — 第 110–120 行直接改写 `GameSettingsService.Current` 内部 `GameSettingsData` 的 11 个公共字段（[SettingsRuntimeValidationProbe.cs:87](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/SettingsRuntimeValidationProbe.cs#L87) 同理），并在第 505、864、872 行直接改写 `PvpPlayerCombat.CurrentHealth.Value`、`LobbyManager.transport`、`LobbyState.IsStarted.Value`。
- [Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs:79](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/LobbyMatchmakingSmokeProbe.cs#L79) — 与 [PvpMigrationSmokeProbe.cs:145](file:///e:/Unity资产/FPS/Assets/Scripts/Testing/PvpMigrationSmokeProbe.cs#L145) 直接改写 `LobbyManager.dedicatedServerAddress`、`dedicatedServerPort`、`dedicatedServerRoomCount` 公共字段。
- [Assets/Scripts/UI/Mvc/CustomRoomController.cs:30](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/CustomRoomController.cs#L30) — 第 30–31、116 行穿透 `CustomRoomView` 的公共字段 `localName`、`browseTitle`、`createButton` 直接修改子控件状态。
- [Assets/Scripts/UI/Mvc/LobbyModel.cs:73](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbyModel.cs#L73) — 第 73–81 行直接改写 `CharacterAppearanceData` 与 `PvpLoadoutData` 的 9 个公共字段。
- [Assets/Scripts/UI/Mvc/LobbySocialStyle.cs:46](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialStyle.cs#L46) — 第 46–47、54–55、134 行（及 [LobbySocialView.cs:90](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/LobbySocialView.cs#L90)–91）直接改写 `SettingsShape` 的 6 个公共字段与 `UnifiedLobbyIcon.symbol` 公共字段。
- [Assets/Scripts/UI/Mvc/ProfilePanelView.cs:128](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/ProfilePanelView.cs#L128) — 第 128、137、142 行（及 [AccountClient.cs:200](file:///e:/Unity资产/FPS/Assets/Scripts/Account/AccountClient.cs#L200)、[LoginSceneController.cs:189](file:///e:/Unity资产/FPS/Assets/Scripts/Account/LoginSceneController.cs#L189)）直接改写 `PersonalProfileData` 的公共字段。
- [Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs:58](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Mvc/WeaponArsenalPreview.cs#L58) — 第 58、218–219、249–255 行直接改写 `ArsenalCharacterWeaponIK`（第 426–433 行）暴露的 8 个公共字段。
- [Assets/Scripts/UI/Settings/GameSettingsData.cs:98](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/GameSettingsData.cs#L98) — `SettingDefinition.Set` 通过反射直接改写 `GameSettingsData`（第 12–30 行）暴露的全部 25 个公共字段，且 [SettingsPanelView.cs:219](file:///e:/Unity资产/FPS/Assets/Scripts/UI/Settings/SettingsPanelView.cs#L219) 直接改写 `Draft.displayMode` 与 `Draft.resolution`。

---

## 三、现状依赖图（文字版）与循环依赖清单

### 3.1 模块级现状依赖全景图

```text
                       ┌──────────────────────────────────────────────────┐
                       │                 Testing (4 探针)                  │
                       │  单向重度依赖 Account / Lobby / Player /          │
                       │  Customization / PvpWeapons / UI.Mvc / UI.Settings│
                       └────────────────────────┬─────────────────────────┘
                                                │ (全量具体类依赖)
                                                ▼
  ┌─────────────────────────────────────────────────────────────────────────────────────┐
  │                                  上层 UI 与控制网                                    │
  │                                                                                     │
  │   ┌──────────────┐       双向循环        ┌────────────────┐      双向循环            │
  │   │  UI (根目录)  │◄────────────────────►│   UI / Mvc     │◄──────────────┐         │
  │   └──────┬───────┘ (非直接，经Lobby/Base) └───────┬────────┘               │         │
  │          │▲                                      │                        ▼         │
  │          ││ 双向循环                              │                ┌───────────────┐ │
  │          ││ (MainMenuUI<->LobbyMenuUI,           │                │ UI / Settings │ │
  │          ││  PvpGameHudUI<->LobbyManager)        │                └───────┬───────┘ │
  └──────────┼┼──────────────────────────────────────┼────────────────────────┼─────────┘
             ││                                      │                        │▲
             ▼│                                      ▼                        ││ 双向循环
      ┌──────────────┐       双向循环        ┌────────────────┐               ││ (SettingsPlayerInput
   ┌─►│    Lobby     │◄────────────────────►│ Customization  │◄──────────┐   ││  <-> PlayerController/
   │  └──────┬───────┘                      └───────┬────────┘           │   ││  PvpFullBodyController;
   │         │▲                                     │▲                   │   ││  SettingsGameplayCrosshair)
   │双向循环  ││ 双向循环                             ││ 双向循环          │   ││
   │(Account ││ (LobbyManager                       ││ (PvpCharacter     │   ▼│
   │ <->     ││  <-> PvpPlayerCombat/               ││  Profile <->      │  ┌──────────────┐
   │ Lobby)  ││  PlayerNetworkSync)                 ││  PvpPlayerCombat) │  │    Player    │
   │         ▼│                                     ▼│                   │  └──────┬───────┘
   │  ┌──────────────┐                      ┌────────────────┐           │         │▲
   └─►│   Account    │◄────────────────────►│   PvpWeapons   │───────────┼─────────┘│
      └──────────────┘   (Account <->       └────────────────┘  双向循环  │  双向循环 │
                          Customization          ▲        │    (PvpWeapon│  (Player  │
                          双向循环)               └────────┘    Definition│   <->     │
                                                 (Customization <->Player│  Base &   │
                                                  <-> PvpWeapons 双向循环)│  Manager) │
                                                                         │          ▼│
      ┌──────────────┐       双向循环        ┌────────────────┐           │  ┌──────────────┐
      │    Utils     │◄────────────────────►│      Base      │◄──────────┴──┤   Manager    │
      └──────────────┘  (StateMachine <->   └───────┬────────┘  双向循环     └──────────────┘
                         StateBase)                 │▲          (Base <->
                                                    ▼│           Manager & UI)
      ┌──────────────┐     单向继承          ┌────────────────┐
      │    Enemy     │─────────────────────►│     Combat     │───► Base (EnemyBase)
      └──────────────┘  (Enemy -> Base/Utils)└────────────────┘
```

### 3.2 已确认的 13 组模块级循环依赖（双向死锁环）

由于全项目处于单一默认程序集 `Assembly-CSharp`（0 个 `.asmdef`），目前已形成 **13 组直接双向模块循环依赖**，导致任何单个目录都无法独立编译或单测：

1. **`Account` ↔ `Customization`**
   - `Account → Customization`：`AccountClient`、`LoginSceneController` 引用 `PlayerProfileData`、`AccountUid`、`DisplayNameRules`。
   - `Customization → Account`：`AccountCharacterPreview`、`CharacterCustomizationUI`、`PresetAvatarUI` 引用 `AccountClient`。
2. **`Account` ↔ `Lobby`**
   - `Account → Lobby`：`GameStartProfileLoader`、`LoginSceneBootstrap`、`LoginSceneController`、`PvpCareerReporter` 引用 `DedicatedServerBootstrap`、`GameFlowScenes`。
   - `Lobby → Account`：`LobbyManager`、`MultiplayerLobbyUI`、`PartyLobbyClient`、`PartyLobbyUI` 引用 `AccountClient`、`PvpCareerReporter`。
3. **`Customization` ↔ `Lobby`**
   - `Customization → Lobby`：`CharacterCustomizationUI` 引用 `LobbyManager`/`LobbyState`；`PresetAvatarUI` 引用 `PartyLobbyClient`。
   - `Lobby → Customization`：`LobbyManager`、`LobbyState`、`PartyLobbyUI`、`PartyMemberSlot`、`RoomEntryUI` 引用 `PlayerProfileData`、`PvpCharacterProfile`、`RifleGirlAppearance`、`PlayerAvatarView`。
4. **`Lobby` ↔ `Player`**
   - `Lobby → Player`：`LobbyManager` 直接查找和操作 `PvpPlayerCombat`。
   - `Player → Lobby`：`PlayerNetworkSync`、`PvpLoadoutCombat`、`PvpPlayerCombat`、`PvpTeammateNameplate`、`PlayerController` 引用 `LobbyManager`、`LobbyState`、`LobbyTeam`。
5. **`Lobby` ↔ `UI`**
   - `Lobby → UI`：`LobbyManager` 直接调用 `PvpGameHudUI.AttachTo`、`PvpScoreboardUI.AttachTo`；`LobbyMenuUI` 调用 `MainMenuUI.instance`。
   - `UI → Lobby`：`MainMenuUI`、`PvpGameHudUI`、`PvpScoreboardUI` 引用 `LobbyManager`、`LobbyState`、`PartyLobbyClient`、`LobbyMenuUI`。
6. **`Customization` ↔ `Player`**
   - `Customization → Player`：`PvpCharacterProfile` 直接 `GetComponent<PvpPlayerCombat>()`。
   - `Player → Customization`：`PvpFullBodyController`、`PvpLoadoutCombat`、`PvpPlayerCombat` 引用 `RifleGirlAppearance`、`PvpCharacterProfile`、`WeaponLoadoutRules`。
7. **`Customization` ↔ `PvpWeapons`**
   - `Customization → PvpWeapons`：`RifleGirlAppearance` 引用 `PvpWeaponModel`；`WeaponLoadoutRules` 引用 `PvpWeaponDefinition`。
8. **`PvpWeapons` ↔ `Customization` & `PvpWeapons` ↔ `Player`（第 7、8 组）**
   - `PvpWeapons → Customization`：`PvpWeaponRig` 引用 `PvpLoadoutData`、`WeaponLoadoutRules`。
   - `PvpWeapons → Player`：`PvpWeaponDefinition.ApplyToLegacy` 反向引用 `PlayerWeapon`（而 `Player` 大量引用 `PvpWeapons`）。
9. **`Player` ↔ `UI/Settings`**
   - `Player → UI/Settings`：`PlayerController`、`PvpFullBodyController` 引用 `SettingsPlayerInput`、`SettingsCrouch`、`GameSettingsService`。
   - `UI/Settings → Player`：`SettingsGameplayCrosshair` 引用 `PvpFullBodyController`、`PlayerController`、`PvpPlayerCombat`。
10. **`UI/Mvc` ↔ `UI/Settings`**
    - `UI/Mvc → UI/Settings`：`LobbyUIRoot`/`LobbyController` 引用 `SettingsPanelView`；`LobbySocialStyle`/`LobbySocialView` 引用 `SettingsShape`/`SettingsPalette`。
    - `UI/Settings → UI/Mvc`：`SettingsPanelView` 跨目录继承 `LobbyPageView`。
11. **`Base` ↔ `UI`、`Base` ↔ `Player`、`Base` ↔ `Manager`、`Base` ↔ `Utils`、`Manager` ↔ `Player`（底层五连环，第 11–13+ 组）**
    - `UIBase`（Base）反向引用子类 `MainMenuUI`（UI）；
    - `EnemyBase`/`PlayerStateBase`（Base）反向引用 `PlayerController`/`PlayerModel`（Player）与 `GameManager`/`UIManager`/`MonoManager`（Manager），而 `Manager` 与 `Player` 又继承 `SingleMonoBase`（Base）；
    - `GameManager`（Manager）持有 `PlayerModel[]`（Player），而 `PlayerController`（Player）调用 `GameManager.instance`（Manager）；
    - `StateBase`（Base）引用 `IStateMachineOwner`（Utils），而 `StateMachine`（Utils）引用 `StateBase`（Base）。

### 3.3 典型类级直接双向耦合（`ClassA <-> ClassB`）
- `LobbyManager` ↔ `LobbyState`、`LobbyManager` ↔ `PvpPlayerCombat`、`LobbyManager` ↔ `PvpGameHudUI`、`DedicatedServerBootstrap` ↔ `LobbyManager`
- `PlayerController` ↔ `PlayerModel` ↔ `PlayerWeapon`、`PlayerController` ↔ `PvpFullBodyController` ↔ `PvpLoadoutCombat` ↔ `PvpPlayerCombat` ↔ `PlayerNetworkSync`
- `MainMenuUI` ↔ `UIBase`、`MainMenuUI` ↔ `ExitMenuUI`、`MainMenuUI` ↔ `TipMenuUI`、`MainMenuUI` ↔ `LobbyMenuUI`、`MultiplayerLobbyUI` ↔ `PartyLobbyUI`
- `LobbyUIRoot` ↔ `LobbyController`、`SettingsPanelView` ↔ `SettingsRowView`、`GameSettingsData` ↔ `SettingsPlayerInput`

---

## 四、建议的重构顺序（按“收益/风险比”从高到低排序）

> **排序裁决依据**：严格遵循项目规则 **正确性 > 可读性 > 解耦 > 性能 > 简洁**，同时兼顾一个关键工程现实——`Assets/Editor/` 下有 **39 个编辑器构建与自动校验脚本**直接硬编码引用了 `Assets/Scripts` 的具体类名、公共字段甚至反射内部字段。若一开始盲目重命名核心大类或私有化序列化字段，会立即导致编辑器构建器和 Prefab 序列化大面积断链。

### 第 1 步：止血修复高危正确性 Bug + 隔离 Editor / Testing 编译边界（收益极高 / 风险极低）
- **做什么**：
  1. 修复阻断打包的裸 `UnityEditor` 引用（`PlayerMoveState.cs:3`、`PvpFullBodyController.cs:245`、`Testing/*.cs`）；
  2. 修复静默失效与泄漏 Bug（`EnemyHealthBarUI.cs:22` 的 `update()` 大小写、`PvpPlayerCombat.cs:208` 缓存订阅的 `LobbyState` 实例确保退房退订、`EnemyBase` 补齐 `OnDisable`/`OnDestroy` 停止状态机）；
  3. 将 `Lobby/Editor`、`NetTest/Editor` 建立 Editor 专属 `asmdef`，将 `Testing/` 独立为测试探针 `asmdef`。
- **为什么最先做**：直接消除编译炸雷、内存泄漏和逻辑失效（正确性第一）；不触碰任何场景/Prefab 序列化字段与网络协议，零回归风险，且先把测试探针和 Editor 工具从运行时代码中剥离出去。

### 第 2 步：下沉纯 Data 与纯规则层，斩断底层反向依赖环（收益高 / 风险低）
- **做什么**：
  1. 提取零外部依赖的 `Core/Data` 层：归拢 `PlayerProfileData`（及外观/配装 DTO）、`LobbyTeam`/`LobbyGameMode`、`GameFlowScenes`、`DisplayNameRules`、`WardrobeItems`、`WeaponLoadoutRules`、`GameSettingsData`、`PvpWeaponDefinition`；
  2. 斩断“下层反向依赖上层具体类”的倒置边：移除 `UIBase.cs:94` 对 `MainMenuUI` 的引用（改用回调/事件）、把 `PvpWeaponDefinition.ApplyToLegacy` 移回调用方、把 `GameSettingsData` 对 `SettingsPlayerInput` 的调用反转为纯配置校验、合并 `StateBase` 与 `StateMachine` 到同一底层模块。
- **为什么排第二**：涉及的主要是纯数据结构和无状态纯函数，不牵扯复杂的网络同步时序和动画 IK，改动面干净可控，却能一次性解开 **8 组以上模块级循环依赖**，为后续建立分层 `asmdef` 铺平地基。

### 第 3 步：热路径零 GC 与事件 `OnEnable`/`OnDisable` 成对化治理（收益高 / 风险中低）
- **做什么**：
  1. 消除每帧 `FindObjectsOfType` 与 `GetComponent`：用 `PvpPlayerCombat` 活跃注册表/事件替代 `PvpGameHudUI` 和 `PvpScoreboardUI` 的每帧全场景查找；在 `Awake` 缓存 `PlayerController`、`PlayerModel`、`PlayerNetworkSync`、`PvpGameHudUI`、`SettingsGameplayCrosshair` 中的全部组件引用；
  2. 消除每帧堆分配：为 `PvpLoadoutCombat` 曳光弹建立对象池、拆分 `PvpImpactEffects` 按表面分池、消除 `LanDiscovery` 每帧 `new List<string>()` 与 `SettingsPanelView` 每帧 LINQ + 字符串拼接、缓存 `EnemyStateBase`/`PlayerStateBase` 的 `Action` 委托字段；
  3. 将 UI 与业务组件的匿名闭包 `AddListener` 改为具名方法，统一收敛为 `OnEnable` 订阅、`OnDisable` 退订并清空缓存。
- **为什么排第三**：全部属于**类内部实现优化**（不改变外部通信契约和 Prefab 序列化拓扑），回归风险低，却能立竿见影消除 FPS 开火/开计分板时的帧率尖峰与切场景悬空回调。

### 第 4 步：清理新旧双轨并存包袱，统一跨模块接口（收益中高 / 风险中等）
- **做什么**：
  1. 厘清并隔离两套玩家体系（旧版单机 `PlayerController`+`PlayerModel`+`PlayerWeapon` vs 新版联机 `PvpFullBodyController`+`PvpLoadoutCombat`+`PvpWeaponRig`）以及三套新旧大厅 UI（`LobbyTestGUI`/`LobbyUI` vs `MultiplayerLobbyUI`/`LobbyMenuUI` vs `UI/Mvc/*`），归档已废弃旧脚本或提取最小必要接口（如受击接口 `IDamageable` 统一 PVE `DamageHitbox` 与 PVP 受击，提取准星状态接口解耦 `SettingsGameplayCrosshair` 与玩家控制器）；
  2. 解耦 `PvpFullBodyController` 对旧 `PlayerController` 音效配置的寄生依赖。
- **为什么排第四**：如果不先剥离历史双轨补丁，后续拆分千行大类时会背负大量死分支和兼容胶水代码，事倍功半。

### 第 5 步：按 `View → Logic → Data` 拆分玩家与武器千行上帝类（收益高 / 风险中高）
- **做什么**：
  1. 将 `PvpFullBodyController`（1352 行）、`PlayerController`（1048 行）、`PvpPlayerCombat`（912 行）、`PvpLoadoutCombat`（800 行）、`PvpWeaponRig`（578 行）、`FirstPersonViewmodel`（576 行）按职责拆分为 ≤300 行文件、≤200 行类、≤30 行方法：
     - **View（MonoBehaviour）**：仅负责输入采样、骨骼 IK、相机震屏、粒子音效与 UI 表现；
     - **Logic（纯 C#，可单测）**：运动学速度/斜坡/下蹲解算、后坐力弹簧与散布弹道状态机、预测伤害对账去重逻辑；
     - **Net 同步协调层**：薄封装 `NetworkVariable` 与 ServerRpc/ClientRpc；
  2. 将暴露的 `public` 字段收敛为 `[SerializeField] private _camelCase` + 只读属性（配合 `[FormerlySerializedAs]` 保护现有 Prefab 序列化，并同步适配 `Assets/Editor/` 下的 Prefab 构建脚本）。
- **为什么排第五**：第一人称瞄具像素级对齐、IK 手感与客户端命中预测对时序极度敏感，放在底层数据、对象池和接口稳定之后拆分，并利用项目现有的 `DemoAlignmentRuntimeProbe` 做每步回归验证，才能确保手感零退化。

### 第 6 步：拆分 `LobbyManager`（2208 行）与重型大厅 UI，收口移除全局静态单例（收益中 / 风险最高，压轴执行）
- **做什么**：
  1. 将 `LobbyManager`（2208 行）拆分为专用服引导审批、账号票据与配装核验、房间/匹配会话协调、网络场景加载与出生点生成、赛后结算与生涯上报 5 个独立模块；用场景显式出生点/HUD 注册点替代 `GameObject.Find("RedBase"/"GamePanel"/"RecordPanel")`；
  2. 将 `LobbyMenuUI`（1000 行）、`LobbySocialView`（734 行）、`WeaponArsenalView`（692 行）、`WeaponArsenalPreview`（493 行）拆分为纯 C# 逻辑/光栅化绘图器与薄 View 组件；
  3. 移除 `SingleMonoBase` 及 `AccountClient.Instance` / `LobbyManager.Instance` / `PartyLobbyClient.Instance` 跨系统静态单例，统一由场景组合根（如 `LobbyUIRoot` / Bootstrap）通过构造函数或 `[SerializeField]` 显式注入。
- **为什么放最后**：`LobbyManager` 横跨客户端、Dedicated Server 独立进程、后端 HTTP 票据与多场景切换，耦合半径最大，且 `Assets/Editor/*Validation.cs` 对其有深度绑定；待周边所有子系统边界清晰后最后拆解，返工最少、安全性最高。

---

## 五、第三方资源与自动生成目录清单（严禁列入重构范围）

经全盘扫描 `Assets/` 全目录，确认 **`Assets/Scripts/` 内没有任何第三方脚本混入**；以下目录为**第三方插件/商店资产或引擎自动生成目录，严禁纳入业务重构范围**：

### 5.1 第三方插件与商店资源包目录（不重构）
1. **[Assets/Plugins/MagicaCloth2](file:///e:/Unity资产/FPS/Assets/Plugins/MagicaCloth2)**（150 个 `.cs`，含 `asmdef`）— MagicaCloth 2 商业布料物理插件。
2. **[Assets/Plugins/Low Poly FPS Pack](file:///e:/Unity资产/FPS/Assets/Plugins/Low Poly FPS Pack)**（27 个 `.cs`）— Low Poly FPS Pack 商店武器资源包原始示例脚本与资产。
3. **[Assets/Plugins/EffectCore](file:///e:/Unity资产/FPS/Assets/Plugins/EffectCore)**（9 个 `.cs`）— EffectCore 商店粒子特效资源包。
4. **[Assets/Plugins/YSA Toon](file:///e:/Unity资产/FPS/Assets/Plugins/YSA Toon)**（2 个 `.cs`）— YSA Toon 卡通渲染着色器与辅助脚本。
5. **[Assets/Plugins/TextMesh Pro](file:///e:/Unity资产/FPS/Assets/Plugins/TextMesh Pro)**（0 个 `.cs`）— TextMesh Pro 导入的内置着色器、字体与配置资源。
6. **[Assets/Plugins/ParrelSync](file:///e:/Unity资产/FPS/Assets/Plugins/ParrelSync)**（0 个 `.cs`）— ParrelSync 联机双开插件配置资源。
7. **[Assets/CombatGirlsCharacterPack](file:///e:/Unity资产/FPS/Assets/CombatGirlsCharacterPack)**（35 个 `.cs`，含 2 个 `asmdef`）— 商店角色模型资产包（`Humanoid_Bot`、`RifleGirl`）及其内置 `Unity Toon Shader-URP` 渲染脚本。
8. **[Assets/MMD4Mecanim](file:///e:/Unity资产/FPS/Assets/MMD4Mecanim)**（18 个 `.cs`）— Stereoarts MMD4Mecanim 第三方模型与物理驱动插件。
9. **[Assets/ParrelSync](file:///e:/Unity资产/FPS/Assets/ParrelSync)**（13 个 `.cs`）— ParrelSync 编辑器多开联机调试第三方工具。
10. **[Assets/PvpWeapons/Source](file:///e:/Unity资产/FPS/Assets/PvpWeapons/Source)**（0 个 `.cs`）— 第三方武器资源包的原始模型、贴图、材质、音效与粒子源资产目录。
11. **[Assets/Settings/TutorialInfo](file:///e:/Unity资产/FPS/Assets/Settings/TutorialInfo)**（2 个 `.cs`）— Unity URP 官方项目模板自带的 `Readme` 说明脚本。

### 5.2 引擎自动生成代码目录（不手动重构）
1. **[Assets/Settings/InputSystem/MyInputSystem.cs](file:///e:/Unity资产/FPS/Assets/Settings/InputSystem/MyInputSystem.cs)**（1 个 `.cs`）— Unity Input System 由 `.inputactions` 自动生成的 C# 包装类（只应通过 `.inputactions` 资产重新生成，禁止手改）。
2. **[Assets/Unity.VisualScripting.Generated](file:///e:/Unity资产/FPS/Assets/Unity.VisualScripting.Generated)**（0 个 `.cs`）— Unity Visual Scripting 自动生成资产目录。

### 5.3 项目自研编辑器工具目录（边界提醒）
- **[Assets/Editor](file:///e:/Unity资产/FPS/Assets/Editor)**（39 个 `.cs`）— 属于项目自研的场景/Prefab 构建器与自动化验收脚本（非第三方），不纳入运行时业务三层架构重写，但在后续重构 `Assets/Scripts` 内的字段可访问性与类名时需同步做编译适配。
