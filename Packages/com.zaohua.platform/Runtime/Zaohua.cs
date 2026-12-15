using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace Zaohua.Platform
{
    public static class Zaohua
    {
        private static readonly object Sync = new object();
        private static HashSet<ZaohuaCapability> capabilities =
            new HashSet<ZaohuaCapability>();
        private static string initializationSignature;
        private static Task initializationTask;
        private static TimeSpan requestTimeout = TimeSpan.FromSeconds(10);
        private static bool initialized;
        private static bool loadedReported;
        private static ZaohuaRuntime runtime;
        private static IZaohuaLifecycleHandler lifecycleHandler;
        private static LifecycleRegistration lifecycleRegistration;

        public static bool IsSupported
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static Task InitializeAsync(ZaohuaOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            var normalized = NormalizeOptions(options);
            if (!IsSupported)
            {
                return FailedTask(new ZaohuaException(
                    "PlatformUnavailable",
                    "Zaohua is available only in a Unity WebGL player running in a browser."));
            }
            lock (Sync)
            {
                if (initializationTask != null)
                {
                    if (initializationSignature != normalized.Signature)
                    {
                        return FailedTask(new ZaohuaException(
                            "InitializationConflict",
                            "Zaohua was already initialized with a different capability set or timeout."));
                    }
                    return initializationTask;
                }

                initializationSignature = normalized.Signature;
                requestTimeout = normalized.Timeout;
                capabilities = normalized.Capabilities;
                runtime = ZaohuaRuntime.EnsureInstance();
                initializationTask = InitializeCoreAsync(normalized.CapabilitiesJson);
                return initializationTask;
            }
        }

        public static class Game
        {
            public static void Loading(string detailJson = null)
            {
                RequireCapability(ZaohuaCapability.GameLoading);
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_GameLoading(detailJson);
#endif
            }

            public static void Loaded()
            {
                RequireCapability(ZaohuaCapability.GameLoading);
                if (loadedReported) return;
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_GameLoaded();
#endif
                loadedReported = true;
            }
        }

        public static class Lifecycle
        {
            public static IDisposable Register(IZaohuaLifecycleHandler handler)
            {
                if (handler == null) throw new ArgumentNullException("handler");
                RequireCapability(ZaohuaCapability.GameLifecycle);
                lifecycleRegistration?.Dispose();
                lifecycleHandler = handler;
                lifecycleRegistration = new LifecycleRegistration(handler);
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_RegisterLifecycle(true, handler.IsPaused);
#endif
                return lifecycleRegistration;
            }
        }

        public static class User
        {
            public static async Task<ZaohuaUser> GetCurrentAsync()
            {
                RequireCapability(ZaohuaCapability.UserCurrent);
                var payload = await runtime.RequestAsync(
                    requestId => InvokeWebGL(() => Zaohua_GetCurrentUser(requestId)),
                    requestTimeout);
                var user = JsonUtility.FromJson<ZaohuaUser>(payload);
                if (user == null)
                {
                    throw new ZaohuaException("InvalidResponse", "The platform returned an invalid user.");
                }
                return user;
            }
        }

        public static class Storage
        {
            public static Task<string> GetJsonAsync(string key)
            {
                if (key == null) throw new ArgumentNullException("key");
                RequireCapability(ZaohuaCapability.Storage);
                return runtime.RequestAsync(
                    requestId => InvokeWebGL(() => Zaohua_StorageGet(key, requestId)),
                    requestTimeout);
            }

            public static async Task SetJsonAsync(string key, string json)
            {
                if (key == null) throw new ArgumentNullException("key");
                if (json == null) throw new ArgumentNullException("json");
                RequireCapability(ZaohuaCapability.Storage);
                await runtime.RequestAsync(
                    requestId => InvokeWebGL(() => Zaohua_StorageSet(key, json, requestId)),
                    requestTimeout);
            }
        }

        public static class Studio
        {
            public static void Log(
                ZaohuaLogLevel level,
                string message,
                string detailJson = null)
            {
                if (message == null) throw new ArgumentNullException("message");
                RequireCapability(ZaohuaCapability.StudioLogging);
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_Log(ZaohuaWireNames.LogLevel(level), message, detailJson);
#else
                Debug.unityLogger.Log(ToUnityLogType(level), message);
#endif
            }
        }

        internal static async void HandleLifecycleRequest(string requestId, bool paused)
        {
            var handler = lifecycleHandler;
            if (handler == null) return;
            try
            {
                if (paused) await handler.PauseAsync();
                else await handler.ResumeAsync();
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_CompleteLifecycle(requestId, handler.IsPaused, null);
#endif
            }
            catch (Exception error)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_CompleteLifecycle(requestId, handler.IsPaused, error.Message);
#else
                Debug.LogException(error);
#endif
            }
        }

        internal static void NotifyRuntimeDestroyed(ZaohuaRuntime destroyedRuntime)
        {
            lock (Sync)
            {
                if (runtime != destroyedRuntime) return;
                runtime = null;
                initialized = false;
                initializationTask = null;
                initializationSignature = null;
                lifecycleHandler = null;
                lifecycleRegistration = null;
                loadedReported = false;
            }
        }

        private static async Task InitializeCoreAsync(string capabilitiesJson)
        {
            // Let InitializeAsync publish the shared task before any synchronous failure resets it.
            await Task.Yield();
            try
            {
                await runtime.RequestAsync(
                    requestId => InvokeWebGL(() => Zaohua_Initialize(capabilitiesJson, requestId)),
                    requestTimeout);
                initialized = true;
            }
            catch
            {
                ResetFailedInitialization();
                throw;
            }
        }

        private static void ResetFailedInitialization()
        {
            lock (Sync)
            {
                initialized = false;
                initializationTask = null;
                initializationSignature = null;
            }
        }

        private static void RequireCapability(ZaohuaCapability capability)
        {
            if (!initialized)
            {
                throw new ZaohuaException("NotInitialized", "Call Zaohua.InitializeAsync before using platform APIs.");
            }
            if (!capabilities.Contains(capability))
            {
                throw new ZaohuaException(
                    "CapabilityNotDeclared",
                    "The capability was not declared: " + ZaohuaWireNames.Capability(capability));
            }
        }

        private static NormalizedOptions NormalizeOptions(ZaohuaOptions options)
        {
            if (options.RequestTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException("options", "RequestTimeout must be greater than zero.");
            }
            var values = options.Capabilities ?? new ZaohuaCapability[0];
            var names = values
                .Select(value => ZaohuaWireNames.Capability(value))
                .Distinct()
                .OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
            var capabilitySet = new HashSet<ZaohuaCapability>(values);
            var json = "[" + string.Join(",", names.Select(JsonString)) + "]";
            var signature = json + "|" + options.RequestTimeout.Ticks;
            return new NormalizedOptions(capabilitySet, json, signature, options.RequestTimeout);
        }

        private static string JsonString(string value)
        {
            return "\"" + value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"") + "\"";
        }

        private static void InvokeWebGL(Action action)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            action();
