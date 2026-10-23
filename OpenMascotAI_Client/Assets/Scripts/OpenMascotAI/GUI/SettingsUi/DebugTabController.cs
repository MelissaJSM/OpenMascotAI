// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/DebugTabController.cs
// 설정창 '디버그' 탭(지금 이름 '개발자 도구' — 고급 전용) 컨트롤러 — 성능/캐릭터/창·입력 값과 로그 링 버퍼(카드 이름 '앱 기록')를 탭이 보이는 동안 0.25초 틱으로
// 갱신하고, 60초 유휴 측정 모드(PerfProbe)를 돌려 결과 블록을 만든다. UiRuntimeBootstrap.Tabs가 페이지에 AddComponent 후 Bind를 부른다. 탭 맨 위에 경고 한 줄
// (공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d)을 런타임 줄로 둔다. '캐릭터' 카드 맨 아래에는 지금 캐릭터의
// 진단(로드·재빌드 기록 — 개발자 글이라 번역하지 않는다, 표정·모션 창의 진단 카드가 여기를 가리킨다 — 캐릭터 앱 C8)을 런타임 줄로 둔다.
// EN: Settings 'Debug' tab: refreshes perf/character/window values and the log buffer on a 0.25s tick while visible,
//     and runs the 60-second idle measurement mode that fills PerfProbe. Attached and bound by UiRuntimeBootstrap.Tabs.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Diagnostics;
using System.Text;
using OpenMascotAI.Characters;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

