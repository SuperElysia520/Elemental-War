# Unity FPS 项目编码与重构执行规范（Coding Rules）

本规范补充全局 Unity C# 规则，适用于 FPS 日常开发与重构。第 6 节列出项目样板。`docs/RefactorAudit.md` 和 `docs/BaselineMetrics.md` 记录重构前的情况，其中的统计阈值仅供历史对照。

---

## 0. 工程取舍

正确性 > 可读性 > 解耦 > 性能 > 简洁。保持网络权威、序列化兼容和生命周期正确，热路径零 GC 是硬约束。非热路径只有在 Profiler 证实瓶颈时才为性能牺牲可读性。

---

## 1. 可读性与封装

- 依据职责和可读性决定是否拆分。行数、嵌套深度、条件长度和参数数量仅供复查。避免为凑数字拆方法、引入参数类或用 `partial class` 掩盖职责混杂。
- 用提前返回减少嵌套，复杂条件可提取为具名表达式。避免难以理解的缩写、嵌套三元表达式和过长的调用链。
- 命名沿用周边代码。新类型和方法通常用 `PascalCase`，私有字段用 `_camelCase`，常量用 `UPPER_SNAKE`，接口用 `I` 前缀。
- 新增状态与配置通过只读属性对外暴露，禁止新增 `public` 字段。保留现有网络与序列化契约。
- 对需要说明的公开契约、调用条件和副作用写 XML 注释。示例引用项目中真实可编译的业务类型。

---

## 2. 委托与事件

- 热路径不创建委托或闭包，会产生分配的方法组提前缓存。非热路径可按可读性使用 lambda 和等待对象，带可变状态的等待对象不得在并行协程间共享。
- `OnEnable` 订阅，`OnDisable` 成对退订。UI 按钮用同一方法组注册和移除监听，其他需要退订的回调也要保留同一委托。

---

## 3. 三层解耦与生命周期权责

- **三层单向依赖与同模块边界**：
  - **View（`MonoBehaviour` / `NetworkBehaviour`）**：只负责输入采样（统一走 `MyInputSystem` / `InputAction` 新输入系统路径）、网络同步转发与视听/UI 表现，**严禁 View 直接引用另一个 View**；
  - **Logic（纯 C# 类）**：承载业务状态机、运动/弹道/规则计算，不继承 `MonoBehaviour`，支持独立单测；**Logic 的生命周期归组合根管理，View 在 `OnDisable` 中只退订自身监听，严禁清空或销毁 Logic 业务状态**；
  - **Data（`ScriptableObject` / `readonly struct`）**：只承载配置参数与只读传输快照，不引用 Logic 或 View；
  - **模块内 vs 跨模块澄清**：**同一模块内部允许 `View` 直接持有其配对 `Logic` 的具体类型**；**跨模块通信**才强制通过接口、事件总线或 SO 事件通道解耦，且只有在“确实存在第二个实现或需要测试替身”时才建接口。
- **依赖注入与防静默失败**：业务代码**严禁使用 `FindObjectOfType`、`GameObject.Find` 或跨系统静态单例**；依赖一律通过 `[SerializeField]` 或构造函数/显式 `Bind` 方法注入，**禁止在 `Awake` 里自己 `new` 业务依赖**；必需同节点组件应加 `[RequireComponent]` 并在 `Awake` 缺失时 `Debug.LogError` 一次，严禁静默失败。
- **受击盒单向规则**：`IDamageable` 只允许挂在叶子受击盒节点上携带部位倍率并转发宿主；武器检测只允许 `TryGetComponent<IDamageable>`，严禁再调 `GetComponentInParent` 二次查找。
- **序列化安全与 `[FormerlySerializedAs]`**：
  - 实现 `INetworkSerializable` 的网络结构（如 `CharacterAppearanceData`、`PvpLoadoutData`、`LobbyPlayerData`）严禁改命名空间、类名与字段名；
  - 私有化已有序列化字段时，`[FormerlySerializedAs]` 只能加在字段上，标准形态为：
    `[SerializeField] [FormerlySerializedAs("旧字段名")] private float _fieldName;` 搭配 `public float FieldName => _fieldName;`。

---

## 4. 热路径性能约束

热路径包括每帧更新、高频碰撞与触发回调、网络 tick、渲染回调及其调用链。

