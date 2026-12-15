using UnityEngine;

namespace StealthPrototype.UI
{
    /// <summary>
    /// WebGL 可用的 UI 字体：优先 Resources 内嵌中文字体，避免 OS 字体在浏览器里缺汉字。
    /// </summary>
    public static class UiFont
    {
        const string ResourcesPath = "Fonts/ChineseUI";
        static Font cached;

        public static Font Get()
        {
            if (cached != null)
                return cached;

            cached = Resources.Load<Font>(ResourcesPath);
            if (cached != null)
                return cached;

#if !UNITY_WEBGL || UNITY_EDITOR
            cached = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" },
                32);
#endif
            if (cached == null)
                cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (cached == null)
                cached = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return cached;
        }

        public static void Request(string text, int size = 32, FontStyle style = FontStyle.Normal)
        {
            var font = Get();
            if (font == null || string.IsNullOrEmpty(text))
                return;
            font.RequestCharactersInTexture(text, size, style);
        }
    }
}
