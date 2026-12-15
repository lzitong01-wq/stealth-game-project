using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 初始场景：清空开局栏位，并在玩家附近生成全道具可拾取点（首次拾取弹规则窗）。
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    [AddComponentMenu("Stealth/Initial Item Pickup Bootstrap")]
    public class InitialItemPickupBootstrap : MonoBehaviour
    {
        [Tooltip("相对玩家出生点的排布起点（本地前方偏右）")]
        public Vector3 spawnOffset = new Vector3(2.2f, 0.45f, 1.4f);
        public float spacing = 1.15f;
        public bool clearStartingItems = true;

        static readonly string[] AllItemIds =
        {
            "bait",
            "flash",
            "talisman",
            "san_patch",
            "shock_trap",
            "vision_scanner"
        };

        void Awake()
        {
            if (!clearStartingItems)
                return;

            ItemSystemController controller = FindObjectOfType<ItemSystemController>();
            if (controller == null)
                return;

            if (controller.startingItems == null)
                controller.startingItems = new List<ItemSystemController.StartingItemEntry>();
            else
                controller.startingItems.Clear();

            if (controller.Slots == null)
                return;

            for (int i = 0; i < controller.Slots.Length; i++)
                controller.Slots[i].Clear();
        }

        void Start()
        {
            SpawnAllPickups();
        }

        void SpawnAllPickups()
        {
            if (FindObjectsOfType<ItemPickupProp>().Length > 0)
                return;

            PrototypePlayerController player = FindObjectOfType<PrototypePlayerController>();
            Vector3 origin = player != null
                ? player.transform.position + spawnOffset
                : transform.position + spawnOffset;
            origin.y = Mathf.Max(0.35f, origin.y);

            ItemCatalog catalog = null;
            ItemSystemController controller = ItemSystemController.Instance;
            if (controller != null)
                catalog = controller.catalog;
            if (catalog == null)
                catalog = ItemCatalog.CreateRuntimeDefaults();

            Transform parent = new GameObject("InitialItemPickups").transform;
            for (int i = 0; i < AllItemIds.Length; i++)
            {
                string id = AllItemIds[i];
                ItemDefinition def = catalog != null ? catalog.GetById(id) : null;
                string label = def != null ? "拾取" + def.displayName : "拾取道具";
                Color tint = def != null ? def.tintColor : Color.white;

                Vector3 pos = origin + Vector3.right * (i * spacing);
                CreatePickup(parent, id, label, tint, pos);
            }
        }

        static void CreatePickup(Transform parent, string itemId, string prompt, Color tint, Vector3 position)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Pickup_" + itemId;
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.32f;
            go.layer = 2;

            Collider builtIn = go.GetComponent<Collider>();
            if (builtIn != null)
                Destroy(builtIn);

            SphereCollider trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.15f;

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader != null)
                {
                    Material mat = new Material(shader);
                    mat.color = tint;
                    renderer.sharedMaterial = mat;
                }
            }

            ItemPickupProp pickup = go.AddComponent<ItemPickupProp>();
            pickup.itemId = itemId;
            pickup.quantity = 1;
            pickup.promptLabel = prompt;
            pickup.showRulePopupOnFirstPickup = true;
            pickup.bobVisual = true;
        }
    }
}
