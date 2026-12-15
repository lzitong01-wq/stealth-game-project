using System.Collections;
using StealthPrototype;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StealthPrototype.UI
{
    /// <summary>
    /// opening 动态封面：分层叠加 + 灯光/晃动/故障，点击「开始游戏」进入 StartScene。
    /// 素材：Resources/OpeningCover/{bg,title,character,button}
    /// 画布设计分辨率 1536×1024（交接包）。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/UI/Opening Cover Controller")]
    public class OpeningCoverController : MonoBehaviour
    {
        public const float DesignWidth = 1536f;
        public const float DesignHeight = 1024f;

        [Tooltip("点击开始后加载的场景")]
        public string nextSceneName = "StartScene";
        public float fadeOutSeconds = 0.55f;

        // 热区：交接包左上原点 y:870–954 → Unity 左下原点 y:70–154
        public Rect hotZoneDesign = new Rect(608f, 70f, 320f, 84f);

        Texture2D texBg;
        Texture2D texTitle;
        Texture2D texCharacter;
        Texture2D texButton;

        RectTransform rootRt;
        RawImage bgImage;
        RawImage titleImage;
        RawImage titleGhostR;
        RawImage titleGhostB;
        RawImage characterImage;
        RawImage buttonImage;
        CanvasGroup rootGroup;
        Button startButton;
        HotzonePointer hotzonePointer;

        bool entering;
        float time;
        int frame;
        float lightValue = 1f;
        Vector2 characterBase;
        Vector2 titleBase;
        Vector2 buttonBase;

        static readonly float[] DarkFlashAt = { 1.6f, 3.0f, 4.3f, 5.8f, 7.1f, 8.9f };
        static readonly float[] BrightFlashAt = { 2.9f, 6.2f };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (!string.Equals(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, "opening",
                    System.StringComparison.OrdinalIgnoreCase))
                return;
            if (FindObjectOfType<OpeningCoverController>() != null)
                return;
            GameObject go = new GameObject("OpeningCover");
            go.AddComponent<OpeningCoverController>();
        }

        void Awake()
        {
            EnsureEventSystem();
            LoadTextures();
            BuildUi();
        }

        void Update()
        {
            if (entering || rootRt == null)
                return;

            // 点击屏幕任意位置即可开始
            if (Input.GetMouseButtonDown(0) || Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                OnStartClicked();
                return;
            }

            time += Time.unscaledDeltaTime;
            frame = Mathf.FloorToInt(time * 24f);

            lightValue = EvaluateLight(time);
            float crt = ((frame % 137) <= 1) ? 0.82f : 1f;
            float lv = Mathf.Clamp(lightValue * crt, 0.38f, 1.14f);

            if (bgImage != null)
                bgImage.color = new Color(lv, lv, lv, 1f);

            // 人物：同灯光 + 低频小幅晃动
            float swayX = 1.8f * Mathf.Sin(2f * Mathf.PI * time * 0.55f);
            float swayY = 1.0f * Mathf.Sin(2f * Mathf.PI * time * 0.83f);
            if (characterImage != null)
            {
                characterImage.rectTransform.anchoredPosition = characterBase + new Vector2(swayX, swayY);
                characterImage.color = new Color(lv, lv, lv, 1f);
            }

            TickTitleGlitch();
            TickButtonGlitch();
        }

        void LoadTextures()
        {
            texBg = Resources.Load<Texture2D>("OpeningCover/bg");
            texTitle = Resources.Load<Texture2D>("OpeningCover/title");
            texCharacter = Resources.Load<Texture2D>("OpeningCover/character");
            texButton = Resources.Load<Texture2D>("OpeningCover/button");
            if (texBg == null || texTitle == null || texCharacter == null || texButton == null)
                Debug.LogError("[OpeningCover] Resources/OpeningCover 缺层：需要 bg/title/character/button", this);
        }

        void BuildUi()
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGo = new GameObject("OpeningCoverCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, 100);

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
                scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignWidth, DesignHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();

            GameObject root = new GameObject("OpeningCoverRoot", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(canvas.transform, false);
            rootRt = root.GetComponent<RectTransform>();
            StretchFull(rootRt);
            rootGroup = root.GetComponent<CanvasGroup>();
            rootGroup.alpha = 1f;

            bgImage = MakeLayer(root.transform, "Bg", texBg, 0);
            titleImage = MakeLayer(root.transform, "Title", texTitle, 1);
            titleGhostR = MakeLayer(root.transform, "TitleGhostR", texTitle, 1);
            titleGhostB = MakeLayer(root.transform, "TitleGhostB", texTitle, 1);
            characterImage = MakeLayer(root.transform, "Character", texCharacter, 2);
            buttonImage = MakeLayer(root.transform, "Button", texButton, 3);

            titleGhostR.color = new Color(1f, 0.15f, 0.15f, 0f);
            titleGhostB.color = new Color(0.15f, 0.35f, 1f, 0f);
            titleGhostR.raycastTarget = false;
            titleGhostB.raycastTarget = false;

            titleBase = Vector2.zero;
            characterBase = Vector2.zero;
            buttonBase = Vector2.zero;

            // 全屏透明点击层：点屏幕任意位置开始
            GameObject hotGo = new GameObject("StartAnywhere", typeof(RectTransform), typeof(Image), typeof(Button));
            hotGo.transform.SetParent(root.transform, false);
            hotGo.transform.SetAsLastSibling();
            RectTransform hotRt = hotGo.GetComponent<RectTransform>();
            StretchFull(hotRt);

            Image hotImg = hotGo.GetComponent<Image>();
            hotImg.color = new Color(1f, 1f, 1f, 0.001f);
            hotImg.raycastTarget = true;

            startButton = hotGo.GetComponent<Button>();
            startButton.targetGraphic = hotImg;
            startButton.onClick.AddListener(OnStartClicked);
            hotzonePointer = hotGo.AddComponent<HotzonePointer>();

            // 相机背景纯黑，避免露缝
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }
        }

        RawImage MakeLayer(Transform parent, string name, Texture2D tex, int sibling)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            go.transform.SetSiblingIndex(sibling);
            RectTransform rt = go.GetComponent<RectTransform>();
            StretchFull(rt);
            RawImage img = go.GetComponent<RawImage>();
            img.texture = tex;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        float EvaluateLight(float t)
        {
            // 10 秒循环：基础呼吸 2.5s×4 便于无缝
            float breath = 0.88f + 0.17f * Mathf.Sin(2f * Mathf.PI * t / 2.5f);
            float loopT = t % 10f;
            float dark = 0f;
            for (int i = 0; i < DarkFlashAt.Length; i++)
            {
                float d = Mathf.Abs(loopT - DarkFlashAt[i]);
                if (d > 5f)
                    d = 10f - d;
                if (d < 0.22f)
                {
                    float u = 1f - d / 0.22f;
                    dark = Mathf.Max(dark, u * (0.88f - 0.46f));
                }
            }

            float bright = 0f;
            for (int i = 0; i < BrightFlashAt.Length; i++)
            {
                float d = Mathf.Abs(loopT - BrightFlashAt[i]);
                if (d > 5f)
                    d = 10f - d;
                if (d < 0.10f)
                {
                    float u = 1f - d / 0.10f;
                    bright = Mathf.Max(bright, u * 0.18f);
                }
            }

            return breath - dark + bright;
        }

        void TickTitleGlitch()
        {
            if (titleImage == null)
                return;

            bool burst = (frame % 9) <= 4;
            float breath = 1f + 2f * Mathf.Abs(Mathf.Sin(frame * 0.35f));

            if (burst)
            {
                float shift = ((frame * 17) % 90) - 45f; // -45..45 伪随机位移
                titleImage.rectTransform.anchoredPosition = titleBase + new Vector2(shift * 0.35f, 0f);
                float flash = ((frame * 13) % 100) < 60 ? (40f + (frame % 70)) / 255f : 0f;
                float c = Mathf.Clamp01(1f + flash);
                titleImage.color = new Color(c, c, c, 1f);

                float chroma = 9f;
                titleGhostR.rectTransform.anchoredPosition = titleBase + new Vector2(chroma, 0f);
                titleGhostB.rectTransform.anchoredPosition = titleBase + new Vector2(-chroma, 0f);
                titleGhostR.color = new Color(1f, 0.2f, 0.2f, 0.55f);
                titleGhostB.color = new Color(0.2f, 0.35f, 1f, 0.55f);
            }
            else
            {
                titleImage.rectTransform.anchoredPosition = titleBase;
                titleImage.color = Color.white;
                float chroma = breath;
                titleGhostR.rectTransform.anchoredPosition = titleBase + new Vector2(chroma, 0f);
                titleGhostB.rectTransform.anchoredPosition = titleBase + new Vector2(-chroma, 0f);
                titleGhostR.color = new Color(1f, 0.2f, 0.2f, 0.18f);
                titleGhostB.color = new Color(0.2f, 0.35f, 1f, 0.18f);
            }
        }

        void TickButtonGlitch()
        {
            if (buttonImage == null)
                return;

            bool chromaHit = (frame % 47) <= 1;
            bool darkHit = (frame % 61) <= 1;

            float ax = chromaHit ? 3f : 0f;
            buttonImage.rectTransform.anchoredPosition = buttonBase + new Vector2(ax, 0f);

            float a = darkHit ? 0.45f : 1f;
            if (hotzonePointer != null && hotzonePointer.Hovered)
                a = Mathf.Min(a, 0.92f);
            if (hotzonePointer != null && hotzonePointer.Pressed)
                a = 0.6f;

            buttonImage.color = new Color(1f, 1f, 1f, a);
        }

        void OnStartClicked()
        {
            if (entering)
                return;
            entering = true;
            if (startButton != null)
                startButton.interactable = false;
            StartCoroutine(EnterGame());
        }

        IEnumerator EnterGame()
        {
            // 按下反馈：按钮短暂错位变暗
            if (buttonImage != null)
            {
                buttonImage.rectTransform.anchoredPosition = buttonBase + new Vector2(3f, 0f);
                buttonImage.color = new Color(1f, 1f, 1f, 0.6f);
            }

            yield return new WaitForSecondsRealtime(0.05f);

            float dur = Mathf.Max(0.05f, fadeOutSeconds);
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / dur;
                if (rootGroup != null)
                    rootGroup.alpha = 1f - Mathf.Clamp01(t);
                yield return null;
            }

            if (rootGroup != null)
                rootGroup.alpha = 0f;

            string scene = string.IsNullOrEmpty(nextSceneName) ? "StartScene" : nextSceneName;
            LevelTransition.GoTo(scene, fadeSeconds: 0.35f, fadeColor: Color.black);
        }

        static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null)
                return;
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }

        sealed class HotzonePointer : MonoBehaviour,
            IPointerEnterHandler, IPointerExitHandler,
            IPointerDownHandler, IPointerUpHandler
        {
            public bool Hovered { get; private set; }
            public bool Pressed { get; private set; }

            public void OnPointerEnter(PointerEventData eventData) => Hovered = true;
            public void OnPointerExit(PointerEventData eventData)
            {
                Hovered = false;
                Pressed = false;
            }

            public void OnPointerDown(PointerEventData eventData) => Pressed = true;
            public void OnPointerUp(PointerEventData eventData) => Pressed = false;
        }
    }
}
