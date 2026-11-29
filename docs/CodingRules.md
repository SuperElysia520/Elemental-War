# Unity FPS 项目编码与重构执行规范（Coding Rules）

> 本文档为重构与日常开发的唯一落地准则，配套标准样板参见 `Docs/GoldenSamples/` 下的 `XxxData.cs`、`XxxLogic.cs`、`XxxView.cs`，问题基线参见 `Docs/RefactorAudit.md`。

---

## 0. 裁决优先级表（最高准则）

**全局优先级顺序：`正确性 > 可读性 > 解耦 > 性能 > 简洁`**

| 顺位 | 维度 | 核心定义 | 典型冲突裁决规则（冲突时按顺位高者胜出，并在交付中说明） |
| :---: | :--- | :--- | :--- |
| **1** | **正确性** | 编译零报错、序列化零丢失、网络权威一致、生命周期无泄漏 | 若精简代码或提取抽象会破坏 `INetworkSerializable` / Prefab YAML 序列化或引入竞态，无条件保正确性。 |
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
- **控制流**：分支超过 3 个必须使用 `early return` 卫语句，**禁止深层 `else` 缩进**；**禁止把 3 行以上逻辑塞进 `if` 条件**（复杂条件先提取具名布尔局部变量或私有判断方法）。
- **命名规范**：
  - 类 / 结构体 / 方法 / 属性 / 事件：`PascalCase`；
  - 私有字段：`_camelCase`；
  - 常量：`UPPER_SNAKE`；
  - 接口：`I` 前缀（如 `IDamageable`）；
  - **禁止单字母变量名**（唯一例外：循环索引 `i` / `j`、空间坐标 `x` / `y` / `z`）。
- **注释规范**：所有 `public` 方法必须包含 XML 注释说明**“做什么、谁在何时调用”**，禁止在注释中复述内部实现细节。

---

## 2. Lambda 与委托边界

- **热路径禁令**：严禁在 `Update`、`FixedUpdate`、`LateUpdate` 或任何每帧回调中创建 lambda、匿名方法或未缓存的方法组委托（避免每帧堆分配）。
- **成对订阅铁律**：事件订阅必须严格按生命周期成对——**`OnEnable` 订阅、`OnDisable` 退订**；**严禁使用匿名 lambda 订阅事件或 `UnityEvent.AddListener`** 导致无法退订。
- **允许范围**：lambda 仅允许出现在一次性初始化（且无需退订的纯内部构建）、Editor 工具、非热路径查询中；热路径回调一律使用具名方法配合缓存委托字段。

---

## 3. 三层解耦与序列化契约

- **三层单向依赖**：
  - **View（`MonoBehaviour`）**：只负责输入采样与视听/UI 表现，**严禁 View 直接引用另一个 View**；
  - **Logic（纯 C# 类）**：承载业务状态机、运动/弹道/规则计算，不继承 `MonoBehaviour`，支持独立单测；
  - **Data（`ScriptableObject` / `readonly struct`）**：只承载配置参数与只读传输快照，不引用 Logic 或 View。
- **跨模块通信与接口克制**：跨模块通信只能用接口、事件总线或 SO 事件通道；**只有在“确实存在第二个实现或需要测试替身”时才建接口**，严禁为每个类机械配对接口。
- **依赖注入**：业务代码**严禁使用 `FindObjectOfType`、`GameObject.Find` 或跨系统静态单例**；依赖一律通过 `[SerializeField]` 或构造函数/显式 `Bind` 方法注入，**禁止在 `Awake` 里自己 `new` 业务依赖**。
- **受击盒单向规则**：`IDamageable` 只允许挂在叶子受击盒节点上携带部位倍率并转发宿主；武器检测只允许 `TryGetComponent<IDamageable>`，严禁再调 `GetComponentInParent` 二次查找。
- **序列化安全与 `[FormerlySerializedAs]`**：
  - 实现 `INetworkSerializable` 的网络结构（如 `CharacterAppearanceData`、`PvpLoadoutData`、`LobbyPlayerData`）严禁改命名空间、类名与字段名；
  - 私有化已有序列化字段时，`[FormerlySerializedAs]` 只能加在字段上，标准形态为：
    `[SerializeField] [FormerlySerializedAs("旧字段名")] private float _fieldName;` 搭配 `public float FieldName => _fieldName;`。

---

## 4. 热路径性能约束

- **每帧零 GC**：每帧路径严禁 LINQ、字符串 `+`/`$` 拼接、值类型装箱、闭包捕获、`new WaitForSeconds`、以及返回新数组的 API（如 `Physics.RaycastAll`、`GetComponentsInChildren` 数组版、`AnimatorController.animationClips`）。
- **标准替代方案**：统一使用 `TryGetComponent`、`Physics.RaycastNonAlloc` / `OverlapSphereNonAlloc`、对象池、复用的 `StringBuilder`、`readonly struct` 传参。
- **缓存与清理**：组件引用在 `Awake` 缓存到私有字段，严禁每帧 `GetComponent`；集合统一复用并调用 `Clear()` 而非重新 `new`；`OnDisable` 中清空事件订阅与临时运行缓存。
- **降频调度**：“每帧检查但不必每帧执行”的逻辑（如 UI 次要状态核对、低频巡检）必须使用计时器降频或分帧调度。

---

## 5. 重构单元执行纪律

1. **只用 Unity 惯用法**：不引入第三方框架、DOTS 或 ECS；交付代码必须可直接编译运行，零伪代码、零 `TODO` 占位；不顺手重构单元范围外的无关代码。
2. **文件计数与重建禁令**：`.prefab` 与 `.unity` 修改计入单元文件数；除非单元明确要求，严禁运行 `PvpRifleGirlPrefabBuilder`、`*SceneSetup` 等程序化重建菜单，运行前后必须 `git diff` 核查 YAML。
3. **删前全文检索与版本标记**：删除任何类前必须用全文字符串搜索（`rg`）确认无反射/字符串分发引用；每完成一个单元独立提交并打 Git 标签 `unit-Uxx`。
4. **固定自查交付**：每次代码交付遵循“3–6 行分层说明 → 完整文件内容 → 逐条自查第 2/3/4 条违反点及例外理由”。
