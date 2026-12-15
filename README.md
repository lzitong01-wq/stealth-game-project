# 潜行 Demo · Unity 版（敌人系统 + 玩家动作系统）

👉 **点击进入第二页**：[道具系统架构设计（事件树 / 资源加载 / 对象池）](Docs/道具系统架构设计.md)

> **本项目是合并版**：以 `office-enemy-test`（敌人系统，作者 30457）为基底，
> 合入玩家动作系统（六态状态机 + 白模骨架驱动），并把程序化方块换成 `潜行游戏白膜` 的 FBX。
> **敌人侧核心代码保留**：AI、视野、噪声、情报、攻击规则沿用；关卡几何、家具摆位、NavMesh 与玩家动作/验收在本合并版扩展。
> 原版 README 内容完整保留在下方，合并部分见本节与附录。

## 合并说明

| 模块 | 来源 | 改动 |
|---|---|---|
| 关卡 / 敌人 AI / 视野 / 噪声 / 情报 / 攻击 | 30457 `office-enemy-test` | 保留 AI/视野/噪声/情报/攻击规则；补齐关卡几何、家具摆位、NavMesh 重烘与玩家动作验收 |
| 移动 / 碰撞 / 蹲伏切换 / 翻越 / 死亡 | `PrototypePlayerController` | 保留原有移动碰撞规则；新增 `sprintSpeed`、`movementLocked`、翻越前滚参数、`VaultRoll01` 与 `Heal` |
| 玩家姿态 | 本仓库 `PlayerMotion/`（六态状态机） | 保留 `PlayerMotionBridge` 接 12 关节低模；Voxel 角色改由 `PlayerAnimatorBridge` 驱动 Animator |
| 道具 / 技能系统 | 本仓库 `Items/`（对齐《策划案（梳理版）》） | 3 槽位道具栏、6 状态流转、对象池实体、受击红框、规则弹窗、QTE 脱身与电水陷阱联动 |
| 场景白模 | `潜行游戏白膜` 的 6 个 FBX + material 分支的 s2/s3 家具 + 背景房间 | 新增 `OfficeDressing`，33 个实例（31 家具 + 1 背景房间 + 1 补墙） |

**白模原则：只换皮不换骨。** 办公桌的原 Cube 只关渲染、保留 BoxCollider；
其余实心道具（椅子/灯/绿植/饮水机/CRT）补了 BoxCollider 并放障碍层，
既能挡玩家、也真正挡敌人视线——看到什么就挡什么。

## 完整操作

| 操作 | 作用 |
|---|---|
| W A S D | 移动（相机相对，5.0 m/s），持续移动会发脚步声 |
| 左 Ctrl | **切换**下蹲（2.5 m/s），蹲稳后移动不发声 |
| 按住左 Shift | 疾跑 6.5 m/s，发疾跑声 |
| **Space** | **翻滚**：贴高墙/高隔断时侧翻跨过去；空地时按输入方向前滚（2.8m / 0.7s）；蹲着滚完仍是蹲姿 |
| E | 交互；蹲着面向「可翻越」矮柜台时前滚翻过去（越过柜台后再滚约 1m）。站到柜台旁会提示「Ctrl 蹲下后可翻越」 |
| Q | 扔杂物：站/蹲投掷动画各一段，落地只响一次 `ThrowLanding`，听觉敌人去落点搜而不是继续追人 |
| **1 / 2 / 3** | **切换道具槽位**（右下角 3 槽位极简道具栏高亮） |
| **鼠标左键 / G** | **使用当前选中道具**（投掷 / 布置陷阱 / 强光 / 暗杀 / 精神舒缓贴 / 视野侦测） |
| **F** | 被敌人确认发现且持有强光时，在慢动作 **QTE** 窗口内按下脱身并令敌人失能 |
| R | 重开关卡 |
| F1 | 收起/展开左上角调试面板 |

**掩体分两级**：≥1.2m 的高掩体（隔断、饮水机、绿植）用站姿贴墙、单手扶墙；
矮掩体（办公桌 0.9m、椅子 0.84m）不触发站姿——**蹲下去才是真的躲住**。

