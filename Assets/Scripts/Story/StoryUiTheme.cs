using UnityEngine;

namespace StealthPrototype
{
    [CreateAssetMenu(menuName = "Stealth/Story UI Theme", fileName = "StoryUiTheme")]
    public class StoryUiTheme : ScriptableObject
    {
        [Header("对话界面切图")]
        public Sprite dialogueFrame;
        public Sprite nameTag;
        public Sprite dialoguePanel;

        public Color panel = new Color(0.16f, 0.18f, 0.20f, 0.96f);
        public Color panelBorder = new Color(0.56f, 0.60f, 0.64f, 1f);
        public Color nameColor = new Color(0.93f, 0.94f, 0.95f, 1f);
        public Color bodyColor = new Color(0.78f, 0.81f, 0.83f, 1f);
        public Color button = new Color(0.22f, 0.25f, 0.28f, 1f);
        public Color buttonText = new Color(0.90f, 0.92f, 0.93f, 1f);
        public Color prompt = new Color(0.12f, 0.14f, 0.16f, 0.92f);
        public Color promptText = new Color(0.91f, 0.92f, 0.93f, 1f);
        public Color accent = new Color(0.55f, 0.22f, 0.22f, 1f);
        public Color paper = new Color(0.86f, 0.84f, 0.78f, 0.98f);
        public Color paperText = new Color(0.16f, 0.16f, 0.15f, 1f);
        public Color badge = new Color(0.82f, 0.84f, 0.86f, 0.98f);
        public Color badgeStripe = new Color(0.28f, 0.36f, 0.44f, 1f);
        public Color note = new Color(0.89f, 0.86f, 0.74f, 0.98f);
        public Color noteText = new Color(0.22f, 0.18f, 0.14f, 1f);
        public float fadeSeconds = 0.12f;
    }
}
