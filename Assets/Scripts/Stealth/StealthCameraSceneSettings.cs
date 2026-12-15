using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 挂在场景里（可挂空物体或 Main Camera）。进关时由 OfficeSession 套用到跟随相机。
    /// 优先用 profile；未指定则用下方本场景覆盖值。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Camera Scene Settings")]
    public class StealthCameraSceneSettings : MonoBehaviour
    {
        [Tooltip("可复用配置；为空则用下方字段")]
        public StealthCameraProfile profile;

        [Header("本场景覆盖（profile 为空时生效）")]
        public float distance = 8f;
        public float pitch = 35f;
        public float yaw = 45f;
        public float lookHeight = 1.05f;
        public float orthographicSize = 4.5f;
        public float followSharpness = 10f;
        public bool forceOrthographic = true;

        public static StealthCameraSceneSettings FindInScene()
        {
            return FindObjectOfType<StealthCameraSceneSettings>();
        }

        public void ApplyTo(StealthFollowCamera follow)
        {
            if (follow == null)
                return;

            if (profile != null)
            {
                follow.ApplyProfile(profile);
                return;
            }

            follow.ApplySettings(
                distance,
                pitch,
                yaw,
                lookHeight,
                orthographicSize,
                followSharpness,
                forceOrthographic);
        }

#if UNITY_EDITOR
        [ContextMenu("Apply To Main Camera Now")]
        void EditorApplyNow()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                Debug.LogWarning("[CameraSceneSettings] 找不到 Main Camera", this);
                return;
            }

            StealthFollowCamera follow = view.GetComponent<StealthFollowCamera>();
            if (follow == null)
                follow = view.gameObject.AddComponent<StealthFollowCamera>();
            ApplyTo(follow);
            follow.Snap();
            UnityEditor.EditorUtility.SetDirty(follow);
            Debug.Log("[CameraSceneSettings] 已套用到 Main Camera", this);
        }
#endif
    }
}
