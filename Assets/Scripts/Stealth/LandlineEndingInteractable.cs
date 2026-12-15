using System;
using System.Collections;
using StealthPrototype.Audio;
using StealthPrototype.Items;
using UnityEngine;
using UnityEngine.UI;

namespace StealthPrototype
{
    /// <summary>
    /// LastScene 座机结局：靠近高亮、「按E接通电话，逃离这里」提示，
    /// 推屏后播 OutOfTime 中文字幕，字幕结束后再显示结局文案，最后跳回 opening。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Landline Ending Interactable")]
    public class LandlineEndingInteractable : MonoBehaviour, IOfficeInteractable
    {
        [Serializable]
        public class SubtitleCue
        {
            [Tooltip("相对结局 BGM 起始的秒数")]
            public float time;
            [TextArea]
            public string text;
        }

        public string promptLabel = "按E接通电话，逃离这里";
        [TextArea]
        public string endingText = "或许你以为梦醒了吗";
        [Tooltip("结局结束后跳转的主界面场景名")]
        public string returnSceneName = "opening";
        [Tooltip("可交互/出提示的距离（米）。座机模型缩放很大，需明显大于默认 InteractRange")]
        public float interactRange = 8f;
        public float pushSeconds = 0.85f;
        public float endingFadeSeconds = 0.6f;
        [Tooltip("结局文案完全显示后再停顿多久才跳回主界面")]
        public float endingTextHoldSeconds = 2.2f;
        [Tooltip("字幕播完到结局文案淡入之间的停顿")]
        public float afterSubtitleHoldSeconds = 0.6f;
        [Tooltip("结局音乐/文案结束后，再停顿多久才跳回主界面")]
        public float returnHoldSeconds = 1.2f;
        public Color pushColor = Color.black;
        public float promptHeight = 1.2f;
        public Color promptPanelColor = new Color(0.08f, 0.09f, 0.11f, 0.72f);
        public Color promptTextColor = new Color(0.88f, 0.9f, 0.92f, 0.92f);
        [Tooltip("结局 BGM；为空则从 Resources/Music/OutOfTime_Last34s 加载")]
        public AudioClip endingMusic;
        [Range(0f, 1f)] public float endingMusicVolume = 0.22f;
        [Tooltip("结局叠加的电视噪声；为空则从 Resources/SFX/TV_StaticLong 加载")]
        public AudioClip endingTvNoise;
        [Range(0f, 1f)] public float endingTvNoiseVolume = 0.22f;
        [Tooltip("OutOfTime 末段中文字幕时间轴（相对 BGM 起点）")]
        public SubtitleCue[] lyricCues = CreateDefaultLyricCues();

        public float InteractRange => interactRange > 0.01f ? interactRange : 8f;

        bool used;
        bool promptVisible;
        bool endingBusy;
        Canvas promptCanvas;
        Text promptLabelUi;
        RectTransform promptRoot;
        PrototypePlayerController player;
        OfficeSession session;

        public string Prompt
        {
            get
            {
                if (used || endingBusy)
                    return "";
                return string.IsNullOrEmpty(promptLabel) ? "按E接通电话，逃离这里" : promptLabel;
            }
        }

        public static LandlineEndingInteractable EnsureOn(GameObject host)
        {
            if (host == null)
                return null;

            LandlineEndingInteractable ending = host.GetComponent<LandlineEndingInteractable>();
            if (ending == null)
                ending = host.AddComponent<LandlineEndingInteractable>();
            ending.EnsurePromptReady();
            return ending;
        }

        public void EnsurePromptReady()
        {
            EnsureCollider();
            EnsureHighlight();
            EnsureWorldPrompt();
            HideWorldPrompt();
        }

