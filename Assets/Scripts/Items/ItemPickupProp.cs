using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 场景中可拾取的道具物，直接实现团队 IOfficeInteractable，接入现有 E 键交互与 R 键重开。
    /// 例如欢迎区入口的「精神舒缓贴」、支线房的「漏电插线板」等。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Item Pickup Prop")]
    public class ItemPickupProp : MonoBehaviour, IOfficeInteractable
    {
        public string itemId = "san_patch";
        public int quantity = 1;
        public string promptLabel = "拾取精神舒缓贴";
        public bool showRulePopupOnFirstPickup = true;
        public bool bobVisual = true;

        bool consumed;
        Vector3 basePosition;

        public string Prompt => consumed ? "" : promptLabel;

        void Awake()
        {
            basePosition = transform.position;
            if (GetComponent<PickupProximityHighlight>() == null)
                gameObject.AddComponent<PickupProximityHighlight>();
        }

        void Update()
        {
            if (consumed || !bobVisual)
                return;
            float offset = Mathf.Sin(Time.time * 2.2f) * 0.06f;
            transform.position = basePosition + Vector3.up * offset;
            transform.Rotate(Vector3.up, 42f * Time.deltaTime, Space.World);
        }

        public bool CanUse(OfficeSession session)
        {
            return !consumed;
        }

        public void Use(OfficeSession session)
        {
            if (consumed)
                return;

            ItemSystemController controller = session != null && session.itemSystem != null
                ? session.itemSystem
                : ItemSystemController.Instance;

            if (controller == null)
            {
                session?.Say("道具系统尚未初始化。", 2f);
                return;
            }

            if (controller.PickupItem(itemId, quantity, showRulePopupOnFirstPickup))
            {
                consumed = true;
                SetVisible(false);
            }
            else
            {
                session?.Say("道具栏 3 个槽位已满，请先消耗部分道具。", 2.2f);
            }
        }

        public void ResetProp()
        {
            consumed = false;
            transform.position = basePosition;
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                r.enabled = visible;
            Collider col = GetComponent<Collider>();
            if (col != null)
                col.enabled = visible;
        }
    }
}