using OpenMascotAI.Windows.Display;
using OpenMascotAI.Windows.Watchers;
namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정창 '디버그' 탭 — 성능/캐릭터/윈도우·입력 값과 로그 본문을 **탭이 보이는 동안만** 0.25초 틱으로 갱신한다.
    /// 문자열 조립은 DebugTabModel(순수), 로그는 DebugLog.Buffer(전역 링 버퍼). 필터 토글·스크롤은 세션 한정(저장 안 함).
    /// '측정' 카드(측정 시작/정지·결과 복사·결과 텍스트)는 PerfProbe(순수)를 채우는 **측정 모드** — 유휴 60초 CPU/프레임/GC 할당을
    /// 탭 가시성과 무관하게 누적하고(설정창을 닫고 유휴 상태를 만들 수 있게), 정지 시 기동·캐릭터 로드·캡처 분해와 함께 결과 블록을 만든다.</summary>
    public sealed class DebugTabController : MonoBehaviour
    {
        // 값·로그 갱신 주기(초)
        const float TickSeconds = 0.25f;
        const float MeasureSeconds = 60f;          // 측정 모드 자동 정지
        const string MeasureStartLabel = "측정 시작", MeasureStopLabel = "측정 정지";   // loc-key
        /// <summary>탭 맨 위 경고 줄 이름(Content의 직계 자식 — 런타임 예약 앞붙이, 카드가 아니다).</summary>
        public const string WarningName = SettingLevels.RuntimeRowPrefix + "DeveloperWarning";
        /// <summary>'캐릭터' 카드 맨 아래 진단 줄 이름(런타임 예약 앞붙이 — 캐릭터 앱 C8).</summary>
        public const string CharacterDiagnosticsName = SettingLevels.RuntimeRowPrefix + "CharacterDiagnostics";

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
        CharacterHost _host;
        CharacterScreenBoundsProvider _bounds;
        CharacterHitService _hit;
        CharacterScaleController _scale;
        TransparentApp _app;

        // 값 라벨(베이커가 구운 각 행의 Value)·로그 본문·측정 결과
        TMP_Text _fps, _memory, _char, _posScale, _boundsText, _focus, _mouse, _hitPart, _logText, _measureText;
        // '캐릭터' 카드의 진단 줄(캐릭터 앱 C8)과 마지막으로 그린 상태(같은 캐릭터·같은 줄 수·같은 마지막 줄이면 다시 만들지 않는다). 그린 캐릭터는 약한 참조 —
        // 캐릭터를 바꾼 뒤 탭이 다시 보일 때까지 옛 캐릭터 기록을 붙잡지 않는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-13)
        TMP_Text _charDiag; readonly System.WeakReference<LoadedCharacter> _diagFor = new System.WeakReference<LoadedCharacter>(null);
        int _diagLoadCount = -1, _diagRebuildCount = -1; string _diagLastRebuild;
        // 로그 필터 4종·복사·지우기·측정 시작/정지·결과 복사 버튼
        Button _fVerbose, _fLog, _fWarning, _fError, _copy, _clear, _measureToggle, _measureCopy;
        ScrollRect _logScroll;
        PageVisibilityRelay _relay;

        // 로그 필터(레벨 비트마스크, 세션 한정)
        DebugLogLevel _mask = DebugLogLevel.All;
        // 마지막으로 그린 로그 버퍼 버전(같으면 재렌더 생략)
        long _renderedVersion = -1;
        // 프레임 시간 지수 평활값(FPS 표시용)
        float _smoothedDelta;
        bool _visible;
        // 갱신 코루틴 핸들(탭이 보일 때만 산다)
        Coroutine _tick;

        // 측정 모드 상태 — 코루틴은 탭 가시성과 무관(호스트 GO가 살아 있는 한), 60초 자동 정지 또는 수동 정지
        Coroutine _measure;
        readonly PerfProbe.IdleWindow _idle = new PerfProbe.IdleWindow();
        string _measureResult = "";              // 마지막 결과 블록(복사 대상)
        // 측정 누적: 프로세스 CPU ms·벽시계 ms·경과 초·할당 측정 방식 문구·시작 시각
        double _mCpuMs, _mWallMs, _mSeconds; string _mAllocMethod; System.DateTime _mStartedAt;
        Process _mProc;   // 측정 중인 Process 핸들(수동 정지 시 Dispose)
        // 결과 블록의 관찰 상태 줄용(지연 탐색)
        DesktopObserver _observer;

        /// <summary>베이커가 구운 행에서 라벨·버튼을 찾아 배선한다(1회). 하나라도 없으면 로그 후 생략.</summary>
        /// <param name="page">SettingPanel/ContentArea/Debug</param>
        public void Bind(Transform page, CharacterHost host, CharacterScreenBoundsProvider bounds, CharacterHitService hit,
                         CharacterScaleController scale, TransparentApp app)
        {
            _host = host; _bounds = bounds; _hit = hit; _scale = scale; _app = app;
            var content = page != null ? page.Find("Viewport/Content") : null;
            if (content == null) { Debug.LogError("[DebugTab] 페이지 구성 결손(DebugTabBaker 재실행 필요) — 배선 생략"); return; }
            AddWarningLine(page, content);

            _fps = Value(content, "PerfCard/FpsRow"); _memory = Value(content, "PerfCard/MemoryRow");
            _char = Value(content, "CharCard/CharRow"); _posScale = Value(content, "CharCard/PosScaleRow"); _boundsText = Value(content, "CharCard/BoundsRow");
            _charDiag = AddCharacterDiagnosticsLine(page, content);
            _focus = Value(content, "WindowCard/FocusRow"); _mouse = Value(content, "WindowCard/MouseRow"); _hitPart = Value(content, "WindowCard/HitRow");
            _fVerbose = Btn(content, "LogCard/FilterRow/FilterVerbose"); _fLog = Btn(content, "LogCard/FilterRow/FilterLog");
            _fWarning = Btn(content, "LogCard/FilterRow/FilterWarning"); _fError = Btn(content, "LogCard/FilterRow/FilterError");
            _copy = Btn(content, "LogCard/FilterRow/CopyButton"); _clear = Btn(content, "LogCard/FilterRow/ClearButton");
            var logRow = content.Find("LogCard/LogRow");
            _logScroll = logRow != null ? logRow.GetComponent<ScrollRect>() : null;
            _logText = logRow != null ? logRow.Find("LogText")?.GetComponent<TMP_Text>() : null;
            _measureToggle = Btn(content, "MeasureCard/MeasureRow/MeasureToggle"); _measureCopy = Btn(content, "MeasureCard/MeasureRow/MeasureCopy");
            _measureText = content.Find("MeasureCard/MeasureResultRow/MeasureText")?.GetComponent<TMP_Text>();
            if (_fps == null || _memory == null || _char == null || _posScale == null || _boundsText == null || _focus == null || _mouse == null || _hitPart == null
                || _fVerbose == null || _fLog == null || _fWarning == null || _fError == null || _copy == null || _clear == null || _logScroll == null || _logText == null
                || _measureToggle == null || _measureCopy == null || _measureText == null)
            {
                Debug.LogError("[DebugTab] 디버그 탭 위젯 결손(DebugTabBaker 재실행 필요) — 배선 생략");
                return;
            }

            _fVerbose.onClick.AddListener(() => ToggleLevel(DebugLogLevel.Verbose));
            _fLog.onClick.AddListener(() => ToggleLevel(DebugLogLevel.Log));
            _fWarning.onClick.AddListener(() => ToggleLevel(DebugLogLevel.Warning));
            _fError.onClick.AddListener(() => ToggleLevel(DebugLogLevel.Error));
            _copy.onClick.AddListener(OnCopy);
            _clear.onClick.AddListener(() => { DebugLog.Buffer.Clear(); RenderLog(force: true); });
            _measureToggle.onClick.AddListener(OnMeasureToggle);
            _measureCopy.onClick.AddListener(OnMeasureCopy);
            PerfProbe.Logged += OnProbeLogged;   // 계측점(캡처 분해 등)의 한 줄을 로그 버퍼로
            PaintMeasure();
            PaintFilters();

            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11 — C4a가 넘긴 자리, 캐릭터 앱 C4d)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_relay.IsVisible) OnVisibility(true);
        }

        /// <summary>
        /// 탭 맨 위 경고 한 줄(멱등) — 문제를 알릴 때 쓰는 화면이고 아래 기록에 대화 내용이 섞일 수 있다(DebugTabModel.WarningText). 자비스 탭 카드의 RowTemplate을
        /// 복제한 안내 줄(TemplateRowFactory.Note)을 Content 맨 위에 두고 경고 색으로. Content의 세로 레이아웃이 높이를 정하므로 줄의 높이 맞춤(ContentSizeFitter)은 뺀다.
        /// 견본이 없으면 경고 로그만(탭의 다른 배선은 그대로).
        /// </summary>
        static void AddWarningLine(Transform page, Transform content)
        {
            if (content.Find(WarningName) != null) return;
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Debug → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var label = template != null ? TemplateRowFactory.Note(template, content, DebugTabModel.WarningText) : null;
            if (label == null) { Debug.LogWarning("[DebugTab] 맨 위 경고 줄 생략 — 자비스 RowTemplate " + (template != null)); return; }
            var row = label.transform.parent;
            row.name = WarningName;
            row.SetSiblingIndex(0);
            label.color = UiTheme.Warning;
            if (row.TryGetComponent(out ContentSizeFitter fitter)) Destroy(fitter);
        }

        /// <summary>
        /// '캐릭터' 카드 맨 아래 진단 줄(멱등) — 자비스 탭 카드의 RowTemplate을 복제한 안내 줄(TemplateRowFactory.Note — 줄 바꿈·높이가 글을 따른다). 글은 지금 캐릭터의
        /// 로드·재빌드 기록(CharacterUiModel.BuildDiagnosticsText)이고 개발자 글이라 번역하지 않는다 — 글 쏟기가 건너뛰게 자세히 표지(UiTextRole.Detail)를 단다.
        /// 견본·카드가 없으면 경고 로그만.
        /// </summary>
        static TMP_Text AddCharacterDiagnosticsLine(Transform page, Transform content)
        {
            var card = content.Find("CharCard");
            var existing = card != null ? card.Find(CharacterDiagnosticsName) : null;
            if (existing != null) return existing.GetComponentInChildren<TMP_Text>(true);
            var settingRt = page.parent != null ? page.parent.parent : null;   // ContentArea/Debug → SettingPanel
            var template = RuntimeRows.RowTemplate(settingRt);
            var label = template != null && card != null ? TemplateRowFactory.Note(template, card, "") : null;
            if (label == null) { Debug.LogWarning("[DebugTab] '캐릭터' 카드 진단 줄 생략 — 자비스 RowTemplate " + (template != null) + " · 카드 " + (card != null)); return null; }
            label.transform.parent.name = CharacterDiagnosticsName;
            OpenMascotAI.GUI.Widgets.UiTextRole.Mark(label.transform.parent.gameObject, OpenMascotAI.GUI.Widgets.UiTextRole.Kind.Detail);
            return label;
        }

        /// <summary>진단 줄을 지금 캐릭터 기록으로 — 캐릭터·줄 수·마지막 재빌드 줄이 그대로면 다시 만들지 않는다(0.25초 틱마다 불린다).</summary>
        void RefreshCharacterDiagnostics(LoadedCharacter cur)
        {
            if (_charDiag == null) return;
            int load = cur != null ? cur.Diagnostics.Count : -1, rebuild = cur != null ? cur.RebuildDiagnostics.Count : -1;
            string last = rebuild > 0 ? cur.RebuildDiagnostics[rebuild - 1] : null;
            _diagFor.TryGetTarget(out var drawnFor);   // 지난번에 그린 캐릭터(사라졌으면 null)
            if (ReferenceEquals(cur, drawnFor) && load == _diagLoadCount && rebuild == _diagRebuildCount && ReferenceEquals(last, _diagLastRebuild)) return;
            _diagFor.SetTarget(cur); _diagLoadCount = load; _diagRebuildCount = rebuild; _diagLastRebuild = last;
            _charDiag.text = cur != null
                ? OpenMascotAI.Characters.Ui.CharacterUiModel.BuildDiagnosticsText(cur.Entry, cur.Diagnostics, cur.RebuildDiagnostics)
                : OpenMascotAI.Characters.Ui.CharacterUiModel.NoDiagnosticsLabel;
        }

        /// <summary>행 경로의 "Value" TMP를 찾는다.</summary>
        static TMP_Text Value(Transform content, string row) => content.Find(row + "/Value")?.GetComponent<TMP_Text>();
        /// <summary>경로의 Button을 찾는다.</summary>
        static Button Btn(Transform content, string path) => content.Find(path)?.GetComponent<Button>();

        /// <summary>호스트 재활성화 시 보이는 페이지면 틱 재개 — OnDisable 리셋과 대칭.</summary>
        void OnEnable() { if (_relay != null && _relay.IsVisible) OnVisibility(true); }
        /// <summary>호스트 비활성화로 코루틴이 죽으면 다음 표시 때 다시 시작할 수 있게 핸들을 비운다.</summary>
        void OnDisable() { _tick = null; _visible = false; _measure = null; _mProc?.Dispose(); _mProc = null; PaintMeasure(); }   // 호스트 비활성화로 측정 코루틴이 죽으면 버튼 상태만 맞춘다(정지는 60초 자동/수동만)
        /// <summary>가시성·PerfProbe 구독 해제.</summary>
        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            PerfProbe.Logged -= OnProbeLogged;
        }

        /// <summary>보이면 EMA 시드·틱 코루틴 시작·측정 표시 갱신, 숨으면 틱 정지(측정 코루틴은 계속 돈다).</summary>
        void OnVisibility(bool visible)
        {
            _visible = visible;
            if (visible)
            {
                _smoothedDelta = Time.unscaledDeltaTime; _renderedVersion = -1;   // 열 때마다 새로 그린다(EMA는 현재 프레임 시간으로 시드 — 첫 표시값 과대 방지)
                if (_tick == null) _tick = StartCoroutine(Tick());
                PaintMeasure();   // 탭을 다시 열면 측정 결과/진행 문구 갱신(측정 코루틴은 탭이 숨겨진 동안에도 돌았다)
            }
            else if (_tick != null) { StopCoroutine(_tick); _tick = null; }
        }

        /// <summary>탭이 보일 때만 프레임 시간을 지수 평활한다.</summary>
        void Update()
        {
            if (!_visible) return;
            // 지수 평활(구 FrameCounter 방식) — 탭이 보일 때만 누적
            _smoothedDelta += (Time.unscaledDeltaTime - _smoothedDelta) * 0.1f;
        }

        /// <summary>0.25초마다 값과 로그를 갱신하는 코루틴(실시간 대기라 timeScale 무관).</summary>
        IEnumerator Tick()
        {
            var wait = new WaitForSecondsRealtime(TickSeconds);
            while (true)
            {
                RefreshValues();
                RenderLog(force: false);
                yield return wait;
            }
        }

        /// <summary>FPS·메모리·캐릭터·위치/스케일·화면 바운즈·창 집중·마우스·히트 파츠 라벨을 한 번 채운다.</summary>
        void RefreshValues()
        {
            _fps.text = DebugTabModel.FormatFps(_smoothedDelta);
            _memory.text = DebugTabModel.FormatMemory(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), System.GC.GetTotalMemory(false));

            var cur = _host != null ? _host.Current : null;
            var root = cur != null ? cur.Root : null;
            _char.text = DebugTabModel.FormatCharacter(cur != null ? cur.Id : null, cur != null ? cur.Kind.ToString() : "");
            RefreshCharacterDiagnostics(cur);
            _posScale.text = root != null
                ? DebugTabModel.FormatPositionScale(true, root.transform.position.x, root.transform.position.y, _scale != null ? _scale.Factor : 1f)
                : DebugTabModel.Dash;
            if (_bounds != null && _bounds.HasBounds)
            {
                var r = _bounds.ScreenRect;
                _boundsText.text = DebugTabModel.FormatScreenBounds(true, r.xMin, r.xMax, r.yMin, r.yMax);
            }
            else _boundsText.text = DebugTabModel.Dash;

            // 에디터에서는 창 집중 모드가 무의미(TransparentApp 창 로직이 컴파일 제외) → "—"
            _focus.text = DebugTabModel.FormatFocus(_app != null && !Application.isEditor ? _app.IsProgramFocus : (bool?)null);
            Vector2 m = Input.mousePosition;   // Legacy Input — 투명 창 호환(ClickThroughController와 동일)
            string part = null;
            bool on = _hit != null && _hit.TryHitPart(m, out part);   // 반환값 = 캐릭터 위 여부(히트 판정 1회)
            _mouse.text = DebugTabModel.FormatMouse(Mathf.RoundToInt(m.x), Mathf.RoundToInt(m.y), on);
            _hitPart.text = DebugTabModel.FormatHitPart(part);
        }

        /// <summary>로그 버퍼가 바뀌었을 때만(또는 force) 리치 텍스트를 다시 그리고, 맨 아래에 붙어 있었으면 다음 프레임에 다시 붙인다.</summary>
        void RenderLog(bool force)
        {
            long v = DebugLog.Buffer.Version;
            if (!force && v == _renderedVersion) return;
            _renderedVersion = v;
            bool pinned = _logScroll.verticalNormalizedPosition <= 0.02f;   // 사용자가 위로 올려보면 고정 해제
            _logText.text = DebugTabModel.RenderRichText(DebugLog.Buffer.Snapshot(_mask));
            if (pinned) StartCoroutine(ScrollToBottomNextFrame());
        }

        /// <summary>레이아웃 반영 뒤 스크롤을 맨 아래로(탭이 아직 보일 때만).</summary>
        IEnumerator ScrollToBottomNextFrame()
        {
            yield return null;   // ContentSizeFitter 반영 후
            if (_visible && _logScroll != null) _logScroll.verticalNormalizedPosition = 0f;   // 막 숨겨진 ScrollRect에 캔버스 재빌드를 강제하지 않는다
        }

        /// <summary>필터 버튼 — 레벨 비트를 뒤집고 버튼 색·로그를 다시 그린다.</summary>
        void ToggleLevel(DebugLogLevel l)
        {
            _mask ^= l;
            PaintFilters();
            RenderLog(force: true);
        }

        /// <summary>네 필터 버튼 색을 마스크에 맞춘다.</summary>
        void PaintFilters()
        {
            Paint(_fVerbose, DebugLogLevel.Verbose); Paint(_fLog, DebugLogLevel.Log);
            Paint(_fWarning, DebugLogLevel.Warning); Paint(_fError, DebugLogLevel.Error);
        }
        /// <summary>필터 버튼 하나 — 켜짐=Accent, 꺼짐=TextSecondary.</summary>
        void Paint(Button b, DebugLogLevel l)
        {
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = (_mask & l) != 0 ? UiTheme.Accent : UiTheme.TextSecondary;
        }

        /// <summary>[복사] — 현재 필터의 로그를 평문으로 클립보드에 넣는다.</summary>
        void OnCopy()
        {
            try { GUIUtility.systemCopyBuffer = DebugTabModel.RenderPlainText(DebugLog.Buffer.Snapshot(_mask)); }
            catch (System.Exception) { /* 클립보드 없음 — 무시(스펙 §3) */ }
        }

        // ── 측정 모드 ───────────────────────────────────────────────────────────
        // 측정 중일 때만 흘린다 — 측정을 켜지 않은 상시 운용에서 관찰 주기마다 문자열을 만들어 로그 버퍼를 채우지 않게.
        /// <summary>PerfProbe 계측 한 줄을 로그 버퍼로 넘긴다(측정 중에만).</summary>
        void OnProbeLogged(string line) { if (_measure != null) DebugLog.Verbose("[Perf] " + line); }

        /// <summary>[측정 시작/정지] — 진행 중이면 수동 정지(코루틴 중단·Process 해제·결과 생성), 아니면 측정 코루틴 시작.</summary>
        void OnMeasureToggle()
        {
            if (_measure != null) { StopCoroutine(_measure); _measure = null; _mProc?.Dispose(); _mProc = null; FinishMeasure(stoppedManually: true); return; }
            _measure = StartCoroutine(Measure());
            PaintMeasure();
        }

        /// <summary>[결과 복사] — 마지막 결과 블록을 클립보드에 넣는다.</summary>
        void OnMeasureCopy()
        {
            try { GUIUtility.systemCopyBuffer = _measureResult; }
            catch (System.Exception) { /* 클립보드 없음 — 무시 */ }
        }

        /// <summary>버튼 라벨(시작/정지)·결과 텍스트를 현재 상태로 칠한다 — 탭이 숨겨져 있어도 값은 맞춰 둔다(다음 표시 때 그대로 보인다).</summary>
        void PaintMeasure()
        {
            if (_measureToggle == null || _measureText == null) return;
            var label = _measureToggle.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = Loc.T(_measure != null ? MeasureStopLabel : MeasureStartLabel);
            _measureText.text = _measure != null
                ? Loc.F("측정 중… {0}", PerfProbe.RenderIdle(_idle, CurrentCpuPercent(), _mSeconds))
                : (string.IsNullOrEmpty(_measureResult) ? Loc.T("(측정 결과 없음 — 측정 시작 후 설정창을 닫고 유휴 상태를 만들면 60초 뒤 자동 정지)") : _measureResult);
        }

        /// <summary>유휴 측정 — 매 프레임 프레임 시간·관리 힙 할당 델타, 1초마다 프로세스 CPU 시간 델타. 60초 후 자동 정지.
        /// alloc: GC.GetAllocatedBytesForCurrentThread 델타(정확, Mono) → 예외/미지원(IL2CPP)이면 Profiler.GetMonoUsedSizeLong 증가분의 양수만(근사 — GC 회수 사이의 상승분).</summary>
        IEnumerator Measure()
        {
            _idle.Reset(); _mCpuMs = 0; _mWallMs = 0; _mSeconds = 0; _mStartedAt = System.DateTime.Now;
            bool useGcThread = true;
            try
            {
                // IL2CPP는 예외 없이 항상 0을 돌려줄 수 있다 — 호출 직후 작은 할당을 일으켜 카운터가 움직이는지로 판정한다.
                long a0 = System.GC.GetAllocatedBytesForCurrentThread();
                var probe = new byte[4096];
                long a1 = System.GC.GetAllocatedBytesForCurrentThread();
                if (a1 <= a0 || probe.Length == 0) useGcThread = false;
            }
            catch (System.Exception) { useGcThread = false; }
            _mAllocMethod = useGcThread ? "GC.GetAllocatedBytesForCurrentThread 델타" : "Profiler.GetMonoUsedSizeLong 증가분(근사, IL2CPP 폴백)";   // loc-ignore — 측정 결과 블록(복사해 붙이는 개발 진단)

            Process proc = null; System.TimeSpan lastCpu = System.TimeSpan.Zero; bool cpuOk = true;
            try { proc = Process.GetCurrentProcess(); _mProc = proc; }   // 수동 정지(StopCoroutine) 경로에서도 Dispose되도록 필드에 보관
            catch (System.Exception) { cpuOk = false; }

            yield return null;   // 시작 프레임(버튼 클릭·UI 재빌드)은 제외
            long lastAlloc = ReadAlloc(useGcThread);
            double lastRealtime = Time.realtimeSinceStartupAsDouble, sinceCpuSample = 0;
            if (cpuOk) { try { proc.Refresh(); lastCpu = proc.TotalProcessorTime; } catch (System.Exception) { cpuOk = false; } }

            while (_mSeconds < MeasureSeconds)
            {
                yield return null;
                // 할당 델타는 프레임의 맨 앞에서 — 이 코루틴 자신의 작업(문자열 조립)이 섞이지 않게
                long now = ReadAlloc(useGcThread);
                long alloc = useGcThread ? now - lastAlloc : (now > lastAlloc ? now - lastAlloc : 0);
                lastAlloc = now;
                double nowRt = Time.realtimeSinceStartupAsDouble;
                double frameMs = (nowRt - lastRealtime) * 1000.0; lastRealtime = nowRt;
                _idle.AddFrame(frameMs, alloc);
                _mSeconds += frameMs / 1000.0; sinceCpuSample += frameMs;

                if (sinceCpuSample >= 1000.0)
                {
                    if (cpuOk)
                    {
                        try
                        {
                            proc.Refresh();
                            var cpu = proc.TotalProcessorTime;
                            _mCpuMs += (cpu - lastCpu).TotalMilliseconds; _mWallMs += sinceCpuSample; lastCpu = cpu;
                        }
                        catch (System.Exception) { cpuOk = false; }
                    }
                    sinceCpuSample = 0;
                    if (_visible) PaintMeasure();   // 진행 표시(탭이 보일 때만 텍스트 재빌드)
                }
            }
            _measure = null;
            proc?.Dispose(); _mProc = null;
            FinishMeasure(stoppedManually: false);
        }

        /// <summary>할당 누적 바이트 읽기 — 스레드 GC 카운터 또는 Mono 힙 크기(폴백).</summary>
        static long ReadAlloc(bool gcThread)
            => gcThread ? System.GC.GetAllocatedBytesForCurrentThread() : UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();

        /// <summary>측정 구간의 평균 CPU 사용률(%) — 논리 코어 수로 정규화.</summary>
        double CurrentCpuPercent() => PerfProbe.CpuPercent(_mCpuMs, _mWallMs, System.Environment.ProcessorCount);

        /// <summary>결과 블록 = 유휴 요약 + 기동 타임라인 + 마지막 캐릭터 로드 + 마지막 캡처 분해 + 관찰 상태 + 측정 시각. 텍스트 표시·복사용 보관·DebugLog.Verbose.</summary>
        void FinishMeasure(bool stoppedManually)
        {
            var sb = new StringBuilder();
            sb.Append("[measure ").Append(_mStartedAt.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append(stoppedManually ? " · 수동 정지" : " · 자동 정지").Append(']').Append('\n');   // loc-ignore — 측정 결과 블록(개발 진단)
            sb.Append(PerfProbe.RenderIdle(_idle, CurrentCpuPercent(), _mSeconds)).Append(" · alloc=").Append(_mAllocMethod).Append('\n');
            sb.Append(PerfProbe.Startup.Render()).Append('\n');
            if (PerfProbe.LastCharacterLoad != null) sb.Append(PerfProbe.LastCharacterLoad.Render()).Append('\n');
            if (PerfProbe.LastCapture != null) sb.Append(PerfProbe.RenderCapture(PerfProbe.LastCapture)).Append(" (alloc=새 할당 바이트: 보통 JPG만, 버퍼 재할당 시 포함 · encode@=JPG 인코딩 스레드)").Append('\n');   // loc-ignore — 측정 결과 블록(개발 진단)
            sb.Append(ObserveStatusLine());
            if (TransparentApp.SelfCheckReport != null) sb.Append('\n').Append(TransparentApp.SelfCheckReport);
            _measureResult = sb.ToString();
            foreach (var line in _measureResult.Split('\n')) if (line.Length > 0) DebugLog.Verbose("[Perf] " + line);
            PaintMeasure();
        }

        /// <summary>결과 블록용 리얼톡 관찰 상태 한 줄(on/off·전송 간격·해상도).</summary>
        string ObserveStatusLine()
        {
            if (_observer == null) _observer = FindFirstObjectByType<DesktopObserver>();
            string on = RuntimeState.IsRealTalk ? "on" : "off";
            return _observer != null
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "observe: {0} · interval {1:0.0}s · res {2}px", on, _observer.minSendInterval, _observer.LowResSize)
                : "observe: " + on + " · (DesktopObserver 없음)";   // loc-ignore — 측정 결과 블록(개발 진단)
        }
    }
}