        /// <summary>水平距离（忽略 FBX 小 MeshCollider 导致 ClosestPoint 永远够不着）。</summary>
        public float PlanarDistance(Vector3 playerPos)
        {
            Vector3 a = playerPos;
            Vector3 b = transform.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void Awake()
        {
            EnsureCollider();
            EnsureHighlight();
            EnsureWorldPrompt();
            HideWorldPrompt();
        }

        void OnEnable()
        {
            EnsureHighlight();
        }

        void OnDisable()
        {
            HideWorldPrompt();
        }

        void LateUpdate()
        {
            if (used || endingBusy)
            {
                HideWorldPrompt();
                return;
            }

            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
            if (session == null)
                session = FindObjectOfType<OfficeSession>();

            if (IsPlayerInRange())
                ShowWorldPrompt();
            else
                HideWorldPrompt();

            if (promptVisible && promptRoot != null)
            {
                Camera cam = Camera.main;
                if (cam != null)
                    promptRoot.rotation = Quaternion.LookRotation(promptRoot.position - cam.transform.position);
            }
        }

        public bool CanUse(OfficeSession officeSession)
        {
            session = officeSession != null ? officeSession : session;
            return !used && !endingBusy;
        }

        public void Use(OfficeSession officeSession)
        {
            session = officeSession != null ? officeSession : session;
            if (used || endingBusy)
                return;

            used = true;
            endingBusy = true;
            HideWorldPrompt();
            StartCoroutine(PushScreenAndEnd());
        }

        IEnumerator PushScreenAndEnd()
        {
            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
            if (player != null)
                player.movementLocked = true;

            // 推屏/文案期间先掐掉全局 BGM，避免和结局曲叠在一起
            SilenceWorldBgm();

            GameObject root = new GameObject("LandlineEndingOverlay");
            DontDestroyOnLoad(root);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32010;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            GameObject veilGo = new GameObject("PushVeil", typeof(RectTransform), typeof(Image));
            veilGo.transform.SetParent(root.transform, false);
            RectTransform veilRt = veilGo.GetComponent<RectTransform>();
            // 推屏：从屏幕下方顶上来盖住画面
            veilRt.anchorMin = new Vector2(0f, 0f);
            veilRt.anchorMax = new Vector2(1f, 0f);
            veilRt.pivot = new Vector2(0.5f, 0f);
            veilRt.sizeDelta = new Vector2(0f, 0f);
            Image veil = veilGo.GetComponent<Image>();
            veil.color = pushColor;
            veil.raycastTarget = true;

            float t = 0f;
            float dur = Mathf.Max(0.05f, pushSeconds);
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / dur;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                veilRt.anchorMax = new Vector2(1f, u);
                veilRt.offsetMin = Vector2.zero;
                veilRt.offsetMax = Vector2.zero;
                yield return null;
            }

            veilRt.anchorMin = Vector2.zero;
            veilRt.anchorMax = Vector2.one;
            veilRt.offsetMin = Vector2.zero;
            veilRt.offsetMax = Vector2.zero;

            // 推屏彻底结束后再播 BGM + 中文字幕；字幕结束后才出结局文案
            yield return null;

            Font uiFont = StealthPrototype.UI.UiFont.Get();

            // 底部歌词字幕
            GameObject subGo = new GameObject("LyricSubtitle", typeof(RectTransform), typeof(Text));
            subGo.transform.SetParent(root.transform, false);
            RectTransform subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.08f, 0.10f);
            subRt.anchorMax = new Vector2(0.92f, 0.28f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            Text subtitle = subGo.GetComponent<Text>();
            subtitle.font = uiFont;
            subtitle.fontSize = 30;
            subtitle.alignment = TextAnchor.MiddleCenter;
            subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            subtitle.verticalOverflow = VerticalWrapMode.Overflow;
            subtitle.raycastTarget = false;
            subtitle.text = "";
            subtitle.color = new Color(0.92f, 0.94f, 0.90f, 0f);

            // 正中央结局文案（先隐藏，等字幕结束后再淡入）
            GameObject textGo = new GameObject("EndingText", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.SetAsLastSibling();
            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.offsetMin = new Vector2(80f, 80f);
            textRt.offsetMax = new Vector2(-80f, -80f);
            textRt.anchoredPosition = Vector2.zero;
            textRt.localScale = Vector3.one;
            Text endingLabel = textGo.GetComponent<Text>();
            endingLabel.font = uiFont;
            endingLabel.fontSize = 42;
            endingLabel.alignment = TextAnchor.MiddleCenter;
            endingLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            endingLabel.verticalOverflow = VerticalWrapMode.Overflow;
            endingLabel.raycastTarget = false;
            endingLabel.text = string.IsNullOrEmpty(endingText) ? "或许你以为梦醒了吗" : endingText;
            endingLabel.color = new Color(1f, 1f, 1f, 0f);

            AudioSource music = null;
            AudioClip bgmClip = endingMusic;
            if (bgmClip == null)
                bgmClip = Resources.Load<AudioClip>("Music/OutOfTime_Last34s");
            if (bgmClip != null)
            {
                music = root.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.loop = false;
                music.spatialBlend = 0f;
                music.priority = 0;
                music.volume = endingMusicVolume;
                music.clip = bgmClip;
                music.Play();
            }
            else
            {
                Debug.LogWarning("[LandlineEnding] 找不到结局 BGM Music/OutOfTime_Last34s", this);
            }

            AudioClip tvClip = endingTvNoise;
            if (tvClip == null)
                tvClip = StealthSfxLibrary.Load(StealthSfxLibrary.TvStaticLong);
            AudioSource tvNoise = null;
            if (tvClip != null)
            {
                tvNoise = root.AddComponent<AudioSource>();
                tvNoise.playOnAwake = false;
                tvNoise.loop = true;
                tvNoise.spatialBlend = 0f;
                tvNoise.priority = 64;
                tvNoise.volume = endingTvNoiseVolume;
                tvNoise.clip = tvClip;
                if (tvClip.length > 0.05f)
                    tvNoise.time = UnityEngine.Random.Range(0f, tvClip.length * 0.85f);
                tvNoise.Play();
            }
            else
            {
                Debug.LogWarning("[LandlineEnding] 找不到电视噪声 SFX/TV_StaticLong", this);
            }

            SubtitleCue[] cues = (lyricCues != null && lyricCues.Length > 0)
                ? lyricCues
                : CreateDefaultLyricCues();
            int cueIndex = 0;
            float musicElapsed = 0f;

            while (music != null ? music.isPlaying : musicElapsed < 34f)
            {
                musicElapsed += Time.unscaledDeltaTime;
                float clock = music != null ? music.time : musicElapsed;

                while (cueIndex < cues.Length && cues[cueIndex] != null && clock >= cues[cueIndex].time)
                {
                    string line = cues[cueIndex].text ?? "";
                    subtitle.text = line;
                    subtitle.color = string.IsNullOrEmpty(line)
                        ? new Color(0.92f, 0.94f, 0.90f, 0f)
                        : new Color(0.92f, 0.94f, 0.90f, 1f);
                    cueIndex++;
                }

                yield return null;
            }

            // 字幕收束
            subtitle.text = "";
            subtitle.color = new Color(0.92f, 0.94f, 0.90f, 0f);

            float afterSub = Mathf.Max(0f, afterSubtitleHoldSeconds);
            if (afterSub > 0f)
                yield return new WaitForSecondsRealtime(afterSub);

            // 字幕之后：正中央结局文案淡入
            t = 0f;
            float fade = Mathf.Max(0.05f, endingFadeSeconds);
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / fade;
                float a = Mathf.Clamp01(t);
                endingLabel.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }

            endingLabel.color = Color.white;

            float hold = Mathf.Max(0f, endingTextHoldSeconds);
            if (hold > 0f)
                yield return new WaitForSecondsRealtime(hold);

            if (tvNoise != null)
                tvNoise.Stop();

            float returnHold = Mathf.Max(0f, returnHoldSeconds);
            if (returnHold > 0f)
                yield return new WaitForSecondsRealtime(returnHold);

            endingBusy = false;

            string scene = string.IsNullOrEmpty(returnSceneName) ? "opening" : returnSceneName;
            if (root != null)
                Destroy(root);

            LevelTransition.GoTo(scene, fadeSeconds: 0.55f, fadeColor: Color.black);
        }

