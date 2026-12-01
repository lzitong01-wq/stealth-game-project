using System;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 敌人与玩家之间的全局事件。正式版的慢动作 QTE、扣血都可以直接订阅。
    /// 订阅方要在 OnDisable 里取消订阅。
    /// </summary>
    public static class StealthSignals
    {
        public static event Action<StealthConfirmInfo> PlayerConfirmed;
        public static event Action<StealthHitInfo> PlayerHit;
        public static event Action<StealthNoiseInfo> NoiseEmitted;
        public static event Action<StealthIntelInfo> IntelShared;
        public static event Action<EnemyHealthInfo> EnemyDamaged;
        public static event Action<EnemyHealthInfo> EnemyDied;

        public static void RaisePlayerConfirmed(StealthConfirmInfo info)
        {
            PlayerConfirmed?.Invoke(info);
        }

        public static void RaisePlayerHit(StealthHitInfo info)
        {
            PlayerHit?.Invoke(info);
        }

        public static void RaiseNoise(StealthNoiseInfo info)
        {
            NoiseEmitted?.Invoke(info);
        }

        public static void RaiseIntel(StealthIntelInfo info)
        {
            IntelShared?.Invoke(info);
        }

        public static void RaiseEnemyDamaged(EnemyHealthInfo info)
        {
            EnemyDamaged?.Invoke(info);
        }

        public static void RaiseEnemyDied(EnemyHealthInfo info)
        {
            EnemyDied?.Invoke(info);
        }
    }

    public enum StealthNoiseKind
    {
        Footstep,
        Sprint,
        CrouchStart,
        Vault,
        ItemUse,
        ThrowLanding
    }

    public struct StealthNoiseInfo
    {
        public Vector3 position;
        public StealthNoiseKind kind;
        public bool tracksPlayer;
        public UnityEngine.Object source;
        public float time;
    }

    public struct StealthIntelInfo
    {
        public EnemyAgent sender;
        public Vector3 cluePosition;
        public float time;
    }

    public struct EnemyHealthInfo
    {
        public EnemyAgent enemy;
        public string instanceId;
        public float amount;
        public float remaining;
        public UnityEngine.Object source;
        public float time;
    }

    /// <summary>
    /// 玩家动作和道具把声音交给敌人。正式角色在动作发生的那一帧调用这里。
    /// </summary>
    public static class StealthNoise
    {
        public static void Emit(Vector3 position, StealthNoiseKind kind, bool tracksPlayer, UnityEngine.Object source)
        {
            StealthSignals.RaiseNoise(new StealthNoiseInfo
            {
                position = position,
                kind = kind,
                tracksPlayer = tracksPlayer,
                source = source,
                time = Time.time
            });
        }
    }
}
