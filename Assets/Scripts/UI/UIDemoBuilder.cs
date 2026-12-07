using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 办公室怪谈 · UI 组装 Demo。
///
/// 用法：
///  - 直接点 Play：会自动在空场景里搭出整套 UI。
///  - 或在编辑器里执行菜单 Tools &gt; UI Kit &gt; 生成 Demo UI 到场景，
///    把层级真正写进场景，方便在 Inspector 里逐项查看、微调。
///
/// 所有坐标来自 UITheme（设计稿 1536×1024，左上原点）。
/// 画布只在整数倍下缩放，绝不使用 1.5 倍等非整数倍率。
/// </summary>
public class UIDemoBuilder : MonoBehaviour
{
    [Header("自动组装")]
    [Tooltip("Awake 时自动搭建整套 UI；关闭后可手动调用 Build()")]
    public bool autoBuildOnAwake = true;

    [Header("示例内容（英文，避免缺中文字体显示为方块）")]
    public string speakerText = "UNSEEN NARRATOR";
    [TextArea(2, 4)]
    public string dialogueText = "SORRY, I HAVEN'T HEARD YOU CALLING.";

    [Header("调试")]
    [Tooltip("显示 1536×1024 参考网格，便于核对坐标")]
    public bool showGrid = false;

    const int DW = UITheme.DesignWidth;   // 1536
    const int DH = UITheme.DesignHeight;  // 1024

    Transform _root;
    Canvas    _canvas;

    void Awake()
    {
        if (autoBuildOnAwake) Build();
    }

    /// <summary>幂等：重复调用会先清掉上次生成的内容。</summary>
    public void Build()
    {
        var old = transform.Find("_Generated");
        if (old != null)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) DestroyImmediate(old.gameObject);
            else
#endif
                Destroy(old.gameObject);
        }

        var gen = new GameObject("_Generated");
        gen.transform.SetParent(transform, false);
        _root = gen.transform;

        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(_root, false);
        var crt = canvasGo.GetComponent<RectTransform>();
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = Vector2.zero;
        crt.offsetMax = Vector2.zero;

        _canvas = canvasGo.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 10;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = ComputeIntegerScale();
        scaler.referencePixelsPerUnit = 1f;

        var layer = canvasGo.transform;

        // ── 参考网格（可选）──────────────────────────────
        if (showGrid) BuildGrid(layer);

        // ── 外框：四条 2px 亮线 + 四角角标 ────────────────
        BuildFrame(layer);

        // ── 叙述者标签 ──────────────────────────────────
        BuildTag(layer);

        // ── 对白面板 ────────────────────────────────────
        BuildDialogue(layer);

        // ── EventSystem（若场景里没有）──────────────────
        if (FindFirst<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }
    }

    /// <summary>兼容 Unity 2023+ 的 FindAnyObjectByType 改名。</summary>
    public static T FindFirst<T>() where T : Object
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindAnyObjectByType<T>();
#else
        return Object.FindObjectOfType<T>();
