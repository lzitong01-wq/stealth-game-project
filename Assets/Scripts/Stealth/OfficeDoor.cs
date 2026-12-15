using System.Collections;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 办公室门。Unlock / ResetDoor / IsLocked 保留给钥匙与登记点。
    /// <para>
    /// locked = 是否上锁（钥匙/门禁）；isOpen = 门扇是否已打开（旋转到位）。
    /// 交互 E 开门看 <see cref="IsOpen"/>：未打开即可开，不要求必须先上锁。
    /// 绑定：合页空物体 Hinge + 门扇子物体，拖到 hinge。
    /// DEVLOG 2026-12-09：旋转开门；未上锁但未打开时也可 E 开门。
    /// </para>
    /// </summary>
    public class OfficeDoor : MonoBehaviour
    {
        public bool locked = true;
        public Collider[] blockers;
        public Renderer[] visuals;

        [Header("旋转开门（推荐）")]
        [Tooltip("合页空物体。轴心须在门缝合页侧；开门绕世界 Y（竖直）轴转。")]
        public Transform hinge;
        [Tooltip("关闭时 hinge 本地欧拉角（度）。")]
        public Vector3 closedLocalEuler = Vector3.zero;
        [Tooltip("开门绕世界 Y 的角度（度）。左右开用 ±90。X/Z 忽略，只用 Y。")]
        public Vector3 openLocalEuler = new Vector3(0f, 90f, 0f);
        [Tooltip("开关门插值时间（秒）。")]
        public float swingDuration = 0.4f;
        [Tooltip("勾选后：旋转模式下仍用 blockers/visuals 显隐（一般保持关闭）。")]
        public bool useLegacyHideWhenSwinging;

        public enum DoorMotion
        {
            /// <summary>绕合页旋转（适用于正常门扇）。</summary>
            Swing = 0,
            /// <summary>沿 hinge 本地 X 侧滑（适用于整面墙板/卷帘式的宽门）。</summary>
            Slide = 1
        }

        [Header("侧滑开门（宽墙板用）")]
        [Tooltip("Swing=旋转；Slide=侧滑。宽墙板旋转会扫过房间，应选 Slide。")]
        public DoorMotion motion = DoorMotion.Swing;
        [Tooltip("侧滑位移（hinge 本地坐标，米）。默认沿 +X 滑出一扇门宽。")]
        public Vector3 slideLocalOffset = new Vector3(6.31f, 0f, 0f);

        bool isOpen;
        Vector3 closedLocalPos;
        bool hasClosedPos;

        public bool IsLocked => locked;
        public bool IsOpen => isOpen;

        Coroutine swingRoutine;

        void Awake()
        {
            EnsureHinge();
            EnsureDynamicSwingHierarchy();
            EnsureWhiteHighlight();
        }

        void OnEnable()
        {
            EnsureHinge();
            EnsureDynamicSwingHierarchy();
            // 初始：锁状态不决定角度；只有已打开才摆到开角
            ApplyOpenPose(isOpen, instant: true);
        }

        /// <summary>
        /// 门扇若勾了 Batching Static，合批后改 hinge 旋转不会更新画面（表现为“开了但不转”）。
        /// </summary>
        void EnsureDynamicSwingHierarchy()
        {
            if (hinge == null)
                return;

            Transform[] trs = hinge.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < trs.Length; i++)
            {
                if (trs[i] == null)
                    continue;
                GameObject go = trs[i].gameObject;
                if (!go.isStatic)
                    continue;
                go.isStatic = false;
#if UNITY_EDITOR
                UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, 0);
#endif
            }
        }

        void EnsureWhiteHighlight()
        {
            Items.PickupProximityHighlight highlight = GetComponent<Items.PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<Items.PickupProximityHighlight>();
            highlight.outlineColor = Color.white;
            highlight.outlineWidth = 0.025f;
        }

        void EnsureHinge()
        {
            if (hinge == null)
            {
                Transform found = transform.Find("hinge");
                if (found == null)
                    found = transform.Find("Hinge");
                if (found != null)
                    hinge = found;
                else if (motion == DoorMotion.Slide)
                    // 侧滑无合页时整扇门平移（GlassDoor 等根节点即门板）
                    hinge = transform;
            }

            // 侧滑需要关闭态的位置作为基准
            if (!hasClosedPos && hinge != null)
            {
                closedLocalPos = hinge.localPosition;
                hasClosedPos = true;
            }
        }

        /// <summary>钥匙 / 门禁：解锁并打开。</summary>
        public void Unlock()
        {
            locked = false;
            Open(instant: false);
            Debug.Log("[OfficeDoor] Unlock → 解锁并打开。", this);
        }

        /// <summary>交互 E：未打开即可开（不要求 locked）。</summary>
        public void Open(bool instant = false)
        {
            if (isOpen)
                return;
            isOpen = true;
            ApplyOpenPose(true, instant);
            Debug.Log("[OfficeDoor] Open → 门扇打开（可不先上锁）。", this);
        }

        public void ResetDoor()
        {
            locked = true;
            isOpen = false;
            ApplyOpenPose(false, instant: true);
        }

        void ApplyOpenPose(bool open, bool instant)
        {
            if (hinge != null && !useLegacyHideWhenSwinging && motion == DoorMotion.Slide)
            {
                // 侧滑：视觉跟着门板走；打开即关掉通道碰撞，避免偏移轴/距离不对仍挡住
                SetSlideCollidersEnabled(!open);
                EnsureVisualsOn();
                if (!hasClosedPos)
                {
                    closedLocalPos = hinge.localPosition;
                    hasClosedPos = true;
                }
                Vector3 targetPos = closedLocalPos + (open ? ResolveSlideParentDelta() : Vector3.zero);
                if (instant || !isActiveAndEnabled || swingDuration <= 0.0001f)
                {
                    StopSwing();
                    hinge.localPosition = targetPos;
                    return;
                }

                StopSwing();
                swingRoutine = StartCoroutine(SlideTo(targetPos));
                return;
            }

            if (hinge != null && !useLegacyHideWhenSwinging)
            {
                // 旋转模式下碰撞跟门扇走，保持启用
                SetBlockedLegacy(true);
                EnsureVisualsOn();
                Quaternion target = TargetLocalRotation(open);
                if (instant || !isActiveAndEnabled || swingDuration <= 0.0001f)
                {
                    StopSwing();
                    hinge.localRotation = target;
                    return;
                }

                StopSwing();
                swingRoutine = StartCoroutine(SwingTo(target));
                return;
            }

            // 无 hinge：旧逻辑用 blockers 表示“挡住/打开”
            // open=true → 不挡；open=false → 挡住
            SetBlockedLegacy(!open);
        }

        /// <summary>
        /// 绕世界 Y（竖直）开门。门根常有 FBX 的 270°X，合页本地 Y ≠ 世界竖直，
        /// 不能直接写 localEuler.Y，否则会往前后倒。
        /// </summary>
        Quaternion TargetLocalRotation(bool open)
        {
            Quaternion closed = Quaternion.Euler(closedLocalEuler);
            if (!open)
                return closed;

            float yaw = openLocalEuler.y;
            Transform space = hinge.parent != null ? hinge.parent : transform;
            Vector3 axisLocal = space.InverseTransformDirection(Vector3.up);
            if (axisLocal.sqrMagnitude < 1e-8f)
                axisLocal = Vector3.up;
            axisLocal.Normalize();
            return Quaternion.AngleAxis(yaw, axisLocal) * closed;
        }

        /// <summary>
        /// slideLocalOffset 是 hinge 本地位移；写入 localPosition 时要转到父级空间。
        /// </summary>
        Vector3 ResolveSlideParentDelta()
        {
            if (hinge == null)
                return slideLocalOffset;

            Vector3 worldDelta = hinge.TransformDirection(slideLocalOffset);
            if (hinge.parent == null)
                return worldDelta;
            return hinge.parent.InverseTransformDirection(worldDelta);
        }

        /// <summary>
        /// 侧滑门通道碰撞：打开关闭 blockers，并兜底处理门根上未登记的 Collider。
        /// </summary>
        void SetSlideCollidersEnabled(bool enabled)
        {
            if (blockers != null)
            {
                for (int i = 0; i < blockers.Length; i++)
                {
                    if (blockers[i] != null)
                        blockers[i].enabled = enabled;
                }
            }

            Collider[] all = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].isTrigger)
                    continue;
                all[i].enabled = enabled;
            }
        }

        IEnumerator SlideTo(Vector3 target)
        {
            Vector3 from = hinge.localPosition;
            float t = 0f;
            float dur = Mathf.Max(0.0001f, swingDuration);
            while (t < 1f)
            {
                t += Time.deltaTime / dur;
                hinge.localPosition = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            hinge.localPosition = target;
            swingRoutine = null;
        }

        IEnumerator SwingTo(Quaternion target)
        {
            Quaternion from = hinge.localRotation;
            float t = 0f;
            float dur = Mathf.Max(0.0001f, swingDuration);
            while (t < 1f)
            {
                t += Time.deltaTime / dur;
                hinge.localRotation = Quaternion.Slerp(from, target, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            hinge.localRotation = target;
            swingRoutine = null;
        }

        void StopSwing()
        {
            if (swingRoutine == null)
                return;
            StopCoroutine(swingRoutine);
            swingRoutine = null;
        }

        void EnsureVisualsOn()
        {
            if (visuals == null)
                return;
            for (int i = 0; i < visuals.Length; i++)
            {
                if (visuals[i] != null)
                    visuals[i].enabled = true;
            }
        }

        void SetBlockedLegacy(bool blocked)
        {
            if (blockers != null)
            {
                for (int i = 0; i < blockers.Length; i++)
                {
                    if (blockers[i] != null)
                        blockers[i].enabled = blocked;
                }
            }

            if (visuals != null)
            {
                for (int i = 0; i < visuals.Length; i++)
                {
                    if (visuals[i] != null)
                        visuals[i].enabled = blocked;
                }
            }
        }
    }
}
