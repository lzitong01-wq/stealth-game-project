using UnityEngine;

/// <summary>
/// 办公室怪谈 · 场景 UI token。
/// 数值与 02_色板/palette.json 一致，改色只改这里。
/// </summary>
public static class UITheme
{
    // ── UI ─────────────────────────────────────────────
    public static readonly Color32 Frame     = new Color32(161, 139, 143, 255); // #A18B8F 画框主亮线 / 标签边框
    public static readonly Color32 FrameDim  = new Color32(141, 117, 127, 255); // #8D757F 画框暗侧（右·下）
    public static readonly Color32 TagBg     = new Color32( 17,  15,  15, 255); // #110F0F 标签底
    public static readonly Color32 Panel     = new Color32(  4,   5,   4, 255); // #040504 对白面板底
    public static readonly Color32 Text      = new Color32(179, 173, 172, 255); // #B3ADAC 正文
    public static readonly Color32 TextDim   = new Color32(122, 115, 112, 255); // #7A7370 次要文字
    public static readonly Color32 Crt       = new Color32( 85, 137, 137, 255); // #558989 CRT 屏光

    // 色散描边（文字左右各偏 1px）
    public static readonly Color32 FringeRed   = new Color32(122,  59,  68, 255); // #7A3B44
    public static readonly Color32 FringeGreen = new Color32( 59, 110, 114, 255); // #3B6E72

    // ── 环境（不要与 UI 混用）─────────────────────────────
    public static readonly Color32 EnvWall   = new Color32(123, 122, 113, 255); // #7B7A71
    public static readonly Color32 EnvFloor  = new Color32(136, 132, 128, 255); // #888480
    public static readonly Color32 EnvDesk   = new Color32(118, 125, 114, 255); // #767D72
    public static readonly Color32 EnvDark   = new Color32( 66,  61,  62, 255); // #423D3E
    public static readonly Color32 EnvShadow = new Color32( 38,  36,  34, 255); // #262422
    public static readonly Color32 EnvBlack  = new Color32(  4,   5,   4, 255); // #040504

    // ── 布局常量（1× 像素值，基准 1536×1024）─────────────
    public const int DesignWidth  = 1536;
    public const int DesignHeight = 1024;

    public const int FrameX = 61,  FrameY = 37,  FrameW = 1420, FrameH = 953;
    public const int CornerSize = 36;
    public const int TagX = 103, TagY = 754, TagW = 317, TagH = 55;
    public const int DlgX = 103, DlgY = 804, DlgW = 1371, DlgH = 186;

    public const int TextPaddingLeft = 52;   // 文字起点 = 面板左 + 52
    public const int TextPaddingTop  = 42;   // 基线 = 面板顶 + 42
    public const int LineHeight      = 24;

    /// <summary>把设计坐标换算成当前画布坐标，强制整数倍。</summary>
    public static Vector2 Scale(float canvasWidth)
        => Vector2.one * Mathf.Max(1f, Mathf.Round(canvasWidth / DesignWidth));
}
