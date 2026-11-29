using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 标在矮障碍上。只有带这个组件的碰撞体可以翻越，高墙和门不会被当成柜台。
    /// </summary>
    [DisallowMultipleComponent]
    public class VaultCover : MonoBehaviour
    {
    }
}
