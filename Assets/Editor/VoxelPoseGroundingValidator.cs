using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using PlayerMotion;
using StealthPrototype;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 用真实蒙皮顶点验证 Voxel 角色的贴地/穿插，并覆盖 Q 投掷、
    /// 13 段动画状态与关键资源接入。必须在 Play Mode 运行；
    /// 验证器会自行暂停、逐帧 Step，结束后恢复原来的暂停状态。
    /// </summary>
    [InitializeOnLoad]
    public static class VoxelPoseGroundingValidator
    {
        const string ControllerPath = "Assets/Art/UnityPackage/VoxelCharacter_Animator.controller";
        const string ResultFile = "voxel-pose-check-result.txt";
        const string BatchKey = "VoxelPose.RunBatch";
        const string BatchStartKey = "VoxelPose.BatchStart";
        const string BatchReadyKey = "VoxelPose.BatchReady";

        static VoxelPoseGroundingValidator()
        {
            EditorApplication.update += OnBatchUpdate;
        }

        /// <summary>
        /// batchmode 入口：打开场景 → 进入 Play → 稳定后运行姿态验收 → 退出。
        /// 用 SessionState 而非静态字段保存状态，因为进入 Play 会触发程序集重载。
        /// </summary>
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("STEALTH_POSE_SCENE") ?? "Assets/Scenes/EnemyTest_Office.unity");
            SessionState.SetFloat(BatchStartKey, (float)EditorApplication.timeSinceStartup);
            SessionState.EraseFloat(BatchReadyKey);
            SessionState.SetBool(BatchKey, true);
            EditorApplication.isPlaying = true;
        }

        static void OnBatchUpdate()
        {
            if (!SessionState.GetBool(BatchKey, false))
                return;

            double elapsed = EditorApplication.timeSinceStartup - SessionState.GetFloat(BatchStartKey, 0f);
            if (elapsed > 300.0)
            {
                SessionState.SetBool(BatchKey, false);
                Debug.LogError("[VoxelPose] batchmode 超时，未进入 Play 或场景未就绪");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }

            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
                return;
            if (UnityEngine.Object.FindObjectOfType<PrototypePlayerController>() == null)
                return;

            float ready = SessionState.GetFloat(BatchReadyKey, 0f);
            if (ready <= 0f)
            {
                SessionState.SetFloat(BatchReadyKey, (float)EditorApplication.timeSinceStartup);
                return;
            }
            if (EditorApplication.timeSinceStartup - ready < 1.5)
                return;

            SessionState.SetBool(BatchKey, false);
            string result = RunAll();
            bool pass = result.StartsWith("RESULT PASS");
            Debug.Log("[VoxelPose] " + (pass ? "姿态验收通过" : "姿态验收未全部通过"));
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode)
                EditorApplication.Exit(pass ? 0 : 1);
        }

        static string ResultPath
        {
            get { return Path.Combine(Directory.GetParent(Application.dataPath).FullName, ResultFile); }
        }

        [MenuItem("Tools/Stealth Prototype/Validate Voxel Pose Grounding", false, 201)]
        public static void MenuRun()
        {
            string result = RunAll();
            if (result.StartsWith("RESULT PASS"))
                Debug.Log(result);
            else
                Debug.LogError(result);
        }

        public static string RunAll()
        {
            StringBuilder log = new StringBuilder();
            int checks = 0;
            int failures = 0;
            bool wasPlaying = EditorApplication.isPlaying;
            bool wasPaused = EditorApplication.isPaused;
            float oldTimeScale = Time.timeScale;

            EnemyAgent[] enemies = wasPlaying
                ? UnityEngine.Object.FindObjectsOfType<EnemyAgent>(true)
                : new EnemyAgent[0];
            bool[] enemyEnabled = new bool[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
                enemyEnabled[i] = enemies[i] != null && enemies[i].enabled;

            try
            {
                if (!wasPlaying)
                {
                    Check(false, "先进入 Play Mode 再运行姿态贴地验证", log, ref checks, ref failures);
                }
                else
                {
                    EditorApplication.isPaused = true;
                    Time.timeScale = 1f;
                    for (int i = 0; i < enemies.Length; i++)
                        if (enemies[i] != null) enemies[i].enabled = false;

                    var player = UnityEngine.Object.FindObjectOfType<PrototypePlayerController>();
                    var session = UnityEngine.Object.FindObjectOfType<OfficeSession>();
                    var bridge = UnityEngine.Object.FindObjectOfType<PlayerAnimatorBridge>();

                    if (player == null || session == null || bridge == null)
                    {
                        Check(false, "场景缺少 PrototypePlayerController / OfficeSession / PlayerAnimatorBridge",
                            log, ref checks, ref failures);
                    }
                    else
                    {
                        RunCore(player, session, bridge, log, ref checks, ref failures);
                        bridge.EditorSetMove(Vector2.zero);
                    }
                }
            }
            catch (Exception e)
            {
                Check(false, "验证器异常 " + e.GetType().Name, log, ref checks, ref failures);
            }
            finally
            {
                if (wasPlaying)
                {
                    for (int i = 0; i < enemies.Length; i++)
                        if (enemies[i] != null) enemies[i].enabled = enemyEnabled[i];
                    EditorApplication.isPaused = wasPaused;
                    Time.timeScale = oldTimeScale;
                }
            }

            string head = "RESULT " + (failures == 0 ? "PASS" : "FAIL " + failures);
            string result = head + "\n" + log
                + "TOTAL " + checks + " PASS " + (checks - failures) + " FAIL " + failures + "\n";
            File.WriteAllText(ResultPath, result);
            return result;
        }

        static void RunCore(
            PrototypePlayerController player,
            OfficeSession session,
            PlayerAnimatorBridge bridge,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            CheckStaticAssets(log, ref checks, ref failures);

            SampleStance("StandIdle", player, session, bridge, false, 0f, Vector2.zero,
                -0.05f, 0.12f, log, ref checks, ref failures);
            SampleStance("CrouchIdle", player, session, bridge, true, 0f, Vector2.zero,
                -0.10f, 0.12f, log, ref checks, ref failures);
            SampleStance("CrouchWalk_N", player, session, bridge, true, 0f, new Vector2(0f, 1f),
                -0.10f, 0.12f, log, ref checks, ref failures);
            SampleStance("CrouchWalk_E", player, session, bridge, true, 90f, new Vector2(1f, 0f),
                -0.10f, 0.12f, log, ref checks, ref failures);
            SampleStance("CrouchWalk_S", player, session, bridge, true, 180f, new Vector2(0f, -1f),
                -0.10f, 0.12f, log, ref checks, ref failures);
            SampleStance("CrouchWalk_W", player, session, bridge, true, 270f, new Vector2(-1f, 0f),
                -0.10f, 0.12f, log, ref checks, ref failures);

            MeasureRoll("StandRoll", player, session, bridge, false, log, ref checks, ref failures);
            MeasureRoll("CrouchRoll", player, session, bridge, true, log, ref checks, ref failures);
            MeasureVault(player, session, bridge, log, ref checks, ref failures);
            CheckThrow(player, session, bridge, log, ref checks, ref failures);
        }

        static void CheckStaticAssets(StringBuilder log, ref int checks, ref int failures)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            HashSet<string> motions = new HashSet<string>();
            if (controller != null)
            {
                foreach (var layer in controller.layers)
                    foreach (var state in layer.stateMachine.states)
                        if (state.state.motion != null)
                            motions.Add(state.state.motion.name);
            }

            string[] expected =
            {
                "Walk", "Sprint", "Crouch", "CrouchWalk", "StandUp",
                "Throw", "CrouchThrow", "Hit", "CrouchHit",
                "HitDeath", "WalkDeath", "CrouchHitDeath", "CrouchDeath"
            };
            List<string> missing = new List<string>();
            foreach (string name in expected)
                if (!motions.Contains(name)) missing.Add(name);

            Check(controller != null && missing.Count == 0,
                "AnimatorController 13 段动作状态齐全 missing=" + string.Join(",", missing.ToArray()),
                log, ref checks, ref failures);
            Check(controller != null && controller.layers.Length == 4,
                "AnimatorController 4 层", log, ref checks, ref failures);

            var dressed = GameObject.Find("OfficeRoot/Level/Dressed");
            Check(dressed != null && dressed.transform.childCount == 33,
                "Dressed 实例数 33 actual=" + (dressed == null ? -1 : dressed.transform.childCount),
                log, ref checks, ref failures);

            Check(AssetDatabase.LoadMainAssetAtPath("Assets/Art/Office/terrain_baked.fbx") != null,
                "terrain_baked 背景房间资源存在", log, ref checks, ref failures);
            Check(AssetDatabase.LoadMainAssetAtPath("Assets/Materials/Office/Backdrop.mat") != null,
                "Backdrop 材质存在", log, ref checks, ref failures);
            Check(AssetDatabase.LoadMainAssetAtPath("Assets/Materials/Office/Whiteboard.mat") != null,
                "Whiteboard 材质存在", log, ref checks, ref failures);

            int corrected = AssetDatabase.FindAssets("t:AnimationClip",
                new[] { "Assets/Art/UnityPackage/CorrectedStances" }).Length;
            Check(corrected == 7, "CorrectedStances 动画片段 7 个 actual=" + corrected,
                log, ref checks, ref failures);

            string active = EditorSceneManager.GetActiveScene().path;
            int enabled = 0;
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled && s.path == active) enabled++;
            Check(enabled == 1, "Build Settings 当前场景已启用", log, ref checks, ref failures);
        }

        static void SampleStance(
            string name,
            PrototypePlayerController player,
            OfficeSession session,
            PlayerAnimatorBridge bridge,
            bool crouch,
            float yaw,
            Vector2 move,
            float minAllowed,
            float maxAllowed,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            session.ResetLevel();
            bridge.EditorSetMove(move);
            player.Teleport(new Vector3(-14f, 0.02f, -1f), crouch);
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            StepFrames(12);

            float lowMin = 999f;
            float lowMax = -999f;
            for (int f = 0; f < 30; f++)
            {
                StepFrames(1);
                float low = LowestBakedY(bridge);
                if (low < lowMin) lowMin = low;
                if (low > lowMax) lowMax = low;
            }

            Check(lowMin >= minAllowed && lowMax <= maxAllowed,
                name + " 真实脚底区间 " + lowMin.ToString("0.00") + ".." + lowMax.ToString("0.00"),
                log, ref checks, ref failures);
        }

        static void MeasureRoll(
            string name,
            PrototypePlayerController player,
            OfficeSession session,
            PlayerAnimatorBridge bridge,
            bool crouch,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            session.ResetLevel();
            bridge.EditorSetMove(Vector2.zero);
            player.Teleport(new Vector3(-14f, 0.02f, -1f), crouch);
            player.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            bridge.config.rollDuration = 0.7f;
            bridge.config.rollDistance = 2.8f;
            bridge.EditorQueueRoll();
            StepFrames(2);

            float lowMin = 999f;
            float lowMax = -999f;
            int samples = 0;
            int badAction = 0;
            int notCrouch = 0;
            int deadFrames = 0;
            int actionLayer = bridge.animator.GetLayerIndex("Action");

            for (int f = 0; f < 50; f++)
            {
                StepFrames(1);
                if (bridge.State != MotionState.Roll && f > 0) break;
                float low = LowestBakedY(bridge);
                if (low < lowMin) lowMin = low;
                if (low > lowMax) lowMax = low;
                if (!bridge.animator.GetCurrentAnimatorStateInfo(actionLayer).IsName("Empty")) badAction++;
                if (!bridge.animator.GetCurrentAnimatorStateInfo(0).IsName("Crouch")) notCrouch++;
                if (player.IsDead) deadFrames++;
                samples++;
            }
            StepFrames(3);

            Check(samples > 10 && lowMin >= -0.10f && lowMax <= 0.12f,
                name + " 真实脚底区间 " + lowMin.ToString("0.00") + ".." + lowMax.ToString("0.00")
                + " samples=" + samples,
                log, ref checks, ref failures);
            Check(badAction == 0 && notCrouch == 0 && deadFrames == 0,
                name + " Action Empty / Base Crouch / 未死亡",
                log, ref checks, ref failures);

            float expectedRoot = crouch ? 0.75f : 0.90f;
            Check(Mathf.Abs(bridge.visualRoot.localPosition.y - expectedRoot) < 0.03f,
                name + " 结束根节点高度复位 " + bridge.visualRoot.localPosition.y.ToString("0.00"),
                log, ref checks, ref failures);
        }

        static void MeasureVault(
            PrototypePlayerController player,
            OfficeSession session,
            PlayerAnimatorBridge bridge,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            session.ResetLevel();
            bridge.EditorSetMove(Vector2.zero);
            player.Teleport(new Vector3(12f, 0.02f, 1.05f), true);
            player.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            StepFrames(3);
            bool started = player.TryBeginVault();

            var counterObject = GameObject.Find("OfficeRoot/Level/LowCounter");
            Collider counterCollider = counterObject == null ? null : counterObject.GetComponent<Collider>();
            if (counterCollider == null)
            {
                Check(false, "LowCounter 碰撞体存在", log, ref checks, ref failures);
                return;
            }

            Bounds counter = counterCollider.bounds;
            int frames = 0;
            int overCounter = 0;
            int clipFrames = 0;
            float worstPen = 0f;
            float lowMin = 999f;
            float lowMax = -999f;
            int badAction = 0;
            int notCrouch = 0;
            int actionLayer = bridge.animator.GetLayerIndex("Action");

            for (int f = 0; f < 100; f++)
            {
                StepFrames(1);
                if (!player.IsVaulting && f > 0) break;
                frames++;
                float low = LowestBakedY(bridge);
                if (low < lowMin) lowMin = low;
                if (low > lowMax) lowMax = low;

                bool over = player.transform.position.x > counter.min.x - 0.1f
                            && player.transform.position.x < counter.max.x + 0.1f
                            && player.transform.position.z > counter.min.z - 0.1f
                            && player.transform.position.z < counter.max.z + 0.1f;
                if (over)
                {
                    overCounter++;
                    float pen = counter.max.y - low;
                    if (pen > 0.03f)
                    {
                        clipFrames++;
                        if (pen > worstPen) worstPen = pen;
                    }
                }

                if (!bridge.animator.GetCurrentAnimatorStateInfo(actionLayer).IsName("Empty")) badAction++;
                if (!bridge.animator.GetCurrentAnimatorStateInfo(0).IsName("Crouch")) notCrouch++;
            }

            Check(started && frames > 20, "Vault 启动并完成 frames=" + frames,
                log, ref checks, ref failures);
            Check(overCounter > 0 && clipFrames == 0,
                "Vault 经过柜台无穿插 over=" + overCounter + " clips=" + clipFrames
                + " worstPen=" + worstPen.ToString("0.00"),
                log, ref checks, ref failures);
            Check(lowMin >= -0.10f && lowMax <= 1.45f,
                "Vault 真实脚底区间 " + lowMin.ToString("0.00") + ".." + lowMax.ToString("0.00"),
                log, ref checks, ref failures);
            Check(badAction == 0 && notCrouch == 0,
                "Vault Action Empty / Base Crouch", log, ref checks, ref failures);
            Check(Mathf.Abs(player.transform.position.z + 2.10f) < 0.05f,
                "Vault 落点 z=-2.10 actual=" + player.transform.position.z.ToString("0.00"),
                log, ref checks, ref failures);
        }

        static void CheckThrow(
            PrototypePlayerController player,
            OfficeSession session,
            PlayerAnimatorBridge bridge,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            session.ResetLevel();
            bridge.EditorSetMove(Vector2.zero);
            player.Teleport(new Vector3(8.6f, 0.02f, 9.2f), false);
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

            FieldInfo cooldown = typeof(PlayerAnimatorBridge).GetField(
                "nextThrowTime", BindingFlags.Instance | BindingFlags.NonPublic);
            if (cooldown != null) cooldown.SetValue(bridge, 0f);

            int throwNoise = 0;
            System.Action<StealthNoiseInfo> handler = info =>
            {
                if (info.kind == StealthNoiseKind.ThrowLanding && !info.tracksPlayer)
                    throwNoise++;
            };

            StealthSignals.NoiseEmitted += handler;
            bool thrown;
            bool sawActionState = false;
            try
            {
                thrown = bridge.ThrowNow();
                int actionLayer = bridge.animator.GetLayerIndex("Action");

                // Action 层是 Override，Empty → Throw 有一段 0.05s 过渡；
                // 只看某一帧的 CurrentState 会在过渡中漏判，所以同时采样 Current/Next。
                for (int i = 0; i < 12; i++)
                {
                    StepFrames(1);
                    var current = bridge.animator.GetCurrentAnimatorStateInfo(actionLayer);
                    var next = bridge.animator.GetNextAnimatorStateInfo(actionLayer);
                    if (current.IsName("Throw") || current.IsName("CrouchThrow")
                        || next.IsName("Throw") || next.IsName("CrouchThrow"))
                        sawActionState = true;
                }
                StepFrames(40);
            }
            finally
            {
                StealthSignals.NoiseEmitted -= handler;
            }

            Check(thrown, "Q 投掷 ThrowNow 可执行", log, ref checks, ref failures);
            Check(sawActionState, "Q 投掷触发 Throw/CrouchThrow 动画",
                log, ref checks, ref failures);
            Check(throwNoise == 1, "Q 投掷落地只发一次 ThrowLanding 噪声 actual=" + throwNoise,
                log, ref checks, ref failures);
        }

        static float LowestBakedY(PlayerAnimatorBridge bridge)
        {
            if (bridge == null || bridge.animator == null)
                return 999f;

            Mesh probe = new Mesh();
            float lowest = 999f;
            foreach (var smr in bridge.animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || !smr.enabled) continue;
                smr.BakeMesh(probe);

                Vector3 scale = smr.transform.localScale;
                Matrix4x4 scaleFix = Matrix4x4.Scale(new Vector3(
                    SafeInverse(scale.x), SafeInverse(scale.y), SafeInverse(scale.z)));
                Matrix4x4 toWorld = smr.transform.localToWorldMatrix * scaleFix;
                Vector3[] vertices = probe.vertices;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float y = toWorld.MultiplyPoint3x4(vertices[i]).y;
                    if (y < lowest) lowest = y;
                }
            }
            UnityEngine.Object.DestroyImmediate(probe);
            return lowest;
        }

        static float SafeInverse(float value)
        {
            return Mathf.Abs(value) < 0.0001f ? 1f : 1f / value;
        }

        static void StepFrames(int count)
        {
            for (int i = 0; i < count; i++)
                EditorApplication.Step();
        }

        static void Check(
            bool pass,
            string label,
            StringBuilder log,
            ref int checks,
            ref int failures)
        {
            checks++;
            if (!pass) failures++;
            log.AppendLine((pass ? "PASS " : "FAIL ") + label);
        }
    }
}
