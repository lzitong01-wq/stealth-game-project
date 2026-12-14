using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StealthPrototype
{
    /// <summary>
    /// 玩家死亡：全黑遮罩，中央「死亡」与「重新开始」按钮。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerDeathUi : MonoBehaviour
    {
        public OfficeSession session;
        public PrototypePlayerController player;

        GameObject root;
        bool shown;

        void Awake()
        {
            if (session == null)
                session = GetComponent<OfficeSession>();
            if (session == null)
                session = FindObjectOfType<OfficeSession>();
            if (player == null && session != null)
                player = session.player;
            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
        }

        void Update()
        {
            if (player == null)
            {
                player = session != null ? session.player : FindObjectOfType<PrototypePlayerController>();
                if (player == null)
                    return;
            }

            bool dead = player.IsDead;
            if (dead == shown)
                return;

            if (dead)
                Show();
            else
                Hide();
        }

        void OnDestroy()
        {
            if (root != null)
                Destroy(root);
        }

        void Show()
        {
            EnsureUi();
            root.SetActive(true);
            shown = true;
        }

        void Hide()
        {
            if (root != null)
                root.SetActive(false);
            shown = false;
        }

        void Restart()
        {
            if (session == null)
                session = FindObjectOfType<OfficeSession>();
            if (session != null)
                session.ResetLevel();
            Hide();
        }

        void EnsureUi()
        {
            if (root != null)
                return;

            if (EventSystem.current == null)
            {
                var events = new GameObject("DeathEventSystem");
                events.AddComponent<EventSystem>();
                events.AddComponent<StandaloneInputModule>();
            }

            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" },
                64);
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            root = new GameObject("DeathUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
            black.transform.SetParent(root.transform, false);
            var blackRect = black.GetComponent<RectTransform>();
            blackRect.anchorMin = Vector2.zero;
            blackRect.anchorMax = Vector2.one;
            blackRect.offsetMin = Vector2.zero;
            blackRect.offsetMax = Vector2.zero;
            black.GetComponent<Image>().color = Color.black;

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(root.transform, false);
            var titleRect = titleGo.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 0.5f);
            titleRect.anchorMax = new Vector2(0.5f, 0.5f);
            titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.anchoredPosition = new Vector2(0f, 48f);
            titleRect.sizeDelta = new Vector2(640f, 120f);
            var title = titleGo.GetComponent<Text>();
            title.font = font;
            title.fontSize = 72;
            title.alignment = TextAnchor.MiddleCenter;
            title.color = Color.white;
            title.text = "死亡";
            title.raycastTarget = false;

            var buttonGo = new GameObject("Restart", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(root.transform, false);
            var buttonRect = buttonGo.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(0f, -56f);
            buttonRect.sizeDelta = new Vector2(220f, 56f);
            var buttonImage = buttonGo.GetComponent<Image>();
            buttonImage.color = new Color(0.18f, 0.18f, 0.2f, 1f);
            var button = buttonGo.GetComponent<Button>();
            button.targetGraphic = buttonImage;
            button.onClick.AddListener(Restart);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(buttonGo.transform, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var label = labelGo.GetComponent<Text>();
            label.font = font;
            label.fontSize = 28;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.text = "重新开始";
            label.raycastTarget = false;

            root.SetActive(false);
        }
    }
}
