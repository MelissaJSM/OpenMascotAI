// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/JarvisTabController.cs
// 설정창 '자비스' 탭 컨트롤러 — 템플릿 행을 복제해 예시·마스터·도구 허용·한 번 더 묻기·한도·기록·파일 색인·별칭·고급 행을 쌓고 BindingSet에 등록한다.
// UiRuntimeBootstrap.Jarvis가 페이지에 AddComponent 후 Bind를 부르고, 트레이 토글은 RefreshMaster로 마스터 한 줄만 되읽는다.
// EN: Settings 'Jarvis' tab: clones baked row templates into the mode/tool-permission/confirm/limit/history rows and
//     registers them in the BindingSet. Attached and bound by UiRuntimeBootstrap.Jarvis; the tray calls RefreshMaster.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 '자비스' 탭 — 모드 마스터 · 도구 허용 15종 · 한 번 더 묻기(안전 등급) · 한도 · 실행 기록 · 고급 · 예시 문구.
    /// 큰 구역은 Header, 그 안의 묶음은 SubHeader 두 단계까지만 쓴다.
    ///
    /// 행은 씬에 굽지 않는다: JarvisTabBaker가 카드 안에 비활성 템플릿 두 개(RowTemplate = 라벨+버튼,
    /// ToggleTemplate = 라벨+스위치)만 굽고, 여기서 복제해 순서대로 쌓는다. 항목이 30개가 넘고 문구·순서가
    /// 스펙과 함께 움직이므로 씬 재베이크 없이 바뀌는 편이 낫다.
    ///
    /// 값의 출처: **마스터(jarvis.enabled)만 SettingsService.Current에 직접 쓰고 즉시 저장**한다
    /// (트레이 토글과 같은 필드 — CarryOverExternalFields가 확인 시 이월). 나머지는 다른 설정과 같은
    /// Draft 편집(SettingsService.Active) + BindingSet 등록이라 확인/취소를 따라간다.
    /// </summary>
    public sealed class JarvisTabController : MonoBehaviour
    {
        /// <summary>바인딩 대상 설정(Draft 편집 중엔 Draft). 마스터만 예외로 S.Current에 직접 쓴다.</summary>
        static AppSettings A => S.Active;

        // 순환 버튼 후보값: 확인 대기 초·한 턴 도구 호출 수·도구 타임아웃 초
        static readonly int[] WaitOptions = { 15, 30, 60, 120 };
        static readonly int[] MaxCallOptions = { 1, 2, 4, 6, 8 };
        static readonly int[] TimeoutOptions = { 15, 30, 60, 120, 300 };

        Transform _card;
        RectTransform _rowTemplate, _toggleTemplate;
        BindingSet _bindings;
        // 최근 실행 기록(JarvisHost.ExecutionLog)
        JarvisExecutionLog _log;
        // "다시 묻지 않기"로 기억한 허용 목록
        JarvisConfirmAllow _allow;
        TMP_Text _allowNote;
        Action _onMasterChanged;
        PageVisibilityRelay _relay;
        TMP_Text _history;
        Binding<bool> _masterBinding;
        // '한 번 더 묻기' 마스터에 종속된 하위 토글과 라벨 — 마스터 OFF면 잠그고 회색으로
        readonly List<Toggle> _confirmChildren = new List<Toggle>();
        readonly List<TMP_Text> _confirmChildLabels = new List<TMP_Text>();

        /// <summary>카드·템플릿을 찾아 모든 행을 조립하고 가시성·실행 기록 변경을 구독한다(1회).</summary>
        /// <param name="page">SettingPanel/ContentArea/Jarvis</param>
        /// <param name="bindings">설정창 공용 BindingSet (SettingsBindingInstaller.Bindings) — 확인/취소·LoadAll을 함께 탄다.</param>
        /// <param name="log">JarvisHost.ExecutionLog (최근 20건)</param>
        /// <param name="onMasterChanged">마스터 토글이 바뀐 뒤 호출(선택) — 트레이 체크 표시 등 즉시 반영이 필요한 쪽.</param>
        public void Bind(Transform page, BindingSet bindings, JarvisExecutionLog log, Action onMasterChanged, JarvisConfirmAllow allow = null)
        {
            _bindings = bindings; _log = log; _onMasterChanged = onMasterChanged; _allow = allow;
            _card = page != null ? page.Find("Viewport/Content/Card") : null;
            _rowTemplate = _card != null ? _card.Find(JarvisTabNames.RowTemplate) as RectTransform : null;
            _toggleTemplate = _card != null ? _card.Find(JarvisTabNames.ToggleTemplate) as RectTransform : null;
            if (_card == null || _rowTemplate == null || _toggleTemplate == null || _bindings == null)
            {
                Debug.LogError("[JarvisTab] 페이지 구성 결손(JarvisTabBaker 재실행 필요) — 배선 생략 "
                               + $"(Card {_card != null}, RowTemplate {_rowTemplate != null}, ToggleTemplate {_toggleTemplate != null}, Bindings {_bindings != null})");
                return;
            }

            BuildRows();

            _relay = page.GetComponent<PageVisibilityRelay>() ?? page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_log != null) _log.Changed += OnLogChanged;
            PaintHistory();
        }

        /// <summary>가시성·실행 기록 구독 해제.</summary>
        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_log != null) _log.Changed -= OnLogChanged;
        }

        /// <summary>
        /// 자비스 마스터 토글 한 줄만 저장값에서 다시 읽는다 — 트레이·우클릭 메뉴가 jarvis.enabled를
        /// 바꿨을 때 설정창이 열려 있으면 즉시 보이게 하려고 쓴다. 설정창 전체를 되돌리는
        /// BindingSet.LoadAll과 달리 편집 중인 다른 값은 건드리지 않는다.
        /// </summary>
        public void RefreshMaster() => _masterBinding?.LoadFromSource();

        /// <summary>탭이 보이면 기록·허용 목록을 다시 칠한다.</summary>
        void OnVisibility(bool visible) { if (visible) PaintHistory(); }
        /// <summary>실행 기록 변경 — 탭이 보일 때만 다시 칠한다.</summary>
        void OnLogChanged() { if (_relay == null || _relay.IsVisible) PaintHistory(); }

        // ── 행 구성 ──────────────────────────────────────────────────────────
        /// <summary>
        /// 위에서 아래로 "예시 → 켤까 → 무엇을 시킬까 → 언제 물어볼까 → 얼마나 → 무엇이 남았나 → 고급" 순.
        /// 예시가 맨 위인 이유(2026-09-09 피드백): 탭을 열자마자 "이게 뭘 해 주는 기능인지"가 한눈에 보여야 한다 —
        /// 맨 아래에 두면 설정 항목을 다 지나서야 용도를 알게 된다.
        /// 큰 구역은 Header, 그 안의 묶음은 SubHeader로 두 단계만 쓴다.
        /// </summary>
        void BuildRows()
        {
            BuildExamplesAndMode();
            BuildToolPermissionRows();
            BuildConfirmRows();
            BuildLimitsAndHistoryRows();
            BuildFileIndexAndAliasRows();
            BuildAdvancedRows();
        }

        /// <summary>0) 예시 문구 + 1) 모드 마스터 한 줄.</summary>
        void BuildExamplesAndMode()
        {
            // 0) 예시 — 기능 소개를 겸한다
            Header(Loc.T("이런 말을 할 수 있어요"));
            NoteText(Loc.T("“메모장 켜줘” · “크롬 창 왼쪽으로 붙여” · “볼륨 30으로” · “바탕화면 보고서 찾아줘” · “이 폴더 zip으로 묶어” · “유튜브 열어줘” · “10분 타이머” · “지금 화면에 뭐 떠 있어?” · “클립보드 내용 메모해 둬” · “컴퓨터 잠가” · “매일 아침 9시에 물 마시라고 알려줘” · “방금 한 거 취소해” · “방금 한 것들을 출근 모드로 저장해” · “이 페이지 요약해줘” · “소리 헤드셋으로 바꿔줘”"));

            // 1) 모드 — 마스터 한 줄
            Header(Loc.T("모드"));
            ToggleRow(Loc.T("자비스 모드 켜기 (대화 + Windows 작업 제어)"),
                () => S.Current != null && S.Current.jarvis.enabled,
                v =>
                {
                    S.EnsureInitialized();
                    S.Current.jarvis.enabled = v;
                    if (A != S.Current) A.jarvis.enabled = v;   // 설정창 편집 중이면 Draft에도 — 확인 때 되돌아가지 않게
                    S.Save();
                    _onMasterChanged?.Invoke();
                },
                onBound: b => _masterBinding = b);   // 트레이 토글이 이 한 줄만 다시 읽는다(RefreshMaster)
            NoteText(Loc.T("설정 저장 없이 즉시 적용됩니다. 트레이/우클릭 메뉴에서도 켜고 끌 수 있어요. 서버 컨텍스트 16k 이상 권장."));
        }

        /// <summary>2) 도구 허용 — 성격별 4묶음(일상 6 · 확인 4 · 메모 3 · 위험 2 = 15종).</summary>
        void BuildToolPermissionRows()
        {
            Header(Loc.T("도구 허용"));
            NoteText(Loc.T("끄면 캐릭터가 그 종류의 일을 시도하지 않아요."));
            SubHeader(Loc.T("일상 조작"));
            ToggleRow(Loc.T("앱·프로세스 — 프로그램 켜기·끄기, 실행 중 목록"),
                () => A.jarvis.allowApp, v => A.jarvis.allowApp = v);
            ToggleRow(Loc.T("창 — 최소화·최대화·정렬·모니터 이동"),
                () => A.jarvis.allowWindow, v => A.jarvis.allowWindow = v);
            ToggleRow(Loc.T("파일·폴더 — 찾기·열기·복사·압축"),
                () => A.jarvis.allowFile, v => A.jarvis.allowFile = v);
            ToggleRow(Loc.T("웹 — 사이트 열기·검색"),
                () => A.jarvis.allowWeb, v => A.jarvis.allowWeb = v);
            ToggleRow(Loc.T("미디어 — 재생·일시정지·다음 곡"),
                () => A.jarvis.allowMedia, v => A.jarvis.allowMedia = v);
            ToggleRow(Loc.T("마스코트 자신 — 표정·크기·위치 바꾸기"),
                () => A.jarvis.allowSelf, v => A.jarvis.allowSelf = v);

            SubHeader(Loc.T("상태 확인·조절"));
            ToggleRow(Loc.T("시스템 — 볼륨·절전·잠금·배터리 확인"),
                () => A.jarvis.allowSystem, v => A.jarvis.allowSystem = v);
            ToggleRow(Loc.T("디스플레이 — 밝기·해상도·야간 모드"),
                () => A.jarvis.allowDisplay, v => A.jarvis.allowDisplay = v);
            ToggleRow(Loc.T("네트워크 — 연결 상태 확인·Wi-Fi 토글"),
                () => A.jarvis.allowNetwork, v => A.jarvis.allowNetwork = v);
            ToggleRow(Loc.T("화면 보기 — 지금 화면에 무엇이 떠 있는지"),
                () => A.jarvis.allowScreen, v => A.jarvis.allowScreen = v);

            SubHeader(Loc.T("메모·알림"));
            // 라벨에 방향을 박아 둔다 — 기타 탭의 '알림 감지'는 남의 알림을 **받는** 기능이고 이건 **띄우는** 권한이다.
            ToggleRow(Loc.T("타이머·알람·리마인더 — 예약해 두고 때 되면 알림 띄우기"),
                () => A.jarvis.allowTimer, v => A.jarvis.allowTimer = v);
            ToggleRow(Loc.T("메모·할 일 — 적어 두기·목록 관리"),
                () => A.jarvis.allowNotes, v => A.jarvis.allowNotes = v);
            ToggleRow(Loc.T("클립보드 — 읽기·쓰기"),
                () => A.jarvis.allowClipboard, v => A.jarvis.allowClipboard = v);

            SubHeader(Loc.T("조심해서 쓰는 것"));
            ToggleRow(Loc.T("입력 보조 — 대신 타이핑·단축키 누르기"),
                () => A.jarvis.allowInput, v => A.jarvis.allowInput = v);
            ToggleRow(Loc.T("셸 — PowerShell·cmd (기본 꺼짐, 항상 확인)"),
                () => A.jarvis.allowShell, v => A.jarvis.allowShell = v);
        }

        /// <summary>3) 한 번 더 묻기 — 마스터+하위 / 마스터 무관 / 확인 방식 세 묶음.</summary>
        void BuildConfirmRows()
        {
            Header(Loc.T("한 번 더 묻기 (안전 등급)"));
            ToggleRow(Loc.T("되돌리기 어려운 일은 한 번 더 묻기"),
                () => A.jarvis.confirmMaster,
                v => A.jarvis.confirmMaster = v,
                onChanged: SetConfirmChildrenEnabled);
            AddConfirmChild(Loc.T("  ├ 전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
                () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v);
            AddConfirmChild(Loc.T("  ├ 휴지통 이동·비우기·메모 삭제"),
                () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v);
            AddConfirmChild(Loc.T("  ├ 앱·프로세스 강제 종료"),
                () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v);
            AddConfirmChild(Loc.T("  ├ 파일 덮어쓰기"),
                () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v);
            AddConfirmChild(Loc.T("  ├ 키보드 입력 보조 (대신 타이핑·단축키)"),
                () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v);
            AddConfirmChild(Loc.T("  └ 캐릭터·생각·관찰 모드 변경 확인"),
                () => A.jarvis.confirmMascotMode, v => A.jarvis.confirmMascotMode = v);
            SetConfirmChildrenEnabled(A.jarvis.confirmMaster);

            // 마스터와 독립 — AddConfirmChild가 아니라 일반 행이라 '한 번 더 묻기'를 꺼도 조작 가능하고 회색이 되지 않는다.
            SubHeader(Loc.T("위 설정과 무관하게 항상 묻기"));
            ToggleRow(Loc.T("PowerShell·명령 실행"),
                () => A.jarvis.confirmPowershell, v => A.jarvis.confirmPowershell = v);
            ToggleRow(Loc.T("앱 종료·재시작"),
                () => A.jarvis.confirmAppExit, v => A.jarvis.confirmAppExit = v);
            NoteText(Loc.T("되돌릴 수 없어서 '한 번 더 묻기'를 꺼도 항상 물어봅니다"));

            SubHeader(Loc.T("확인 방식"));
            Cycle(Loc.T("확인 대기 시간"), WaitOptions, Loc.T("초"),
                () => A.jarvis.confirmWaitSec, v => A.jarvis.confirmWaitSec = v);
            ToggleRow(Loc.T("입력창·음성 \"응/아니\"로 답하기 허용"),
                () => A.jarvis.textConfirm, v => A.jarvis.textConfirm = v);
            ToggleRow(Loc.T("확인 패널에 \"네, 다시 묻지 않기\" 버튼 표시 — 끄면 기억한 허용도 적용하지 않음"),
                () => A.jarvis.confirmRemember, v => A.jarvis.confirmRemember = v);
        }

        /// <summary>4) 한도 + 5) 실행 기록.</summary>
        void BuildLimitsAndHistoryRows()
        {
            Header(Loc.T("한도"));
            Cycle(Loc.T("한 턴 최대 도구 호출 수"), MaxCallOptions, Loc.T("회", ctx: "도구 호출"),
                () => A.jarvis.maxCalls, v => A.jarvis.maxCalls = v);
            Cycle(Loc.T("도구 실행 타임아웃"), TimeoutOptions, Loc.T("초"),
                () => A.jarvis.toolTimeoutSec, v => A.jarvis.toolTimeoutSec = v);

            // 5) 기록
            Header(Loc.T("기록"));
            ToggleRow(Loc.T("실행 로그를 로그창에 표시"),
                () => A.jarvis.showInLog, v => A.jarvis.showInLog = v);
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });
            _history = NoteText("—");
            Row(Loc.T("기억한 허용 (다시 묻지 않기)"), Loc.T("모두 지우기"), () => { _allow?.Clear(); PaintAllow(); });
            _allowNote = NoteText("—");
        }

        /// <summary>5.4) 파일 색인 + 5.5) 사용자 별칭.</summary>
        void BuildFileIndexAndAliasRows()
        {
            // 5.4) 파일 색인 (2026-08-28) — Everything 원리 자체 구현. 적용은 확인 커밋 시
            // (JarvisHost.ApplyFileIndexSettings — SettingsCommitted 구독, 바뀐 경우에만 재기동).
            Header(Loc.T("파일 색인"));
            ToggleRow(Loc.T("파일 이름 색인 사용 — \"찾아줘\"가 미리 만든 색인에서 즉시 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v);
            ToggleRow(Loc.T("  ├ 범위를 모든 드라이브로 넓히기 — 고정 드라이브 전체 (첫 색인 오래 걸림)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v);
            ToggleRow(Loc.T("  └ 상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v);
            NoteText(Loc.T("색인이 꺼져 있거나 범위 밖 폴더는 예전처럼 실시간으로 훑습니다. 개발 폴더 노이즈(.git·node_modules·Library·venv·Temp·Logs·Build 등)와 숨김 폴더는 색인에서 제외됩니다 — 같은 이름의 일반 폴더도 함께 빠지니 참고하세요."));

            // 5.5) 사용자 별칭 (2026-08-28) — 내장 별칭·시작 메뉴 검색보다 우선하는 개인 등록표
            Header(Loc.T("사용자 별칭"));
            Row(Loc.T("자주 쓰는 사이트·앱 직접 등록"), Loc.T("파일 편집"), () =>
            {
                var r = OpenMascotAI.Jarvis.Tools.UserAliases.OpenForEdit();
                if (!r.Ok) Debug.LogWarning("[JarvisTab] 별칭 파일 열기 실패: " + r.Error + " — " + r.Output);
            });
            NoteText(Loc.T("메모장이 열리면 \"이름 = 대상\" 형식으로 한 줄씩 적고 저장하세요. 대상이 https:// 주소면 사이트, 실행 파일 경로면 앱으로 동작하고, 저장하면 바로 반영됩니다. 예: 치지직생방 = https://chzzk.naver.com/lives. 캐릭터에게 \"이 주소를 ○○로 등록해 둬\"라고 말해도 됩니다(항상 확인창을 거칩니다)."));
        }

        /// <summary>6) 고급.</summary>
        void BuildAdvancedRows()
        {
            Header(Loc.T("고급"));
            ToggleRow(Loc.T("도구 턴에 페르소나 LoRA 사용"),
                () => A.jarvis.useLora, v => A.jarvis.useLora = v);
            NoteText(Loc.T("재학습(도구 샘플 포함) LoRA면 켠 채로 두세요 — 도구 데이터 없이 학습한 구 LoRA일 때만 끕니다(그쪽은 도구 호출을 억누름: 실측 Gemma4 0/20 · Qwen3.8 2/20)"));
        }

        /// <summary>마스터 종속 토글 행 — 토글과 라벨을 목록에 넣어 SetConfirmChildrenEnabled가 함께 잠근다.</summary>
        void AddConfirmChild(string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set);
            if (t == null) return;
            _confirmChildren.Add(t);
            var lbl = t.transform.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (lbl != null) _confirmChildLabels.Add(lbl);
        }

        /// <summary>마스터가 꺼지면 하위 그룹 토글은 의미가 없다 — 조작 차단 + 라벨 흐리게(회색 처리).</summary>
        void SetConfirmChildrenEnabled(bool on)
        {
            for (int i = 0; i < _confirmChildren.Count; i++)
                if (_confirmChildren[i] != null) _confirmChildren[i].interactable = on;
            for (int i = 0; i < _confirmChildLabels.Count; i++)
                if (_confirmChildLabels[i] != null) _confirmChildLabels[i].color = on ? UiTheme.TextPrimary : UiTheme.TextSecondary;
        }

        // ── 행 헬퍼 ──────────────────────────────────────────────────────────
        /// <summary>템플릿을 카드 아래에 복제·활성화한다.</summary>
        RectTransform CloneRow(RectTransform template, string name)
        {
            var go = Instantiate(template.gameObject, _card);
            go.name = name;
            go.SetActive(true);
            return (RectTransform)go.transform;
        }

        /// <summary>런타임 제거 — 같은 프레임의 레이아웃 계산에서 빠지도록 먼저 비활성화한 뒤 파괴한다.</summary>
        static void Kill(Transform t)
        {
            if (t == null) return;
            t.gameObject.SetActive(false);
            Destroy(t.gameObject);
        }

        /// <summary>행의 "Label" TMP.</summary>
        static TMP_Text LabelOf(Transform row) => row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();

        /// <summary>구역 제목 — 버튼 없는 40px 행, 액센트 볼드.</summary>
        void Header(string text)
        {
            var row = CloneRow(_rowTemplate, "Header_" + text);
            row.sizeDelta = new Vector2(row.sizeDelta.x, 40f);
            Kill(row.Find(JarvisTabNames.Button));
            var tmp = LabelOf(row);
            if (tmp == null) return;
            tmp.text = text;
            tmp.color = UiTheme.Accent;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = UiTheme.FontHeading;
        }

        /// <summary>소구역 제목 — Header 한 단계 아래(34px, 회색 볼드 본문 크기). 항목이 많은 구역을 성격별로 묶는다.</summary>
        void SubHeader(string text)
        {
            var row = CloneRow(_rowTemplate, "SubHeader_" + text);
            row.sizeDelta = new Vector2(row.sizeDelta.x, 34f);
            Kill(row.Find(JarvisTabNames.Button));
            var tmp = LabelOf(row);
            if (tmp == null) return;
            tmp.text = text;
            tmp.color = UiTheme.TextSecondary;
            tmp.fontStyle = FontStyles.Bold;
            tmp.fontSize = UiTheme.FontBody;
        }

        /// <summary>라벨+스위치 행 — ToggleWidget으로 BindingSet에 등록한다(확인/취소를 따른다). 만든 Toggle을 돌려준다(템플릿 결손이면 null).</summary>
        /// <param name="onBound">등록된 Binding을 받아 둘 곳(선택) — 나중에 그 줄만 다시 읽고 싶을 때.</param>
        Toggle ToggleRow(string label, Func<bool> get, Action<bool> set, Action<bool> onChanged = null,
                         Action<Binding<bool>> onBound = null)
        {
            var row = CloneRow(_toggleTemplate, "Toggle_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var toggle = row.GetComponent<Toggle>();
            if (toggle == null) { Debug.LogWarning("[JarvisTab] 토글 템플릿에 Toggle 없음 — " + label); return null; }
            var binding = _bindings.Add(new ToggleWidget(toggle), get, set, onChanged);
            onBound?.Invoke(binding);
            return toggle;
        }

        /// <summary>라벨+순환 버튼 행 — CycleButtonWidget으로 BindingSet에 등록(누를 때마다 다음 후보값).</summary>
        void Cycle(string label, int[] options, string suffix, Func<int> get, Action<int> set)
        {
            var row = CloneRow(_rowTemplate, "Cycle_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var btn = row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            var btnLabel = btn != null ? btn.GetComponentInChildren<TMP_Text>(true) : null;
            if (btn == null || btnLabel == null) { Debug.LogWarning("[JarvisTab] 순환 버튼 결손 — " + label); return; }
            btnLabel.color = UiTheme.TextPrimary;
            _bindings.Add(new CycleButtonWidget(btn, btnLabel, options, suffix), get, set);
        }

        /// <summary>라벨+동작 버튼 행(바인딩 없음) — 지우기·파일 편집 같은 즉시 동작.</summary>
        void Row(string label, string buttonText, Action onClick)
        {
            var row = CloneRow(_rowTemplate, "Row_" + label);
            var tmp = LabelOf(row);
            if (tmp != null) tmp.text = label;
            var btn = row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (btn == null) { Debug.LogWarning("[JarvisTab] 행 버튼 결손 — " + label); return; }
            var btnLabel = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnLabel != null) { btnLabel.text = buttonText; btnLabel.color = UiTheme.TextPrimary; }
            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        /// <summary>여러 줄 안내문 — 버튼을 지우고 라벨을 줄바꿈으로 바꾼 뒤, 행 높이를 내용에 맞춰 늘린다
        /// (카드 VLG는 childControlHeight=0이라 행의 sizeDelta.y를 그대로 쓴다 — 디버그 탭 MeasureResultRow와 같은 방식).</summary>
        TMP_Text NoteText(string text)
        {
            var row = CloneRow(_rowTemplate, "Note");
            Kill(row.Find(JarvisTabNames.Button));
            var tmp = LabelOf(row);
            if (tmp == null) return null;
            tmp.text = text;
            tmp.color = UiTheme.TextSecondary;
            tmp.fontSize = UiTheme.FontMedium;
            tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.margin = new Vector4(16f, 6f, 16f, 6f);
            tmp.raycastTarget = false;

            var vlg = row.gameObject.AddComponent<VerticalLayoutGroup>();   // 자식 TMP의 preferredHeight를 행 높이로 전달
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.padding = new RectOffset(0, 0, 0, 0);
            var fitter = row.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 40f;
            return tmp;
        }

        // ── 실행 기록 ────────────────────────────────────────────────────────
        /// <summary>"다시 묻지 않기"로 기억한 (도구, 대상) 목록 — 건수와 앞 몇 개.</summary>
        void PaintAllow()
        {
            if (_allowNote == null) return;
            var all = _allow?.All;
            if (all == null || all.Count == 0) { _allowNote.text = Loc.T("기억한 허용 없음"); return; }
            var sb = new StringBuilder();
            sb.Append(Loc.F("{0}건: ", all.Count));
            for (int i = 0; i < all.Count && i < 8; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(JarvisConfirmAllow.Describe(all[i]));
            }
            if (all.Count > 8) sb.Append(" …");
            _allowNote.text = sb.ToString();
        }

        /// <summary>최근 실행 기록을 한 줄씩 표시(허용 목록도 함께 갱신). 비면 "—".</summary>
        void PaintHistory()
        {
            PaintAllow();
            if (_history == null) return;
            if (_log == null || _log.Count == 0) { _history.text = "—"; return; }
            var sb = new StringBuilder();
            var entries = _log.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(entries[i].ToString());
            }
            _history.text = sb.ToString();
        }
    }

    /// <summary>JarvisTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용 어셈블리)와 런타임의 경로 계약.</summary>
    static class JarvisTabNames
    {
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨+스위치 행 템플릿.</summary>
        public const string ToggleTemplate = "ToggleTemplate";
        /// <summary>행 라벨 오브젝트 이름.</summary>
        public const string Label = "Label";
        /// <summary>행 버튼 오브젝트 이름.</summary>
        public const string Button = "ResetButton";
    }
}
