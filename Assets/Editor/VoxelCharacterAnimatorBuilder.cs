using System.Collections.Generic;
using System.IO;
using StealthPrototype;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 按 UnityPackage 文档生成 VoxelCharacter Animator，并挂到 MotionDebug 玩家上。
    /// </summary>
    public static class VoxelCharacterAnimatorBuilder
    {
        const string PackageRoot = "Assets/Art/UnityPackage";
        const string ModelPath = PackageRoot + "/Model/VoxelCharacter.fbx";
        const string AnimFolder = PackageRoot + "/Animations";
        const string TexPath = PackageRoot + "/Textures/VoxelCharacter_Albedo.png";
        const string MatPath = PackageRoot + "/Materials/VoxelCharacter.mat";
        const string ControllerPath = PackageRoot + "/VoxelCharacter_Animator.controller";
        const string PrefabPath = "Assets/Prefabs/Player/Player_Voxel.prefab";
        const string FlagRelative = "Temp/bind-voxel-animator.txt";

        static readonly string[] LoopClips = { "Walk", "Sprint", "Crouch", "CrouchWalk" };

        [MenuItem("Tools/Stealth Prototype/Bind Voxel Animator To MotionDebug")]
        public static void BindFromMenu()
        {
            BindAll();
        }

        public static void BindAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VoxelAnim] 播放中，跳过。");
                return;
            }

            ConfigureTextures();
            ConfigureModelAndClips();
            AnimatorController controller = BuildController();
            if (controller == null)
            {
                Debug.LogError("[VoxelAnim] Animator Controller 生成失败。");
                return;
            }

            EnsurePlayerPrefab(controller);
            AttachToMotionDebug(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[VoxelAnim] 已绑定：Controller + MotionDebug 玩家 + Prefab " + PrefabPath);
        }

        static void ConfigureTextures()
        {
            TextureImporter ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
            if (ti == null)
                return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 512;
            ti.SaveAndReimport();

            // 模型旁那份贴图同样处理
            string modelTex = PackageRoot + "/Model/VoxelCharacter_Albedo.png";
            TextureImporter ti2 = AssetImporter.GetAtPath(modelTex) as TextureImporter;
            if (ti2 != null)
            {
                ti2.textureType = TextureImporterType.Default;
                ti2.sRGBTexture = true;
                ti2.alphaSource = TextureImporterAlphaSource.None;
                ti2.alphaIsTransparency = false;
                ti2.filterMode = FilterMode.Point;
                ti2.mipmapEnabled = false;
                ti2.wrapMode = TextureWrapMode.Clamp;
                ti2.textureCompression = TextureImporterCompression.Uncompressed;
                ti2.maxTextureSize = 512;
                ti2.SaveAndReimport();
            }
        }

        static void ConfigureModelAndClips()
        {
            SetGenericModel(ModelPath, false);
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { AnimFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                string baseName = Path.GetFileNameWithoutExtension(path);
                bool loop = System.Array.IndexOf(LoopClips, baseName) >= 0;
                SetGenericModel(path, loop);
            }
        }

        static void SetGenericModel(string path, bool loopClip)
        {
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null)
                return;

            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Off;

            ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                    clips[i].loopTime = loopClip;
                mi.clipAnimations = clips;
            }

            EditorUtility.SetDirty(mi);
            mi.SaveAndReimport();
        }

        static AnimatorController BuildController()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            // CreateAnimatorControllerAtPath 已带一层 Base 和默认状态，清掉重建
            while (controller.parameters.Length > 0)
                controller.RemoveParameter(0);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Sprint", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Roll", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimationClip walk = LoadClip("Walk");
            AnimationClip sprint = LoadClip("Sprint");
            AnimationClip crouch = LoadClip("Crouch");
            AnimationClip crouchWalk = LoadClip("CrouchWalk");
            AnimationClip standUp = LoadClip("StandUp");
            AnimationClip throwClip = LoadClip("Throw");
            AnimationClip crouchThrow = LoadClip("CrouchThrow");
            AnimationClip crouchRoll = LoadClip("CrouchRoll");
            AnimationClip hit = LoadClip("Hit");
            AnimationClip crouchHit = LoadClip("CrouchHit");
            AnimationClip hitDeath = LoadClip("HitDeath");
            AnimationClip crouchHitDeath = LoadClip("CrouchHitDeath");

            // ---- Base layer ----
            AnimatorControllerLayer baseLayer = controller.layers[0];
            baseLayer.name = "Base";
            baseLayer.defaultWeight = 1f;
            AnimatorStateMachine baseSm = baseLayer.stateMachine;
            ClearStateMachine(baseSm);

            AnimatorState stWalk = AddState(baseSm, "Walk", walk, new Vector3(300, 0, 0));
            AnimatorState stSprint = AddState(baseSm, "Sprint", sprint, new Vector3(300, 80, 0));
            AnimatorState stCrouch = AddState(baseSm, "Crouch", crouch, new Vector3(300, 160, 0));
            AnimatorState stCrouchWalk = AddState(baseSm, "CrouchWalk", crouchWalk, new Vector3(300, 240, 0));
            AnimatorState stStandUp = AddState(baseSm, "StandUp", standUp, new Vector3(560, 160, 0));
            baseSm.defaultState = stWalk;

            AddCond(stWalk, stSprint, 0.1f, false, 0f,
                Cond.Bool("Sprint", true), Cond.Float("Speed", AnimatorConditionMode.Greater, 0.1f),
                Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
            AddCond(stSprint, stWalk, 0.1f, false, 0f,
                Cond.Bool("Sprint", false), Cond.Bool("Dead", false));
            AddCond(stWalk, stCrouchWalk, 0.15f, false, 0f,
                Cond.Bool("Crouch", true), Cond.Float("Speed", AnimatorConditionMode.Greater, 0.1f), Cond.Bool("Dead", false));
            AddCond(stWalk, stCrouch, 0.15f, false, 0f,
                Cond.Bool("Crouch", true), Cond.Float("Speed", AnimatorConditionMode.Less, 0.1f), Cond.Bool("Dead", false));
            AddCond(stSprint, stCrouchWalk, 0.15f, false, 0f,
                Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
            AddCond(stCrouch, stCrouchWalk, 0.1f, false, 0f,
                Cond.Float("Speed", AnimatorConditionMode.Greater, 0.1f), Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
            AddCond(stCrouchWalk, stCrouch, 0.1f, false, 0f,
                Cond.Float("Speed", AnimatorConditionMode.Less, 0.1f), Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
            AddCond(stCrouch, stStandUp, 0.05f, false, 0f,
                Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
            AddCond(stCrouchWalk, stStandUp, 0.05f, false, 0f,
                Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
            AddCond(stStandUp, stWalk, 0.1f, true, 0.9f,
                Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
            AddCond(stStandUp, stCrouch, 0.1f, false, 0f,
                Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
            // 站立静止：Speed 很低时也从 Walk 留在 Walk（默认态）

            controller.layers = new[] { baseLayer };

            // ---- Action layer（投掷 + 翻滚）----
            AddOverrideLayer(controller, "Action", sm =>
            {
                AnimatorState empty = AddState(sm, "Empty", null, new Vector3(200, 0, 0));
                AnimatorState stThrow = AddState(sm, "Throw", throwClip, new Vector3(450, -80, 0));
                AnimatorState stCThrow = AddState(sm, "CrouchThrow", crouchThrow, new Vector3(450, 0, 0));
                // 目前只有蹲姿翻滚片；站姿翻滚也先播同一段
                AnimatorState stRoll = AddState(sm, "CrouchRoll", crouchRoll, new Vector3(450, 80, 0));
                sm.defaultState = empty;
                AddCond(empty, stThrow, 0.05f, false, 0f,
                    Cond.Trig("Throw"), Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
                AddCond(empty, stCThrow, 0.05f, false, 0f,
                    Cond.Trig("Throw"), Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
                AddCond(empty, stRoll, 0.05f, false, 0f,
                    Cond.Trig("Roll"), Cond.Bool("Dead", false));
                AddCond(stThrow, empty, 0.1f, true, 0.95f);
                AddCond(stCThrow, empty, 0.1f, true, 0.95f);
                // 翻滚片约 0.58s，Exit Time 略提前收
                AddCond(stRoll, empty, 0.08f, true, 0.92f);
            });

            // ---- Hit layer ----
            AddOverrideLayer(controller, "Hit", sm =>
            {
                AnimatorState empty = AddState(sm, "Empty", null, new Vector3(200, 0, 0));
                AnimatorState stHit = AddState(sm, "Hit", hit, new Vector3(450, -40, 0));
                AnimatorState stCHit = AddState(sm, "CrouchHit", crouchHit, new Vector3(450, 60, 0));
                sm.defaultState = empty;
                AddCond(empty, stHit, 0.05f, false, 0f,
                    Cond.Trig("Hit"), Cond.Bool("Crouch", false), Cond.Bool("Dead", false));
                AddCond(empty, stCHit, 0.05f, false, 0f,
                    Cond.Trig("Hit"), Cond.Bool("Crouch", true), Cond.Bool("Dead", false));
                AddCond(stHit, empty, 0.1f, true, 0.9f);
                AddCond(stCHit, empty, 0.1f, true, 0.9f);
            });

            // ---- Death layer ----
            AddOverrideLayer(controller, "Death", sm =>
            {
                AnimatorState empty = AddState(sm, "Empty", null, new Vector3(200, 0, 0));
                AnimatorState stHD = AddState(sm, "HitDeath", hitDeath, new Vector3(450, -40, 0));
                AnimatorState stCHD = AddState(sm, "CrouchHitDeath", crouchHitDeath, new Vector3(450, 60, 0));
                sm.defaultState = empty;
                // 死亡不回 Empty
                AddCond(empty, stHD, 0.05f, false, 0f,
                    Cond.Bool("Dead", true), Cond.Bool("Crouch", false));
                AddCond(empty, stCHD, 0.05f, false, 0f,
                    Cond.Bool("Dead", true), Cond.Bool("Crouch", true));
            });

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void AddOverrideLayer(AnimatorController controller, string name, System.Action<AnimatorStateMachine> build)
        {
            var sm = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(sm, controller);

            var layer = new AnimatorControllerLayer
            {
                name = name,
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = sm
            };
            build(sm);

            var layers = new List<AnimatorControllerLayer>(controller.layers) { layer };
            controller.layers = layers.ToArray();
        }

        static void ClearStateMachine(AnimatorStateMachine sm)
        {
            var states = sm.states;
            for (int i = states.Length - 1; i >= 0; i--)
                sm.RemoveState(states[i].state);
            var any = sm.anyStateTransitions;
            for (int i = any.Length - 1; i >= 0; i--)
                sm.RemoveAnyStateTransition(any[i]);
        }

        static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = motion;
            state.writeDefaultValues = true;
            return state;
        }

        struct Cond
        {
            public string name;
            public AnimatorConditionMode mode;
            public float threshold;
            public static Cond Bool(string n, bool v) => new Cond
            {
                name = n,
                mode = v ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                threshold = 0f
            };
            public static Cond Float(string n, AnimatorConditionMode m, float t) => new Cond
            {
                name = n,
                mode = m,
                threshold = t
            };
            public static Cond Trig(string n) => new Cond
            {
                name = n,
                mode = AnimatorConditionMode.If,
                threshold = 0f
            };
        }

        static void AddCond(AnimatorState from, AnimatorState to, float duration, bool hasExit, float exitTime, params Cond[] conds)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = hasExit;
            t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = false;
            if (conds != null)
            {
                for (int i = 0; i < conds.Length; i++)
                    t.AddCondition(conds[i].mode, conds[i].threshold, conds[i].name);
            }
        }

        static AnimationClip LoadClip(string baseName)
        {
            string path = $"{AnimFolder}/{baseName}.fbx";
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            AnimationClip best = null;
            for (int i = 0; i < all.Length; i++)
            {
                AnimationClip clip = all[i] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__", System.StringComparison.Ordinal))
                    continue;
                if (clip.name == baseName || clip.name.Contains(baseName))
                    return clip;
                if (best == null)
                    best = clip;
            }
            if (best == null)
                Debug.LogWarning("[VoxelAnim] 找不到动画片段: " + path);
            return best;
        }

        static void EnsurePlayerPrefab(AnimatorController controller)
        {
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Prefabs/Player");

            // 若 MotionDebug 里已有玩家，以其为模板；否则只存 Voxel 外观预制体
            GameObject voxelVisual = BuildVoxelVisual(controller);
            PrefabUtility.SaveAsPrefabAsset(voxelVisual, PrefabPath.Replace("Player_Voxel.prefab", "VoxelVisual.prefab"));
            Object.DestroyImmediate(voxelVisual);

            // 完整玩家预制体：从场景拼，或最小壳
            GameObject playerRoot = new GameObject("Player_Voxel");
            playerRoot.layer = StealthLayers.PlayerIndex;
            try { playerRoot.tag = "Player"; } catch (UnityException) { }

            CharacterController cc = playerRoot.AddComponent<CharacterController>();
            cc.radius = 0.32f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            PrototypePlayerController player = playerRoot.AddComponent<PrototypePlayerController>();
            player.maxHealth = 3f;
            player.sprintSpeed = 6.5f;
            player.hitsToDie = 0;
            player.obstacleMask = 1 << StealthLayers.ObstacleIndex;

            playerRoot.AddComponent<PrototypeSenseAdapter>();
            playerRoot.AddComponent<StealthDemo.PlayerMotionBridge>();
            playerRoot.AddComponent<PlayerHealthBar>().player = player;

            GameObject visual = BuildVoxelVisual(controller);
            visual.name = "VoxelVisual";
            visual.transform.SetParent(playerRoot.transform, false);

            VoxelAnimatorDriver driver = playerRoot.AddComponent<VoxelAnimatorDriver>();
            driver.player = player;
            driver.animator = visual.GetComponent<Animator>();
            driver.visualRoot = visual.transform;
            driver.disableMotionBridgePose = true;
            driver.hideLowPolyVisual = true;
            driver.snapFeetToGround = true;

            PrefabUtility.SaveAsPrefabAsset(playerRoot, PrefabPath);
            Object.DestroyImmediate(playerRoot);
        }

        static GameObject BuildVoxelVisual(AnimatorController controller)
        {
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            if (instance == null)
                instance = Object.Instantiate(modelPrefab);
            instance.name = "VoxelVisual";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat != null)
            {
                // 尽量用双面 Unlit
                Shader dual = Shader.Find("VoxelCharacter/DoubleSidedUnlit");
                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
                if (dual != null)
                    mat.shader = dual;
                else
                {
                    Shader standard = Shader.Find("Standard");
                    if (standard != null)
                        mat.shader = standard;
                }
                if (albedo != null)
                {
                    mat.mainTexture = albedo;
                    if (mat.HasProperty("_MainTex"))
                        mat.SetTexture("_MainTex", albedo);
                }
                if (mat.HasProperty("_Glossiness"))
                    mat.SetFloat("_Glossiness", 0f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(mat);

                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].sharedMaterial = mat;
            }

            Animator anim = instance.GetComponent<Animator>();
            if (anim == null)
                anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Avatar avatar = null;
            Object[] subs = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Avatar a)
                {
                    avatar = a;
                    break;
                }
            }
            if (avatar != null)
                anim.avatar = avatar;

            return instance;
        }

        static void AttachToMotionDebug(AnimatorController controller)
        {
            const string scenePath = MotionDebugSceneBuilder.ScenePath;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                Debug.LogWarning("[VoxelAnim] 未找到 MotionDebug 场景，先生成场景。");
                MotionDebugSceneBuilder.Build();
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            PrototypePlayerController player = Object.FindObjectOfType<PrototypePlayerController>();
            if (player == null)
            {
                Debug.LogError("[VoxelAnim] MotionDebug 里没有玩家。");
                return;
            }

            Transform oldVoxel = player.transform.Find("VoxelVisual");
            if (oldVoxel != null)
                Object.DestroyImmediate(oldVoxel.gameObject);

            GameObject visual = BuildVoxelVisual(controller);
            visual.name = "VoxelVisual";
            visual.transform.SetParent(player.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            VoxelAnimatorDriver driver = player.GetComponent<VoxelAnimatorDriver>();
            if (driver == null)
                driver = player.gameObject.AddComponent<VoxelAnimatorDriver>();
            driver.player = player;
            driver.animator = visual.GetComponent<Animator>();
            driver.visualRoot = visual.transform;
            driver.disableMotionBridgePose = true;
            driver.hideLowPolyVisual = true;
            driver.snapFeetToGround = true;

            // 立刻藏白模；Bridge 继续跑翻滚位移，但不写白模关节
            Transform lowPoly = player.transform.Find("Visual");
            if (lowPoly != null)
                lowPoly.gameObject.SetActive(false);

            var bridge = player.GetComponent<StealthDemo.PlayerMotionBridge>();
            if (bridge != null)
            {
                bridge.enabled = true;
                bridge.driveVisualPose = false;
            }

            if (player.viewCamera == null && Camera.main != null)
                player.viewCamera = Camera.main;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string folderName = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        public static string FlagFullPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, FlagRelative);
    }

    [InitializeOnLoad]
    static class VoxelCharacterAnimatorBindOnce
    {
        static VoxelCharacterAnimatorBindOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                string flag = VoxelCharacterAnimatorBuilder.FlagFullPath;
                if (!File.Exists(flag))
                    return;
                File.Delete(flag);
                VoxelCharacterAnimatorBuilder.BindAll();
            };
        }
    }
}
