using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public class OfficeProp : MonoBehaviour, IOfficeInteractable
    {
        public enum Kind
        {
            Bulletin,
            Record,
            Exit,
            Bait,
            Talisman,
            Key,
            WaterSwitch,
            Door
        }

        public Kind kind;
        public OfficeSession session;
        public OfficeDoor door;
        public ElectricWaterZone water;
        public bool consumed;

        public string Prompt
        {
            get
            {
                switch (kind)
                {
                    case Kind.Bulletin: return "阅读公告";
                    case Kind.Record: return consumed ? "" : "拿取异常工位记录";
                    case Kind.Exit: return "撤离";
                    case Kind.Bait: return consumed ? "" : "拾取金属文具盒（诱饵）";
                    case Kind.Talisman: return consumed ? "" : "拾取工牌符咒";
                    case Kind.Key: return consumed ? "" : "拿取钥匙";
                    case Kind.WaterSwitch: return "切换积水通电";
                    case Kind.Door: return door != null && door.IsLocked ? "打开支线房门" : "门已打开";
                    default: return "交互";
                }
            }
        }

        public bool CanUse(OfficeSession current)
        {
            if (kind == Kind.Record || kind == Kind.Key || kind == Kind.Bait || kind == Kind.Talisman)
                return !consumed;
            return true;
        }

        public void Use(OfficeSession current)
        {
            if (current == null)
                current = session;
            switch (kind)
            {
                case Kind.Bulletin:
                    current.Say("公告：2000 年 2 月 29 日。员工守则：地面应为蓝色；与守则冲突的广播，以守则为准。请佩戴工牌。", 8f);
                    break;
                case Kind.Record:
                    consumed = true;
                    Hide();
                    current.CollectRecord();
                    break;
                case Kind.Exit:
                    current.TryExit();
                    break;
                case Kind.Bait:
                    consumed = true;
                    Hide();
                    current.GiveBait();
                    break;
                case Kind.Talisman:
                    consumed = true;
                    Hide();
                    current.GiveTalisman();
                    break;
                case Kind.Key:
                    consumed = true;
                    Hide();
                    current.Say("拿到支线房钥匙。", 2f);
                    if (door != null)
                        door.Unlock();
                    break;
                case Kind.WaterSwitch:
                    if (water != null)
                        water.SetPowered(!water.powered);
                    break;
                case Kind.Door:
                    if (door == null)
                        break;
                    if (!door.IsLocked)
                    {
                        current.Say("门开着。", 1.4f);
                        break;
                    }

                    current.Say("门锁着。钥匙在支线房工作台上，也可以从通风口绕进去。", 3.5f);
                    break;
            }
        }

        public void ResetProp()
        {
            consumed = false;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;
            Collider collider = GetComponent<Collider>();
            if (collider != null)
                collider.enabled = true;
        }

        void Hide()
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
            Collider collider = GetComponent<Collider>();
            if (collider != null)
                collider.enabled = false;
        }
    }
}
