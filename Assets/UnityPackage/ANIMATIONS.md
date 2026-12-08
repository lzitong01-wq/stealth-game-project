# 动画片段说明

共 **13** 段 Generic 动画。预览视频见 `Videos/<名称>.mp4`。

## 一览

| 片段 | 循环 | 时长 | 用途 |
|------|------|------|------|
| Walk | 是 | 1.0333s | 站立行走循环；四肢交替摆动，用于常态移动 |
| Sprint | 是 | 0.6333s | 疾走循环；步幅与摆臂更大，配合 Sprint 参数 |
| Crouch | 是 | 0.6333s | 下蹲待机循环；保持蹲姿微动，Speed≈0 时使用 |
| CrouchWalk | 是 | 1.0333s | 下蹲行走循环；蹲姿下移动 |
| StandUp | 否 | 0.9s | 从下蹲起身（一次性）；离开蹲姿后过渡回站立 |
| Throw | 否 | 0.9s | 站立投掷（一次性）；上半身发力，播完回 Idle/Walk |
| CrouchThrow | 否 | 1.0333s | 下蹲投掷（一次性）；蹲姿下投掷 |
| Hit | 否 | 0.7667s | 站立受击（一次性）；短促后仰/晃动，播完回原态 |
| CrouchHit | 否 | 0.7667s | 下蹲受击（一次性）；蹲姿下受击反应 |
| HitDeath | 否 | 1.1667s | 站立受击死亡（一次性）；倒地后双臂水平伸展、与地面平行，保持末帧 |
| CrouchHitDeath | 否 | 1.1667s | 下蹲受击死亡（一次性）；倒地后双臂水平伸展、与地面平行，保持末帧 |
| WalkDeath | 否 | 1.5667s | 行走中死亡（一次性）；由行走姿态倒地，末姿双臂与地面平行 |
| CrouchDeath | 否 | 1.1667s | 下蹲死亡（一次性）；由蹲姿倒地，末姿双臂与地面平行 |

---

## Walk

- 文件：`Animations/Walk.fbx`
- 预览：`Videos/Walk.mp4`
- 说明：站立行走循环；四肢交替摆动，用于常态移动
- 帧范围：1 – 32（1.0333s @ 30fps）
- 循环：是
- Unity：Animation Type = **Generic**；Loop Time = **勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## Sprint

- 文件：`Animations/Sprint.fbx`
- 预览：`Videos/Sprint.mp4`
- 说明：疾走循环；步幅与摆臂更大，配合 Sprint 参数
- 帧范围：1 – 20（0.6333s @ 30fps）
- 循环：是
- Unity：Animation Type = **Generic**；Loop Time = **勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## Crouch

- 文件：`Animations/Crouch.fbx`
- 预览：`Videos/Crouch.mp4`
- 说明：下蹲待机循环；保持蹲姿微动，Speed≈0 时使用
- 帧范围：1 – 20（0.6333s @ 30fps）
- 循环：是
- Unity：Animation Type = **Generic**；Loop Time = **勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## CrouchWalk

- 文件：`Animations/CrouchWalk.fbx`
- 预览：`Videos/CrouchWalk.mp4`
- 说明：下蹲行走循环；蹲姿下移动
- 帧范围：1 – 32（1.0333s @ 30fps）
- 循环：是
- Unity：Animation Type = **Generic**；Loop Time = **勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## StandUp

- 文件：`Animations/StandUp.fbx`
- 预览：`Videos/StandUp.mp4`
- 说明：从下蹲起身（一次性）；离开蹲姿后过渡回站立
- 帧范围：1 – 28（0.9s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## Throw

- 文件：`Animations/Throw.fbx`
- 预览：`Videos/Throw.mp4`
- 说明：站立投掷（一次性）；上半身发力，播完回 Idle/Walk
- 帧范围：1 – 28（0.9s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## CrouchThrow

- 文件：`Animations/CrouchThrow.fbx`
- 预览：`Videos/CrouchThrow.mp4`
- 说明：下蹲投掷（一次性）；蹲姿下投掷
- 帧范围：1 – 32（1.0333s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## Hit

- 文件：`Animations/Hit.fbx`
- 预览：`Videos/Hit.mp4`
- 说明：站立受击（一次性）；短促后仰/晃动，播完回原态
- 帧范围：1 – 24（0.7667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## CrouchHit

- 文件：`Animations/CrouchHit.fbx`
- 预览：`Videos/CrouchHit.mp4`
- 说明：下蹲受击（一次性）；蹲姿下受击反应
- 帧范围：1 – 24（0.7667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`

## HitDeath

- 文件：`Animations/HitDeath.fbx`
- 预览：`Videos/HitDeath.mp4`
- 说明：站立受击死亡（一次性）；倒地后双臂水平伸展、与地面平行，保持末帧
- 帧范围：1 – 36（1.1667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`
- 末帧：倒地，**双臂水平伸展、与地面平行**；Death 层保持末帧，勿自动退出

## CrouchHitDeath

- 文件：`Animations/CrouchHitDeath.fbx`
- 预览：`Videos/CrouchHitDeath.mp4`
- 说明：下蹲受击死亡（一次性）；倒地后双臂水平伸展、与地面平行，保持末帧
- 帧范围：1 – 36（1.1667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`
- 末帧：倒地，**双臂水平伸展、与地面平行**；Death 层保持末帧，勿自动退出

## WalkDeath

- 文件：`Animations/WalkDeath.fbx`
- 预览：`Videos/WalkDeath.mp4`
- 说明：行走中死亡（一次性）；由行走姿态倒地，末姿双臂与地面平行
- 帧范围：1 – 48（1.5667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`
- 末帧：倒地，**双臂水平伸展、与地面平行**；Death 层保持末帧，勿自动退出

## CrouchDeath

- 文件：`Animations/CrouchDeath.fbx`
- 预览：`Videos/CrouchDeath.mp4`
- 说明：下蹲死亡（一次性）；由蹲姿倒地，末姿双臂与地面平行
- 帧范围：1 – 36（1.1667s @ 30fps）
- 循环：否
- Unity：Animation Type = **Generic**；Loop Time = **不勾选**
- Avatar：Copy From Other Avatar → `Model/VoxelCharacter.fbx`
- 末帧：倒地，**双臂水平伸展、与地面平行**；Death 层保持末帧，勿自动退出

