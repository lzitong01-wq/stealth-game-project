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
            Door,
            LevelExit
        }

        public Kind kind;
        public OfficeSession session;
        public OfficeDoor door;
        public ElectricWaterZone water;
        [Tooltip("Kind=LevelExit 时使用；也可直接挂 LevelTransitionPoint")]
        public LevelTransitionPoint levelExit;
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
                    case Kind.Key: return consumed ? "" : "拿取门禁卡";
                    case Kind.WaterSwitch: return "切换积水通电";
                    case Kind.Door:
                    {
                        if (!TryGetDoorState(out bool anyClosed, out bool anyLocked))
                            return "";
                        if (!anyClosed)
                            return "";
                        if (anyLocked && !PlayerHasKey())
                            return "缺少门禁卡";
                        return "开门";
                    }
                    case Kind.LevelExit:
                        return levelExit != null ? levelExit.Prompt : "进入下一关";
                    default: return "交互";
                }
            }
        }

        void Awake()
        {
            if (kind == Kind.Door && door == null)
                door = GetComponent<OfficeDoor>();
            if (kind == Kind.LevelExit && levelExit == null)
                levelExit = GetComponent<LevelTransitionPoint>();
            if (kind == Kind.Door || kind == Kind.LevelExit)
                EnsureDoorHighlight();
            if (kind == Kind.Key || kind == Kind.Bait || kind == Kind.Talisman || kind == Kind.Record)
                EnsurePickupInteract();
        }

        void EnsureDoorHighlight()
        {
            Items.PickupProximityHighlight highlight = GetComponent<Items.PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<Items.PickupProximityHighlight>();
            highlight.outlineColor = Color.white;
            highlight.outlineWidth = 0.025f;
            if (kind == Kind.LevelExit)
                highlight.highlightRange = OfficeSession.InteractRange + 0.8f;
        }

        void EnsurePickupInteract()
        {
            // BadgeCard 等 FBX 常无 Collider，且场景里可能被抬高；补触发球方便靠近判定。
            if (GetComponentInChildren<Collider>() == null)
            {
                SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                float scale = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
                sphere.radius = Mathf.Max(0.35f, 1.1f / scale);
                sphere.center = Vector3.zero;
            }

            gameObject.isStatic = false;
            Items.PickupProximityHighlight highlight = GetComponent<Items.PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<Items.PickupProximityHighlight>();
            highlight.outlineColor = new Color(1f, 0.88f, 0.25f, 1f);
            highlight.outlineWidth = 0.025f;
            highlight.highlightRange = OfficeSession.InteractRange + 1.0f;
        }

        bool PlayerHasKey()
        {
            OfficeSession s = session != null ? session : FindObjectOfType<OfficeSession>();
            return s != null && s.HasKey;
        }

        public bool CanUse(OfficeSession current)
        {
            if (kind == Kind.Record || kind == Kind.Key || kind == Kind.Bait || kind == Kind.Talisman)
                return !consumed;
            // 未打开的门都可接近交互（缺卡时也要能出提示）
            if (kind == Kind.Door)
                return TryGetDoorState(out bool anyClosed, out _) && anyClosed;
            if (kind == Kind.LevelExit)
                return levelExit != null && levelExit.CanUse(current);
            return true;
        }

        bool TryGetDoorState(out bool anyClosed, out bool anyLocked)
        {
            anyClosed = false;
            anyLocked = false;
            if (door == null)
                door = GetComponent<OfficeDoor>();
            OfficeDoor[] doors = GetComponents<OfficeDoor>();
            if (doors == null || doors.Length == 0)
            {
                if (door == null)
                    return false;
                anyClosed = !door.IsOpen;
                anyLocked = door.IsLocked;
                return true;
            }

            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] == null)
                    continue;
                if (!doors[i].IsOpen)
                    anyClosed = true;
                if (doors[i].IsLocked)
                    anyLocked = true;
            }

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
                    current.GiveKey();
                    break;
                case Kind.WaterSwitch:
                    if (water != null)
                        water.SetPowered(!water.powered);
                    break;
                case Kind.Door:
                {
                    if (door == null)
                        door = GetComponent<OfficeDoor>();
                    // 场景里可能误挂多个 OfficeDoor：一起处理，避免刷卡开了A、视觉还锁着B
                    OfficeDoor[] doors = GetComponents<OfficeDoor>();
                    if (doors == null || doors.Length == 0)
                        break;

                    bool anyClosed = false;
                    bool anyLocked = false;
                    for (int i = 0; i < doors.Length; i++)
                    {
                        if (doors[i] == null)
                            continue;
                        if (!doors[i].IsOpen)
                            anyClosed = true;
                        if (doors[i].IsLocked)
                            anyLocked = true;
                    }

                    if (!anyClosed)
                        break;

                    if (anyLocked && !current.HasKey)
                    {
                        current.Say("缺少门禁卡。", 1.6f);
                        break;
                    }

                    for (int i = 0; i < doors.Length; i++)
                    {
                        if (doors[i] == null || doors[i].IsOpen)
                            continue;
                        if (doors[i].IsLocked)
                            doors[i].Unlock();
                        else
                            doors[i].Open();
                    }

                    current.Say(anyLocked ? "刷卡门禁，门开了。" : "门开了。", 1.5f);
                    break;
                }
                case Kind.LevelExit:
                    if (levelExit == null)
                        levelExit = GetComponent<LevelTransitionPoint>();
                    if (levelExit != null)
                        levelExit.Use(current);
                    else
                        current.Say("未配置关卡出口。", 2f);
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
