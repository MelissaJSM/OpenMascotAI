// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/CharacterServerHint.cs
// 캐릭터 탭 맨 위 안내 줄(스펙 2026-10-16 character-app-ui §3-1, 캐릭터 앱 C4a — 공통 설계 §3 "캐릭터가 누구인지는 서버에 둔다") — 서버가 이 컴퓨터면
// "이름·성격·목소리는 서버에서 정해요." + [관리 패널 열기](창 제목 → 포트 → 브라우저, Server/ControlPanelFinder — 아무것도 실행하지 않는다), 다른 PC면 버튼 없이
// "… 서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."(문구는 Intro/Model/ServerCauseModel). [관리 패널 열기]가 창도 포트도 찾지 못하면 그 아래
// "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗](설명서 getting-started/install-server) — 서버 연결 탭 상태 카드(ServerStatusExtras)와 같은 말·같은 서비스
// (찾기·열기 서비스의 세 번째 쓰는 곳 — 버튼은 열기 표시 ControlPanelFinder.Opening만 보고 막는다, C3 검토 후속 I1). 꺼져 있음 줄은 페이지를 다시 열거나
// 붙거나 다른 PC로 바뀌면 접는다(C3 검토 후속 M5와 같은 규칙).
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해(ServerStatusExtras.CloneRow) 캐릭터 페이지 Content 맨 위에 둔다 — 카드가 아니다(이름 앞붙이
// SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 어느 보기에서나 보이는 기본 줄). 관리 패널 찾기는 버튼을 눌렀을 때만
// 한다(스펙 §8-4 '늘 돌지 않는다'). 글은 캐릭터 페이지가 보이는 동안 0.5초마다 서버 주소(이 컴퓨터·다른 PC)를 따라간다. 보이고 숨기는 것은 SetActive만.
// 부르는 곳: UiRuntimeBootstrap.Install(서버 연결 탭 덧붙임 뒤).
// EN: Top-of-tab hint on the Character tab — the name, personality and voice are set on the server; on this computer an [Open
//     control panel] button (window → port → browser, never launches anything), for a remote server a hint naming that PC.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>캐릭터 탭 맨 위 '서버에서 정해요' 안내 줄과 관리 패널이 꺼져 있다는 줄 — 캐릭터 페이지 오브젝트에 붙는다.</summary>
    public sealed class CharacterServerHint : MonoBehaviour
    {
        /// <summary>안내 줄 이름(캐릭터 페이지 Content의 직계 자식 — 카드가 아니다).</summary>
        public const string RowName = SettingLevels.RuntimeRowPrefix + "ServerHint";
        /// <summary>관리 패널이 꺼져 있다는 줄 이름(안내 줄 바로 아래, 처음엔 숨김).</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "ServerHintNote";

        const float RefreshInterval = 0.5f;   // 글을 서버 주소에 맞추는 간격(초)

        ServerClient _server;
        TMP_Text _text;
        Button _open;
        RectTransform _noteRow;
        float _next;

        /// <summary>
        /// 캐릭터 페이지 Content 맨 위에 줄 둘을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). Content·자비스 RowTemplate·ServerClient 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static CharacterServerHint Install(RectTransform settingRt, ServerClient server)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Menu") : null;
            var content = page != null ? page.Find("Viewport/Content") : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (content == null || template == null || server == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 안내 줄 생략 — Content " + (content != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", ServerClient " + (server != null));
                return null;
            }
            if (!page.TryGetComponent(out CharacterServerHint hint)) hint = page.gameObject.AddComponent<CharacterServerHint>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            return hint.Build(content, template, server) ? hint : null;
        }

        /// <summary>안내 줄(맨 위) → 꺼져 있음 줄(그 아래, 숨김). 템플릿 결손이면 false.</summary>
        bool Build(Transform content, RectTransform template, ServerClient server)
        {
            _server = server;
            ServerStatusExtras.CloneRow(content, template, RowName, 0, out _text, out _open);
            _noteRow = ServerStatusExtras.CloneRow(content, template, NoteRowName, 1, out var noteText, out var guideButton);
            if (_text == null || _open == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 안내 줄 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            ServerStatusExtras.SetButtonLabel(_open, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _open.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            ServerStatusExtras.SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
            guideButton.onClick.AddListener(() => ExternalLinks.OpenUrl(GuideSource.DocPageUrl(ServerCauseModel.LinkPage(CauseLink.InstallServer), Loc.Language)));
            _noteRow.gameObject.SetActive(false);
            Refresh();
            Debug.Log("[SettingsView] 캐릭터 탭 안내 줄 설치(" + RowName + ")");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞추고, 지난번의 꺼져 있음 줄은 접는다(다시 누르면 다시 찾는다).</summary>
        void OnEnable()
        {
            _next = 0f;
            if (_noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
        }

        /// <summary>캐릭터 페이지가 보이는 동안 RefreshInterval마다 글을 서버 주소에 맞춘다(설정 창에서 서버 주소를 바꾼 뒤에도 따라간다).</summary>
        void Update()
        {
            if (_server == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>이 컴퓨터 — 안내 글 + [관리 패널 열기], 다른 PC — 안내 + 그 PC의 관리 패널 글(버튼·꺼져 있음 줄 없음).</summary>
        void Refresh()
        {
            bool local = _server.IsLocalServer;
            string text = local ? ServerCauseModel.CharacterTabHint : ServerCauseModel.CharacterTabRemoteHint(_server.ConnectedHost);
            if (_text != null && _text.text != text) _text.text = text;
            if (_open != null && _open.gameObject.activeSelf != local) _open.gameObject.SetActive(local);
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다
        }

        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;   // 배경 찾기 중에도 받는다 — 열기가 그 찾기를 기다린다
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
        }
    }
}
