using UnityEngine;
namespace StealthPrototype
{
    public class RegistrationActionPrompt : MonoBehaviour
    {
        public OfficeSession session;

        GUIStyle subtitleStyle;

        void OnGUI()
        {
            if (!session || !session.player || session.player.IsDead || session.player.IsVaulting) return;
            var player = session.player;

            DrawSubtitle();
            if (StoryDirector.BlocksWorldUse) return;

            string label = player.VaultPrompt;
            if (string.IsNullOrEmpty(label))
            {
                var item = session.FindNearestInteractable();
                if (item != null) label = OfficeSession.FormatInteractPrompt(item);
            }
            if (string.IsNullOrEmpty(label)) return;
            GUI.Box(new Rect(Screen.width * .5f - 130, Screen.height * .78f, 260, 32), label);
        }

        // 线索与交互反馈（session.Say）在关卡1此前没有渲染，导致便签/纸条正文不可见。
        void DrawSubtitle()
        {
            if (string.IsNullOrEmpty(session.Subtitle)) return;
            if (subtitleStyle == null)
            {
                subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    fontSize = 18,
                    padding = new RectOffset(10, 10, 6, 6)
                };
                subtitleStyle.normal.textColor = new Color(1f, 0.96f, 0.84f, 1f);
            }
            float w = Mathf.Min(760f, Screen.width * .72f);
            float h = 58f;
            Rect box = new Rect(Screen.width * .5f - w * .5f, Screen.height * .66f, w, h);
            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.86f);
            GUI.Box(box, GUIContent.none);
            GUI.backgroundColor = prev;
            GUI.Label(box, session.Subtitle, subtitleStyle);
        }
    }
}
