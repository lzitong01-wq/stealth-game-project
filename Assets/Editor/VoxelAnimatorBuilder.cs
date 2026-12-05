using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 按 Mazina_X6D 提供的 AnimatorStateMachine.json 生成 AnimatorController。
    ///
    /// 结构：4 层
    ///   Base    —— Walk/Sprint/Crouch/CrouchWalk/StandUp，默认 Walk
    ///   Action  —— Empty ↔ Throw/CrouchThrow（Override）
    ///   Hit     —— Empty ↔ Hit/CrouchHit（Override）
    ///   Death   —— Empty → HitDeath/CrouchHitDeath，播完不回 Empty（Override，保持倒地末帧）
    ///
    /// 用代码生成而不是手连：过渡条件有 4 个一组（Sprint && Speed>0.1 && !Crouch && !Dead），
    /// 手连 12 条容易漏条件，生成后可直接复现。
    /// </summary>
    public static class VoxelAnimatorBuilder
    {
        const string Root = "Assets/Art/UnityPackage";
        const string AnimDir = Root + "/Animations";
        public const string ControllerPath = Root + "/VoxelCharacter_Animator.controller";

        [MenuItem("Tools/Voxel/2. 生成 AnimatorController", false, 101)]
        public static void Run()
        {
            var clips = LoadClips();
            if (clips.Count == 0)
            {
                Debug.LogError($"[Voxel] {AnimDir} 下没有找到动画片段");
                return;
            }

            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            AddParams(ctrl);

            // ---------- Base 层 ----------
            var baseLayer = ctrl.layers[0];
            baseLayer.name = "Base";
            var baseSm = baseLayer.stateMachine;

            // Idle 是「用 Walk 片段但状态自身 speed=0」的静止姿态。
            // 包里没有独立 Idle，而用 animator.speed=0 去冻整个 Animator 会把状态机一起冻住
            // （参数怎么设都不过渡，实测卡死在 Walk）。只把 State.speed 设 0 才是对的：
            // 这个状态静止，但状态机仍在运行，能正常切走。
            var idle = State(baseSm, "Idle", clips, true, -280, 0);
            if (clips.TryGetValue("Walk", out var walkClip))
            {
                idle.motion = walkClip;
                idle.speed = 0f;
                idle.cycleOffset = 0.5f;   // 停在半周期，双腿并拢看着像站立
            }

            var walk = State(baseSm, "Walk", clips, true, 0, 0);
            var sprint = State(baseSm, "Sprint", clips, true, 260, -90);
            var crouch = State(baseSm, "Crouch", clips, true, 260, 90);
            var crouchWalk = State(baseSm, "CrouchWalk", clips, true, 520, 90);
            var standUp = State(baseSm, "StandUp", clips, false, 0, 200);
            baseSm.defaultState = idle;

            // Idle ↔ Walk
            Trans(idle, walk, 0.10f, C("Greater", 0.1f, "Speed"), C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(walk, idle, 0.10f, C("Less", 0.1f, "Speed"), C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));

            // Walk → Sprint：站立移动时按 Shift
            Trans(walk, sprint, 0.10f, C("If", 0, "Sprint"), C("Greater", 0.1f, "Speed"),
                  C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            // Sprint → Walk
            Trans(sprint, walk, 0.10f, C("IfNot", 0, "Sprint"), C("IfNot", 0, "Dead"));
            // Walk → CrouchWalk / Crouch
            Trans(walk, crouchWalk, 0.15f, C("If", 0, "Crouch"), C("Greater", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            Trans(walk, crouch, 0.15f, C("If", 0, "Crouch"), C("Less", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            // Idle → 蹲姿（站着不动按蹲）
            Trans(idle, crouch, 0.15f, C("If", 0, "Crouch"), C("Less", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            Trans(idle, crouchWalk, 0.15f, C("If", 0, "Crouch"), C("Greater", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            // Sprint → CrouchWalk
            Trans(sprint, crouchWalk, 0.15f, C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));
            // 蹲姿内切换
            Trans(crouch, crouchWalk, 0.10f, C("Greater", 0.1f, "Speed"), C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(crouchWalk, crouch, 0.10f, C("Less", 0.1f, "Speed"), C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));
            // 起身
            Trans(crouch, standUp, 0.05f, C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(crouchWalk, standUp, 0.05f, C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            // StandUp 出口（有 Exit Time）
            Trans(standUp, walk, 0.10f, true, 0.9f, C("Greater", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            Trans(standUp, idle, 0.10f, true, 0.9f, C("Less", 0.1f, "Speed"), C("IfNot", 0, "Dead"));
            Trans(standUp, crouch, 0.10f, C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));

            // ---------- Action 层（投掷）----------
            var action = AddOverrideLayer(ctrl, "Action", out var actionSm);
            var empty = actionSm.AddState("Empty", new Vector3(0, 0, 0));
            var throwState = State(actionSm, "Throw", clips, false, 260, -60);
            var crouchThrow = State(actionSm, "CrouchThrow", clips, false, 260, 60);
            actionSm.defaultState = empty;
            Trans(empty, throwState, 0.05f, C("If", 0, "Throw"), C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(empty, crouchThrow, 0.05f, C("If", 0, "Throw"), C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(throwState, empty, 0.10f, true, 0.95f);
            Trans(crouchThrow, empty, 0.10f, true, 0.95f);

            // ---------- Hit 层 ----------
            var hitLayer = AddOverrideLayer(ctrl, "Hit", out var hitSm);
            var hitEmpty = hitSm.AddState("Empty", new Vector3(0, 0, 0));
            var hitState = State(hitSm, "Hit", clips, false, 260, -60);
            var crouchHit = State(hitSm, "CrouchHit", clips, false, 260, 60);
            hitSm.defaultState = hitEmpty;
            Trans(hitEmpty, hitState, 0.05f, C("If", 0, "Hit"), C("IfNot", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(hitEmpty, crouchHit, 0.05f, C("If", 0, "Hit"), C("If", 0, "Crouch"), C("IfNot", 0, "Dead"));
            Trans(hitState, hitEmpty, 0.10f, true, 0.9f);
            Trans(crouchHit, hitEmpty, 0.10f, true, 0.9f);

            // ---------- Death 层（播完保持末帧，不回 Empty）----------
            var deathLayer = AddOverrideLayer(ctrl, "Death", out var deathSm);
            var deathEmpty = deathSm.AddState("Empty", new Vector3(0, 0, 0));
            var hitDeath = State(deathSm, "HitDeath", clips, false, 260, -60);
            var crouchHitDeath = State(deathSm, "CrouchHitDeath", clips, false, 260, 60);
            deathSm.defaultState = deathEmpty;
            Trans(deathEmpty, hitDeath, 0.05f, C("If", 0, "Dead"), C("IfNot", 0, "Crouch"));
            Trans(deathEmpty, crouchHitDeath, 0.05f, C("If", 0, "Dead"), C("If", 0, "Crouch"));

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Voxel] AnimatorController 已生成：{ControllerPath}（4 层 / 6 参数 / 12 过渡）");
        }

        // ---------------- 工具方法 ----------------

        static void AddParams(AnimatorController ctrl)
        {
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Sprint", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        }

        static AnimatorControllerLayer AddOverrideLayer(AnimatorController ctrl, string name,
                                                        out AnimatorStateMachine sm)
        {
            ctrl.AddLayer(name);
            var layers = ctrl.layers;
            var layer = layers[layers.Length - 1];
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            layer.defaultWeight = 1f;
            layers[layers.Length - 1] = layer;
            ctrl.layers = layers;
            sm = layer.stateMachine;
            return layer;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name,
                                   Dictionary<string, AnimationClip> clips, bool loop,
                                   float x, float y)
        {
            var st = sm.AddState(name, new Vector3(x, y, 0));
            if (clips.TryGetValue(name, out var clip))
            {
                st.motion = clip;
                st.writeDefaultValues = true;
                st.speed = 1f;
                // 循环由 clip 的 loopTime 决定（VoxelCharacterSetup 里已设）
            }
            else
            {
                Debug.LogWarning($"[Voxel] 缺少动画片段：{name}");
            }
            return st;
        }

        struct Cond { public AnimatorConditionMode mode; public float threshold; public string param; }

        static Cond C(string mode, float threshold, string param)
        {
            AnimatorConditionMode m;
            switch (mode)
            {
                case "If": m = AnimatorConditionMode.If; break;
                case "IfNot": m = AnimatorConditionMode.IfNot; break;
                case "Greater": m = AnimatorConditionMode.Greater; break;
                case "Less": m = AnimatorConditionMode.Less; break;
                case "Equals": m = AnimatorConditionMode.Equals; break;
                case "NotEqual": m = AnimatorConditionMode.NotEqual; break;
                default: m = AnimatorConditionMode.If; break;
            }
            return new Cond { mode = m, threshold = threshold, param = param };
        }

        static void Trans(AnimatorState from, AnimatorState to, float duration, params Cond[] conds)
        {
            Trans(from, to, duration, false, 0f, conds);
        }

        static void Trans(AnimatorState from, AnimatorState to, float duration,
                          bool exitTime, float exitThreshold, params Cond[] conds)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = exitTime;
            t.exitTime = exitTime ? exitThreshold : 0f;
            t.duration = duration;
            t.hasFixedDuration = true;
            for (int i = 0; i < conds.Length; i++)
                t.AddCondition(conds[i].mode, conds[i].threshold, conds[i].param);
        }

        static Dictionary<string, AnimationClip> LoadClips()
        {
            var map = new Dictionary<string, AnimationClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { AnimDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__"))
                        map[c.name] = c;
                }
            }
            return map;
        }
    }
}
