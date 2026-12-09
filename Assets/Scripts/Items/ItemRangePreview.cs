using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 选中道具时的地面实时作用范围预览（零外部依赖，支持 Play Mode 实时调色与开关）。
    /// 按道具类型自动切换显示样式：
    ///   - 投掷类（诱饵）：抛物线轨迹 + 落点圆形作用范围（遇墙截断）
    ///   - 布置类（漏电插线板）：前方放置点圆圈（压在积水区时高亮提示可触发电水短路）
    ///   - 强光类（应急强光手电）：前方锥形扇区（按障碍层逐射线截断，所见即所照）
    ///   - 暗杀类（工牌符咒）：主角脚下生效半径圈
    ///   - 消耗/侦测类：主角脚下柔和提示圈
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Item Range Preview")]
    public class ItemRangePreview : MonoBehaviour
    {
        public ItemSystemController controller;

        [Header("显示开关")]
        public bool enablePreview = true;
        [Tooltip("精神舒缓贴、巡检卡等作用于自身的道具是否在脚下显示提示圈")]
        public bool showSelfItemRing = true;

        [Header("外观配置（可在 Play Mode 实时调整）")]
        public float groundYOffset = 0.045f;
        [Range(0f, 1f)] public float fillAlpha = 0.20f;
        [Range(0f, 1f)] public float outlineAlpha = 0.88f;
        public float outlineWidth = 0.055f;
        public float arcWidth = 0.045f;

        [Header("配色")]
        [Tooltip("勾选则自动跟随每个道具自身的 tintColor；取消勾选则统一使用 overrideColor")]
        public bool useItemTintColor = true;
        public Color overrideColor = new Color(0.35f, 0.90f, 1f, 1f);
        [Tooltip("漏电插线板对准积水区时的高亮提示色")]
        public Color waterComboColor = new Color(0.15f, 0.95f, 1f, 1f);

        const int CircleSegments = 40;
        const int ConeSegments = 28;
        const int ArcSegments = 20;

        GameObject previewRoot;
        MeshFilter fillFilter;
        MeshRenderer fillRenderer;
        Mesh fillMesh;
        Material fillMaterial;

        LineRenderer outlineLine;
        LineRenderer arcLine;
        Material lineMaterial;

        int obstacleMask;
        bool initialized;

        readonly Vector3[] circleVerts = new Vector3[CircleSegments + 1];
        readonly int[] circleTris = new int[CircleSegments * 3];
        readonly Vector3[] circleOutline = new Vector3[CircleSegments + 1];

        readonly Vector3[] coneVerts = new Vector3[ConeSegments + 2];
        readonly int[] coneTris = new int[ConeSegments * 3];
        readonly Vector3[] coneOutline = new Vector3[ConeSegments + 3];

        readonly Vector3[] arcPoints = new Vector3[ArcSegments + 1];

        void Awake()
        {
            if (controller == null)
                controller = GetComponent<ItemSystemController>();
            obstacleMask = LayerMask.GetMask(StealthLayers.Obstacle);
            EnsureVisuals();
        }

        void OnDisable()
        {
            SetVisible(false, false);
        }

        void OnDestroy()
        {
            if (fillMesh != null) Destroy(fillMesh);
            if (fillMaterial != null) Destroy(fillMaterial);
            if (lineMaterial != null) Destroy(lineMaterial);
            if (previewRoot != null) Destroy(previewRoot);
        }

        void LateUpdate()
        {
            if (!enablePreview || !Application.isPlaying)
            {
                SetVisible(false, false);
                return;
            }

            if (controller == null)
                controller = ItemSystemController.Instance;
            if (controller == null || controller.player == null || controller.Slots == null)
            {
                SetVisible(false, false);
                return;
            }

            PrototypePlayerController player = controller.player;
            if (player.IsDead || player.IsVaulting || controller.HasOpenPopup || controller.IsQteActive)
            {
                SetVisible(false, false);
                return;
            }

            ItemRuntimeSlot slot = controller.GetSlot(controller.SelectedSlot);
            if (slot == null || !slot.CanUse || slot.definition == null)
            {
                SetVisible(false, false);
                return;
            }

            EnsureVisuals();
            UpdatePreviewForItem(player, slot.definition);
        }

        void UpdatePreviewForItem(PrototypePlayerController player, ItemDefinition def)
        {
            Vector3 forward = GetFlatForward(player.transform);
            Color baseColor = useItemTintColor ? def.tintColor : overrideColor;

            switch (def.usageType)
            {
                case ItemUsageType.Throwable:
                    DrawThrowablePreview(player, forward, def, baseColor);
                    break;

                case ItemUsageType.Placeable:
                    DrawPlaceablePreview(player, forward, def, baseColor);
                    break;

                case ItemUsageType.Instant:
                    if (def.effectType == ItemEffectType.Stun)
                        DrawFlashConePreview(player, forward, def, baseColor);
                    else if (def.effectType == ItemEffectType.Backstab)
                        DrawCirclePreview(player.transform.position, Mathf.Max(0.8f, def.effectRadius), baseColor, false);
                    else if (showSelfItemRing)
                        DrawCirclePreview(player.transform.position, 1.4f, baseColor, false);
                    else
                        SetVisible(false, false);
                    break;

                case ItemUsageType.Consumable:
                    if (showSelfItemRing)
                        DrawCirclePreview(player.transform.position, 1.0f, baseColor, false);
                    else
                        SetVisible(false, false);
                    break;

                default:
                    SetVisible(false, false);
                    break;
            }
        }

        // ==================== 1. 投掷类：抛物线 + 落点作用圆 ====================

        void DrawThrowablePreview(PrototypePlayerController player, Vector3 forward, ItemDefinition def, Color color)
        {
            float startHeight = player.IsCrouching ? 0.8f : 1.25f;
            Vector3 startPos = player.transform.position + Vector3.up * startHeight + forward * 0.35f;
            Vector3 targetPos = player.transform.position + forward * def.throwDistance;
            targetPos.y = player.transform.position.y + 0.08f;

            if (obstacleMask != 0 && Physics.Raycast(startPos, forward, out RaycastHit wallHit, def.throwDistance, obstacleMask, QueryTriggerInteraction.Ignore))
                targetPos = wallHit.point - forward * 0.14f;

            if (Physics.Raycast(targetPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 5f, ~0, QueryTriggerInteraction.Ignore))
                targetPos.y = groundHit.point.y;
            else
                targetPos.y = player.transform.position.y;

            // 抛物线轨迹（与 ItemEntity.TickFlight 完全一致）
            float arcH = def.throwArcHeight;
            for (int i = 0; i <= ArcSegments; i++)
            {
                float u = (float)i / ArcSegments;
                Vector3 p = Vector3.Lerp(startPos, targetPos + Vector3.up * groundYOffset, u);
                p.y += Mathf.Sin(u * Mathf.PI) * arcH;
                arcPoints[i] = p;
            }

            arcLine.positionCount = ArcSegments + 1;
            arcLine.SetPositions(arcPoints);
            arcLine.startWidth = arcWidth;
            arcLine.endWidth = arcWidth * 0.65f;

            float radius = Mathf.Max(0.5f, def.effectRadius);
            DrawCirclePreview(targetPos, radius, color, true);
        }

        // ==================== 2. 布置类：前方落点圆 + 积水联动高亮 ====================

        void DrawPlaceablePreview(PrototypePlayerController player, Vector3 forward, ItemDefinition def, Color color)
        {
            Vector3 placePos = player.transform.position + forward * def.placeForwardDistance;
            Vector3 origin = player.transform.position + Vector3.up * 0.6f;

            if (obstacleMask != 0 && Physics.Raycast(origin, forward, out RaycastHit wallHit, def.placeForwardDistance, obstacleMask, QueryTriggerInteraction.Ignore))
                placePos = wallHit.point - forward * 0.25f;

            if (Physics.Raycast(placePos + Vector3.up * 2f, Vector3.down, out RaycastHit groundHit, 4f, ~0, QueryTriggerInteraction.Ignore))
                placePos.y = groundHit.point.y;
            else
                placePos.y = player.transform.position.y;

            float radius = Mathf.Max(0.6f, def.effectRadius);

            // 若漏电插线板对准积水区，自动高亮脉冲提示电水短路联动
            if (def.effectType == ItemEffectType.Paralyze && IsOverWaterZone(placePos, radius))
            {
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 7f);
                color = Color.Lerp(color, waterComboColor, pulse);
            }

            DrawCirclePreview(placePos, radius, color, false);
        }

        // ==================== 3. 强光类：带障碍遮挡截断的前方扇形 ====================

        void DrawFlashConePreview(PrototypePlayerController player, Vector3 forward, ItemDefinition def, Color color)
        {
            Vector3 groundOrigin = new Vector3(player.transform.position.x, player.transform.position.y + groundYOffset, player.transform.position.z);
            Vector3 rayOrigin = player.transform.position + Vector3.up * 1.1f;
            float range = Mathf.Max(1f, def.effectRadius);
            float halfAngle = Mathf.Clamp(def.coneHalfAngle, 5f, 175f);

            coneVerts[0] = groundOrigin;
            coneOutline[0] = groundOrigin;

            for (int i = 0; i <= ConeSegments; i++)
            {
                float t = (float)i / ConeSegments;
                float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
                float dist = range;

                if (obstacleMask != 0 && Physics.Raycast(rayOrigin, dir, out RaycastHit hit, range, obstacleMask, QueryTriggerInteraction.Ignore))
                    dist = Mathf.Max(0.25f, hit.distance - 0.05f);

                Vector3 pt = groundOrigin + dir * dist;
                coneVerts[i + 1] = pt;
                coneOutline[i + 1] = pt;
            }
            coneOutline[ConeSegments + 2] = groundOrigin;

            for (int i = 0; i < ConeSegments; i++)
            {
                int idx = i * 3;
                coneTris[idx] = 0;
                coneTris[idx + 1] = i + 1;
                coneTris[idx + 2] = i + 2;
            }

            fillMesh.Clear();
            fillMesh.vertices = coneVerts;
            fillMesh.triangles = coneTris;
            fillMesh.RecalculateBounds();

            outlineLine.positionCount = ConeSegments + 3;
            outlineLine.SetPositions(coneOutline);

            ApplyColors(color);
            SetVisible(true, false);
        }

        // ==================== 通用地面圆形绘制 ====================

        void DrawCirclePreview(Vector3 centerPos, float radius, Color color, bool showArc)
        {
            Vector3 c = new Vector3(centerPos.x, centerPos.y + groundYOffset, centerPos.z);
            circleVerts[0] = c;

            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = (float)i / CircleSegments * Mathf.PI * 2f;
                Vector3 pt = new Vector3(
                    c.x + Mathf.Cos(angle) * radius,
                    c.y,
                    c.z + Mathf.Sin(angle) * radius);
                circleVerts[i + 1] = pt;
                circleOutline[i] = pt;
            }
            circleOutline[CircleSegments] = circleOutline[0];

            for (int i = 0; i < CircleSegments; i++)
            {
                int idx = i * 3;
                int next = (i + 1) % CircleSegments;
                circleTris[idx] = 0;
                circleTris[idx + 1] = next + 1;
                circleTris[idx + 2] = i + 1;
            }

            fillMesh.Clear();
            fillMesh.vertices = circleVerts;
            fillMesh.triangles = circleTris;
            fillMesh.RecalculateBounds();

            outlineLine.positionCount = CircleSegments + 1;
            outlineLine.SetPositions(circleOutline);

            ApplyColors(color);
            SetVisible(true, showArc);
        }

        // ==================== 辅助与初始化 ====================

        void ApplyColors(Color baseColor)
        {
            if (fillMaterial != null)
                fillMaterial.color = new Color(baseColor.r, baseColor.g, baseColor.b, fillAlpha);

            Color lineCol = new Color(baseColor.r, baseColor.g, baseColor.b, outlineAlpha);
            if (outlineLine != null)
            {
                outlineLine.startWidth = outlineWidth;
                outlineLine.endWidth = outlineWidth;
                outlineLine.startColor = lineCol;
                outlineLine.endColor = lineCol;
            }
            if (arcLine != null)
            {
                arcLine.startColor = lineCol;
                arcLine.endColor = lineCol;
            }
        }

        void SetVisible(bool showArea, bool showArc)
        {
            if (fillRenderer != null)
                fillRenderer.enabled = showArea;
            if (outlineLine != null)
                outlineLine.enabled = showArea;
            if (arcLine != null)
                arcLine.enabled = showArc;
        }

        void EnsureVisuals()
        {
            if (initialized && previewRoot != null)
                return;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Standard");

            previewRoot = new GameObject("ItemRangePreviewVisual");
            previewRoot.layer = 2; // Ignore Raycast，绝不挡视线与地面射线

            // 半透明地面填充 Mesh
            GameObject fillGo = new GameObject("Fill");
            fillGo.layer = 2;
            fillGo.transform.SetParent(previewRoot.transform, false);
            fillFilter = fillGo.AddComponent<MeshFilter>();
            fillRenderer = fillGo.AddComponent<MeshRenderer>();
            fillMesh = new Mesh { name = "ItemRangePreviewMesh" };
            fillMesh.MarkDynamic();
            fillFilter.sharedMesh = fillMesh;
            fillMaterial = new Material(shader);
            fillRenderer.sharedMaterial = fillMaterial;
            fillRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fillRenderer.receiveShadows = false;

            // 外轮廓描边线
            lineMaterial = new Material(shader);
            GameObject outlineGo = new GameObject("Outline");
            outlineGo.layer = 2;
            outlineGo.transform.SetParent(previewRoot.transform, false);
            outlineLine = outlineGo.AddComponent<LineRenderer>();
            outlineLine.useWorldSpace = true;
            outlineLine.loop = false;
            outlineLine.sharedMaterial = lineMaterial;
            outlineLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outlineLine.receiveShadows = false;
            outlineLine.numCornerVertices = 4;
            outlineLine.numCapVertices = 4;

            // 投掷抛物线
            GameObject arcGo = new GameObject("ThrowArc");
            arcGo.layer = 2;
            arcGo.transform.SetParent(previewRoot.transform, false);
            arcLine = arcGo.AddComponent<LineRenderer>();
            arcLine.useWorldSpace = true;
            arcLine.loop = false;
            arcLine.sharedMaterial = lineMaterial;
            arcLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arcLine.receiveShadows = false;
            arcLine.numCapVertices = 4;

            initialized = true;
            SetVisible(false, false);
        }

        static Vector3 GetFlatForward(Transform t)
        {
            Vector3 f = t.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 0.0001f)
                f = Vector3.forward;
            return f.normalized;
        }

        static bool IsOverWaterZone(Vector3 pos, float radius)
        {
            ElectricWaterZone[] zones = FindObjectsOfType<ElectricWaterZone>();
            for (int i = 0; i < zones.Length; i++)
            {
                ElectricWaterZone z = zones[i];
                if (z == null) continue;
                Collider col = z.GetComponent<Collider>();
                if (col != null)
                {
                    if (Vector3.Distance(col.ClosestPoint(pos), pos) <= radius + 0.35f)
                        return true;
                }
                else if (Vector3.Distance(z.transform.position, pos) <= radius + 1.5f)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
