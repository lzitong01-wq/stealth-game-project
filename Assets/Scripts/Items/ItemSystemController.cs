using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具系统核心管理器（挂在 Systems 物体上，由 OfficeSession 自动发现或补挂）。
    /// 职责（对齐策划案 5.1 &amp; 5.3）：
    ///   1. 存储与修改 3 个槽位的道具数据、数量、状态与位置；
    ///   2. 响应玩家输入（1/2/3 切槽、左键/G 使用、F 响应 QTE）及总控事件指令；
    ///   3. 驱动投掷/布置对象池实体、强光锥形判定、背后暗杀、SAN 恢复、视野侦测与慢动作 QTE；
    ///   4. 通过 ItemSignals 向总控制系统、UI 与剧情系统播报使用与效果情况。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Item System Controller")]
    public class ItemSystemController : MonoBehaviour
    {
        [Serializable]
        public struct StartingItemEntry
        {
            public string itemId;
            public int quantity;
        }

        public static ItemSystemController Instance { get; private set; }

        [Header("引用")]
        public OfficeSession session;
        public PrototypePlayerController player;
        public ItemCatalog catalog;

        [Header("槽位与默认配置")]
        public int slotCount = 3;
        public List<StartingItemEntry> startingItems = new List<StartingItemEntry>
        {
            new StartingItemEntry { itemId = "bait", quantity = 1 },
            new StartingItemEntry { itemId = "flash", quantity = 2 }
        };

        [Header("操作键位")]
        public bool enableLeftClickUse = true;
        public KeyCode alternateUseKey = KeyCode.G;
        public KeyCode qteKey = KeyCode.F;
        [Tooltip("再次按下已选中的 1/2/3 键时取消选中并隐藏范围预览")]
        public bool allowToggleDeselect = true;
        [Tooltip("右键取消选中当前道具并隐藏范围预览")]
        public bool deselectOnRightClick = true;
        [Tooltip("勾选后每次使用道具完毕都会自动取消选中，需再次按 1/2/3")]
        public bool deselectAfterUse;

        [Header("慢动作 QTE（策划案 3.2）")]
        public bool enableQteOnConfirm = true;
        public float qteWindowRealtime = 1.25f;
        public float qteTimeScale = 0.25f;
        public float qteCooldown = 8f;

        public ItemRuntimeSlot[] Slots { get; private set; }
        public int SelectedSlot { get; private set; } = -1;
        public bool HasSelectedSlot => Slots != null && SelectedSlot >= 0 && SelectedSlot < Slots.Length;
        public ItemDefinition ActivePopupItem { get; private set; }
        public bool HasOpenPopup => ActivePopupItem != null;
        public bool IsVisionScanActive => Time.time < visionScanUntil;
        public float VisionScanRemaining => Mathf.Max(0f, visionScanUntil - Time.time);
        public bool IsQteActive => qteActive;
        public ItemQteInfo CurrentQteInfo => qteInfo;
        public string LastBroadcastToast { get; private set; } = "";
        public float LastBroadcastUntil { get; private set; }

        ItemEntityPool pool;
        Transform poolRoot;
        int obstacleMask;
        float nextUseTime;
        float visionScanUntil;
        float nextQteAllowedTime;
        bool qteActive;
        float qteEndRealtime;
        int qteSlotIndex = -1;
        EnemyAgent qteEnemy;
        ItemQteInfo qteInfo;
        float savedFixedDeltaTime = 0.02f;
        readonly HashSet<string> seenPopupIds = new HashSet<string>();

        void Awake()
        {
            Instance = this;
            savedFixedDeltaTime = Time.fixedDeltaTime;
            obstacleMask = StealthVision.DefaultOcclusionMask;

            if (session == null)
                session = GetComponent<OfficeSession>();
            if (session == null)
                session = FindObjectOfType<OfficeSession>();
            if (player == null && session != null)
                player = session.player;
            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();

            if (catalog == null)
                catalog = ItemCatalog.CreateRuntimeDefaults();
            else
                catalog.RebuildIndex();

            slotCount = Mathf.Clamp(slotCount, 1, 6);
            Slots = new ItemRuntimeSlot[slotCount];
            for (int i = 0; i < slotCount; i++)
                Slots[i] = new ItemRuntimeSlot();

            GameObject poolGo = new GameObject("ItemEntityPool");
            poolGo.transform.SetParent(transform, false);
            poolRoot = poolGo.transform;
            pool = new ItemEntityPool(poolRoot);

            ApplyStartingLoadout();
<<<<<<< Updated upstream
=======
            SelectedSlot = -1;

            ItemRangePreview preview = GetComponent<ItemRangePreview>();
            if (preview == null)
                preview = gameObject.AddComponent<ItemRangePreview>();
            preview.controller = this;
>>>>>>> Stashed changes
        }

        void OnEnable()
        {
            StealthSignals.PlayerConfirmed += OnPlayerConfirmed;
            ItemSignals.SelectSlotRequested += SelectSlot;
            ItemSignals.UseSlotRequested += HandleUseSlotRequested;
            ItemSignals.GiveItemRequested += HandleGiveItemRequested;
        }

        void OnDisable()
        {
            StealthSignals.PlayerConfirmed -= OnPlayerConfirmed;
            ItemSignals.SelectSlotRequested -= SelectSlot;
            ItemSignals.UseSlotRequested -= HandleUseSlotRequested;
            ItemSignals.GiveItemRequested -= HandleGiveItemRequested;
            RestoreTimeScale();
        }

        void OnDestroy()
        {
            RestoreTimeScale();
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            pool?.TickPulses(Time.deltaTime);

            if (Time.time > LastBroadcastUntil)
                LastBroadcastToast = "";

            if (qteActive)
            {
                TickQte();
                return;
            }

            if (HasOpenPopup)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                    DismissPopup();
                return;
            }

            HandleInput();
        }

        void HandleInput()
        {
            if (player == null || player.IsDead)
                return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) ToggleOrSelectSlot(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ToggleOrSelectSlot(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) ToggleOrSelectSlot(2);

            if (HasSelectedSlot && ((deselectOnRightClick && Input.GetMouseButtonDown(1)) || Input.GetKeyDown(KeyCode.Escape)))
            {
                DeselectSlot();
                return;
            }

            // 未按下 1/2/3 选中道具时，不允许使用道具，也不显示范围和效果
            if (!HasSelectedSlot)
                return;

            bool pressedUse = Input.GetKeyDown(alternateUseKey);
            if (!pressedUse && enableLeftClickUse && Input.GetMouseButtonDown(0))
            {
                if (!IsPointerBlockedByHud())
                    pressedUse = true;
            }

            if (pressedUse)
                UseSelectedSlot();
        }

        bool IsPointerBlockedByHud()
        {
            // 左上角 OfficeDebugHud 面板展开时，避免点击调试按钮误触道具使用
            OfficeDebugHud debugHud = FindObjectOfType<OfficeDebugHud>();
            Vector2 mouseGui = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (debugHud != null)
            {
                Rect block = debugHud.visible
                    ? new Rect(0f, 0f, 480f, Screen.height)
                    : new Rect(0f, 0f, 120f, 44f);
                if (block.Contains(mouseGui))
                    return true;
            }

            ItemBarHud barHud = GetComponent<ItemBarHud>();
            if (barHud != null && barHud.ContainsScreenPoint(mouseGui))
                return true;

            return false;
        }

        // ==================== 槽位与背包管理 ====================

        public void SelectSlot(int index)
        {
            if (Slots == null || index < 0 || index >= Slots.Length)
            {
                DeselectSlot();
                return;
            }

            if (Slots[index] == null || Slots[index].IsEmpty)
            {
                DeselectSlot();
                return;
            }

            SelectedSlot = index;
            ItemSignals.RaiseSlotSelected(index, Slots[index]);
        }

        public void ToggleOrSelectSlot(int index)
        {
            if (Slots == null || index < 0 || index >= Slots.Length)
            {
                DeselectSlot();
                return;
            }

            if (allowToggleDeselect && SelectedSlot == index)
            {
                DeselectSlot();
                return;
            }

            if (Slots[index] == null || Slots[index].IsEmpty)
            {
                DeselectSlot();
                return;
            }

            SelectedSlot = index;
            ItemSignals.RaiseSlotSelected(index, Slots[index]);
        }

        public void DeselectSlot()
        {
            if (SelectedSlot == -1)
                return;
            SelectedSlot = -1;
            ItemSignals.RaiseSlotSelected(-1, null);
        }

        public ItemRuntimeSlot GetSlot(int index)
        {
            if (Slots == null || index < 0 || index >= Slots.Length)
                return null;
            return Slots[index];
        }

        public int FindSlotById(string itemId)
        {
            if (Slots == null || string.IsNullOrEmpty(itemId))
                return -1;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i].IsEmpty && Slots[i].ItemId == itemId)
                    return i;
            }
            return -1;
        }

        public int FindSlotByEffect(ItemEffectType effectType)
        {
            if (Slots == null)
                return -1;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (!Slots[i].IsEmpty && Slots[i].EffectType == effectType)
                    return i;
            }
            return -1;
        }

        public bool HasItem(string itemId) => FindSlotById(itemId) >= 0;

        public bool HasEffect(ItemEffectType effectType) => FindSlotByEffect(effectType) >= 0;

        public bool PickupItem(string itemId, int amount = 1, bool showPopup = true)
        {
            if (catalog == null || string.IsNullOrEmpty(itemId) || amount <= 0)
                return false;

            ItemDefinition def = catalog.GetById(itemId);
            if (def == null)
            {
                Debug.LogWarning("[ItemSystem] 未在道具库中找到道具 ID: " + itemId);
                return false;
            }

            return PickupItem(def, amount, showPopup);
        }

        public bool PickupItem(ItemDefinition def, int amount = 1, bool showPopup = true)
        {
            if (def == null || amount <= 0 || Slots == null)
                return false;

            // 1. 优先叠加到已有同类槽位
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].definition == def && Slots[i].quantity < def.maxStack)
                {
                    int added = Slots[i].Add(amount);
                    if (added > 0)
                    {
                        OnItemAcquired(i, def, Slots[i].quantity, showPopup);
                        return true;
                    }
                }
            }

            // 2. 放入空槽位（含已用完的槽位）
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].IsEmpty)
                {
                    Slots[i].Set(def, amount);
                    OnItemAcquired(i, def, Slots[i].quantity, showPopup);
                    return true;
                }
            }

            ShowToast("道具栏已满（3/3）");
            return false;
        }

        void OnItemAcquired(int slotIndex, ItemDefinition def, int newQuantity, bool showPopup)
        {
            ItemSignalInfo info = BuildSignalInfo(slotIndex, def, newQuantity, ItemState.Unused, ItemState.Unused,
                player != null ? player.transform.position : Vector3.zero, 0, "获得 " + def.displayName);

            ItemSignals.RaiseItemPickedUp(info);
            ItemSignals.RaiseQuantityChanged(info);

            ShowToast("获得 " + def.displayName + "（槽位 " + (slotIndex + 1) + "）");
            session?.Say("获得道具「" + def.displayName + "」，按 " + (slotIndex + 1) + " 切换并使用。", 3.2f);

            if (showPopup && !IsAutomatedCheckRunning() && !seenPopupIds.Contains(def.itemId))
            {
                seenPopupIds.Add(def.itemId);
                ActivePopupItem = def;
            }
        }

        public void DismissPopup()
        {
            ActivePopupItem = null;
        }

        // ==================== 使用道具 ====================

        public bool UseSelectedSlot()
        {
            return UseSlot(SelectedSlot);
        }

        public bool UseById(string itemId)
        {
            int idx = FindSlotById(itemId);
            if (idx < 0)
                return false;
            return UseSlot(idx);
        }

        public bool UseSlot(int slotIndex)
        {
            if (Slots == null || slotIndex < 0 || slotIndex >= Slots.Length)
                return false;
            if (player == null || player.IsDead || player.IsVaulting)
                return false;
            if (Time.time < nextUseTime)
                return false;

            ItemRuntimeSlot slot = Slots[slotIndex];
            if (slot == null || !slot.CanUse)
            {
                ShowToast("当前槽位无可用道具");
                return false;
            }

            ItemDefinition def = slot.definition;
            bool ok;
            switch (def.usageType)
            {
                case ItemUsageType.Throwable:
                    ok = ExecuteThrowable(slot, slotIndex, def);
                    break;
                case ItemUsageType.Placeable:
                    ok = ExecutePlaceable(slot, slotIndex, def);
                    break;
                case ItemUsageType.Instant:
                    ok = ExecuteInstant(slot, slotIndex, def);
                    break;
                case ItemUsageType.Consumable:
                    ok = ExecuteConsumable(slot, slotIndex, def);
                    break;
                default:
                    ok = false;
                    break;
            }

            if (ok)
            {
                nextUseTime = Time.time + Mathf.Max(0.15f, def.cooldown);
                if (slotIndex == SelectedSlot && (slot.IsEmpty || deselectAfterUse))
                    DeselectSlot();
            }

            return ok;
        }

        bool ExecuteThrowable(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            Vector3 forward = GetPlayerFlatForward();
            float startHeight = player.IsCrouching ? 0.8f : 1.25f;
            Vector3 startPos = player.transform.position + Vector3.up * startHeight + forward * 0.35f;
            Vector3 targetPos = player.transform.position + forward * def.throwDistance;
            targetPos.y = player.transform.position.y + 0.08f;

            if (StealthVision.RaycastObstacle(startPos, forward, def.throwDistance, obstacleMask, player.transform, null, out RaycastHit wallHit))
                targetPos = wallHit.point - forward * 0.14f;

            int groundMask = ~LayerMask.GetMask(StealthLayers.Player, StealthLayers.Enemy, "Ignore Raycast", "Water", "UI");
            if (Physics.Raycast(targetPos + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 5f, groundMask, QueryTriggerInteraction.Ignore))
                targetPos.y = groundHit.point.y + 0.08f;

            slot.ConsumeOne();
            slot.lastPosition = startPos;

            TriggerPlayerAnimation(def.animatorTrigger);
            if (def.emitUseNoise)
                StealthNoise.Emit(player.transform.position, def.useNoiseKind, def.useNoiseTracksPlayer, this);

            ItemEntity entity = pool.AcquireEntity(def, startPos, Quaternion.identity);
            entity.Launch(this, def, slotIndex, startPos, targetPos);

            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.EntityInFlight, startPos, def.useToast);
            return true;
        }

        bool ExecutePlaceable(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            Vector3 forward = GetPlayerFlatForward();
            Vector3 placePos = player.transform.position + forward * def.placeForwardDistance;

            // 前方有墙时缩短放置距离
            Vector3 origin = player.transform.position + Vector3.up * 0.6f;
            if (StealthVision.RaycastObstacle(origin, forward, def.placeForwardDistance, obstacleMask, player.transform, null, out RaycastHit wallHit))
                placePos = wallHit.point - forward * 0.25f;

            int groundMask = ~LayerMask.GetMask(StealthLayers.Player, StealthLayers.Enemy, "Ignore Raycast", "Water", "UI");
            if (Physics.Raycast(placePos + Vector3.up * 2f, Vector3.down, out RaycastHit groundHit, 4f, groundMask, QueryTriggerInteraction.Ignore))
                placePos.y = groundHit.point.y + 0.06f;
            else
                placePos.y = player.transform.position.y + 0.06f;

            slot.ConsumeOne();
            slot.lastPosition = placePos;

            TriggerPlayerAnimation(def.animatorTrigger);
            if (def.emitUseNoise)
                StealthNoise.Emit(player.transform.position, def.useNoiseKind, def.useNoiseTracksPlayer, this);

            ItemEntity entity = pool.AcquireEntity(def, placePos, Quaternion.LookRotation(forward, Vector3.up));
            entity.PlaceAsTrap(this, def, slotIndex, placePos);

            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.PlacedInactive, placePos, def.useToast);
            return true;
        }

        bool ExecuteInstant(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            switch (def.effectType)
            {
                case ItemEffectType.Stun:
                    return ExecuteFlashStun(slot, slotIndex, def);
                case ItemEffectType.Backstab:
                    return ExecuteBackstab(slot, slotIndex, def);
                case ItemEffectType.VisionScan:
                    return ExecuteVisionScan(slot, slotIndex, def);
                default:
                    return false;
            }
        }

        bool ExecuteFlashStun(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            Vector3 origin = player.transform.position + Vector3.up * 1.2f;
            Vector3 forward = GetPlayerFlatForward();

            int hits = 0;
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;
                Vector3 to = enemy.transform.position + Vector3.up - origin;
                float dist = to.magnitude;
                if (dist > def.effectRadius || dist < 0.001f)
                    continue;
                if (Vector3.Angle(forward, to) > def.coneHalfAngle)
                    continue;
                if (StealthVision.RaycastObstacle(origin, to / dist, dist, obstacleMask, player.transform, enemy.transform, out _))
                    continue;

                enemy.ApplyDisable(def.effectDuration, true);
                if (!enemy.IsStunned && enemy.profile != null && enemy.profile.immuneToFlash)
                    continue;
                hits++;
            }

            slot.ConsumeOne();
            slot.lastPosition = origin;

            pool?.SpawnPulse(player.transform.position + forward * 1.6f, def.effectRadius * 0.65f, def.tintColor, 0.4f);

            if (def.emitUseNoise)
                StealthNoise.Emit(player.transform.position, def.useNoiseKind, def.useNoiseTracksPlayer, this);

            string msg = hits > 0 ? "强光照中了 " + hits + " 个会受到影响的敌人。" : "强光没有照中可影响的敌人。";
            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.Used, origin, msg);
            BroadcastEffect(slotIndex, def, slot.quantity, ItemState.Used, origin, hits, msg);
            return true;
        }

        bool ExecuteBackstab(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            EnemyAgent nearest = null;
            float bestDist = Mathf.Max(2.0f, def.effectRadius);
            Vector3 from = player.transform.position;

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;
                float d = Vector3.Distance(from, enemy.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = enemy;
                }
            }

            if (nearest == null)
            {
                string noTarget = "附近没有可暗杀的目标。";
                ShowToast(noTarget);
                session?.Say(noTarget, 1.8f);
                return false;
            }

            bool ok = nearest.TryBackstab(this, true, out string reason);
            if (!ok)
            {
                ShowToast(reason);
                session?.Say(reason, 2.0f);
                return false;
            }

            slot.ConsumeOne();
            slot.lastPosition = nearest.transform.position;
            pool?.SpawnPulse(nearest.transform.position, 1.4f, def.tintColor, 0.45f);

            string msg = string.IsNullOrEmpty(def.effectToast) ? reason : def.effectToast;
            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.Used, nearest.transform.position, msg);
            BroadcastEffect(slotIndex, def, slot.quantity, ItemState.Used, nearest.transform.position, 1, msg);
            return true;
        }

        bool ExecuteVisionScan(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            slot.ConsumeOne();
            slot.lastPosition = player.transform.position;
            visionScanUntil = Time.time + Mathf.Max(2f, def.effectDuration);

            pool?.SpawnPulse(player.transform.position, 8f, def.tintColor, 0.65f);
            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.Used, player.transform.position, def.effectToast);
            BroadcastEffect(slotIndex, def, slot.quantity, ItemState.Used, player.transform.position, EnemyRegistry.Copy().Count, def.effectToast);
            return true;
        }

        bool ExecuteConsumable(ItemRuntimeSlot slot, int slotIndex, ItemDefinition def)
        {
            if (def.effectType == ItemEffectType.SanRecovery)
            {
                if (!player.Heal(Mathf.Max(1f, def.effectValue)))
                {
                    string fullMsg = "当前精神状态稳定，无需使用精神舒缓贴。";
                    ShowToast(fullMsg);
                    session?.Say(fullMsg, 2.0f);
                    return false;
                }

                slot.ConsumeOne();
                slot.lastPosition = player.transform.position;
                pool?.SpawnPulse(player.transform.position, 1.6f, def.tintColor, 0.5f);

                BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.Used, player.transform.position, def.effectToast);
                BroadcastEffect(slotIndex, def, slot.quantity, ItemState.Used, player.transform.position, 1, def.effectToast);
                return true;
            }

            slot.ConsumeOne();
            BroadcastUsageAndQuantity(slotIndex, def, slot.quantity, ItemState.Used, player.transform.position, def.useToast);
            return true;
        }

        // ==================== 实体回调（6 状态同步） ====================

        public void NotifyEntityStateChanged(int slotIndex, ItemDefinition def, ItemState previousState,
            ItemState nextState, Vector3 position)
        {
            int qty = 0;
            if (Slots != null && slotIndex >= 0 && slotIndex < Slots.Length)
            {
                ItemRuntimeSlot slot = Slots[slotIndex];
                if (slot.definition == def)
                {
                    slot.state = nextState;
                    slot.lastPosition = position;
                    qty = slot.quantity;
                }
            }

            ItemSignalInfo info = BuildSignalInfo(slotIndex, def, qty, previousState, nextState, position, 0,
                (def != null ? def.displayName : "道具") + " → " + nextState.ToChineseLabel());
            ItemSignals.RaiseStateChanged(info);
        }

        public void NotifyEntityResolved(int slotIndex, ItemDefinition def, ItemState state, Vector3 position, int affectedCount)
        {
            int qty = Slots != null && slotIndex >= 0 && slotIndex < Slots.Length ? Slots[slotIndex].quantity : 0;
            string msg = def != null && !string.IsNullOrEmpty(def.effectToast)
                ? def.effectToast
                : "道具效果已生效。";
            if (affectedCount > 0 && def != null && def.effectType == ItemEffectType.Paralyze)
                msg = "短路触发，影响 " + affectedCount + " 个目标。";

            BroadcastEffect(slotIndex, def, qty, state, position, affectedCount, msg);
        }

        // ==================== 慢动作 QTE（策划案 3.2） ====================

        void OnPlayerConfirmed(StealthConfirmInfo info)
        {
            if (!enableQteOnConfirm || qteActive || player == null || player.IsDead)
                return;
            if (Time.unscaledTime < nextQteAllowedTime)
                return;
            if (IsAutomatedCheckRunning())
                return;

            EnemyAgent enemy = info.source as EnemyAgent;
            if (enemy == null || enemy.IsDead || enemy.IsStunned)
                return;

            int slotIdx = FindQteSlot();
            if (slotIdx < 0)
                return;

            qteActive = true;
            qteSlotIndex = slotIdx;
            qteEnemy = enemy;
            qteEndRealtime = Time.unscaledTime + Mathf.Max(0.4f, qteWindowRealtime);
            nextQteAllowedTime = Time.unscaledTime + qteCooldown;

            Time.timeScale = Mathf.Clamp(qteTimeScale, 0.1f, 0.8f);
            Time.fixedDeltaTime = savedFixedDeltaTime * Time.timeScale;

            qteInfo = new ItemQteInfo
            {
                active = true,
                succeeded = false,
                remainingNormalized = 1f,
                triggerKey = qteKey,
                itemName = Slots[slotIdx].definition.displayName,
                enemy = enemy
            };
            ItemSignals.RaiseQteChanged(qteInfo);
        }

        void TickQte()
        {
            float remaining = qteEndRealtime - Time.unscaledTime;
            qteInfo.remainingNormalized = Mathf.Clamp01(remaining / Mathf.Max(0.1f, qteWindowRealtime));

            if (Input.GetKeyDown(qteKey))
            {
                FinishQte(true);
                return;
            }

            if (remaining <= 0f || player == null || player.IsDead || qteEnemy == null || qteEnemy.IsDead)
            {
                FinishQte(false);
            }
        }

        void FinishQte(bool success)
        {
            RestoreTimeScale();
            qteActive = false;

            if (success && qteSlotIndex >= 0 && qteSlotIndex < Slots.Length && Slots[qteSlotIndex].CanUse)
            {
                ItemRuntimeSlot slot = Slots[qteSlotIndex];
                ItemDefinition def = slot.definition;
                slot.ConsumeOne();

                if (qteEnemy != null && !qteEnemy.IsDead)
                    qteEnemy.ResolveQte(true);

                pool?.SpawnPulse(player != null ? player.transform.position : Vector3.zero, 4f, def.tintColor, 0.45f);
                string msg = "QTE 脱身成功！使用「" + def.displayName + "」令敌人失能。";
                BroadcastUsageAndQuantity(qteSlotIndex, def, slot.quantity, ItemState.Used,
                    player != null ? player.transform.position : Vector3.zero, msg);
                BroadcastEffect(qteSlotIndex, def, slot.quantity, ItemState.Used,
                    qteEnemy != null ? qteEnemy.transform.position : Vector3.zero, 1, msg);
            }
            else if (qteEnemy != null && !qteEnemy.IsDead)
            {
                qteEnemy.ResolveQte(false);
                ShowToast("QTE 错过时机，未能脱离接触！");
            }

            qteInfo.active = false;
            qteInfo.succeeded = success;
            qteInfo.remainingNormalized = 0f;
            ItemSignals.RaiseQteChanged(qteInfo);
            qteEnemy = null;
            qteSlotIndex = -1;
        }

        int FindQteSlot()
        {
            if (Slots == null)
                return -1;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].CanUse && Slots[i].definition.supportsQte)
                    return i;
            }
            return -1;
        }

        void RestoreTimeScale()
        {
            if (Mathf.Abs(Time.timeScale - 1f) > 0.001f)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = savedFixedDeltaTime;
            }
        }

        // ==================== 重置与同步 ====================

        public void ResetInventory()
        {
            RestoreTimeScale();
            qteActive = false;
            qteEnemy = null;
            qteSlotIndex = -1;
            ActivePopupItem = null;
            visionScanUntil = 0f;
            nextUseTime = 0f;
            LastBroadcastToast = "";
            LastBroadcastUntil = 0f;

            pool?.ReleaseAll();

            if (Slots != null)
            {
                for (int i = 0; i < Slots.Length; i++)
                    Slots[i].Clear();
            }

            ApplyStartingLoadout();
            DeselectSlot();
        }

        void ApplyStartingLoadout()
        {
            if (Slots == null || catalog == null)
                return;

            for (int i = 0; i < startingItems.Count && i < Slots.Length; i++)
            {
                StartingItemEntry entry = startingItems[i];
                if (string.IsNullOrEmpty(entry.itemId) || entry.quantity <= 0)
                    continue;
                ItemDefinition def = catalog.GetById(entry.itemId);
                if (def != null)
                    Slots[i].Set(def, entry.quantity);
            }
        }

        // ==================== 辅助方法 ====================

        void BroadcastUsageAndQuantity(int slotIndex, ItemDefinition def, int remainingQty, ItemState state,
            Vector3 pos, string toast)
        {
            ItemSignalInfo info = BuildSignalInfo(slotIndex, def, remainingQty, ItemState.Unused, state, pos, 0, toast);
            ItemSignals.RaiseItemUsed(info);
            ItemSignals.RaiseQuantityChanged(info);
            if (!string.IsNullOrEmpty(toast))
            {
                ShowToast(toast);
                session?.Say(toast, 2.2f);
            }
        }

        void BroadcastEffect(int slotIndex, ItemDefinition def, int remainingQty, ItemState state,
            Vector3 pos, int affectedCount, string toast)
        {
            ItemSignalInfo info = BuildSignalInfo(slotIndex, def, remainingQty, state, state, pos, affectedCount, toast);
            ItemSignals.RaiseEffectApplied(info);
            if (!string.IsNullOrEmpty(toast))
            {
                ShowToast(toast);
                session?.Say(toast, 2.4f);
            }
        }

        ItemSignalInfo BuildSignalInfo(int slotIndex, ItemDefinition def, int quantity, ItemState prevState,
            ItemState currState, Vector3 pos, int affectedCount, string message)
        {
            return new ItemSignalInfo
            {
                itemId = def != null ? def.itemId : "",
                displayName = def != null ? def.displayName : "",
                slotIndex = slotIndex,
                quantity = quantity,
                effectType = def != null ? def.effectType : ItemEffectType.None,
                previousState = prevState,
                currentState = currState,
                position = pos,
                effectRadius = def != null ? def.effectRadius : 0f,
                effectValue = def != null ? def.effectValue : 0f,
                affectedCount = affectedCount,
                message = message,
                source = this,
                time = Time.time
            };
        }

        void ShowToast(string message)
        {
            LastBroadcastToast = message;
            LastBroadcastUntil = Time.time + 2.4f;
        }

        Vector3 GetPlayerFlatForward()
        {
            Vector3 forward = player != null ? player.transform.forward : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            return forward.normalized;
        }

        void TriggerPlayerAnimation(string trigger)
        {
            if (string.IsNullOrEmpty(trigger) || player == null)
                return;

            Animator anim = player.GetComponentInChildren<Animator>();
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                for (int i = 0; i < anim.parameterCount; i++)
                {
                    AnimatorControllerParameter p = anim.GetParameter(i);
                    if (p.type == AnimatorControllerParameterType.Trigger && p.name == trigger)
                    {
                        anim.SetTrigger(trigger);
                        return;
                    }
                }
            }
        }

        void HandleUseSlotRequested(int slotIndex) => UseSlot(slotIndex);

        void HandleGiveItemRequested(string itemId, int amount, bool showPopup) => PickupItem(itemId, amount, showPopup);

        static bool IsAutomatedCheckRunning()
        {
            if (Application.isBatchMode)
                return true;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("OfficePrototype.RunChecks", false))
                return true;
#endif
            return false;
        }
    }
}
