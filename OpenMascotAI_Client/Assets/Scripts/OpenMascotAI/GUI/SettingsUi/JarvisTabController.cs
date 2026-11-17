// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/JarvisTabController.cs
// 설정창 '자비스' 탭 컨트롤러 — 템플릿 행을 복제해 기본 구역(자비스 모드·예시·한 번 더 묻기·예약·메모 목록 — F15, .Lists 조각)을 위에, 고급 구역(도구 허용·기록·
// 사용자 별칭·한도·파일 색인·캐릭터 말투)을 아래에 쌓고 BindingSet에 등록한다(스펙 2026-10-16 character-app-ui §3-3, 캐릭터 앱 C4b — 구역 안의 고급 줄인 묻기 세부는
// 그 구역 맨 아래 "고급" 소제목 밑, 하위 칸은 '├/└' 기호 대신 들여쓰기). 자비스 동작·저장값(캐릭터 말투 쓰기 포함)은 그대로 — 자리·이름·안내 글만 바꿨다.
// 모드 구역은 씬 카드 머리('자비스 모드')가 머리 구실을 해 코드 머리를 따로 두지 않고, 마스터에 딸린 하위 칸 묶음(묻기 세부·파일 색인 범위)은 같은 도우미
// (ChildGroup)가 마스터가 꺼지면 잠그고 흐리게 한다(C4b 검토 후속, 캐릭터 앱 C4cd Task 0). '자비스 모드 켜기' 줄은 [확인] 없이 바로 저장해 줄 옆에 '바로 저장'
// 표시를 단다(SaveInstantlyBadges — 캐릭터 앱 C5). '다시 묻지 않기'로 허용한 것 [모두 지우기]는 목록 아래 확인 카드를 거친다(캐릭터 앱 C6).
// UiRuntimeBootstrap.Jarvis가 페이지에 AddComponent 후 Bind를 부르고, 트레이 토글은 RefreshMaster로 마스터 한 줄만 되읽는다.
// EN: Settings 'Jarvis' tab: clones baked row templates into the mode/tool-permission/confirm/limit/history rows and
//     registers them in the BindingSet. Attached and bound by UiRuntimeBootstrap.Jarvis; the tray calls RefreshMaster.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 '자비스' 탭 — 모드 마스터 · 도구 허용 16종(기억 포함, S9) · 한 번 더 묻기(안전 등급) · 한도 · 실행 기록 · 고급 · 예시 문구.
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
    public sealed partial class JarvisTabController : MonoBehaviour
    {
        /// <summary>바인딩 대상 설정(Draft 편집 중엔 Draft). 마스터만 예외로 S.Current에 직접 쓴다.</summary>
        static AppSettings A => S.Active;

        // 순환 버튼 후보값: 확인 대기 초·한 턴 도구 호출 수·도구 타임아웃 초
        static readonly int[] WaitOptions = { 15, 30, 60, 120 };
        static readonly int[] MaxCallOptions = { 1, 2, 4, 6, 8 };
        static readonly int[] TimeoutOptions = { 15, 30, 60, 120, 300 };
        /// <summary>하위 칸(마스터에 딸린 묻기 세부·파일 색인 범위) 라벨의 왼쪽 들여쓰기(px) — 옛 '├/└' 기호를 대신한다(스펙 §3-3).</summary>
        const float ChildIndent = 24f;

        Transform _card;
        RectTransform _rowTemplate, _toggleTemplate;
        BindingSet _bindings;
        // 최근 실행 기록(JarvisHost.ExecutionLog)
        JarvisExecutionLog _log;
        // "다시 묻지 않기"로 기억한 허용 목록
        JarvisConfirmAllow _allow;
        TMP_Text _allowNote;
        // 그 목록 [모두 지우기]의 인라인 확인 카드(캐릭터 앱 C6 — 없으면 null: 지우지 않는다)
        GameObject _allowConfirm;
        int _allowConfirmCount;   // 확인 카드를 펼칠 때 적은 수 — 목록이 그 수와 달라지면 카드를 접는다(C5·C6 검토 후속 I2)
        /// <summary>그 확인 카드 이름 — 하단 줄 규칙이 아는 꼴("…ConfirmCard").</summary>
        const string AllowClearConfirmName = "AllowClearConfirmCard";
        Action _onMasterChanged;
        PageVisibilityRelay _relay;
        TMP_Text _history;
        Binding<bool> _masterBinding;
        Toggle _masterToggle;         // 마스터 토글 자체 — 비루프백 동의 확인에서 켬/끔을 직접 되돌린다(부록 S14 ④)
        // 원격 서버 동의는 세션 전용(저장 안 함) — 도구 실행 경로(디스패처)와 같은 값을 보도록 RuntimeState.JarvisRemoteConsentHost에 둔다(검토 3).
        TMP_Text _remoteWarn;         // "다른 기기 서버" 경고 한 줄 — 서버 주소가 바뀌면 탭이 다시 보일 때 갱신(검토 3)
        GameObject _remoteWarnRow;    // 위 경고의 행(루프백이면 숨긴다)
        // 마스터 토글에 딸린 하위 칸 묶음 — 마스터 OFF면 잠그고 회색으로('한 번 더 묻기' 세부·파일 색인 범위 — ChildGroup)
        readonly ChildGroup _confirmGroup = new ChildGroup();
        readonly ChildGroup _fileIndexGroup = new ChildGroup();
        // 단계 표지 구역(BeginSection, 스펙 2026-10-16 character-app-ui §4-4) — 지금 쌓는 구역의 SettingLevels Id와 그 구역 첫 줄의 자리(카드 직계 자식 번호)
        string _sectionId;
        int _sectionStart;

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

            // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11과 같은 규칙)
            if (!page.TryGetComponent(out _relay)) _relay = page.gameObject.AddComponent<PageVisibilityRelay>();
            _relay.VisibilityChanged += OnVisibility;
            if (_log != null) _log.Changed += OnLogChanged;
            PaintHistory();
        }

        /// <summary>가시성·실행 기록·저장소 변경 구독 해제.</summary>
        void OnDestroy()
        {
            if (_relay != null) _relay.VisibilityChanged -= OnVisibility;
            if (_log != null) _log.Changed -= OnLogChanged;
            UnbindLists();
        }

        /// <summary>
        /// 자비스 마스터 토글 한 줄만 저장값에서 다시 읽는다 — 트레이·우클릭 메뉴가 jarvis.enabled를
        /// 바꿨을 때 설정창이 열려 있으면 즉시 보이게 하려고 쓴다. 설정창 전체를 되돌리는
        /// BindingSet.LoadAll과 달리 편집 중인 다른 값은 건드리지 않는다.
        /// </summary>
        public void RefreshMaster() => _masterBinding?.LoadFromSource();

        /// <summary>탭이 보이면 기록·허용 목록·예약·메모 목록을 다시 칠한다.</summary>
        void OnVisibility(bool visible) { if (visible) { PaintHistory(); RefreshRemoteWarning(); PaintLists(); } }
        /// <summary>실행 기록 변경 — 탭이 보일 때만 다시 칠한다.</summary>
        void OnLogChanged() { if (_relay == null || _relay.IsVisible) PaintHistory(); }

        // ── 행 구성 ──────────────────────────────────────────────────────────
        /// <summary>
        /// 기본 구역을 위로, 고급 구역을 그 아래로(스펙 2026-10-16 character-app-ui §3-3 — 고급을 끄면 아래 구역이 통째로 숨는다): 켤까 → 예시 → 언제 물어볼까 →
        /// 무엇이 남았나(예약·메모) | 무엇을 시킬까(도구 허용) → 기록 → 별칭 → 얼마나(한도) → 파일 색인 → 캐릭터 말투.
        /// 예시가 모드 바로 다음인 이유(2026-09-09 피드백 유지): 탭을 열자마자 "이게 뭘 해 주는 기능인지"가 보여야 한다 — 스위치 한 줄 뒤라
        /// 스크롤 없이 함께 보인다. 큰 구역은 Header, 그 안의 묶음은 SubHeader로 두 단계만 쓴다.
        /// </summary>
        void BuildRows()
        {
            // 구역마다 단계 표지 Id(Settings/SettingLevels.Ids, 스펙 2026-10-16 character-app-ui §4-4) — 구역 머리·안내 글도 같은 단계가 된다.
            // 모드·예시·한 번 더 묻기(머리·켜기)·예약·메모 목록은 기본, 나머지는 고급. 한 구역 안의 고급 줄은 그 메서드 안에서 구역을 바꾼다(묻기 세부).
            BeginSection(SettingLevels.Ids.JarvisMode); BuildModeAndExamples();
            BeginSection(SettingLevels.Ids.JarvisConfirm); BuildConfirmRows();
            BeginSection(SettingLevels.Ids.JarvisLists); BuildListRows();   // 예약·메모 목록(F15, JarvisTabController.Lists) — 내용은 BindLists 뒤에 채운다
            // ── 여기부터 고급 구역(머리째 숨는다 — 구역 머리가 곧 카드 머리 구실이라 "고급" 소제목은 두지 않는다) ──
            BeginSection(SettingLevels.Ids.JarvisTools); BuildToolPermissionRows();
            BeginSection(SettingLevels.Ids.JarvisHistory); BuildHistoryRows();
            BeginSection(SettingLevels.Ids.JarvisAlias); BuildAliasRows();
            BeginSection(SettingLevels.Ids.JarvisLimits); BuildLimitRows();
            BeginSection(SettingLevels.Ids.JarvisFileIndex); BuildFileIndexRows();
            BeginSection(SettingLevels.Ids.JarvisStyle); BuildStyleRows();
            BeginSection(null);   // 마지막 구역 닫기
        }

        /// <summary>
        /// 지금 구역을 닫고(구역을 연 뒤 카드에 생긴 직계 자식 모두에 그 Id로 표지 — SettingsViewFilter.TagCodeRow) 새 구역을 연다. id가 null이면 닫기만.
        /// 행·안내 글·목록 상자(List_*)가 모두 카드 직계 자식이라 만든 방법과 상관없이 같은 표지를 받는다.
        /// </summary>
        void BeginSection(string id)
        {
            if (_sectionId != null)
                for (int i = _sectionStart; i < _card.childCount; i++)
                    SettingsViewFilter.TagCodeRow(_card.GetChild(i).gameObject, _sectionId);
            _sectionId = id;
            _sectionStart = _card.childCount;
        }

        /// <summary>1) 자비스 모드 — 첫 설명 + 마스터 한 줄 + 2) 예시 문구.</summary>
        void BuildModeAndExamples()
        {
            // 1) 자비스 모드 — 머리는 씬 카드 머리('자비스 모드')다: 코드로 같은 머리를 또 달면 "자비스 모드 / 자비스 모드"로 겹쳐 보인다(C4b 검토 후속 —
            //    캐릭터 앱 C4cd Task 0). 고유 기능 이름이라 그 머리 바로 아래 한 줄 설명을 단다(공통 설계 §5-2, 스펙 §3-3·§14-12 — 머리는 짧게, 설명은 줄로).
            NoteText(Loc.T("말로 컴퓨터 일을 시켜요."));
            _masterToggle = ToggleRow(Loc.T("자비스 모드 켜기"),
                () => S.Current != null && S.Current.jarvis.enabled,
                v =>
                {
                    // 부록 S14 ④·검토 1 — 서버가 다른 기기이고 이 세션에 그 주소 동의가 없으면 켤 때 동의를 받는다. 받기 전에는 켜지 않는다.
                    if (v && RemoteJarvisConsent.NeedsConsent(CurrentServerHost(), RuntimeState.JarvisRemoteConsentHost))
                    {
                        if (_masterToggle != null) _masterToggle.SetIsOnWithoutNotify(false);
                        RequestRemoteConsentThenEnable();
                        return;
                    }
                    SetMaster(v);
                },
                onBound: b => _masterBinding = b);   // 트레이 토글이 이 한 줄만 다시 읽는다(RefreshMaster)
            // 이 줄은 [확인] 없이 바로 저장한다(SetMaster) — 줄 옆(스위치 바로 왼쪽)에 '바로 저장' 표시와 풍선 도움말을 단다(캐릭터 앱 C5, 스펙 §3-3·§9-1 ⑦ — 풍선은
            // AddToRow가 그 자리에서 단다: 캐릭터 앱 C9, C5·C6 검토 후속 M9). 그래서 아래 안내 줄은 "바로 저장돼요"를 되풀이하지 않고 다른 길만 알린다.
            // 서버 대화 길이 안내는 고급 '한도' 구역으로 옮겼다.
            SaveInstantlyBadges.AddToRow(_masterToggle != null ? (RectTransform)_masterToggle.transform : null);
            NoteText(Loc.T("트레이·우클릭 메뉴에서도 켜고 끌 수 있어요."));
            // "다른 기기 서버" 경고 한 줄(부록 S14 ④) — 항상 만들어 두고 루프백이면 숨긴다. 서버 주소가 바뀌면 탭이 다시 보일 때 갱신(검토 3).
            _remoteWarn = NoteText("—");
            if (_remoteWarn != null) { _remoteWarn.color = UiTheme.Accent; _remoteWarnRow = RowOf(_remoteWarn); }
            RefreshRemoteWarning();

            // 2) 예시 — 기능 소개를 겸한다(모드 스위치 바로 아래, 스크롤 없이 보이는 자리)
            BeginSection(SettingLevels.Ids.JarvisExamples);
            Header(Loc.T("이런 말을 할 수 있어요"));
            // 예시는 하는 일 묶음마다 한 줄(점검 2026-11-17 CU-09 — 열다섯 개가 가운뎃점으로 이어진 한 문단이라 읽히지 않았다). 예시 자체는 그대로다.
            NoteText(Loc.T("앱·창: “메모장 켜줘” · “크롬 창 왼쪽으로 붙여” · “유튜브 열어줘”\n파일·웹: “바탕화면 보고서 찾아줘” · “이 폴더 zip으로 묶어” · “이 페이지 요약해줘”\n소리·화면: “볼륨 30으로” · “소리 헤드셋으로 바꿔줘” · “지금 화면에 뭐 떠 있어?” · “컴퓨터 잠가”\n알림·메모: “10분 타이머” · “매일 아침 9시에 물 마시라고 알려줘” · “클립보드 내용 메모해 둬”\n되돌리기·묶기: “방금 한 거 취소해” · “방금 한 것들을 출근 모드로 저장해”"));
        }

        /// <summary>
        /// 지금 연결 대상 서버 주소 — ServerClient가 URL을 만든 주소(없으면 설정값). 디스패처의 "도구 실행 전 동의"와 같은 기준을 쓴다(검토 3).
        /// 설정창에서 서버 주소를 편집 중이어도 적용 전에는 기존 연결 대상이 기준이다.
        /// </summary>
        static string CurrentServerHost()
        {
            var sc = OpenMascotAI.GUI.GameManager.Instance != null ? OpenMascotAI.GUI.GameManager.Instance.ServerClient : null;
            if (sc != null) return sc.ConnectedHost ?? "";
            return S.Current != null && S.Current.server != null ? S.Current.server.ip ?? "" : "";
        }

        /// <summary>마스터 토글 값을 저장하고 즉시 반영한다(설정창 편집 중이면 Draft에도 — 확인 때 되돌아가지 않게).</summary>
        void SetMaster(bool v)
        {
            S.EnsureInitialized();
            S.Current.jarvis.enabled = v;
            if (A != S.Current) A.jarvis.enabled = v;
            S.Save();
            _onMasterChanged?.Invoke();
        }

        /// <summary>NoteText가 만든 라벨의 행(카드의 직계 자식) — 숨기고 보일 때 쓴다. 못 찾으면 null.</summary>
        GameObject RowOf(TMP_Text label)
        {
            var t = label != null ? label.transform : null;
            while (t != null && t.parent != null && t.parent != _card) t = t.parent;
            return t != null && t.parent == _card ? t.gameObject : null;
        }

        /// <summary>경고 한 줄 갱신 — 연결 대상이 다른 기기면 주소와 함께 보이고, 루프백이면 숨긴다(검토 3).</summary>
        void RefreshRemoteWarning()
        {
            if (_remoteWarn == null) return;
            var ip = CurrentServerHost();
            bool remote = !ServerUrls.IsLoopbackHost(ip);
            if (_remoteWarnRow != null) SettingLevelTag.SetContext(_remoteWarnRow, remote);   // 상황 줄 — 단계 표지와 합친다(스펙 2026-10-16 §4-5)
            if (remote) _remoteWarn.text = Loc.F("주의 — 자비스 서버가 다른 기기({0})에 있어요. 켜면 그 기기가 이 PC의 앱·파일·전원을 조종할 수 있어요.", ip.Trim());
        }

        /// <summary>동의 실패 안내를 경고 줄에 띄운다(설정창 안에서 바로 보이게) — 다음에 탭이 다시 보이면 원래 경고로 돌아간다.</summary>
        void ShowRemoteNotice(string text)
        {
            if (_remoteWarn != null)
            {
                _remoteWarn.text = text;
                if (_remoteWarnRow != null) SettingLevelTag.SetContext(_remoteWarnRow, true);
            }
            Debug.Log("[JarvisTab] " + text);
        }

        /// <summary>
        /// 다른 기기 서버에 자비스를 켜기 전 동의를 받는다(부록 S14 ④). 승인하면 그제서야 켜고 세션 동의를 기록한다(저장 안 함).
        /// fail-closed(검토 1) — 확인 패널을 띄울 수 없거나(호스트 없음·패널 결손) 예외로 답을 못 받으면 켜지 않고 토글을 되돌린 뒤 안내한다.
        /// 판정 규칙은 RemoteJarvisConsent.Decide(테스트 대상) 하나에 모은다.
        /// </summary>
        async void RequestRemoteConsentThenEnable()
        {
            var ip = CurrentServerHost();
            var host = OpenMascotAI.GUI.GameManager.Instance != null ? OpenMascotAI.GUI.GameManager.Instance.JarvisHost : null;
            bool canAsk = host != null && host.CanConfirm;
            bool? answer = null;
            if (canAsk)
            {
                var creq = new ConfirmRequest
                {
                    ToolName = "jarvis_enable_remote",   // loc-ignore 내부 식별자
                    Title = Loc.T("정말 할까요?"),
                    Message = Loc.F("자비스 서버가 다른 기기({0})에 있어요. 켜면 그 기기가 이 PC의 앱·파일·전원을 조종할 수 있어요. 켤까요?", string.IsNullOrWhiteSpace(ip) ? Loc.T("원격") : ip.Trim()),
                    Group = JarvisRiskPolicy.RemoteConsentGroup,   // 고위험 — 화자 등록 없으면 음성 승인 불가
                    WaitSec = 30,
                    CanRemember = false,
                };
                try { answer = await host.ConfirmAsync(creq, CancellationToken.None); }
                catch (Exception e) { Debug.LogWarning("[JarvisTab] 원격 동의 확인 실패 — 켜지 않음: " + e.Message); answer = null; }
            }
            switch (RemoteJarvisConsent.Decide(canAsk, answer))
            {
                case RemoteConsentOutcome.Granted:
                    RuntimeState.JarvisRemoteConsentHost = RemoteJarvisConsent.NormalizeHost(ip);   // 세션 전용 — 도구 실행 경로도 같은 값을 본다
                    SetMaster(true);
                    if (_masterToggle != null) _masterToggle.SetIsOnWithoutNotify(true);
                    RefreshRemoteWarning();
                    break;
                case RemoteConsentOutcome.Declined:
                    if (_masterToggle != null) _masterToggle.SetIsOnWithoutNotify(false);
                    break;
                default:   // CannotAsk — 물어볼 수 없으면 켜지 않는다
                    if (_masterToggle != null) _masterToggle.SetIsOnWithoutNotify(false);
                    ShowRemoteNotice(Loc.T("확인할 수 없어 켜지 않았어요"));
                    break;
            }
        }

        /// <summary>4) 도구 허용 — 성격별 4묶음(일상 6 · 확인 4 · 메모 4 · 위험 2 = 16종). 기억(memory)은 서버 실행 도구만 있어 chat 페이로드 allow_memory로만 간다(S9).</summary>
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
            ToggleRow(Loc.T("캐릭터 앱 — 보이기·숨기기, 모드·위치·캐릭터 바꾸기, 종료·재시작"),
                () => A.jarvis.allowSelf, v => A.jarvis.allowSelf = v);

            SubHeader(Loc.T("상태 확인·조절"));
            ToggleRow(Loc.T("시스템 — 볼륨·절전·잠금·배터리 확인"),
                () => A.jarvis.allowSystem, v => A.jarvis.allowSystem = v);
            // 실제 display 도구(catalog.py): set_brightness·turn_off_display·list_monitors — 해상도 도구는 없고 야간 모드(set_night_light)는 S9에서 뺐다(D1 확인).
            ToggleRow(Loc.T("디스플레이 — 밝기·화면 끄기·모니터 목록"),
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
            // 기억(S9 F19) — "이거 기억해 둬"·"그거 잊어 줘"를 서버가 직접 처리한다(remember_fact·forget_fact, 기본 켬 — 서버 기본과 같다).
            ToggleRow(Loc.T("기억 — 말로 기억해 두게 하거나 잊게 하기"),
                () => A.jarvis.allowMemory, v => A.jarvis.allowMemory = v);

            SubHeader(Loc.T("조심해서 쓰는 것"));
            ToggleRow(Loc.T("입력 보조 — 대신 타이핑·단축키 누르기"),
                () => A.jarvis.allowInput, v => A.jarvis.allowInput = v);
            // "항상 확인"은 사실이 아니다 — 실행 전 확인은 아래 'PowerShell·명령 실행' 토글을 따르고 끌 수 있다(D1 확인). 토글로 끌 수 없는 확인은
            // alias_register 그룹(별칭 등록 register_alias, 루틴 저장·삭제 routine save/delete — AppSettings.ShouldConfirm)뿐이다.
            ToggleRow(Loc.T("셸 — PowerShell·cmd (기본 꺼짐)"),
                () => A.jarvis.allowShell, v => A.jarvis.allowShell = v);
        }

        /// <summary>
        /// 3) 한 번 더 묻기(모드 바로 다음 — 안전 설정을 도구 허용보다 먼저 본다) — 마스터(기본) 아래 "고급" 소제목 밑에 묻기 세부: 마스터에 딸린 여섯(들여쓰기) /
        /// 마스터와 따로 / 확인 방식 세 묶음(스펙 §3-3·§14-24 — 런타임이 끼우는 "고급" 소제목과 같은 모양의 소구역 제목).
        /// </summary>
        void BuildConfirmRows()
        {
            Header(Loc.T("한 번 더 묻기 (안전 등급)"));
            ToggleRow(Loc.T("되돌리기 어려운 일은 한 번 더 묻기"),
                () => A.jarvis.confirmMaster,
                v => A.jarvis.confirmMaster = v,
                onChanged: _confirmGroup.SetEnabled);
            BeginSection(SettingLevels.Ids.JarvisConfirmDetail);   // 여기부터 묻기 세부 — 고급(스펙 §3-3)
            SubHeader(Loc.T("고급"));
            AddChild(_confirmGroup, Loc.T("전원·네트워크 토글 (잠금·절전·Wi-Fi 끄기 등)"),
                () => A.jarvis.confirmPower, v => A.jarvis.confirmPower = v);
            AddChild(_confirmGroup, Loc.T("휴지통 이동·비우기·메모 삭제"),
                () => A.jarvis.confirmRecycle, v => A.jarvis.confirmRecycle = v);
            AddChild(_confirmGroup, Loc.T("앱·프로세스 강제 종료"),
                () => A.jarvis.confirmForceKill, v => A.jarvis.confirmForceKill = v);
            AddChild(_confirmGroup, Loc.T("파일 덮어쓰기"),
                () => A.jarvis.confirmFileOverwrite, v => A.jarvis.confirmFileOverwrite = v);
            AddChild(_confirmGroup, Loc.T("키보드 입력 보조 (대신 타이핑·단축키)"),
                () => A.jarvis.confirmInput, v => A.jarvis.confirmInput = v);
            AddChild(_confirmGroup, Loc.T("캐릭터·생각 모드·리얼톡 변경 확인"),   // '리얼톡' 표기 통일(C16)
                () => A.jarvis.confirmMascotMode, v => A.jarvis.confirmMascotMode = v);
            _confirmGroup.SetEnabled(A.jarvis.confirmMaster);

            // 마스터와 독립 — AddChild가 아니라 일반 행이라 '한 번 더 묻기'를 꺼도 조작 가능하고 회색이 되지 않는다.
            SubHeader(Loc.T("위 설정과 따로 켜고 끄기"));
            // 검토 4 — 이 토글은 PowerShell만이 아니라 부록 S4의 실행·쓰기 확인 전부를 함께 켜고 끈다. 실제 범위를 라벨·부제로 알린다
            // (분리 토글 재설계는 후속).
            ToggleRow(Loc.T("PowerShell·명령 실행·실행 파일 쓰기(파일 보호 포함)"),
                () => A.jarvis.confirmPowershell, v => A.jarvis.confirmPowershell = v);
            NoteText(Loc.T("끄면 PowerShell·명령뿐 아니라 인자를 붙인 앱 실행, 문서·미디어가 아닌 파일 열기, 실행·스크립트 파일 만들기·이름 바꾸기, 시작프로그램·앱 데이터 폴더에 쓰기도 묻지 않고 실행해요."));
            ToggleRow(Loc.T("앱 종료·재시작"),
                () => A.jarvis.confirmAppExit, v => A.jarvis.confirmAppExit = v);
            NoteText(Loc.T("되돌릴 수 없어서 '한 번 더 묻기'를 꺼도 물어봐요"));
            // 어떤 토글로도 끌 수 없는 확인은 alias_register 그룹뿐(AppSettings.ShouldConfirm) — 별칭 등록(register_alias)과 루틴 저장·삭제(RoutineTools risk).
            // 이 그룹은 '다시 묻지 않기'로 기억할 수 있어(JarvisConfirmAllow.CanRememberGroup) 기억한 대상만 다시 묻지 않는다. 셸 라벨의 "항상 확인"을 지운 대신 여기서 알린다(D1 확인).
            NoteText(Loc.T("사용자 별칭 등록과 루틴 저장·삭제는 위 설정과 상관없이 늘 물어봐요('다시 묻지 않기'로 기억한 대상만 빼고)."));

            SubHeader(Loc.T("확인 방식"));
            Cycle(Loc.T("확인 대기 시간"), WaitOptions, Loc.T("초"),
                () => A.jarvis.confirmWaitSec, v => A.jarvis.confirmWaitSec = v);
            ToggleRow(Loc.T("입력창·음성 \"응/아니\"로 답하기 허용"),
                () => A.jarvis.textConfirm, v => A.jarvis.textConfirm = v);
            ToggleRow(Loc.T("\"네, 다시 묻지 않기\" 버튼 보이기 — 끄면 기억한 허용도 안 써요"),
                () => A.jarvis.confirmRemember, v => A.jarvis.confirmRemember = v);
        }

        /// <summary>6) 실행 기록(고급) — 개발자 도구 탭의 기록에 남기기·최근 실행 기록·'다시 묻지 않기'로 허용한 것.</summary>
        void BuildHistoryRows()
        {
            Header(Loc.T("기록"));
            // 켜면 실행 기록 줄을 개발자 도구 탭의 기록(DebugLog)에도 남긴다 — 옛 이름 '로그창'은 그 기록 화면이었다(스펙 §3-3)
            ToggleRow(Loc.T("실행 기록을 개발자 도구에 남기기"),
                () => A.jarvis.showInLog, v => A.jarvis.showInLog = v);
            Row(Loc.T("최근 실행 기록 (20건)"), Loc.T("지우기"), () => { _log?.Clear(); PaintHistory(); });   // 진단용 기록 — 확인 없이(스펙 §9-3)
            _history = NoteText(Loc.T("아직 없어요"));
            // [모두 지우기]는 바로 지우지 않고 목록 아래 확인 카드를 펼친다 — 기억한 수와, 지우면 다음부터 다시 묻는다는 것(스펙 §9-2, 캐릭터 앱 C6)
            Row(Loc.T("'다시 묻지 않기'로 허용한 것"), Loc.T("모두 지우기"), OnAllowClearClicked);
            _allowNote = NoteText("—");
            BuildAllowClearConfirm();
        }

        /// <summary>
        /// 허용 목록 [모두 지우기]의 인라인 확인 카드 — 일반 탭 '설정 초기화' 확인 카드를 복제해 이 카드(자비스 탭 카드) 안, 허용 목록 줄 바로 아래에 둔다(GUI/Widgets/
        /// InlineConfirmCard — 카드의 세로 레이아웃이 줄 높이를 정하지 않아 복제본이 제 높이를 맞춘다; 기록 구역 안이라 그 구역의 고급 표지를 함께 받는다). 글은
        /// Settings/ConfirmText(수는 펼칠 때 넣는다), 확인 글자는 보통 색(지워도 다음부터 다시 물을 뿐 — 스펙 표에 빨강이 아니다). 만들지 못하면 null — 그때 [모두 지우기]는
        /// 지우지 않는다(확인 없이 지우는 배선은 만들지 않는다).
        /// </summary>
        void BuildAllowClearConfirm()
        {
            _allowConfirm = OpenMascotAI.GUI.Widgets.InlineConfirmCard.Create(OpenMascotAI.GUI.Widgets.InlineConfirmCard.FindSource(_card), _card, _card.childCount,
                AllowClearConfirmName, ConfirmText.AllowClear(0), ConfirmText.AllowClearOk, ConfirmText.Cancel,
                () => { _allow?.Clear(); PaintAllow(); }, null, danger: false);
            if (_allowConfirm == null)
                Debug.LogWarning("[JarvisTab] '다시 묻지 않기' 모두 지우기 확인 카드를 만들지 못함(일반 탭 ResetConfirmCard 결손) — [모두 지우기]는 지우지 않는다");
        }

        /// <summary>[모두 지우기] — 기억한 것이 있을 때만 그 수로 확인 카드를 펼친다(없으면 목록 줄만 다시 칠한다 — "아직 없어요").</summary>
        void OnAllowClearClicked()
        {
            int count = _allow != null ? _allow.Count : 0;
            if (count == 0) { PaintAllow(); return; }
            ShowAllowClearConfirm(count);
        }

        /// <summary>허용 모두 지우기 확인 카드를 그 수로 펼친다(보이게 스크롤) — [모두 지우기]와 무인 미리보기(-confirmpreview jarvis — 예시 수)가 부른다. 펼친 카드(없으면 null).</summary>
        public GameObject ShowAllowClearConfirm(int count)
        {
            if (_allowConfirm == null) return null;
            _allowConfirmCount = count;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.SetNotice(_allowConfirm, ConfirmText.AllowClear(count));
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Show(_allowConfirm);
            return _allowConfirm;
        }

        /// <summary>8) 한도(고급) — 한 번 맞추면 안 보는 값과 서버의 대화 길이 안내.</summary>
        void BuildLimitRows()
        {
            Header(Loc.T("한도"));
            Cycle(Loc.T("한 번에 할 수 있는 일 수"), MaxCallOptions, Loc.T("회", ctx: "도구 호출"),
                () => A.jarvis.maxCalls, v => A.jarvis.maxCalls = v);
            Cycle(Loc.T("일 하나의 시간 한도"), TimeoutOptions, Loc.T("초"),
                () => A.jarvis.toolTimeoutSec, v => A.jarvis.toolTimeoutSec = v);
            // 대화 길이 안내(D1 확인 — 옛 켜기 줄 안내에서 옮겼다): 서버 기본 컨텍스트(13,312)면 도구 목록 + 대화 기록 3,000이 들어가고, 모자라면 관리 패널
            // '대화 모델' 탭 고급 설정 '성능·메모리'가 알린다(스펙 §3-3). 화면 이름은 Intro/Model/PanelScreens(문구 게이트 ④가 관리 패널 번역과 대조).
            NoteText(Loc.F("서버의 대화 길이 한도는 기본값이면 충분해요. 모자라면 관리 패널 '{0}' 탭의 고급 설정 '{1}'가 알려 줘요.",
                OpenMascotAI.Intro.PanelScreens.ChatModel, OpenMascotAI.Intro.PanelScreens.PerformanceMemory));
        }

        /// <summary>9) 파일 색인.</summary>
        void BuildFileIndexRows()
        {
            // 파일 색인 (2026-08-28) — Everything 원리 자체 구현. 적용은 확인 커밋 시
            // (JarvisHost.ApplyFileIndexSettings — SettingsCommitted 구독, 바뀐 경우에만 재기동).
            Header(Loc.T("파일 색인"));
            // 범위·감시는 색인을 켰을 때만 뜻이 있다 — 묻기 세부와 같은 도우미로 색인을 끄면 잠그고 흐리게(C4b 검토 후속). 처음 모습은 아래 SetEnabled,
            // 창을 열 때·[취소]·부팅(설정 초기화 뒤 포함)에는 마스터 줄의 onChanged(Binding.LoadFromSource가 값을 읽을 때마다 부른다)가 맞춘다.
            ToggleRow(Loc.T("파일 이름 색인 — \"찾아줘\"에 바로 답해요 (기본: 내 폴더 전체)"),
                () => A.jarvis.fileIndexOn, v => A.jarvis.fileIndexOn = v, onChanged: _fileIndexGroup.SetEnabled);
            AddChild(_fileIndexGroup, Loc.T("범위를 모든 드라이브로 넓히기 (첫 색인이 오래 걸려요)"),
                () => A.jarvis.fileIndexAllDrives, v => A.jarvis.fileIndexAllDrives = v);
            AddChild(_fileIndexGroup, Loc.T("상주 감시 — 파일 생성·삭제를 실시간 반영"),
                () => A.jarvis.fileIndexWatch, v => A.jarvis.fileIndexWatch = v);
            _fileIndexGroup.SetEnabled(A.jarvis.fileIndexOn);
            NoteText(Loc.T("색인이 꺼져 있거나 범위 밖인 폴더는 그때그때 훑어요. 개발용 폴더(.git·node_modules 등)와 숨김 폴더는 색인에서 빠져요 — 이름이 같은 일반 폴더도 함께 빠져요."));
        }

        /// <summary>7) 사용자 별칭 (2026-08-28) — 내장 별칭·시작 메뉴 검색보다 우선하는 개인 등록표.</summary>
        void BuildAliasRows()
        {
            Header(Loc.T("사용자 별칭"));
            Row(Loc.T("자주 쓰는 사이트·앱 직접 등록"), Loc.T("파일 편집"), () =>
            {
                // 메모장이 최상위 전체 화면(메인 창) 아래 깔리지 않게 최상위를 먼저 내린다(ExternalLinks, K3 후속 — 설정창을 닫거나 포커스가 돌아오면 되돌린다).
                OpenMascotAI.GUI.Widgets.ExternalLinks.BeforeExternalWindow();
                var r = OpenMascotAI.Jarvis.Tools.UserAliases.OpenForEdit();
                if (!r.Ok) Debug.LogWarning("[JarvisTab] 별칭 파일 열기 실패: " + r.Error + " — " + r.Output);
            });
            NoteText(Loc.T("메모장이 열리면 \"이름 = 대상\" 꼴로 한 줄씩 적고 저장하세요. 대상이 https:// 주소면 사이트, 실행 파일 경로면 앱으로 열리고, 저장하면 바로 반영돼요. 예: 치지직생방 = https://chzzk.naver.com/lives. 캐릭터에게 \"이 주소를 ○○로 등록해 둬\"라고 말해도 돼요(늘 확인 창을 거쳐요)."));
        }

        /// <summary>
        /// 10) 캐릭터 말투(고급, 옛 머리 '고급' — 런타임이 끼우는 "고급" 소제목과 이름이 겹치지 않게, 스펙 §3-3·§14-24). 켜고 끄는 값(jarvis.useLora — 컴퓨터 일 하는 턴에도
        /// 캐릭터 말투 파일을 쓸지)과 그 기본값은 사용자 결정이라 그대로 두고 이름·안내만 쉬운 말로(LoRA는 늘 "캐릭터 말투(LoRA)" — 공통 설계 결정 6).
        /// </summary>
        void BuildStyleRows()
        {
            Header(Loc.T("캐릭터 말투"));
            ToggleRow(Loc.T("컴퓨터 일 할 때도 캐릭터 말투(LoRA) 쓰기"),
                () => A.jarvis.useLora, v => A.jarvis.useLora = v);
            NoteText(Loc.T("보통은 켜 두세요. 컴퓨터 일을 배우지 않은 옛 말투 파일을 쓸 때만 끄세요."));
        }

        /// <summary>마스터에 딸린 하위 토글 행(들여쓰기) — 토글과 라벨을 그 묶음에 넣어 묶음의 SetEnabled가 함께 잠근다(묻기 세부·파일 색인 범위).</summary>
        void AddChild(ChildGroup group, string label, Func<bool> get, Action<bool> set)
        {
            var t = ToggleRow(label, get, set, indent: true);
            if (t == null) return;
            group.Add(t, t.transform.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>());
        }

        /// <summary>
        /// 마스터 토글에 딸린 하위 칸 묶음 — 마스터가 꺼지면 하위 칸은 뜻이 없다: 조작을 막고 라벨을 흐리게(회색) 한다. 마스터 줄의 onChanged에 SetEnabled를 걸면
        /// 바인딩이 값을 읽을 때마다(창 열기·[취소]·부팅) 함께 맞는다. 쓰는 곳: '한 번 더 묻기' 세부 여섯, 파일 색인의 범위·감시(C4b 검토 후속 — 전에는 묻기 세부 전용
        /// 목록 둘과 함수 둘이었고 파일 색인 하위 칸은 색인을 꺼도 잠기지 않았다).
        /// </summary>
        sealed class ChildGroup
        {
            readonly List<Toggle> _toggles = new List<Toggle>();
            readonly List<TMP_Text> _labels = new List<TMP_Text>();

            /// <summary>하위 칸 하나(라벨이 없으면 토글만).</summary>
            public void Add(Toggle toggle, TMP_Text label)
            {
                if (toggle != null) _toggles.Add(toggle);
                if (label != null) _labels.Add(label);
            }

            /// <summary>마스터 값에 맞춰 하위 칸의 조작 가능 여부와 라벨 색을 바꾼다.</summary>
            public void SetEnabled(bool on)
            {
                for (int i = 0; i < _toggles.Count; i++)
                    if (_toggles[i] != null) _toggles[i].interactable = on;
                for (int i = 0; i < _labels.Count; i++)
                    if (_labels[i] != null) _labels[i].color = on ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            }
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
        /// <param name="indent">하위 칸이면 라벨을 ChildIndent만큼 들여 쓴다(옛 '├/└' 기호 대신, 스펙 §3-3).</param>
        Toggle ToggleRow(string label, Func<bool> get, Action<bool> set, Action<bool> onChanged = null,
                         Action<Binding<bool>> onBound = null, bool indent = false)
        {
            var row = CloneRow(_toggleTemplate, "Toggle_" + label);
            var tmp = LabelOf(row);
            if (tmp != null)
            {
                tmp.text = label;
                if (indent) tmp.margin = new Vector4(tmp.margin.x + ChildIndent, tmp.margin.y, tmp.margin.z, tmp.margin.w);
            }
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
        /// <summary>
        /// "다시 묻지 않기"로 기억한 (도구, 대상) 목록 — 건수와 앞 몇 개. 펼쳐 둔 '모두 지우기' 확인의 수가 지금 목록과 다르면(그사이 새로 기억했거나 비었다) 그 카드를
        /// 접는다 — 옛 수로 지우게 묻지 않게(ConfirmText.AllowClearStale, C5·C6 검토 후속 I2 — 기록 구역의 고급 표지를 받으므로 상황으로 접는다).
        /// </summary>
        void PaintAllow()
        {
            var all = _allow?.All;
            if (_allowConfirm != null && SettingLevelTag.IsContextVisible(_allowConfirm) && ConfirmText.AllowClearStale(_allowConfirmCount, all != null ? all.Count : 0))
                SettingLevelTag.SetContext(_allowConfirm, false);
            if (_allowNote == null) return;
            if (all == null || all.Count == 0) { _allowNote.text = Loc.T("아직 없어요"); return; }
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

        /// <summary>최근 실행 기록을 한 줄씩 표시(허용 목록도 함께 갱신). 비면 "아직 없어요"(허용 목록과 같은 말 — 캐릭터 앱 C7, 전에는 '—').</summary>
        void PaintHistory()
        {
            PaintAllow();
            if (_history == null) return;
            if (_log == null || _log.Count == 0) { _history.text = Loc.T("아직 없어요"); return; }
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

    /// <summary>
    /// JarvisTabBaker가 구운 오브젝트 이름 — 베이커(에디터 전용 어셈블리)와 런타임의 경로 계약. 값은 Settings/RowTemplateSource의 별칭이다(다른 기능 다섯이 같은
    /// 견본을 복제한다 — 두 곳에 따로 적으면 어긋날 수 있어 한 곳에서 받는다, C4b 검토 후속).
    /// </summary>
    static class JarvisTabNames
    {
        /// <summary>라벨+버튼 행 템플릿.</summary>
        public const string RowTemplate = RowTemplateSource.RowTemplate;
        /// <summary>라벨+스위치 행 템플릿.</summary>
        public const string ToggleTemplate = RowTemplateSource.ToggleTemplate;
        /// <summary>행 라벨 오브젝트 이름.</summary>
        public const string Label = RowTemplateSource.Label;
        /// <summary>행 버튼 오브젝트 이름.</summary>
        public const string Button = RowTemplateSource.Button;
    }
}