## 道具系统

> 详细事件树、资源配置与对象池设计见 [Docs/道具系统架构设计.md](Docs/道具系统架构设计.md)

| 道具 ID | 名称 | 类型 | 效果与团队系统对接 |
|---|---|---|---|
| `bait` | 金属文具盒（诱饵） | 投掷类 | 抛物线飞行并检测墙体/敌人碰撞，落地触发 `StealthNoise.Emit(ThrowLanding)` |
| `flash` | 应急强光手电 | 即时类 | 前方 6.5m 锥形遮挡检测 → `EnemyAgent.ApplyDisable(2.5s, true)`；支持 QTE 脱身 |
| `talisman` | 工牌符咒 | 即时类 | 贴近敌人背后调用 `EnemyAgent.TryBackstab`（类型 2 可暗杀，类型 1 免疫） |
| `san_patch` | 精神舒缓贴 | 消耗类 | 调用 `PrototypePlayerController.Heal`，消退屏幕边缘受击红框 |
| `shock_trap` | 漏电插线板 | 布置类 | 落地为「已布置未使用」，敌人踏入触发麻痹；位于 `ElectricWaterZone` 内触发电水短路击杀 |
| `vision_scanner` | 工位巡检卡 | 即时类 | 6 秒内透视场上敌人位置、距离与警戒状态 |

## 技术要点

- 原有低模动作系统仍是 23 关节世界坐标 FK，`PlayerMotionBridge` 把状态映射到 12 关节层级 Transform；接入 Voxel 角色后，玩家视觉改用 `PlayerAnimatorBridge` 驱动 Animator，位移/碰撞仍复用 `PrototypePlayerController`。
- 步频按速度算（`步频 = 速度 / 每周期距离`），保证每步 0.89m（走）/ 1.39m（跑），不会滑冰。
- 13 段动画全部接入：移动/蹲伏/起身、Throw/CrouchThrow（Q 投掷）、Hit/CrouchHit（受击）、HitDeath/WalkDeath/CrouchHitDeath/CrouchDeath（按站/蹲 × 静止/移动分派）。
- 翻滚/翻越没有专门动画，用「蹲姿 + 整周旋转」程序化补。这个 Voxel 模型的 `Renderer.bounds` 是 bind pose 保守包围盒，蹲姿时仍会报站姿高度，不能用来贴地：普通蹲伏/蹲走按 `CrouchAmount` 下移 `visualRoot` 0.15m；只有翻滚/翻越短动作期间用 `BakeMesh` 采样真实蒙皮顶点，计算旋转后的最低点。起滚基线包含蹲姿贴地补偿，根节点高度过渡 0.04s；翻滚开始清掉 Action/Hit 覆盖层。翻越的起跳弧线在前 18% 就抬到台面以上，末尾才降落，避免团身从柜台里穿过去。
- 项目共 35 个 FBX：28 个进入场景依赖；7 个原蹲姿/起身片段 FBX 不直接挂进 Animator，而是由 `VoxelAnimatorBuilder` 读取并生成 `CorrectedStances/*.anim`，用于校正前后轴与贴地姿态，不是闲置资源。
- 白模 FBX 混了两种单位标注：早期 `asset_chair/desk/lamp/plant/cooler` 顶点是米，导入用 `globalScale = 100`；s2/s3 家具与 `asset_crt` 顶点本来是厘米，用 `globalScale = 1`。`OfficeModelImporter` 按文件名分流，避免一刀切把垃圾桶做成 24 米高。
- 翻滚位移由动作层算（2.8m/0.7s），通过 CharacterController 施加，撞墙会被挡住。

## 验收

