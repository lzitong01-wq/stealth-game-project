using UnityEngine;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 集中音效挂点。场景里放一个即可；各系统通过 StealthAudioHub.Active 调用。
    /// Clip 可先空着，之后再往 Inspector 拖资源。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Audio/Stealth Audio Hub")]
    public class StealthAudioHub : MonoBehaviour
    {
        public static StealthAudioHub Active { get; private set; }

        [Header("SFX")]
        public AudioClip[] footsteps;
        public AudioClip doorOpen;
        public AudioClip elevatorDoor;
        public AudioClip stealthAttack;
        public AudioClip monsterGurgle;
        public AudioClip tvStatic;
        public AudioClip bgm;

        [Header("VO / PA")]
        public AudioClip officeBroadcast;

        [Header("Volumes")]
        [Range(0f, 1f)] public float sfxVolume = 0.85f;
        [Range(0f, 1f)] public float voiceVolume = 0.9f;
        [Range(0f, 1f)] public float musicVolume = 0.28f;

        AudioSource oneShot;
        AudioSource music;
        int footstepIndex;

        void Awake()
        {
            Active = this;
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;

            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = true;
            music.spatialBlend = 0f;

            ApplySoundDesignDefaults();
        }

        /// <summary>按音效规则补默认 clip（Resources/SFX）。已有 Inspector 赋值则保留。</summary>
        public void ApplySoundDesignDefaults()
        {
            AudioClip tunnel = StealthSfxLibrary.Load(StealthSfxLibrary.FootstepTunnel);
            if (tunnel != null && (footsteps == null || footsteps.Length == 0 || footsteps[0] == null))
                footsteps = new[] { tunnel };

            if (doorOpen == null)
                doorOpen = StealthSfxLibrary.Load(StealthSfxLibrary.DoorWoodenSlide);

            if (elevatorDoor == null)
                elevatorDoor = StealthSfxLibrary.Load(StealthSfxLibrary.ElevatorDingOpen);

            if (tvStatic == null)
                tvStatic = StealthSfxLibrary.Load(StealthSfxLibrary.TvStaticLong);

            // 规则：怪物不使用咕噜声
            monsterGurgle = null;
        }

        public void PlayMonsterGurgle(Vector3 worldPos)
        {
            // 音效规则：怪物不播咕噜
        }

        void OnEnable()
        {
            Active = this;
        }

        void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        public void PlayFootstep(Vector3 worldPos, bool sprint = false)
        {
            AudioClip clip = NextFootstep();
            if (clip == null)
                return;
            float vol = sprint ? sfxVolume : sfxVolume * 0.75f;
            AudioSource.PlayClipAtPoint(clip, worldPos, vol);
        }

        public void PlayDoorOpen(Vector3 worldPos)
        {
            PlayAt(doorOpen, worldPos, sfxVolume);
        }

        public void PlayElevatorDoor(Vector3 worldPos)
        {
            PlayAt(elevatorDoor, worldPos, sfxVolume);
        }

        public void PlayStealthAttack(Vector3 worldPos)
        {
            PlayAt(stealthAttack, worldPos, sfxVolume);
        }

        public void PlayTvStatic(Vector3 worldPos)
        {
            PlayAt(tvStatic, worldPos, sfxVolume * 0.55f);
        }

        public void PlayOfficeBroadcastOnce()
        {
            if (officeBroadcast == null || oneShot == null)
                return;
            oneShot.PlayOneShot(officeBroadcast, voiceVolume);
        }

        public void PlayBgm()
        {
            if (bgm == null || music == null)
                return;
            if (music.clip == bgm && music.isPlaying)
                return;
            music.clip = bgm;
            music.volume = musicVolume;
            music.Play();
        }

        public void StopBgm()
        {
            if (music != null)
                music.Stop();
        }

        AudioClip NextFootstep()
        {
            if (footsteps == null || footsteps.Length == 0)
                return null;
            AudioClip clip = footsteps[footstepIndex % footsteps.Length];
            footstepIndex++;
            return clip;
        }

        static void PlayAt(AudioClip clip, Vector3 worldPos, float volume)
        {
            if (clip == null)
                return;
            AudioSource.PlayClipAtPoint(clip, worldPos, Mathf.Clamp01(volume));
        }
    }
}
