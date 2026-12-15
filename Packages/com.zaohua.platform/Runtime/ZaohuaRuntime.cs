using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace Zaohua.Platform
{
    internal sealed class ZaohuaRuntime : MonoBehaviour
    {
        internal const string ObjectName = "__ZaohuaPlatformRuntime";

        [Serializable]
        private sealed class BridgeEnvelope
        {
            public int requestId;
            public string type;
            public string payload;
            public string error;
            public string lifecycleRequestId;
            public bool paused;
        }

        private sealed class PendingRequest
        {
            internal readonly TaskCompletionSource<string> Completion =
                new TaskCompletionSource<string>();
        }

        private static ZaohuaRuntime instance;
        private readonly Dictionary<int, PendingRequest> pending =
            new Dictionary<int, PendingRequest>();
        private int nextRequestId;
        private bool shuttingDown;

        internal static ZaohuaRuntime EnsureInstance()
        {
            if (instance != null) return instance;
            var existing = GameObject.Find(ObjectName);
            if (existing != null) instance = existing.GetComponent<ZaohuaRuntime>();
            if (instance != null) return instance;

            var gameObject = new GameObject(ObjectName);
            instance = gameObject.AddComponent<ZaohuaRuntime>();
            DontDestroyOnLoad(gameObject);
            return instance;
        }

        internal Task<string> RequestAsync(Action<int> invoke, TimeSpan timeout)
        {
            if (shuttingDown)
            {
                return FailedTask("RuntimeDisposed", "The Zaohua runtime has been disposed.");
            }

            var requestId = NextRequestId();
            var request = new PendingRequest();
            pending.Add(requestId, request);
            try
            {
                invoke(requestId);
            }
            catch (Exception error)
            {
                pending.Remove(requestId);
                request.Completion.TrySetException(new ZaohuaException(
                    "BridgeInvocationFailed",
                    "The Zaohua WebGL bridge could not be invoked.",
                    error));
            }
            return WaitForRequestAsync(requestId, request, timeout);
        }

        [Preserve]
        public void OnBridgeMessage(string message)
        {
            BridgeEnvelope envelope;
            try
            {
                envelope = JsonUtility.FromJson<BridgeEnvelope>(message);
            }
            catch (Exception error)
            {
                Debug.LogError("Zaohua received an invalid bridge message: " + error.Message);
                return;
            }

            if (envelope == null) return;
            if (envelope.type == "lifecycle")
            {
                Zaohua.HandleLifecycleRequest(envelope.lifecycleRequestId, envelope.paused);
                return;
            }

            PendingRequest request;
            if (!pending.TryGetValue(envelope.requestId, out request)) return;
            pending.Remove(envelope.requestId);
            if (!string.IsNullOrEmpty(envelope.error))
            {
                request.Completion.TrySetException(new ZaohuaException(
                    "BridgeError",
                    envelope.error));
            }
            else
            {
                request.Completion.TrySetResult(envelope.payload ?? "null");
            }
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            shuttingDown = true;
            instance = null;
            foreach (var request in pending.Values)
            {
                request.Completion.TrySetException(new ZaohuaException(
                    "RuntimeDisposed",
                    "The Zaohua runtime was destroyed before the platform request completed."));
            }
            pending.Clear();
            Zaohua.NotifyRuntimeDestroyed(this);
#if UNITY_WEBGL && !UNITY_EDITOR
            Zaohua_Shutdown();
#endif
        }

        private int NextRequestId()
        {
            do
            {
                nextRequestId = nextRequestId == int.MaxValue ? 1 : nextRequestId + 1;
            }
            while (pending.ContainsKey(nextRequestId));
            return nextRequestId;
        }

        private async Task<string> WaitForRequestAsync(
            int requestId,
            PendingRequest request,
            TimeSpan timeout)
        {
            var completed = await Task.WhenAny(request.Completion.Task, Task.Delay(timeout));
            if (completed == request.Completion.Task)
            {
                return await request.Completion.Task;
            }

            pending.Remove(requestId);
            throw new ZaohuaException(
                "RequestTimedOut",
                "The Zaohua platform request timed out after " + timeout.TotalSeconds + " seconds.");
        }

        private static Task<string> FailedTask(string code, string message)
        {
            var completion = new TaskCompletionSource<string>();
            completion.SetException(new ZaohuaException(code, message));
            return completion.Task;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void Zaohua_Shutdown();
#endif
    }
}
