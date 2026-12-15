using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// LastScene 进关时把 LandlinePhone 接成结局交互点（按E接通电话，逃离这里）。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Last Scene Landline Bootstrap")]
    public class LastSceneLandlineBootstrap : MonoBehaviour
    {
        [Tooltip("场景里座机物体名；默认 LandlinePhone")]
        public string landlineObjectName = "LandlinePhone";
        public string displayName = "Landline Firm";
        public string interactPrompt = "按E接通电话，逃离这里";

        void Awake()
        {
            Bind();
        }

        void Start()
        {
            Bind();
        }

        void Bind()
        {
            GameObject phone = FindLandline();
            if (phone == null)
            {
                Debug.LogWarning("[LastSceneLandline] 找不到座机物体：" + landlineObjectName, this);
                return;
            }

            if (phone.name != displayName)
                phone.name = displayName;

            LandlineEndingInteractable ending = LandlineEndingInteractable.EnsureOn(phone);
            if (ending != null)
            {
                ending.promptLabel = string.IsNullOrEmpty(interactPrompt)
                    ? "按E接通电话，逃离这里"
                    : interactPrompt;
                ending.endingText = "或许你以为梦醒了吗";
                ending.returnSceneName = "opening";
                ending.interactRange = 8f;
                ending.EnsurePromptReady();
            }

            OfficeSession session = GetComponent<OfficeSession>();
            if (session == null)
                session = FindObjectOfType<OfficeSession>();

            RegistrationActionPrompt prompt = GetComponent<RegistrationActionPrompt>();
            if (prompt == null)
                prompt = gameObject.AddComponent<RegistrationActionPrompt>();
            prompt.session = session;

            Debug.Log("[LastSceneLandline] 已绑定 " + phone.name
                      + " interactRange=" + (ending != null ? ending.InteractRange.ToString("0.0") : "?")
                      + " session=" + (session != null)
                      + " prompt=" + (prompt != null), this);
        }

        GameObject FindLandline()
        {
            GameObject phone = GameObject.Find(landlineObjectName);
            if (phone == null)
                phone = GameObject.Find(displayName);
            if (phone != null)
                return phone;

            Transform[] all = FindObjectsOfType<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null)
                    continue;
                string n = all[i].name;
                if (n.IndexOf("Landline", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                // 取层级最浅的匹配（Prefab 根）
                Transform t = all[i];
                while (t.parent != null
                       && t.parent.name.IndexOf("Landline", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    t = t.parent;
                return t.gameObject;
            }

            return null;
        }
    }
}
