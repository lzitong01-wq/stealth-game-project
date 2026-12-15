using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace StealthPrototype
{
    public enum EnemyBehaviorState
    {
        Patrol,
        Alert,
        Search,
        Chase,
        Attack,
        Stunned,
        Dead
    }

    public enum ClueSource
    {
        None,
        PlayerSound,
        ThrowLanding,
        Vision,
        Intel
    }

    public enum AttackPhase
    {
        None,
        Windup,
        Recovery
    }

    /// <summary>
    /// 新版敌人。类型 1 只听声，类型 2 使用原来的视锥和遮挡。
    /// 巡逻、寻路和近战遮挡沿用同一套规则，每只敌人单独记血量、计时和线索。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    [AddComponentMenu("Stealth/Enemy Agent")]
    public class EnemyAgent : MonoBehaviour
    {
        public static EnemyAgent LastConfirmed { get; private set; }

        public EnemyProfile profile;
        public string instanceId = "enemy";
        public MonoBehaviour targetComponent;
        public PatrolWaypoint[] waypoints;
        public Transform eyePoint;
        public Renderer bodyRenderer;
        public LayerMask occlusionMask;
        public bool debugDraw = true;

        [Header("视野显示")]
        [Tooltip("视野扇形填充色（含 Alpha 透明度）。感官范围不再画描线边框。")]
        public Color visionAreaColor = new Color(1f, 0.82f, 0.15f, 0.42f);

        public UnityEvent onConfirmed;

        public EnemyBehaviorState State { get; private set; }
        public ClueSource LastClueSource { get; private set; }
        public Vector3 LastCluePosition { get; private set; }
        public bool HasClue { get; private set; }
        public float VisibleTimer { get; private set; }
        public float LostTimer { get; private set; }
        public float Health { get; private set; }
        public bool IsDead => State == EnemyBehaviorState.Dead;
        public bool IsEngaged { get; private set; }
        public bool AlertBroadcasted { get; private set; }
        public bool IsReady { get; private set; }
        public bool IsStunned => State == EnemyBehaviorState.Stunned;
        public VisionResult LastVision { get; private set; }
        public AttackPhase Phase => attackPhase;
        public bool IsAttackWindup => attackPhase == AttackPhase.Windup;
        public float AttackWindup01 => attackPhase == AttackPhase.Windup
            ? Mathf.Clamp01(attackTimer / Mathf.Max(0.05f, profile != null ? profile.attackWindup : 0.6f))
            : 0f;
        public int TypeId => profile != null ? profile.typeId : 0;
        public int IntelPointCount => intelPoints.Count;
        public int IntelPointIndex => intelIndex;
        public bool IntelHolding => intelHolding;

        public Vector3 IntelPointAt(int index)
        {
            if (index < 0 || index >= intelPoints.Count)
                return LastCluePosition;
            return intelPoints[index];
        }

        public string StateLabel
        {
            get
            {
                switch (State)
                {
                    case EnemyBehaviorState.Patrol: return "巡逻";
                    case EnemyBehaviorState.Alert: return "警觉";
                    case EnemyBehaviorState.Search:
                        return LastClueSource == ClueSource.Intel ? "警觉" : "搜索";
                    case EnemyBehaviorState.Chase: return "追击";
                    case EnemyBehaviorState.Attack:
                        return attackPhase == AttackPhase.Windup ? "攻击前摇" : "攻击后摇";
                    case EnemyBehaviorState.Stunned: return "失能";
                    case EnemyBehaviorState.Dead: return "死亡";
                    default: return State.ToString();
                }
            }
        }

        public string ClueLabel
        {
            get
            {
                switch (LastClueSource)
                {
                    case ClueSource.PlayerSound: return "玩家动作声";
                    case ClueSource.ThrowLanding: return "投掷落点";
                    case ClueSource.Vision: return "视觉";
                    case ClueSource.Intel: return "共享情报";
                    default: return "无";
                }
            }
        }

        NavMeshAgent agent;
        IStealthTarget target;
        MaterialPropertyBlock propertyBlock;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        int waypointIndex;
        float holdTimer;
        bool holding;
        bool spawnSaved;
        readonly List<Vector3> intelPoints = new List<Vector3>(5);
        int intelIndex;
        bool intelHolding;
        float intelHoldTimer;
        bool joinedAttack;
        NavMeshPath intelPath;
        AttackPhase attackPhase;
        float attackTimer;
        float stunTimer;
        LineRenderer senseLine;
        LineRenderer clueLine;
        GameObject senseFill;
        Mesh senseMesh;
        float drawnRadius = -1f;
        float drawnAngle = -1f;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            propertyBlock = new MaterialPropertyBlock();
            if (occlusionMask.value == 0)
                occlusionMask = LayerMask.GetMask(StealthLayers.Obstacle);
            if (profile != null)
                Health = profile.maxHealth;
        }

        void OnEnable()
        {
            EnemyRegistry.Register(this);
            StealthSignals.NoiseEmitted += OnNoise;
        }

        void OnDisable()
        {
            StealthSignals.NoiseEmitted -= OnNoise;
            EnemyRegistry.Unregister(this);
        }

        void Start()
        {
            CaptureSpawn();
            if (profile != null)
                Health = profile.maxHealth;
            ConfigureAgent();

            NavMeshDataHolder holder = FindObjectOfType<NavMeshDataHolder>();
            if (holder != null)
                holder.EnsureLoaded();

            ResolveTarget();
            agent.enabled = true;
            if (!agent.Warp(spawnPosition))
                Debug.LogWarning("敌人出生点不在导航网格上：" + instanceId + " " + spawnPosition, this);

            EnterPatrol();
            IsReady = true;
            HideEnemyNameplate();
            EnsureBodyVisible();
            EnsureDebugLines();
        }

        void Update()
        {
            if (!IsReady || IsDead)
            {
                StopAgent();
                if (senseFill != null)
                    senseFill.SetActive(false);
                return;
            }

            if (State == EnemyBehaviorState.Stunned)
            {
                UpdateStunned();
                Tint();
                UpdateDebugLines();
                return;
            }

            if (profile != null && profile.sense == EnemySenseKind.Vision)
                SampleVision();

            switch (State)
            {
                case EnemyBehaviorState.Patrol: UpdatePatrol(); break;
                case EnemyBehaviorState.Alert: UpdateAlert(); break;
                case EnemyBehaviorState.Search: UpdateSearch(); break;
                case EnemyBehaviorState.Chase: UpdateChase(); break;
                case EnemyBehaviorState.Attack: UpdateAttack(); break;
            }

            Tint();
            UpdateDebugLines();
        }

        public void ConfigureAgent()
        {
            agent.radius = 0.35f;
            agent.height = 2f;
            agent.baseOffset = 0f;
            agent.acceleration = 28f;
            agent.angularSpeed = 720f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.stoppingDistance = 0.2f;
        }

        void ResolveTarget()
        {
            if (targetComponent is IStealthTarget assigned)
            {
                target = assigned;
                return;
            }

            target = StealthTargetRegistry.Current;
        }

        void OnNoise(StealthNoiseInfo info)
        {
            if (!IsReady || IsDead || profile == null)
                return;
            if (State == EnemyBehaviorState.Stunned)
                return;

            bool landing = info.kind == StealthNoiseKind.ThrowLanding || !info.tracksPlayer;
            float distance = Flat(transform.position, info.position);

            if (profile.sense == EnemySenseKind.Hearing)
            {
                if (distance > profile.hearRadius)
                    return;

                if (landing)
                {
                    SetClue(info.position, ClueSource.ThrowLanding, false);
                    LostTimer = 0f;
                    EnterSearch();
                    return;
                }

                SetClue(info.position, ClueSource.PlayerSound, true);
                LostTimer = 0f;
                if (!IsEngaged)
                    ConfirmDiscovery();
                if (Type1IgnoresLiveTarget())
                {
                    EnterSearch();
                    return;
                }

                if (MayStrike())
                    EnterAttack();
                else
                    EnterChase();
                return;
            }

            if (landing && profile.investigateBait && distance <= profile.baitNoticeRadius)
            {
                SetClue(info.position, ClueSource.ThrowLanding, false);
                LostTimer = 0f;
                EnterSearch();
            }
        }

        void UpdatePatrol()
        {
            TickPatrol();
            if (profile == null || profile.sense != EnemySenseKind.Vision || !IsVisible())
                return;

            LostTimer = 0f;
            RememberVision();
            EnterAlert();
        }

        void UpdateAlert()
        {
            FaceTarget();
            StopAgent();
            if (profile != null && profile.sense == EnemySenseKind.Vision && IsVisible())
            {
                LostTimer = 0f;
                RememberVision();
                VisibleTimer += Time.deltaTime;
                if (VisibleTimer >= profile.confirmDelay)
                    BeginConfirm();
            }
            else
            {
                VisibleTimer = 0f;
                LostTimer += Time.deltaTime;
                if (profile != null && LostTimer >= profile.loseClueDuration)
                    EnterPatrol();
            }
        }

        void UpdateSearch()
        {
            if (profile != null && profile.sense == EnemySenseKind.Vision && IsVisible())
            {
                LostTimer = 0f;
                RememberVision();
                if (!IsEngaged)
                {
                    EnterAlert();
                    return;
                }

                if (MayStrike())
                    EnterAttack();
                else
                    EnterChase();
                return;
            }

            LostTimer += Time.deltaTime;
            if (profile != null && LostTimer >= profile.loseClueDuration)
            {
                EnterPatrol();
                return;
            }

            if (!HasClue)
            {
                StopAgent();
                return;
            }

            if (LastClueSource == ClueSource.Intel && intelPoints.Count > 0)
            {
                TickIntelSearch();
                return;
            }

            MoveTo(LastCluePosition, profile != null ? profile.chaseSpeed : 3.5f, 0.4f);
            if (HasArrived())
                TurnSearch();
        }

        void UpdateChase()
        {
            if (profile != null && profile.sense == EnemySenseKind.Vision)
            {
                if (IsVisible())
                {
                    LostTimer = 0f;
                    RememberVision();
                    if (MayStrike())
                    {
                        EnterAttack();
                        return;
                    }
                }
                else if (KeepJoinedAttack())
                {
                    LostTimer += Time.deltaTime;
                    LastCluePosition = target.WorldPosition;
                    if (LostTimer >= profile.loseClueDuration)
                    {
                        EnterPatrol();
                        return;
                    }

                    if (MayStrike())
                    {
                        EnterAttack();
                        return;
                    }
                }
                else
                {
                    LostTimer += Time.deltaTime;
                    if (LostTimer >= profile.loseClueDuration)
                    {
                        EnterPatrol();
                        return;
                    }

                    if (LostTimer >= profile.lostToSearch)
                    {
                        EnterSearch();
                        return;
                    }
                }
            }
            else
            {
                LostTimer += Time.deltaTime;
                if (profile != null && LostTimer >= profile.loseClueDuration)
                {
                    EnterPatrol();
                    return;
                }

                if (Type1IgnoresLiveTarget())
                {
                    EnterSearch();
                    return;
                }

                if (MayStrike())
                {
                    EnterAttack();
                    return;
                }
            }

            if (!HasClue)
            {
                StopAgent();
                return;
            }

            MoveTo(LastCluePosition, profile != null ? profile.chaseSpeed : 3.5f, 0.45f);
            if (profile != null && profile.sense == EnemySenseKind.Hearing && HasArrived())
                EnterSearch();
        }

        void UpdateAttack()
        {
            FaceTarget();
            StopAgent();

            if (profile != null && profile.sense == EnemySenseKind.Vision)
            {
                if (IsVisible())
                {
                    LostTimer = 0f;
                    RememberVision();
                }
                else if (KeepJoinedAttack())
                {
                    LostTimer += Time.deltaTime;
                    LastCluePosition = target.WorldPosition;
                    if (LostTimer >= profile.loseClueDuration)
                    {
                        attackPhase = AttackPhase.None;
                        EnterPatrol();
                        return;
                    }
                }
                else
                {
                    LostTimer += Time.deltaTime;
                    if (LostTimer >= profile.loseClueDuration)
                    {
                        attackPhase = AttackPhase.None;
                        EnterPatrol();
                        return;
                    }

                    if (LostTimer >= profile.lostToSearch)
                    {
                        attackPhase = AttackPhase.None;
                        EnterSearch();
                        return;
                    }
                }
            }
            else
            {
                LostTimer += Time.deltaTime;
                if (profile != null && LostTimer >= profile.loseClueDuration)
                {
                    attackPhase = AttackPhase.None;
                    EnterPatrol();
                    return;
                }

                if (Type1IgnoresLiveTarget())
                {
                    EnterSearch();
                    return;
                }
            }

            if (attackPhase == AttackPhase.Windup)
            {
                attackTimer += Time.deltaTime;
                if (attackTimer < (profile != null ? profile.attackWindup : 0.6f))
                    return;

                bool canHit = MayStrike();
                attackPhase = AttackPhase.Recovery;
                attackTimer = profile != null ? profile.attackRecovery : 1.25f;
                if (canHit)
                    LandHit();
                return;
            }

            attackTimer -= Time.deltaTime;
            if (attackTimer > 0f)
                return;

            if (MayStrike() && !Type1IgnoresLiveTarget() && (profile == null || profile.sense == EnemySenseKind.Hearing || IsVisible()))
                EnterAttack();
            else if (profile != null && profile.sense == EnemySenseKind.Vision && LostTimer >= profile.lostToSearch)
                EnterSearch();
            else
                EnterChase();
        }

        void UpdateStunned()
        {
            StopAgent();
            stunTimer -= Time.deltaTime;
            if (stunTimer > 0f)
                return;
            Reevaluate();
        }

        void BeginConfirm()
        {
            if (!IsEngaged)
                ConfirmDiscovery();
            if (MayStrike())
                EnterAttack();
            else
                EnterChase();
        }

        void ConfirmDiscovery()
        {
            IsEngaged = true;
            LastConfirmed = this;
            if (target != null && HasClue == false)
                RememberVision();

            var info = new StealthConfirmInfo
            {
                source = this,
                target = target,
                enemyPosition = transform.position,
                targetPosition = target != null ? target.WorldPosition : LastCluePosition,
                time = Time.time
            };
            onConfirmed?.Invoke();
            StealthSignals.RaisePlayerConfirmed(info);
            BroadcastIntel();
        }

        void BroadcastIntel()
        {
            if (profile == null || !profile.canSendIntel || AlertBroadcasted || IsDead)
                return;

            AlertBroadcasted = true;
            Vector3 clue = target != null ? target.WorldPosition : LastCluePosition;
            var snapshot = EnemyRegistry.Copy();
            for (int i = 0; i < snapshot.Count; i++)
            {
                EnemyAgent other = snapshot[i];
                if (other == null || other == this || other.IsDead || other.profile == null)
                    continue;
                if (!other.profile.canReceiveIntel)
                    continue;
                if (Flat(transform.position, other.transform.position) > profile.intelRadius)
                    continue;
                other.ReceiveIntel(clue, this);
            }

            StealthSignals.RaiseIntel(new StealthIntelInfo
            {
                sender = this,
                cluePosition = clue,
                time = Time.time
            });
        }

        public void ReceiveIntel(Vector3 cluePosition, EnemyAgent sender)
        {
            if (profile == null || !profile.canReceiveIntel || IsDead || sender == this)
                return;

            SetClue(cluePosition, ClueSource.Intel, false);
            LostTimer = 0f;
            if (Flat(transform.position, cluePosition) <= profile.joinChaseDistance)
            {
                ClearIntelRoute();
                joinedAttack = true;
                IsEngaged = true;
                if (target != null)
                    LastCluePosition = target.WorldPosition;
                if (MayStrike())
                    EnterAttack();
                else
                    EnterChase();
                return;
            }

            joinedAttack = false;
            EnterSearch();
            BuildIntelSearchPoints(cluePosition);
        }

        public void NotifyTargetLost()
        {
            if (IsDead)
                return;
            if (State != EnemyBehaviorState.Chase && State != EnemyBehaviorState.Attack && State != EnemyBehaviorState.Alert)
                return;
            attackPhase = AttackPhase.None;
            EnterPatrol();
        }

        public void ResolveQte(bool success)
        {
            if (IsDead || profile == null)
                return;

            if (success)
            {
                ApplyDisable(profile.qteDebuffDuration, false);
                return;
            }

            if (State == EnemyBehaviorState.Stunned)
                return;
            if (MayStrike())
                EnterAttack();
            else if (HasClue)
                EnterChase();
        }

        public void ApplyDisable(float duration, bool fromFlash)
        {
            if (IsDead || profile == null || duration <= 0f)
                return;
            if (fromFlash && profile.immuneToFlash)
                return;

            attackPhase = AttackPhase.None;
            stunTimer = duration;
            State = EnemyBehaviorState.Stunned;
            StopAgent();
        }

        public void TakeDamage(float amount, Object source)
        {
            if (IsDead || amount <= 0f)
                return;

            Health -= amount;
            var info = new EnemyHealthInfo
            {
                enemy = this,
                instanceId = instanceId,
                amount = amount,
                remaining = Mathf.Max(0f, Health),
                source = source,
                time = Time.time
            };
            StealthSignals.RaiseEnemyDamaged(info);
            if (Health <= 0f)
                Die(info);
        }

        public bool TryBackstab(Object source, bool eligible, out string reason)
        {
            reason = "可以暗杀";
            if (!eligible)
            {
                reason = "没有符咒或 U 盘";
                return false;
            }

            if (IsDead)
            {
                reason = "目标已死亡";
                return false;
            }

            if (profile != null && !profile.canBeAssassinated)
            {
                reason = "这个敌人不能暗杀";
                return false;
            }

            if (target == null)
                ResolveTarget();
            Vector3 from = target != null ? target.WorldPosition : transform.position;
            Vector3 toEnemy = transform.position - from;
            toEnemy.y = 0f;
            float distance = toEnemy.magnitude;
            float range = profile != null ? profile.backstabRange : 1.55f;
            if (distance > range)
            {
                reason = "距离不够";
                return false;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            float angle = Vector3.Angle(forward, -toEnemy.normalized);
            float rear = profile != null ? profile.backstabRearAngle : 120f;
            if (angle < rear)
            {
                reason = "不在背后";
                return false;
            }

            Vector3 origin = from + Vector3.up * 1f;
            Vector3 chest = transform.position + Vector3.up * 1f;
            if (SegmentBlocked(origin, chest))
            {
                reason = "被挡住";
                return false;
            }

            TakeDamage(profile != null ? profile.backstabDamage : 100f, source);
            reason = "暗杀成功";
            return true;
        }

        void Die(EnemyHealthInfo info)
        {
            Health = 0f;
            State = EnemyBehaviorState.Dead;
            attackPhase = AttackPhase.None;
            IsEngaged = false;
            StopAgent();
            if (agent != null)
                agent.enabled = false;
            Tint();
            StealthSignals.RaiseEnemyDied(info);
        }

        void Reevaluate()
        {
            if (IsDead)
                return;
            if (profile != null && profile.sense == EnemySenseKind.Vision)
                SampleVision();

            if (profile != null && profile.sense == EnemySenseKind.Vision && IsVisible())
            {
                LostTimer = 0f;
                RememberVision();
                if (!IsEngaged)
                {
                    EnterAlert();
                    return;
                }

                if (MayStrike())
                    EnterAttack();
                else
                    EnterChase();
                return;
            }

            if (HasClue && (profile == null || LostTimer < profile.loseClueDuration))
                EnterSearch();
            else
                EnterPatrol();
        }

        void LandHit()
        {
            if (target == null || !target.IsTargetable)
                return;

            target.ReceiveHit(new StealthHitInfo
            {
                source = this,
                sourcePosition = EyePosition,
                time = Time.time,
                amount = profile != null ? profile.attackDamage : 1f,
                instanceId = instanceId
            });
        }

        bool Type1IgnoresLiveTarget()
        {
            if (profile == null || profile.typeId != 1)
                return false;

            PrototypePlayerController player = target as PrototypePlayerController;
            if (player == null)
                player = targetComponent as PrototypePlayerController;
            return player != null && player.IsCrouching && !player.IsVaulting && player.IsTargetable;
        }

        bool MayStrike()
        {
            if (target == null || !target.IsTargetable || profile == null)
                return false;
            if (Type1IgnoresLiveTarget())
                return false;
            if (!IsEngaged)
                return false;
            if (LastClueSource == ClueSource.ThrowLanding)
                return false;
            if (Flat(transform.position, target.WorldPosition) > profile.attackRange)
                return false;
            return !MeleeBlocked();
        }

        bool MeleeBlocked()
        {
            if (target == null)
                return true;
            return SegmentBlocked(EyePosition, target.VisionPoint);
        }

        bool SegmentBlocked(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance <= 0.05f || occlusionMask.value == 0)
                return false;
            return Physics.Raycast(from, delta / distance, distance, occlusionMask, QueryTriggerInteraction.Ignore);
        }

        bool IsVisible()
        {
            return target != null && target.IsTargetable && LastVision.reason == VisionBlockReason.Visible;
        }

        bool SenseVisible()
        {
            if (profile == null || profile.sense != EnemySenseKind.Vision)
                return false;
            SampleVision();
            return IsVisible();
        }

        void SampleVision()
        {
            if (target == null)
                ResolveTarget();
            if (profile == null || target == null)
            {
                LastVision = VisionResult.None(VisionBlockReason.NoTarget);
                return;
            }

            if (!target.IsTargetable)
            {
                LastVision = VisionResult.None(VisionBlockReason.NotTargetable);
                return;
            }

            LastVision = StealthVision.Evaluate(new VisionQuery
            {
                eyePosition = EyePosition,
                forward = transform.forward,
                selfFlatPosition = transform.position,
                targetFlatPosition = target.WorldPosition,
                targetPoint = target.VisionPoint,
                maxDistance = profile.viewDistance,
                fullViewAngle = profile.viewAngle,
                occlusionMask = occlusionMask
            });
        }

        void RememberVision()
        {
            if (target == null)
                return;
            SetClue(target.WorldPosition, ClueSource.Vision, true);
        }

        void SetClue(Vector3 position, ClueSource source, bool tracksPlayer)
        {
            LastCluePosition = position;
            LastClueSource = source;
            HasClue = true;
            if (!tracksPlayer && source == ClueSource.ThrowLanding)
                return;
        }

        public Vector3 EyePosition
        {
            get
            {
                if (eyePoint != null)
                    return eyePoint.position;
                return transform.position + Vector3.up * 1.32f + transform.forward * 0.15f;
            }
        }

        void EnterAlert()
        {
            State = EnemyBehaviorState.Alert;
            VisibleTimer = 0f;
            attackPhase = AttackPhase.None;
            StopAgent();
        }

        void EnterSearch()
        {
            State = EnemyBehaviorState.Search;
            attackPhase = AttackPhase.None;
            if (LastClueSource != ClueSource.Intel)
            {
                ClearIntelRoute();
                joinedAttack = false;
            }
        }

        bool KeepJoinedAttack()
        {
            return joinedAttack && target != null && target.IsTargetable;
        }

        void BuildIntelSearchPoints(Vector3 clue)
        {
            ClearIntelRoute();
            if (intelPath == null)
                intelPath = new NavMeshPath();

            Vector3 from = OnMesh() ? transform.position : clue;
            TryAddIntelPoint(clue, from, 2.5f);
            const float radius = 2.4f;
            TryAddIntelPoint(clue + new Vector3(radius, 0f, 0f), from, 1.35f);
            TryAddIntelPoint(clue + new Vector3(-radius, 0f, 0f), from, 1.35f);
            TryAddIntelPoint(clue + new Vector3(0f, 0f, radius), from, 1.35f);
            TryAddIntelPoint(clue + new Vector3(0f, 0f, -radius), from, 1.35f);
        }

        void TryAddIntelPoint(Vector3 world, Vector3 from, float sampleRadius)
        {
            if (intelPoints.Count >= 4)
                return;
            if (!NavMesh.SamplePosition(world, out NavMeshHit hit, sampleRadius, NavMesh.AllAreas))
                return;

            Vector3 point = hit.position;
            for (int i = 0; i < intelPoints.Count; i++)
            {
                if (Flat(intelPoints[i], point) < 1.05f)
                    return;
            }

            if (OnMesh())
            {
                if (!NavMesh.CalculatePath(from, point, NavMesh.AllAreas, intelPath))
                    return;
                if (intelPath.status != NavMeshPathStatus.PathComplete)
                    return;
            }

            intelPoints.Add(point);
        }

        void TickIntelSearch()
        {
            if (intelPoints.Count == 0)
                return;
            if (intelIndex < 0 || intelIndex >= intelPoints.Count)
                intelIndex = 0;

            if (intelHolding)
            {
                intelHoldTimer += Time.deltaTime;
                TurnSearch();
                float hold = profile != null ? Mathf.Max(0f, profile.searchHold) : 2f;
                if (intelHoldTimer >= hold)
                {
                    intelHolding = false;
                    intelHoldTimer = 0f;
                    intelIndex = (intelIndex + 1) % intelPoints.Count;
                }

                return;
            }

            Vector3 point = intelPoints[intelIndex];
            MoveTo(point, profile != null ? profile.chaseSpeed : 3.5f, 0.4f);
            if (!HasArrived())
                return;

            intelHolding = true;
            intelHoldTimer = 0f;
            StopAgent();
        }

        void ClearIntelRoute()
        {
            intelPoints.Clear();
            intelIndex = 0;
            intelHolding = false;
            intelHoldTimer = 0f;
        }

        void EnterChase()
        {
            State = EnemyBehaviorState.Chase;
            attackPhase = AttackPhase.None;
        }

        void EnterAttack()
        {
            State = EnemyBehaviorState.Attack;
            attackPhase = AttackPhase.Windup;
            attackTimer = 0f;
            StopAgent();
        }

        void EnterPatrol()
        {
            State = EnemyBehaviorState.Patrol;
            VisibleTimer = 0f;
            LostTimer = 0f;
            IsEngaged = false;
            AlertBroadcasted = false;
            HasClue = false;
            LastClueSource = ClueSource.None;
            joinedAttack = false;
            ClearIntelRoute();
            holding = false;
            holdTimer = 0f;
            attackPhase = AttackPhase.None;
            if (!OnMesh())
                return;
            agent.ResetPath();
            agent.speed = profile != null ? profile.patrolSpeed : 2.1f;
            GoToCurrent();
        }

        void TickPatrol()
        {
            if (waypoints == null || waypoints.Length == 0 || !OnMesh())
            {
                StopAgent();
                return;
            }

            agent.updateRotation = true;
            agent.speed = profile != null ? profile.patrolSpeed : 2.1f;
            agent.stoppingDistance = 0.15f;
            if (holding)
            {
                holdTimer += Time.deltaTime;
                agent.isStopped = true;
                if (holdTimer >= CurrentPause())
                {
                    holding = false;
                    waypointIndex = (waypointIndex + 1) % waypoints.Length;
                    GoToCurrent();
                }

                return;
            }

            if (HasArrived())
            {
                holding = true;
                holdTimer = 0f;
                agent.isStopped = true;
                return;
            }

            agent.isStopped = false;
        }

        void GoToCurrent()
        {
            if (waypoints == null || waypoints.Length == 0 || !OnMesh())
                return;
            agent.isStopped = false;
            agent.SetDestination(Snap(waypoints[waypointIndex].transform.position));
        }

        void MoveTo(Vector3 world, float speed, float stop)
        {
            if (!OnMesh())
                return;
            agent.updateRotation = true;
            agent.speed = speed;
            agent.stoppingDistance = stop;
            agent.isStopped = false;
            agent.SetDestination(Snap(world));
        }

        void TurnSearch()
        {
            StopAgent();
            transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        }

        float CurrentPause()
        {
            if (waypoints == null || waypointIndex < 0 || waypointIndex >= waypoints.Length || waypoints[waypointIndex] == null)
                return 1.1f;
            return Mathf.Max(0f, waypoints[waypointIndex].pauseSeconds);
        }

        bool HasArrived()
        {
            if (agent == null || !agent.enabled || agent.pathPending)
                return false;
            if (agent.pathStatus == NavMeshPathStatus.PathInvalid)
                return false;
            if (float.IsInfinity(agent.remainingDistance))
                return false;
            return agent.remainingDistance <= Mathf.Max(0.45f, agent.stoppingDistance + 0.05f);
        }

        void FaceTarget()
        {
            Vector3 lookPoint = target != null && target.IsTargetable && LastClueSource != ClueSource.ThrowLanding
                ? target.WorldPosition
                : (HasClue ? LastCluePosition : transform.position + transform.forward);
            Vector3 look = lookPoint - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f)
                return;
            Quaternion desired = Quaternion.LookRotation(look.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, 720f * Time.deltaTime);
            if (agent != null && agent.enabled)
                agent.updateRotation = false;
        }

        bool OnMesh()
        {
            return agent != null && agent.enabled && agent.isOnNavMesh;
        }

        void StopAgent()
        {
            if (!OnMesh())
                return;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.ResetPath();
        }

        Vector3 Snap(Vector3 world)
        {
            if (NavMesh.SamplePosition(world, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                return hit.position;
            return world;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        void Tint()
        {
            if (bodyRenderer == null)
                return;
            if (propertyBlock == null)
                propertyBlock = new MaterialPropertyBlock();

            Color color = profile != null ? profile.bodyColor : Color.red;
            if (State == EnemyBehaviorState.Alert || State == EnemyBehaviorState.Search)
                color = Color.Lerp(color, new Color(0.95f, 0.82f, 0.2f), 0.65f);
            else if (State == EnemyBehaviorState.Chase)
                color = Color.Lerp(color, new Color(1f, 0.45f, 0.12f), 0.55f);
            else if (State == EnemyBehaviorState.Attack)
                color = Color.Lerp(color, Color.white, 0.45f);
            else if (State == EnemyBehaviorState.Stunned)
                color = new Color(0.75f, 0.9f, 1f);
            else if (IsDead)
                color = new Color(0.25f, 0.25f, 0.25f);

            propertyBlock.SetColor("_Color", color);
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }

        public void CaptureSpawn()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            spawnSaved = true;
        }

        public void ResetState()
        {
            if (!spawnSaved)
                CaptureSpawn();

            if (agent != null && !agent.enabled)
                agent.enabled = true;
            Health = profile != null ? profile.maxHealth : 3f;
            VisibleTimer = 0f;
            LostTimer = 0f;
            stunTimer = 0f;
            attackPhase = AttackPhase.None;
            WarpTo(spawnPosition, spawnRotation * Vector3.forward);
            EnterPatrol();
            IsReady = true;
        }

        public void WarpTo(Vector3 feetPosition, Vector3 forward)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            if (agent != null && !agent.enabled)
                agent.enabled = true;

            Vector3 snapped = Snap(feetPosition);
            if (agent != null && !agent.Warp(snapped))
            {
                agent.enabled = false;
                transform.position = snapped;
                agent.enabled = true;
                agent.Warp(snapped);
            }

            transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            if (agent != null)
                agent.ResetPath();
        }

        void HideEnemyNameplate()
        {
            Transform existing = transform.Find("Nameplate");
            if (existing != null)
                existing.gameObject.SetActive(false);
        }

        /// <summary>
        /// 预制体挂了 Visual 后会关掉 Capsule Body，只留 Nose 占位。
        /// 若 Visual 未正常显示，只剩小方块，看起来像「没有身体」。
        /// </summary>
        void EnsureBodyVisible()
        {
            Transform visual = transform.Find("Visual");
            Transform nose = transform.Find("Nose");
            bool visualOk = false;
            if (visual != null)
            {
                visual.gameObject.SetActive(true);
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null)
                        continue;
                    renderers[i].enabled = true;
                    visualOk = true;
                }
            }

            if (visualOk)
            {
                if (nose != null)
                    nose.gameObject.SetActive(false);
                if (bodyRenderer != null)
                    bodyRenderer.enabled = false;
                return;
            }

            if (nose != null)
                nose.gameObject.SetActive(true);
            if (bodyRenderer != null)
                bodyRenderer.enabled = true;
        }

        void EnsureDebugLines()
        {
            bool hearing = profile != null && profile.sense == EnemySenseKind.Hearing;
            Color area = hearing
                ? new Color(0.4f, 0.85f, 1f, 0.38f)
                : visionAreaColor;
            // 不再创建 SenseLine：以前听觉范围的青色描边就是「蓝圈里的蓝线」。
            senseLine = null;
            clueLine = CreateLine("ClueLine", new Color(1f, 0.35f, 0.25f, 0.95f));
            senseFill = new GameObject("SenseFill");
            senseFill.layer = 2;
            senseFill.transform.SetParent(transform, false);
            senseFill.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            senseMesh = new Mesh { name = "SenseFill" };
            MeshFilter filter = senseFill.AddComponent<MeshFilter>();
            filter.sharedMesh = senseMesh;
            MeshRenderer renderer = senseFill.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            Material mat = new Material(shader) { color = area };
            // 单面网格 + 关闭剔除，避免双面共面三角 z-fighting 在填充里显出线。
            if (mat.HasProperty("_Cull"))
                mat.SetInt("_Cull", 0);
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void ApplySenseFillColor()
        {
            if (senseFill == null || profile == null)
                return;
            MeshRenderer renderer = senseFill.GetComponent<MeshRenderer>();
            if (renderer == null || renderer.sharedMaterial == null)
                return;
            if (profile.sense == EnemySenseKind.Vision)
                renderer.sharedMaterial.color = visionAreaColor;
        }

        LineRenderer CreateLine(string lineName, Color color)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = lineName == "SenseLine";
            line.widthMultiplier = 0.035f;
            line.positionCount = 0;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void UpdateDebugLines()
        {
            if (senseFill == null && clueLine == null)
                return;
            bool show = debugDraw && !IsDead && profile != null;
            if (senseFill != null)
                senseFill.SetActive(show);
            if (clueLine != null)
                clueLine.enabled = debugDraw && HasClue && !IsDead;
            if (!show)
                return;

            if (profile.sense == EnemySenseKind.Hearing)
            {
                FillDisc(profile.hearRadius);
            }
            else
            {
                ApplySenseFillColor();
                FillSector(profile.viewDistance, profile.viewAngle);
            }

            if (HasClue && clueLine != null)
            {
                clueLine.loop = false;
                clueLine.positionCount = 2;
                clueLine.SetPosition(0, transform.position + Vector3.up * 0.15f);
                clueLine.SetPosition(1, LastCluePosition + Vector3.up * 0.15f);
            }
        }

        void FillDisc(float radius)
        {
            if (senseMesh == null || Mathf.Approximately(drawnRadius, radius) && drawnAngle < 0f)
                return;
            drawnRadius = radius;
            drawnAngle = -1f;
            const int steps = 40;
            var vertices = new Vector3[steps + 1];
            var triangles = new int[steps * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps * Mathf.PI * 2f;
                vertices[i + 1] = new Vector3(Mathf.Cos(t) * radius, 0f, Mathf.Sin(t) * radius);
                int next = i + 1 == steps ? 1 : i + 2;
                int o = i * 3;
                triangles[o] = 0;
                triangles[o + 1] = i + 1;
                triangles[o + 2] = next;
            }

            senseMesh.Clear();
            senseMesh.vertices = vertices;
            senseMesh.triangles = triangles;
            senseMesh.RecalculateBounds();
        }

        void FillSector(float radius, float fullAngle)
        {
            if (senseMesh == null || Mathf.Approximately(drawnRadius, radius) && Mathf.Approximately(drawnAngle, fullAngle))
                return;
            drawnRadius = radius;
            drawnAngle = fullAngle;
            const int steps = 28;
            var vertices = new Vector3[steps + 2];
            var triangles = new int[steps * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i <= steps; i++)
            {
                float yaw = Mathf.Lerp(-fullAngle * 0.5f, fullAngle * 0.5f, i / (float)steps);
                vertices[i + 1] = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * radius;
            }

            for (int i = 0; i < steps; i++)
            {
                int o = i * 3;
                triangles[o] = 0;
                triangles[o + 1] = i + 1;
                triangles[o + 2] = i + 2;
            }

            senseMesh.Clear();
            senseMesh.vertices = vertices;
            senseMesh.triangles = triangles;
            senseMesh.RecalculateBounds();
        }

        void DrawCircle(LineRenderer line, Vector3 center, float radius, int segments)
        {
            line.loop = true;
            line.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)segments * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(t) * radius, 0.08f, Mathf.Sin(t) * radius));
            }
        }

        void DrawArc(LineRenderer line, float radius, float fullAngle, int segments)
        {
            line.loop = false;
            line.positionCount = segments + 2;
            line.SetPosition(0, transform.position + Vector3.up * 0.08f);
            float start = -fullAngle * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float yaw = start + fullAngle * (i / (float)segments);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * transform.forward;
                line.SetPosition(i + 1, transform.position + Vector3.up * 0.08f + dir.normalized * radius);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (profile == null)
                return;
            if (profile.sense == EnemySenseKind.Hearing)
            {
                Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
                Gizmos.DrawWireSphere(transform.position, profile.hearRadius);
            }

            if (HasClue)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, LastCluePosition);
                Gizmos.DrawSphere(LastCluePosition, 0.15f);
            }
        }
    }

    public static class EnemyRegistry
    {
        static readonly List<EnemyAgent> all = new List<EnemyAgent>();

        public static IReadOnlyList<EnemyAgent> All => all;

        public static void Register(EnemyAgent agent)
        {
            if (agent != null && !all.Contains(agent))
                all.Add(agent);
        }

        public static void Unregister(EnemyAgent agent)
        {
            all.Remove(agent);
        }

        public static List<EnemyAgent> Copy()
        {
            return new List<EnemyAgent>(all);
        }

        public static EnemyAgent Find(string instanceId)
        {
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].instanceId == instanceId)
                    return all[i];
            }

            return null;
        }

        public static bool Damage(string instanceId, float amount, Object source)
        {
            EnemyAgent agent = Find(instanceId);
            if (agent == null)
                return false;
            agent.TakeDamage(amount, source);
            return true;
        }
    }
}
