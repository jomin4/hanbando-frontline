using Frontline.Data;
using Frontline.Presentation.Strategy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Frontline.EditorTools
{
    /// <summary>
    /// 임시 전략 씬을 코드로 만든다. 씬에는 카메라, EventSystem(Input System UI 모듈), StrategyScreen만 두고
    /// 화면 UI는 StrategyScreen이 실행 중에 코드로 만든다. 빌드 목록에 Boot 다음 자리로 없으면 추가한다(GUID).
    /// 씬이 이미 있으면 새로 만들지 않고 열어서 고친다: 다시 실행해도 파일이 바뀌지 않는다(fileID 유지).
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.StrategySceneBuilder.Build
    /// </summary>
    public static class StrategySceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Strategy.unity";
        public const int BuildIndex = BootSceneBuilder.BuildIndex + 1;

        private static readonly Color Background = new Color32(0x11, 0x16, 0x1C, 0xFF);

        [MenuItem("Frontline/Dev/Build Strategy Scene")]
        public static void Build()
        {
            var scene = System.IO.File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = FindOrCreate(scene, "Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = GetOrAdd<Camera>(cameraGo);
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            var eventSystemGo = FindOrCreate(scene, "EventSystem");
            GetOrAdd<EventSystem>(eventSystemGo);
            GetOrAdd<InputSystemUIInputModule>(eventSystemGo);

            // 씬을 Single로 열면 쓰지 않는 에셋이 내려가므로, 시나리오는 씬을 연 다음에 읽는다.
            var scenario = AssetDatabase.LoadAssetAtPath<ScenarioData>(ScenarioAssetBuilder.DefaultScenarioPath);
            if (scenario == null)
            {
                ScenarioAssetBuilder.BuildDefault();
                scenario = AssetDatabase.LoadAssetAtPath<ScenarioData>(ScenarioAssetBuilder.DefaultScenarioPath);
            }
            if (scenario == null)
            {
                Debug.LogError("[Frontline] Default scenario not found: " + ScenarioAssetBuilder.DefaultScenarioPath);
                return;
            }

            var screen = GetOrAdd<StrategyScreen>(FindOrCreate(scene, "StrategyScreen"));
            var so = new SerializedObject(screen);
            so.FindProperty("scenario").objectReferenceValue = scenario;
            so.ApplyModifiedPropertiesWithoutUndo();

            SceneManager.SetActiveScene(scene);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[Frontline] Failed to save " + ScenePath);
                return;
            }

            // Boot이 먼저(첫 씬), 그다음 Strategy. 이미 있으면 자리를 바꾸지 않는다.
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(BootSceneBuilder.ScenePath)))
                BootSceneBuilder.EnsureInBuildList(BootSceneBuilder.ScenePath, BootSceneBuilder.BuildIndex);
            BootSceneBuilder.EnsureInBuildList(ScenePath, BuildIndex);
            AssetDatabase.SaveAssets();
            Debug.Log("[Frontline] Built " + ScenePath);
        }

        private static GameObject FindOrCreate(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return new GameObject(name);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
            => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();
    }
}
