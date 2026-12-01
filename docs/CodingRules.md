# Unity FPS 项目编码与重构执行规范（Coding Rules）

> 本文档为重构与日常开发的唯一落地准则，真实项目样板见文末“当前样板清单”，问题诊断基线参见 `docs/RefactorAudit.md`，运行与性能基线参见 `docs/BaselineMetrics.md`。

---

## 0. 裁决优先级表（最高准则）

**全局优先级顺序：`正确性 > 可读性 > 解耦 > 性能 > 简洁`**

| 顺位 | 维度 | 核心定义 | 典型冲突裁决规则（冲突时按顺位高者胜出，并在交付中说明） |
| :---: | :--- | :--- | :--- |
| **1** | **正确性** | 编译零报错、序列化零丢失、网络权威一致、生命周期无泄漏、不静默失败 | 若精简代码或提取抽象会破坏 `INetworkSerializable` / Prefab YAML 序列化或掩盖缺失组件错误，无条件保正确性。 |
| **2** | **可读性** | 行数达标、浅嵌套、具名语义清晰、注释说明调用契约 | **严禁以“代码更短”为由牺牲可读性**（禁止三元嵌套、禁止超长单行链式表达式、禁止单字母缩写）。 |
| **3** | **解耦** | 严格遵循 `View → Logic → Data` 单向依赖与显式注入 | 若缓存跨模块具体 View 引用比走接口/事件更省几行代码，按顺位保解耦，改用接口或事件通道。 |
| **4** | **性能** | 热路径（`Update`/`FixedUpdate`/`LateUpdate`）零 GC、缓存引用、池化复用 | 热路径为了零 GC 允许比 LINQ 多写显式 `for` 循环与预分配缓冲区（简洁让位于性能，但仍须满足可读性硬限）。 |
| **5** | **简洁** | 遵循 YAGNI，不写无第二实现的冗余包装与死代码 | 仅在不违反前四项的前提下追求简短；禁止预留未使用的抽象层。 |

---

## 1. 可读性硬约束

- **行数口径与上限**：统一按**物理总行数**硬卡控（同时参考非空行数）：
  - 单文件 ≤ **300 行**；
  - 单类 ≤ **200 行**；
  - 单方法 ≤ **30 行**；
  - 方法内最大嵌套深度 ≤ **3 层**。
- **严禁 `partial class` 假拆分**：**禁止用 `partial class` 拆分大类**；单文件行数达标但类本身未真正按职责拆分为独立类型，视为违规。
- **控制流**：分支超过 3 个必须使用 `early return` 卫语句，**禁止深层 `else` 缩进**；**禁止把 3 行以上逻辑塞进 `if` 条件**（复杂条件先提取具名布尔变量或私有判断方法）。
- **命名与字段封装规范**：
  - 类 / 结构体 / 方法 / 属性 / 事件：`PascalCase`；
  - 私有字段：`_camelCase`；常量：`UPPER_SNAKE`；接口：`I` 前缀（如 `IDamageable`）；
  - **禁止单字母变量名**（唯一例外：循环索引 `i` / `j`、空间坐标 `x` / `y` / `z`）；
  - **禁止新增 `public` 字段**：需要对外暴露状态或配置一律使用只读属性（`public T Prop => _prop;`）；
  - **严禁占位命名示例代码**：**禁止提交 `Foo` / `Bar` / `Xxx` / `MyClass` / `Sample1` 这类占位命名的示例代码**；样板必须是项目中真实存在、可编译、可引用的业务类型。
- **注释规范**：所有 `public` 方法必须包含 XML 注释说明**“做什么、谁在何时调用”**，禁止在注释中复述内部实现细节。

---

## 2. Lambda 与委托边界

- **热路径禁令**：严禁在 `Update`、`FixedUpdate`、`LateUpdate` 或任何每帧回调中创建 lambda、匿名方法或未缓存的方法组委托（避免每帧堆分配）。
- **成对订阅铁律**：事件订阅必须严格按生命周期成对——**`OnEnable` 订阅、`OnDisable` 退订**；**严禁使用匿名 lambda 订阅事件或 `UnityEvent.AddListener`** 导致无法退订。
- **允许范围**：lambda 仅允许出现在一次性初始化（且无需退订的纯内部构建）、Editor 工具、非热路径查询中；热路径回调一律使用具名方法配合缓存委托字段。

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

- **禁止空每帧生命周期**：**禁止保留空的 `Update`、`FixedUpdate`、`LateUpdate` 方法**；不需要每帧逻辑时必须删掉整个方法。
- **每帧零 GC 与日志禁令**：热路径**严禁 `Debug.Log*`、`$""` 字符串插值、`string.Format`、`string.Concat`、触发装箱的 `ToString()`**，以及 LINQ、字符串 `+` 拼接、闭包、`new WaitForSeconds`、返回新数组的 API（如 `Physics.RaycastAll`、`GetComponentsInChildren` 数组版、`AnimatorController.animationClips`）。
- **短路前置与标准替代**：物理查询前必须先检查纯逻辑前置条件（如先判逻辑层可开火状态再做射线检测）；统一使用 `TryGetComponent`、`Physics.RaycastNonAlloc` / `OverlapSphereNonAlloc`、对象池、复用的 `StringBuilder`、`readonly struct` 传参。
- **缓存、清理与降频**：组件引用在 `Awake` 缓存到私有字段，严禁每帧 `GetComponent`；集合统一复用 `Clear()` 而非 `new`；`OnDisable` 中清空自身事件订阅与视图侧临时缓冲；“每帧检查但不必每帧执行”的逻辑必须用计时器降频或分帧调度。

---

## 5. 重构单元执行纪律

1. **只用 Unity 惯用法**：不引入第三方框架、DOTS 或 ECS；交付代码必须可直接编译运行，零伪代码、零 `TODO` 占位；不顺手重构单元范围外的无关代码。
2. **真实样板演进门禁**：严禁在 `docs/` 下维护脱离编译链的虚构样板文件；所有样板必须取自 `Assets/Scripts/` 下已通过编译与 Play Mode 验收的真实项目代码，并在对应单元完成后登记至第 6 节。
3. **文件计数与重建禁令**：`.prefab` 与 `.unity` 修改计入单元文件数；除非单元明确要求，严禁运行 `PvpRifleGirlPrefabBuilder`、`*SceneSetup` 等程序化重建菜单，运行前后必须 `git diff` 核查 YAML。
4. **删前全文检索与版本标记**：删除任何类前必须用全文字符串搜索（`rg`）确认无反射/字符串分发引用；每完成一个单元独立提交并打 Git 标签 `unit-Uxx`。
5. **固定自查交付**：每次代码交付遵循“3–6 行分层说明 → 完整文件内容 → 逐条自查第 2/3/4 条违反点及例外理由”。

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
