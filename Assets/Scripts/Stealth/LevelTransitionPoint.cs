using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 交互进入下一关。挂到任意物体上，进交互范围按 E 即可。
    /// 场景名须出现在 File → Build Settings 列表中（不含 .unity）。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Level Transition Point")]
    public class LevelTransitionPoint : MonoBehaviour, IOfficeInteractable
    {
        [Tooltip("靠近时 HUD / 提示文案")]
        public string promptLabel = "进入下一关";
        [Tooltip("Build Settings 中的场景名，例如 level2、Level1Team")]
        public string nextSceneName = "level2";
        [Tooltip("勾选后需 OfficeSession.HasRecord 才可进入（沿用行政处撤离条件）")]
        public bool requireRecord;
        public float fadeOutSeconds = 0.45f;
        public Color fadeColor = Color.black;

        bool used;

        public string Prompt => used || LevelTransition.IsLoading ? "" : promptLabel;

        void Awake()
        {
            EnsureInteractVolume();
            EnsureDoorHighlight();
        }

        void OnEnable()
        {
            EnsureInteractVolume();
            EnsureDoorHighlight();
        }

        void EnsureInteractVolume()
        {
            // 门类 FBX 常未导入 Collider；补触发盒对齐可见网格，便于靠近检测与高亮。
            if (GetComponentInChildren<Collider>() != null)
                return;

            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            bool any = false;
            Bounds bounds = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                    bounds.Encapsulate(renderer.bounds);
            }

            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            if (!any)
            {
                box.center = new Vector3(0f, 1.2f, 0f);
                box.size = new Vector3(2.2f, 2.6f, 1.2f);
                return;
            }

            box.center = transform.InverseTransformPoint(bounds.center);
            Vector3 lossy = transform.lossyScale;
            float sx = Mathf.Max(0.001f, Mathf.Abs(lossy.x));
            float sy = Mathf.Max(0.001f, Mathf.Abs(lossy.y));
            float sz = Mathf.Max(0.001f, Mathf.Abs(lossy.z));
            box.size = new Vector3(
                Mathf.Max(0.5f, bounds.size.x / sx),
                Mathf.Max(0.5f, bounds.size.y / sy),
                Mathf.Max(0.5f, bounds.size.z / sz));
        }

        void EnsureDoorHighlight()
        {
            if (used || LevelTransition.IsLoading)
                return;

            Items.PickupProximityHighlight highlight = GetComponent<Items.PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<Items.PickupProximityHighlight>();
            highlight.outlineColor = Color.white;
            highlight.outlineWidth = 0.025f;
            highlight.highlightRange = OfficeSession.InteractRange + 1.2f;
        }

        public bool CanUse(OfficeSession session)
        {
            if (used || LevelTransition.IsLoading)
                return false;
            return !string.IsNullOrEmpty(nextSceneName);
        }

        public void Use(OfficeSession session)
        {
            if (used || LevelTransition.IsLoading)
                return;

            if (string.IsNullOrEmpty(nextSceneName))
            {
                session?.Say("未配置下一关场景。", 2f);
                return;
            }

            if (requireRecord && (session == null || !session.HasRecord))
            {
                session?.Say("尚未取得异常工位记录。", 2.5f);
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                session?.Say("下一关尚未加入 Build Settings：" + nextSceneName, 3f);
                Debug.LogError("[LevelTransitionPoint] 场景不在 Build Settings：" + nextSceneName, this);
                return;
            }

            used = true;
            session?.Say(promptLabel + "…", 1.2f);
            LevelTransition.GoTo(nextSceneName, fadeOutSeconds, fadeColor);
        }
    }
}
