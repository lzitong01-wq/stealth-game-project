# 材质与贴图配置

## 资源
- Albedo 图集：`Textures/VoxelCharacter_Albedo.png`
- 材质：`Materials/VoxelCharacter.mat`（URP/Lit 或 Built-in Standard 均可，主贴图指向图集）
- 模型 FBX 旁同步：`Model/VoxelCharacter_Albedo.png`（导入时可用）

## 贴图 Import（必做）
| 项 | 值 |
|----|----|
| Texture Type | Default |
| sRGB | **On** |
| Filter Mode | **Point (no filter)** |
| Generate Mip Maps | **Off** |
| Compression | None 或至多 Normal（体素清晰优先） |
| Max Size | 512 |

## 材质
1. Shader：URP/Lit 或 Standard
2. Base Map / Albedo = 上图
3. Smoothness ≈ 0；Metallic = 0（体素哑光）
4. 赋给模型所有 MeshRenderer（或 FBX 内嵌材质槽）

## 烘焙说明
- UV 为体素轴投影 + 材质色块图集（非 Cycles 光照烘焙）
- 导出色板已相对源材质略提亮，保证游戏内对比清晰
- 勿对图集做模糊/各向异性过滤
