# VoxelCharacter Unity Package

体素角色完整包：模型 + UV 烘焙 Albedo + 13 段动画 + 预览视频 + 状态机/材质说明。

## 目录
```
Model/VoxelCharacter.fbx          # 蒙皮模型
Textures/VoxelCharacter_Albedo.png                  # 烘焙 Albedo 图集
Materials/VoxelCharacter.mat
Animations/*.fbx                  # 13 段动画
Videos/*.mp4                      # 13 段预览（烘焙贴图）
Docs/Animations.md                # 动画内容说明
Docs/AnimatorSetup.md             # Animator 配置说明
Docs/MaterialSetup.md             # 贴图/材质配置
AnimatorStateMachine.json
AnimationCatalog.json
ANIMATIONS.md                     # 同 Docs/Animations.md
```

## 快速导入
1. 整夹拖入 Unity `Assets`（保留 `.meta`）
2. 贴图：**Point**、**关闭 Mip**、sRGB On → 详见 `Docs/MaterialSetup.md`
3. 模型 / 动画：**Generic**；循环片段勾选 Loop Time
4. 建 Animator → 按 `Docs/AnimatorSetup.md` 与 `AnimatorStateMachine.json`
5. 动画内容与时长见 `Docs/Animations.md`

## 死亡动画
`HitDeath` / `CrouchHitDeath` / `WalkDeath` / `CrouchDeath` 末帧双臂水平贴地；Death 层保持末帧。
