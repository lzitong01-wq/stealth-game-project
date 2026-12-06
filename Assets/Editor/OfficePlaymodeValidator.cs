using System.Collections.Generic;
using System.Text;
using StealthPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    [InitializeOnLoad]
    public static class OfficePlaymodeValidator
    {
        public const string KeyRun = "OfficePrototype.RunChecks";
        const string KeyResult = "OfficePrototype.Result";

        static bool started;
        static int phase;
        static float phaseStart;
        static float realStart;
        static int failures;
        static int vaultNoises;
        static StringBuilder log;
        static readonly List<float> healthMarks = new List<float>();
        static GameObject blocker;
        static Vector3 deadPosition;
        static bool sawAttack;
        static bool acted;
        static bool intelWalkStarted;
        static bool closeNoted;
        static bool joinNoted;

        static OfficePlaymodeValidator()
        {
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.delayCall += PlayIfRequested;
        }

        static void PlayIfRequested()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            string flag = System.IO.Path.Combine(DirectoryParent(), "Temp/play-office-checks.txt");
            if (!System.IO.File.Exists(flag))
                return;
            System.IO.File.Delete(flag);
            PlayChecks();
        }

        [MenuItem("Tools/Stealth Prototype/Play Office Checks")]
        public static void PlayChecks()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/EnemyTest_Office.unity");
            SessionState.SetBool(KeyRun, true);
            EditorApplication.isPlaying = true;
        }

        public static void PlayChecksBatch()
        {
            PlayChecks();
        }

        static void OnEditorUpdate()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string flag = System.IO.Path.Combine(DirectoryParent(), "Temp/play-office-checks.txt");
                if (System.IO.File.Exists(flag))
                {
                    System.IO.File.Delete(flag);
                    PlayChecks();
                    return;
                }
            }

            if (!SessionState.GetBool(KeyRun, false))
                return;
            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
                return;

            if (!started)
            {
                started = true;
                phase = 0;
                failures = 0;
                vaultNoises = 0;
                healthMarks.Clear();
                intelWalkStarted = false;
                closeNoted = false;
                joinNoted = false;
                log = new StringBuilder();
                realStart = Time.realtimeSinceStartup;
                phaseStart = Time.time;
                Time.timeScale = 2f;
                Time.maximumDeltaTime = 0.05f;
                StealthSignals.PlayerHit += OnHit;
                StealthSignals.NoiseEmitted += OnNoise;
                Note("开始 Play 验收");
            }

            try
            {
                // batchmode 无头低帧率下 Time.maximumDeltaTime=0.05f 会拖慢游戏时间推进，
                // 真实耗时可达编辑器模式的数倍。放宽真实时间预算避免误判超时；
                // 各阶段仍按游戏时间判定，验收断言逻辑不变。
                if (Time.realtimeSinceStartup - realStart > 600f)
                {
                    Fail("总超时");
                    Finish();
                    return;
                }

                Tick();
            }
            catch (System.Exception exception)
            {
                Fail("异常 " + exception.GetType().Name + " " + exception.Message);
                Finish();
            }
        }

        static void OnHit(StealthHitInfo info)
        {
            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            if (session != null && session.player != null)
                healthMarks.Add(session.player.Health);
        }

        static void OnNoise(StealthNoiseInfo info)
        {
            if (info.kind == StealthNoiseKind.Vault)
                vaultNoises++;
        }

        static void Tick()
        {
            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            if (session == null || session.player == null || !Ready())
            {
                if (Time.time - phaseStart > 12f)
                {
                    int enemies = EnemyRegistry.Copy().Count;
                    Fail("场景没有就绪 session=" + (session != null) + " enemies=" + enemies);
                    Finish();
                }

                return;
            }

            PrototypePlayerController player = session.player;
            EnemyAgent t1 = EnemyRegistry.Find("T1-Vent");
            EnemyAgent main = EnemyRegistry.Find("T2-Main");
            EnemyAgent side = EnemyRegistry.Find("T2-Side");
            EnemyAgent far = EnemyRegistry.Find("T2-Far");
            if (t1 == null || main == null || side == null || far == null)
            {
                Fail("缺少四只敌人");
                Finish();
                return;
            }

            switch (phase)
            {
                case 0:
                    EnsureRig(player);
                    session.ResetLevel();
                    Note("操作：蹲在矮柜台北侧，面向柜台");
                    FaceCounter(player, true);
                    t1.WarpTo(new Vector3(12f, 0.02f, 2.5f), Vector3.back);
                    vaultNoises = 0;
                    Next("等待翻越提示");
                    break;
                case 1:
                    if (!Wait(0.25f)) return;
                    Check(player.VaultPrompt == "E 翻越", "下蹲贴柜台时提示 E 翻越，实际「" + player.VaultPrompt + "」 " + player.VaultDebug);
                    Note("操作：按 E");
                    float before = vaultNoises;
                    Store(new Vector3(before, player.transform.position.z, 0f));
                    session.PressInteract();
                    Next("翻越过程");
                    break;
                case 2:
                    if (player.IsVaulting && !Wait(4f)) return;
                    if (!player.IsVaulting && !Wait(0.05f)) return;
                    Check(!player.IsVaulting, "翻越结束并交还控制");
                    Check(player.transform.position.z < -0.45f, "落到柜台南侧 z=" + player.transform.position.z.ToString("0.00"));
                    Check(player.IsCrouching && !player.IsDead, "落地后保持蹲姿");
                    Check(vaultNoises == Mathf.RoundToInt(Stored().x) + 1, "跨越时只发出一次翻越声，次数 " + vaultNoises);
                    Check(t1.IsEngaged && t1.LastClueSource == ClueSource.PlayerSound, "类型1听见翻越并确认，线索 " + t1.ClueLabel);
                    Check(FlatDistance(t1.LastCluePosition, new Vector3(12f, 0f, 0f)) < 1.6f, "类型1追向柜台附近声源 " + t1.LastCluePosition.ToString("0.0"));
                    session.ResetLevel();
                    Note("操作：站在柜台前按 E");
                    FaceCounter(player, false);
                    Next("站立不翻越");
                    break;
                case 3:
                    if (!Wait(0.2f)) return;
                    float z = player.transform.position.z;
                    session.PressInteract();
                    Check(!player.IsVaulting && player.transform.position.z > 0.4f, "站着不会翻越");
                    Note("操作：蹲着背对柜台按 E");
                    player.Teleport(new Vector3(12f, 0.02f, 1.05f), true);
                    player.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                    Next("背对不翻越");
                    break;
                case 4:
                    if (!Wait(0.2f)) return;
                    Check(player.VaultPrompt == "", "背对柜台没有翻越提示");
                    session.PressInteract();
                    Check(!player.IsVaulting && player.transform.position.z > 0.4f, "背对柜台不会翻越");
                    Note("操作：蹲着面向高隔断");
                    player.Teleport(new Vector3(9.35f, 0.02f, 1.2f), true);
                    player.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
                    Next("高墙不翻越");
                    break;
                case 5:
                    if (!Wait(0.2f)) return;
                    Check(player.VaultPrompt == "", "高墙没有翻越提示");
                    bool wall = player.TryBeginVault();
                    Check(!wall && !player.IsVaulting, "面对高墙不会翻越");
                    Note("操作：落点被障碍堵住");
                    FaceCounter(player, true);
                    blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blocker.name = "VaultBlocker";
                    blocker.layer = StealthLayers.ObstacleIndex;
                    // 翻越落点现在会越过柜台再前滚 1m，挡板必须盖住整段落点，
                    // 否则短落点被挡、长落点却通过，测不出「落点被堵」。
                    blocker.transform.position = new Vector3(12f, 0.9f, -1.9f);
                    blocker.transform.localScale = new Vector3(3.2f, 1.8f, 3.8f);
                    Physics.SyncTransforms();
                    Next("落点被堵");
                    break;
                case 6:
                    if (!Wait(0.15f)) return;
                    bool blocked = player.TryBeginVault();
                    Check(!blocked && !player.IsVaulting, "落点被堵时不开始翻越");
                    if (blocker != null)
                        Object.Destroy(blocker);
                    blocker = null;
                    session.ResetLevel();
                    Note("操作：连续按两次 E");
                    FaceCounter(player, true);
                    vaultNoises = 0;
                    Next("连续按 E");
                    break;
                case 7:
                    if (!Wait(0.2f)) return;
                    session.PressInteract();
                    session.PressInteract();
                    Next("等待单次翻越结束");
                    break;
                case 8:
                    if (player.IsVaulting && !Wait(4f)) return;
                    Check(vaultNoises == 1, "连续按 E 只翻越一次，声音 " + vaultNoises);
                    Check(player.transform.position.z < -0.45f && player.transform.position.z > -2.2f, "只跨到对面一次 z=" + player.transform.position.z.ToString("0.00"));
                    session.ResetLevel();
                    Note("操作：站在支线房门前按 E");
                    OfficeProp door = null;
                    OfficeProp[] props = Object.FindObjectsOfType<OfficeProp>();
                    for (int i = 0; i < props.Length; i++)
                    {
                        if (props[i] != null && props[i].kind == OfficeProp.Kind.Door)
                            door = props[i];
                    }

                    Vector3 doorSpot = door != null
                        ? door.transform.position + Vector3.back * 0.85f
                        : new Vector3(12f, 0.02f, 6.55f);
                    doorSpot.y = door != null ? door.transform.position.y : 1.2f;
                    player.Teleport(new Vector3(doorSpot.x, 0.02f, doorSpot.z), false);
                    if (player.GetComponent<CharacterController>() != null)
                        player.GetComponent<CharacterController>().enabled = false;
                    player.transform.position = doorSpot;
                    session.PressInteract();
                    if (player.GetComponent<CharacterController>() != null)
                        player.GetComponent<CharacterController>().enabled = true;
                    Store(door != null ? door.transform.position : Vector3.zero);
                    Next("门交互");
                    break;
                case 9:
                    if (!Wait(0.05f)) return;
                    Check(string.IsNullOrEmpty(player.VaultPrompt), "门前不提示翻越");
                    Check(session.Subtitle.Contains("锁") || session.Subtitle.Contains("门"),
                        "E 仍按门的原提示：" + session.Subtitle + " 门 " + Stored().ToString("0.0") + " 人 " + player.transform.position.ToString("0.0"));
                    session.ResetLevel();
                    Note("操作：在类型1旁边蹲着移动");
                    t1.WarpTo(OfficeLayout.Type1Post, Vector3.left);
                    player.Teleport(OfficeLayout.Type1Post + Vector3.left * 1.1f, true);
                    Next("蹲行静音");
                    break;
                case 10:
                    if (!Wait(0.15f)) return;
                    CharacterController body = player.GetComponent<CharacterController>();
                    body.Move(Vector3.forward * 0.6f);
                    if (!Wait(0.55f)) return;
                    Check(t1.State == EnemyBehaviorState.Patrol && !t1.IsEngaged, "稳定蹲行不惊动类型1，状态 " + t1.StateLabel);
                    Note("操作：站立走出一步");
                    player.Teleport(OfficeLayout.Type1Post + Vector3.left * 1.1f, false);
                    Next("步行发声");
                    break;
                case 11:
                    if (!Wait(0.1f)) return;
                    if (!acted)
                    {
                        acted = true;
                        player.GetComponent<CharacterController>().Move(Vector3.forward * 0.8f);
                        player.GetComponent<PrototypeSenseAdapter>().EmitLocomotionNoise(false);
                    }

                    if (!Wait(0.35f)) return;
                    Check(t1.IsEngaged && t1.LastClueSource == ClueSource.PlayerSound, "类型1听见步行");
                    Vector3 heard = t1.LastCluePosition;
                    player.Teleport(OfficeLayout.PlayerSpawn, true);
                    Store(heard);
                    Note("操作：离开后不再发声，等待 10 秒");
                    Next("十秒回巡逻");
                    break;
                case 12:
                    if (!Wait(10.4f)) return;
                    Check(t1.State == EnemyBehaviorState.Patrol && !t1.IsEngaged, "连续 10 秒无新线索后回巡逻，状态 " + t1.StateLabel);
                    Check(FlatDistance(Stored(), t1.LastCluePosition) < 1.5f || !t1.HasClue, "安静后不再改写声源");
                    session.ResetLevel();
                    t1.WarpTo(OfficeLayout.Type1Post, Vector3.left);
                    player.Teleport(OfficeLayout.Type1Post + Vector3.left * 1f, false);
                    Note("操作：疾跑发声");
                    player.GetComponent<PrototypeSenseAdapter>().EmitLocomotionNoise(true);
                    Next("疾跑");
                    break;
                case 13:
                    if (!Wait(0.3f)) return;
                    Check(t1.IsEngaged, "类型1听见疾跑");
                    session.ResetLevel();
                    t1.WarpTo(OfficeLayout.Type1Post, Vector3.left);
                    player.Teleport(OfficeLayout.Type1Post + Vector3.left * 1f, false);
                    Note("操作：开始下蹲");
                    player.BeginCrouch();
                    Next("下蹲声");
                    break;
                case 14:
                    if (!Wait(0.3f)) return;
                    Check(t1.IsEngaged && player.IsCrouching, "开始下蹲会在听觉范围内被听见");
                    session.ResetLevel();
                    main.WarpTo(OfficeLayout.Type2A, Vector3.forward);
                    side.waypoints = new PatrolWaypoint[0];
                    far.waypoints = new PatrolWaypoint[0];
                    side.WarpTo(new Vector3(12f, 0.02f, -5.8f), Vector3.back);
                    far.WarpTo(OfficeLayout.Type2C, Vector3.left);
                    player.Teleport(OfficeLayout.CounterSpot, false);
                    Note("操作：站在柜台前让类型2看着");
                    Next("中距离警觉");
                    break;
                case 15:
                    if (!Wait(0.4f)) return;
                    Check(main.LastVision.reason == VisionBlockReason.Visible, "柜台前站立被看见：" + main.LastVision.reason);
                    Check(main.State == EnemyBehaviorState.Alert && !main.IsEngaged, "远于 2 米先警觉，状态 " + main.StateLabel);
                    player.Teleport(OfficeLayout.CounterSpot, true);
                    main.WarpTo(OfficeLayout.Type2A, Vector3.forward);
                    Next("柜台下蹲");
                    break;
                case 16:
                    if (!Wait(0.45f)) return;
                    Vector3 eye = main.EyePosition;
                    Vector3 seen = player.VisionPoint;
                    Vector3 ray = seen - eye;
                    string hitName = "无";
                    if (ray.sqrMagnitude > 0.01f
                        && Physics.Raycast(eye, ray.normalized, out RaycastHit coverHit, ray.magnitude, 1 << StealthLayers.ObstacleIndex, QueryTriggerInteraction.Ignore)
                        && coverHit.collider != null)
                        hitName = coverHit.collider.name;
                    Check(main.LastVision.reason == VisionBlockReason.Occluded,
                        "下蹲被柜台挡住：" + main.LastVision.reason
                        + " 遮挡层 " + main.occlusionMask.value
                        + " 射线 " + hitName
                        + " 眼 " + eye.ToString("0.00")
                        + " 点 " + seen.ToString("0.00"));
                    player.Teleport(OfficeLayout.CounterSpot, false);
                    Next("重新站立满 3 秒");
                    break;
                case 17:
                    if (!Wait(3.4f)) return;
                    if (!intelWalkStarted)
                    {
                        Check(main.IsEngaged, "连续可见 3 秒后确认");
                        Check(side.LastClueSource == ClueSource.Intel, "T2-Side 收到情报，线索 " + side.ClueLabel);
                        Check(side.State == EnemyBehaviorState.Search || side.State == EnemyBehaviorState.Chase, "T2-Side 去线索附近，状态 " + side.StateLabel);
                        Check(far.State == EnemyBehaviorState.Patrol && !far.IsEngaged && far.LastClueSource != ClueSource.Intel, "T2-Far 继续巡逻，状态 " + far.StateLabel);
                        Check(side.IntelPointCount >= 2, "情报搜索点至少 2 个，实际 " + side.IntelPointCount);
                        if (side.IntelPointCount >= 2)
                            Note("搜索点0 " + side.IntelPointAt(0).ToString("0.00") + " 点1 " + side.IntelPointAt(1).ToString("0.00"));
                        player.Teleport(OfficeLayout.PlayerSpawn, true);
                        intelWalkStarted = true;
                        return;
                    }

                    if (side.IntelPointCount >= 2
                        && side.State == EnemyBehaviorState.Search
                        && side.IntelPointIndex == 1
                        && side.IntelHolding
                        && Flat(side.transform.position, side.IntelPointAt(1)) <= 1.1f)
                    {
                        Check(true, "T2-Side 走到第二个搜索点并停留，位置 " + side.transform.position.ToString("0.00")
                            + " 点 " + side.IntelPointAt(1).ToString("0.00"));
                        Check(far.State == EnemyBehaviorState.Patrol && far.LastClueSource != ClueSource.Intel, "走到第二点时 T2-Far 仍巡逻，状态 " + far.StateLabel);
                        intelWalkStarted = false;
                        session.ResetLevel();
                        main.WarpTo(new Vector3(6f, 0.02f, -6f), Vector3.forward);
                        player.Teleport(new Vector3(6f, 0.02f, -4.3f), false);
                        Note("操作：贴脸站立，确认后应追击而不是先搜");
                        Next("近距确认");
                        return;
                    }

                    if (Time.time - phaseStart > 20f)
                    {
                        Fail("T2-Side 没有走到第二个搜索点，状态 " + side.StateLabel
                            + " 序号 " + side.IntelPointIndex
                            + " 停留 " + side.IntelHolding
                            + " 位置 " + side.transform.position.ToString("0.00")
                            + " 点数 " + side.IntelPointCount);
                        intelWalkStarted = false;
                        session.ResetLevel();
                        main.WarpTo(new Vector3(6f, 0.02f, -6f), Vector3.forward);
                        player.Teleport(new Vector3(6f, 0.02f, -4.3f), false);
                        Note("操作：贴脸站立，确认后应追击而不是先搜");
                        Next("近距确认");
                    }
                    break;
                case 18:
                    if (!closeNoted)
                    {
                        if (!Wait(0.45f)) return;
                        Check(!main.IsEngaged && main.State == EnemyBehaviorState.Alert, "贴脸也先警觉，不立即发现，状态 " + main.StateLabel);
                        closeNoted = true;
                        return;
                    }

                    if (!Wait(3.3f)) return;
                    Check(main.IsEngaged, "贴脸也要连续可见 3 秒后才发现");
                    Check(main.State == EnemyBehaviorState.Chase || main.State == EnemyBehaviorState.Attack, "发现后进入追击或攻击，状态 " + main.StateLabel);
                    healthMarks.Clear();
                    player.Teleport(new Vector3(6f, 0.02f, -2.2f), false);
                    sawAttack = false;
                    closeNoted = false;
                    Next("攻击前摇挥空");
                    break;
                case 19:
                    if (!sawAttack)
                    {
                        if (main.State == EnemyBehaviorState.Attack && player.Health > 2.5f)
                        {
                            sawAttack = true;
                            player.Teleport(new Vector3(2.2f, 0.02f, -8f), false);
                            phaseStart = Time.time;
                        }
                        else if (Wait(3f))
                        {
                            Fail("没有进入攻击，状态 " + main.StateLabel + " 血 " + player.Health);
                            Next("改为直接承受攻击");
                        }

                        return;
                    }

                    if (!Wait(1.1f)) return;
                    Check(player.Health > 2.5f, "前摇期间离开后没有被命中，血 " + player.Health.ToString("0"));
                    player.Teleport(new Vector3(6f, 0.02f, -4.55f), false);
                    main.WarpTo(new Vector3(6f, 0.02f, -6f), Vector3.forward);
                    healthMarks.Clear();
                    Note("操作：站在攻击距离内连续承受命中");
                    Next("三次受击");
                    break;
                case 20:
                    if (!player.IsDead && !Wait(8f)) return;
                    Check(player.IsDead && player.Health <= 0.01f, "第三次命中后死亡，血 " + player.Health.ToString("0"));
                    Check(healthMarks.Count >= 3, "命中次数 " + healthMarks.Count);
                    bool steps = healthMarks.Count >= 3
                        && Mathf.Approximately(healthMarks[0], 2f)
                        && Mathf.Approximately(healthMarks[1], 1f)
                        && healthMarks[2] <= 0.01f;
                    Check(steps, "血条对应血量依次为 " + string.Join(",", healthMarks));
                    deadPosition = player.transform.position;
                    Next("死亡后失去控制");
                    break;
                case 21:
                    if (!acted && Wait(0.35f))
                    {
                        acted = true;
                        session.PressInteract();
                        CharacterController deadBody = player.GetComponent<CharacterController>();
                        if (deadBody != null && deadBody.enabled)
                            deadBody.Move(Vector3.forward);
                    }

                    if (!Wait(1.4f)) return;
                    Check(player.IsDead, "死亡状态保持");
                    Check(FlatDistance(player.transform.position, deadPosition) < 0.05f, "死亡后移动键不改变位置");
                    Check(main.State != EnemyBehaviorState.Attack && main.State != EnemyBehaviorState.Chase, "敌人停止追击和攻击，状态 " + main.StateLabel);
                    Transform slots = player.transform.Find("HealthSlots");
                    Check(slots == null || !slots.gameObject.activeSelf, "倒地后头顶血条隐藏");
                    Note("操作：按 R 重开");
                    session.ResetLevel();
                    Next("重开");
                    break;
                case 22:
                    if (!Wait(0.3f)) return;
                    Check(!player.IsDead && player.Health >= 2.9f && !player.IsVaulting, "重开后满血、可操作，血 " + player.Health.ToString("0"));
                    CharacterController resetBody = player.GetComponent<CharacterController>();
                    Vector3 resetAt = player.transform.position;
                    resetBody.Move(Vector3.right * 0.4f);
                    Check(!player.IsDead, "重开后不再处于死亡");
                    session.ResetLevel();
                    t1.WarpTo(OfficeLayout.Type1Post, Vector3.left);
                    player.Teleport(OfficeLayout.Type1Post + Vector3.left * 1.15f, false);
                    player.GetComponent<PrototypeSenseAdapter>().EmitLocomotionNoise(false);
                    Note("操作：贴着听觉哨卫站立发声，等它进入攻击后立刻蹲稳");
                    Next("蹲稳取消攻击");
                    break;
                case 23:
                    if (!acted)
                    {
                        if (t1.State == EnemyBehaviorState.Attack && t1.IsAttackWindup && player.Health > 2.5f)
                        {
                            acted = true;
                            player.BeginCrouch();
                            Store(t1.LastCluePosition);
                            phaseStart = Time.time;
                        }
                        else if (Wait(2f))
                        {
                            Fail("没有进入未命中的攻击，状态 " + t1.StateLabel + " 血 " + player.Health.ToString("0"));
                            Next("蹲稳后离开");
                        }

                        return;
                    }

                    if (!Wait(1.3f)) return;
                    Check(player.IsCrouching && player.Health > 2.5f, "蹲稳后未命中的攻击被取消，血 " + player.Health.ToString("0"));
                    Check(t1.State == EnemyBehaviorState.Search && !t1.IsAttackWindup, "哨卫改为搜索最后声源，状态 " + t1.StateLabel);
                    Check(FlatDistance(t1.LastCluePosition, Stored()) < 0.4f, "声源停在下蹲处 " + t1.LastCluePosition.ToString("0.00"));
                    player.Teleport(OfficeLayout.PlayerSpawn, true);
                    t1.WarpTo(OfficeLayout.PlayerSpawn + Vector3.right * 1.1f, Vector3.left);
                    Note("操作：蹲着离开，并把哨卫放到身边");
                    Next("蹲稳后离开");
                    break;
                case 24:
                    if (!Wait(1.3f)) return;
                    Check(player.IsCrouching && player.Health > 2.5f, "走进近战距离也没有补刀，血 " + player.Health.ToString("0"));
                    Check(t1.State != EnemyBehaviorState.Attack && t1.State != EnemyBehaviorState.Chase, "没有按距离重新追击，状态 " + t1.StateLabel);
                    Check(FlatDistance(t1.LastCluePosition, Stored()) < 0.4f, "仍只记最后声源 " + t1.LastCluePosition.ToString("0.00"));
                    Vector3 heardAgain = t1.transform.position + t1.transform.forward * 1.2f;
                    heardAgain.y = 0.02f;
                    player.Teleport(heardAgain, false);
                    player.GetComponent<PrototypeSenseAdapter>().EmitLocomotionNoise(false);
                    Note("操作：站起来走动");
                    Next("再次走动被追");
                    break;
                case 25:
                    if (!Wait(0.4f)) return;
                    Check(!player.IsCrouching && t1.IsEngaged, "再次站立走动被听见");
                    Check(t1.State == EnemyBehaviorState.Chase || t1.State == EnemyBehaviorState.Attack, "哨卫重新追击，状态 " + t1.StateLabel);
                    Check(FlatDistance(t1.LastCluePosition, player.transform.position) < 1.6f, "新声源在玩家身边 " + t1.LastCluePosition.ToString("0.00"));
                    Next("近处无视线也参战");
                    break;
                case 26:
                    if (!joinNoted)
                    {
                        session.ResetLevel();
                        main.WarpTo(new Vector3(12f, 0.02f, -2.2f), Vector3.forward);
                        side.waypoints = new PatrolWaypoint[0];
                        far.waypoints = new PatrolWaypoint[0];
                        side.WarpTo(new Vector3(16.2f, 0.02f, 1.65f), Vector3.left);
                        far.WarpTo(OfficeLayout.Type2C, Vector3.left);
                        player.Teleport(OfficeLayout.CounterSpot, false);
                        if (blocker != null)
                            UnityEngine.Object.Destroy(blocker);
                        blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        blocker.name = "IntelWall";
                        blocker.layer = StealthLayers.ObstacleIndex;
                        blocker.transform.position = new Vector3(14.2f, 1.3f, 1.65f);
                        blocker.transform.localScale = new Vector3(0.5f, 3f, 4f);
                        joinNoted = true;
                        phaseStart = Time.time;
                        return;
                    }

                    if (!Wait(3.5f)) return;
                    Check(main.IsEngaged, "主视觉敌人确认后广播");
                    Check(side.LastVision.reason != VisionBlockReason.Visible, "隔墙时 T2-Side 看不见玩家：" + side.LastVision.reason
                        + " 位置 " + side.transform.position.ToString("0.00")
                        + " 眼 " + side.EyePosition.ToString("0.00"));
                    Check(side.State == EnemyBehaviorState.Chase || side.State == EnemyBehaviorState.Attack, "距离发现位置够近时无视线也参战，状态 " + side.StateLabel);
                    Check(far.State == EnemyBehaviorState.Patrol && far.LastClueSource != ClueSource.Intel, "范围外仍不响应，状态 " + far.StateLabel);
                    if (blocker != null)
                        UnityEngine.Object.Destroy(blocker);
                    blocker = null;
                    joinNoted = false;
                    Finish();
                    break;
            }
        }

        static void EnsureRig(PrototypePlayerController player)
        {
            if (player.maxHealth < 1f)
                player.maxHealth = 3f;
            if (player.GetComponent<PlayerHealthBar>() == null)
                player.gameObject.AddComponent<PlayerHealthBar>().player = player;
            GameObject counter = GameObject.Find("LowCounter");
            if (counter != null && counter.GetComponent<VaultCover>() == null)
                counter.AddComponent<VaultCover>();
        }

        static void FaceCounter(PrototypePlayerController player, bool crouch)
        {
            player.Teleport(new Vector3(12f, 0.02f, 1.05f), crouch);
            player.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        }

        static Vector3 stored;

        static void Store(Vector3 value)
        {
            stored = value;
        }

        static Vector3 Stored()
        {
            return stored;
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static bool Ready()
        {
            var enemies = EnemyRegistry.Copy();
            if (enemies.Count < 4)
                return false;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] == null || !enemies[i].IsReady)
                    return false;
            }

            return true;
        }

        static bool Wait(float seconds)
        {
            return Time.time - phaseStart >= seconds;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static void Next(string title)
        {
            Note("进入：" + title);
            phase++;
            phaseStart = Time.time;
            acted = false;
        }

        static void Check(bool pass, string label)
        {
            if (pass)
                Note("PASS " + label);
            else
                Fail(label);
        }

        static void Note(string message)
        {
            log.AppendLine(message);
            Debug.Log("[Office] " + message);
        }

        static void Fail(string message)
        {
            failures++;
            log.AppendLine("FAIL " + message);
            Debug.LogWarning("[Office] FAIL " + message);
        }

        static void Finish()
        {
            Time.timeScale = 1f;
            if (blocker != null)
                Object.Destroy(blocker);
            StealthSignals.PlayerHit -= OnHit;
            StealthSignals.NoiseEmitted -= OnNoise;
            string text = (failures == 0 ? "RESULT PASS" : "RESULT FAIL " + failures) + "\n" + log;
            SessionState.SetString(KeyResult, text);
            SessionState.SetBool(KeyRun, false);
            started = false;
            string path = System.IO.Path.Combine(DirectoryParent(), "office-check-result.txt");
            System.IO.File.WriteAllText(path, text);
            Debug.Log("[Office] " + (failures == 0 ? "Play 验收通过" : "Play 验收未全部通过"));
            EditorApplication.isPlaying = false;
            if (Application.isBatchMode)
                EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static string DirectoryParent()
        {
            return System.IO.Directory.GetParent(Application.dataPath).FullName;
        }
    }
}
