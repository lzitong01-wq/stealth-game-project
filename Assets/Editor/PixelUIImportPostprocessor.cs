using UnityEditor;
using UnityEngine;

/// <summary>
/// 把 Assets/Resources/UI 下的 PNG 自动设为像素风 UI 贴图。
/// 导入即生效，不需要一张张点。改导入参数请改这里，别在 Inspector 手点。
/// </summary>
public class PixelUIImportPostprocessor : AssetPostprocessor
{
    const string Root = "Assets/Resources/UI/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        // 色卡只是参考图，不当 Sprite 用
        if (assetPath.EndsWith("palette_reference.png")) return;

        var importer = (TextureImporter)assetImporter;

        importer.textureType         = TextureImporterType.Sprite;
        importer.spriteImportMode    = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 1f;          // 1 像素 = 1 单位，坐标直接对应设计稿
        importer.filterMode          = FilterMode.Point;
        importer.mipmapEnabled       = false;
        importer.wrapMode            = TextureWrapMode.Clamp;
        importer.textureCompression  = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.npotScale           = TextureImporterNPOTScale.None;
        importer.maxTextureSize      = 2048;        // 对白面板宽 1371，1024 会截断
        importer.sRGBTexture         = true;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; // Tight 会让九宫格失效
        settings.spriteExtrude  = 0;
        settings.spriteBorder   = BorderFor(assetPath);
        importer.SetTextureSettings(settings);
    }

    /// <summary>九宫格边框（左, 下, 右, 上，像素）。设计稿量得，可在 Sprite Editor 里微调。</summary>
    static Vector4 BorderFor(string path)
    {
        if (path.EndsWith("tag_narrator.png"))    return new Vector4(4,  3, 4,  4);
        if (path.EndsWith("panel_dialogue.png"))  return new Vector4(5, 12, 5, 14);
        return Vector4.zero; // frame_corner_tl 是角块，不拉伸
    }

    /// <summary>重命名/移动资源后强制重导入，保证 border 设置不丢。</summary>
    [MenuItem("Tools/UI Kit/重新导入全部 UI 贴图")]
    static void ReimportAll()
    {
        AssetDatabase.ImportAsset("Assets/Resources/UI", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[UI Kit] 已重新导入 Assets/Resources/UI");
    }
}
