using StealthPrototype;
using UnityEditor;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 敌人视野外观实时调节窗口（Tools/Stealth Prototype/敌人视野颜色与透明度设置）。
    /// 支持在编辑模式与 Play Mode 下统一修改当前场景所有敌人的视野颜色、透明度、描边、名字与掩体射线显示，
    /// 并可一键写入 EnemyType1 / EnemyType2 Prefab 与 Profile 资产持久化保存。
    /// </summary>
    public class EnemyVisionInspectorWindow : EditorWindow
    {
        const string Type1ProfilePath = "Assets/Settings/Enemies/EnemyType1.asset";
        const string Type2ProfilePath = "Assets/Settings/Enemies/EnemyType2.asset";
        const string Type1PrefabPath = "Assets/Prefabs/Enemies/EnemyType1.prefab";
        const string Type2PrefabPath = "Assets/Prefabs/Enemies/EnemyType2.prefab";

        Color visionColor = new Color(1f, 0.82f, 0.15f, 1f);
        float visionAlpha = 0.35f;

        Color hearingColor = new Color(0.4f, 0.85f, 1f, 1f);
        float hearingAlpha = 0.30f;

        bool showSenseRange = true;
        bool showSenseOutline = false;
        bool showNameplate = false;
        bool showSightRay = false;
        bool clipVisionConeByCover = true;
        bool liveApply = true;

        [MenuItem("Tools/Stealth Prototype/敌人视野颜色与透明度设置", false, 45)]
        public static void Open()
        {
            var win = GetWindow<EnemyVisionInspectorWindow>("敌人视野外观设置");
            win.minSize = new Vector2(340f, 340f);
            win.LoadFromSceneOrAssets();
            win.Show();
        }

        void OnEnable()
        {
            LoadFromSceneOrAssets();
        }

        void LoadFromSceneOrAssets()
        {
            EnemyAgent[] agents = FindObjectsOfType<EnemyAgent>(true);
            bool gotVision = false;
            bool gotHearing = false;

            for (int i = 0; i < agents.Length; i++)
            {
                EnemyAgent a = agents[i];
                if (a == null || a.profile == null)
                    continue;
                if (a.profile.sense == EnemySenseKind.Vision && !gotVision)
                {
                    visionColor = a.visionRangeColor;
                    visionAlpha = a.visionRangeAlpha;
                    showSenseRange = a.showSenseRange;
                    showSenseOutline = a.showSenseOutline;
                    showNameplate = a.showNameplate;
                    showSightRay = a.showSightRay;
                    clipVisionConeByCover = a.clipVisionConeByCover;
                    gotVision = true;
                }
                else if (a.profile.sense == EnemySenseKind.Hearing && !gotHearing)
                {
                    hearingColor = a.visionRangeColor;
                    hearingAlpha = a.visionRangeAlpha;
                    gotHearing = true;
                }
            }

            if (!gotVision)
            {
                EnemyProfile p2 = AssetDatabase.LoadAssetAtPath<EnemyProfile>(Type2ProfilePath);
                if (p2 != null)
                {
                    visionColor = p2.visionRangeColor;
                    visionAlpha = p2.visionRangeAlpha;
                }
            }

            if (!gotHearing)
            {
                EnemyProfile p1 = AssetDatabase.LoadAssetAtPath<EnemyProfile>(Type1ProfilePath);
                if (p1 != null)
                {
                    hearingColor = p1.visionRangeColor;
                    hearingAlpha = p1.visionRangeAlpha;
                }
            }
        }

        void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.HelpBox(
                "修改下方颜色与透明度会实时同步到当前场景中的全部敌人（也可直接选中单个敌人，在 Inspector 的 EnemyAgent 组件里单独微调）。",
                MessageType.Info);

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("视觉型敌人（巡逻员视锥）", EditorStyles.boldLabel);
            visionColor = EditorGUILayout.ColorField("视野范围颜色", visionColor);
            visionAlpha = EditorGUILayout.Slider("视野范围透明度", visionAlpha, 0f, 1f);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("听觉型敌人（听觉哨卫圆圈）", EditorStyles.boldLabel);
            hearingColor = EditorGUILayout.ColorField("听觉范围颜色", hearingColor);
            hearingAlpha = EditorGUILayout.Slider("听觉范围透明度", hearingAlpha, 0f, 1f);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("显示与掩体射线选项", EditorStyles.boldLabel);
            showSenseRange = EditorGUILayout.Toggle("显示视野/听觉填充区域", showSenseRange);
            showSenseOutline = EditorGUILayout.Toggle("显示外描线边框", showSenseOutline);
            showNameplate = EditorGUILayout.Toggle("显示头顶敌人名字", showNameplate);
            clipVisionConeByCover = EditorGUILayout.Toggle("按掩体实时裁剪视野扇形", clipVisionConeByCover);
            showSightRay = EditorGUILayout.Toggle("在游戏画面显示眼部检测射线", showSightRay);

            EditorGUILayout.Space(6f);
            liveApply = EditorGUILayout.Toggle("拖动滑条时实时应用到当前场景", liveApply);

            if (EditorGUI.EndChangeCheck() && liveApply)
                ApplyToActiveScene();

            EditorGUILayout.Space(10f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("应用到当前场景敌人", GUILayout.Height(28f)))
                    ApplyToActiveScene();

                if (GUILayout.Button("从当前场景刷新", GUILayout.Height(28f)))
                    LoadFromSceneOrAssets();
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (GUILayout.Button("保存到 Enemy Prefab 与 Profile（跨场景生效）", GUILayout.Height(30f)))
                    SaveToPrefabsAndProfiles();
            }
        }

        void ApplyToActiveScene()
        {
            EnemyAgent[] agents = FindObjectsOfType<EnemyAgent>(true);
            for (int i = 0; i < agents.Length; i++)
            {
                EnemyAgent a = agents[i];
                if (a == null)
                    continue;
                Undo.RecordObject(a, "Modify Enemy Vision Appearance");
                ApplyToAgent(a);
                if (!EditorApplication.isPlaying)
                    EditorUtility.SetDirty(a);
            }
            SceneView.RepaintAll();
        }

        void ApplyToAgent(EnemyAgent a)
        {
            bool hearing = a.profile != null && a.profile.sense == EnemySenseKind.Hearing;
            a.useProfileVisionColor = false;
            a.visionRangeColor = hearing ? hearingColor : visionColor;
            a.visionRangeAlpha = hearing ? hearingAlpha : visionAlpha;
            a.showSenseRange = showSenseRange;
            a.showSenseOutline = showSenseOutline;
            a.showNameplate = showNameplate;
            a.showSightRay = showSightRay;
            a.clipVisionConeByCover = clipVisionConeByCover;
        }

        void SaveToPrefabsAndProfiles()
        {
            SaveProfile(Type1ProfilePath, hearingColor, hearingAlpha);
            SaveProfile(Type2ProfilePath, visionColor, visionAlpha);
            SavePrefab(Type1PrefabPath);
            SavePrefab(Type2PrefabPath);
            ApplyToActiveScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyVision] 已保存敌人视野颜色与透明度到 Prefab 和 Profile。");
        }

        static void SaveProfile(string path, Color col, float alpha)
        {
            EnemyProfile profile = AssetDatabase.LoadAssetAtPath<EnemyProfile>(path);
            if (profile == null)
                return;
            Undo.RecordObject(profile, "Save EnemyProfile Vision Color");
            profile.visionRangeColor = col;
            profile.visionRangeAlpha = alpha;
            EditorUtility.SetDirty(profile);
        }

        void SavePrefab(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                EnemyAgent agent = root.GetComponent<EnemyAgent>();
                if (agent != null)
                {
                    ApplyToAgent(agent);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
