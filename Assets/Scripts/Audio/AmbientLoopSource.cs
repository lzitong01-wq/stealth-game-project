using UnityEngine;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 3D 环境循环音：电视兹拉、怪物咕噜等。挂在物体上，拖好 clip 即可。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("Stealth/Audio/Ambient Loop Source")]
    public class AmbientLoopSource : MonoBehaviour
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.5f;
        public bool playOnStart = true;
        public float minDistance = 1.5f;
        public float maxDistance = 12f;
        [Tooltip("随机起始相位，避免多台电视同步")]
        public bool randomStartTime = true;

        AudioSource source;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
        }

        void Start()
        {
            if (playOnStart)
                Play();
        }

        public void Play()
        {
            if (clip == null || source == null)
                return;
            source.clip = clip;
            source.volume = volume;
            if (randomStartTime && clip.length > 0.05f)
                source.time = Random.Range(0f, clip.length * 0.85f);
            if (!source.isPlaying)
                source.Play();
        }

        public void Stop()
        {
            if (source != null)
                source.Stop();
        }
    }
}
