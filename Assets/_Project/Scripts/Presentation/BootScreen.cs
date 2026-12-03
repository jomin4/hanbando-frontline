using Frontline.Core;
using TMPro;
using UnityEngine;

namespace Frontline.Presentation
{
    /// <summary>부트(타이틀) 화면. 게임 제목과 빌드 버전을 표시한다.</summary>
    public sealed class BootScreen : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;

        public string LabelText => label.text;

        private void Awake()
        {
            label.text = $"{GameInfo.Title}\nv{Application.version}";
        }
    }
}
