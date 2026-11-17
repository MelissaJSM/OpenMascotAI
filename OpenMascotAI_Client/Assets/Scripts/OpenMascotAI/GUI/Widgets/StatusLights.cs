// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/StatusLights.cs
// 상태등 5개(리얼톡·음성 감지·생각·서버·자비스)의 색을 매 프레임 상태 출처(RuntimeState·ServerClient·설정)에서
// 읽어 칠하는 단일 주인. 배치는 StatusDock, 색 표는 Layout/StatusLightPalette, VAD 판정은 Layout/VadLightRule(순수).
// 서버 등은 연결 중(주황)·연결됨·끊김(빨강)을 Layout/ServerLightRule로 가른다(C6). 마우스를 등 위에 잠깐 올리면 "서버: 연결 끊김" 같은
// 라벨(Layout/StatusLightLabels, 지연은 Layout/HoverDelay)을 등 바로 위에 띄운다 — 커서 위치만 읽고(새 레이캐스트 대상 없음) SetActive로만 켜고 끈다.
// 서버 등 라벨에는 끊긴 원인 한 줄(ServerClient.CauseLine — "서버: 연결 끊김 — 서버가 꺼져 있어요", 캐릭터 앱 C3)과 목소리 끄기(F10)·외부 전송(F5)·
// 단축키 등록 실패(F8/C9) 줄이, 리얼톡 등 라벨에는 방해 금지 줄(F13)이 붙고,
// 서버가 API 모드면 등 줄 옆에 작은 "외부 전송" 표시를 같은 규칙(레이캐스트 없음)으로 띄운다.
// Image 참조 5개는 StatusLightsBaker가 씬에 굽는다.
// EN: Sole writer of the five status-light colors; polls state sources in LateUpdate and repaints only lights whose color
//     changed. The server light tells connecting/connected/disconnected apart (C6) and a hover label names each light's state.
//     Placement is StatusDock's job; palette and rules live in Layout.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 작업표시줄 위 상태등의 **색**을 한 곳에서 갱신한다(배치는 StatusDock).
    ///
    /// 예전에는 표시등마다 주인이 달랐다 — 리얼톡은 SettingController, 음성 감지는
    /// MicrophoneRecord, 생각 모드는 ToggleManager, 서버는 ServerClient가 각자
    /// 스프라이트를 갈아끼웠다. 상태를 바꾸는 코드마다 표시등 갱신을 잊지 않아야 했고,
    /// 모드를 하나 더 넣으려면 또 다른 주인을 찾아야 했다.
    ///
    /// 이제 아이콘은 기능마다 하나(StatusIconBaker)이고 상태는 색으로만 구분하므로
    /// (StatusLightPalette), 상태 **출처를 읽어 색을 쓰는** 일만 남는다. 그건 여기 한 곳이면
    /// 충분하고, 모드가 늘면 필드 하나와 줄 하나를 더한다.
    ///
    /// 값이 바뀐 표시등만 다시 칠한다 — 매 프레임 Image.color를 쓰면 캔버스가 다시 그려진다.
    ///
    /// 호버 라벨(C6): 색만으로는 아이콘 뜻을 알 수 없었다. 등 위에 커서가 머물면 라벨 카드를 등 위에 띄운다.
    /// 투명 창 규칙 — 라벨 그래픽은 raycastTarget을 끄고(클릭 투과가 깨지지 않게, 등 자체는 원래 클릭스루 등록 대상이라 그대로),
    /// 알파 0 프레임을 그리지 않게 페이드 없이 SetActive로만 켜고 끈다. 판정은 커서 위치 폴링(Legacy Input — 투과 중에도 갱신)이다.
    /// </summary>
    public class StatusLights : MonoBehaviour
    {
        /// <summary>표시등 Image 5개(StatusLightsBaker가 배선). 하나라도 null이면 그 등만 건너뛴다.</summary>
        public Image RealTalk, Vad, Think, Server, Jarvis;

        StreamingSampleMic _mic;
        ServerClient _server;
        OpenMascotAI.GUI.SettingsUi.SettingController _settings;   // 창(설정·대화 기록) 때문에 마이크·리얼톡을 쉬는 중인지 묻는다(K-11)
        bool _windowPaused, _micHeld;             // 이번 프레임 — 창 때문에 쉬는 중 / 그 창이 닫히면 마이크가 다시 켜진다
        Color _lastReal, _lastVad, _lastThink, _lastServer, _lastJarvis;   // 마지막으로 칠한 색 — 같으면 대입을 건너뛴다

        // ── 호버 라벨(C6) ────────────────────────────────────────────────────
        /// <summary>라벨 카드와 등 사이 간격(px).</summary>
        const float TooltipGap = 6f;
        /// <summary>라벨 카드 안쪽 여백(px, 좌우·상하).</summary>
        const float TooltipPadX = 10f, TooltipPadY = 5f;
        /// <summary>런타임 라벨 오브젝트 이름.</summary>
        const string TooltipName = "StatusLightTooltip";

        readonly HoverDelay _hover = new HoverDelay();
        readonly Image[] _order = new Image[6];   // 커서 판정 순서(배치 순서와 같다) — [5]는 "외부 전송" 표시(떠 있을 때만)
        // 이번 프레임의 등별 상태 — 라벨 문구는 띄울 등 하나만 그때 만든다(커서가 등 위에 없으면 문구 조회 없음)
        bool _realOn, _thinkOn, _jarvisOn, _quietOn;
        VadLightReason _vadReason;
        ServerLink _serverLink;
        OutboundStatus _outbound;                 // 서버가 알려 준 외부 전송 상태(F5) — "외부 전송" 표시
        string _outboundLine = "";                // 그 라벨 줄(ServerClient가 바뀔 때만 만든다)
        string _causeLine = "";                   // 끊긴 원인 한 줄(ServerClient가 바뀔 때만 만든다 — 캐릭터 앱 C3)
        // 서버 등 라벨 캐시 — 커서가 머무는 동안 매 프레임 문자열을 이어 붙이지 않게 입력(연결·목소리 끄기·외부 전송 줄·원인 줄)이 바뀔 때만 다시 만든다.
        string _serverLabel;
        ServerLink _serverLabelLink;
        bool _serverLabelQuiet;
        string _serverLabelLine;
        string _serverLabelCause;
        int _serverLabelRetry;
        int _retryIn;                             // 잠시 막힘(429) 뒤 다시 시도하기까지 남은 초(서버 등 라벨, K8 검토 4) — 그 밖에는 0

        // ── "외부 전송" 표시(F5) ─────────────────────────────────────────────
        /// <summary>표시 오브젝트 이름(런타임 생성).</summary>
        const string BadgeName = "OutboundBadge";
        /// <summary>등 줄과 표시 사이 간격(px).</summary>
        const float BadgeGap = 6f;
        /// <summary>표시 안쪽 여백(px, 좌우·상하).</summary>
        const float BadgePadX = 8f, BadgePadY = 3f;
        RectTransform _badgeRt;                   // 표시(없으면 처음 띄울 때 만든다)
        Image _badgeImage;
        TMP_Text _badgeText;
        bool _badgeBuildFailed;                   // 폰트를 못 찾아 만들 수 없었다 — 다시 시도하지 않는다
        Vector2 _badgeAnchor = new Vector2(float.NaN, float.NaN);   // 마지막으로 맞춘 기준점(등 줄 끝) — 같으면 다시 놓지 않는다
        RectTransform _tipRt;                     // 라벨 카드(없으면 처음 띄울 때 만든다)
        TMP_Text _tipText;
        int _tipShownIndex = -1;                  // 지금 띄운 등 번호(-1 = 숨김)
        bool _tipBuildFailed;                     // 폰트·캔버스를 못 찾아 만들 수 없었다 — 다시 시도하지 않는다
        static readonly Vector3[] s_corners = new Vector3[4];   // GetWorldCorners 재사용 버퍼(메인 스레드 전용)

        /// <summary>첫 프레임 전에 상태 출처(마이크·서버 클라이언트)를 GameManager에서 찾아 둔다.</summary>
        void Start() => Rebind();

        /// <summary>상태 출처를 다시 찾는다(캐릭터 교체·재기동 등으로 참조가 바뀔 수 있다).</summary>
        public void Rebind()
        {
            var gm = GameManager.Instance;
            _mic = gm != null ? gm.StreamingSampleMic : null;
            _server = gm != null ? gm.ServerClient : null;
            _settings = gm != null ? gm.SettingController : null;
        }

        /// <summary>다섯 출처를 읽어 각 등의 상태를 정하고 Paint에 넘긴다 — 상태 변경 코드는 표시등을 몰라도 된다. 이어서 호버 라벨을 갱신한다.</summary>
        void LateUpdate()
        {
            _realOn = RS.IsRealTalk;
            _thinkOn = RS.IsThink;
            _jarvisOn = S.Current != null && S.Current.jarvis.enabled;
            _vadReason = VadReason();
            _serverLink = _server != null ? _server.Link : ServerLink.Connecting;
            _quietOn = S.Current != null && S.Current.misc.quietMode;
            _outbound = _server != null ? _server.Outbound : OutboundStatus.Unknown;
            _outboundLine = _server != null ? _server.OutboundLightLine : "";
            _causeLine = _server != null ? _server.CauseLine : "";
            _retryIn = _serverLink == ServerLink.AccessThrottled && _server != null ? _server.AccessRetryInSec : 0;
            _windowPaused = _settings != null && _settings.VoicePausedForWindow;
            _micHeld = _settings != null && _settings.MicHeldForWindow;

            Paint(RealTalk, ref _lastReal, _realOn ? StatusLightState.On : StatusLightState.Off);
            Paint(Vad, ref _lastVad, VadLightRule.Light(_vadReason));
            Paint(Think, ref _lastThink, _thinkOn ? StatusLightState.On : StatusLightState.Off);
            Paint(Server, ref _lastServer, ServerLightRule.Light(_serverLink));
            Paint(Jarvis, ref _lastJarvis, _jarvisOn ? StatusLightState.On : StatusLightState.Off);

            UpdateBadge();
            _order[0] = RealTalk; _order[1] = Vad; _order[2] = Think; _order[3] = Server; _order[4] = Jarvis;
            _order[5] = _badgeRt != null && _badgeRt.gameObject.activeSelf ? _badgeImage : null;
            UpdateTooltip();
        }

        /// <summary>등 번호(배치 순서)의 호버 라벨 — 이번 프레임 상태로 만든다. 리얼톡 등은 방해 금지 줄(F13), 서버 등은 목소리 끄기·외부 전송·단축키 실패 줄을
        /// 덧붙인다(F10·F5·F8/C9).</summary>
        string LabelFor(int index) => index switch
        {
            0 => RealTalkLabel(),
            // 창을 열어 마이크를 멈춰 둔 동안은 그냥 '꺼짐'이 아니라 왜 쉬는지 — 창을 닫으면 다시 켜진다(K-11)
            1 => _micHeld && _vadReason == VadLightReason.Off ? StatusLightLabels.MicPausedForWindow : StatusLightLabels.Vad(_vadReason),
            2 => StatusLightLabels.Think(_thinkOn),
            3 => ServerLabel(),
            4 => StatusLightLabels.Jarvis(_jarvisOn),
            _ => _outboundLine,
        };

        // 리얼톡 등 라벨 캐시 — 커서가 머무는 동안 방해 금지 판정(1초 묶음)·남은 분이 같으면 지난 문자열을 그대로 쓴다.
        string _realLabel;
        bool _realLabelOn;
        OpenMascotAI.Notifications.DndReason _realLabelDnd;
        int _realLabelSnooze = -1;
        bool _realLabelPaused;

        /// <summary>리얼톡 등 라벨 — 켜짐/꺼짐 + 먼저 말 걸기를 쉬는 까닭(방해 금지, F13 — 판정은 Windows.Watchers.DoNotDisturbGate.Cached). 커서가 등 위에 있을 때만 불린다.</summary>
        string RealTalkLabel()
        {
            var dnd = OpenMascotAI.Windows.Watchers.DoNotDisturbGate.Cached();
            int snooze = dnd == OpenMascotAI.Notifications.DndReason.Snoozed ? OpenMascotAI.Windows.Watchers.DoNotDisturbGate.SnoozeRemainingMinutes() : 0;
            if (_realLabel == null || _realLabelOn != _realOn || _realLabelDnd != dnd || _realLabelSnooze != snooze || _realLabelPaused != _windowPaused)
            {
                _realLabelOn = _realOn;
                _realLabelDnd = dnd;
                _realLabelSnooze = snooze;
                _realLabelPaused = _windowPaused;
                // 창(설정·대화 기록)이 열려 있는 동안은 켜져 있어도 화면을 보지 않는다 — 그 줄을 덧붙인다(K-11)
                _realLabel = StatusLightLabels.RealTalkDetail(_realOn, StatusLightLabels.DndLine(
                    dnd == OpenMascotAI.Notifications.DndReason.Snoozed, snooze,
                    dnd == OpenMascotAI.Notifications.DndReason.QuietHours, dnd == OpenMascotAI.Notifications.DndReason.BusyApp), _windowPaused);
            }
            return _realLabel;
        }

        int _serverLabelHotkeyFails = -1;   // 서버 등 라벨을 만든 때의 단축키 등록 실패 수

        /// <summary>서버 등 라벨 — 연결 상태(잠시 막힘이면 남은 초, 끊겼으면 원인 한 줄) + 목소리 끄기·외부 전송·단축키 실패 줄(StatusLightLabels.ServerDetail).
        /// 입력이 같으면 지난 문자열을 그대로 쓴다.</summary>
        string ServerLabel()
        {
            int hotkeyFails = OpenMascotAI.Capture.GlobalHotkey.FailedCount;
            if (_serverLabel == null || _serverLabelLink != _serverLink || _serverLabelQuiet != _quietOn
                || !ReferenceEquals(_serverLabelLine, _outboundLine) || !ReferenceEquals(_serverLabelCause, _causeLine)
                || _serverLabelRetry != _retryIn || _serverLabelHotkeyFails != hotkeyFails)
            {
                _serverLabelLink = _serverLink;
                _serverLabelQuiet = _quietOn;
                _serverLabelLine = _outboundLine;
                _serverLabelCause = _causeLine;
                _serverLabelRetry = _retryIn;
                _serverLabelHotkeyFails = hotkeyFails;
                _serverLabel = StatusLightLabels.ServerDetail(_serverLink, _quietOn, _outboundLine, _retryIn, StatusLightLabels.HotkeyFailLine(hotkeyFails), _causeLine);
                // 붙지 못한 동안은 고치는 곳으로 가는 길 한 줄(CU-05 — 그동안 메뉴의 '설정'은 서버 연결 탭을 바로 연다)
                var fixHint = StatusLightLabels.ServerFixHint(_serverLink);
                if (fixHint.Length > 0) _serverLabel += "\n" + fixHint;
            }
            return _serverLabel;
        }

        /// <summary>
        /// "외부 전송" 표시(F5) — 서버가 연결돼 있고 API 모드일 때만 상태등 줄 옆(도킹 반대쪽 끝, 세로 가운데)에 띄운다. 구 서버(모름)·로컬 모드는 숨긴다.
        /// 투명 창 규칙: 레이캐스트 대상이 없고(클릭이 바탕화면으로 그대로 통과) 알파 0 프레임 없이 SetActive로만 켜고 끈다. 등 줄이 움직였을 때만 다시 놓는다.
        /// </summary>
        void UpdateBadge()
        {
            bool show = _serverLink == ServerLink.Connected && _outbound.ShowsBadge && Server != null && Server.isActiveAndEnabled;
            if (!show)
            {
                if (_badgeRt != null && _badgeRt.gameObject.activeSelf) _badgeRt.gameObject.SetActive(false);
                return;
            }
            if (!EnsureBadge()) return;
            bool left = S.Current == null || S.Current.misc.statusDockLeft;
            // 등 줄의 바깥 끝 대신 안쪽 끝 — 도킹이 왼쪽이면 줄 오른쪽 끝 뒤에, 오른쪽이면 줄 왼쪽 끝 앞에 둔다(화면 가장자리로 밀려나지 않게).
            float edge = left ? float.MinValue : float.MaxValue, midY = 0f;
            int counted = 0;
            for (int i = 0; i < 5; i++)
            {
                var img = i switch { 0 => RealTalk, 1 => Vad, 2 => Think, 3 => Server, _ => Jarvis };
                if (img == null || !img.isActiveAndEnabled) continue;
                img.rectTransform.GetWorldCorners(s_corners);
                edge = left ? Mathf.Max(edge, s_corners[2].x) : Mathf.Min(edge, s_corners[0].x);
                midY += (s_corners[0].y + s_corners[2].y) * 0.5f;
                counted++;
            }
            if (counted == 0) return;
            midY /= counted;
            var anchor = new Vector2(left ? edge + BadgeGap : edge - BadgeGap, midY);
            if (!_badgeRt.gameObject.activeSelf) { _badgeRt.gameObject.SetActive(true); _badgeAnchor = new Vector2(float.NaN, float.NaN); }
            if (anchor == _badgeAnchor) return;
            _badgeAnchor = anchor;
            var pref = _badgeText.GetPreferredValues(_badgeText.text);
            _badgeRt.sizeDelta = new Vector2(Mathf.Ceil(pref.x) + BadgePadX * 2f, Mathf.Ceil(pref.y) + BadgePadY * 2f);
            _badgeRt.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            _badgeRt.position = new Vector3(anchor.x, anchor.y, 0f);
        }

        /// <summary>
        /// "외부 전송" 표시를 처음 쓸 때 만든다 — 상태등 패널(StatusPanel)의 자식(호버 라벨 카드보다 앞), 경고색 22% 알약 + 경고색 글자(FontSmall).
        /// 레이캐스트 대상은 하나도 없다. 한글 폰트는 캔버스 안 기존 라벨에서 빌린다. 못 만들면 false(다시 시도하지 않는다).
        /// </summary>
        bool EnsureBadge()
        {
            if (_badgeRt != null) return true;
            if (_badgeBuildFailed) return false;
            var font = FindCanvasFont();
            if (font == null) { _badgeBuildFailed = true; return false; }

            var go = new GameObject(BadgeName, typeof(RectTransform));
            go.SetActive(false);   // 자리·크기를 맞춘 뒤 켠다
            _badgeRt = (RectTransform)go.transform;
            _badgeRt.SetParent(transform, false);
            if (_tipRt != null) _badgeRt.SetSiblingIndex(_tipRt.GetSiblingIndex());   // 호버 라벨 카드가 위에 그려지게
            _badgeRt.anchorMin = _badgeRt.anchorMax = Vector2.zero;
            _badgeRt.localScale = Vector3.one;

            _badgeImage = go.AddComponent<Image>();
            _badgeImage.sprite = UiSprites.RoundedControl;
            _badgeImage.type = Image.Type.Sliced;
            var tint = UiTheme.Warning;
            tint.a = 0.22f;
            _badgeImage.color = tint;
            _badgeImage.raycastTarget = false;

            var textGo = new GameObject("Label", typeof(RectTransform));
            var textRt = (RectTransform)textGo.transform;
            textRt.SetParent(_badgeRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(BadgePadX, BadgePadY);
            textRt.offsetMax = new Vector2(-BadgePadX, -BadgePadY);
            _badgeText = textGo.AddComponent<TextMeshProUGUI>();
            _badgeText.font = font;
            _badgeText.fontSize = UiTheme.FontSmall;
            _badgeText.color = UiTheme.Warning;
            _badgeText.alignment = TextAlignmentOptions.Center;
            _badgeText.textWrappingMode = TextWrappingModes.NoWrap;
            _badgeText.overflowMode = TextOverflowModes.Overflow;
            _badgeText.raycastTarget = false;
            _badgeText.text = OutboundStatus.BadgeText;
            return true;
        }

        /// <summary>캔버스 안 기존 라벨의 폰트(런타임 TMP 기본 폰트에는 한글이 없다). 없으면 null.</summary>
        TMP_FontAsset FindCanvasFont()
        {
            var canvas = GetComponentInParent<Canvas>();
            var fontRoot = canvas != null ? canvas.transform : transform.parent;
            if (fontRoot == null) return null;
            foreach (var t in fontRoot.GetComponentsInChildren<TMP_Text>(true))
                if (t.font != null) return t.font;
            return null;
        }

        /// <summary>음성 감지 사유 — 판정은 VadLightRule(순수)이 하고 여기는 상태 출처를 읽어 넘긴다. 마이크 장치 고장(끊김·열기 실패, D30)은 꺼져 있어도 빨강.</summary>
        VadLightReason VadReason()
            => VadLightRule.Reason(RS.IsExistedVad, _mic != null && _mic.IsRunning, RS.MicFault, RS.SpeakerError,
                                   RS.SpeakerRejectUntil, Time.realtimeSinceStartup);

        /// <summary>상태를 팔레트 색으로 바꿔 Image에 쓴다. 직전 색과 같으면 쓰지 않는다(캔버스 리빌드 방지).</summary>
        static void Paint(Image img, ref Color last, StatusLightState state)
        {
            if (img == null) return;
            var c = StatusLightPalette.For(state);
            if (c == last) return;   // 바뀐 것만 — 매 프레임 대입하면 캔버스가 계속 다시 그려진다
            img.color = c;
            last = c;
        }

        /// <summary>커서 아래 등을 찾아 HoverDelay에 넘기고, 띄울 등이 바뀌면 라벨 카드를 그 등 위로 옮긴다. 같은 등이면 문구만 맞춘다.</summary>
        void UpdateTooltip()
        {
            int hovered = -1;
            Vector2 mouse = Input.mousePosition;   // Legacy Input — 클릭 투과 중에도 커서 위치가 갱신된다(ClickThroughController와 같은 출처)
            for (int i = 0; i < _order.Length; i++)
            {
                var img = _order[i];
                if (img == null || !img.isActiveAndEnabled) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(img.rectTransform, mouse, null)) { hovered = i; break; }
            }
            int show = _hover.Update(hovered, Time.unscaledTime);
            if (show < 0)
            {
                if (_tipShownIndex >= 0 && _tipRt != null) _tipRt.gameObject.SetActive(false);
                _tipShownIndex = -1;
                return;
            }
            if (!EnsureTooltip()) return;
            // 켜고 나서 문구·자리를 맞춘다 — TMP 실측은 켜진(초기화된) 텍스트에서 해야 맞고, 같은 LateUpdate 안이라 빈 카드가 그려지는 프레임은 없다.
            if (!_tipRt.gameObject.activeSelf) { _tipRt.gameObject.SetActive(true); _tipShownIndex = -2; }
            var label = LabelFor(show);
            if (_tipText.text != label) { _tipText.text = label; _tipShownIndex = -2; }   // 문구가 바뀌면 크기·자리도 다시
            if (_tipShownIndex != show) PlaceTooltip(_order[show].rectTransform);
            _tipShownIndex = show;
        }

        /// <summary>라벨 카드를 등 바로 위에 둔다 — 상태등이 왼쪽에 도킹돼 있으면 등의 왼쪽 끝에, 오른쪽이면 오른쪽 끝에 맞춰 화면 밖으로 나가지 않게.
        /// 오버레이 캔버스(배율 1)라 world 좌표 = 화면 픽셀. 카드 크기는 문구 실측 + 여백.</summary>
        void PlaceTooltip(RectTransform light)
        {
            var pref = _tipText.GetPreferredValues(_tipText.text);
            _tipRt.sizeDelta = new Vector2(Mathf.Ceil(pref.x) + TooltipPadX * 2f, Mathf.Ceil(pref.y) + TooltipPadY * 2f);
            bool left = S.Current == null || S.Current.misc.statusDockLeft;
            light.GetWorldCorners(s_corners);   // 0 = 왼쪽 아래, 2 = 오른쪽 위
            _tipRt.pivot = new Vector2(left ? 0f : 1f, 0f);
            float x = left ? s_corners[0].x : s_corners[2].x;
            float y = s_corners[2].y + TooltipGap;
            // 화면 가장자리 클램프 — 카드가 등보다 넓어도 화면 안에 머문다
            float w = _tipRt.sizeDelta.x;
            if (left) x = Mathf.Min(x, Screen.width - w);
            else x = Mathf.Max(x, w);
            _tipRt.position = new Vector3(x, Mathf.Min(y, Screen.height - _tipRt.sizeDelta.y), 0f);
        }

        /// <summary>
        /// 라벨 카드를 처음 쓸 때 만든다 — 상태등 패널(StatusPanel)의 마지막 자식이라 등 위에 그리되, 패널이 캔버스 맨 앞 형제라 창·팝업·잠금보다는 아래다.
        /// 캔버스 형제 순서를 바꾸지 않는다(다른 코드가 TotalCanvas 형제 번호를 기억했다 되돌린다). 등 배치(StatusDock)는 설치 때 잡은 등 5개만 옮긴다.
        /// 배경은 다른 카드와 같은 라운드 스프라이트·Surface 색, 글자는 FontSmall·본문 색. 레이캐스트 대상은 하나도 없다(투명 창 클릭 통과 보존).
        /// 한글 폰트는 캔버스 안 기존 라벨에서 빌린다(런타임 TMP 기본 폰트에는 한글이 없다). 못 만들면 false(다시 시도하지 않는다).
        /// </summary>
        bool EnsureTooltip()
        {
            if (_tipRt != null) return true;
            if (_tipBuildFailed) return false;
            var canvas = GetComponentInParent<Canvas>();
            var fontRoot = canvas != null ? canvas.transform : transform.parent;
            TMP_FontAsset font = null;
            if (fontRoot != null)
                foreach (var t in fontRoot.GetComponentsInChildren<TMP_Text>(true))
                    if (t.font != null) { font = t.font; break; }
            if (font == null) { _tipBuildFailed = true; return false; }

            var go = new GameObject(TooltipName, typeof(RectTransform));
            go.SetActive(false);   // 자리·문구를 맞춘 뒤 켠다 — 빈 카드가 한 프레임도 그려지지 않게
            _tipRt = (RectTransform)go.transform;
            _tipRt.SetParent(transform, false);
            _tipRt.SetAsLastSibling();
            _tipRt.anchorMin = _tipRt.anchorMax = Vector2.zero;
            _tipRt.localScale = Vector3.one;

            var bg = go.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedControl;
            bg.type = Image.Type.Sliced;
            bg.color = UiTheme.Surface;
            bg.raycastTarget = false;

            var textGo = new GameObject("Label", typeof(RectTransform));
            var textRt = (RectTransform)textGo.transform;
            textRt.SetParent(_tipRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(TooltipPadX, TooltipPadY);
            textRt.offsetMax = new Vector2(-TooltipPadX, -TooltipPadY);
            _tipText = textGo.AddComponent<TextMeshProUGUI>();
            _tipText.font = font;
            _tipText.fontSize = UiTheme.FontSmall;
            _tipText.color = UiTheme.TextPrimary;
            _tipText.alignment = TextAlignmentOptions.Center;
            _tipText.textWrappingMode = TextWrappingModes.NoWrap;
            _tipText.overflowMode = TextOverflowModes.Overflow;
            _tipText.raycastTarget = false;
            return true;
        }

        /// <summary>라벨 카드·"외부 전송" 표시는 이 컴포넌트가 만든 런타임 오브젝트라 함께 치운다(씬 재로드 때 고아로 남지 않게).</summary>
        void OnDestroy()
        {
            if (_tipRt != null) Destroy(_tipRt.gameObject);
            if (_badgeRt != null) Destroy(_badgeRt.gameObject);
        }
    }
}
