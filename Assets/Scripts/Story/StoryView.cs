using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StealthPrototype
{
    /// <summary>
    /// 对话框和员工守则使用美术切图。纸条和工牌仍是程序绘制的纸页。
    /// 立绘按文游方式放大居中；主角说话不显示立绘；没有立绘时不留空框。
    /// </summary>
    public sealed class StoryView
    {
        readonly StoryUiTheme theme;
        readonly Font bodyFont;
        readonly Font monoFont;
        readonly GameObject root;
        readonly GameObject blocker;
        readonly GameObject promptRoot;
        readonly Text promptText;
        readonly CanvasGroup dialogueGroup;
        readonly GameObject dialogueRoot;
        readonly GameObject frameRoot;
        readonly CanvasGroup frameGroup;
        readonly Image portraitImage;
        readonly GameObject portraitSlot;
        readonly Text nameText;
        readonly Text lineText;
        readonly Text continueText;
        readonly RectTransform dialogueInner;
        readonly CanvasGroup itemGroup;
        readonly GameObject itemRoot;
        readonly Image itemChrome;
        readonly Image itemPaper;
        readonly RawImage itemGrain;
        readonly Image itemTag;
        readonly Image itemStripe;
        readonly Image itemImage;
        readonly GameObject itemImageSlot;
        readonly Text bannerText;
        readonly Text titleText;
        readonly Text metaText;
        readonly Text itemBodyText;
        readonly Text itemCloseText;
        readonly Image itemCloseImage;
        readonly RectTransform itemPanel;
        readonly ScrollRect itemScroll;
        readonly GameObject itemScrollRoot;

        public bool BlockerActive => blocker != null && blocker.activeSelf;
        public string Speaker => nameText != null ? nameText.text : "";
        public string Body => lineText != null ? lineText.text : "";
        public string ContinueLabel => continueText != null ? continueText.text : "";
        public string ItemBanner => bannerText != null ? bannerText.text : "";
        public string ItemTitle => titleText != null ? titleText.text : "";
        public string ItemBody => itemBodyText != null ? itemBodyText.text : "";
        public string PromptText => promptText != null && promptRoot.activeSelf ? promptText.text : "";

        public StoryView(Transform host, StoryUiTheme theme, Action onContinue, Action onCloseItem)
        {
            this.theme = theme != null ? theme : ScriptableObject.CreateInstance<StoryUiTheme>();
            bodyFont = LoadFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" });
            monoFont = LoadFont(new[] { "Consolas", "Courier New", "Microsoft YaHei UI" });

            if (EventSystem.current == null)
            {
                var events = new GameObject("StoryEventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<StandaloneInputModule>();
            }

            root = new GameObject("StoryUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(host, false);
            var rootRect = root.GetComponent<RectTransform>();
            rootRect.localScale = Vector3.one;
            rootRect.localPosition = Vector3.zero;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            blocker = MakeImage("Blocker", root.transform, new Color(0.05f, 0.06f, 0.07f, 0.28f), out _).gameObject;
            Stretch(blocker.GetComponent<RectTransform>());
            blocker.SetActive(false);

            var promptArt = new Color(179f / 255f, 173f / 255f, 172f / 255f, 1f);
            var promptImage = MakeImage("Prompt", root.transform, Color.white, out var promptRect);
            promptRoot = promptImage.gameObject;
            ApplyArt(promptImage, this.theme.nameTag, false);
            if (promptImage.sprite == null)
            {
                promptImage.color = this.theme.prompt;
                promptImage.enabled = true;
            }
            promptRect.anchorMin = new Vector2(0.5f, 0f);
            promptRect.anchorMax = new Vector2(0.5f, 0f);
            promptRect.pivot = new Vector2(0.5f, 0f);
            promptRect.anchoredPosition = new Vector2(0f, 28f);
            promptRect.sizeDelta = new Vector2(317f, 55f);
            promptText = MakeText("Label", promptRoot.transform, promptArt, 18, TextAnchor.MiddleCenter, bodyFont);
            Stretch(promptText.rectTransform, 16f, 8f, 16f, 8f);
            promptRoot.SetActive(false);

            dialogueRoot = new GameObject("Dialogue", typeof(RectTransform));
            dialogueRoot.transform.SetParent(root.transform, false);
            dialogueGroup = dialogueRoot.AddComponent<CanvasGroup>();
            var dialogueRect = dialogueRoot.GetComponent<RectTransform>();
            dialogueRect.anchorMin = new Vector2(0.5f, 0.5f);
            dialogueRect.anchorMax = new Vector2(0.5f, 0.5f);
            dialogueRect.pivot = new Vector2(0.5f, 0.5f);
            dialogueRect.anchoredPosition = Vector2.zero;
            dialogueRect.sizeDelta = new Vector2(1536f, 1024f);

            var artText = new Color(179f / 255f, 173f / 255f, 172f / 255f, 1f);
            frameRoot = new GameObject("Frame", typeof(RectTransform));
            frameRoot.transform.SetParent(root.transform, false);
            frameGroup = frameRoot.AddComponent<CanvasGroup>();
            frameGroup.blocksRaycasts = false;
            var frameRect = frameRoot.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(-52f / 1432f, -33f / 963f);
            frameRect.anchorMax = new Vector2(1484f / 1432f, 991f / 963f);
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
            var frame = frameRoot.AddComponent<Image>();
            frame.color = Color.white;
            ApplyArt(frame, this.theme.dialogueFrame, false);
            frameRoot.transform.SetSiblingIndex(dialogueRoot.transform.GetSiblingIndex());
            frameRoot.SetActive(false);

            var tag = MakeImage("Tag", dialogueRoot.transform, Color.white, out var tagRect);
            PlaceDesign(tagRect, 103f, 802f, 254f, 44f);
            ApplyArt(tag, this.theme.nameTag, false);
            if (tag.sprite == null)
                tag.color = this.theme.panel;

            var panel = MakeImage("Panel", dialogueRoot.transform, Color.white, out dialogueInner);
            PlaceDesign(dialogueInner, 103f, 841f, 1097f, 149f);
            ApplyArt(panel, this.theme.dialoguePanel, true);
            if (panel.sprite == null)
                panel.color = this.theme.panel;

            // 文游立绘：放大居中；挂在 dialogueRoot 下以便与对话框同淡入淡出。
            portraitSlot = new GameObject("Portrait", typeof(RectTransform));
            portraitSlot.transform.SetParent(dialogueRoot.transform, false);
            portraitSlot.transform.SetAsFirstSibling();
            var portraitRect = portraitSlot.GetComponent<RectTransform>();
            portraitRect.anchorMin = new Vector2(0.5f, 0.5f);
            portraitRect.anchorMax = new Vector2(0.5f, 0.5f);
            portraitRect.pivot = new Vector2(0.5f, 0.5f);
            portraitRect.anchoredPosition = new Vector2(0f, 80f);
            portraitRect.sizeDelta = new Vector2(720f, 900f);
            portraitImage = portraitSlot.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;
            portraitImage.color = Color.white;
            portraitSlot.SetActive(false);

            nameText = MakeText("Name", tag.transform, artText, 19, TextAnchor.MiddleLeft, bodyFont);
            Stretch(nameText.rectTransform, 18f, 8f, 12f, 8f);
            lineText = MakeText("Body", dialogueInner, artText, 24, TextAnchor.UpperLeft, bodyFont);
            lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
            lineText.verticalOverflow = VerticalWrapMode.Truncate;

            var next = MakeButton("Continue", dialogueInner, "继续", this.theme, bodyFont, onContinue, out continueText);
            next.GetComponent<Image>().color = Color.black;
            continueText.fontSize = 22;
            PlaceBottomRight(next.GetComponent<RectTransform>(), 22f, 18f);
            next.GetComponent<RectTransform>().sizeDelta = new Vector2(96f, 29f);
            if (bodyFont != null)
                Font.textureRebuilt += OnFontRebuilt;
            dialogueRoot.SetActive(false);

            itemRoot = MakePanel("Item", root.transform, this.theme.paper, new Color(0.35f, 0.33f, 0.28f, 1f), out var itemInner);
            itemChrome = itemRoot.GetComponent<Image>();
            itemGroup = itemRoot.AddComponent<CanvasGroup>();
            itemPanel = itemRoot.GetComponent<RectTransform>();
            itemPanel.anchorMin = new Vector2(0.5f, 0.5f);
            itemPanel.anchorMax = new Vector2(0.5f, 0.5f);
            itemPanel.pivot = new Vector2(0.5f, 0.5f);
            itemPanel.anchoredPosition = new Vector2(0f, 24f);
            itemPanel.sizeDelta = new Vector2(460f, 250f);
            itemPaper = itemInner.GetComponent<Image>();

            itemGrain = MakeRaw("Grain", itemInner, Grain(), new Color(0.2f, 0.18f, 0.14f, 0.05f));
            Stretch(itemGrain.rectTransform);
            itemGrain.raycastTarget = false;

            itemStripe = MakeImage("Stripe", itemInner, this.theme.badgeStripe, out var stripeRect);
            stripeRect.anchorMin = new Vector2(0f, 1f);
            stripeRect.anchorMax = new Vector2(0f, 1f);
            stripeRect.pivot = new Vector2(0f, 1f);
            stripeRect.anchoredPosition = new Vector2(0f, 0f);
            stripeRect.sizeDelta = new Vector2(10f, 250f);
            itemStripe.raycastTarget = false;

            itemImageSlot = new GameObject("Image", typeof(RectTransform));
            itemImageSlot.transform.SetParent(itemInner, false);
            var imageRect = itemImageSlot.GetComponent<RectTransform>();
            imageRect.anchorMin = new Vector2(0f, 1f);
            imageRect.anchorMax = new Vector2(0f, 1f);
            imageRect.pivot = new Vector2(0f, 1f);
            imageRect.anchoredPosition = new Vector2(24f, -56f);
            imageRect.sizeDelta = new Vector2(96f, 96f);
            itemImage = itemImageSlot.AddComponent<Image>();
            itemImage.preserveAspect = true;
            itemImageSlot.SetActive(false);

            bannerText = MakeText("Banner", itemInner, this.theme.accent, 15, TextAnchor.UpperLeft, bodyFont);
            bannerText.fontStyle = FontStyle.Bold;
            titleText = MakeText("Title", itemInner, this.theme.paperText, 26, TextAnchor.UpperLeft, bodyFont);
            titleText.fontStyle = FontStyle.Bold;
            metaText = MakeText("Meta", itemInner, this.theme.paperText, 15, TextAnchor.UpperLeft, monoFont);

            itemScrollRoot = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
            itemScrollRoot.transform.SetParent(itemInner, false);
            itemScroll = itemScrollRoot.GetComponent<ScrollRect>();
            itemScroll.horizontal = false;
            itemScroll.movementType = ScrollRect.MovementType.Clamped;
            itemScroll.scrollSensitivity = 28f;
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(itemScrollRoot.transform, false);
            Stretch(viewport.GetComponent<RectTransform>());
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 40f);
            itemBodyText = MakeText("Body", content.transform, this.theme.paperText, 18, TextAnchor.UpperLeft, bodyFont);
            itemBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            itemBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch(itemBodyText.rectTransform);
            itemBodyText.rectTransform.anchorMin = new Vector2(0f, 1f);
            itemBodyText.rectTransform.anchorMax = new Vector2(1f, 1f);
            itemBodyText.rectTransform.pivot = new Vector2(0.5f, 1f);
            itemScroll.viewport = viewport.GetComponent<RectTransform>();
            itemScroll.content = contentRect;

            var itemClose = MakeButton("CloseItem", itemInner, "关闭", this.theme, bodyFont, onCloseItem, out itemCloseText);
            itemCloseImage = itemClose.GetComponent<Image>();
            var closeRect = itemCloseImage.rectTransform;
            closeRect.anchorMin = new Vector2(1f, 0f);
            closeRect.anchorMax = new Vector2(1f, 0f);
            closeRect.pivot = new Vector2(1f, 0f);
            closeRect.anchoredPosition = new Vector2(-16f, 14f);
            closeRect.sizeDelta = new Vector2(156f, 36f);

            itemTag = MakeImage("ItemTag", itemRoot.transform, Color.white, out var itemTagRect);
            ApplyArt(itemTag, this.theme.nameTag, false);
            itemTagRect.anchorMin = new Vector2(0f, 1f);
            itemTagRect.anchorMax = new Vector2(0f, 1f);
            itemTagRect.pivot = new Vector2(0f, 1f);
            itemTagRect.anchoredPosition = new Vector2(28f, 36f);
            itemTagRect.sizeDelta = new Vector2(317f, 55f);
            itemTag.gameObject.SetActive(false);
            itemRoot.SetActive(false);
        }

        public void Dispose()
        {
            if (bodyFont != null)
                Font.textureRebuilt -= OnFontRebuilt;
            if (root != null)
                UnityEngine.Object.Destroy(root);
        }

        void OnFontRebuilt(Font font)
        {
            if (font != bodyFont && font != monoFont)
                return;
            if (CanvasUpdateRegistry.IsRebuildingGraphics() || CanvasUpdateRegistry.IsRebuildingLayout())
                return;
            RefreshText(continueText);
            RefreshText(itemCloseText);
            RefreshText(nameText);
            RefreshText(lineText);
            RefreshText(titleText);
            RefreshText(itemBodyText);
        }

        public void HideAll()
        {
            HideLine();
            HideItem();
            SetPrompt("");
            SetBlocker(false);
        }

        public void SetBlocker(bool open)
        {
            if (blocker != null)
                blocker.SetActive(open);
        }

        public void SetPrompt(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            promptRoot.SetActive(show);
            promptText.text = show ? text : "";
        }

        public void ShowLine(string speaker, string body, Sprite portrait, string continueLabel)
        {
            dialogueRoot.SetActive(true);
            SetFrame(true);
            nameText.text = speaker ?? "";
            lineText.text = body ?? "";
            continueText.text = string.IsNullOrEmpty(continueLabel) ? "继续" : continueLabel;
            RefreshText(continueText);

            bool hasPortrait = !IsProtagonistSpeaker(speaker) && portrait != null;
            portraitSlot.SetActive(hasPortrait);
            if (hasPortrait)
                portraitImage.sprite = portrait;

            // 立绘已挪到画面中央，对话框正文始终满宽排版。
            var bodyRect = lineText.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 0f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.offsetMin = new Vector2(42f, 51f);
            bodyRect.offsetMax = new Vector2(-120f, -34f);
        }

        static bool IsProtagonistSpeaker(string speaker)
        {
            if (string.IsNullOrWhiteSpace(speaker))
                return false;
            string name = speaker.Trim();
            return name == "你"
                || name == "玩家"
                || name == "主角"
                || string.Equals(name, "Player", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Protagonist", StringComparison.OrdinalIgnoreCase);
        }

        public void SetLinePresentation(float alpha, float lift)
        {
            if (dialogueGroup == null)
                return;
            dialogueGroup.alpha = alpha;
            if (frameGroup != null)
                frameGroup.alpha = itemRoot != null && itemRoot.activeSelf ? 1f : alpha;
            var rect = dialogueRoot.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, lift);
        }

        public void SetItemPresentation(float alpha, float lift)
        {
            if (itemGroup == null)
                return;
            itemGroup.alpha = alpha;
            bool full = itemPanel.anchorMin == Vector2.zero && itemPanel.anchorMax == Vector2.one;
            itemPanel.anchoredPosition = full ? Vector2.zero : new Vector2(0f, 24f + lift);
        }

        public void HideLine()
        {
            if (dialogueRoot != null)
                dialogueRoot.SetActive(false);
            if (portraitSlot != null)
                portraitSlot.SetActive(false);
            if (itemRoot == null || !itemRoot.activeSelf)
                SetFrame(false);
        }

        void SetFrame(bool open)
        {
            if (frameRoot == null)
                return;
            var image = frameRoot.GetComponent<Image>();
            frameRoot.SetActive(open && image.sprite != null);
            if (!open)
                return;
            if (frameGroup != null)
                frameGroup.alpha = 1f;
            if (itemRoot != null && itemRoot.activeSelf)
                frameRoot.transform.SetAsLastSibling();
            else
                frameRoot.transform.SetSiblingIndex(dialogueRoot.transform.GetSiblingIndex());
        }

        public void ShowItem(StoryItemDefinition item, bool obtained)
        {
            itemRoot.SetActive(true);
            SetFrame(true);
            bool document = item == null || item.layout == StoryItemLayout.Document;
            bool note = item != null && item.layout == StoryItemLayout.Note;
            bannerText.text = obtained ? "已获得" : "";
            titleText.text = item != null ? item.title : "";
            metaText.text = item != null ? item.meta : "";
            itemBodyText.text = item != null ? item.body : "";
            itemCloseText.text = document ? "关闭文档" : "关闭";
            PrepareFont(bannerText);
            PrepareFont(titleText);
            PrepareFont(metaText);
            PrepareFont(itemBodyText);
            RefreshText(itemCloseText);

            bool hasImage = item != null && item.image != null;
            itemImageSlot.SetActive(hasImage);
            if (hasImage)
                itemImage.sprite = item.image;

            var artText = new Color(179f / 255f, 173f / 255f, 172f / 255f, 1f);
            if (document)
            {
                itemChrome.sprite = null;
                itemChrome.type = Image.Type.Simple;
                itemChrome.color = new Color(0.10f, 0.08f, 0.09f, 1f);
                itemPaper.color = Color.black;
                itemPanel.anchorMin = new Vector2(0.5f, 0.5f);
                itemPanel.anchorMax = new Vector2(0.5f, 0.5f);
                itemPanel.pivot = new Vector2(0.5f, 0.5f);
                itemPanel.offsetMin = Vector2.zero;
                itemPanel.offsetMax = Vector2.zero;
                itemPanel.anchoredPosition = new Vector2(0f, 24f);
                itemPanel.sizeDelta = new Vector2(576f, 448f) * (1.5f * Mathf.Sqrt(1.5f));
                itemBodyText.color = artText;
                titleText.color = artText;
                metaText.color = artText;
                bannerText.color = new Color(161f / 255f, 139f / 255f, 143f / 255f, 1f);
                itemBodyText.fontSize = 20;
                titleText.fontSize = 28;
                titleText.alignment = TextAnchor.UpperLeft;
                itemStripe.gameObject.SetActive(true);
                itemStripe.color = new Color(161f / 255f, 139f / 255f, 143f / 255f, 1f);
                itemGrain.gameObject.SetActive(false);
                itemTag.gameObject.SetActive(false);
                titleText.transform.SetParent(itemPaper.transform, false);
                itemCloseImage.color = new Color(0.16f, 0.14f, 0.16f, 1f);
                itemCloseText.color = artText;
                itemCloseText.fontSize = 20;
            }
            else if (note)
            {
                RestorePaperChrome();
                itemPaper.color = theme.note;
                itemBodyText.color = theme.noteText;
                titleText.color = theme.noteText;
                metaText.color = theme.noteText;
                itemStripe.color = new Color(0.55f, 0.42f, 0.24f, 1f);
                itemPanel.sizeDelta = new Vector2(440f, 230f);
            }
            else
            {
                RestorePaperChrome();
                itemPaper.color = theme.badge;
                itemBodyText.color = theme.paperText;
                titleText.color = theme.paperText;
                metaText.color = theme.paperText;
                itemStripe.color = theme.badgeStripe;
                itemPanel.sizeDelta = new Vector2(440f, 250f);
            }

            float left = hasImage ? 136f : (document ? 40f : 28f);
            float panelW = itemPanel.sizeDelta.x;
            float panelH = itemPanel.sizeDelta.y;
            float textW = Mathf.Max(120f, panelW - left - 28f);
            PlaceBox(bannerText.rectTransform, left, -14f, textW, 22f);
            PlaceBox(titleText.rectTransform, left, -38f, textW, document ? 40f : 36f);
            PlaceBox(metaText.rectTransform, left, document ? -80f : -76f, textW, 24f);
            bannerText.maskable = false;
            titleText.maskable = false;
            metaText.maskable = false;
            var stripe = itemStripe.rectTransform;
            stripe.sizeDelta = new Vector2(document ? 18f : 10f, panelH);

            var scrollRect = itemScrollRoot.GetComponent<RectTransform>();
            float scrollTop = document ? 112f : 104f;
            float scrollBottom = 62f;
            float scrollH = Mathf.Max(48f, panelH - scrollTop - scrollBottom);
            PlaceBox(scrollRect, left, -scrollTop, textW, scrollH);
            itemScroll.verticalScrollbar = null;
            var closeRect = itemCloseImage.rectTransform;
            closeRect.sizeDelta = document ? new Vector2(168f, 40f) : new Vector2(156f, 36f);
            closeRect.anchoredPosition = new Vector2(-16f, 14f);
            var content = itemScroll.content;
            float width = Mathf.Max(80f, textW - 8f);
            var bodyRect = itemBodyText.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(0f, 1f);
            bodyRect.pivot = new Vector2(0f, 1f);
            bodyRect.anchoredPosition = Vector2.zero;
            bodyRect.sizeDelta = new Vector2(width, 40f);
            if (document)
                FitDocumentBody(width, scrollH);
            else
                itemBodyText.lineSpacing = 1f;
            Canvas.ForceUpdateCanvases();
            float height = document ? scrollH : Mathf.Max(scrollH, itemBodyText.preferredHeight + 8f);
            bodyRect.sizeDelta = new Vector2(width, height);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(width, height);
            Canvas.ForceUpdateCanvases();
            itemScroll.verticalNormalizedPosition = 1f;
            content.anchoredPosition = Vector2.zero;
            itemGroup.alpha = 1f;
            titleText.SetAllDirty();
            itemBodyText.SetAllDirty();
        }

        public void HideItem()
        {
            if (itemRoot != null)
                itemRoot.SetActive(false);
            if (dialogueRoot == null || !dialogueRoot.activeSelf)
                SetFrame(false);
        }

        void RestorePaperChrome()
        {
            itemPanel.anchorMin = new Vector2(0.5f, 0.5f);
            itemPanel.anchorMax = new Vector2(0.5f, 0.5f);
            itemPanel.pivot = new Vector2(0.5f, 0.5f);
            itemPanel.offsetMin = Vector2.zero;
            itemPanel.offsetMax = Vector2.zero;
            itemPanel.anchoredPosition = new Vector2(0f, 24f);
            itemChrome.sprite = null;
            itemChrome.type = Image.Type.Simple;
            itemChrome.color = new Color(0.35f, 0.33f, 0.28f, 1f);
            var closeRect = itemCloseImage.rectTransform;
            closeRect.anchoredPosition = new Vector2(-16f, 14f);
            itemStripe.gameObject.SetActive(true);
            itemGrain.gameObject.SetActive(true);
            itemTag.gameObject.SetActive(false);
            titleText.transform.SetParent(itemPaper.transform, false);
            titleText.alignment = TextAnchor.UpperLeft;
            titleText.fontSize = 26;
            itemBodyText.fontSize = 18;
            itemCloseImage.color = theme.button;
            itemCloseText.color = theme.buttonText;
            itemCloseText.fontSize = 18;
            bannerText.color = theme.accent;
        }

        static void PlaceBox(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void PrepareFont(Text text)
        {
            if (text == null || text.font == null || string.IsNullOrEmpty(text.text))
                return;
            text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
        }

        static void ApplyArt(Image image, Sprite sprite, bool raycast)
        {
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.useSpriteMesh = false;
            image.preserveAspect = false;
            image.raycastTarget = raycast && sprite != null;
            image.enabled = sprite != null;
        }

        static void PlaceDesign(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void PlaceBottomRight(RectTransform rect, float right, float bottom)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-right, bottom);
            rect.sizeDelta = new Vector2(120f, 36f);
        }

        void FitDocumentBody(float width, float targetHeight)
        {
            itemBodyText.lineSpacing = 1f;
            int best = 20;
            int low = 20;
            int high = 72;
            while (low <= high)
            {
                int mid = (low + high) / 2;
                if (BodyHeight(width, mid) <= targetHeight)
                {
                    best = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            float height = BodyHeight(width, best);
            itemBodyText.lineSpacing = height > 1f ? Mathf.Min(targetHeight / height, 1.45f) : 1f;
        }

        float BodyHeight(float width, int fontSize)
        {
            itemBodyText.fontSize = fontSize;
            if (itemBodyText.font != null && !string.IsNullOrEmpty(itemBodyText.text))
                itemBodyText.font.RequestCharactersInTexture(itemBodyText.text, fontSize, itemBodyText.fontStyle);
            itemBodyText.rectTransform.sizeDelta = new Vector2(width, 40f);
            Canvas.ForceUpdateCanvases();
            return itemBodyText.preferredHeight + 8f;
        }

        static GameObject MakePanel(string name, Transform parent, Color fill, Color border, out RectTransform inner)
        {
            var outer = MakeImage(name, parent, border, out _);
            var innerImage = MakeImage("Inner", outer.transform, fill, out inner);
            Stretch(inner, 2f, 2f, 2f, 2f);
            innerImage.raycastTarget = true;
            return outer.gameObject;
        }

        static Image MakeImage(string name, Transform parent, Color color, out RectTransform rect)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            rect = go.GetComponent<RectTransform>();
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        static RawImage MakeRaw(string name, Transform parent, Texture texture, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var raw = go.GetComponent<RawImage>();
            raw.texture = texture;
            raw.color = color;
            raw.uvRect = new Rect(0f, 0f, 8f, 48f);
            return raw;
        }

        static Text MakeText(string name, Transform parent, Color color, int size, TextAnchor anchor, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static GameObject MakeButton(string name, Transform parent, string label, StoryUiTheme theme, Font font, Action click, out Text text)
        {
            var image = MakeImage(name, parent, theme.button, out _);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.9f, 0.92f, 1f);
            colors.pressedColor = new Color(0.75f, 0.78f, 0.8f, 1f);
            button.colors = colors;
            if (click != null)
                button.onClick.AddListener(() => click());
            text = MakeText("Label", image.transform, theme.buttonText, 18, TextAnchor.MiddleCenter, font);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var labelRect = text.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.offsetMin = new Vector2(6f, 2f);
            labelRect.offsetMax = new Vector2(-6f, -2f);
            RefreshText(text);
            return image.gameObject;
        }

        static void RefreshText(Text text)
        {
            if (text == null)
                return;
            if (text.font != null && !string.IsNullOrEmpty(text.text))
                text.font.RequestCharactersInTexture(text.text, text.fontSize, text.fontStyle);
            text.SetAllDirty();
        }

        static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        static Font LoadFont(string[] names)
        {
            Font font = Font.CreateDynamicFontFromOSFont(names, 32);
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return font;
        }

        static Texture2D Grain()
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Bilinear;
            var random = new System.Random(2000);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    float n = (float)random.NextDouble();
                    texture.SetPixel(x, y, new Color(n, n, n, n > 0.72f ? 0.35f : 0.05f));
                }
            }

            texture.Apply();
            return texture;
        }
    }
}
