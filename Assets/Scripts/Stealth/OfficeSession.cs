using System.Collections.Generic;
using StealthPrototype.Items;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype
{
    public class OfficeSession : MonoBehaviour
    {
        public PrototypePlayerController player;
        public ElectricWaterZone water;
        public OfficeDoor branchDoor;
        public ItemSystemController itemSystem;
        public bool flashEnabled = true;
        public float flashRange = 6.5f;
        public float flashDuration = 2.5f;

        public bool HasRecord { get; private set; }
        public bool Escaped { get; private set; }
        public bool HasKey { get; private set; }
        public bool HasBait => itemSystem != null ? itemSystem.HasItem("bait") : legacyHasBait;
        public bool HasTalisman => itemSystem != null ? itemSystem.HasItem("talisman") : legacyHasTalisman;
        public int HitCount { get; private set; }
        public string Objective { get; private set; } = "阅读公告，进入红色工作间，取得异常工位记录后撤离。";
        public string Subtitle { get; private set; } = "";
        public string Banner { get; private set; } = "";
        public float SubtitleUntil { get; private set; }
        public float BannerUntil { get; private set; }

        bool corridorHeard;
        bool legacyHasBait;
        bool legacyHasTalisman;

        void OnEnable()
        {
            StealthSignals.PlayerHit += OnPlayerHit;
            StealthSignals.PlayerConfirmed += OnConfirmed;
        }

        void OnDisable()
        {
            StealthSignals.PlayerHit -= OnPlayerHit;
            StealthSignals.PlayerConfirmed -= OnConfirmed;
        }

        void Awake()
        {
            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
            EnsureItemSystem();
            EnsureDeathUi();
            EnsureActionPrompt();
            AttachFollowCamera();
        }

        void EnsureActionPrompt()
        {
            RegistrationActionPrompt prompt = GetComponent<RegistrationActionPrompt>();
            if (prompt == null)
                prompt = gameObject.AddComponent<RegistrationActionPrompt>();
            prompt.session = this;
        }

        void EnsureDeathUi()
        {
            PlayerDeathUi deathUi = GetComponent<PlayerDeathUi>();
            if (deathUi == null)
                deathUi = gameObject.AddComponent<PlayerDeathUi>();
            deathUi.session = this;
            if (deathUi.player == null)
                deathUi.player = player;
        }

        void EnsureItemSystem()
        {
            if (itemSystem == null)
                itemSystem = GetComponent<ItemSystemController>();
            if (itemSystem == null)
                itemSystem = FindObjectOfType<ItemSystemController>();
            if (itemSystem == null)
                itemSystem = gameObject.AddComponent<ItemSystemController>();

            itemSystem.session = this;
            if (itemSystem.player == null)
                itemSystem.player = player;

            ItemBarHud barHud = itemSystem.GetComponent<ItemBarHud>();
            if (barHud == null)
                barHud = itemSystem.gameObject.AddComponent<ItemBarHud>();
            barHud.controller = itemSystem;
        }

        void Start()
        {
            AttachFollowCamera();
            // 仅初始场景播「广播 A」引导
            if (!IsStartScene())
                return;
            Say("广播 A：请佩戴工牌，不要在走廊里长时间停留。", 6f);
        }

        static bool IsStartScene()
        {
            string n = SceneManager.GetActiveScene().name;
            return string.Equals(n, "StartScene", System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>办公室探索关：走廊二次广播等。排除结局/主界面。</summary>
        static bool IsOfficeExploreScene()
        {
            string n = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(n))
                return true;
            if (string.Equals(n, "LastScene", System.StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(n, "opening", System.StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(n, "StartScene", System.StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.Equals(n, "StartScene2", System.StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }

        void AttachFollowCamera()
        {
            if (player == null)
                return;

            Camera view = player.viewCamera != null ? player.viewCamera : Camera.main;
            if (view == null)
                return;

            player.viewCamera = view;
            StealthFollowCamera follow = view.GetComponent<StealthFollowCamera>();
            if (follow == null)
                follow = view.gameObject.AddComponent<StealthFollowCamera>();

            // 本场景相机配置（有则覆盖默认/预制参数）
            StealthCameraSceneSettings sceneCam = StealthCameraSceneSettings.FindInScene();
            if (sceneCam != null)
                sceneCam.ApplyTo(follow);

            follow.target = player.transform;
            follow.Snap();

            CameraOcclusionFade fade = view.GetComponent<CameraOcclusionFade>();
            if (fade == null)
                fade = view.gameObject.AddComponent<CameraOcclusionFade>();
            fade.target = player.transform;
            fade.lookHeight = follow.lookHeight;
        }

        void Update()
        {
            if (player == null)
                return;

            if (IsOfficeExploreScene()
                && !corridorHeard
                && player.transform.position.x > -2f
                && player.transform.position.z < 3f)
            {
                corridorHeard = true;
                Say("灯光闪了一下。广播：请前往红色工作间领取精神舒缓药物。员工守则写着，与守则冲突时以守则为准。", 7f);
            }

            if (Input.GetKeyDown(KeyCode.E))
                PressInteract();
            if (Input.GetKeyDown(KeyCode.R))
                ResetLevel();

            if (Time.time > SubtitleUntil)
                Subtitle = "";
            if (Time.time > BannerUntil)
                Banner = "";
        }

        void OnPlayerHit(StealthHitInfo info)
        {
            HitCount++;
            Banner = "受到攻击";
            BannerUntil = Time.time + 1.4f;
        }

        void OnConfirmed(StealthConfirmInfo info)
        {
            Banner = "已被确认发现。";
            BannerUntil = Time.time + 2.4f;
        }

        public const float InteractRange = 1.85f;
        /// <summary>NPC 对话交互距离（比普通道具更远）。</summary>
        public const float NpcInteractRange = 3.5f;

        public void PressInteract()
        {
            if (StoryDirector.BlocksWorldUse)
                return;
            if (player == null || player.IsDead || player.IsVaulting)
                return;
            if (player.TryBeginVault())
            {
                Say("翻过矮柜台。", 1.4f);
                return;
            }

            TryInteract();
        }

        public void Say(string text, float seconds)
        {
            Subtitle = text;
            SubtitleUntil = Time.time + seconds;
        }

        public void GiveBait()
        {
            if (itemSystem != null)
            {
                itemSystem.PickupItem("bait", 1, true);
                return;
            }
            legacyHasBait = true;
            Say("拿到投掷诱饵。按 G 扔出，敌人只会调查落点。", 3.5f);
        }

        public void GiveTalisman()
        {
            if (itemSystem != null)
            {
                itemSystem.PickupItem("talisman", 1, true);
                return;
            }
            legacyHasTalisman = true;
            Say("拿到符咒。贴在敌人背后按 E。", 3.5f);
        }

        public void CollectRecord()
        {
            HasRecord = true;
            Objective = "返回支线房旁出口。";
            Say("拿到异常工位记录。", 3f);
        }

        public void GiveKey()
        {
            HasKey = true;
            Say("拿到门禁卡。", 2f);
        }

        /// <summary>交互提示：缺卡等状态不加 E 前缀；已含「按E/E」的文案原样返回。</summary>
        public static string FormatInteractPrompt(IOfficeInteractable item)
        {
            if (item == null)
                return "";
            string prompt = item.Prompt;
            if (string.IsNullOrEmpty(prompt))
                return "";
            if (prompt.StartsWith("缺少", System.StringComparison.Ordinal))
                return prompt;
            if (prompt.StartsWith("按E", System.StringComparison.OrdinalIgnoreCase)
                || prompt.StartsWith("按 e", System.StringComparison.OrdinalIgnoreCase)
                || prompt.StartsWith("E ", System.StringComparison.OrdinalIgnoreCase)
                || prompt.StartsWith("E\u00a0", System.StringComparison.OrdinalIgnoreCase))
                return prompt;
            return "E  " + prompt;
        }

        public void TryExit()
        {
            if (!HasRecord)
            {
                Say("尚未取得异常工位记录。", 2.5f);
                return;
            }

            Escaped = true;
            Objective = "已撤离。按 R 重新测试。";
            Say("撤离成功。按 R 可以重开本关。", 4f);
        }

        public void ThrowBait()
        {
            if (itemSystem != null)
            {
                if (!itemSystem.UseById("bait"))
                    Say("没有诱饵。支线房工作台可以拿。", 2f);
                return;
            }

            if (!HasBait || player == null)
            {
                Say("没有诱饵。支线房工作台可以拿。", 2f);
                return;
            }

            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();
            Vector3 land = player.transform.position + forward * 4.2f;
            legacyHasBait = false;
            StealthNoise.Emit(player.transform.position, StealthNoiseKind.ItemUse, true, this);
            StealthNoise.Emit(land, StealthNoiseKind.ThrowLanding, false, this);
            Say("诱饵落在前方约 4 米。", 2f);
        }

        public void FireFlash()
        {
            if (!flashEnabled || player == null)
            {
                Say("强光测试已关闭。", 2f);
                return;
            }

            if (itemSystem != null && itemSystem.HasItem("flash"))
            {
                itemSystem.UseById("flash");
                return;
            }

            Vector3 origin = player.transform.position + Vector3.up * 1.2f;
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            forward.Normalize();
            int mask = LayerMask.GetMask(StealthLayers.Obstacle);
            int hits = 0;
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;
                Vector3 to = enemy.transform.position + Vector3.up - origin;
                float distance = to.magnitude;
                if (distance > flashRange)
                    continue;
                if (Vector3.Angle(forward, to) > 35f)
                    continue;
                if (mask != 0 && Physics.Raycast(origin, to / distance, distance, mask, QueryTriggerInteraction.Ignore))
                    continue;
                enemy.ApplyDisable(flashDuration, true);
                if (!enemy.IsStunned && enemy.profile != null && enemy.profile.immuneToFlash)
                    continue;
                hits++;
            }

            StealthNoise.Emit(player.transform.position, StealthNoiseKind.ItemUse, true, this);
            Say(hits > 0 ? "强光照中了 " + hits + " 个会受到影响的敌人。" : "强光没有照中可影响的敌人。", 2f);
        }

        public void TryBackstabNearest()
        {
            if (itemSystem != null && itemSystem.HasItem("talisman"))
            {
                itemSystem.UseById("talisman");
                return;
            }

            EnemyAgent best = null;
            float bestDistance = 2.2f;
            Vector3 from = player.transform.position;
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                float distance = Vector3.Distance(from, enemies[i].transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = enemies[i];
                }
            }

            if (best == null)
            {
                Say("附近没有敌人。", 1.6f);
                return;
            }

            bool ok = best.TryBackstab(this, HasTalisman, out string reason);
            if (ok)
                legacyHasTalisman = false;
            Say(reason, 2f);
        }

        public bool TalismanWouldConsumeInteract()
        {
            if (!HasTalisman || player == null)
                return false;
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null)
                    continue;
                if (Vector3.Distance(player.transform.position, enemies[i].transform.position) < 1.7f)
                    return true;
            }

            return false;
        }

        public IOfficeInteractable FindNearestInteractable()
        {
            if (player == null)
                return null;

            float bestDistance = float.MaxValue;
            IOfficeInteractable chosen = null;
            MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>();
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (!(behaviours[i] is IOfficeInteractable interactable))
                    continue;
                if (!interactable.CanUse(this))
                    continue;

                float maxRange = InteractRange;
                if (behaviours[i] is StoryNpc)
                    maxRange = NpcInteractRange;
                else if (behaviours[i] is LandlineEndingInteractable landline)
                    maxRange = landline.InteractRange;
                float distance = InteractDistance(player.transform.position, behaviours[i]);
                if (distance > maxRange)
                    continue;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    chosen = interactable;
                }
            }

            return chosen;
        }

        /// <summary>
        /// 交互距离：优先到碰撞体最近点（含子物体；门枢在 1.9m 高时按中心点会永远够不着）。
        /// NPC / 关卡出口优先按可见模型包围盒（根节点常与 FBX 子物体错位，且门 FBX 常无 Collider）。
        /// 无碰撞体时用水平距离，避免 Y 抬高误判。
        /// </summary>
        public static float InteractDistance(Vector3 playerPos, Component target)
        {
            if (target == null)
                return float.MaxValue;

            // 桌上/空中的拾取物（门禁卡等）按水平距离，避免 Y 偏高导致永远够不着。
            if (UsesPlanarInteractDistance(target))
            {
                if (TryRendererInteractDistance(playerPos, target.transform, out float planarVisual, planar: true))
                    return planarVisual;
                return PlanarDistance(playerPos, target.transform.position);
            }

            if (target is StoryNpc || target is LevelTransitionPoint)
            {
                if (TryRendererInteractDistance(playerPos, target.transform, out float visualDistance))
                    return visualDistance;
            }

            Collider col = target.GetComponent<Collider>();
            if (col == null || !col.enabled)
                col = target.GetComponentInChildren<Collider>();
            if (col != null && col.enabled)
            {
                Vector3 closest = col.ClosestPoint(playerPos);
                return Vector3.Distance(playerPos, closest);
            }

            if (TryRendererInteractDistance(playerPos, target.transform, out float fallbackVisual))
                return fallbackVisual;

            return PlanarDistance(playerPos, target.transform.position);
        }

        static bool UsesPlanarInteractDistance(Component target)
        {
            if (target is Items.ItemPickupProp || target is StoryPickup || target is LandlineEndingInteractable)
                return true;
            if (target is OfficeProp prop)
            {
                return prop.kind == OfficeProp.Kind.Key
                       || prop.kind == OfficeProp.Kind.Bait
                       || prop.kind == OfficeProp.Kind.Talisman
                       || prop.kind == OfficeProp.Kind.Record;
            }

            return false;
        }

        static float PlanarDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static bool TryRendererInteractDistance(Vector3 playerPos, Transform root, out float distance, bool planar = false)
        {
            distance = float.MaxValue;
            if (root == null)
                return false;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;

                any = true;
                Vector3 closest = renderer.bounds.ClosestPoint(playerPos);
                float d = planar ? PlanarDistance(playerPos, closest) : Vector3.Distance(playerPos, closest);
                if (d < distance)
                    distance = d;
            }

            return any;
        }

        void TryInteract()
        {
            if (TalismanWouldConsumeInteract())
            {
                if (itemSystem != null && itemSystem.UseById("talisman"))
                    return;

                EnemyAgent nearest = null;
                float best = 1.7f;
                var enemies = EnemyRegistry.Copy();
                for (int i = 0; i < enemies.Count; i++)
                {
                    float distance = Vector3.Distance(player.transform.position, enemies[i].transform.position);
                    if (distance < best)
                    {
                        best = distance;
                        nearest = enemies[i];
                    }
                }

                if (nearest != null && nearest.TryBackstab(this, true, out string reason))
                {
                    legacyHasTalisman = false;
                    Say(reason, 2f);
                    return;
                }
            }

            IOfficeInteractable chosen = FindNearestInteractable();
            if (chosen == null)
            {
                Say("附近没有可交互的东西。", 1.4f);
                return;
            }

            chosen.Use(this);
        }

        public void ResetLevel()
        {
            HasRecord = false;
            Escaped = false;
            HasKey = false;
            legacyHasBait = false;
            legacyHasTalisman = false;
            HitCount = 0;
            corridorHeard = false;
            Objective = "阅读公告，进入红色工作间，取得异常工位记录后撤离。";
            Banner = "";
            if (player != null)
                player.ResetState();
            if (itemSystem != null)
                itemSystem.ResetInventory();
            AttachFollowCamera();
            if (water != null)
                water.ResetZone();
            if (branchDoor != null)
                branchDoor.ResetDoor();
            OfficeFlicker flicker = FindObjectOfType<OfficeFlicker>();
            if (flicker != null)
                flicker.ResetFlicker();

            OfficeProp[] props = FindObjectsOfType<OfficeProp>();
            for (int i = 0; i < props.Length; i++)
                props[i].ResetProp();

            ItemPickupProp[] pickups = FindObjectsOfType<ItemPickupProp>();
            for (int i = 0; i < pickups.Length; i++)
                pickups[i].ResetProp();

            StoryPickup[] storyPickups = FindObjectsOfType<StoryPickup>();
            for (int i = 0; i < storyPickups.Length; i++)
                storyPickups[i].ResetProp();

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null)
                    enemies[i].ResetState();
            }

            StoryDirector.ResetActiveRun();
            Say("测试已重置。", 1.6f);
        }
    }
}
