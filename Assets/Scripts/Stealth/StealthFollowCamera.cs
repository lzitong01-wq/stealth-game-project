using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 正交斜俯视镜头。高度和后方偏移固定，位置跟着角色走。
    /// 朝向不跟角色转身，避免 WASD 的屏幕方向被带着转。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public class StealthFollowCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 8f;
        public float pitch = 35f;
        public float yaw = 45f;
        public float lookHeight = 1.05f;
        public float orthographicSize = 4.5f;
        public float followSharpness = 10f;

        Camera view;
        CameraOcclusionFade occlusionFade;
        bool placed;

        void Awake()
        {
            view = GetComponent<Camera>();
            EnsureOcclusionFade();
        }

        public void ApplyProfile(StealthCameraProfile profile)
        {
            if (profile == null)
                return;
            ApplySettings(
                profile.distance,
                profile.pitch,
                profile.yaw,
                profile.lookHeight,
                profile.orthographicSize,
                profile.followSharpness,
                profile.forceOrthographic);
        }

        public void ApplySettings(
            float nextDistance,
            float nextPitch,
            float nextYaw,
            float nextLookHeight,
            float nextOrthoSize,
            float nextSharpness,
            bool forceOrthographic)
        {
            distance = nextDistance;
            pitch = nextPitch;
            yaw = nextYaw;
            lookHeight = nextLookHeight;
            orthographicSize = nextOrthoSize;
            followSharpness = nextSharpness;

            if (view == null)
                view = GetComponent<Camera>();
            if (view != null)
            {
                if (forceOrthographic)
                    view.orthographic = true;
                if (view.orthographic)
                    view.orthographicSize = orthographicSize;
            }

            placed = false;
        }

        void LateUpdate()
        {
            if (target == null)
                return;

            if (view != null && view.orthographic)
                view.orthographicSize = orthographicSize;

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = target.position + Vector3.up * lookHeight;
            Vector3 desired = focus - rotation * Vector3.forward * distance;

            if (!placed)
            {
                transform.SetPositionAndRotation(desired, rotation);
                placed = true;
                RefreshOcclusionFade();
                return;
            }

            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, blend);
            transform.rotation = rotation;
            RefreshOcclusionFade();
        }

        public void Snap()
        {
            placed = false;
        }

        void EnsureOcclusionFade()
        {
            occlusionFade = GetComponent<CameraOcclusionFade>();
            if (occlusionFade == null)
                occlusionFade = gameObject.AddComponent<CameraOcclusionFade>();
        }

        void RefreshOcclusionFade()
        {
            if (occlusionFade == null)
                EnsureOcclusionFade();
            occlusionFade.target = target;
            occlusionFade.lookHeight = lookHeight;
            occlusionFade.Refresh();
        }
    }
}
