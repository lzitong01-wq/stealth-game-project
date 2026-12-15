using UnityEngine;

namespace StealthPrototype
{
    public class RegistrationPoint : MonoBehaviour, IOfficeInteractable
    {
        public string label;
        [TextArea] public string message;
        public OfficeDoor gate;
        public OfficeProp card;
        public string Prompt => label;
        public bool CanUse(OfficeSession session) => !gate || gate.IsLocked;

        public void Use(OfficeSession session)
        {
            bool hasCard = (session != null && session.HasKey) || (card != null && card.consumed);
            if (gate && !hasCard)
            {
                session.Say("读卡器亮着红灯。请出示主管门禁卡。", 3f);
                return;
            }
            if (gate)
            {
                gate.Unlock();
                StealthNoise.Emit(transform.position, StealthNoiseKind.ThrowLanding, false, this);
            }
            session.Say(message, 4f);
        }
    }
}
