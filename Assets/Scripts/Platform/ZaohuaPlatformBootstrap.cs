using System.Threading.Tasks;
using UnityEngine;
using Zaohua.Platform;

namespace StealthPrototype.Platform
{
    /// <summary>
    /// 造化平台 SDK 启动入口。仅在 WebGL 播放器中初始化；先声明空能力，后续再按玩法接入。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class ZaohuaPlatformBootstrap : MonoBehaviour
    {
        static bool started;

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
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                await Zaohua.InitializeAsync(new ZaohuaOptions
                {
                    Capabilities = new ZaohuaCapability[0],
                });
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[Zaohua] Initialize failed: " + ex.Message);
            }
#else
            await Task.CompletedTask;
#endif
        }
    }
}
