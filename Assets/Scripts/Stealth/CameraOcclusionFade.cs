using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealthPrototype
{
    /// <summary>
    /// 摄像机与玩家之间被墙/障碍挡住时，把挡视线的 Renderer 临时半透明，避免遮住角色。
    /// 挂在主相机上；目标由 StealthFollowCamera / OfficeSession 同步。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Camera Occlusion Fade")]
    public class CameraOcclusionFade : MonoBehaviour
    {
        public Transform target;
        [Tooltip("检测遮挡用的层；默认 Obstacle + Default")]
        public LayerMask occluderMask;
        public float lookHeight = 1.05f;
        [Tooltip("球扫半径，略粗一点能扫到薄墙")]
        public float castRadius = 0.28f;
        [Range(0.05f, 1f)]
        public float fadeAlpha = 0.3f;
        [Tooltip("命中法线接近竖直的地面不透明化")]
        public float ignoreGroundNormalY = 0.65f;

        readonly RaycastHit[] hitBuffer = new RaycastHit[24];
        readonly HashSet<Renderer> wanted = new HashSet<Renderer>();
        readonly Dictionary<Renderer, FadeState> faded = new Dictionary<Renderer, FadeState>();
        readonly List<Renderer> toRestore = new List<Renderer>();

        struct FadeState
        {
            public Material[] sharedOriginal;
            public Material[] instances;
        }

        void Awake()
        {
            if (occluderMask.value == 0)
                occluderMask = LayerMask.GetMask(StealthLayers.Obstacle, "Default");
        }

        /// <summary>由 StealthFollowCamera 在摆好机位后调用，保证用的是本帧相机位置。</summary>
        public void Refresh()
        {
            if (target == null)
            {
                RestoreAll();
                return;
            }

            Vector3 focus = target.position + Vector3.up * lookHeight;
            Vector3 origin = transform.position;
            Vector3 to = focus - origin;
            float dist = to.magnitude;
            if (dist < 0.05f)
            {
                RestoreAll();
                return;
            }

            Vector3 dir = to / dist;
            // 略缩短，避免打到玩家身上的碰撞
            float castDist = Mathf.Max(0.05f, dist - 0.35f);

            wanted.Clear();
            int count = Physics.SphereCastNonAlloc(
                origin, castRadius, dir, hitBuffer, castDist, occluderMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hitBuffer[i];
                if (hit.collider == null)
                    continue;
                if (hit.normal.y >= ignoreGroundNormalY)
                    continue;
                if (target != null && hit.transform.IsChildOf(target))
                    continue;

                // 优先只淡化命中物体自身，避免整组子网格一起淡
                Renderer self = hit.collider.GetComponent<Renderer>();
                if (self != null)
                    wanted.Add(self);
                else
                {
                    Renderer[] renderers = hit.collider.GetComponentsInChildren<Renderer>();
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        if (renderers[r] != null)
                            wanted.Add(renderers[r]);
                    }
                }

                Renderer[] onGo = hit.collider.GetComponents<Renderer>();
                for (int r = 0; r < onGo.Length; r++)
                {
                    if (onGo[r] != null)
                        wanted.Add(onGo[r]);
                }
            }

            toRestore.Clear();
            foreach (var kv in faded)
            {
                if (!wanted.Contains(kv.Key))
                    toRestore.Add(kv.Key);
            }

            for (int i = 0; i < toRestore.Count; i++)
                Restore(toRestore[i]);

            foreach (Renderer r in wanted)
            {
                if (r == null || !r.enabled)
                    continue;
                if (!faded.ContainsKey(r))
                    Fade(r);
            }
        }

        void OnDisable()
        {
            RestoreAll();
        }

        void OnDestroy()
        {
            RestoreAll();
        }

        void Fade(Renderer renderer)
        {
            Material[] shared = renderer.sharedMaterials;
            if (shared == null || shared.Length == 0)
                return;

            Material[] instances = new Material[shared.Length];
            for (int i = 0; i < shared.Length; i++)
            {
                Material src = shared[i];
                if (src == null)
                {
                    instances[i] = null;
                    continue;
                }

                Material inst = new Material(src);
                inst.name = src.name + " (OcclusionFade)";
                inst.hideFlags = HideFlags.HideAndDontSave;
                ApplyFadeSettings(inst, fadeAlpha);
                instances[i] = inst;
            }

            faded[renderer] = new FadeState
            {
                sharedOriginal = shared,
                instances = instances
            };
            renderer.materials = instances;
        }

        void Restore(Renderer renderer)
        {
            if (renderer == null)
            {
                faded.Remove(renderer);
                return;
            }

            if (!faded.TryGetValue(renderer, out FadeState state))
                return;

            if (state.sharedOriginal != null)
                renderer.sharedMaterials = state.sharedOriginal;

            if (state.instances != null)
            {
                for (int i = 0; i < state.instances.Length; i++)
                {
                    if (state.instances[i] != null)
                        Destroy(state.instances[i]);
                }
            }

            faded.Remove(renderer);
        }

        void RestoreAll()
        {
            toRestore.Clear();
            foreach (var kv in faded)
                toRestore.Add(kv.Key);
            for (int i = 0; i < toRestore.Count; i++)
                Restore(toRestore[i]);
            wanted.Clear();
        }

        static void ApplyFadeSettings(Material mat, float alpha)
        {
            if (mat.HasProperty("_Mode"))
            {
                // Built-in Standard：Fade
                mat.SetFloat("_Mode", 2f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent;
                if (mat.HasProperty("_Surface"))
                    mat.SetFloat("_Surface", 1f);
            }

            if (mat.HasProperty("_Color"))
            {
                Color c = mat.GetColor("_Color");
                c.a = alpha;
                mat.SetColor("_Color", c);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = alpha;
                mat.SetColor("_BaseColor", c);
            }
        }
    }
}
