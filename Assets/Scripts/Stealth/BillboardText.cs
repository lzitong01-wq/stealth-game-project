using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 让贴地文字始终朝向镜头水平方向。
    ///
    /// 原来 Label 的旋转是写死的 Euler(35, 225, 0)，而主镜头的 yaw 是 0（看向 -Z），
    /// 225° 正好把文字转到背面——玩起来看到的是镜像字。
    /// 这里只跟随相机的 yaw，保留 pitch 倾角，仍然像"贴在地面上的标识"，但永远读得懂。
    /// </summary>
    [DisallowMultipleComponent]
    public class BillboardText : MonoBehaviour
    {
        [Tooltip("绕 X 的倾角。保持贴地感，0 就是完全立起来对着镜头。")]
        public float pitch = 35f;

        Camera viewCamera;

        void LateUpdate()
        {
            if (viewCamera == null)
                viewCamera = Camera.main;
            if (viewCamera == null)
                return;

            transform.rotation = Quaternion.Euler(pitch, viewCamera.transform.eulerAngles.y, 0f);
        }
    }
}
