using UnityEngine;
namespace StealthPrototype
{
    public class RegistrationActionPrompt : MonoBehaviour
    {
        public OfficeSession session;
        void OnGUI()
        {
            if (!session || !session.player || session.player.IsDead || session.player.IsVaulting) return;
            var player = session.player;
            string label = player.VaultPrompt;
            if (string.IsNullOrEmpty(label))
            {
                var item = session.FindNearestInteractable();
                if (item != null) label = OfficeSession.FormatInteractPrompt(item);
            }
            if (string.IsNullOrEmpty(label)) return;
            GUI.Box(new Rect(Screen.width * .5f - 130, Screen.height * .78f, 260, 32), label);
        }
    }
}