```
两套验收都要 PASS：

1. 菜单 Tools/Stealth Prototype/Play Office Checks
   → 29 步 59 条断言，结果写 office-check-result.txt
   → 当前：RESULT PASS（0 FAIL）

2. 在 Play Mode 运行菜单 Tools/Stealth Prototype/Validate Voxel Pose Grounding
   → 28 条真实蒙皮顶点/动画/资源断言，结果写 voxel-pose-check-result.txt
   → 覆盖站立/蹲伏/蹲走四方向贴地、站/蹲翻滚、翻越穿插、Q 投掷与 13 段动画状态
   → 当前：RESULT PASS（28 PASS / 0 FAIL）

无人值守复跑（Unity 关闭时，batchmode 跑完自动退出，退出码 0=PASS/1=FAIL）：
  Unity.exe -batchmode -nographics -projectPath <项目根> -executeMethod StealthPrototype.EditorTools.OfficePlaymodeValidator.PlayChecksBatch -logFile <日志路径>
  Unity.exe -batchmode -nographics -projectPath <项目根> -executeMethod StealthDemo.EditorTools.VoxelPoseGroundingValidator.RunBatch -logFile <日志路径>
```

---

## 附：原版 README（敌人系统）

## 一、项目定位和怎么打开

敌人系统 Demo。本模块负责敌人AI、敌人库，以及玩家和敌人之间的声音、视野、命中通知。场景： `Assets/Scenes/EnemyTest_Office.unity`。

**当前工程使用 Unity 2022.3.62f3c1**（原敌人系统 README 写的是 2022.3.17f1c1）。渲染使用内置管线、前向渲染（`ProjectSettings` 里 `m_RenderingPath` 为 Forward，包列表中没有 URP/HDRP）。输入使用旧版 Input Manager（`activeInputHandler: 0`），代码里是 `Input.GetKey`，没有启用新 Input System。色彩空间是 Gamma。

打开步骤：
场景生成菜单是 `Tools/Stealth Prototype/Build Office Scene`（`OfficeSceneBuilder`）。它会按敌人库重做整张行政处场景，手动改过的摆放会被覆盖。验收菜单是 `Tools/Stealth Prototype/Play Office Checks`（`OfficePlaymodeValidator`）。结果写在项目根目录 `office-check-result.txt`。

当前真正用来玩和测试的操作如下。调试面板上的「伤害某只敌人」和 F1 只用于查看状态，不是正式动作。

| 操作 | 可以测试什么 |
|---|---|
| W A S D | 站立移动。持续移动会周期性发出脚步声，类型 1 能听见 |
| 左 Ctrl | 切换下蹲。开始下蹲的那一下会发声；蹲稳后继续移动不发声 |
| 按住左 Shift 并站立移动 | 疾跑到 6.5 m/s（合并动作系统后新增真实加速），同时发出疾跑声，类型 1 按疾跑处理 |
| Space | 翻滚。贴高掩体侧翻跨过去；空地按输入方向前滚 2.8m；蹲着滚完仍是蹲姿 |
| E | 附近有交互时执行交互。蹲着贴住标了「可翻越」的矮柜台、面向它且落点合法时，提示变成「E 翻越」，这一下只翻越 |
| R | 重开本关：满血、站起来、恢复操作，敌人离开追击和攻击 |

翻越只认带 `VaultCover` 的物体。当前场景里是 `LowCounter`。高墙、门锁着的门不会提示翻越。按住 E 或连按也不会在一次翻越里再翻第二次。翻越现在是用蹲姿前滚翻过柜台，越过台面后再向前滚约 1m，落地保持蹲姿。

## 二、两类敌人的行为与参数

两类敌人共用 `EnemyAgent`，差别在 `EnemyProfile`。下面的数来自 `Assets/Settings/Enemies/EnemyType1.asset` 和 `EnemyType2.asset`。

| 项目 | 类型 1 听觉哨卫 | 类型 2 巡逻员 |
|---|---|---|
| typeId | 1 | 2 |
| 感知 | 听觉，半径 3.2 米。墙不挡声音 | 视野 8 米，张角 90° |
| 巡逻速度 | 2 | 2.1 |
| 追击 / 赶往声源的速度 | 3.8 | 3.6 |
| 发现 | 听到会追踪玩家的声音后立刻确认 | 进入视锥后先警觉，连续看见 3 秒才发现 |
| 丢失后 | 不再听到新线索时计时，满 10 秒回巡逻 | 丢失视线 6 秒改为搜索最后位置；满 10 秒回巡逻 |
| 近战距离 | 1.7 米 | 1.8 米 |
| 攻击前摇 / 后摇 | 0.6 秒 / 1.15 秒 | 0.6 秒 / 1.25 秒 |
| 伤害 / 血量 | 1 / 3 | 1 / 3 |
| 共享情报 | 不发送、不接收 | 发送、接收，半径 8 米，加入追击的距离 4.5 米 |

