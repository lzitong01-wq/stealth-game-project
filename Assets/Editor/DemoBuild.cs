using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthPrototype.EditorTools;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 一条命令建完整 Demo 场景：
    ///   1. 按正确单位重新导入白模（修正 UnitScaleFactor 标注错误）
    ///   2. 用 30457 的生成器搭行政处关卡（敌人/巡逻/NavMesh/预制体全照旧）
    ///   3. 把白模贴上去（隐藏原 Cube 渲染，碰撞体不动）
    /// </summary>
    public static class DemoBuild
    {
        private const string ModelDir = "Assets/Art/Office";

        [MenuItem("Tools/Stealth Prototype/1. 重建完整 Demo 场景", false, 10)]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[DemoBuild] 正在播放，先退出 Play。");
                return;
            }

            ReimportModels();
            OfficeSceneBuilder.Build(false);
            OfficeDressing.Dress();
            EnsureCameraRig();

            // 场景必须单独保存：SaveAssets 只落资产，Dress 的改动只在内存里，
            // batchmode 一退出就全丢了。
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DemoBuild] 场景已保存：{scene.path}");
            Debug.Log("[DemoBuild] 完成：关卡 + 敌人 + 动作系统 + 白模。按 Play 测试。");
        }

        /// <summary>
        /// 相机复位。踩过的坑：为了截图手动把 StealthFollowCamera 禁用、把 orthographicSize
        /// 调大、把相机摆到关卡另一头，然后顺手 SaveScene —— 这些临时设置就被固化进场景了。
        /// 结果按 Play 时相机死死停在原地、视野还放大了一倍，玩家在画面外，看起来像「人不见了」。
        /// 每次重建都强制恢复成跟随状态，杜绝这类残留。
        /// </summary>
        private static void EnsureCameraRig()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[DemoBuild] 没找到 Main Camera，跳过相机复位。");
                return;
            }

            StealthPrototype.StealthFollowCamera follow = cam.GetComponent<StealthPrototype.StealthFollowCamera>();
            if (follow == null)
            {
                Debug.LogWarning("[DemoBuild] Main Camera 上没有 StealthFollowCamera。");
                return;
            }

            if (follow.target == null)
            {
                var player = Object.FindObjectOfType<StealthPrototype.PrototypePlayerController>();
                if (player != null)
                    follow.target = player.transform;
            }

            follow.enabled = true;
            cam.orthographic = true;
            cam.orthographicSize = follow.orthographicSize;

            if (follow.target != null)
            {
                Quaternion rot = Quaternion.Euler(follow.pitch, follow.yaw, 0f);
                Vector3 focus = follow.target.position + Vector3.up * follow.lookHeight;
                cam.transform.SetPositionAndRotation(focus - rot * Vector3.forward * follow.distance, rot);
            }

            Debug.Log($"[DemoBuild] 相机复位：follow=on size={follow.orthographicSize} target={(follow.target != null ? follow.target.name : "NULL")}");
        }

        private static void ReimportModels()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ModelDir });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                // 必须同步导入：默认的 ForceUpdate 是异步的，Reimport 完立刻 Dress 会读到
                // 还是旧尺寸的资产（实测新家具被摆成 0.00 米、几乎看不见）。
                AssetDatabase.ImportAsset(path,
                    ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
            Debug.Log($"[DemoBuild] 重新导入白模 {guids.Length} 个（globalScale 修正单位，同步导入）");
        }

        /// <summary>命令行入口：跑完以退出码表示成功与否，便于自动验证。</summary>
        public static void RunBatch()
        {
            Run();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
    }
}
