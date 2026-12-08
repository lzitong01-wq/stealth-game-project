using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具库，与团队 EnemyLibrary 同构。
    /// 若场景未手动绑定资产，可调用 CreateRuntimeDefaults() 自动生成符合策划案的 6 种标准道具。
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        public List<ItemDefinition> items = new List<ItemDefinition>();

        readonly Dictionary<string, ItemDefinition> lookup = new Dictionary<string, ItemDefinition>();
        bool indexed;

        public void RebuildIndex()
        {
            lookup.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                ItemDefinition def = items[i];
                if (def != null && !string.IsNullOrEmpty(def.itemId))
                    lookup[def.itemId] = def;
            }
            indexed = true;
        }

        public ItemDefinition GetById(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return null;
            if (!indexed)
                RebuildIndex();
            lookup.TryGetValue(itemId, out ItemDefinition def);
            return def;
        }

        public ItemDefinition GetByEffect(ItemEffectType effectType)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null && items[i].effectType == effectType)
                    return items[i];
            }
            return null;
        }

        /// <summary>
        /// 按《策划案（梳理版）》自动构建运行时默认道具库，保证旧场景开箱即用。
        /// </summary>
        public static ItemCatalog CreateRuntimeDefaults()
        {
            ItemCatalog catalog = CreateInstance<ItemCatalog>();
            catalog.name = "RuntimeDefaultItemCatalog";

            // 1. 投掷诱饵（对应 5.4.1 声音吸引 + 6.2 可投掷吸引注意力道具）
            ItemDefinition bait = CreateInstance<ItemDefinition>();
            bait.itemId = "bait";
            bait.displayName = "金属文具盒";
            bait.shortBadge = "诱饵";
            bait.ruleDescription = "员工手册第10条：请勿在走廊内敲击隔板、墙面或管道。\n\n扔出后落地发出清脆回声，听觉与视觉型同事都会转向落点排查，不暴露你的位置。";
            bait.useToast = "掷出金属文具盒。";
            bait.effectToast = "声响已引出注意。";
            bait.usageType = ItemUsageType.Throwable;
            bait.effectType = ItemEffectType.Lure;
            bait.maxStack = 3;
            bait.cooldown = 0.7f;
            bait.effectRadius = 4.0f;
            bait.effectDuration = 0f;
            bait.throwDistance = 4.8f;
            bait.throwFlightTime = 0.42f;
            bait.throwArcHeight = 1.15f;
            bait.emitUseNoise = false;
            bait.emitLandingNoise = true;
            bait.landingNoiseKind = StealthNoiseKind.ThrowLanding;
            bait.landingNoiseTracksPlayer = false;
            bait.tintColor = new Color(0.95f, 0.74f, 0.24f, 1f);
            bait.animatorTrigger = "Throw";

            // 2. 应急强光手电（对应 5.4.1 强光致停 + 3.2 QTE 脱身）
            ItemDefinition flash = CreateInstance<ItemDefinition>();
            flash.itemId = "flash";
            flash.displayName = "应急强光手电";
            flash.shortBadge = "强光";
            flash.ruleDescription = "不要直视红色地毯尽头闪烁的光源。\n\n向前方 6.5 米锥形范围释放强光，使受视觉影响的敌人失能 2.5 秒；被发现时也可触发慢动作 QTE 脱身。注意：强光本身会产生操作声。";
            flash.useToast = "释放强光。";
            flash.effectToast = "目标陷入停滞（强光致停）。";
            flash.usageType = ItemUsageType.Instant;
            flash.effectType = ItemEffectType.Stun;
            flash.maxStack = 3;
            flash.cooldown = 1.0f;
            flash.supportsQte = true;
            flash.effectRadius = 6.5f;
            flash.coneHalfAngle = 35f;
            flash.effectDuration = 2.5f;
            flash.effectValue = 0f;
            flash.emitUseNoise = true;
            flash.useNoiseKind = StealthNoiseKind.ItemUse;
            flash.useNoiseTracksPlayer = true;
            flash.emitLandingNoise = false;
            flash.tintColor = new Color(0.96f, 0.96f, 0.72f, 1f);

            // 3. 符咒 / 异常 U 盘（对应 5.4.1 背后暗杀）
            ItemDefinition talisman = CreateInstance<ItemDefinition>();
            talisman.itemId = "talisman";
            talisman.displayName = "工牌符咒";
            talisman.shortBadge = "符咒";
            talisman.ruleDescription = "员工守则第7条：员工在蓝色地板区域内应保持工牌正面朝外。\n\n贴近视觉型巡逻员背后使用，可直接令其异常工位停机。对无视线的听觉型哨卫无效。";
            talisman.useToast = "尝试贴上工牌符咒。";
            talisman.effectToast = "异常工位已强制停机。";
            talisman.usageType = ItemUsageType.Instant;
            talisman.effectType = ItemEffectType.Backstab;
            talisman.maxStack = 2;
            talisman.cooldown = 0.6f;
            talisman.effectRadius = 2.0f;
            talisman.effectValue = 100f;
            talisman.emitUseNoise = false;
            talisman.emitLandingNoise = false;
            talisman.tintColor = new Color(0.92f, 0.30f, 0.26f, 1f);

            // 4. 精神舒缓贴（对应 5.2 主角受击恢复 + 6.2 初始关卡入口首个可拾取道具）
            ItemDefinition sanPatch = CreateInstance<ItemDefinition>();
            sanPatch.itemId = "san_patch";
            sanPatch.displayName = "精神舒缓贴";
            sanPatch.shortBadge = "舒缓";
            sanPatch.ruleDescription = "广播 B：为缓解工作压力，请前往工作间领取「精神舒缓药物」。\n\n受到攻击后即使退回蓝色安全区也不会自愈。使用后可回复精神状态，消退屏幕边缘的受击红框。";
            sanPatch.useToast = "贴上精神舒缓贴。";
            sanPatch.effectToast = "精神波动已暂缓。";
            sanPatch.usageType = ItemUsageType.Consumable;
            sanPatch.effectType = ItemEffectType.SanRecovery;
            sanPatch.maxStack = 3;
            sanPatch.cooldown = 0.8f;
            sanPatch.effectRadius = 0f;
            sanPatch.effectValue = 1f;
            sanPatch.emitUseNoise = false;
            sanPatch.emitLandingNoise = false;
            sanPatch.tintColor = new Color(0.32f, 0.85f, 0.72f, 1f);

            // 5. 漏电插线板（布置类陷阱：已布置未使用 → 已布置已使用；与积水区联动电死敌人）
            ItemDefinition shockTrap = CreateInstance<ItemDefinition>();
            shockTrap.itemId = "shock_trap";
            shockTrap.displayName = "漏电插线板";
            shockTrap.shortBadge = "电闸";
            shockTrap.ruleDescription = "员工手册第9条：饮水机应保持干燥，电源线不得浸水。纸条：不要回头…他们怕水。\n\n布置在地面后呈「已布置未使用」状态；敌人踏入判定范围即触发麻痹，若布置在积水区内将触发电水短路直接击杀。";
            shockTrap.useToast = "已将漏电插线板布置在前方地面。";
            shockTrap.effectToast = "短路电弧已触发！";
            shockTrap.usageType = ItemUsageType.Placeable;
            shockTrap.effectType = ItemEffectType.Paralyze;
            shockTrap.maxStack = 2;
            shockTrap.cooldown = 0.8f;
            shockTrap.effectRadius = 1.6f;
            shockTrap.effectDuration = 3.5f;
            shockTrap.effectValue = 1f;
            shockTrap.placeForwardDistance = 1.35f;
            shockTrap.entityLingerAfterHit = 1.0f;
            shockTrap.emitUseNoise = false;
            shockTrap.emitLandingNoise = true;
            shockTrap.landingNoiseKind = StealthNoiseKind.ThrowLanding;
            shockTrap.landingNoiseTracksPlayer = false;
            shockTrap.tintColor = new Color(0.28f, 0.72f, 0.98f, 1f);

            // 6. 工位巡检卡（对应 2.2/2.3 有限次数的视野侦测道具）
            ItemDefinition scanner = CreateInstance<ItemDefinition>();
            scanner.itemId = "vision_scanner";
            scanner.displayName = "工位巡检卡";
            scanner.shortBadge = "侦测";
            scanner.ruleDescription = "老员工塞进抽屉的半透明卡片。\n\n有限次透视场上所有同事的朝向、距离与警戒状态（持续 6 秒），为路线规划换取信息优势。";
            scanner.useToast = "启动工位视野侦测。";
            scanner.effectToast = "已标记异常视野与动向（6秒）。";
            scanner.usageType = ItemUsageType.Instant;
            scanner.effectType = ItemEffectType.VisionScan;
            scanner.maxStack = 2;
            scanner.cooldown = 1.0f;
            scanner.effectRadius = 30f;
            scanner.effectDuration = 6f;
            scanner.emitUseNoise = false;
            scanner.emitLandingNoise = false;
            scanner.tintColor = new Color(0.45f, 0.88f, 1f, 1f);

            catalog.items.Add(bait);
            catalog.items.Add(flash);
            catalog.items.Add(talisman);
            catalog.items.Add(sanPatch);
            catalog.items.Add(shockTrap);
            catalog.items.Add(scanner);
            catalog.RebuildIndex();
            return catalog;
        }
    }
}
