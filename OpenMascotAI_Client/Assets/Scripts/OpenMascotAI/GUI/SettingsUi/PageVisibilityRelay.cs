using System;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 페이지(PanelManager.TabUpdate가 SetActive로 켜고 끈다)의 활성 상태를 바깥 컨트롤러에 알린다.</summary>
    public sealed class PageVisibilityRelay : MonoBehaviour
    {
        public event Action<bool> VisibilityChanged;
        public bool IsVisible { get; private set; }
        void OnEnable()  { IsVisible = true;  VisibilityChanged?.Invoke(true); }
        void OnDisable() { IsVisible = false; VisibilityChanged?.Invoke(false); }
    }
}
