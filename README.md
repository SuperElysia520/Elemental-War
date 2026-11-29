# FPS — Unity 多人在线第一人称射击游戏（PVP-Only）

基于 **Unity 2022.3.62f3c1（URP）**、**Netcode for GameObjects 1.15.1** 与 **.NET 10 自建账号/匹配后端** 开发的多人在线 PVP 第一人称射击项目。

> 说明：项目已完成瘦身，历史 **Unity Gaming Services（UGS）后端** 与 **局域网合作 PVE 玩法** 均已正式下线，当前仅维护 **自建后端（SelfHosted）+ Windows Dedicated Server PVP** 架构。

## 核心玩法与联机架构

- **纯 PVP 对战模式**：
  - 采用 Windows 无头专用服务器（Dedicated Server），**一进程一房间**，默认端口池为游戏端口 **UDP 7777–7786**、状态查询端口 **UDP 48777–48786**（偏移量 `+41000`），单房间最多支持 **10 人（5v5 团队对抗）**。
  - 支持大厅 **五人小队组队匹配** 与 **自定义 PVP 房间**（红蓝选边、房主开局、结算后自动返回大厅）。
- **全身一体化角色与配装**：
  - 本地第一人称与远端第三人称共用 RifleGirl 全身骨骼，支持大厅衣柜多槽位换装染色、主副武器（突击步枪 / 狙击枪 / 手枪）配装与战术 HUD。
- **自建账号与大厅服务（`Server/AccountService`）**：
  - 基于 .NET 10 ASP.NET Core Minimal API，提供公网固定证书指纹 HTTPS（默认 `8443`）与同机回环 HTTP（`127.0.0.1:5080`）。
  - 负责账号注册登录、9 位数字 UID、角色外观与武器配装云存档、个人主页与生涯战绩统计、好友/私聊/队聊社交、队伍匹配及一次性专服入场票据签发与核验。
- **正式场景流转**：
  - 客户端：`Login` → `GameLobby`（统一大厅主页 `UnifiedHome`）→ `GamePVP` → `GameLobby`
  - 专用服：`GameLobby`（无头待命）→ `GamePVP` → 结算回收回 `GameLobby`

## 项目结构

```text
FPS/
├── Assets/
│   ├── Scripts/
│   │   ├── Account/          # 自建后端 HTTP 客户端、证书指纹校验、数字 UID、社交与档案模型
│   │   ├── Base/             # 单例基类与通用状态机基类
│   │   ├── Combat/           # 受击部位与伤害基础组件
│   │   ├── Customization/    # 角色衣柜换装、染色、预览相机与网络外观同步
│   │   ├── Lobby/            # NGO 房间状态、专服发现（+41000）、组队匹配客户端与专服引导
│   │   ├── Manager/          # 游戏与 UI 管理器
│   │   ├── Player/           # 玩家移动/姿态控制、全身 PVP 控制器、第一人称手臂与配装战斗
│   │   ├── PvpWeapons/       # PVP 武器数值、弹道、后坐力与音效表现
│   │   ├── UI/               # 登录、统一大厅 MVC（Home/Wardrobe/Arsenal/Profile/Social/CustomRoom）与战术 HUD
│   │   ├── Enemy/            # 历史遗留单机敌人状态机脚本（未接入正式 PVP 流程）
│   │   ├── NetTest/          # 网络联调辅助脚本
│   │   ├── Testing/          # 本地冒烟探测脚本
│   │   └── Utils/            # 通用工具类
│   ├── Editor/               # 专服/客户端构建器、场景与大厅离线校验工具
│   ├── Scenes/               # 正式场景（Login、GameLobby、GamePVP 等）
│   ├── Prefabs/              # 基础角色与通用预制体
│   ├── PvpWeapons/           # PVP 武器模型与资源
│   ├── Resources/            # 运行时动态加载资源（PVP 网络玩家预制体、自定义角色、账号配置等）
│   ├── Resource/             # UI 预制体、字体、音效、贴图与大厅表现资产
│   ├── CombatGirlsCharacterPack/ # 角色模型、动作与 Unity Toon Shader (URP)
│   ├── MMD4Mecanim/          # 模型动画辅助管线
│   ├── ParrelSync/           # 多编辑器克隆联调插件扩展
│   ├── Plugins/              # 第三方插件目录（见下表）
│   └── Settings/             # URP 渲染管线与项目配置资产
├── Server/
│   └── AccountService/       # .NET 10 自建账号、社交、组队匹配与生涯结算服务端及部署脚本
├── Packages/                 # UPM 包清单与锁定文件
└── docs/                     # 架构说明、雨云部署与开发记录文档
```

## 主要依赖包与插件

| 组件 / 插件 | 用途 |
| :--- | :--- |
| **Universal Render Pipeline (URP 14.0.12)** | 渲染管线与卡通材质支持 |
| **Netcode for GameObjects (1.15.1) + Unity Transport** | PVP 权威专服网络同步与 UDP 传输 |
| **Input System + Cinemachine + TextMesh Pro** | 输入控制、相机控制与高清晰度 UI 文本渲染 |
| **Newtonsoft Json (`com.unity.nuget.newtonsoft-json`)** | 账号与社交协议 JSON 序列化 |
| **CombatGirlsCharacterPack & Unity Toon Shader** | 核心角色时装资产与卡通着色器 |
| **Low Poly FPS Pack & EffectCore** | 枪械部件、弹壳/枪口火焰与受击粒子特效 |
| **MagicaCloth2** | 角色局部物理布料组件库 |
| **ParrelSync** | 本机多开客户端联机调试 |

## 开发与构建环境

- **Unity 版本**：`2022.3.62f3c1`（需安装 Windows Dedicated Server Build Support）
- **服务端运行时**：`.NET SDK 10.0`（`Server/AccountService/AccountService.csproj`）
- **目标平台**：Windows x64（客户端与无头 PVP 专服）
