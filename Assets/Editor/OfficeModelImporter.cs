using UnityEditor;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 白模 FBX 的导入修正。
    ///
    /// 这批 FBX 的 UnitScaleFactor 被标成 1（按 FBX 规范 = 厘米），但顶点坐标其实是米
    /// （椅子 0.84、桌子 1.28、落地灯 1.84）。如果不处理，Unity 会再缩 100 倍，
    /// 模型只剩 8 毫米，摆进场景等于消失。
    ///
    /// 用 globalScale = 100 抵消：1(globalScale) × 100 × 0.01(厘米→米) = 1，导入就是米制真实尺寸。
    /// 顺带关掉相机/灯光/动画导入，纯静态白模不需要。
    /// </summary>
    public class OfficeModelImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/Art/Office/"))
                return;

            ModelImporter mi = assetImporter as ModelImporter;
            if (mi == null)
                return;

            // 这批 FBX 混了两种单位标注，必须分开处理：
            //   asset_chair/desk/lamp/plant/cooler —— UnitScaleFactor 标成 1（厘米）
            //     但顶点是米，要靠 globalScale=100 抵消，否则只剩 8mm；
            //   s2_*/s3_*/asset_crt —— 顶点本来就是厘米（垃圾桶 24、文件柜 200），
            //     用 globalScale=1 让 Unity 正常 ×0.01 就能得到正确米制尺寸。
            // 一刀切设 100 会把垃圾桶做成 24 米高。
            string file = System.IO.Path.GetFileName(path).ToLowerInvariant();
            bool verticesInMeters =
                file.StartsWith("asset_") &&
                (file.Contains("chair") || file.Contains("desk") ||
                 file.Contains("lamp") || file.Contains("plant") || file.Contains("cooler"));

            mi.globalScale = verticesInMeters ? 100f : 1f;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
        }
    }
}