类型 1 的视野、确认延迟等字段在资源里仍有默认数字，但它的逻辑不看这些，只听声音。

### 类型 1 什么时候发声

声音由临时玩家发出，哨卫在 `OnNoise` 里接收。

| 动作 | 会不会发声 | 哨卫怎么处理 |
|---|---|---|
| 站立走路 | 会，周期性脚步 | 听见后确认，追向这一声的位置；走进攻击距离且中间没有挡住就攻击 |
| 站立时按住左 Shift 移动 | 会，记成疾跑 | 与脚步相同，立刻确认并追击 |
| 开始下蹲 | 会，只响一次 | 听见后去这一声的位置搜索，不因为人还在旁边就开打 |
| 蹲稳后慢走或停在原地 | 不会 | 没有新线索。已经在追的哨卫改为搜索最后一声，不再跟着人的实时位置 |
| 翻越，声音在真正跨过去时发出 | 会，一次 | 听见后可以重新追击。人还在翻越前摇、声音还没发出时，仍算蹲着静音 |

已经被听见之后再蹲稳：`Type1IgnoresLiveTarget` 为真。哨卫取消还没打中的前摇，去最后一声的位置搜索（`EnterSearch`）。人即使还蹲在原地，或者哨卫走到了 1.7 米内，也不能只凭距离再挥刀。已经打中的血保留。再站立走路、疾跑或翻越并被听见，才会重新追。连续 10 秒没有新线索，`LostTimer` 到 `loseClueDuration` 后回巡逻。

这条只作用于 `typeId == 1`。类型 2 不因为玩家下蹲就停止追击，它看的是视线。

状态流程：

巡逻 → 听到脚步、疾跑或翻越 → 确认并追向该声源 → 距离和射线都通过则攻击 → 玩家蹲稳或声音来自「开始下蹲」 → 改为搜索最后声源，取消未命中攻击 → 10 秒没有新线索 → 回巡逻。

### 类型 2 怎么看见人

眼点在敌人身上约 1.32 米高、略向前。射线从眼点打到玩家的 `VisionPoint`：站立约脚底往上 1.5 米，下蹲约 0.7 米。障碍层挡住则看不见。矮柜台可以挡住蹲下的检测点，挡不住站立的检测点。

- 整段 8 米、90° 视锥都一样：先进入警觉，不立刻发现。连续看见满 3 秒才确认，并通知范围内能共享情报的敌人。贴脸也不会跳过这 3 秒。
- 视线中断：警觉计时清零。追击中丢失满 6 秒，改为走向最后看见的位置并搜索；满 10 秒回巡逻。因为共享情报而直接参战的敌人例外，它会继续追玩家，直到 10 秒没有新线索。
- 搜索或追击过程中重新看见，重新从警觉计满 3 秒；已经发现过的则继续追击或攻击。

状态流程：

巡逻看见目标 → 先警觉 → 连续看见满 3 秒后确认并发出共享情报 → 追击，进入攻击距离且射线通过则攻击 → 丢失视线 6 秒后搜索最后位置 → 10 秒没有新线索回巡逻。

## 三、共享情报、攻击和受击

类型 2 在第一次确认发现时广播一次（`ConfirmDiscovery` → `BroadcastIntel`）。已经广播过就不再发。类型 1 的 `canSendIntel` 和 `canReceiveIntel` 都是关的，不参加。

范围用广播者当时的位置，水平距离不超过它自己的 `intelRadius`（8 米）。消息里存的是广播瞬间玩家的 `WorldPosition`（脚底）；没有目标时用广播者自己的最后线索。`T2-Side` 距 `T2-Main` 约 6 米，能收到。`T2-Far` 约 10.6 米，收不到，继续巡逻。