#else
            throw new ZaohuaException(
                "PlatformUnavailable",
                "Zaohua is available only in a Unity WebGL player running in a browser.");
#endif
        }

        private static Task FailedTask(Exception error)
        {
            var completion = new TaskCompletionSource<bool>();
            completion.SetException(error);
            return completion.Task;
        }

        private static LogType ToUnityLogType(ZaohuaLogLevel level)
        {
            switch (level)
            {
                case ZaohuaLogLevel.Warn: return LogType.Warning;
                case ZaohuaLogLevel.Error: return LogType.Error;
                default: return LogType.Log;
            }
        }

        private sealed class LifecycleRegistration : IDisposable
        {
            private readonly IZaohuaLifecycleHandler handler;
            private bool disposed;

            internal LifecycleRegistration(IZaohuaLifecycleHandler handlerValue)
            {
                handler = handlerValue;
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                if (!ReferenceEquals(lifecycleHandler, handler)) return;
                lifecycleHandler = null;
                lifecycleRegistration = null;
#if UNITY_WEBGL && !UNITY_EDITOR
                Zaohua_RegisterLifecycle(false, false);
#endif
            }
        }

        private sealed class NormalizedOptions
        {
            internal NormalizedOptions(
                HashSet<ZaohuaCapability> capabilityValues,
                string capabilitiesJson,
                string signature,
                TimeSpan timeout)
            {
                Capabilities = capabilityValues;
                CapabilitiesJson = capabilitiesJson;
                Signature = signature;
                Timeout = timeout;
            }

            internal HashSet<ZaohuaCapability> Capabilities { get; private set; }
            internal string CapabilitiesJson { get; private set; }
            internal string Signature { get; private set; }
            internal TimeSpan Timeout { get; private set; }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void Zaohua_Initialize(string capabilitiesJson, int requestId);

        [DllImport("__Internal")]
        private static extern void Zaohua_GameLoading(string detailJson);

        [DllImport("__Internal")]
        private static extern void Zaohua_GameLoaded();

        [DllImport("__Internal")]
        private static extern void Zaohua_GetCurrentUser(int requestId);

        [DllImport("__Internal")]
        private static extern void Zaohua_StorageGet(string key, int requestId);

        [DllImport("__Internal")]
        private static extern void Zaohua_StorageSet(string key, string json, int requestId);

        [DllImport("__Internal")]
        private static extern void Zaohua_Log(string level, string message, string detailJson);

        [DllImport("__Internal")]
        private static extern void Zaohua_RegisterLifecycle(bool registered, bool paused);

        [DllImport("__Internal")]
        private static extern void Zaohua_CompleteLifecycle(string requestId, bool paused, string error);
#else
        private static void Zaohua_Initialize(string capabilitiesJson, int requestId) { }
        private static void Zaohua_GetCurrentUser(int requestId) { }
        private static void Zaohua_StorageGet(string key, int requestId) { }
        private static void Zaohua_StorageSet(string key, string json, int requestId) { }
#endif
    }
}
