using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 行政处夜班的固定测试点。场景生成和 Play 验收共用这些坐标。
    /// </summary>
    public static class OfficeLayout
    {
        public const float Type1HearRadius = 3.2f;
        public const float Type2IntelRadius = 8f;

        /// <summary>
        /// 仅作编辑器生成/验收默认值。正式关卡以场景里主角 Transform 为准
        /// （PrototypePlayerController 会把场景保存位置记为出生点）。
        /// Level1Team 当前主角约 (-6.40, 2.29, 0.45)。
        /// </summary>
        public static readonly Vector3 PlayerSpawn = new Vector3(-6.3977413f, 2.2886581f, 0.44968033f);
        public static readonly Vector3 Type1Post = new Vector3(8.6f, 0.02f, 12f);
        public static readonly Vector3 VentExit = new Vector3(6.7f, 0.02f, 12f);
        public static readonly Vector3 VentMouth = new Vector3(-12.6f, 0.02f, 4.15f);
        public static readonly Vector3 Type2A = new Vector3(12f, 0.02f, -2.2f);
        public static readonly Vector3 Type2B = new Vector3(17.2f, 0.02f, 0.8f);
        public static readonly Vector3 Type2C = new Vector3(21.2f, 0.02f, -7.4f);
        public static readonly Vector3 CounterSpot = new Vector3(12f, 0.02f, 1.65f);
        public static readonly Vector3 Record = new Vector3(16.8f, 0.02f, 5.3f);
        public static readonly Vector3 ExitPoint = new Vector3(20.4f, 0.02f, 6.8f);
        public static readonly Vector3 WaterCenter = new Vector3(19.4f, 0.05f, -5.4f);
        public static readonly Vector3 BaitSpot = new Vector3(9.4f, 0.02f, 10.4f);
        public static readonly Vector3 LookTarget = new Vector3(7f, 0f, 3.5f);
    }

    public interface IOfficeInteractable
    {
        string Prompt { get; }
        bool CanUse(OfficeSession session);
        void Use(OfficeSession session);
    }
}
