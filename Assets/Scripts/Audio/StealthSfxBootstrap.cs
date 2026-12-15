using StealthPrototype;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 进关后按音效规则挂接：关咕噜、电视静电、电话办公室铃声、Hub 默认 clip。
    /// 不改玩法，只补 AudioClip / 开关。
    /// </summary>
    public static class StealthSfxBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void OnAfterSceneLoad()
        {
            EnsureHub();
            DisableMonsterGurgles();
            WireTvs();
            WirePhones();
            WireElevators();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureHub();
            DisableMonsterGurgles();
            WireTvs();
            WirePhones();
            WireElevators();
        }

        static void EnsureHub()
        {
            StealthAudioHub hub = StealthAudioHub.Active;
            if (hub == null)
                hub = Object.FindObjectOfType<StealthAudioHub>();
            if (hub == null)
            {
                GameObject go = new GameObject("StealthAudioHub");
                hub = go.AddComponent<StealthAudioHub>();
            }

            hub.ApplySoundDesignDefaults();
        }

        static void DisableMonsterGurgles()
        {
            MonsterGurgleEmitter[] emitters = Object.FindObjectsOfType<MonsterGurgleEmitter>();
            for (int i = 0; i < emitters.Length; i++)
            {
                if (emitters[i] != null)
                    emitters[i].enabled = false;
            }
        }

        static void WireTvs()
        {
            AudioClip clip = StealthSfxLibrary.Load(StealthSfxLibrary.TvStaticLong);
            if (clip == null)
                return;

            Transform[] all = Object.FindObjectsOfType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null)
                    continue;

                string n = t.name;
                bool isTvRoot = n.IndexOf("LCDTV", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isTvRoot)
                    continue;
                if (t.parent != null
                    && t.parent.name.IndexOf("LCDTV", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                AmbientLoopSource loop = t.GetComponent<AmbientLoopSource>();
                if (loop == null)
                    loop = t.gameObject.AddComponent<AmbientLoopSource>();
                if (loop.clip == null)
                    loop.clip = clip;
                loop.volume = 0.35f;
                loop.playOnStart = true;
                loop.Play();
            }
        }

        static void WirePhones()
        {
            AudioClip clip = StealthSfxLibrary.Load(StealthSfxLibrary.PhoneOfficeRing);
            if (clip == null)
                return;

            Transform[] all = Object.FindObjectsOfType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null)
                    continue;
                string n = t.name;
                if (n.IndexOf("Landline", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("Phone", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (t.parent != null)
                {
                    string p = t.parent.name;
                    if (p.IndexOf("Landline", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || p.IndexOf("Phone", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                }

                // LastScene 结局机不响铃，避免盖过交互/结局曲
                if (string.Equals(SceneManager.GetActiveScene().name, "LastScene", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                AmbientLoopSource loop = t.GetComponent<AmbientLoopSource>();
                if (loop == null)
                    loop = t.gameObject.AddComponent<AmbientLoopSource>();
                loop.clip = clip;
                loop.volume = 0.45f;
                loop.maxDistance = 10f;
                loop.playOnStart = true;
                loop.Play();
            }
        }

        static void WireElevators()
        {
            AudioClip clip = StealthSfxLibrary.Load(StealthSfxLibrary.ElevatorDingOpen);
            if (clip == null)
                return;

            ElevatorDoorAudio[] elevators = Object.FindObjectsOfType<ElevatorDoorAudio>();
            for (int i = 0; i < elevators.Length; i++)
            {
                if (elevators[i] != null && elevators[i].openClip == null)
                    elevators[i].openClip = clip;
            }

            // LevelTransitionPoint 名含 Elevator 时补挂 ElevatorDoorAudio
            LevelTransitionPoint[] points = Object.FindObjectsOfType<LevelTransitionPoint>();
            for (int i = 0; i < points.Length; i++)
            {
                LevelTransitionPoint p = points[i];
                if (p == null)
                    continue;
                if (p.name.IndexOf("Elevator", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                ElevatorDoorAudio audio = p.GetComponent<ElevatorDoorAudio>();
                if (audio == null)
                    audio = p.gameObject.AddComponent<ElevatorDoorAudio>();
                if (audio.openClip == null)
                    audio.openClip = clip;
            }
        }
    }
}
