using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 全局循环 BGM（Bluerrasai_Puppet）。DontDestroyOnLoad，跨关不断播。
    /// LastScene 进黑屏前继续播；黑屏/结局曲开始时由 LandlineEndingInteractable 暂停。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Audio/Persistent World BGM")]
    public class PersistentWorldBgm : MonoBehaviour
    {
        public const string ClipResourcePath = "Music/Bluerrasai_Puppet";

        static PersistentWorldBgm instance;

        [Range(0f, 1f)] public float volume = 0.28f;

        AudioSource source;
        AudioClip clip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null)
                return;

            GameObject go = new GameObject("PersistentWorldBgm");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PersistentWorldBgm>();
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = volume;

            clip = Resources.Load<AudioClip>(ClipResourcePath);
            if (clip == null)
                Debug.LogWarning("[PersistentWorldBgm] 找不到 Resources/" + ClipResourcePath);

            ApplyForActiveScene();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyForScene(scene.name);
        }

        void ApplyForActiveScene()
        {
            ApplyForScene(SceneManager.GetActiveScene().name);
        }

        void ApplyForScene(string sceneName)
        {
            if (source == null)
                return;

            EnsureClip();
            if (clip == null)
                return;

            source.volume = volume;
            if (source.clip != clip)
                source.clip = clip;

            if (!source.isPlaying)
                source.UnPause();
            if (!source.isPlaying)
                source.Play();
        }

        void EnsureClip()
        {
            if (clip == null)
                clip = Resources.Load<AudioClip>(ClipResourcePath);
            if (source != null && source.clip == null && clip != null)
                source.clip = clip;
        }

        /// <summary>结局推黑屏时暂停；离开结局后由场景加载回调恢复。</summary>
        public static void PauseForEnding()
        {
            if (instance == null || instance.source == null)
                return;
            if (instance.source.isPlaying)
                instance.source.Pause();
        }
    }
}
