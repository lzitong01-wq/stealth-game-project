using UnityEngine;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 电梯门音效挂点。交互开门时调用 PlayOpen()，或勾选 playOnEnable。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Audio/Elevator Door Audio")]
    public class ElevatorDoorAudio : MonoBehaviour
    {
        public AudioClip openClip;
        [Range(0f, 1f)] public float volume = 0.9f;
        public bool playOnEnable;

        void OnEnable()
        {
            if (playOnEnable)
                PlayOpen();
        }

        [ContextMenu("Play Open")]
        public void PlayOpen()
        {
            AudioClip clip = openClip;
            if (clip == null && StealthAudioHub.Active != null)
                clip = StealthAudioHub.Active.elevatorDoor;
            if (clip == null)
                clip = StealthSfxLibrary.Load(StealthSfxLibrary.ElevatorDingOpen);
            if (clip == null)
                return;
            // 叮咚后开门：与「开灯再开门」时机对齐的专用电梯开门音效（仅音频）
            AudioSource.PlayClipAtPoint(clip, transform.position, volume);
        }
    }
}
