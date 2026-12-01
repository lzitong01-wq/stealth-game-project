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

            mi.globalScale = 100f;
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