        static SubtitleCue[] CreateDefaultLyricCues()
        {
            // OutOfTime_Last34s：Whisper 词级时间轴对齐 Jim Carrey 口白（相对 clip 起点）
            return new[]
            {
                new SubtitleCue { time = 0.00f, text = "你不敢碰那电台旋钮" },
                new SubtitleCue { time = 1.98f, text = "因为就像歌里说的 你没时间了" },
                new SubtitleCue { time = 5.66f, text = "来不及了 但别惊慌" },
                new SubtitleCue { time = 8.96f, text = "还有更多音乐即将到来" },
                new SubtitleCue { time = 10.16f, text = "在你全身心沉浸在远方那闪烁微光的极乐怀抱前" },
                new SubtitleCue { time = 15.22f, text = "很快你就会被治愈 宽恕 焕然一新" },
                new SubtitleCue { time = 18.10f, text = "摆脱所有创伤 痛苦 内疚与羞愧" },
                new SubtitleCue { time = 20.86f, text = "你甚至可能忘记自己姓甚名谁" },
                new SubtitleCue { time = 23.30f, text = "但在你栖居在那耶和华的殿中 直到永远前" },
                new SubtitleCue { time = 25.98f, text = "您有三十分钟 放松身心听些慢歌" },
                new SubtitleCue { time = 30.76f, text = "在103.5 Dawn FM" },
            };
        }

        static void SilenceWorldBgm()
        {
            // 仅在进入黑屏/结局曲时掐掉跨关 BGM；进 LastScene 探索阶段保持播放
            PersistentWorldBgm.PauseForEnding();
        }

