using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 可复用的 2.5D 跟随相机参数。不同比例的关卡各建一份即可。
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Camera Profile", fileName = "CameraProfile")]
    public class StealthCameraProfile : ScriptableObject
    {
        [Tooltip("相机到注视点的距离")]
        public float distance = 8f;
        [Tooltip("俯仰角（度）")]
        public float pitch = 35f;
        [Tooltip("水平偏航（度）")]
        public float yaw = 45f;
        [Tooltip("注视点相对角色脚底的高度")]
        public float lookHeight = 1.05f;
        [Tooltip("正交尺寸：场景/角色越大，数值通常越大")]
        public float orthographicSize = 4.5f;
        public float followSharpness = 10f;
        [Tooltip("应用时强制切到正交相机")]
        public bool forceOrthographic = true;
    }
}