接收者 `ReceiveIntel`：

- 自己到发现位置的水平距离不超过 4.5 米：不要求当时看得见玩家，直接一起追击或攻击。
- 更远但仍在 8 米情报范围内：立刻进入警觉，并在线索附近的可到达点之间漫步搜索。调试面板上这条状态显示为「警觉」。

到达每个点后停留 `searchHold`（当前 2 秒），停留时原地转向。时间到了就走向下一个点，点走完再从第一个继续，直到 10 秒没有新线索回巡逻。漫步时如果自己看见玩家，先转入站立警觉，再连续看见满 3 秒才发现。类型 1 不接收情报，它的搜索仍是最后一声那个点。丢失视线后的搜索也仍是最后看见的位置，不走这组点。

攻击分三段，都在 `EnemyAgent.UpdateAttack`：

1. 前摇：停住，面向目标，计时 0.6 秒。
2. 前摇结束时再查一次 `MayStrike`。通过才 `LandHit`。距离超出攻击范围，或眼点到玩家检测点的线段被障碍挡住，这一下不算命中。
3. 后摇：类型 1 为 1.15 秒，类型 2 为 1.25 秒。后摇结束若仍满足条件，才会再进入下一次前摇。

`LandHit` 调用玩家的 `ReceiveHit`。临时玩家 `maxHealth` 为 3，每下扣 `hit.amount`（敌人配置是 1）。血到 0 立即死亡：不能移动、不能交互，`IsTargetable` 变为 false，并通知场上 `EnemyAgent.NotifyTargetLost`，追击和攻击中的敌人回到巡逻。倒地约 1.2 秒后血条隐藏。按 R 后满血 3、站立、血条和控制都恢复。

验收记录里，前摇期间离开攻击距离血仍是 3；连续三次命中血量为 2、1、0。

## 四、敌人库和场景布置

四个名字各管一件事：

- `EnemyProfile`：这一类敌人的数值。例如类型 1 的听觉半径、类型 2 的视野和情报半径。
- `EnemyLibrary`：按 `typeId` 查到对应的配置和预制体。`Find(1)` 得到类型 1 那一条，`PrefabFor(1)` 得到它的预制体。
- `EnemyAgent`：场景里这一只敌人的运行时状态，包括当前血量、线索、巡逻点和攻击阶段。
- `EnemyRegistry`：只登记已经启用的 `EnemyAgent`。`Find("T1-Vent")` 和 `Damage("T1-Vent", 1, source)` 按实例编号找那一只并扣血，不负责按类型生成。

资源路径：

- 库：`Assets/Settings/Enemies/EnemyLibrary.asset`
- 配置：`Assets/Settings/Enemies/EnemyType1.asset`、`EnemyType2.asset`
- 预制体：`Assets/Prefabs/Enemies/EnemyType1.prefab`、`EnemyType2.prefab`

`OfficeSceneBuilder` 先保存这两份预制体，再写入库的两条记录，然后用 `PrefabFor(1)` 放 `T1-Vent`，用 `PrefabFor(2)` 放三名巡逻员。放进场景后再把 `instanceId` 写成 `T1-Vent` 这类名字。敌人 `OnEnable` 时把自己登记进 `EnemyRegistry`。

在库里加一种敌人，和在场景里多放一只，不是同一件事。

- 登记种类：选中 `EnemyLibrary`，在 `Entries` 里增加一条，填 `typeId`、`EnemyProfile` 和预制体。列表右侧的加号只是多一条数据，不会在场景里生成敌人。
- 多放一只：把 `EnemyType1` 或 `EnemyType2` 预制体拖进场景，设置一个不重复的 `instanceId`、目标玩家和巡逻点。它启用后会自动出现在 `EnemyRegistry` 里。

当前 `EnemyTest_Office` 里的四只：

