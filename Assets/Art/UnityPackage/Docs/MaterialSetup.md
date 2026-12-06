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
| Alpha Source | **None** |
| Alpha Is Transparency | **Off** |
| Filter Mode | **Point (no filter)** |
| Generate Mip Maps | **Off** |
| Compression | **None**（体素清晰） |
| Max Size | 512 |
| Wrap | Clamp |

## 材质
1. Shader：URP/Lit 或 Standard（**Opaque**，勿 Cutout/Transparent）
2. Base Map / Albedo = 上图
3. Smoothness ≈ 0；Metallic = 0
4. 赋给模型所有 MeshRenderer
5. 使用 `Shaders/VoxelDoubleSidedUnlit`（**Cull Off**）
6. 手填关节封口面：Blender 常能看见，Unity 默认剔背面会镂空——本包已翻转封口法线 + Cull Off

## 烘焙说明
- 图集整格满铺；UV 落在格心
- 大面积朝内封口面导出会翻转；材质 Cull Off 双保险
- 贴图 Alpha 关；Point；无 Mip；Compression=None
