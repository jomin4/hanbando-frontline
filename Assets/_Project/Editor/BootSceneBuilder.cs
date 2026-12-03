using Frontline.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Frontline.EditorTools
{
    /// <summary>
    /// 부트 씬을 코드로 생성해 재현 가능하게 만든다. 빌드 씬 목록도 함께 설정한다.
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.BootSceneBuilder.Build
    /// </summary>
    public static class BootSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Boot.unity";

        private static readonly Color Background = new Color32(0x11, 0x16, 0x1C, 0xFF); // 작전 지도 톤
        private static readonly Color TextColor = new Color32(0xE6, 0xE1, 0xD3, 0xFF);

        [MenuItem("Frontline/Dev/Build Boot Scene")]
        public static void Build()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetBuilder.FontAssetPath);
            if (font == null)
            {
                FontAssetBuilder.BuildKoreanFont();
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetBuilder.FontAssetPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var labelGo = new GameObject("TitleLabel", typeof(RectTransform));
            labelGo.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)labelGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 72f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = TextColor;
            label.text = "한반도 전선";

            var boot = canvasGo.AddComponent<BootScreen>();
            var so = new SerializedObject(boot);
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[Frontline] Failed to save " + ScenePath);
                return;
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontline] Built " + ScenePath);
        }
    }
}
