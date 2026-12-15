using UnityEngine;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 怪物间歇诡异咕噜声挂点。挂在敌人身上，拖 clip 或依赖 StealthAudioHub.monsterGurgle。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Audio/Monster Gurgle Emitter")]
    public class MonsterGurgleEmitter : MonoBehaviour
    {
        public AudioClip gurgleClip;
        public Vector2 intervalRange = new Vector2(4.5f, 9.5f);
        [Range(0f, 1f)] public float volume = 0.65f;
        public float maxDistance = 14f;

        float nextTime;

        void OnEnable()
        {
            // 音效规则：怪物不使用咕噜声
            enabled = false;
        }

        void Update()
        {
            // disabled
        }

        void ScheduleNext()
        {
            float min = Mathf.Min(intervalRange.x, intervalRange.y);
            float max = Mathf.Max(intervalRange.x, intervalRange.y);
            nextTime = Time.time + Random.Range(min, max);
        }

        void PlayOnce()
        {
            AudioClip clip = gurgleClip;
            if (clip == null && StealthAudioHub.Active != null)
                clip = StealthAudioHub.Active.monsterGurgle;
            if (clip == null)
                return;

            GameObject go = new GameObject("MonsterGurgleOneShot");
            go.transform.position = transform.position;
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.2f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.Play();
            Destroy(go, clip.length + 0.1f);
        }
    }
}
