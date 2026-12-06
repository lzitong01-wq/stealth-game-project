# Animator 状态机配置说明

## 资源
- 模型：`Model/VoxelCharacter.fbx`（Animation Type = **Generic**）
- 材质：`Materials/VoxelCharacter.mat`（详见 `MaterialSetup.md`）
- 贴图：`Textures/VoxelCharacter_Albedo.png` — Filter=**Point**，Mip=**Off**，sRGB=On
- 动画：`Animations/*.fbx`（13 段）
- 预览：`Videos/*.mp4`
- 机器定义：`AnimatorStateMachine.json`
- 目录：`AnimationCatalog.json`

## 参数
| 参数 | 类型 | 默认 | 用途 |
|------|------|------|------|
| Speed | Float | 0 | 移动速度（>0.1 视为在走） |
| Crouch | Bool | false | 下蹲 |
| Sprint | Bool | false | 疾走 |
| Throw | Trigger | — | 投掷 |
| Hit | Trigger | — | 受击 |
| Dead | Bool | false | 死亡（置 true 后保持） |

## Base 层
| 状态 | 片段 | 循环 | 进入条件 |
|------|------|------|----------|
| Walk（默认） | Walk.fbx | 是 | Speed>0.1 且 !Crouch !Dead |
| Sprint | Sprint.fbx | 是 | Sprint && Speed>0.1 && !Crouch |
| Crouch | Crouch.fbx | 是 | Crouch && Speed<0.1 |
| CrouchWalk | CrouchWalk.fbx | 是 | Crouch && Speed>0.1 |
| StandUp | StandUp.fbx | 否 | 离开 Crouch 后过渡回站立 |

Has Exit Time：StandUp → Walk ≈0.9；其它移动态用参数条件，过渡 0.05–0.15s。

## Action 层（Override，Weight=1）
| 过渡 | 条件 |
|------|------|
| Empty → Throw | Throw && !Crouch |
| Empty → CrouchThrow | Throw && Crouch |
| 播完 → Empty | Exit Time ≈0.95 |

## Hit 层（Override）
| 过渡 | 条件 |
|------|------|
| Empty → Hit | Hit && !Crouch |
| Empty → CrouchHit | Hit && Crouch |
| 播完 → Empty | Exit Time ≈0.9 |

## Death 层（Override）
| 过渡 | 条件 |
|------|------|
| Empty → HitDeath | Dead && !Crouch（站立受击死） |
| Empty → CrouchHitDeath | Dead && Crouch |
| （可选）Empty → WalkDeath | Dead && 行走中 |
| （可选）Empty → CrouchDeath | Dead && 蹲姿死 |

- **不要**自动回 Empty；保持倒地末帧
- 末姿：身体倒地，**双臂水平、与地面平行**

## Unity 操作步骤
1. 将整个 `UnityPackage` 拖入 `Assets`（保留 `.meta`）
2. 选中贴图，按 `MaterialSetup.md` 设 Point / 无 Mip
3. 模型 FBX：Rig → Animation Type = **Generic** → Apply
4. 各动画 FBX：同样 Generic；Walk/Sprint/Crouch/CrouchWalk 勾选 **Loop Time**
5. 新建 Animator Controller：`VoxelCharacter_Animator`
6. 添加上表 Parameters；按 `AnimatorStateMachine.json` 建层、状态与 Transition
7. Avatar 用模型 FBX 的 Generic Avatar
8. 角色 Renderer 材质 = `Materials/VoxelCharacter.mat`

## 轴向
FBX Forward **-Z** / Up **Y**（与 Unity 一致）
