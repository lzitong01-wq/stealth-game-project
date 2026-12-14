using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具系统极简 HUD（IMGUI，零 Canvas 配置即可直接显示；后续若切 uGUI 可设 useBuiltInHud = false 并订阅 ItemSignals）。
    /// 对齐策划案 5.2 / 5.7：
    ///   1. 右下角 3 槽位极简道具栏（编号 1/2/3、图标/色标、数量角标、状态与选中高亮）；
    ///   2. 受击红框特效（边缘红框，不做数值血条；使用精神舒缓贴恢复后消退）；
    ///   3. 道具规则怪谈弹窗（首次拾取弹出，单击、空格或 Esc 关闭；画面用道具详情切图）；
    ///   4. 慢动作 QTE 脱身倒计时条；
    ///   5. 视野侦测战术标记（透视敌人朝向与警戒状态）。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Item Bar HUD")]
    public class ItemBarHud : MonoBehaviour
    {
        public ItemSystemController controller;
        public bool useBuiltInHud = true;
        public bool showHitVignette = true;

        [Header("道具框配色")]
        [Tooltip("未选中槽位底色")]
        public Color slotBgColor = new Color(0.07f, 0.12f, 0.16f, 0.84f);
        [Tooltip("选中槽位底色")]
        public Color slotSelectedBgColor = new Color(0.12f, 0.22f, 0.28f, 0.92f);
        [Tooltip("未选中槽位边框")]
        public Color slotBorderColor = new Color(0.28f, 0.48f, 0.56f, 0.72f);
        [Tooltip("选中槽位边框")]
        public Color slotSelectedBorderColor = new Color(0.95f, 0.78f, 0.28f, 1f);

        [Header("数字键位配色")]
        public Color keyBgColor = new Color(0.11f, 0.17f, 0.22f, 0.85f);
        public Color keySelectedBgColor = new Color(0.92f, 0.75f, 0.25f, 0.95f);
        public Color keyBorderColor = new Color(0.32f, 0.52f, 0.60f, 0.7f);
        public Color keySelectedBorderColor = new Color(1f, 0.93f, 0.65f, 1f);
        public Color keyTextColor = new Color(0.84f, 0.92f, 0.96f, 1f);
        public Color keySelectedTextColor = new Color(0.08f, 0.08f, 0.10f, 1f);

        [Header("文字与角标配色")]
        public Color quantityBgColor = new Color(0.05f, 0.08f, 0.11f, 0.95f);
        public Color quantityTextColor = new Color(0.98f, 0.92f, 0.70f, 1f);
        public Color itemNameTextColor = new Color(0.90f, 0.95f, 0.97f, 0.95f);
        public Color emptySlotTextColor = new Color(0.55f, 0.65f, 0.70f, 0.55f);
        public Color stateTextColor = new Color(0.45f, 0.92f, 1f, 0.95f);
        public Color toastBgColor = new Color(0.06f, 0.11f, 0.15f, 0.78f);
        public Color toastTextColor = new Color(0.95f, 0.94f, 0.80f, 1f);

        Texture2D whiteTex;
        GUIStyle keyStyle;
        GUIStyle badgeStyle;
        GUIStyle nameStyle;
        GUIStyle countStyle;
        GUIStyle stateStyle;
        GUIStyle toastStyle;
        GUIStyle popupTitleStyle;
        GUIStyle popupBodyStyle;
        GUIStyle popupHintStyle;
        GUIStyle scanLabelStyle;
        bool stylesReady;
        Rect lastBarBounds;
        Texture2D detailBase;
        Texture2D detailFrame;
        Font detailFont;
        bool detailArtTried;
        string[] detailItemIds;
        Texture2D[] detailItemTex;

        void Awake()
        {
            if (controller == null)
                controller = GetComponent<ItemSystemController>();
        }

        void OnDestroy()
        {
            if (whiteTex != null)
                Destroy(whiteTex);
        }

        public bool ContainsScreenPoint(Vector2 guiPoint)
        {
            return useBuiltInHud && lastBarBounds.Contains(guiPoint);
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !useBuiltInHud)
                return;

            if (controller == null)
                controller = ItemSystemController.Instance;
            if (controller == null || controller.Slots == null)
                return;

            EnsureStyles();

            if (showHitVignette)
                DrawHitRedFrame();

            if (controller.IsVisionScanActive)
                DrawVisionScanOverlay();

            DrawItemBar();

            if (controller.IsQteActive)
                DrawQteBanner();

            if (controller.HasOpenPopup)
                DrawRulePopup(controller.ActivePopupItem);
        }

        // ==================== 1. 右下角 3 槽位道具栏 ====================

        void DrawItemBar()
        {
            int count = controller.Slots.Length;
            float slotW = 86f;
            float slotH = 86f;
            float gap = 14f;
            float keyH = 22f;
            float marginRight = 24f;
            float marginBottom = 22f;

            float totalW = count * slotW + (count - 1) * gap;
            float startX = Screen.width - marginRight - totalW;
            float slotY = Screen.height - marginBottom - slotH;

            lastBarBounds = new Rect(startX - 8f, slotY - keyH - 36f, totalW + 16f, slotH + keyH + 44f);

            // 实时同步文字颜色（Play Mode 下在 Inspector 调色板里改色立即生效）
            countStyle.normal.textColor = quantityTextColor;
            stateStyle.normal.textColor = stateTextColor;
            toastStyle.normal.textColor = toastTextColor;

            // 播报浮字（在道具栏正上方）
            if (!string.IsNullOrEmpty(controller.LastBroadcastToast))
            {
                Rect toastRect = new Rect(startX - 60f, slotY - keyH - 42f, totalW + 60f, 28f);
                DrawSolidRect(toastRect, toastBgColor);
                GUI.Label(toastRect, controller.LastBroadcastToast, toastStyle);
            }

            for (int i = 0; i < count; i++)
            {
                ItemRuntimeSlot slot = controller.Slots[i];
                bool selected = i == controller.SelectedSlot;
                float x = startX + i * (slotW + gap);

                // 上方数字键位徽章 [1] [2] [3]
                Rect keyRect = new Rect(x + (slotW - 30f) * 0.5f, slotY - keyH - 5f, 30f, keyH);
                Color keyBg = selected ? keySelectedBgColor : keyBgColor;
                DrawSolidRect(keyRect, keyBg);
                DrawBorder(keyRect, selected ? keySelectedBorderColor : keyBorderColor, 1.5f);
                Color prevColor = keyStyle.normal.textColor;
                keyStyle.normal.textColor = selected ? keySelectedTextColor : keyTextColor;
                GUI.Label(keyRect, (i + 1).ToString(), keyStyle);
                keyStyle.normal.textColor = prevColor;

                // 槽位主体
                Rect boxRect = new Rect(x, slotY, slotW, slotH);
                Color bg = selected ? slotSelectedBgColor : slotBgColor;
                DrawSolidRect(boxRect, bg);
                Color borderCol = selected ? slotSelectedBorderColor : slotBorderColor;
                DrawBorder(boxRect, borderCol, selected ? 2.5f : 1.5f);

                if (slot != null && !slot.IsEmpty)
                {
                    ItemDefinition def = slot.definition;
                    if (def.icon != null && def.icon.texture != null)
                    {
                        GUI.DrawTexture(new Rect(x + 14f, slotY + 8f, slotW - 28f, slotH - 34f), def.icon.texture, ScaleMode.ScaleToFit);
                    }
                    else
                    {
                        // 极简色块图标 + 2 字简标
                        Rect iconBox = new Rect(x + 18f, slotY + 10f, slotW - 36f, 40f);
                        DrawSolidRect(iconBox, new Color(def.tintColor.r, def.tintColor.g, def.tintColor.b, 0.26f));
                        DrawBorder(iconBox, def.tintColor, 1.5f);
                        badgeStyle.normal.textColor = def.tintColor;
                        GUI.Label(iconBox, string.IsNullOrEmpty(def.shortBadge) ? "道具" : def.shortBadge, badgeStyle);
                    }

                    // 道具名称
                    nameStyle.normal.textColor = itemNameTextColor;
                    GUI.Label(new Rect(x + 4f, slotY + slotH - 28f, slotW - 8f, 22f), def.displayName, nameStyle);

                    // 右下角数量角标
                    Rect qtyRect = new Rect(x + slotW - 28f, slotY + slotH - 24f, 32f, 26f);
                    DrawSolidRect(qtyRect, quantityBgColor);
                    DrawBorder(qtyRect, borderCol, 1.5f);
                    GUI.Label(qtyRect, slot.quantity.ToString(), countStyle);
                }
                else
                {
                    nameStyle.normal.textColor = emptySlotTextColor;
                    GUI.Label(new Rect(x + 4f, slotY + 32f, slotW - 8f, 24f), "空槽", nameStyle);
                    nameStyle.normal.textColor = itemNameTextColor;
                }

                // 若该槽位有实体正在飞行或已布置，显示策划案 6 状态角标
                if (slot != null && (slot.state == ItemState.EntityInFlight
                    || slot.state == ItemState.PlacedInactive
                    || slot.state == ItemState.PlacedActivated))
                {
                    Rect stRect = new Rect(x - 2f, slotY + slotH + 2f, slotW + 4f, 18f);
                    GUI.Label(stRect, slot.state.ToChineseLabel(), stateStyle);
                }

                // 支持直接鼠标点击槽位切换选中
                if (GUI.Button(boxRect, GUIContent.none, GUIStyle.none))
                    controller.SelectSlot(i);
            }
        }

        // ==================== 2. 受击红框特效（策划案 5.2 & 5.7） ====================

        void DrawHitRedFrame()
        {
            PrototypePlayerController player = controller.player;
            if (player == null || !player.UsesHealth || player.IsDead)
                return;

            float missing = Mathf.Clamp01((player.maxHealth - player.Health) / Mathf.Max(0.01f, player.maxHealth));
            // 受击达到 3 次（默认 6 血时 missing=0.5）才出现边缘红框；此前不显示血量提示。
            if (missing < 0.5f)
                return;

            // 3→6 次受击时红框由淡到浓，半透明红色围框暗示血量低。
            float severity = Mathf.Clamp01((missing - 0.5f) / 0.5f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 4.5f);
            float alpha = Mathf.Clamp01((0.16f + severity * 0.44f) * pulse);
            float thickness = Mathf.Lerp(16f, 34f, severity);
            Color c = new Color(0.78f, 0.06f, 0.08f, alpha);

            DrawSolidRect(new Rect(0f, 0f, Screen.width, thickness), c);
            DrawSolidRect(new Rect(0f, Screen.height - thickness, Screen.width, thickness), c);
            DrawSolidRect(new Rect(0f, thickness, thickness, Screen.height - thickness * 2f), c);
            DrawSolidRect(new Rect(Screen.width - thickness, thickness, thickness, Screen.height - thickness * 2f), c);
        }

        // ==================== 3. 道具规则怪谈弹窗（策划案 5.7） ====================

        void DrawRulePopup(ItemDefinition def)
        {
            if (def == null)
                return;

            DrawSolidRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.62f));
            EnsureDetailArt();
            if (detailBase == null)
            {
                DrawFallbackRuleCard(def);
                return;
            }

            float scaleX = Screen.width / 1536f;
            float scaleY = Screen.height / 1024f;
            Rect board = new Rect(0f, 0f, Screen.width, Screen.height);

            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(board, detailBase, ScaleMode.StretchToFill, true);
            Texture2D picture = ItemPicture(def);
            if (picture != null)
                GUI.DrawTexture(BoardRect(board, scaleX, scaleY, 0f, 0f, 820f, 1024f), picture, ScaleMode.StretchToFill, true);
            DrawDetailCopy(board, scaleX, scaleY, def);
            if (detailFrame != null)
                GUI.DrawTexture(board, detailFrame, ScaleMode.StretchToFill, true);
            GUI.color = prev;
        }

        // 素材没导入成功时仍用原来的小卡片，避免详情页空白。
        void DrawFallbackRuleCard(ItemDefinition def)
        {
            float w = 460f;
            float h = 235f;
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawSolidRect(card, new Color(0.08f, 0.12f, 0.16f, 0.96f));
            DrawBorder(card, def.tintColor, 2f);

            GUI.Label(new Rect(card.x + 20f, card.y + 16f, w - 40f, 32f),
                "获得道具 · " + def.displayName + "（" + def.effectType.ToChineseLabel() + "）", popupTitleStyle);

            DrawSolidRect(new Rect(card.x + 20f, card.y + 52f, w - 40f, 1.5f),
                new Color(def.tintColor.r, def.tintColor.g, def.tintColor.b, 0.55f));

            GUI.Label(new Rect(card.x + 20f, card.y + 64f, w - 40f, 126f), def.ruleDescription, popupBodyStyle);
            GUI.Label(new Rect(card.x + 20f, card.y + h - 34f, w - 40f, 24f),
                "[ 单击屏幕任意处 / Esc 关闭 ]", popupHintStyle);
        }

        void EnsureDetailArt()
        {
            if (detailArtTried)
                return;
            detailArtTried = true;
            detailBase = Resources.Load<Texture2D>("UI/ItemDetail/item_detail_base");
            detailFrame = Resources.Load<Texture2D>("UI/ItemDetail/item_detail_frame");
            if (detailBase != null)
                detailBase.filterMode = FilterMode.Point;
            if (detailFrame != null)
                detailFrame.filterMode = FilterMode.Point;
            detailItemIds = new[] { "bait", "flash", "talisman", "san_patch", "shock_trap", "vision_scanner" };
            detailItemTex = new Texture2D[detailItemIds.Length];
            for (int i = 0; i < detailItemIds.Length; i++)
            {
                Texture2D tex = Resources.Load<Texture2D>("UI/ItemDetail/item_" + detailItemIds[i]);
                if (tex != null)
                    tex.filterMode = FilterMode.Point;
                detailItemTex[i] = tex;
            }
            detailFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Source Han Serif SC", "Noto Serif CJK SC", "SimSun", "宋体", "Microsoft YaHei" }, 24);
        }

        Texture2D ItemPicture(ItemDefinition def)
        {
            if (def == null || detailItemIds == null)
                return null;
            for (int i = 0; i < detailItemIds.Length; i++)
            {
                if (detailItemIds[i] == def.itemId)
                    return detailItemTex[i];
            }
            return null;
        }

        void DrawDetailCopy(Rect board, float scaleX, float scaleY, ItemDefinition def)
        {
            Color dim = new Color(150f / 255f, 143f / 255f, 135f / 255f, 1f);
            Color main = new Color(216f / 255f, 211f / 255f, 198f / 255f, 1f);
            Color sub = new Color(198f / 255f, 192f / 255f, 180f / 255f, 1f);
            Color note = new Color(130f / 255f, 126f / 255f, 118f / 255f, 1f);

            GUI.Label(BoardRect(board, scaleX, scaleY, 900f, 60f, 420f, 28f), def.effectType.ToChineseLabel(),
                DetailStyle(scaleY, 18, FontStyle.Normal, dim, TextAnchor.UpperLeft, false));
            GUI.Label(BoardRect(board, scaleX, scaleY, 905f, 150f, 560f, 70f), def.displayName,
                DetailStyle(scaleY, 52, FontStyle.Bold, main, TextAnchor.UpperLeft, false));
            GUI.Label(BoardRect(board, scaleX, scaleY, 900f, 278f, 560f, 40f), UsageLabel(def.usageType),
                DetailStyle(scaleY, 26, FontStyle.Normal, sub, TextAnchor.UpperLeft, false));
            GUI.Label(BoardRect(board, scaleX, scaleY, 892f, 432f, 578f, 240f), def.ruleDescription,
                DetailStyle(scaleY, 24, FontStyle.Normal, main, TextAnchor.UpperLeft, true));
            GUI.Label(BoardRect(board, scaleX, scaleY, 892f, 690f, 240f, 28f), "使用说明",
                DetailStyle(scaleY, 20, FontStyle.Bold, dim, TextAnchor.UpperLeft, false));
            GUI.Label(BoardRect(board, scaleX, scaleY, 896f, 726f, 560f, 80f), def.useToast,
                DetailStyle(scaleY, 17, FontStyle.Normal, note, TextAnchor.UpperLeft, true));
            GUI.Label(BoardRect(board, scaleX, scaleY, 892f, 848f, 560f, 48f), AcquiredLine(def),
                DetailStyle(scaleY, 16, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, true));
            GUI.Label(BoardRect(board, scaleX, scaleY, 892f, 930f, 560f, 28f), "单击、空格或 Esc 关闭",
                DetailStyle(scaleY, 16, FontStyle.Normal, note, TextAnchor.MiddleRight, false));
        }

        static Rect BoardRect(Rect board, float scaleX, float scaleY, float x, float y, float w, float h)
        {
            return new Rect(board.x + x * scaleX, board.y + y * scaleY, w * scaleX, h * scaleY);
        }

        GUIStyle DetailStyle(float scale, int size, FontStyle fontStyle, Color color, TextAnchor anchor, bool wrap)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label)
            {
                font = detailFont != null ? detailFont : popupBodyStyle.font,
                fontSize = Mathf.Max(8, Mathf.RoundToInt(size * scale)),
                fontStyle = fontStyle,
                alignment = anchor,
                wordWrap = wrap
            };
            style.normal.textColor = color;
            return style;
        }

        string AcquiredLine(ItemDefinition def)
        {
            int slot = controller != null ? controller.FindSlotById(def.itemId) : -1;
            if (slot < 0)
                return "获得道具「" + def.displayName + "」。";
            return "获得道具「" + def.displayName + "」，按 " + (slot + 1) + " 切换并使用。";
        }

        static string UsageLabel(ItemUsageType usage)
        {
            switch (usage)
            {
                case ItemUsageType.Throwable: return "投掷";
                case ItemUsageType.Placeable: return "布置";
                case ItemUsageType.Instant: return "即时";
                case ItemUsageType.Consumable: return "使用";
                default: return "";
            }
        }

        // ==================== 4. 慢动作 QTE 提示条（策划案 3.2） ====================

        void DrawQteBanner()
        {
            ItemQteInfo qte = controller.CurrentQteInfo;
            float w = 360f;
            float h = 76f;
            Rect box = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.34f, w, h);

            DrawSolidRect(box, new Color(0.14f, 0.04f, 0.05f, 0.92f));
            DrawBorder(box, new Color(0.98f, 0.80f, 0.25f, 1f), 2f);

            GUI.Label(new Rect(box.x + 12f, box.y + 10f, w - 24f, 28f),
                "已被发现！按 [" + qte.triggerKey + "] 释放 " + qte.itemName + " 脱身", popupTitleStyle);

            Rect barBg = new Rect(box.x + 20f, box.y + 48f, w - 40f, 14f);
            DrawSolidRect(barBg, new Color(0.25f, 0.12f, 0.12f, 0.9f));
            DrawSolidRect(new Rect(barBg.x, barBg.y, barBg.width * qte.remainingNormalized, barBg.height),
                new Color(0.96f, 0.78f, 0.22f, 1f));
        }

        // ==================== 5. 视野侦测战术标记（策划案 2.2/2.3） ====================

        void DrawVisionScanOverlay()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;

            Rect banner = new Rect((Screen.width - 280f) * 0.5f, 52f, 280f, 28f);
            DrawSolidRect(banner, new Color(0.06f, 0.18f, 0.24f, 0.82f));
            DrawBorder(banner, new Color(0.42f, 0.90f, 1f, 0.9f), 1.5f);
            GUI.Label(banner, "工位视野侦测中 · 剩余 " + controller.VisionScanRemaining.ToString("0.0") + "s", toastStyle);

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 screenPos = cam.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.1f);
                if (screenPos.z <= 0f)
                    continue;

                float gx = screenPos.x;
                float gy = Screen.height - screenPos.y;
                float dist = controller.player != null
                    ? Vector3.Distance(controller.player.transform.position, enemy.transform.position)
                    : 0f;

                Rect tag = new Rect(gx - 68f, gy - 20f, 136f, 36f);
                DrawSolidRect(tag, new Color(0.05f, 0.14f, 0.19f, 0.85f));
                DrawBorder(tag, enemy.IsEngaged ? new Color(0.95f, 0.25f, 0.22f, 1f) : new Color(0.40f, 0.92f, 1f, 0.9f), 1.5f);
                GUI.Label(tag, enemy.instanceId + " · " + enemy.StateLabel + "\n" + dist.ToString("0.0") + "m", scanLabelStyle);
            }
        }

        // ==================== 绘制辅助 ====================

        void DrawSolidRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, whiteTex);
            GUI.color = prev;
        }

        void DrawBorder(Rect rect, Color color, float t)
        {
            DrawSolidRect(new Rect(rect.x, rect.y, rect.width, t), color);
            DrawSolidRect(new Rect(rect.x, rect.yMax - t, rect.width, t), color);
            DrawSolidRect(new Rect(rect.x, rect.y, t, rect.height), color);
            DrawSolidRect(new Rect(rect.xMax - t, rect.y, t, rect.height), color);
        }

        void EnsureStyles()
        {
            if (stylesReady)
                return;

            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Arial" }, 16);

            keyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            badgeStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            nameStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            nameStyle.normal.textColor = new Color(0.90f, 0.95f, 0.97f, 0.95f);

            countStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            countStyle.normal.textColor = new Color(0.98f, 0.92f, 0.70f, 1f);

            stateStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            stateStyle.normal.textColor = new Color(0.45f, 0.92f, 1f, 0.95f);

            toastStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            toastStyle.normal.textColor = new Color(0.95f, 0.94f, 0.80f, 1f);

            popupTitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            popupTitleStyle.normal.textColor = new Color(0.98f, 0.88f, 0.55f, 1f);

            popupBodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            popupBodyStyle.normal.textColor = new Color(0.90f, 0.94f, 0.96f, 0.96f);

            popupHintStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 12,
                alignment = TextAnchor.MiddleRight
            };
            popupHintStyle.normal.textColor = new Color(0.62f, 0.78f, 0.84f, 0.85f);

            scanLabelStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            scanLabelStyle.normal.textColor = new Color(0.85f, 0.97f, 1f, 1f);

            stylesReady = true;
        }
    }
}
