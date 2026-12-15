using System;
using System.Threading.Tasks;
using UnityEngine;
using Zaohua.Platform;
using ZaohuaSdk = global::Zaohua.Platform.Zaohua;

namespace StealthPrototype.Platform
{
    /// <summary>
    /// 造化平台 SDK：声明 loading + lifecycle，并在可玩后上报 Loaded；pause/resume 真实暂停游戏循环与音频。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class ZaohuaPlatformBootstrap : MonoBehaviour
    {
        static bool started;

        IDisposable lifecycleRegistration;
        GameLifecycleHandler lifecycleHandler;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void EnsureBootstrap()
        {
            if (started) return;
            started = true;
            var go = new GameObject("ZaohuaPlatformBootstrap");
            DontDestroyOnLoad(go);
            go.AddComponent<ZaohuaPlatformBootstrap>();
        }

        async void Start()
        {
            if (!ZaohuaSdk.IsSupported)
            {
                await Task.CompletedTask;
                return;
            }

            try
            {
                await ZaohuaSdk.InitializeAsync(new ZaohuaOptions
                {
                    Capabilities = new[]
                    {
                        ZaohuaCapability.GameLoading,
                        ZaohuaCapability.GameLifecycle,
                    },
                    // Unity WebGL 冷启动较慢，给宿主握手更多时间。
                    RequestTimeout = System.TimeSpan.FromSeconds(120),
                });

                ZaohuaSdk.Game.Loading("{\"scene\":\"bootstrap\"}");

                lifecycleHandler = new GameLifecycleHandler();
                lifecycleRegistration = ZaohuaSdk.Lifecycle.Register(lifecycleHandler);

                // 首帧后认为当前场景已进入可玩边界（WebGL 资源已由 Unity loader 完成）。
                await Task.Yield();
                ZaohuaSdk.Game.Loaded();
            }
            catch (Exception ex)
            {
                Debug.LogError("[Zaohua] Initialize failed: " + ex.Message);
            }
        }

        void OnDestroy()
        {
            lifecycleRegistration?.Dispose();
            lifecycleRegistration = null;
            lifecycleHandler = null;
        }

        sealed class GameLifecycleHandler : IZaohuaLifecycleHandler
        {
            float savedTimeScale = 1f;
            float savedFixedDeltaTime = 0.02f;
            bool savedAudioPause;

            public bool IsPaused { get; private set; }

            public Task PauseAsync()
            {
                if (IsPaused) return Task.CompletedTask;

                savedTimeScale = Time.timeScale;
                savedFixedDeltaTime = Time.fixedDeltaTime;
                savedAudioPause = AudioListener.pause;

                Time.timeScale = 0f;
                AudioListener.pause = true;
                IsPaused = true;
                return Task.CompletedTask;
            }

            public Task ResumeAsync()
            {
                if (!IsPaused) return Task.CompletedTask;

                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
                Time.fixedDeltaTime = savedFixedDeltaTime > 0f ? savedFixedDeltaTime : 0.02f;
                AudioListener.pause = savedAudioPause;
                IsPaused = false;
                return Task.CompletedTask;
            }
        }
    }
}
