using UnityEditor;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// VoxelCharacter 资源导入设置。
    ///
    /// Mazina_X6D 给的包里 Model 和 Animations 都是 animationType=Generic、avatarSetup=0（无 Avatar）。
    /// Generic 动画必须挂 Avatar 才能正确绑定骨骼，否则 clip 播出来是空的。
    /// 这里按 Docs/AnimatorSetup.md 的说明补齐：
    ///   模型 → Create From This Model
    ///   动画 → Copy From Other Avatar，指向模型
    /// 贴图按 MaterialSetup.md：Point / 无 Mip / sRGB / Clamp / 不压缩 / 512。
    /// </summary>
    public static class VoxelCharacterSetup
    {
        const string Root = "Assets/Art/UnityPackage";
        const string ModelPath = Root + "/Model/VoxelCharacter.fbx";
        const string AnimDir = Root + "/Animations";
        const string MatPath = Root + "/Materials/VoxelCharacter.mat";
        const string TexPath = Root + "/Textures/VoxelCharacter_Albedo.png";

        [MenuItem("Tools/Voxel/1. 导入设置（Avatar + 贴图 + 材质）", false, 100)]
        public static void Run()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
            {
                Debug.LogError($"[Voxel] 找不到模型 {ModelPath}");
                return;
            }

            // ---- 1) 模型：Generic + 从本模型创建 Avatar ----
            var modelImporter = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (modelImporter == null)
            {
                Debug.LogError("[Voxel] 模型不是 FBX");
                return;
            }
            modelImporter.animationType = ModelImporterAnimationType.Generic;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.SaveAndReimport();

            Avatar avatar = FindAvatar(ModelPath);
            if (avatar == null)
            {
                Debug.LogError("[Voxel] 模型没有生成 Avatar，动画无法绑定");
                return;
            }

            // ---- 2) 动画：Generic + Copy From Other Avatar ----
            int animCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { AnimDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;

                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                imp.sourceAvatar = avatar;

                // 循环标记：只有 4 段是循环的（见 Docs/Animations.md）
                string file = System.IO.Path.GetFileNameWithoutExtension(path);
                bool loop = file == "Walk" || file == "Sprint" || file == "Crouch" || file == "CrouchWalk";
                ModelImporterClipAnimation[] clips = imp.defaultClipAnimations;
                for (int i = 0; i < clips.Length; i++)
                {
                    // FBX 内部的动画轨道没有命名，Unity 会统一叫 "Scene"。
                    // 13 段全都叫 Scene 的话，AnimatorController 无法按名字取片段，
                    // 所以这里用文件名重命名（Walk.fbx → "Walk"）。
                    clips[i].name = file;
                    clips[i].loopTime = loop;
                }
                imp.clipAnimations = clips;

                imp.SaveAndReimport();
                animCount++;
            }

            // ---- 3) 贴图 ----
            string[] textures =
            {
                TexPath,
                Root + "/Model/VoxelCharacter_Albedo.png",
                Root + "/Model/VoxelCharacter.fbm/VoxelCharacter_Albedo.png"
            };
            foreach (string p in textures)
            {
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = false;
                ti.filterMode = FilterMode.Point;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 512;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            // ---- 4) 材质：Standard / Opaque / 贴图 ----
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.shader = Shader.Find("Standard");
            mat.mainTexture = tex;
            mat.SetFloat("_Glossiness", 0f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Mode", 0f);          // Opaque
            mat.renderQueue = -1;
            EditorUtility.SetDirty(mat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // ---- 5) 自检 ----
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Voxel] 导入设置完成：avatar={avatar.name}，动画 {animCount} 段，贴图 {(tex != null ? tex.width + "x" + tex.height : "缺失")}");
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { AnimDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                        sb.AppendLine($"    {c.name,-18} {c.length:F4}s  loop={(c.wrapMode == WrapMode.Loop)}  骨骼绑定={c.legacy == false}");
                }
            }
            Debug.Log(sb.ToString());
        }

        static Avatar FindAvatar(string fbxPath)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is Avatar a) return a;
            return null;
        }
    }
}
