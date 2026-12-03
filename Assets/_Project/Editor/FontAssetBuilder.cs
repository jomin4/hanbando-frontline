using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Frontline.EditorTools
{
    /// <summary>
    /// Noto Sans KR 원본 폰트로 Dynamic TMP 폰트 에셋을 만든다.
    /// 필요한 글자는 실행 중에 아틀라스에 추가된다(한글 1만여 자를 미리 굽지 않음).
    /// </summary>
    public static class FontAssetBuilder
    {
        public const string SourceFontPath = "Assets/_Project/Fonts/NotoSansKR-Regular.otf";
        public const string FontAssetPath = "Assets/_Project/Fonts/NotoSansKR-Regular SDF.asset";

        [MenuItem("Frontline/Dev/Build Korean Font Asset")]
        public static void BuildKoreanFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (font == null)
            {
                Debug.LogError("[Frontline] Source font not found: " + SourceFontPath);
                return;
            }

            AssetDatabase.DeleteAsset(FontAssetPath);

            var fontAsset = TMP_FontAsset.CreateFontAsset(
                font, samplingPointSize: 90, atlasPadding: 9, renderMode: GlyphRenderMode.SDFAA,
                atlasWidth: 1024, atlasHeight: 1024,
                atlasPopulationMode: AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: true);
            if (fontAsset == null)
            {
                Debug.LogError("[Frontline] TMP_FontAsset.CreateFontAsset failed.");
                return;
            }

            fontAsset.name = "NotoSansKR-Regular SDF";
            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

            fontAsset.atlasTextures[0].name = "NotoSansKR-Regular Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            fontAsset.material.name = "NotoSansKR-Regular Atlas Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontline] Created " + FontAssetPath);
        }
    }
}
