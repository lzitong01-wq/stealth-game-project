using System.IO;
using UnityEditor;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 检测到 Temp/reimport-office-pa.txt 时强制重导广播音频。
    /// </summary>
    [InitializeOnLoad]
    public static class ReimportOfficePA
    {
        const string AssetPath = "Assets/Audio/VO/OfficePA_Censored.wav";
        const string FlagRelative = "Temp/reimport-office-pa.txt";

        static ReimportOfficePA()
        {
            EditorApplication.delayCall += TryReimport;
        }

        [MenuItem("Stealth/Audio/Reimport Office PA")]
        public static void ReimportFromMenu()
        {
            ForceReimport();
        }

        static void TryReimport()
        {
            string flag = Path.Combine(Directory.GetParent(Application.dataPath).FullName, FlagRelative);
            if (!File.Exists(flag))
                return;
            try
            {
                File.Delete(flag);
            }
            catch
            {
                // ignore
            }

            ForceReimport();
        }

        static void ForceReimport()
        {
            if (!File.Exists(AssetPath))
            {
                Debug.LogWarning("[ReimportOfficePA] 找不到 " + AssetPath);
                return;
            }

            AssetDatabase.ImportAsset(
                AssetPath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetPath);
            float len = clip != null ? clip.length : -1f;
            Debug.Log("[ReimportOfficePA] 已重导 " + AssetPath + " length=" + len.ToString("0.00") + "s");
            EditorApplication.Beep();
        }
    }
}
