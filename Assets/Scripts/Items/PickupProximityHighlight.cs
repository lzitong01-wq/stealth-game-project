using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 玩家靠近可拾取道具时，用外扩轮廓做边缘高亮。
    /// 挂在 ItemPickupProp / StoryPickup 同物体上即可。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Pickup Proximity Highlight")]
    public class PickupProximityHighlight : MonoBehaviour
    {
        [Tooltip("进入该距离后开始高亮；默认略大于 OfficeSession.InteractRange")]
        public float highlightRange = 2.4f;
        public Color outlineColor = new Color(1f, 0.88f, 0.25f, 1f);
        [Tooltip("物体空间外扩宽度；大比例缩放过的模型可略调小")]
        public float outlineWidth = 0.03f;

        PrototypePlayerController player;
        Material outlineMaterial;
        Renderer[] renderers;
        Material[][] baseMaterials;
        bool highlighted;
        bool cached;

        void Awake()
        {
            EnsureMaterial();
            CacheRenderers();
        }

        void OnEnable()
        {
            highlighted = false;
        }

        void OnDisable()
        {
            SetHighlighted(false);
        }

        void OnDestroy()
        {
            if (outlineMaterial != null)
                Destroy(outlineMaterial);
        }

        void LateUpdate()
        {
            if (!cached)
                CacheRenderers();

            bool want = ShouldHighlight();
            if (want != highlighted)
                SetHighlighted(want);
        }

        bool ShouldHighlight()
        {
            if (!IsPickupAvailable())
                return false;

            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
            if (player == null || player.IsDead)
                return false;

            float range = highlightRange > 0.01f ? highlightRange : OfficeSession.InteractRange;
            float distance = OfficeSession.InteractDistance(player.transform.position, this);
            return distance <= range;
        }

        bool IsPickupAvailable()
        {
            ItemPickupProp item = GetComponent<ItemPickupProp>();
            if (item != null)
                return item.CanUse(null);

            StoryPickup story = GetComponent<StoryPickup>();
            if (story != null)
                return story.CanUse(null);

            StoryNpc npc = GetComponent<StoryNpc>();
            if (npc != null)
                return npc.CanUse(null);

            // 门：未打开时接近高亮（白边）
            OfficeDoor door = GetComponent<OfficeDoor>();
            if (door != null)
                return !door.IsOpen;

            // 关卡出口 / 电梯门：可进入时高亮
            LevelTransitionPoint levelExit = GetComponent<LevelTransitionPoint>();
            if (levelExit != null)
                return levelExit.CanUse(null);

            OfficeProp prop = GetComponent<OfficeProp>();
            if (prop != null && prop.kind == OfficeProp.Kind.Door)
                return prop.door != null && !prop.door.IsOpen;
            if (prop != null && prop.kind == OfficeProp.Kind.LevelExit)
                return prop.levelExit != null && prop.levelExit.CanUse(null);
            if (prop != null
                && (prop.kind == OfficeProp.Kind.Key
                    || prop.kind == OfficeProp.Kind.Bait
                    || prop.kind == OfficeProp.Kind.Talisman
                    || prop.kind == OfficeProp.Kind.Record))
                return prop.CanUse(null);

            return isActiveAndEnabled;
        }

        void EnsureMaterial()
        {
            if (outlineMaterial != null)
                return;

            Shader shader = Shader.Find("Stealth/PickupOutline");
            if (shader == null)
            {
                Debug.LogWarning("[PickupHighlight] 找不到 Shader Stealth/PickupOutline", this);
                return;
            }

            outlineMaterial = new Material(shader);
            outlineMaterial.name = "PickupOutline (Instance)";
            outlineMaterial.hideFlags = HideFlags.HideAndDontSave;
            ApplyOutlineParams();
        }

        void ApplyOutlineParams()
        {
            if (outlineMaterial == null)
                return;
            outlineMaterial.SetColor("_OutlineColor", outlineColor);
            // 按平均缩放归一，避免 scale=8 时描边过粗
            float s = (Mathf.Abs(transform.lossyScale.x)
                       + Mathf.Abs(transform.lossyScale.y)
                       + Mathf.Abs(transform.lossyScale.z)) / 3f;
            if (s < 0.001f)
                s = 1f;
            outlineMaterial.SetFloat("_OutlineWidth", outlineWidth / s);
        }

        void CacheRenderers()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            baseMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                    continue;
                Material[] shared = renderers[i].sharedMaterials;
                baseMaterials[i] = new Material[shared.Length];
                for (int m = 0; m < shared.Length; m++)
                    baseMaterials[i][m] = shared[m];
            }

            cached = true;
        }

        void SetHighlighted(bool on)
        {
            highlighted = on;
            if (renderers == null || outlineMaterial == null)
                return;

            ApplyOutlineParams();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || baseMaterials[i] == null)
                    continue;

                if (!on)
                {
                    r.sharedMaterials = baseMaterials[i];
                    continue;
                }

                Material[] withOutline = new Material[baseMaterials[i].Length + 1];
                for (int m = 0; m < baseMaterials[i].Length; m++)
                    withOutline[m] = baseMaterials[i][m];
                withOutline[withOutline.Length - 1] = outlineMaterial;
                r.sharedMaterials = withOutline;
            }
        }
    }
}
