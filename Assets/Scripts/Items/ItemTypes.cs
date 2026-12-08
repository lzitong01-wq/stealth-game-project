using System;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具效果类型（对齐策划案 5.3 道具系统 &amp; 5.4.1 敌人处理手段 &amp; 2.2/5.2 体验需求）。
    /// </summary>
    public enum ItemEffectType
    {
        None = 0,
        /// <summary>诱敌声响 — 落地发 ThrowLanding 噪声，引开听觉/视觉敌人</summary>
        Lure = 1,
        /// <summary>强光致停/眩晕 — 前方锥形范围施加失能，尊重敌人 immuneToFlash</summary>
        Stun = 2,
        /// <summary>麻痹/触电 — 布置类陷阱触发失能，位于通电/积水区触发电水高额伤害</summary>
        Paralyze = 3,
        /// <summary>背后暗杀 — 贴符咒 / 插 U 盘，调用 EnemyAgent.TryBackstab</summary>
        Backstab = 4,
        /// <summary>精神舒缓贴 — 恢复受击状态并消退屏幕边缘红框</summary>
        SanRecovery = 5,
        /// <summary>视野侦测 — 有限次透视场上敌人的朝向与警戒状态</summary>
        VisionScan = 6
    }

    /// <summary>
    /// 道具使用方式。
    /// </summary>
    public enum ItemUsageType
    {
        /// <summary>投掷类：未使用 → 实体飞行中 → 实体碰撞后 → 已使用</summary>
        Throwable = 0,
        /// <summary>布置类：未使用 → 已布置未使用 → 已布置已使用 → 已使用</summary>
        Placeable = 1,
        /// <summary>即时类：强光、背后暗杀、视野侦测等立即判定</summary>
        Instant = 2,
        /// <summary>消耗类：精神舒缓贴等直接作用于主角</summary>
        Consumable = 3
    }

    /// <summary>
    /// 道具状态（完整映射策划案 5.3 定义的 6 种状态）。
    /// </summary>
    public enum ItemState
    {
        Unused = 0,          // 未使用
        Used = 1,            // 已使用
        EntityInFlight = 2,  // 实体飞行中
        EntityCollided = 3,  // 实体碰撞后
        PlacedInactive = 4,  // 已布置未使用
        PlacedActivated = 5  // 已布置已使用
    }

    public static class ItemStateExtensions
    {
        public static string ToChineseLabel(this ItemState state)
        {
            switch (state)
            {
                case ItemState.Unused: return "未使用";
                case ItemState.Used: return "已使用";
                case ItemState.EntityInFlight: return "实体飞行中";
                case ItemState.EntityCollided: return "实体碰撞后";
                case ItemState.PlacedInactive: return "已布置未使用";
                case ItemState.PlacedActivated: return "已布置已使用";
                default: return state.ToString();
            }
        }

        public static string ToChineseLabel(this ItemEffectType effect)
        {
            switch (effect)
            {
                case ItemEffectType.Lure: return "声音诱敌";
                case ItemEffectType.Stun: return "强光致停";
                case ItemEffectType.Paralyze: return "麻痹/触电";
                case ItemEffectType.Backstab: return "背后暗杀";
                case ItemEffectType.SanRecovery: return "精神舒缓";
                case ItemEffectType.VisionScan: return "视野侦测";
                default: return "通用";
            }
        }
    }

    /// <summary>
    /// 背包槽位运行时数据（对应策划案 5.3：数量、效果、状态、作用范围、位置）。
    /// </summary>
    [Serializable]
    public class ItemRuntimeSlot
    {
        public ItemDefinition definition;
        public int quantity;
        public ItemState state = ItemState.Unused;
        public Vector3 lastPosition;

        public string ItemId => definition != null ? definition.itemId : "";
        public ItemEffectType EffectType => definition != null ? definition.effectType : ItemEffectType.None;
        public float EffectRadius => definition != null ? definition.effectRadius : 0f;
        public bool IsEmpty => definition == null || quantity <= 0;

        /// <summary>
        /// 槽位有存量即可使用（投掷或布置上一个实体后，若还有剩余数量仍可继续使用）。
        /// </summary>
        public bool CanUse => definition != null && quantity > 0;

        public void Set(ItemDefinition def, int count)
        {
            definition = def;
            if (def == null)
            {
                quantity = 0;
                state = ItemState.Unused;
                lastPosition = Vector3.zero;
                return;
            }

            int max = Mathf.Max(1, def.maxStack);
            quantity = Mathf.Clamp(count, 0, max);
            state = quantity > 0 ? ItemState.Unused : ItemState.Used;
        }

        public int Add(int amount)
        {
            if (definition == null || amount <= 0)
                return 0;

            int max = Mathf.Max(1, definition.maxStack);
            int space = Mathf.Max(0, max - quantity);
            int added = Mathf.Min(amount, space);
            quantity += added;
            if (quantity > 0 && state == ItemState.Used)
                state = ItemState.Unused;
            return added;
        }

        public bool ConsumeOne()
        {
            if (definition == null || quantity <= 0)
                return false;

            quantity--;
            if (quantity <= 0)
            {
                quantity = 0;
                state = ItemState.Used;
            }

            return true;
        }

        public void Clear()
        {
            definition = null;
            quantity = 0;
            state = ItemState.Unused;
            lastPosition = Vector3.zero;
        }
    }
}
