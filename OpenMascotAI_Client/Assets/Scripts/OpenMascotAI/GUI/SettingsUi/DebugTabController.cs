using System.Collections;
using OpenMascotAI.Characters;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Layout;
using OpenMascotAI.Live2D;
using OpenMascotAI.Windows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정창 '디버그' 탭 — 성능/캐릭터/윈도우·입력 값과 로그 본문을 **탭이 보이는 동안만** 0.25초 틱으로 갱신한다.
    /// 문자열 조립은 DebugTabModel(순수), 로그는 DebugLog.Buffer(전역 링 버퍼). 필터 토글·스크롤은 세션 한정(저장 안 함).</summary>
    public sealed class DebugTabController : MonoBehaviour
    {
        const float TickSeconds = 0.25f;

        // 의존(배선 시 주입) — 비어 있으면 해당 값은 "—"
        CharacterHost _host;
        CharacterScreenBoundsProvider _bounds;
        CharacterHitService _hit;
        CharacterScaleController _scale;
        TransparentApp _app;

        TMP_Text _fps, _memory, _char, _posScale, _boundsText, _focus, _mouse, _hitPart, _logText;
        Button _fVerbose, _fLog, _fWarning, _fError, _copy, _clear;
        ScrollRect _logScroll;
        PageVisibilityRelay _relay;

        DebugLogLevel _mask = DebugLogLevel.All;
        long _renderedVersion = -1;
        float _smoothedDelta;
        bool _visible;
        Coroutine _tick;

        /// <param name="page">SettingPanel/ContentArea/Debug</param>
        public void Bind(Transform page, CharacterHost host, CharacterScreenBoundsProvider bounds, CharacterHitService hit,
                         CharacterScaleController scale, TransparentApp app)
        {
            _host = host; _bounds = bounds; _hit = hit; _scale = scale; _app = app;
            var content = page != null ? page.Find("Viewport/Content") : null;
            if (content == null) { Debug.LogError("[DebugTab] 페이지 구성 결손(DebugTabBaker 재실행 필요) — 배선 생략"); return; }

            _fps = Value(content, "PerfCard/FpsRow"); _memory = Value(content, "PerfCard/MemoryRow");
            _char = Value(content, "CharCard/CharRow"); _posScale = Value(content, "CharCard/PosScaleRow"); _boundsText = Value(content, "CharCard/BoundsRow");
            _focus = Value(content, "WindowCard/FocusRow"); _mouse = Value(content, "WindowCard/MouseRow"); _hitPart = Value(content, "WindowCard/HitRow");
            _fVerbose = Btn(content, "LogCard/FilterRow/FilterVerbose"); _fLog = Btn(content, "LogCard/FilterRow/FilterLog");
            _fWarning = Btn(content, "LogCard/FilterRow/FilterWarning"); _fError = Btn(content, "LogCard/FilterRow/FilterError");
            _copy = Btn(content, "LogCard/FilterRow/CopyButton"); _clear = Btn(content, "LogCard/FilterRow/ClearButton");
            var logRow = content.Find("LogCard/LogRow");
            _logScroll = logRow != null ? logRow.GetComponent<ScrollRect>() : null;
            _logText = logRow != null ? logRow.Find("LogText")?.GetComponent<TMP_Text>() : null;
            if (_fps == null || _memory == null || _char == null || _posScale == null || _boundsText == null || _focus == null || _mouse == null || _hitPart == null
                || _fVerbose == null || _fLog == null || _fWarning == null || _fError == null || _copy == null || _clear == null || _logScroll == null || _logText == null)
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
            PaintFilters();

            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_relay.IsVisible) OnVisibility(true);
        }

        static TMP_Text Value(Transform content, string row) => content.Find(row + "/Value")?.GetComponent<TMP_Text>();
        static Button Btn(Transform content, string path) => content.Find(path)?.GetComponent<Button>();

        /// <summary>호스트 재활성화 시 보이는 페이지면 틱 재개 — OnDisable 리셋과 대칭.</summary>
        void OnEnable() { if (_relay != null && _relay.IsVisible) OnVisibility(true); }
        /// <summary>호스트 비활성화로 코루틴이 죽으면 다음 표시 때 다시 시작할 수 있게 핸들을 비운다.</summary>
        void OnDisable() { _tick = null; _visible = false; }
        void OnDestroy() { if (_relay != null) _relay.VisibilityChanged -= OnVisibility; }

        void OnVisibility(bool visible)
        {
            _visible = visible;
            if (visible)
            {
                _smoothedDelta = Time.unscaledDeltaTime; _renderedVersion = -1;   // 열 때마다 새로 그린다(EMA는 현재 프레임 시간으로 시드 — 첫 표시값 과대 방지)
                if (_tick == null) _tick = StartCoroutine(Tick());
            }
            else if (_tick != null) { StopCoroutine(_tick); _tick = null; }
        }

        void Update()
        {
            if (!_visible) return;
            // 지수 평활(구 FrameCounter 방식) — 탭이 보일 때만 누적
            _smoothedDelta += (Time.unscaledDeltaTime - _smoothedDelta) * 0.1f;
        }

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

        void RefreshValues()
        {
            _fps.text = DebugTabModel.FormatFps(_smoothedDelta);
            _memory.text = DebugTabModel.FormatMemory(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(), System.GC.GetTotalMemory(false));

            var cur = _host != null ? _host.Current : null;
            var root = cur != null ? cur.Root : null;
            _char.text = DebugTabModel.FormatCharacter(cur != null ? cur.Id : null, cur != null ? cur.Kind.ToString() : "");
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

        void RenderLog(bool force)
        {
            long v = DebugLog.Buffer.Version;
            if (!force && v == _renderedVersion) return;
            _renderedVersion = v;
            bool pinned = _logScroll.verticalNormalizedPosition <= 0.02f;   // 사용자가 위로 올려보면 고정 해제
            _logText.text = DebugTabModel.RenderRichText(DebugLog.Buffer.Snapshot(_mask));
            if (pinned) StartCoroutine(ScrollToBottomNextFrame());
        }

        IEnumerator ScrollToBottomNextFrame()
        {
            yield return null;   // ContentSizeFitter 반영 후
            if (_visible && _logScroll != null) _logScroll.verticalNormalizedPosition = 0f;   // 막 숨겨진 ScrollRect에 캔버스 재빌드를 강제하지 않는다
        }

        void ToggleLevel(DebugLogLevel l)
        {
            _mask ^= l;
            PaintFilters();
            RenderLog(force: true);
        }

        void PaintFilters()
        {
            Paint(_fVerbose, DebugLogLevel.Verbose); Paint(_fLog, DebugLogLevel.Log);
            Paint(_fWarning, DebugLogLevel.Warning); Paint(_fError, DebugLogLevel.Error);
        }
        void Paint(Button b, DebugLogLevel l)
        {
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = (_mask & l) != 0 ? UiTheme.Accent : UiTheme.TextSecondary;
        }

        void OnCopy()
        {
            try { GUIUtility.systemCopyBuffer = DebugTabModel.RenderPlainText(DebugLog.Buffer.Snapshot(_mask)); }
            catch (System.Exception) { /* 클립보드 없음 — 무시(스펙 §3) */ }
        }
    }
}
