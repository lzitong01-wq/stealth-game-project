using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 角色头顶的中文名牌，始终正对测试摄像机。
    /// </summary>
    [DisallowMultipleComponent]
    public class StealthNameplate : MonoBehaviour
    {
        public static StealthNameplate Ensure(Transform owner, string label, Vector3 localOffset, Color color)
        {
            Transform existing = owner.Find("Nameplate");
            StealthNameplate plate = existing != null ? existing.GetComponent<StealthNameplate>() : null;
            if (plate == null)
            {
                var go = new GameObject("Nameplate");
                go.transform.SetParent(owner, false);
                go.layer = 2;
                plate = go.AddComponent<StealthNameplate>();
                plate.Build(label, color);
            }

            plate.transform.localPosition = localOffset;
            plate.transform.localRotation = Quaternion.identity;
            plate.SetText(label);
            plate.SetVisible(true);
            return plate;
        }

        TextMesh text;
        MeshRenderer meshRenderer;
        Camera viewCamera;

        void Build(string label, Color color)
        {
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Arial" },
                64);
            text = gameObject.AddComponent<TextMesh>();
            text.text = label;
            text.font = font;
            text.fontSize = 64;
            text.characterSize = 0.045f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            font.RequestCharactersInTexture(label);
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = font.material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        public void SetText(string label)
        {
            if (text == null)
                return;
            if (text.text == label)
                return;
            text.text = label ?? "";
            if (text.font != null && !string.IsNullOrEmpty(label))
                text.font.RequestCharactersInTexture(label);
        }

        public void SetVisible(bool visible)
        {
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer != null)
                meshRenderer.enabled = visible;
            if (text != null)
                text.gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            if (viewCamera == null)
                viewCamera = Camera.main;
            if (viewCamera == null)
                return;
            transform.rotation = viewCamera.transform.rotation;
        }
    }
}
