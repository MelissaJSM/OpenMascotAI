// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/ServerStatusExtras.cs
// 서버 연결 탭 상태 카드의 덧붙임 줄(스펙 2026-10-16 character-app-ui §3-5·§8-4·§8-6, 캐릭터 앱 C3) — 상태 줄("연결 끊김 — {원인}" 등, ServerClient가 쓴다) 바로 아래에:
// ① 관리 패널 줄 — 서버가 이 컴퓨터면 "서버 켜기·끄기와 서버 설정은 관리 패널에서 해요." + [관리 패널 열기](창 제목 → 포트 → 브라우저, Server/ControlPanelFinder —
//    아무것도 실행하지 않는다), 다른 PC면 버튼 대신 "서버 PC({주소})의 관리 패널에서 바꿀 수 있어요."(공통 §3).
// ② [관리 패널 열기]가 창도 포트도 찾지 못하면 "관리 패널이 꺼져 있어요. …" + [켜는 방법 보기 ↗](설명서 getting-started/install-server).
// ③ '▸ 자세히'(DetailToggle) — 끊겼을 때 시도한 주소·결과·원문·관리 패널을 찾은 결과, [서버 다시 시작]이 실패했을 때 응답 코드(ServerClient.StatusDetail).
// 컴포넌트는 서버 연결 페이지(ContentArea/Monitoring)에 붙어 그 페이지가 보이는 동안만 돈다: 0.5초마다 줄을 맞추고, 이 컴퓨터이고 끊겨 있으면 5초마다 관리 패널을
// 찾아 ServerClient.NotePanelFinding으로 넘긴다(상태 줄·상태등 풍선의 원인이 L2~L5로 바뀐다 — 늘 돌지 않는다, 스펙 §8-4). 페이지가 닫히면 그 결과를 버린다
// (ServerClient.ForgetPanelFinding — 닫힌 동안은 낡는다). '꺼져 있음' 줄은 페이지를 다시 열 때·붙었을 때·배경 찾기가 관리 패널을 찾았을 때 접는다(C3 검토 후속 M2·M5).
// 줄은 자비스 탭의 비활성 RowTemplate(라벨 + 버튼)을 복제해 상태 카드(StatusCard) 안 상태 줄 바로 아래에 둔다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커
// 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖, 카드의 기본 단계를 따른다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(숨긴 값 알림 뒤).
// EN: Extra rows under the Server connection tab status line — a control-panel row (open button on this computer, a hint for a remote
//     server), a not-running note with the manual link and a Details fold. While the page is visible it refreshes, and when the
//     server is local and disconnected it looks for the panel every 5 s and hands the finding to ServerClient.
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
    /// <summary>서버 연결 탭 상태 카드의 관리 패널 줄·꺼져 있음 줄·'▸ 자세히' — 서버 연결 페이지 오브젝트에 붙는다.</summary>
    public sealed class ServerStatusExtras : MonoBehaviour
    {
        /// <summary>관리 패널 줄 오브젝트 이름(상태 카드 직계 자식 — 런타임 예약 앞붙이).</summary>
        public const string PanelRowName = SettingLevels.RuntimeRowPrefix + "PanelOpen";
        /// <summary>관리 패널이 꺼져 있다는 줄 이름.</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "PanelNote";
        /// <summary>'▸ 자세히' 오브젝트 이름.</summary>
        public const string DetailName = SettingLevels.RuntimeRowPrefix + "StatusDetail";

        const string StatusRowName = "Status";   // 상태 카드의 상태 줄(서버 상태 · 값)
        const float RefreshInterval = 0.5f;      // 줄을 맞추는 간격(초)
        const float RowHeight = 44f;             // 덧붙임 줄 높이(px) — 글이 두 줄까지

        ServerClient _server;
        RectTransform _noteRow;
        TMP_Text _panelText;
        Button _openButton;
        DetailToggle _detail;
        string _shownDetail;
        float _nextRefresh, _nextLookup;

        /// <summary>
        /// 서버 연결 페이지의 상태 카드에 줄을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). 카드·상태 줄·자비스 RowTemplate·ServerClient 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static ServerStatusExtras Install(RectTransform settingRt, ServerClient server)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var card = page != null ? page.Find("Viewport/Content/StatusCard") : null;
            var status = card != null ? card.Find(StatusRowName) : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (status == null || template == null || server == null)
            {
                Debug.LogWarning("[SettingsView] 서버 연결 탭 상태 카드 덧붙임 생략 — 상태 줄 " + (status != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", ServerClient " + (server != null));
                return null;
            }
            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11)
            if (!page.TryGetComponent(out ServerStatusExtras extras)) extras = page.gameObject.AddComponent<ServerStatusExtras>();
            return extras.Build(card, status, template, server) ? extras : null;
        }

        /// <summary>줄 셋을 상태 줄 바로 아래에 둔다(관리 패널 줄 → 꺼져 있음 줄(처음엔 숨김) → '▸ 자세히'). 템플릿 결손이면 false.</summary>
        bool Build(Transform card, Transform status, RectTransform template, ServerClient server)
        {
            _server = server;
            int at = status.GetSiblingIndex() + 1;
            var panelRow = CloneRow(card, template, PanelRowName, at, out _panelText, out _openButton);
            _noteRow = CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var guideButton);
            if (_panelText == null || _openButton == null || noteText == null || guideButton == null)
            {
                Debug.LogWarning("[SettingsView] 서버 연결 탭 상태 카드 덧붙임 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            SetButtonLabel(_openButton, ServerCauseModel.ActionLabel(CauseAction.OpenPanel));
            _openButton.onClick.AddListener(OnOpenPanel);
            noteText.text = ServerCauseModel.PanelNotRunning;
            SetButtonLabel(guideButton, ServerCauseModel.LinkLabel(CauseLink.InstallServer));
            guideButton.onClick.AddListener(() => ExternalLinks.OpenUrl(GuideSource.DocPageUrl(ServerCauseModel.LinkPage(CauseLink.InstallServer), Loc.Language)));
            _noteRow.gameObject.SetActive(false);
            var fontSource = status.GetComponentInChildren<TMP_Text>(true);
            var existing = card.Find(DetailName);
            _detail = existing != null ? existing.GetComponent<DetailToggle>() : DetailToggle.Create(card, fontSource, DetailName);
            if (_detail != null) _detail.transform.SetSiblingIndex(_noteRow.GetSiblingIndex() + 1);
            _shownDetail = null;
            Refresh();
            Debug.Log("[SettingsView] 서버 연결 탭 상태 카드 — 관리 패널 줄·'▸ 자세히' 설치(" + panelRow.name + ")");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞추고 바로 찾는다 — 지난번의 '꺼져 있음' 줄은 접는다(다시 누르면 다시 찾는다 — C3 검토 후속 M5).</summary>
        void OnEnable()
        {
            _nextRefresh = 0f;
            _nextLookup = 0f;
            if (_noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);
        }

        /// <summary>페이지가 닫히면 이 탭이 찾은 관리 패널 결과를 버린다 — 닫혀 있는 동안은 찾지 않아 낡는다(C3 검토 후속 M2, ServerClient.ForgetPanelFinding).</summary>
        void OnDisable()
        {
            if (_server != null) _server.ForgetPanelFinding();
        }

        /// <summary>
        /// 페이지가 보이는 동안 — RefreshInterval마다 줄을 맞추고, 이 컴퓨터이고 끊겨 있으면 PanelRecheckSec마다 관리 패널을 찾는다(한 번에 하나 — ControlPanelFinder.Busy).
        /// </summary>
        void Update()
        {
            if (_server == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + RefreshInterval;
                Refresh();
            }
            if (now >= _nextLookup && _server.IsLocalServer && !_server.IsConnected && !ControlPanelFinder.Busy)
            {
                _nextLookup = now + IntroFlowModel.PanelRecheckSec;
                StartCoroutine(ControlPanelFinder.Locate(r =>
                {
                    if (_server != null) _server.NotePanelFinding(r.Finding, r.Url);
                    if (r.Url != null && _noteRow != null) _noteRow.gameObject.SetActive(false);   // 관리 패널이 켜졌다 — '꺼져 있음' 줄을 접는다(M5)
                }));
            }
        }

        /// <summary>관리 패널 줄(이 컴퓨터 — 안내 + 버튼, 다른 PC — 그 PC의 관리 패널 안내)과 '▸ 자세히' 원문을 지금 상태로.</summary>
        void Refresh()
        {
            bool local = _server.IsLocalServer;
            string text = local ? ServerCauseModel.LocalPanelHint : ServerCauseModel.RemotePanelHint(_server.ConnectedHost);
            if (_panelText != null && _panelText.text != text) _panelText.text = text;
            if (_openButton != null && _openButton.gameObject.activeSelf != local) _openButton.gameObject.SetActive(local);
            if ((!local || _server.IsConnected) && _noteRow != null && _noteRow.gameObject.activeSelf) _noteRow.gameObject.SetActive(false);   // 다른 PC거나 붙었다(M5)
            var detail = _server.StatusDetail;
            if (_detail != null && detail != _shownDetail)
            {
                _shownDetail = detail;
                _detail.SetDetail(detail);
            }
        }

        /// <summary>[관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다). 창도 포트도 없으면 꺼져 있음 줄을 보인다.</summary>
        void OnOpenPanel()
        {
            // 배경 찾기(5초 간격) 중에 눌러도 받는다 — 열기가 그 찾기를 기다린다(C3 검토 후속 I1). 막는 것은 열기 중일 때뿐
            if (ControlPanelFinder.Opening || !isActiveAndEnabled) return;
            StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, outcome =>
            {
                if (_noteRow != null) _noteRow.gameObject.SetActive(outcome == PanelOpenOutcome.NotRunning);
            }));
        }

        /// <summary>
        /// RowTemplate을 복제한 줄(이미 있으면 그 줄) — 높이 RowHeight, 라벨은 회색 보조 글·두 줄까지, 템플릿에 남은 영속 호출은 버린다. 캐릭터 탭 안내 줄·그래픽 탭 '직접 설정'
        /// 안내 줄(CharacterServerHint·GraphicsCustomNotes — 캐릭터 앱 C4a)도 같은 모양으로 쓴다.
        /// </summary>
        internal static RectTransform CloneRow(Transform card, RectTransform template, string name, int index, out TMP_Text label, out Button button)
        {
            var existing = card.Find(name) as RectTransform;
            var row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, card, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            row.name = name;
            row.SetSiblingIndex(Mathf.Min(index, card.childCount - 1));
            if (!row.TryGetComponent(out LayoutElement le)) le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            label = row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (label != null)
            {
                // 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이 들어가지 못하고 첫 줄 끝에서 말줄임이 됐다(2026-10-17 실빌드 캡처 — 캐릭터 탭
                // 안내 줄의 다른 PC 두 문장·그래픽 탭 '직접 설정' 안내) — 라벨을 줄 높이(RowHeight)만큼 위아래로 늘린다(가로 자리·버튼 몫은 그대로)
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(lrt.anchorMin.x, 0f);
                lrt.anchorMax = new Vector2(lrt.anchorMax.x, 1f);
                lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 0f);
                lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, 0f);
                label.color = UiTheme.TextSecondary;
                label.fontSize = UiTheme.FontMedium;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.raycastTarget = false;
            }
            button = row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (button != null) button.onClick = new Button.ButtonClickedEvent();
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            return row;
        }

        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel 등).</summary>
        internal static void SetButtonLabel(Button button, string text)
        {
            var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return;
            t.text = text;
            t.color = UiTheme.TextPrimary;
        }
    }
}
