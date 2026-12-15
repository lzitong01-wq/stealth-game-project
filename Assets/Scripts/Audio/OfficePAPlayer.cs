using System;
using System.Collections;
using StealthPrototype;
using UnityEngine;
using UnityEngine.UI;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 大厅广播循环播放（StartScene / StartScene2）。
    /// 字幕仅在第一次播放时显示一遍，并跟随角色屏幕位置。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Audio/Office PA Player")]
    public class OfficePAPlayer : MonoBehaviour
    {
        [Serializable]
        public class SubtitleCue
        {
            [Tooltip("相对广播 clip 起始的秒数")]
            public float time;
            [Tooltip("「广播：」后面的正文；空字符串表示清字幕")]
            public string body;
        }

        public AudioClip broadcast;
        [Range(0f, 1f)] public float volume = 0.85f;
        [Tooltip("每轮广播结束后的静默间隔（秒）")]
        public float gapSeconds = 4f;
        public bool playOnStart = true;

        [Header("Subtitles")]
        [Tooltip("字幕只在整场第一次播放时显示")]
        public bool showSubtitlesOnce = true;
        [Tooltip("消音哔声在 clip 中的大致时刻")]
        public float censorBeepTime = 2.93f;
        public SubtitleCue[] subtitleCues;
        [Range(18, 48)] public int subtitleFontSize = 28;
        public Color subtitleColor = new Color(0.92f, 0.95f, 0.88f, 1f);
        [Tooltip("跟随的角色；为空则自动找 PrototypePlayerController")]
        public Transform subtitleFollow;
        [Tooltip("相对角色脚底的世界高度偏移")]
        public float subtitleWorldHeight = 0.05f;
        [Tooltip("屏幕像素额外偏移（上为正）")]
        public Vector2 subtitleScreenOffset = new Vector2(0f, 5f);

        AudioSource source;
        Coroutine loopRoutine;
        bool subtitlesConsumed;
        bool subtitleVisible;

        Canvas subtitleCanvas;
        RectTransform subtitleRect;
        Text subtitleLabel;
        bool subtitleBuilt;
        Camera viewCamera;

        void Reset()
        {
            subtitleCues = BuildDefaultCues();
        }

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = volume;

            if (subtitleCues == null || subtitleCues.Length == 0)
                subtitleCues = BuildDefaultCues();

            EnsureSubtitleUi();
            HideSubtitle();
            ResolveFollow();
        }

        void Start()
        {
            ResolveFollow();
            if (playOnStart)
                BeginLoop();
        }

        void LateUpdate()
        {
            if (subtitleVisible)
                UpdateSubtitleScreenPosition();
        }

        void OnDisable()
        {
            StopLoop();
            HideSubtitle();
        }

        public void BeginLoop()
        {
            if (broadcast == null)
            {
                Debug.LogWarning("[OfficePAPlayer] 未指定 broadcast clip。", this);
                return;
            }

            StopLoop();
            loopRoutine = StartCoroutine(LoopBroadcast());
        }

        public void StopLoop()
        {
            if (loopRoutine != null)
            {
                StopCoroutine(loopRoutine);
                loopRoutine = null;
            }

            if (source != null && source.isPlaying)
                source.Stop();
            HideSubtitle();
        }

        IEnumerator LoopBroadcast()
        {
            while (enabled)
            {
                if (broadcast == null)
                    yield break;

                bool showSubs = !showSubtitlesOnce || !subtitlesConsumed;
                if (showSubs && showSubtitlesOnce)
                    subtitlesConsumed = true;

                source.clip = broadcast;
                source.volume = volume;
                source.time = 0f;
                source.Play();

                if (showSubs)
                    yield return PlayWithSubtitles();
                else
                {
                    float wait = Mathf.Max(0.05f, broadcast.length + 0.05f);
                    yield return new WaitForSeconds(wait);
                }

                if (source != null && source.isPlaying)
                    source.Stop();
                HideSubtitle();

                if (gapSeconds > 0f)
                    yield return new WaitForSeconds(gapSeconds);
            }
        }

        IEnumerator PlayWithSubtitles()
        {
            float length = Mathf.Max(0.05f, broadcast.length);
            SubtitleCue[] cues = subtitleCues != null && subtitleCues.Length > 0
                ? (SubtitleCue[])subtitleCues.Clone()
                : BuildDefaultCues();

            Array.Sort(cues, (a, b) => a.time.CompareTo(b.time));

            int cueIndex = 0;
            float elapsed = 0f;
            HideSubtitle();
            ResolveFollow();

            while (elapsed < length + 0.05f)
            {
                while (cueIndex < cues.Length && elapsed + 0.0001f >= cues[cueIndex].time)
                {
                    if (string.IsNullOrEmpty(cues[cueIndex].body))
                        HideSubtitle();
                    else
                        ShowSubtitle(cues[cueIndex].body);
                    cueIndex++;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        void ShowSubtitle(string body)
        {
            EnsureSubtitleUi();
            if (subtitleLabel == null)
                return;
            subtitleLabel.text = "广播：" + body;
            subtitleLabel.gameObject.SetActive(true);
            subtitleVisible = true;
            UpdateSubtitleScreenPosition();
        }

        void HideSubtitle()
        {
            subtitleVisible = false;
            if (subtitleLabel != null)
            {
                subtitleLabel.text = "";
                subtitleLabel.gameObject.SetActive(false);
            }
        }

        void ResolveFollow()
        {
            if (subtitleFollow != null)
                return;
            PrototypePlayerController player = FindObjectOfType<PrototypePlayerController>();
            if (player != null)
                subtitleFollow = player.transform;
        }

        void UpdateSubtitleScreenPosition()
        {
            if (subtitleRect == null)
                return;
            ResolveFollow();
            if (subtitleFollow == null)
                return;

            if (viewCamera == null)
                viewCamera = Camera.main;
            if (viewCamera == null)
                return;

            Vector3 world = subtitleFollow.position + Vector3.up * subtitleWorldHeight;
            Vector3 screen = viewCamera.WorldToScreenPoint(world);
            if (screen.z < 0f)
            {
                subtitleLabel.gameObject.SetActive(false);
                return;
            }

            if (subtitleLabel != null && !subtitleLabel.gameObject.activeSelf && subtitleVisible)
                subtitleLabel.gameObject.SetActive(true);

            screen.x += subtitleScreenOffset.x;
            screen.y += subtitleScreenOffset.y;
            subtitleRect.position = screen;
        }

        void EnsureSubtitleUi()
        {
            if (subtitleBuilt)
                return;
            subtitleBuilt = true;

            GameObject root = new GameObject("OfficePASubtitleCanvas");
            root.transform.SetParent(transform, false);
            subtitleCanvas = root.AddComponent<Canvas>();
            subtitleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            subtitleCanvas.sortingOrder = 80;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            root.AddComponent<GraphicRaycaster>();

            GameObject textGo = new GameObject("Subtitle");
            textGo.transform.SetParent(root.transform, false);
            subtitleRect = textGo.AddComponent<RectTransform>();
            subtitleRect.sizeDelta = new Vector2(900f, 120f);
            subtitleRect.pivot = new Vector2(0.5f, 0f);
            subtitleRect.anchorMin = new Vector2(0.5f, 0.5f);
            subtitleRect.anchorMax = new Vector2(0.5f, 0.5f);
            // 相对角色锚点再上移 5 像素（默认 subtitleScreenOffset.y = 5）
            subtitleRect.anchoredPosition = Vector2.zero;

            subtitleLabel = textGo.AddComponent<Text>();
            subtitleLabel.font = StealthPrototype.UI.UiFont.Get();
            subtitleLabel.fontSize = subtitleFontSize;
            subtitleLabel.alignment = TextAnchor.LowerCenter;
            subtitleLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            subtitleLabel.verticalOverflow = VerticalWrapMode.Overflow;
            subtitleLabel.color = subtitleColor;
            subtitleLabel.raycastTarget = false;

            Shadow shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        SubtitleCue[] BuildDefaultCues()
        {
            float beep = censorBeepTime;
            return new[]
            {
                new SubtitleCue { time = 0.15f, body = "各位同事请注意，为维护█" },
                new SubtitleCue { time = beep, body = "办公区域正常秩序，请于每日九点前完成打卡并佩戴公牌。" },
                new SubtitleCue { time = 8.6f, body = "请勿在走廊内长时间停留或交谈。" },
                new SubtitleCue { time = 12.5f, body = "如遇设备异常，请立即联系行政部，不要自行拆卸。" },
                new SubtitleCue { time = 17.3f, body = "感谢您的配合。" },
            };
        }
    }
}
