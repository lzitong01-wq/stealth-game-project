using UnityEngine;

namespace StealthPrototype.Audio
{
    /// <summary>
    /// 从 Resources/SFX 加载音效库约定文件名（音效素材库拷贝）。
    /// </summary>
    public static class StealthSfxLibrary
    {
        public const string FootstepTunnel = "SFX/Footstep_Tunnel";
        public const string DoorWoodenSlide = "SFX/Door_WoodenSlide";
        public const string ElevatorDingOpen = "SFX/Elevator_DingOpen";
        public const string TvStaticLong = "SFX/TV_StaticLong";
        public const string PhoneOfficeRing = "SFX/Phone_OfficeRing";

        public static AudioClip Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
                return null;
            return Resources.Load<AudioClip>(resourcePath);
        }
    }
}
