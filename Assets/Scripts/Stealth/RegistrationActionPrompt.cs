using StealthPrototype.UI;
using UnityEngine;

namespace StealthPrototype
{
    public class RegistrationActionPrompt : MonoBehaviour
    {
        public OfficeSession session;

        GUIStyle subtitleStyle;
        GUIStyle promptStyle;
        GUIStyle promptBoxStyle;

        void OnGUI()
        {
            if (!session || !session.player || session.player.IsDead || session.player.IsVaulting) return;
            var player = session.player;

            EnsureStyles();
            DrawSubtitle();
            if (StoryDirector.BlocksWorldUse) return;

            string label = player.VaultPrompt;
            if (string.IsNullOrEmpty(label))
            {
                var item = session.FindNearestInteractable();
                if (item != null) label = OfficeSession.FormatInteractPrompt(item);
            }
            if (string.IsNullOrEmpty(label)) return;

            UiFont.Request(label, promptStyle.fontSize);
            Rect box = new Rect(Screen.width * .5f - 160, Screen.height * .78f, 320, 36);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.86f);
            GUI.Box(box, GUIContent.none, promptBoxStyle);
            GUI.backgroundColor = prev;
            GUI.Label(box, label, promptStyle);
        }

        // 线索与交互反馈（session.Say）字幕条。
        void DrawSubtitle()
        {
            if (string.IsNullOrEmpty(session.Subtitle)) return;
            EnsureStyles();
            UiFont.Request(session.Subtitle, subtitleStyle.fontSize);
            float w = Mathf.Min(760f, Screen.width * .72f);
            float h = 58f;
            Rect box = new Rect(Screen.width * .5f - w * .5f, Screen.height * .66f, w, h);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.86f);
            GUI.Box(box, GUIContent.none, promptBoxStyle);
            GUI.backgroundColor = prev;
            GUI.Label(box, session.Subtitle, subtitleStyle);
        }

        void EnsureStyles()
        {
            if (subtitleStyle != null && promptStyle != null && promptBoxStyle != null)
                return;

            Font font = UiFont.Get();
            subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = 18,
                padding = new RectOffset(10, 10, 6, 6)
            };
            subtitleStyle.normal.textColor = new Color(1f, 0.96f, 0.84f, 1f);

            promptStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                fontSize = 18,
                padding = new RectOffset(8, 8, 4, 4)
            };
            promptStyle.normal.textColor = Color.white;

            promptBoxStyle = new GUIStyle(GUI.skin.box)
            {
                font = font
            };
        }
    }
}
