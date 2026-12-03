using System.Collections.Generic;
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
    /// 부트 씬을 코드로 생성해 재현 가능하게 만든다. 빌드 씬 목록 맨 앞에 없으면 추가한다(GUID 등록).
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.BootSceneBuilder.Build
    /// </summary>
    public static class BootSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Boot.unity";
        /// <summary>빌드 씬 목록에서 부트 씬의 자리(첫 씬 = 실행 시 처음 열리는 씬).</summary>
        public const int BuildIndex = 0;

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
            EnsureInBuildList(ScenePath, BuildIndex);
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontline] Built " + ScenePath);
        }

        /// <summary>
        /// 씬을 빌드 목록에 GUID로 등록한다. 목록을 통째로 바꾸지 않는다: 이미 있으면(GUID 또는 경로 일치)
        /// GUID만 채우고 자리는 그대로, 없으면 index 자리(목록보다 길면 끝)에 넣는다. 바뀐 것이 없으면 저장하지 않는다.
        /// </summary>
        public static void EnsureInBuildList(string scenePath, int index)
        {
            string guidText = AssetDatabase.AssetPathToGUID(scenePath);
            if (string.IsNullOrEmpty(guidText))
            {
                Debug.LogError("[Frontline] Scene asset not found: " + scenePath);
                return;
            }
            var guid = new GUID(guidText);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int existing = scenes.FindIndex(s => s.guid == guid || s.path == scenePath);
            if (existing >= 0)
            {
                if (scenes[existing].guid == guid) return;
                scenes[existing] = new EditorBuildSettingsScene(guid, scenes[existing].enabled);
            }
            else
            {
                scenes.Insert(Mathf.Clamp(index, 0, scenes.Count), new EditorBuildSettingsScene(guid, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
