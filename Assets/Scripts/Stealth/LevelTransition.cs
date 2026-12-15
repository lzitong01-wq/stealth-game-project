using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StealthPrototype
{
    /// <summary>
    /// 关卡切换：淡出后 LoadScene。由 <see cref="LevelTransitionPoint"/> 触发。
    /// </summary>
    public static class LevelTransition
    {
        static Runner runner;

        public static bool IsLoading => runner != null && runner.Busy;

        public static void GoTo(string sceneName, float fadeSeconds = 0.45f, Color? fadeColor = null)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("[LevelTransition] 场景名为空。");
                return;
            }

            if (IsLoading)
                return;

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError("[LevelTransition] 场景未加入 Build Settings 或名称不对：" + sceneName);
                return;
            }

            EnsureRunner();
            runner.Begin(sceneName, Mathf.Max(0f, fadeSeconds), fadeColor ?? Color.black);
        }

        static void EnsureRunner()
        {
            if (runner != null)
                return;

            GameObject go = new GameObject("LevelTransitionRunner");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }

        sealed class Runner : MonoBehaviour
        {
            public bool Busy { get; private set; }

            Canvas canvas;
            Image veil;

            public void Begin(string sceneName, float fadeSeconds, Color fadeColor)
            {
                if (Busy)
                    return;
                Busy = true;
                StartCoroutine(LoadRoutine(sceneName, fadeSeconds, fadeColor));
            }

            IEnumerator LoadRoutine(string sceneName, float fadeSeconds, Color fadeColor)
            {
                EnsureVeil(fadeColor);
                veil.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);

                float t = 0f;
                float dur = Mathf.Max(0.0001f, fadeSeconds);
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / dur;
                    float a = Mathf.Clamp01(t);
                    veil.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, a);
                    yield return null;
                }

                veil.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 1f);
                AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
                if (op == null)
                {
                    Debug.LogError("[LevelTransition] LoadSceneAsync 失败：" + sceneName);
                    Busy = false;
                    Destroy(gameObject);
                    yield break;
                }

                while (!op.isDone)
                    yield return null;

                // 等一帧让新场景 RenderSettings / 灯光生效，避免沿用上一关环境光观感
                yield return null;
                DynamicGI.UpdateEnvironment();

                // 新场景加载后淡入
                t = 0f;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / dur;
                    float a = 1f - Mathf.Clamp01(t);
                    veil.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, a);
                    yield return null;
                }

                Busy = false;
                Destroy(gameObject);
                runner = null;
            }

            void EnsureVeil(Color fadeColor)
            {
                if (canvas != null)
                    return;

                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;
                gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                gameObject.AddComponent<GraphicRaycaster>();

                GameObject panel = new GameObject("Veil", typeof(RectTransform), typeof(Image));
                panel.transform.SetParent(canvas.transform, false);
                RectTransform rt = panel.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                veil = panel.GetComponent<Image>();
                veil.color = new Color(fadeColor.r, fadeColor.g, fadeColor.b, 0f);
                veil.raycastTarget = true;
            }
        }
    }
}
