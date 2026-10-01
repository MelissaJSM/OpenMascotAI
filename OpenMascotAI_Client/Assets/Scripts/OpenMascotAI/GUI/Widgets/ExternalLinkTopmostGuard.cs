// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ExternalLinkTopmostGuard.cs
// 외부 링크를 열 때 내린 메인 창 최상위를 되돌리는 가드(K3 후속) — 설정창이 닫히거나, 링크로 다른 창에 포커스를 넘긴 뒤 우리 창에 포커스가
// 돌아오면 TransparentApp.Topmost를 되돌리고 SetWindows로 적용한다. 판정은 Layout/ExternalLinkTopmostRule(순수, 인트로 IntroTopmostRule과 같은 방식).
// UiRuntimeBootstrap(InstallExternalLinkGuard)이 메인 씬 호스트에 붙이고 Bind한다. 씬마다 하나(Current).
// EN: Restores the main window's topmost flag lowered by ExternalLinks once the settings window closes or focus returns after
//     having left (K3 follow-up). Rule lives in Layout/ExternalLinkTopmostRule; installed per main scene by UiRuntimeBootstrap.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Layout;
using OpenMascotAI.Windows.Display;
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>외부 링크 최상위 가드 — 상태는 씬 수명(씬을 다시 읽으면 새 TransparentApp과 함께 새로 시작한다).</summary>
    public sealed class ExternalLinkTopmostGuard : MonoBehaviour
    {
        /// <summary>지금 메인 씬의 가드(없으면 null) — ExternalLinks가 링크를 열기 전에 부른다.</summary>
        public static ExternalLinkTopmostGuard Current { get; private set; }

        readonly ExternalLinkTopmostRule _rule = new ExternalLinkTopmostRule();
        TransparentApp _app;
        SettingController _settings;

        /// <summary>창 래퍼와 설정창을 잇는다 — 설정창 닫기(SettingsClosing)를 되돌림 신호로 받는다.</summary>
        public void Bind(TransparentApp app, SettingController settings)
        {
            _app = app;
            if (_settings != null) _settings.SettingsClosing -= OnSettingsClosing;
            _settings = settings;
            if (_settings != null) _settings.SettingsClosing += OnSettingsClosing;
        }

        /// <summary>이 씬의 가드로 등록한다.</summary>
        void Awake() => Current = this;

        /// <summary>등록·구독을 푼다(씬 재로드 때 옛 설정창을 붙잡지 않게).</summary>
        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_settings != null) _settings.SettingsClosing -= OnSettingsClosing;
        }

        /// <summary>외부 링크를 열기 직전 — 최상위를 내린다.</summary>
        public void OnLinkOpened()
        {
            if (_rule.OnLinkOpened()) Apply("외부 링크 열기 — 최상위 내림");   // loc-ignore 진단 로그
        }

        /// <summary>앱 포커스 변화 — 다른 창으로 갔다가 돌아오면 최상위를 되돌린다.</summary>
        void OnApplicationFocus(bool focus)
        {
            if (_rule.OnFocusChanged(focus)) Apply("포커스 복귀 — 최상위 되돌림");   // loc-ignore 진단 로그
        }

        /// <summary>설정창이 닫힐 때 — 최상위를 되돌린다.</summary>
        void OnSettingsClosing()
        {
            if (_rule.OnSettingsClosed()) Apply("설정창 닫힘 — 최상위 되돌림");   // loc-ignore 진단 로그
        }

        /// <summary>판정을 창에 적용한다 — Topmost를 바꾸고 SetWindows로 Z순서·투과 스타일을 다시 맞춘다(인트로 ApplyTopmost와 같다).</summary>
        void Apply(string why)
        {
            if (_app == null) return;
            _app.Topmost = _rule.Topmost;
            _app.SetWindows();
            DebugLog.Verbose("[ExternalLinks] " + why);
        }
    }
}
