using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthPrototype;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 把 VoxelCharacter 挂到 Player 上，替换原来的低模骨架视觉。
    ///
    /// 保留原视觉（Body / Visual）只是隐藏，不删除——随时能切回来对比。
    /// 切换的是姿态输出层：PlayerMotionBridge（摆 12 关节骨架）→ PlayerAnimatorBridge（驱动 Animator）。
    /// 移动、碰撞、蹲伏、翻越、噪声全部还是 PrototypePlayerController，没有改动。
    /// </summary>
    public static class VoxelPlayerSetup
    {
        const string ModelPath = "Assets/Art/UnityPackage/Model/VoxelCharacter.fbx";
        const string ControllerPath = VoxelAnimatorBuilder.ControllerPath;
        const string VisualName = "VoxelVisual";
        const float TargetHeight = 1.8f;

        /// <summary>
        /// 模型 bind pose 是躺倒的（Z-up 导出，包围盒只有 0.63m 高），但 **动画数据是站立的**。
        /// 一旦 Animator 播放，人形就会从躺倒变成站立，实测高度 2.22m。
        /// 所以：
        ///   1) 绝不能在模型或父节点上做 -90° 旋转去"扶正"——手动转正后动画会把它转回去，
        ///      结果是静止站着、一动就躺下（踩过这个坑）；
        ///   2) 缩放要按动画姿态下的高度算，不能按 bind pose 的 0.63m 算，
        ///      否则会放大 2.8 倍把角色撑成 5 米巨人在场景里炸开。
        /// </summary>
        const float NativeHeightInAnimation = 2.22f;

        [MenuItem("Tools/Voxel/3. 挂到玩家（替换视觉）", false, 102)]
        public static void Run()
        {
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            if (player == null)
            {
                Debug.LogError("[Voxel] 场景里找不到 PrototypePlayerController");
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
            if (model == null || controller == null)
            {
                Debug.LogError($"[Voxel] 资源缺失 model={model != null} controller={controller != null}");
                return;
            }

            // ---- 清理旧的 ----
            Transform old = player.transform.Find(VisualName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // ---- 结构 ----
            // Player
            //   └ VoxelVisual   (y = hipHeight，翻滚时绕它转)
            //       └ VoxelCharacter (y = -hipHeight，绕 Y 转 180° 让脸朝 +Z，脚踩回地面)
            var visualRoot = new GameObject(VisualName);
            visualRoot.transform.SetParent(player.transform, false);
            visualRoot.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            visualRoot.transform.localRotation = Quaternion.identity;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "VoxelCharacter";
            instance.transform.SetParent(visualRoot.transform, false);
            instance.transform.localPosition = new Vector3(0f, -0.9f, 0f);
            // 朝向：把脸换到另一边 —— 模型绕 Y 转 180°。
            // 这是纯水平翻转（绕竖直轴），不改姿态高度：实测蹲姿头高 1.17m 与不转时完全一致。
            // 上一版出现的"后仰折叠"来自运行时转根骨骼的 hack，不是这里的旋转。
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.localScale = Vector3.one;

            // ---- 尺寸：按动画姿态高度缩到 1.8m ----
            float k = TargetHeight / NativeHeightInAnimation;
            instance.transform.localScale = Vector3.one * k;
            // 缩放后脚底会飘，按包围盒（bind pose 下算的是躺倒时的 Y 厚度，不精确）
            // 给一个经验偏移，Play 后再微调
            instance.transform.localPosition = new Vector3(0f, -0.9f, 0f);

            // ---- 材质：统一用 VoxelCharacter.mat ----
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/UnityPackage/Materials/VoxelCharacter.mat");
            if (mat != null)
            {
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = mat;
            }

            // ---- Animator ----
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;   // 位移由 CharacterController 负责，动画不能抢
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.Normal;

            // ---- 桥接 ----
            var bridge = player.GetComponent<PlayerAnimatorBridge>();
            if (bridge == null) bridge = player.gameObject.AddComponent<PlayerAnimatorBridge>();
            bridge.animator = animator;
            bridge.visualRoot = visualRoot.transform;
            bridge.enabled = true;

            // ---- 关掉原来的姿态驱动 ----
            var motionBridge = player.GetComponent<PlayerMotionBridge>();
            if (motionBridge != null) motionBridge.enabled = false;

            // ---- 隐藏原视觉（保留，方便切回）----
            HideChild(player.transform, "Body");
            HideChild(player.transform, "Visual");

            // ---- 保存 ----
            var scene = player.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[Voxel] 已挂到玩家：动画姿态高 {NativeHeightInAnimation:F2}m → 缩放 {k:F3}（目标 {TargetHeight}m），" +
                      $"Animator={animator.runtimeAnimatorController.name}，PlayerMotionBridge 已停用");
        }

        [MenuItem("Tools/Voxel/4. 还原成原骨架视觉", false, 103)]
        public static void Restore()
        {
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            if (player == null) return;

            Transform v = player.transform.Find(VisualName);
            if (v != null) Object.DestroyImmediate(v.gameObject);

            var bridge = player.GetComponent<PlayerAnimatorBridge>();
            if (bridge != null) bridge.enabled = false;

            var motionBridge = player.GetComponent<PlayerMotionBridge>();
            if (motionBridge != null) motionBridge.enabled = true;

            ShowChild(player.transform, "Body");
            ShowChild(player.transform, "Visual");

            var scene = player.gameObject.scene;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Voxel] 已还原成原骨架视觉");
        }

        static Bounds CalcBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static void HideChild(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        static void ShowChild(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        }
    }
}