| 实例 | 类型 | 位置 | 巡逻点 | 演示时看哪里 |
|---|---|---|---|---|
| T1-Vent | 1 听觉哨卫 | (8.6, 0.02, 12) | 3 | 通风口出口附近 |
| T2-Main | 2 巡逻员 | (12, 0.02, -2.2) | 4 | 矮柜台南侧，用来看视野和攻击 |
| T2-Side | 2 巡逻员 | (17.2, 0.02, 0.8) | 4 | 距 Main 约 6 米，能收到情报 |
| T2-Far | 2 巡逻员 | (21.2, 0.02, -7.4) | 2 | 距 Main 约 10.6 米，收不到情报 |

## 五、代码和资源结构

```
Assets/
  Scenes/EnemyTest_Office.unity          敌人系统 Demo 场景
  Settings/Enemies/                      EnemyLibrary、EnemyType1、EnemyType2
  Prefabs/Enemies/                       EnemyType1、EnemyType2
  Prefabs/LowPoly/                       临时玩家和敌人的白模，给测试看动作
  NavMesh/OfficeNavMesh.asset            行政处可行走区域
  Scripts/Stealth/
    EnemyAgent.cs                        敌人状态机：巡逻、听觉、视野、追击、攻击、情报，并登记场上实例
    EnemyProfile.cs                      一类敌人共用的数值
    EnemyLibrary.cs                      按 typeId 取配置和预制体
    StealthVision.cs                     视锥的距离、角度和遮挡射线
    StealthSignals.cs                    声音、命中、确认和情报事件
    IStealthTarget.cs                    玩家要提供的位置、检测点和受击入口
    PrototypePlayerController.cs         临时玩家：移动、下蹲、翻越和受击
    PrototypeSenseAdapter.cs             把站立脚步和疾跑译成声音事件
    PlayerHealthBar.cs                   临时玩家头顶血条
    LowPolyPoseDriver.cs                 驱动白模关节，表现走、蹲和攻击
    VaultCover.cs                        标记可以翻越的矮掩体
    OfficeSession.cs                     处理 E 交互、R 重开和关卡目标
    OfficeLevel.cs                       行政处演示用的固定坐标
    OfficeProp.cs                        公告、记录、钥匙、水闸等可交互物
    OfficeDoor.cs                        上锁的门，拿到钥匙后打开
    ElectricWaterZone.cs                 通电积水，碰到后结算伤害
    OfficeFlicker.cs                     玩家走进走廊时让灯闪一下
    OfficeDebugHud.cs                    左上角调试面板，显示敌人和血量
    PatrolWaypoint.cs                    巡逻点，以及在该点停留多久
    NavMeshDataHolder.cs                 开局载入行政处导航网格
    StealthFollowCamera.cs               斜俯视镜头，跟着玩家移动
    StealthNameplate.cs                  头顶中文名牌，始终朝向摄像机
    StealthLayers.cs                     障碍、玩家、敌人使用的层号
  Scripts/Items/
    ItemTypes.cs                         6 种道具状态枚举、效果枚举与槽位运行时数据
    ItemDefinition.cs                    单个道具 ScriptableObject 配置（与 EnemyProfile 同构）
    ItemCatalog.cs                       道具库与 6 种策划案标准道具运行时兜底配置
    ItemSignals.cs                       零 GC 值类型道具事件总线（与 StealthSignals 同构）
    ItemEntityPool.cs                    投掷物、布置陷阱与波纹特效对象池
    ItemEntity.cs                        抛物线防穿模碰撞、陷阱判定体积与电水联动
    ItemPickupProp.cs                    实现 IOfficeInteractable 的场景可拾取道具
    ItemSystemController.cs              3 槽位核心管理器、输入、慢动作 QTE 与视野侦测
    ItemBarHud.cs                        右下角 3 槽道具栏、受击红框、规则弹窗与 QTE 条
  Editor/
    OfficeSceneBuilder.cs                按敌人库生成 EnemyTest_Office
    OfficePlaymodeValidator.cs           Play 验收，结果写入 office-check-result.txt
```