#endif
    }

    /// <summary>整数倍缩放：min(宽/1536, 高/1024) 向下取整，最小 1。</summary>
    static int ComputeIntegerScale()
    {
        float sw = Screen.width, sh = Screen.height;
        if (sw <= 0 || sh <= 0) return 1;
        int s = Mathf.FloorToInt(Mathf.Min(sw / DW, sh / DH));
        return Mathf.Max(1, s);
    }

    // ── 组件工厂 ─────────────────────────────────────────

    /// <summary>x,y,w,h 均为设计稿左上原点坐标。锚点固定在画布左上角。</summary>
    static RectTransform Place(string name, Transform parent, int x, int y, int w, int h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static Image MakeImage(string name, Transform parent, int x, int y, int w, int h,
                           Color color, Sprite sprite = null, Image.Type type = Image.Type.Simple)
    {
        var rt = Place(name, parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        if (sprite != null) { img.sprite = sprite; img.type = type; }
        return img;
    }

    static Sprite LoadSprite(string file)
    {
        var s = Resources.Load<Sprite>("UI/" + file);
        if (s == null) Debug.LogError("[UI Kit] 找不到切图 Resources/UI/" + file + ".png，请确认已重新导入。");
        return s;
    }

    // ── 各部分构建 ────────────────────────────────────────

    void BuildFrame(Transform parent)
    {
        var c = (Color)UITheme.Frame;
        int x = UITheme.FrameX, y = UITheme.FrameY, w = UITheme.FrameW, h = UITheme.FrameH;
        MakeImage("Frame_Top",    parent, x, y,     w, 2, c);
        MakeImage("Frame_Bottom", parent, x, y+h-2, w, 2, c);
        MakeImage("Frame_Left",   parent, x, y,     2, h, c);
        MakeImage("Frame_Right",  parent, x+w-2, y, 2, h, c);

        var corner = LoadSprite("frame_corner_tl");
        if (corner == null) return;
        int cs = UITheme.CornerSize;
        int ox = 9, oy = 9; // 角标相对画框线外扩 9px（设计稿量得）

        var tl = MakeImage("Corner_TL", parent, x-ox,      y-oy,      cs, cs, Color.white, corner);
        var tr = MakeImage("Corner_TR", parent, x+w-cs+ox, y-oy,      cs, cs, Color.white, corner);
        var bl = MakeImage("Corner_BL", parent, x-ox,      y+h-cs+oy, cs, cs, Color.white, corner);
        var br = MakeImage("Corner_BR", parent, x+w-cs+ox, y+h-cs+oy, cs, cs, Color.white, corner);

        tr.rectTransform.localScale = new Vector3(-1, 1,  1);
        bl.rectTransform.localScale = new Vector3( 1,-1,  1);
        br.rectTransform.localScale = new Vector3(-1,-1,  1);
    }

    void BuildTag(Transform parent)
    {
        var sprite = LoadSprite("tag_narrator");
        var tag = MakeImage("Tag_Narrator", parent, UITheme.TagX, UITheme.TagY, UITheme.TagW, UITheme.TagH,
                            Color.white, sprite, Image.Type.Sliced);

        // 色散三层文字：红左偏 1px / 青右偏 1px / 主体居中
        int tx = UITheme.TagX + 18, ty = UITheme.TagY + 16;
        var layer = tag.transform;
        BuildChromaticText("Speaker", layer, speakerText, tx - UITheme.TagX, ty - UITheme.TagY,
                           UITheme.TagW - 30, UITheme.TagH - 12, 16, TextAnchor.MiddleLeft);
    }

    void BuildDialogue(Transform parent)
    {
        var sprite = LoadSprite("panel_dialogue");
        var dlg = MakeImage("Panel_Dialogue", parent, UITheme.DlgX, UITheme.DlgY, UITheme.DlgW, UITheme.DlgH,
                            Color.white, sprite, Image.Type.Sliced);

        int tx = UITheme.DlgX + UITheme.TextPaddingLeft;
        int ty = UITheme.DlgY + UITheme.TextPaddingTop;
        BuildChromaticText("Dialogue", dlg.transform, dialogueText, tx - UITheme.DlgX, ty - UITheme.DlgY,
                           UITheme.DlgW - UITheme.TextPaddingLeft - 60, UITheme.LineHeight * 2, 20, TextAnchor.UpperLeft);
    }

    /// <summary>三层偏移文字，做出像素游戏的色散感。</summary>
    static void BuildChromaticText(string name, Transform parent, string text, int x, int y,
                                   int w, int h, int fontSize, TextAnchor anchor)
    {
        MakeText(name + "_Red",   parent, x - 1, y, w, h, text, (Color)UITheme.FringeRed,   fontSize, anchor);
        MakeText(name + "_Green", parent, x + 1, y, w, h, text, (Color)UITheme.FringeGreen, fontSize, anchor);
        MakeText(name + "_Main",  parent, x,     y, w, h, text, (Color)UITheme.Text,        fontSize, anchor);
    }

    static Text MakeText(string name, Transform parent, int x, int y, int w, int h,
                         string content, Color color, int fontSize, TextAnchor anchor)
    {
        var rt = Place(name, parent, x, y, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = LoadFont();
        t.text = content;
        t.color = color;
        t.fontSize = fontSize;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = false;
        return t;
    }

    static Font _font;
    static Font LoadFont()
    {
        if (_font != null) return _font;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }

    void BuildGrid(Transform parent)
    {
        var line = new Color(0.3f, 0.8f, 0.75f, 0.25f);
        for (int x = 0; x <= DW; x += 64)
            MakeImage("Grid_V" + x, parent, x, 0, 1, DH, line);
        for (int y = 0; y <= DH; y += 64)
            MakeImage("Grid_H" + y, parent, 0, y, DW, 1, line);
    }
}