- **禁止空每帧生命周期**：**禁止保留空的 `Update`、`FixedUpdate`、`LateUpdate` 方法**；不需要每帧逻辑时必须删掉整个方法。
- **每帧零 GC 与日志禁令**：热路径**严禁 `Debug.Log*`、`$""` 字符串插值、`string.Format`、`string.Concat`、触发装箱的 `ToString()`**，以及 LINQ、字符串 `+` 拼接、闭包、`new WaitForSeconds`、返回新数组的 API（如 `Physics.RaycastAll`、`GetComponentsInChildren` 数组版、`AnimatorController.animationClips`）。
- **短路前置与标准替代**：物理查询前必须先检查纯逻辑前置条件（如先判逻辑层可开火状态再做射线检测）；统一使用 `TryGetComponent`、`Physics.RaycastNonAlloc` / `OverlapSphereNonAlloc`、对象池、复用的 `StringBuilder`、`readonly struct` 传参。
- **缓存、清理与降频**：在 `Awake` 缓存组件，避免每帧反复 `GetComponent`。用 `Clear()` 复用集合。`OnDisable` 清理视图侧临时缓冲，保留重新启用所需的引用。无需逐帧执行的工作按需降频或分帧。

---

## 5. 日常交付与重构单元

- 只改授权范围内的代码，使用 Unity 惯用法，未经明确要求不引入第三方框架、DOTS 或 ECS。交付可编译运行的代码，不用伪代码或 TODO 占位。
- 删除类前全文检索反射和字符串分发引用。仅在明确要求时运行 `PvpRifleGirlPrefabBuilder`、`*SceneSetup` 等重建菜单，执行前后用 `git diff` 核查 YAML。
- 按改动范围说明验证结果、重要取舍、未验证项及原因。区分静态判断与实测，未用 Profiler 验证时不声称实测零 GC。仅在需要时列出编辑器操作。

仅在执行明确指定的 Uxx 重构计划时，才将 `.prefab` 与 `.unity` 纳入单元文件计数，在第 6 节登记经编译和 Play Mode 验收的 `Assets/Scripts/` 真实样板，并按已授权的计划逐单元提交、打 `unit-Uxx` 标签。日常开发不自动提交、打标签或登记样板。

---

## 6. 当前样板清单

| 路径 | 示范哪几条规则 |
| :--- | :--- |
| `Assets/Scripts/NetTest/NetTestManager.cs` | §1 浅嵌套与具名方法、§2 `OnEnable`/`OnDisable` 成对订阅与 `ReferenceEquals` 防假空、§4 `OnGUI` 零字符串拼接 |
| `Assets/Scripts/Player/PvpHeadHitbox.cs` | §1 精简小类与契约注释、§3 受击盒叶子节点单向暴露宿主 `Owner` 与防静默失败、§4 缓存碰撞体与骨骼引用零 GC |
| `Assets/Scripts/Player/PvpLocomotionLogic.cs` | §1 方法短小与只读属性封装、§3 纯 C# `Logic` 状态机配合 `readonly struct` 数据快照零 `MonoBehaviour` 耦合、§4 每帧零堆分配运动学解算 |
| `Assets/Scripts/UI/Mvc/WeaponArsenalView.cs` | §1 薄视图拆分与零三元嵌套、§2 按钮 `OnEnable`/`OnDisable` 成对绑定与资源销毁、§3 `View → Logic(WeaponStatCalculator) → Data` 单向依赖 |
| `Assets/Scripts/Lobby/LobbyManager.cs` | §1 千行上帝类拆解为薄门面与领域子服务、§2 NGO 回调与 `ReferenceEquals` 防假空退订、§3 `[FormerlySerializedAs]` 平滑私有化零丢失场景序列化 |

> **填充节奏（严禁预先虚构样板，仅在对应单元提交验收后填入真实路径）**：
> - 旧 PVE 敌人模块（原 `U03` `EnemyHealthBarUI` / `U13` `DamageHitbox`）已按确认方案在阶段 2 彻底清理移除；
> - `U30` 已完成 → `Assets/Scripts/Player/PvpLocomotionLogic.cs`（Logic 层标准样板已就位）；
> - `U35` / `U38` 已完成 → `Assets/Scripts/UI/Mvc/WeaponArsenalView.cs` 与 `Assets/Scripts/Lobby/LobbyManager.cs`（UI 视图层与大厅门面层样板已就位）；
> - `U39` ~ `U41` 已完成 → 旧版第一人称双臂视图模型（`FirstPersonViewmodel`）、单机控制器/武器/状态机链路（`PlayerController`、`PlayerModel`、`PlayerWeapon`、`PlayerNetworkSync`）及旧三人角色资产已全面退役清零。
