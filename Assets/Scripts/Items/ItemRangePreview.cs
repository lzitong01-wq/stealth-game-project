using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 选中道具时的地面实时作用范围预览（零外部依赖，支持 Play Mode 实时调色与开关）。
    /// 未按下 1/2/3 选中槽位时不显示任何范围与效果。
    /// 按道具类型自动切换显示样式：
    ///   - 投掷类（诱饵）：半透明粗抛物线 + 流动高亮波动提醒 + 无描边半透明落点圆圈
    ///   - 布置类（漏电插线板）：前方放置点半透明圆圈（压在积水区时高亮提示可触发电水短路）
    ///   - 强光类（应急强光手电）：前方半透明锥形扇区（按障碍层逐射线截断，所见即所照）
    ///   - 暗杀类（工牌符咒）：主角脚下生效半径半透明圆圈
    ///   - 消耗/侦测类：主角脚下柔和提示圈
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Item Range Preview")]
    public class ItemRangePreview : MonoBehaviour
    {
        public ItemSystemController controller;

        [Header("显示开关")]
        public bool enablePreview = true;
        [Tooltip("是否在作用范围外围绘制描边线（默认关闭，仅显示干净的半透明区域）")]
        public bool showAreaOutline = false;
        [Tooltip("精神舒缓贴、巡检卡等作用于自身的道具是否在脚下显示提示圈")]
        public bool showSelfItemRing = true;

        [Header("范围圆圈外观（可在 Play Mode 实时调整）")]
        public float groundYOffset = 0.045f;
        [Range(0f, 1f)] public float fillAlpha = 0.26f;
        [Range(0f, 1f)] public float outlineAlpha = 0.85f;
        public float outlineWidth = 0.05f;

        [Header("投掷抛物线外观（半透明粗线 + 高亮波动）")]
        [Tooltip("抛物线基础粗细")]
        public float arcWidth = 0.22f;
        [Range(0f, 1f)]
        [Tooltip("抛物线底层半透明基础透明度")]
        public float arcBaseAlpha = 0.30f;
        [Range(0f, 1f)]
        [Tooltip("流动高亮波动的峰值透明度")]
        public float arcPulseAlpha = 0.92f;
        [Tooltip("高亮波动沿抛物线推进的速度")]
        public float arcPulseSpeed = 1.15f;
        [Range(0.08f, 0.5f)]
        [Tooltip("高亮波动拖尾长度（占整条抛物线比例）")]
        public float arcPulseTailLength = 0.24f;
        [Range(0.04f, 0.25f)]
        [Tooltip("高亮波动前沿长度（占整条抛物线比例）")]
        public float arcPulseHeadLength = 0.10f;
        [Range(0f, 1f)]
        [Tooltip("高亮波动向白色提亮的程度")]
        public float arcPulseWhiteBoost = 0.62f;

        [Header("配色")]
        [Tooltip("勾选则自动跟随每个道具自身的 tintColor；取消勾选则统一使用 overrideColor")]
        public bool useItemTintColor = true;
        public Color overrideColor = new Color(0.35f, 0.90f, 1f, 1f);
        [Tooltip("漏电插线板对准积水区时的高亮提示色")]
        public Color waterComboColor = new Color(0.15f, 0.95f, 1f, 1f);

        const int CircleSegments = 48;
        const int ConeSegments = 32;
        const int ArcSegments = 44;

        GameObject previewRoot;
        MeshFilter fillFilter;
        MeshRenderer fillRenderer;
        Mesh fillMesh;
        Material fillMaterial;

        LineRenderer outlineLine;
        LineRenderer arcLine;
        LineRenderer arcPulseLine;
        Material outlineMaterial;
        Material arcMaterial;
        Texture2D arcRibbonTex;

        int obstacleMask;
        int groundMask;
        bool initialized;

        readonly Vector3[] circleVerts = new Vector3[CircleSegments + 1];
        readonly int[] circleTris = new int[CircleSegments * 3];
        readonly Vector3[] circleOutline = new Vector3[CircleSegments + 1];

        readonly Vector3[] coneVerts = new Vector3[ConeSegments + 2];
        readonly int[] coneTris = new int[ConeSegments * 3];
        readonly Vector3[] coneOutline = new Vector3[ConeSegments + 3];

        readonly Vector3[] arcPoints = new Vector3[ArcSegments + 1];

        readonly Gradient arcBaseGradient = new Gradient();
        readonly GradientColorKey[] arcBaseColorKeys = new GradientColorKey[2];
        readonly GradientAlphaKey[] arcBaseAlphaKeys = new GradientAlphaKey[4];

        readonly Gradient arcPulseGradient = new Gradient();
        readonly GradientColorKey[] arcPulseColorKeys = new GradientColorKey[2];
        readonly GradientAlphaKey[] arcPulseAlphaKeys = new GradientAlphaKey[6];

        AnimationCurve arcBaseWidthCurve;
        AnimationCurve arcPulseWidthCurve;

        void Awake()
        {
            if (controller == null)
                controller = GetComponent<ItemSystemController>();
            obstacleMask = StealthVision.DefaultOcclusionMask;
            groundMask = ~LayerMask.GetMask(StealthLayers.Player, StealthLayers.Enemy, "Ignore Raycast", "Water", "UI");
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
            if (outlineMaterial != null) Destroy(outlineMaterial);
            if (arcMaterial != null) Destroy(arcMaterial);
            if (arcRibbonTex != null) Destroy(arcRibbonTex);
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

            // 未按下 1/2/3 选中任何槽位时，不显示道具范围和效果
            if (!controller.HasSelectedSlot)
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
                        DrawCirclePreview(player.transform.position, Mathf.Max(0.8f, def.effectRadius), baseColor, false, 0f);
                    else if (showSelfItemRing)
                        DrawCirclePreview(player.transform.position, 1.4f, baseColor, false, 0f);
                    else
                        SetVisible(false, false);
                    break;

                case ItemUsageType.Consumable:
                    if (showSelfItemRing)
                        DrawCirclePreview(player.transform.position, 1.0f, baseColor, false, 0f);
                    else
                        SetVisible(false, false);
                    break;

                default:
                    SetVisible(false, false);
                    break;
            }
        }

        // ==================== 1. 投掷类：半透明粗抛物线 + 高亮波动 + 无描边落点圆 ====================

        void DrawThrowablePreview(PrototypePlayerController player, Vector3 forward, ItemDefinition def, Color color)
        {
            float startHeight = player.IsCrouching ? 0.8f : 1.25f;
            Vector3 startPos = player.transform.position + Vector3.up * startHeight + forward * 0.35f;
            Vector3 targetPos = player.transform.position + forward * def.throwDistance;
            targetPos.y = player.transform.position.y + 0.08f;

            if (StealthVision.RaycastObstacle(startPos, forward, def.throwDistance, obstacleMask, player.transform, null, out RaycastHit wallHit))
                targetPos = wallHit.point - forward * 0.14f;

            if (Physics.Raycast(targetPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 5f, groundMask, QueryTriggerInteraction.Ignore))
                targetPos.y = groundHit.point.y;
            else
                targetPos.y = player.transform.position.y;

            // 抛物线轨迹（与 ItemEntity.TickFlight 完全一致，44 段平滑采样）
            float arcH = def.throwArcHeight;
            Vector3 endAnchor = targetPos + Vector3.up * (groundYOffset + 0.02f);
            for (int i = 0; i <= ArcSegments; i++)
            {
                float u = (float)i / ArcSegments;
                Vector3 p = Vector3.Lerp(startPos, endAnchor, u);
                p.y += Mathf.Sin(u * Mathf.PI) * arcH;
                arcPoints[i] = p;
            }

            arcLine.positionCount = ArcSegments + 1;
            arcLine.SetPositions(arcPoints);
            arcLine.widthMultiplier = Mathf.Max(0.04f, arcWidth);

            arcPulseLine.positionCount = ArcSegments + 1;
            arcPulseLine.SetPositions(arcPoints);
            arcPulseLine.widthMultiplier = Mathf.Max(0.03f, arcWidth * 0.78f);

            float landingPulse = UpdateThrowArcGradients(color);

            float radius = Mathf.Max(0.5f, def.effectRadius);
            DrawCirclePreview(targetPos, radius, color, true, landingPulse);
        }

        float UpdateThrowArcGradients(Color baseColor)
        {
            // 1. 底层半透明粗线：起手柔和渐入，整体带轻微呼吸感
            float breath = 0.90f + 0.10f * Mathf.Sin(Time.time * 3.2f);
            float baseA = Mathf.Clamp01(arcBaseAlpha * breath);

            arcBaseColorKeys[0] = new GradientColorKey(baseColor, 0f);
            arcBaseColorKeys[1] = new GradientColorKey(baseColor, 1f);

            arcBaseAlphaKeys[0] = new GradientAlphaKey(0f, 0f);
            arcBaseAlphaKeys[1] = new GradientAlphaKey(baseA, 0.09f);
            arcBaseAlphaKeys[2] = new GradientAlphaKey(baseA, 0.90f);
            arcBaseAlphaKeys[3] = new GradientAlphaKey(baseA * 0.68f, 1f);

            arcBaseGradient.SetKeys(arcBaseColorKeys, arcBaseAlphaKeys);
            arcLine.colorGradient = arcBaseGradient;

            // 2. 高亮流动光波：从玩家手部持续向落点推进
            float tail = Mathf.Clamp(arcPulseTailLength, 0.08f, 0.5f);
            float head = Mathf.Clamp(arcPulseHeadLength, 0.04f, 0.25f);
            float cycle = 1f + tail + head + 0.22f;
            float center = Mathf.Repeat(Time.time * Mathf.Max(0.1f, arcPulseSpeed), cycle) - head;

            Color brightColor = Color.Lerp(baseColor, Color.white, Mathf.Clamp01(arcPulseWhiteBoost));
            arcPulseColorKeys[0] = new GradientColorKey(brightColor, 0f);
            arcPulseColorKeys[1] = new GradientColorKey(brightColor, 1f);

            float k1 = Mathf.Clamp(center - tail, 0.01f, 0.94f);
            float k2 = Mathf.Clamp(center - tail * 0.45f, k1 + 0.01f, 0.96f);
            float k3 = Mathf.Clamp(center, k2 + 0.01f, 0.98f);
            float k4 = Mathf.Clamp(center + head, k3 + 0.01f, 0.99f);

            arcPulseAlphaKeys[0] = new GradientAlphaKey(SampleWave(0f, center, tail, head) * arcPulseAlpha, 0f);
            arcPulseAlphaKeys[1] = new GradientAlphaKey(SampleWave(k1, center, tail, head) * arcPulseAlpha, k1);
            arcPulseAlphaKeys[2] = new GradientAlphaKey(SampleWave(k2, center, tail, head) * arcPulseAlpha, k2);
            arcPulseAlphaKeys[3] = new GradientAlphaKey(SampleWave(k3, center, tail, head) * arcPulseAlpha, k3);
            arcPulseAlphaKeys[4] = new GradientAlphaKey(SampleWave(k4, center, tail, head) * arcPulseAlpha, k4);
            arcPulseAlphaKeys[5] = new GradientAlphaKey(SampleWave(1f, center, tail, head) * arcPulseAlpha, 1f);

            arcPulseGradient.SetKeys(arcPulseColorKeys, arcPulseAlphaKeys);
            arcPulseLine.colorGradient = arcPulseGradient;

            // 当波动到达落点（t=1）附近时，给落点圆圈一个柔和的高亮反馈
            return SampleWave(1f, center, tail, head);
        }

        static float SampleWave(float t, float center, float tailLen, float headLen)
        {
            float d = t - center;
            if (d < 0f)
            {
                float u = 1f + d / tailLen;
                return u <= 0f ? 0f : u * u;
            }

            float v = 1f - d / headLen;
            return v <= 0f ? 0f : v * v;
        }

        // ==================== 2. 布置类：前方落点圆 + 积水联动高亮 ====================

        void DrawPlaceablePreview(PrototypePlayerController player, Vector3 forward, ItemDefinition def, Color color)
        {
            Vector3 placePos = player.transform.position + forward * def.placeForwardDistance;
            Vector3 origin = player.transform.position + Vector3.up * 0.6f;

            if (StealthVision.RaycastObstacle(origin, forward, def.placeForwardDistance, obstacleMask, player.transform, null, out RaycastHit wallHit))
                placePos = wallHit.point - forward * 0.25f;

            if (Physics.Raycast(placePos + Vector3.up * 2f, Vector3.down, out RaycastHit groundHit, 4f, groundMask, QueryTriggerInteraction.Ignore))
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

            DrawCirclePreview(placePos, radius, color, false, 0f);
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

                if (StealthVision.RaycastObstacle(rayOrigin, dir, range, obstacleMask, player.transform, null, out RaycastHit hit))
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

            if (showAreaOutline)
            {
                outlineLine.positionCount = ConeSegments + 3;
                outlineLine.SetPositions(coneOutline);
            }

            ApplyAreaColors(color, 0f);
            SetVisible(true, false);
        }

        // ==================== 通用地面半透明圆形绘制 ====================

        void DrawCirclePreview(Vector3 centerPos, float radius, Color color, bool showArc, float pulseGlow)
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

            if (showAreaOutline)
            {
                outlineLine.positionCount = CircleSegments + 1;
                outlineLine.SetPositions(circleOutline);
            }

            ApplyAreaColors(color, pulseGlow);
            SetVisible(true, showArc);
        }

        // ==================== 辅助与初始化 ====================

        void ApplyAreaColors(Color baseColor, float pulseGlow)
        {
            if (fillMaterial != null)
            {
                Color tint = Color.Lerp(baseColor, Color.white, Mathf.Clamp01(pulseGlow * 0.28f));
                float a = Mathf.Clamp01(fillAlpha * (1f + pulseGlow * 0.25f));
                fillMaterial.color = new Color(tint.r, tint.g, tint.b, a);
            }

            if (outlineLine != null && showAreaOutline)
            {
                Color lineCol = new Color(baseColor.r, baseColor.g, baseColor.b, outlineAlpha);
                outlineLine.startWidth = outlineWidth;
                outlineLine.endWidth = outlineWidth;
                outlineLine.startColor = lineCol;
                outlineLine.endColor = lineCol;
            }
        }

        void SetVisible(bool showArea, bool showArc)
        {
            if (fillRenderer != null)
                fillRenderer.enabled = showArea;
            if (outlineLine != null)
                outlineLine.enabled = showArea && showAreaOutline;
            if (arcLine != null)
                arcLine.enabled = showArc;
            if (arcPulseLine != null)
                arcPulseLine.enabled = showArc;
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

            // 半透明地面填充 Mesh（无描边，干净通透）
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

            // 可选外轮廓描边线（默认关闭）
            outlineMaterial = new Material(shader);
            GameObject outlineGo = new GameObject("Outline");
            outlineGo.layer = 2;
            outlineGo.transform.SetParent(previewRoot.transform, false);
            outlineLine = outlineGo.AddComponent<LineRenderer>();
            outlineLine.useWorldSpace = true;
            outlineLine.loop = false;
            outlineLine.sharedMaterial = outlineMaterial;
            outlineLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outlineLine.receiveShadows = false;
            outlineLine.numCornerVertices = 4;
            outlineLine.numCapVertices = 4;

            // 柔边羽化贴图：让粗抛物线边缘自然柔和，不显生硬锯齿
            arcRibbonTex = BuildSoftRibbonTexture();
            arcMaterial = new Material(shader);
            arcMaterial.mainTexture = arcRibbonTex;

            arcBaseWidthCurve = new AnimationCurve(
                new Keyframe(0f, 0.80f),
                new Keyframe(0.5f, 1.0f),
                new Keyframe(1f, 0.86f));
            arcPulseWidthCurve = new AnimationCurve(
                new Keyframe(0f, 0.85f),
                new Keyframe(0.5f, 1.0f),
                new Keyframe(1f, 0.90f));

            // 投掷抛物线底层：半透明粗线
            GameObject arcGo = new GameObject("ThrowArcBase");
            arcGo.layer = 2;
            arcGo.transform.SetParent(previewRoot.transform, false);
            arcLine = arcGo.AddComponent<LineRenderer>();
            arcLine.useWorldSpace = true;
            arcLine.loop = false;
            arcLine.sharedMaterial = arcMaterial;
            arcLine.textureMode = LineTextureMode.Stretch;
            arcLine.widthCurve = arcBaseWidthCurve;
            arcLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arcLine.receiveShadows = false;
            arcLine.numCornerVertices = 4;
            arcLine.numCapVertices = 8;
            arcLine.sortingOrder = 0;

            // 投掷抛物线高亮波动层：沿轨道持续推进的亮色脉冲
            GameObject pulseGo = new GameObject("ThrowArcPulse");
            pulseGo.layer = 2;
            pulseGo.transform.SetParent(previewRoot.transform, false);
            arcPulseLine = pulseGo.AddComponent<LineRenderer>();
            arcPulseLine.useWorldSpace = true;
            arcPulseLine.loop = false;
            arcPulseLine.sharedMaterial = arcMaterial;
            arcPulseLine.textureMode = LineTextureMode.Stretch;
            arcPulseLine.widthCurve = arcPulseWidthCurve;
            arcPulseLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arcPulseLine.receiveShadows = false;
            arcPulseLine.numCornerVertices = 4;
            arcPulseLine.numCapVertices = 8;
            arcPulseLine.sortingOrder = 1;

            initialized = true;
            SetVisible(false, false);
        }

        static Texture2D BuildSoftRibbonTexture()
        {
            const int h = 32;
            Texture2D tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
            {
                name = "ThrowArcSoftRibbon",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0..1 across line width
                float dist = Mathf.Abs(v - 0.5f) * 2f; // 0 at center, 1 at edge
                // 平滑羽化：中心宽厚实心，两侧边缘柔化过渡
                float a = Mathf.SmoothStep(1f, 0f, Mathf.Pow(dist, 1.85f));
                tex.SetPixel(0, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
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