一条实际调用链：玩家站立走路 → `PrototypeSenseAdapter.LateUpdate` 发现水平速度 → `EmitLocomotionNoise` → `StealthNoise.Emit`（`StealthNoiseKind.Footstep`）→ `EnemyAgent.OnNoise`。类型 1 距离不超过 3.2 米时 `SetClue`，第一次会 `ConfirmDiscovery`，然后 `EnterChase`，`MoveTo` 最后声源点。人进入 1.7 米且 `MayStrike` 的射线没被挡住，就 `EnterAttack`；前摇结束再次通过检查后 `LandHit` → `PrototypePlayerController.ReceiveHit`。

玩家若在这次追击里蹲稳，下一次 `OnNoise`（开始下蹲）或 `UpdateChase` / `UpdateAttack` 看到 `Type1IgnoresLiveTarget`，改为 `EnterSearch`，不再 `LandHit`。

## 六、和正式玩家怎么对接

敌人需要从玩家侧读到：

| 需要的信息 | 接口或字段 | 临时玩家现在怎么给 |
|---|---|---|
| 脚底位置 | `IStealthTarget.WorldPosition` | 角色脚底，追击和情报都用它 |
| 当前姿态的视觉检测点 | `VisionPoint` | 站立高出脚底 1.5 米，下蹲 0.7 米 |
| 现在能不能被当作目标 | `IsTargetable` | 死亡后为 false |
| 动作声音 | `StealthNoise.Emit(位置, 种类, tracksPlayer, 来源)` | 适配器负责站立脚步和疾跑；下蹲和翻越在玩家控制器里发 |

敌人向外发的通知：

- 命中：`ReceiveHit(StealthHitInfo)`。里面有 `amount`、`instanceId`、来源和位置。临时玩家据此扣血。
- 确认发现：`StealthSignals.PlayerConfirmed`。
- 情报：`StealthSignals.RaiseIntel`。
- 按编号扣敌人的血：`EnemyRegistry.Damage(instanceId, amount, source)`，内部找到那一只再 `TakeDamage`。调试面板的「伤害听觉敌人 T1-Vent」就是这个入口。

换成队友的正式玩家时：

1. 正式角色实现 `IStealthTarget`，或保留一个很薄的适配组件去转调。
2. 每只敌人的 `targetComponent` 改指向正式角色。不指定时，`EnemyAgent` 会用 `StealthTargetRegistry.Current`。
3. 用正式动作事件替换 `PrototypeSenseAdapter`。站立移动、开始下蹲、疾跑、翻越分别调用 `StealthNoise.Emit`。蹲稳后的移动不要发声。
4. 正式角色自己处理 `ReceiveHit`：扣血、不可操作、死亡后不再作为目标。需要敌人停手时，让对应 `EnemyAgent.NotifyTargetLost` 被调用；临时玩家死亡时已经这样做了。
5. 可以去掉场景里的 `PrototypePlayerController`、`PrototypeSenseAdapter` 和它的血条。敌人预制体、`EnemyLibrary` 和 `EnemyAgent` 不用换。

队友白模里用 Space 从一面墙翻滚到对面墙，那是正式角色自己的动作，不是本 Demo 的翻越。本 Demo 的翻越是：下蹲，贴住带 `VaultCover` 的矮柜台，面向它，按 E。两者不要绑成同一个按键说明。正式翻滚如果也要被类型 1 听见，在翻滚真正发生时发一次 `StealthNoiseKind.Vault` 即可。

## 七、怎么验证

建议演示顺序：

1. 出生后向北走到通风口附近的 `T1-Vent`。先蹲下再移动，它应继续巡逻。站起来走一步，它应追向脚步位置。再蹲稳，未打中的攻击取消，它只搜最后一声。站起来再走，它重新追。
2. 到矮柜台北侧，面对 `T2-Main` 站着。它应先警觉，约 3 秒后确认。贴脸也一样，不会立刻发现。蹲到柜台后，视线应被柜台挡住。
3. `T2-Main` 确认后，`T2-Side` 进入搜索；`T2-Far` 继续巡逻。
4. 站在 `T2-Main` 攻击距离内挨打。血从 3 到 2、1、0 后倒下，不能移动。按 R，血回到 3，可以再走。

