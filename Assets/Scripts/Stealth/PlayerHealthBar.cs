using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 主角头顶血条（按策划案与当前需求默认关闭，不显示主角血量，改用屏幕边缘红框提示低血量）。
    /// 如调试需要可勾选 showHealthBar 临时开启。
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHealthBar : MonoBehaviour
    {
        public PrototypePlayerController player;
        [Tooltip("是否显示主角头顶血条（默认关闭，不显示具体血量）")]
        public bool showHealthBar = false;
        public float extraHead = 0.28f;
        public float hideAfterFall = 1.2f;

        Transform bar;
        Transform[] slots;
        float deadAt = -1f;

        void Awake()
        {
            if (player == null)
                player = GetComponent<PrototypePlayerController>();
            if (showHealthBar)
                Build();
        }

        void Build()
        {
            if (bar != null)
                return;

            int count = player != null && player.UsesHealth
                ? Mathf.Clamp(Mathf.RoundToInt(player.maxHealth), 1, 10)
                : 6;

            bar = new GameObject("HealthSlots").transform;
            bar.SetParent(transform, false);
            slots = new Transform[count];
            float half = (count - 1) * 0.5f;
            for (int i = 0; i < count; i++)
            {
                var slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slot.name = "Slot" + i;
                slot.transform.SetParent(bar, false);
                slot.transform.localScale = new Vector3(0.18f, 0.09f, 0.04f);
                slot.transform.localPosition = new Vector3((i - half) * 0.22f, 0f, 0f);
                Collider collider = slot.GetComponent<Collider>();
                if (collider != null)
                    DestroyImmediate(collider);
                slot.layer = 2;
                slots[i] = slot.transform;
            }
        }

        void LateUpdate()
        {
            if (!showHealthBar)
            {
                if (bar != null && bar.gameObject.activeSelf)
                    bar.gameObject.SetActive(false);
                return;
            }

            if (player == null)
                return;
            if (bar == null)
                Build();
            if (bar == null)
                return;

            bool show = player.UsesHealth && !(player.IsDead && deadAt >= 0f && Time.time - deadAt >= hideAfterFall);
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

            int filled = Mathf.Clamp(Mathf.CeilToInt(player.Health), 0, slots.Length);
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
