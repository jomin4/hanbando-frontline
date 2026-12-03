using System.IO;
using UnityEditor;
using UnityEngine;

namespace Frontline.EditorTools
{
    /// <summary>
    /// TextMeshPro 기본 리소스(셰이더, TMP Settings)를 프로젝트에 임포트한다.
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.TmpEssentialsImporter.Import
    /// </summary>
    public static class TmpEssentialsImporter
    {
        private const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        [MenuItem("Frontline/Dev/Import TMP Essentials")]
        public static void Import()
        {
            if (File.Exists(SettingsPath))
            {
                Debug.Log("[Frontline] TMP Essential Resources already imported.");
                return;
            }

            var ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            var package = Path.Combine(ugui.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            Debug.Log("[Frontline] Imported " + package);
        }
    }
}