| 测试项 | 操作 | 预期 | 当前验证状态 |
|---|---|---|---|
| 稳定蹲行 | 在 T1-Vent 附近蹲着移动 | 哨卫保持巡逻 | Play 记录通过。见 `office-check-result.txt`「稳定蹲行不惊动类型1」 |
| 站立脚步 | 站立移动 | 哨卫听见并确认 | 同上，「类型1听见步行」 |
| 10 秒无新线索 | 听见后离开并不再发声 | 回到巡逻，不改写声源 | 同上 |
| 疾跑声 | 站立时按住左 Shift 移动 | 哨卫听见 | 同上，「类型1听见疾跑」。记录没有单独证明位移变快 |
| 开始下蹲 | 在听觉半径内按下左 Ctrl | 哨卫听见 | 同上 |
| 蹲稳取消未命中攻击 | 被追到攻击前摇后立刻蹲稳 | 血仍为 3，状态改为搜索 | 同上，「蹲稳后未命中的攻击被取消，血 3」 |
| 蹲稳后离开 | 蹲着离开，哨卫即使贴近 | 不补刀，线索仍是最后声源 | 同上 |
| 再次站立走动 | 蹲稳后再站起来走 | 重新听见并追击 | 同上，「状态 攻击前摇」 |
| 翻越发声 | 蹲着贴矮柜台按 E | 只响一次，哨卫追向柜台 | 同上。落地 z=-2.10，保持蹲姿 |
| 类型 2 远处发现 | 柜台北侧站立 | 先警觉，连续看见约 3 秒后确认 | 同上 |
| 柜台遮挡 | 同一位置改蹲 | 视线 Occluded，挡住物为 LowCounter | 同上 |
| 情报 | T2-Main 确认时 | Side 搜索，Far 继续巡逻 | 同上 |
| 贴脸发现 | 贴着 T2-Main 站立 | 先警觉，连续看见约 3 秒后才发现 | Play 记录通过。「贴脸也先警觉」「连续可见 3 秒后才发现」 |
| 前摇打空 | 前摇时走开 | 血保持 3 | 同上 |
| 三次受击和倒地 | 站在攻击距离内 | 血 2、1、0，不能移动，敌人停止追击，血条隐藏 | 同上 |
| 重开 | 按 R | 血 3，不再死亡，可以移动 | 同上 |
| 情报多点搜查 | T2-Side 收到情报后 | 在线索附近最多 4 个可到达点之间走，每点停留 2 秒 | Play 记录通过。搜索点 4 个，第二点 (14.40, 0.03, 1.65)，`T2-Side` 停在 (13.96, 0.03, 1.63)；`T2-Far` 仍巡逻 |
| 删除旧 Demo 之后再编译、再 Play | 打开清理后的工程 | 无编译错误，场景仍可玩 | 这一轮已重新编译并 Play，`office-check-result.txt` 为 `RESULT PASS` |

`office-check-result.txt` 开头是 `RESULT PASS`，没有停在「场景没有就绪」。上表写「Play 记录通过」的项都来自这一份日志。不要把其他组员工程的通过次数算到本 Demo 上。

验收入口：Unity 菜单 `Tools/Stealth Prototype/Play Office Checks`。它会打开 `EnemyTest_Office`、进入 Play，并把全文再写入 `office-check-result.txt`。这是自动脚本操作，不是手工逐项演示的替代说明。

## 八、视野机制
-  缩放代码单独放在 `Assets/Scripts/Stealth/CameraZoom/` 文件夹内。
-  跟随相机逐帧读取区域倍率，平滑修改正交相机尺寸。
-  区域按世界 XZ 平面矩形判断，玩家高度不影响触发。
-  离开区域时有 0.4 世界单位缓冲，降低在边缘反复切换的情况。
-  进入或切换倍率约 0.45 秒完成 95% 过渡，离开后约 0.60 秒完成 95% 回到基础尺寸。
-  `Level1Team` 场景基础正交尺寸为 12，已连接两个缩放区域。
-  相机角度、距离和玩家跟随方式保持原设定。
