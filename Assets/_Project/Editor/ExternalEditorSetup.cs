using System;
using System.IO;
using Unity.CodeEditor;
using UnityEditor;
using UnityEngine;

namespace Frontline.EditorTools
{
    /// <summary>
    /// 이 PC의 Unity 외부 스크립트 편집기를 VS Code로 지정하고 프로젝트 파일(.sln/.csproj)을 만든다.
    /// 설정값은 머신별 EditorPrefs에 저장되므로 저장소에는 이 도구만 둔다.
    /// 배치 모드: unity run . -- -executeMethod Frontline.EditorTools.ExternalEditorSetup.UseVsCode
    /// </summary>
    public static class ExternalEditorSetup
    {
        [MenuItem("Frontline/Dev/Use VS Code")]
        public static void UseVsCode()
        {
            var codePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Microsoft VS Code", "Code.exe");

            if (!File.Exists(codePath))
            {
                Debug.LogError("[Frontline] VS Code not found: " + codePath);
                return;
            }

            CodeEditor.SetExternalScriptEditor(codePath);
            CodeEditor.CurrentEditor.SyncAll();
            Debug.Log("[Frontline] External script editor set to " + codePath);
        }
    }
}
