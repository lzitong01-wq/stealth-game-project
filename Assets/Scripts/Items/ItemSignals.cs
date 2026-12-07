using System;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具系统事件载荷（值类型结构体，零 GC 分配，与 StealthSignals 风格保持一致）。
    /// </summary>
    public struct ItemSignalInfo
    {
        public string itemId;
        public string displayName;
        public int slotIndex;
        public int quantity;
        public ItemEffectType effectType;
        public ItemState previousState;
        public ItemState currentState;
        public Vector3 position;
        public float effectRadius;
        public float effectValue;
        public int affectedCount;
        public string message;
        public UnityEngine.Object source;
        public float time;
    }

    /// <summary>
    /// 慢动作 QTE 状态载荷（对接策划案 3.2 战斗循环与 EnemyAgent.ResolveQte）。
    /// </summary>
    public struct ItemQteInfo
    {
        public bool active;
        public bool succeeded;
        public float remainingNormalized;
        public KeyCode triggerKey;
        public string itemName;
        public EnemyAgent enemy;
    }

    /// <summary>
    /// 道具系统全局事件总线，与团队 StealthSignals 并列。
    /// 负责：
    /// 1) 播报道具使用情况（伤害/效果/状态/数量）至总控制系统、UI、剧情系统；
    /// 2) 接收总控制系统的指令（切槽、使用、发放道具）。
    /// 订阅方请在 OnDisable 中取消订阅。
    /// </summary>
    public static class ItemSignals
    {
        // ========== 道具系统 → 总控制系统 / UI / 剧情系统（播报） ==========
        public static event Action<int, ItemRuntimeSlot> SlotSelected;
        public static event Action<ItemSignalInfo> QuantityChanged;
        public static event Action<ItemSignalInfo> StateChanged;
        public static event Action<ItemSignalInfo> ItemUsed;
        public static event Action<ItemSignalInfo> EffectApplied;
        public static event Action<ItemSignalInfo> ItemPickedUp;
        public static event Action<ItemQteInfo> QteChanged;

        // ========== 总控制系统 → 道具系统（指令） ==========
        public static event Action<int> SelectSlotRequested;
        public static event Action<int> UseSlotRequested;
        public static event Action<string, int, bool> GiveItemRequested;

        public static void RaiseSlotSelected(int slotIndex, ItemRuntimeSlot slot)
        {
            SlotSelected?.Invoke(slotIndex, slot);
        }

        public static void RaiseQuantityChanged(ItemSignalInfo info)
        {
            QuantityChanged?.Invoke(info);
        }

        public static void RaiseStateChanged(ItemSignalInfo info)
        {
            StateChanged?.Invoke(info);
        }

        public static void RaiseItemUsed(ItemSignalInfo info)
        {
            ItemUsed?.Invoke(info);
        }

        public static void RaiseEffectApplied(ItemSignalInfo info)
        {
            EffectApplied?.Invoke(info);
        }

        public static void RaiseItemPickedUp(ItemSignalInfo info)
        {
            ItemPickedUp?.Invoke(info);
        }

        public static void RaiseQteChanged(ItemQteInfo info)
        {
            QteChanged?.Invoke(info);
        }

        public static void RequestSelectSlot(int slotIndex)
        {
            SelectSlotRequested?.Invoke(slotIndex);
        }

        public static void RequestUseSlot(int slotIndex)
        {
            UseSlotRequested?.Invoke(slotIndex);
        }

        public static void RequestGiveItem(string itemId, int amount = 1, bool showPopup = true)
        {
            GiveItemRequested?.Invoke(itemId, amount, showPopup);
        }
    }
}
