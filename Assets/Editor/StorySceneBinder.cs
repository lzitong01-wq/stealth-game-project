using System.IO;
using StealthPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype.EditorTools
{
    [InitializeOnLoad]
    public static class StorySceneBinder
    {
        const string ScenePath = "Assets/Scenes/EnemyTest_Office.unity";
        const string Folder = "Assets/Settings/Story";

        static StorySceneBinder()
        {
            EditorApplication.delayCall += TryRequestedBind;
            EditorApplication.delayCall += EnsureDialogueCatalog;
        }

        static void EnsureDialogueCatalog()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (SessionState.GetBool("StoryLibrary.CatalogReady", false))
                return;
            RepairStoryAssets();
            if (AssetDatabase.LoadAssetAtPath<StoryItemDefinition>(Folder + "/Item_Handbook.asset") == null)
                return;
            if (!AssetDatabase.IsValidFolder("Assets/Settings/Story"))
                return;
            StoryDialogueCatalog catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(StoryDialogueCatalogEditor.CatalogPath);
            bool created = false;
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StoryDialogueCatalog>();
                AssetDatabase.CreateAsset(catalog, StoryDialogueCatalogEditor.CatalogPath);
                created = true;
            }

            int added = StoryDialogueCatalogEditor.CollectMissing(catalog);
            if (created || added > 0)
                AssetDatabase.SaveAssets();
            SessionState.SetBool("StoryLibrary.CatalogReady", true);
        }

        static void TryRequestedBind()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            string flag = Path.Combine(DirectoryParent(), "Temp/bind-story.txt");
            if (!File.Exists(flag))
                return;
            File.Delete(flag);
            EditorSceneManager.SaveOpenScenes();
            Bind();
            SessionState.SetBool(StoryPlaymodeValidator.KeyRun, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Tools/Stealth Prototype/Bind Story Content")]
        public static void Bind()
        {
            Directory.CreateDirectory(Path.Combine(DirectoryParent(), Folder));
            RepairStoryAssets();
            AssetDatabase.Refresh();

            bool assetsChanged = false;
            StoryUiTheme theme = LoadOrCreate<StoryUiTheme>(Folder + "/StoryUiTheme.asset", out bool themeCreated);
            assetsChanged |= themeCreated;
            Item(Folder + "/Item_Handbook.asset", "handbook", "员工守则", StoryTexts.HandbookBody, "██公司  ·  2000-02-29", StoryItemLayout.Document, ref assetsChanged);
            StoryItemDefinition badge = Item(Folder + "/Item_Badge.asset", "badge", "工牌", StoryTexts.BadgeBody, "证件", StoryItemLayout.Badge, ref assetsChanged);
            StoryItemDefinition note = Item(Folder + "/Item_Note.asset", "note", "纸条", StoryTexts.NoteBody, "", StoryItemLayout.Note, ref assetsChanged);

            StoryConversation guide = ExistingConversation(Folder + "/Conv_Guide.asset", "NPC_Guide");
            StoryConversation twins = ExistingConversation(Folder + "/Conv_Twins.asset", "NPC_Twin2、NPC_Twin3");
            StoryDialogueCatalog catalog = LoadOrCreate<StoryDialogueCatalog>(Folder + "/StoryDialogueCatalog.asset", out bool catalogCreated);
            assetsChanged |= catalogCreated;
            assetsChanged |= StoryDialogueCatalogEditor.CollectMissing(catalog, guide, twins) > 0;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Transform systems = FindRoot("Systems");
            Transform characters = FindRoot("Characters");
            Transform props = FindRoot("Props");
            if (systems == null || characters == null || props == null)
                throw new System.InvalidOperationException("场景里缺少 Systems、Characters 或 Props。");

            bool sceneChanged = false;
            Transform storyRoot = Child(systems, "StoryRoot", ref sceneChanged);
            StoryDirector director = storyRoot.GetComponent<StoryDirector>();
            if (director == null)
            {
                director = storyRoot.gameObject.AddComponent<StoryDirector>();
                sceneChanged = true;
            }

            if (director.theme == null && theme != null)
            {
                director.theme = theme;
                sceneChanged = true;
            }

            if (director.session == null)
            {
                director.session = Object.FindObjectOfType<OfficeSession>();
                sceneChanged = true;
            }

            PlaceActor(characters, "NPC_Guide", new Vector3(-11.2f, 0.87f, -0.6f), Quaternion.LookRotation(Vector3.left), new Vector3(0.46f, 0.85f, 0.46f), new Color(0.62f, 0.68f, 0.72f), guide, "引导", ref sceneChanged);
            PlaceActor(characters, "NPC_Twin2", new Vector3(1.15f, 0.87f, 0.55f), Quaternion.LookRotation(Vector3.left), new Vector3(0.42f, 0.85f, 0.42f), new Color(0.48f, 0.52f, 0.58f), twins, "NPC2", ref sceneChanged);
            PlaceActor(characters, "NPC_Twin3", new Vector3(1.15f, 0.87f, -0.55f), Quaternion.LookRotation(Vector3.left), new Vector3(0.42f, 0.85f, 0.42f), new Color(0.40f, 0.44f, 0.50f), twins, "NPC3", ref sceneChanged);
            PlacePickup(props, "Pickup_Badge", new Vector3(7.35f, 1.02f, -4.05f), new Vector3(0.22f, 0.03f, 0.14f), new Color(0.75f, 0.78f, 0.82f), badge, ref sceneChanged);
            PlacePickup(props, "Pickup_Note", new Vector3(8.7f, 1.02f, -4.45f), new Vector3(0.2f, 0.02f, 0.14f), new Color(0.82f, 0.76f, 0.58f), note, ref sceneChanged);

            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (assetsChanged)
                AssetDatabase.SaveAssets();
            Debug.Log(sceneChanged || assetsChanged
                ? "已补齐缺失的剧情示例。已有对话、物品和场景引用保持原样。"
                : "剧情资源和场景绑定都已存在，本次没有覆盖。");
        }

        public static void BindAndVerifyBatch()
        {
            try
            {
                Bind();
                SessionState.SetBool(StoryPlaymodeValidator.KeyRun, true);
                EditorApplication.isPlaying = true;
            }
            catch (System.Exception error)
            {
                Debug.LogError(error);
                EditorApplication.Exit(1);
            }
        }

        static StoryItemDefinition Item(string path, string id, string title, string body, string meta, StoryItemLayout layout, ref bool assetsChanged)
        {
            StoryItemDefinition item = LoadOrCreate<StoryItemDefinition>(path, out bool created);
            if (!created)
                return item;
            item.itemId = id;
            item.title = title;
            item.body = body;
            item.meta = meta;
            item.layout = layout;
            EditorUtility.SetDirty(item);
            assetsChanged = true;
            return item;
        }

        static StoryConversation ExistingConversation(string path, string npcNames)
        {
            StoryConversation conversation = AssetDatabase.LoadAssetAtPath<StoryConversation>(path);
            if (conversation == null)
                Debug.LogError(npcNames + " 没有对白资源 " + path + "。请在 Hierarchy 选中该 NPC，于 StoryNpc 面板指定或新建对话。");
            return conversation;
        }

        static void PlaceActor(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale, Color color, StoryConversation conversation, string label, ref bool sceneChanged)
        {
            Transform actor = ChildPrimitive(parent, name, PrimitiveType.Capsule, position, rotation, scale, color, ref sceneChanged);
            StoryNpc npc = actor.GetComponent<StoryNpc>();
            if (npc == null)
            {
                npc = actor.gameObject.AddComponent<StoryNpc>();
                sceneChanged = true;
            }

            bool changed = false;
            if (npc.conversation == null && conversation != null)
            {
                npc.conversation = conversation;
                changed = true;
            }

            if (string.IsNullOrEmpty(npc.worldLabel))
            {
                npc.worldLabel = label;
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(npc);
                sceneChanged = true;
            }
        }

        static void PlacePickup(Transform parent, string name, Vector3 position, Vector3 scale, Color color, StoryItemDefinition item, ref bool sceneChanged)
        {
            Transform pickup = ChildPrimitive(parent, name, PrimitiveType.Cube, position, Quaternion.Euler(0f, 8f, 0f), scale, color, ref sceneChanged);
            StoryPickup story = pickup.GetComponent<StoryPickup>();
            if (story == null)
            {
                story = pickup.gameObject.AddComponent<StoryPickup>();
                sceneChanged = true;
            }

            if (story.item == null && item != null)
            {
                story.item = item;
                EditorUtility.SetDirty(story);
                sceneChanged = true;
            }
        }

        static Transform ChildPrimitive(Transform parent, string name, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Color color, ref bool sceneChanged)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
                return existing;

            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);
            go.layer = 0;
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                    shader = Shader.Find("Diffuse");
                var material = new Material(shader);
                string path = Folder + "/" + name + ".mat";
                Material saved = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (saved == null)
                {
                    AssetDatabase.CreateAsset(material, path);
                    saved = material;
                }

                saved.color = color;
                renderer.sharedMaterial = saved;
                EditorUtility.SetDirty(saved);
            }

            sceneChanged = true;
            return go.transform;
        }

        static Transform Child(Transform parent, string name, ref bool sceneChanged)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
                return existing;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            sceneChanged = true;
            return go.transform;
        }

        static Transform FindRoot(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        public static void RepairStoryAssets()
        {
            Repair<StoryUiTheme>(Folder + "/StoryUiTheme.asset");
            Repair<StoryItemDefinition>(Folder + "/Item_Handbook.asset");
            Repair<StoryItemDefinition>(Folder + "/Item_Badge.asset");
            Repair<StoryItemDefinition>(Folder + "/Item_Note.asset");
            Repair<StoryConversation>(Folder + "/Conv_Guide.asset");
            Repair<StoryConversation>(Folder + "/Conv_Twins.asset");
        }

        static void Repair<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
                return;
            string full = Path.Combine(DirectoryParent(), path);
            if (!File.Exists(full))
            {
                Debug.LogWarning("找不到资源文件 " + path);
                return;
            }

            MonoScript script = FindScript(typeof(T));
            UnityEngine.Object[] loaded = AssetDatabase.LoadAllAssetsAtPath(path);
            if (script != null && loaded != null)
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] == null)
                        continue;
                    SerializedObject so = new SerializedObject(loaded[i]);
                    SerializedProperty property = so.FindProperty("m_Script");
                    if (property == null)
                        continue;
                    property.objectReferenceValue = script;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(loaded[i]);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
                return;

            string guid;
            long localId;
            if (script == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(script, out guid, out localId))
            {
                Debug.LogWarning("无法取得 " + typeof(T).Name + " 的脚本编号");
                return;
            }

            string text = File.ReadAllText(full);
            const string missing = "m_Script: {fileID: 0}";
            if (!text.Contains(missing))
                return;
            text = text.Replace(missing, "m_Script: {fileID: " + localId + ", guid: " + guid + ", type: 3}");
            File.WriteAllText(full, text);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            Debug.Log("已写入 " + typeof(T).Name + " 脚本引用 " + localId + "，加载 " + (AssetDatabase.LoadAssetAtPath<T>(path) != null));
        }

        static MonoScript FindScript(System.Type type)
        {
            string[] guids = AssetDatabase.FindAssets(type.Name + " t:MonoScript");
            for (int i = 0; i < guids.Length; i++)
            {
                string scriptPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(scriptPath);
                for (int j = 0; j < assets.Length; j++)
                {
                    MonoScript script = assets[j] as MonoScript;
                    if (script != null && script.GetClass() == type)
                        return script;
                }
            }

            return null;
        }

        static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                created = false;
                return asset;
            }

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            created = true;
            return asset;
        }

        static string DirectoryParent()
        {
            return Path.GetDirectoryName(Application.dataPath);
        }
    }
}
