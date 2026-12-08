using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 轻量级道具实体与特效对象池（零外部依赖，适配 Unity 2022.3 LTS）。
    /// 复用投掷物、布置陷阱与范围扩散视觉环，避免频繁 Instantiate / Destroy 造成 GC 抖动。
    /// </summary>
    public class ItemEntityPool
    {
        readonly Transform root;
        readonly Dictionary<string, Stack<ItemEntity>> idleByKey = new Dictionary<string, Stack<ItemEntity>>();
        readonly List<ItemEntity> activeEntities = new List<ItemEntity>();
        readonly Stack<GameObject> idlePulseRings = new Stack<GameObject>();
        readonly List<ActivePulse> activePulses = new List<ActivePulse>();

        struct ActivePulse
        {
            public GameObject go;
            public Material mat;
            public float elapsed;
            public float duration;
            public float targetRadius;
            public Color baseColor;
        }

        public int ActiveEntityCount => activeEntities.Count;

        public ItemEntityPool(Transform poolRoot)
        {
            root = poolRoot;
        }

        public ItemEntity AcquireEntity(ItemDefinition def, Vector3 position, Quaternion rotation)
        {
            string key = def != null ? def.itemId : "_default";
            ItemEntity entity = null;

            if (idleByKey.TryGetValue(key, out Stack<ItemEntity> stack))
            {
                while (stack.Count > 0 && entity == null)
                    entity = stack.Pop();
            }

            if (entity == null)
                entity = CreateEntityInstance(def, key);

            entity.transform.SetParent(null, false);
            entity.transform.SetPositionAndRotation(position, rotation);
            entity.gameObject.SetActive(true);
            entity.ResetForReuse(key, this);

            if (!activeEntities.Contains(entity))
                activeEntities.Add(entity);

            return entity;
        }

        public void ReleaseEntity(ItemEntity entity)
        {
            if (entity == null)
                return;

            activeEntities.Remove(entity);
            entity.OnReleasedToPool();
            entity.gameObject.SetActive(false);

            if (root != null)
                entity.transform.SetParent(root, false);

            string key = string.IsNullOrEmpty(entity.PoolKey) ? "_default" : entity.PoolKey;
            if (!idleByKey.TryGetValue(key, out Stack<ItemEntity> stack))
            {
                stack = new Stack<ItemEntity>();
                idleByKey[key] = stack;
            }

            if (!stack.Contains(entity))
                stack.Push(entity);
        }

        /// <summary>
        /// 播放一个可复用的地面扩散波环（声音波纹 / 强光脉冲 / 触电范围可视化）。
        /// </summary>
        public void SpawnPulse(Vector3 position, float targetRadius, Color color, float duration = 0.55f)
        {
            GameObject ring = null;
            while (idlePulseRings.Count > 0 && ring == null)
                ring = idlePulseRings.Pop();

            if (ring == null)
            {
                ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "ItemEffectPulse";
                Collider col = ring.GetComponent<Collider>();
                if (col != null)
                    Object.Destroy(col);
                Renderer r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader == null)
                        shader = Shader.Find("Standard");
                    r.sharedMaterial = new Material(shader);
                }
            }

            ring.transform.SetParent(null, false);
            ring.transform.position = new Vector3(position.x, position.y + 0.04f, position.z);
            ring.transform.localScale = new Vector3(0.25f, 0.012f, 0.25f);
            ring.SetActive(true);

            Material mat = ring.GetComponent<Renderer>() != null ? ring.GetComponent<Renderer>().sharedMaterial : null;
            if (mat != null)
                mat.color = new Color(color.r, color.g, color.b, 0.55f);

            activePulses.Add(new ActivePulse
            {
                go = ring,
                mat = mat,
                elapsed = 0f,
                duration = Mathf.Max(0.15f, duration),
                targetRadius = Mathf.Max(0.5f, targetRadius),
                baseColor = color
            });
        }

        /// <summary>
        /// 每帧由 ItemSystemController.Update 驱动脉冲动画与回收。
        /// </summary>
        public void TickPulses(float deltaTime)
        {
            for (int i = activePulses.Count - 1; i >= 0; i--)
            {
                ActivePulse p = activePulses[i];
                if (p.go == null)
                {
                    activePulses.RemoveAt(i);
                    continue;
                }

                p.elapsed += deltaTime;
                float u = Mathf.Clamp01(p.elapsed / p.duration);
                float diameter = Mathf.Lerp(0.35f, p.targetRadius * 2f, u);
                p.go.transform.localScale = new Vector3(diameter, 0.012f, diameter);

                if (p.mat != null)
                    p.mat.color = new Color(p.baseColor.r, p.baseColor.g, p.baseColor.b, Mathf.Lerp(0.55f, 0f, u));

                if (u >= 1f)
                {
                    p.go.SetActive(false);
                    if (root != null)
                        p.go.transform.SetParent(root, false);
                    idlePulseRings.Push(p.go);
                    activePulses.RemoveAt(i);
                }
                else
                {
                    activePulses[i] = p;
                }
            }
        }

        /// <summary>
        /// 重开关卡时一键回收所有在场实体与特效。
        /// </summary>
        public void ReleaseAll()
        {
            for (int i = activeEntities.Count - 1; i >= 0; i--)
            {
                if (activeEntities[i] != null)
                    ReleaseEntity(activeEntities[i]);
            }
            activeEntities.Clear();

            for (int i = activePulses.Count - 1; i >= 0; i--)
            {
                ActivePulse p = activePulses[i];
                if (p.go != null)
                {
                    p.go.SetActive(false);
                    if (root != null)
                        p.go.transform.SetParent(root, false);
                    idlePulseRings.Push(p.go);
                }
            }
            activePulses.Clear();
        }

        ItemEntity CreateEntityInstance(ItemDefinition def, string key)
        {
            GameObject go;
            if (def != null && def.entityPrefab != null)
            {
                go = Object.Instantiate(def.entityPrefab);
                go.name = "ItemEntity_" + key;
            }
            else
            {
                bool isTrap = def != null && def.usageType == ItemUsageType.Placeable;
                go = GameObject.CreatePrimitive(isTrap ? PrimitiveType.Cube : PrimitiveType.Sphere);
                go.name = "ItemEntity_" + key;
                go.transform.localScale = isTrap
                    ? new Vector3(0.34f, 0.12f, 0.22f)
                    : Vector3.one * 0.18f;

                Collider primitiveCol = go.GetComponent<Collider>();
                if (primitiveCol != null)
                    Object.Destroy(primitiveCol);

                Renderer r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    Material mat = new Material(Shader.Find("Standard"));
                    mat.color = def != null ? def.tintColor : new Color(0.95f, 0.72f, 0.2f);
                    r.sharedMaterial = mat;
                }

                // 布置类陷阱自带一个地面的判定范围光圈指示器
                if (isTrap)
                {
                    GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    halo.name = "RangeHalo";
                    halo.transform.SetParent(go.transform, false);
                    halo.transform.localPosition = new Vector3(0f, -0.45f, 0f);
                    Collider hc = halo.GetComponent<Collider>();
                    if (hc != null)
                        Object.Destroy(hc);
                    Renderer hr = halo.GetComponent<Renderer>();
                    if (hr != null)
                    {
                        Shader shader = Shader.Find("Sprites/Default");
                        if (shader == null)
                            shader = Shader.Find("Standard");
                        Material hmat = new Material(shader);
                        Color c = def.tintColor;
                        hmat.color = new Color(c.r, c.g, c.b, 0.22f);
                        hr.sharedMaterial = hmat;
                    }
                }
            }

            // 放到 Ignore Raycast 层避免挡住敌人或玩家视线检测
            go.layer = 2;

            ItemEntity entity = go.GetComponent<ItemEntity>();
            if (entity == null)
                entity = go.AddComponent<ItemEntity>();

            return entity;
        }
    }
}
