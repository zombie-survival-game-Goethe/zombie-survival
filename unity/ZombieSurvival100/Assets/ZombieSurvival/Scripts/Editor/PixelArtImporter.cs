// Resources/Art に入れた画像を、ドット絵向けの設定で読み込む（ぼやけない・縮まない・当たり判定のために読める）
using UnityEditor;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    public class PixelArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/ZombieSurvival/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.isReadable = true;
            ti.maxTextureSize = 4096;
        }
    }
}
