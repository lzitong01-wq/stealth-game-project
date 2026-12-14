using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 行政处测试关的头顶三格血条。面向摄像机，下蹲时跟着头顶下降。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHealthBar : MonoBehaviour
    {
        public PrototypePlayerController player;
        public float extraHead = 0.28f;
        public float hideAfterFall = 1.2f;

        Transform bar;
        Transform[] slots;
        float deadAt = -1f;

        void Awake()
        {
            if (player == null)
                player = GetComponent<PrototypePlayerController>();
            Build();
        }

        void Build()
        {
            bar = new GameObject("HealthSlots").transform;
            bar.SetParent(transform, false);
            slots = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slot.name = "Slot" + i;
                slot.transform.SetParent(bar, false);
                slot.transform.localScale = new Vector3(0.22f, 0.1f, 0.04f);
                slot.transform.localPosition = new Vector3((i - 1) * 0.26f, 0f, 0f);
                Collider collider = slot.GetComponent<Collider>();
                if (collider != null)
                    DestroyImmediate(collider);
                slot.layer = 2;
                slots[i] = slot.transform;
            }
        }

        void LateUpdate()
        {
            if (player == null || bar == null)
                return;

            // 设计调整：主角的血量不再以头顶血条显示，仅通过受击红框暗示。
            bool show = false && player.UsesHealth && !(player.IsDead && deadAt >= 0f && Time.time - deadAt >= hideAfterFall);
            bar.gameObject.SetActive(show);
            if (player.IsDead)
            {
                if (deadAt < 0f)
                    deadAt = Time.time;
            }
            else
            {
                deadAt = -1f;
            }

            if (!show)
                return;

            float head = player.IsCrouching ? player.crouchHeight : player.standHeight;
            bar.position = player.transform.position + Vector3.up * (head + extraHead);
            Camera view = player.viewCamera != null ? player.viewCamera : Camera.main;
            if (view != null)
                bar.rotation = view.transform.rotation;

            int filled = Mathf.Clamp(Mathf.CeilToInt(player.Health), 0, 3);
            if (player.Health <= 0.01f)
                filled = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                Renderer renderer = slots[i].GetComponent<Renderer>();
                if (renderer == null)
                    continue;
                renderer.material.color = i < filled
                    ? new Color(0.85f, 0.18f, 0.16f)
                    : new Color(0.15f, 0.15f, 0.15f);
            }
        }
    }
}
