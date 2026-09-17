// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/PageVisibilityRelay.cs
// 설정 페이지 GameObject의 OnEnable/OnDisable을 이벤트로 중계하는 소형 MonoBehaviour. 탭 컨트롤러(Debug/Jarvis/Sound/Voice)가
// 페이지에 붙여 "보일 때만 갱신"·"숨길 때 취소"를 건다.
// EN: Tiny MonoBehaviour that relays a settings page's OnEnable/OnDisable as an event; tab controllers attach it to
//     refresh only while visible and cancel work when hidden.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 페이지(PanelManager.TabUpdate가 SetActive로 켜고 끈다)의 활성 상태를 바깥 컨트롤러에 알린다.</summary>
    public sealed class PageVisibilityRelay : MonoBehaviour
    {
        /// <summary>페이지가 켜지면 true, 꺼지면 false로 발화한다(메인 스레드).</summary>
        public event Action<bool> VisibilityChanged;
        /// <summary>현재 페이지 활성 여부 — 배선이 OnEnable 뒤에 이뤄졌을 때 첫 갱신을 직접 걸기 위한 조회용.</summary>
        public bool IsVisible { get; private set; }
        /// <summary>PanelManager.TabUpdate의 SetActive(true)에 반응 — 플래그 갱신 후 구독자에게 알린다.</summary>
        void OnEnable()  { IsVisible = true;  VisibilityChanged?.Invoke(true); }
        /// <summary>탭 전환·창 닫힘으로 페이지가 꺼질 때 — 플래그 갱신 후 구독자에게 알린다.</summary>
        void OnDisable() { IsVisible = false; VisibilityChanged?.Invoke(false); }
    }
}