        void OnGUI()
        {
            // 屏幕提示兜底：不依赖 StoryDirector / RegistrationActionPrompt 是否在场景里
            if (used || endingBusy || player == null || player.IsDead)
                return;
            if (!IsPlayerInRange())
                return;

            string label = Prompt;
            if (string.IsNullOrEmpty(label))
                return;

            Font font = StealthPrototype.UI.UiFont.Get();
            StealthPrototype.UI.UiFont.Request(label, 18);
            var style = new GUIStyle(GUI.skin.label)
            {
                font = font,
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18
            };
            style.normal.textColor = Color.white;
            float w = 420f;
            float h = 36f;
            Rect rect = new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.78f, w, h);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.86f);
            GUI.Box(rect, GUIContent.none);
            GUI.backgroundColor = prev;
            GUI.Label(rect, label, style);
        }

        bool IsPlayerInRange()
        {
            if (player == null || player.IsDead)
                return false;
            return PlanarDistance(player.transform.position) <= InteractRange;
        }

        void EnsureCollider()
        {
            // FBX 常带微小 MeshCollider；InteractDistance 会命中它导致永远 out of range。
            // 禁用模型碰撞体，另挂与 interactRange 对齐的触发球（仅作备用，距离以 PlanarDistance 为准）。
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null)
                    continue;
                if (cols[i].gameObject.name == "LandlineInteractTrigger")
                    continue;
                cols[i].enabled = false;
            }

            const string triggerName = "LandlineInteractTrigger";
            Transform existing = transform.Find(triggerName);
            SphereCollider sphere;
            if (existing != null)
            {
                sphere = existing.GetComponent<SphereCollider>();
                if (sphere == null)
                    sphere = existing.gameObject.AddComponent<SphereCollider>();
            }
            else
            {
                GameObject triggerGo = new GameObject(triggerName);
                triggerGo.transform.SetParent(transform, false);
                triggerGo.transform.localPosition = Vector3.zero;
                triggerGo.transform.localRotation = Quaternion.identity;
                triggerGo.transform.localScale = Vector3.one;
                sphere = triggerGo.AddComponent<SphereCollider>();
            }

            float sx = Mathf.Abs(transform.lossyScale.x);
            float sy = Mathf.Abs(transform.lossyScale.y);
            float sz = Mathf.Abs(transform.lossyScale.z);
            float avg = (sx + sy + sz) / 3f;
            if (avg < 0.001f)
                avg = 1f;
            sphere.enabled = true;
            sphere.isTrigger = true;
            sphere.center = Vector3.zero;
            sphere.radius = InteractRange / avg;
        }

        void EnsureHighlight()
        {
            PickupProximityHighlight highlight = GetComponent<PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<PickupProximityHighlight>();
            highlight.outlineColor = new Color(0.55f, 0.45f, 0.85f, 1f);
            highlight.outlineWidth = 0.025f;
            highlight.highlightRange = InteractRange + 0.5f;
        }

        void EnsureWorldPrompt()
        {
            if (promptCanvas != null)
                return;

            GameObject root = new GameObject("LandlineEndingPrompt");
            root.transform.SetParent(transform, false);
            float sy = Mathf.Abs(transform.lossyScale.y);
            if (sy < 0.001f)
                sy = 1f;
            root.transform.localPosition = new Vector3(0f, promptHeight / sy, 0f);

            promptCanvas = root.AddComponent<Canvas>();
            promptCanvas.renderMode = RenderMode.WorldSpace;
            promptCanvas.sortingOrder = 60;

            promptRoot = root.GetComponent<RectTransform>();
            if (promptRoot == null)
                promptRoot = root.AddComponent<RectTransform>();
            promptRoot.sizeDelta = new Vector2(420f, 48f);
            float sx = Mathf.Abs(transform.lossyScale.x);
            float sz = Mathf.Abs(transform.lossyScale.z);
            float avg = (sx + sy + sz) / 3f;
            if (avg < 0.001f)
                avg = 1f;
            promptRoot.localScale = Vector3.one * (0.012f / avg);

            GameObject panelGo = new GameObject("Panel");
            panelGo.transform.SetParent(root.transform, false);
            RectTransform panelRt = panelGo.AddComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            Image panel = panelGo.AddComponent<Image>();
            panel.color = promptPanelColor;
            panel.raycastTarget = false;

            GameObject textGo = new GameObject("Text");
            textGo.transform.SetParent(panelGo.transform, false);
            RectTransform textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 4f);
            textRt.offsetMax = new Vector2(-8f, -4f);

            promptLabelUi = textGo.AddComponent<Text>();
            promptLabelUi.font = StealthPrototype.UI.UiFont.Get();
            promptLabelUi.fontSize = 28;
            promptLabelUi.alignment = TextAnchor.MiddleCenter;
            promptLabelUi.color = promptTextColor;
            promptLabelUi.raycastTarget = false;
            promptLabelUi.text = Prompt;
        }

        void ShowWorldPrompt()
        {
            if (promptCanvas == null)
                EnsureWorldPrompt();
            if (promptLabelUi != null)
                promptLabelUi.text = Prompt;
            if (promptCanvas != null)
                promptCanvas.gameObject.SetActive(true);
            promptVisible = true;
        }

        void HideWorldPrompt()
        {
            promptVisible = false;
            if (promptCanvas != null)
                promptCanvas.gameObject.SetActive(false);
        }
    }
}
