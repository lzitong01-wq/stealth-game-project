using System;

namespace Zaohua.Platform
{
    public enum ZaohuaCapability
    {
        GameLoading,
        GameLifecycle,
        UserCurrent,
        Storage,
        StudioLogging,
    }

    public enum ZaohuaLogLevel
    {
        Debug,
        Info,
        Warn,
        Error,
    }

    [Serializable]
    public sealed class ZaohuaUser
    {
        [UnityEngine.SerializeField] private string id;
        [UnityEngine.SerializeField] private string name;
        [UnityEngine.SerializeField] private string avatar;

        public string Id { get { return id ?? string.Empty; } }
        public string Name { get { return name ?? string.Empty; } }
        public string Avatar { get { return string.IsNullOrEmpty(avatar) ? null : avatar; } }
    }

    internal static class ZaohuaWireNames
    {
        internal static string Capability(ZaohuaCapability capability)
        {
            switch (capability)
            {
                case ZaohuaCapability.GameLoading: return "game.loading";
                case ZaohuaCapability.GameLifecycle: return "game.lifecycle";
                case ZaohuaCapability.UserCurrent: return "user.current";
                case ZaohuaCapability.Storage: return "storage";
                case ZaohuaCapability.StudioLogging: return "studio.logging";
                default: throw new ArgumentOutOfRangeException("capability");
            }
        }

        internal static string LogLevel(ZaohuaLogLevel level)
        {
            switch (level)
            {
                case ZaohuaLogLevel.Debug: return "debug";
                case ZaohuaLogLevel.Info: return "info";
                case ZaohuaLogLevel.Warn: return "warn";
                case ZaohuaLogLevel.Error: return "error";
                default: throw new ArgumentOutOfRangeException("level");
            }
        }
    }
}
