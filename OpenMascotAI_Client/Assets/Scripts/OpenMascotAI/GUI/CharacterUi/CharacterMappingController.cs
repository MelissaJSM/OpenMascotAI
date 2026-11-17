// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterMappingController.cs
// "표정·모션 설정" 창(옛 '캐릭터 매핑')의 본체 조각(partial) — 필드·Bind(위젯 배선)·수명 콜백·Populate(창 채우기)·레이아웃 재빌드·매니페스트 저장, 그리고 런타임
// 덧붙임(InstallViewExtras — 캐릭터 앱 C8, 스펙 2026-10-16 character-app-ui §7·§9-1 ⑧·§4-7: 제목 옆 '바로 저장'·맨 위 한 줄·상태 줄(결과·고르기 안내 — 기본 보기에서도
// 보인다)·고급 카드 둘(부위별 터치 반응·진단)을 '고급 설정 보기'에 따라). 글과 규칙은 Characters/Ui/MappingWindowModel·MappingNames(순수).
// 나머지 조각: .Expressions(표정 드롭다운·미리보기) / .Motions(체크리스트·부위) / .AutoGenerate(다시 배정·만들기·지우기·확인 카드).
// 창 구조는 CharacterUiBaker가 굽고(재실행 금지 — 글자는 Settings/SettingsLayoutSpec.SceneTexts), UiRuntimeBootstrap.Core가 Bind하며, CharacterCardController.OnOpenMapping이 패널을 켠다.
// EN: Core partial of the character mapping window: fields, Bind (widget wiring), lifecycle, Populate, layout rebuild and
//     manifest save. Sibling partials handle expressions, motion checklists/part groups and auto-generation.
//     Baked by CharacterUiBaker, bound by UiRuntimeBootstrap.Core, opened from the character card.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenMascotAI.Characters;
using OpenMascotAI.Localization;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>
    /// "표정·모션 설정" 창(옛 '캐릭터 매핑' — 스펙 §6.2 매핑 패널). 열릴 때 현재 캐릭터의 매니페스트로 채우고, 모든 변경은
    /// 즉시 저장(lucia.character.json — 제목 옆 '바로 저장'과 맨 위 한 줄이 알린다) + 즉시 반영(표정/모션 재빌드, 모델 재로드 없음).
    /// 가변 행(모션 체크리스트·파츠 그룹)은 프리팹(MotionRow/PartGroupRow)을 런타임 생성 —
    /// 프리팹은 Resources 밖(Assets/Prefabs/UiObject)이라 CharacterUiBaker가 아래 두 필드를 직렬화해 둔다.
    /// </summary>
    public sealed partial class CharacterMappingController : MonoBehaviour
    {
        /// <summary>모션 체크리스트 한 행(MotionRow.prefab: Toggle + 라벨 + Play 버튼).</summary>
        [SerializeField] GameObject motionRowPrefab;   // CharacterUiBaker가 채움
        /// <summary>파츠 그룹 한 행(PartGroupRow.prefab: 이름·접두사 입력칸 + 고르기/모션/삭제 버튼 + 접히는 MotionList).</summary>
        [SerializeField] GameObject groupRowPrefab;    // CharacterUiBaker가 채움

        CharacterHost _host; EmotialController _emotial; CharacterDragController _drag;
        GameObject _motionRowPrefab, _groupRowPrefab;   // Bind 인자로 받은 프리팹(테스트에서 직렬화 필드 대신 주입 가능)
        Transform _content; TMP_Text _diag; GameObject _confirmCard;   // 스크롤 본문 / 진단 텍스트 / 확인 카드(다시 배정·만든 것 지우기·부위 삭제가 함께 쓴다)
        // 확인 카드(ConfirmCard/MapConfirm)의 글·확인 버튼 글자 — 펼칠 때마다 그 일의 것으로 바꾼다(ShowConfirm, 캐릭터 앱 C6). 다시 배정의 글·버튼 이름과 확인 글자의
        // 원래 색은 Bind 때 씬 글(번역된 뒤)에서 기억해 둔다. _confirmAction = 펼친 일의 [확인] 동작(한 번 — 접으면 비운다).
        TMP_Text _confirmText, _confirmOkLabel, _confirmCancelLabel; Color _confirmOkColor; string _autoMapConfirm, _autoMapOk; Action _confirmAction;
        Button _generateBtn; TMP_Text _actionsHint;     // 만들기↔삭제 겸용 버튼과 그 위 안내 문구
        bool _ownFilesPresent;   // 캐릭터 폴더에 자동 생성물(oma_*)이 있다 → 만들기 버튼이 "삭제"로 바뀐다(2026-08-22, 테스트 편의)
        readonly Dictionary<string, TMP_Dropdown> _exprDd = new Dictionary<string, TMP_Dropdown>();   // 감정 슬롯 → 표정 드롭다운
        readonly Dictionary<string, CharacterUiModel.Options> _exprOpt = new Dictionary<string, CharacterUiModel.Options>();   // 슬롯별 드롭다운 인덱스↔파일 대응
        /// <summary>목록 카드별 "체크 0개" 경고 행(스펙 2026-09-09 모션 체크리스트 §5-4) — 베이커가 꺼진 채 심어 둔 EmptyHint를 컨트롤러가 켜고 끈다.</summary>
        readonly Dictionary<MotionListKind, GameObject> _emptyHints = new Dictionary<MotionListKind, GameObject>();
        Transform _idleList, _touchList, _reactList, _groupList;
        List<string> _files = new List<string>();
        /// <summary>_files의 배열 사본 — 빈 목록 경고가 "폴더에 실제로 있는 파일"만 세도록(스펙 §5-4) 토글마다 다시 만들지 않는다.</summary>
        string[] _filesArr = new string[0];
        // _suppress: Populate가 값을 주입하는 동안 onValueChanged 무시 / _wired: 고정 위젯 리스너는 첫 Bind에서 1회만 /
        // _previewing: 미리보기 표정이 얼굴에 올라가 있음(StopPreview가 되돌릴지 판단) / _pickingGroup: "캐릭터에서 고르기" 대기 중인 그룹(-1이면 없음).
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;
        // 지난 Populate가 목록을 채우다 실패했는가 — 그때는 상태 줄에 실패 줄이 있으니 부르는 쪽이 결과 줄로 덮지 않는다(캐릭터 앱 C9 — C7·C8 검토 후속 M-9)
        bool _fillFailed;
        // 런타임 덧붙임(캐릭터 앱 C8) — 맨 위 한 줄·상태 줄(버튼 위 안내를 복제한 글), 고급 카드 둘, 풍선을 그릴 창, '고급 설정 보기' 구독 여부
        TMP_Text _saveNote, _status; GameObject _groupCard, _diagCard; RectTransform _panelRt; bool _viewHooked;
        /// <summary>맨 위 한 줄·상태 줄 오브젝트 이름(창 세로 묶음의 자식 — 제목 줄 바로 아래).</summary>
        const string SaveNoteName = "SaveNote", StatusLineName = "StatusLine";

        /// <summary>부팅 경로 — 베이커가 직렬화한 행 프리팹 두 개로 Bind한다.</summary>
        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag)
            => Bind(host, emotial, drag, motionRowPrefab, groupRowPrefab);

        /// <summary>창 위젯을 찾아 리스너를 걸고(고정 위젯은 첫 호출에만), CharacterClicked·CharacterChanged를 구독한 뒤 켜져 있으면 Populate.
        /// 재호출(씬 재로드)이면 이전 구독을 먼저 떼어 낸다. Body/Viewport/Content가 없으면 배선을 중단하고 컴포넌트를 끈다.</summary>
        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag, GameObject motionRow, GameObject groupRow)
        {
            // 재바인딩(씬 재로드 등) 시 구 구독을 먼저 떼어 낸다 — 리스너 중복 방지.
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;

            _host = host; _emotial = emotial; _drag = drag; _motionRowPrefab = motionRow; _groupRowPrefab = groupRow;
            _panelRt = (RectTransform)transform;
            _content = transform.Find("Body/Viewport/Content");
            if (_content == null) { Debug.LogError("[CharacterMapping] Body/Viewport/Content 없음 — 베이커 미실행?"); enabled = false; return; }
            if (_motionRowPrefab == null || _groupRowPrefab == null)
                Debug.LogError("[CharacterMapping] 행 프리팹 미배선 — CharacterUiBaker 재실행 필요");

            if (!_wired)
            {
                _wired = true;
                foreach (var slot in EmotionSlots.All)
                {
                    var dd = _content.Find("ExpressionCard/Expr_" + slot)?.GetComponentInChildren<TMP_Dropdown>(true);
                    if (dd == null) { Debug.LogError("[CharacterMapping] Expr_" + slot + " 없음"); continue; }
                    var s = slot; dd.onValueChanged.AddListener(i => OnExpression(s, i));
                    _exprDd[slot] = dd;
                    // 선택지는 파일·키에서 온 이름(사용자 데이터 — 기본 화면 글 검사 밖, 스펙 §10-1), 고른 항목의 원래 경로·키는 풍선(스펙 §7)
                    UiTextRole.Mark(dd.gameObject, UiTextRole.Kind.UserData);
                    HoverHint.Attach((RectTransform)dd.transform, _panelRt, "");
                }
                // 모션 일괄 선택(스펙 2026-09-09 §5-3) — 옛 출처 드롭다운 자리. 정책이 아니라 체크 상태를 한 번에 바꾼다.
                var presetAuthor = _content.Find("MotionPresetCard/PresetActions/PresetAuthor")?.GetComponent<Button>();
                var presetProgram = _content.Find("MotionPresetCard/PresetActions/PresetProgram")?.GetComponent<Button>();
                var presetAll = _content.Find("MotionPresetCard/PresetActions/PresetAll")?.GetComponent<Button>();
                if (presetAuthor == null || presetProgram == null || presetAll == null) Debug.LogError("[CharacterMapping] PresetActions 없음");
                presetAuthor?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.AuthorFirst));
                presetProgram?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.Program));
                presetAll?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.All));
                _content.Find("GroupCard/GroupActions/AddGroup")?.GetComponent<Button>()?.onClick.AddListener(OnAddGroup);
                transform.Find("Actions/RescanButton")?.GetComponent<Button>()?.onClick.AddListener(Populate);
                _generateBtn = transform.Find("Actions/GenerateButton")?.GetComponent<Button>();
                if (_generateBtn != null) _generateBtn.onClick.AddListener(OnGenerateButton);
                _actionsHint = transform.Find("ActionsHint")?.GetComponent<TMP_Text>();
                transform.Find("Actions/AutoMapButton")?.GetComponent<Button>()?.onClick.AddListener(ShowAutoMapConfirm);
                // 확인 카드 한 장을 세 일이 함께 쓴다 — [확인]은 펼칠 때 받은 일을, [취소]는 접기만(캐릭터 앱 C6)
                _content.Find("ConfirmCard/MapConfirm/ConfirmOk")?.GetComponent<Button>()?.onClick.AddListener(OnConfirmOk);
                _content.Find("ConfirmCard/MapConfirm/ConfirmCancel")?.GetComponent<Button>()?.onClick.AddListener(HideConfirm);
                BindConfirmCopy();
            }

            _idleList = _content.Find("IdleCard/IdleList"); _touchList = _content.Find("TouchCard/TouchList");
            _reactList = _content.Find("ReactCard/ReactList"); _groupList = _content.Find("GroupCard/GroupList");
            _emptyHints[MotionListKind.Idle] = _content.Find("IdleCard/EmptyHint")?.gameObject;
            _emptyHints[MotionListKind.Touch] = _content.Find("TouchCard/EmptyHint")?.gameObject;
            _emptyHints[MotionListKind.React] = _content.Find("ReactCard/EmptyHint")?.gameObject;
            _diag = _content.Find("DiagCard/DiagnosticsText")?.GetComponent<TMP_Text>();
            _groupCard = _content.Find("GroupCard")?.gameObject; _diagCard = _content.Find("DiagCard")?.gameObject;
            _confirmCard = _content.Find("ConfirmCard")?.gameObject;
            if (_drag != null) _drag.CharacterClicked += OnCharacterClicked;
            if (_host != null) _host.CharacterChanged += OnCharacterChanged;
            if (isActiveAndEnabled) Populate();
        }

        // 창이 열릴 때마다 최신 매니페스트로 다시 채운다(CharacterCardController는 패널을 켜기만 한다).
        /// <summary>창이 켜질 때 — Bind가 끝났으면 최신 매니페스트로 다시 채운다.</summary>
        void OnEnable() { if (_host != null) Populate(); }
        /// <summary>창이 닫힐 때 — 고르기 대기를 풀고(터치 억제 해제) 미리보기 표정을 되돌린다.</summary>
        void OnDisable() { SetPicking(-1); StopPreview(); DisposeVrmPreviewClip(); }   // 꺼 둔 3D 모션의 미리보기 클립도 버린다(K-15)
        /// <summary>CharacterClicked·CharacterChanged·'고급 설정 보기' 구독 해제.</summary>
        void OnDestroy()
        {
            DisposeVrmPreviewClip();
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;
            if (_viewHooked) OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.ViewChanged -= ApplyView;
        }

        /// <summary>
        /// 런타임 덧붙임(캐릭터 앱 C8 — 스펙 §7·§9-1 ⑧·§4-7, 씬 무변경, 멱등): 제목 줄 오른쪽 '바로 저장' 배지(설정 창 씬 배지 복제 + 풍선 — SaveInstantlyBadges.AddToTitle),
        /// 제목 아래 맨 위 한 줄(MappingWindowModel.SaveNote)과 그 아래 상태 줄(결과·고르기 안내 — 비면 숨김) — 둘 다 버튼 위 안내(ActionsHint)를 복제한 글, 고급 카드 둘을
        /// '고급 설정 보기'에 따라 켜고 끈다(창이 열린 채 스위치를 바꿔도 바로 — ViewChanged). UiRuntimeBootstrap.Install이 SettingsViewFilter.Install 다음에 한 번 부른다.
        /// </summary>
        public void InstallViewExtras(RectTransform settingRt)
        {
            var titleBar = transform.Find("ChromeTitleBar") as RectTransform;
            // 풍선은 이 창의 글 — 설정 창 배지의 '[취소]로 되돌릴 수 없어요'는 이 창(확인 카드의 [취소])에서 헷갈렸다(캐릭터 앱 C9 — C7·C8 검토 후속 M-12)
            OpenMascotAI.GUI.SettingsUi.SaveInstantlyBadges.AddToTitle(titleBar, settingRt, (RectTransform)transform, Loc.T(MappingWindowModel.SaveBadgeTip));
            if (_saveNote == null) _saveNote = CloneHintLine(SaveNoteName, titleBar);
            if (_saveNote != null) _saveNote.text = Loc.T(MappingWindowModel.SaveNote);
            if (_status == null) _status = CloneHintLine(StatusLineName, _saveNote != null ? _saveNote.transform : titleBar);
            SetStatus("");
            if (!_viewHooked) { _viewHooked = true; OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.ViewChanged += ApplyView; }
            ApplyView(OpenMascotAI.GUI.SettingsUi.SettingsViewFilter.Advanced);
        }

        /// <summary>
        /// 버튼 위 안내(ActionsHint — 창 세로 묶음의 자식, 흐린 글·줄 바꿈)를 복제해 after 바로 뒤에 둔다(이미 있으면 그것). 자리나 원본이 없으면 경고 한 줄과 null.
        /// </summary>
        TMP_Text CloneHintLine(string name, Transform after)
        {
            var existing = transform.Find(name);
            if (existing != null) return existing.GetComponent<TMP_Text>();
            if (_actionsHint == null || after == null || after.parent != transform)
            { Debug.LogWarning("[CharacterMapping] " + name + " 줄 생략 — 버튼 위 안내·제목 줄 없음"); return null; }
            var go = Instantiate(_actionsHint.gameObject, transform, false);
            go.name = name;
            go.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
            var tmp = go.GetComponent<TMP_Text>();
            if (tmp != null) tmp.text = "";
            return tmp;
        }

        /// <summary>상태 줄(결과·고르기 안내·채우기 실패)을 쓴다 — 비우면 숨긴다(SetActive만). warn이면 주의 색(저장·채우기 실패).</summary>
        void SetStatus(string text, bool warn = false)
        {
            if (_status == null) return;
            _status.text = text ?? "";
            _status.color = warn ? OpenMascotAI.Layout.UiTheme.Warning : OpenMascotAI.Layout.UiTheme.TextPrimary;
            bool show = !string.IsNullOrEmpty(text);
            if (_status.gameObject.activeSelf != show) _status.gameObject.SetActive(show);
        }

        /// <summary>
        /// 고급 카드 둘(부위별 터치 반응·진단 — MappingWindowModel.AdvancedCards)을 켜고 끈다. 부위 카드를 숨기면 고르기 대기를 풀고, 보기가 바뀌면 펼쳐 둔 확인 카드를
        /// 접는다(숨은 부위를 지우는 확인이 남지 않게). 창이 떠 있으면 레이아웃을 다시 잰다.
        /// </summary>
        void ApplyView(bool advanced)
        {
            bool groups = MappingWindowModel.IsCardShown("GroupCard", advanced);
            if (_groupCard != null && _groupCard.activeSelf != groups) _groupCard.SetActive(groups);
            bool diag = MappingWindowModel.IsCardShown("DiagCard", advanced);
            if (_diagCard != null && _diagCard.activeSelf != diag) _diagCard.SetActive(diag);
            if (!groups && _pickingGroup >= 0) { SetPicking(-1); SetStatus(""); }
            HideConfirm();
            if (isActiveAndEnabled) RebuildLayout();
        }

        /// <summary>캐릭터 교체 알림 — 미리보기를 먼저 정리하고, 창이 떠 있으면 새 캐릭터로 다시 채운다.</summary>
        void OnCharacterChanged(LoadedCharacter _) { StopPreview(); DisposeVrmPreviewClip(); if (isActiveAndEnabled) Populate(); }   // 미리보기 코루틴이 새 캐릭터의 표정을 지우지 않게 먼저 정리(2026-08-18 리뷰)

        /// <summary>현재 로드된 캐릭터(없으면 null).</summary>
        LoadedCharacter C => _host != null ? _host.Current : null;
        /// <summary>현재 캐릭터의 매니페스트(없으면 null). 모든 변경은 이 객체를 고친 뒤 SaveManifest로 기록한다.</summary>
        CharacterManifest M => C?.Manifest;

        // ── 채우기 ─────────────────────────────────────────────────────────
        /// <summary>창 전체를 현재 매니페스트·폴더 상태로 다시 세운다 — 표정 드롭다운, 모션 체크리스트 3종, 파츠 그룹, 빈 목록 경고, 진단 텍스트,
        /// 만들기/삭제 버튼 라벨. 채우는 동안 _suppress로 리스너를 막고, 실패해도 옛 행이 남지 않게 목록을 비운 뒤 원인을 진단에 적는다.
        /// [다시 읽기] 버튼·OnEnable·캐릭터 교체·각 변경 뒤에 부른다. 메인스레드 전용.</summary>
        public void Populate()
        {
            SetPicking(-1);   // 다시 채우면 고르기 안내 문구가 사라진다 — 무장도 함께 푼다(억제 해제 포함)
            SetStatus("");    // 지난 결과 한 줄도 — 결과를 알리는 쪽은 다시 채운 뒤에 쓴다(채우기가 실패했으면 쓰지 않는다 — _fillFailed)
            _fillFailed = false;
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            // 자동 생성은 Live2D 전용(스펙 §8) — 캐릭터가 없을 때도 비활성(눌러도 아무 일이 없는 버튼을 막는다).
            // 3D에서는 라벨에도 이유를 적는다 — 꺼진 버튼만 보면 "화면이 안 바뀐 것"으로 오인된다(2026-08-22 테스트 피드백).
            if (_generateBtn != null) _generateBtn.interactable = M != null && !vrm;
            // 다시 채우면 펼쳐 둔 확인(과 그 일)을 접는다 — 목록이 바뀐 뒤 옛 자리의 부위를 지우지 않게. 캐릭터가 없을 때도 먼저(C5·C6 검토 후속 M2 — 전에는 아래
            // 이른 돌아가기 뒤라 캐릭터가 사라진 창에 옛 확인이 남았다)
            HideConfirm();
            if (C == null || M == null)
            {
                // 캐릭터가 없으면 이전 캐릭터의 행을 남기지 않는다 — 옛 목록이 "현재 캐릭터의 것"처럼 보이면 안 된다.
                Debug.LogWarning("[CharacterMapping] 현재 캐릭터/매니페스트 없음 — 목록을 비움");
                _ownFilesPresent = false;
                RefreshActionLabels(vrm: false);
                ClearLists();
                // 빈 목록 경고도 함께 숨긴다 — 캐릭터가 없는 것이지 "체크가 없는 것"이 아니다.
                foreach (var row in _emptyHints.Values) if (row != null) row.SetActive(false);
                RebuildLayout();
                return;
            }
            try
            {
                _files = CharacterLibrary.RelativeFiles(C.Entry.Dir).ToList();
                _filesArr = _files.ToArray();
                _ownFilesPresent = !vrm && Live2DAutoSet.HasOwnFiles(_files);
                RefreshActionLabels(vrm);
                _suppress = true;
                foreach (var slot in EmotionSlots.All)
                {
                    if (!_exprDd.TryGetValue(slot, out var dd)) continue;
                    // 표정 소스 분기: VRM은 모델의 표정 키(프리셋+커스텀), Live2D는 폴더의 exp3 파일.
                    var opt = vrm
                        ? CharacterUiModel.BuildVrmExpressionOptions(VrmExpressionKeys(), M.ExpressionFor(slot), slot)
                        : CharacterUiModel.BuildExpressionOptions(_files, M.ExpressionFor(slot));
                    _exprOpt[slot] = opt;
                    dd.ClearOptions(); dd.AddOptions(opt.Labels); dd.SetValueWithoutNotify(opt.SelectedIndex); dd.RefreshShownValue();
                    SetExpressionTip(dd, opt, opt.SelectedIndex);
                }
                _suppress = false;
                // 체크리스트(스펙 2026-09-09 §5-2) — 목록 종류별 후보를 전부 보여주고, 무엇을 재생할지는 체크 상태가 정한다.
                FillChecklist(_idleList, MotionListKind.Idle, null, () => M.idleMotions, v => M.idleMotions = v);
                FillChecklist(_touchList, MotionListKind.Touch, null, () => M.touchMotions, v => M.touchMotions = v);
                FillChecklist(_reactList, MotionListKind.React, null, () => M.reactMotions, v => M.reactMotions = v);
                FillGroups();
                RefreshEmptyHints();
                // 진단 카드(고급)는 기술 기록이 있는 곳을 가리킨다 — 로드·재빌드 기록은 번역하지 않는 개발자 글이라 설정 창 '개발자 도구' 탭 '캐릭터' 카드가 보인다(캐릭터 앱 C8).
                // 3D는 기본 제공 움직임 폴더(스펙 §7 — 폴더 이름은 자세히)를 덧붙인다.
                if (_diag != null) _diag.text = MappingWindowModel.DiagnosticsCardText(vrm);
            }
            catch (System.Exception ex)
            {
                // 도중에 실패하면 이전 캐릭터의 행이 남고 _suppress가 박혀 체크박스까지 먹통이 된다 — 목록을 비우고 창 안에 원인을 적는다.
                Debug.LogException(ex);
                ClearLists();
                // 행이 사라진 카드에 "체크가 없다"는 경고만 남으면 원인을 잘못 짚는다 — 캐릭터 없음 경로와 같이 숨긴다.
                foreach (var row in _emptyHints.Values) if (row != null) row.SetActive(false);
                SetStatus(Loc.T(MappingWindowModel.FillFailed), warn: true);   // 원문(예외)은 앱 기록(위 LogException — 개발자 도구 '앱 기록')
                _fillFailed = true;   // 부르는 쪽(다시 배정·지우기·만들기)이 이 줄을 결과 줄로 덮지 않게(M-9)
            }
            finally
            {
                _suppress = false;
                RebuildLayout();
            }
        }

        /// <summary>만들기/지우기 버튼 라벨과 버튼 위 안내를 현재 상태에 맞춘다 — 3D는 "(2D 전용)"과 3D 안내, 2D는 생성물 유무로 만들기↔지우기(MappingWindowModel).</summary>
        void RefreshActionLabels(bool vrm)
        {
            if (_generateBtn != null)
            {
                var lbl = _generateBtn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = MappingWindowModel.GenerateButtonLabel(vrm, _ownFilesPresent);
            }
            if (_actionsHint != null) _actionsHint.text = MappingWindowModel.ActionsHint(vrm, _ownFilesPresent);
        }

        /// <summary>표정 고르기 목록의 풍선 — 고른 항목의 원래 파일 경로·키("없음"이면 비워 띄우지 않는다, 스펙 §7).</summary>
        void SetExpressionTip(TMP_Dropdown dd, CharacterUiModel.Options opt, int index)
        {
            if (dd != null && dd.TryGetComponent(out HoverHint hint)) hint.SetText(CharacterUiModel.ExpressionFileFromIndex(opt, index));
        }

        /// <summary>대기·터치·반응·그룹 목록의 행을 모두 떼어 낸다(채우기 실패·캐릭터 없음일 때 옛 행이 남지 않게).</summary>
        void ClearLists()
        {
            if (_idleList != null) Clear(_idleList);
            if (_touchList != null) Clear(_touchList);
            if (_reactList != null) Clear(_reactList);
            if (_groupList != null) Clear(_groupList);
        }

        /// <summary>
        /// 본문 레이아웃을 <b>깊은 ContentSizeFitter부터 위로</b> 강제 재빌드한 뒤 Content를 재빌드한다(2026-08-20).
        /// 베이크 구조는 이제 높이 제어형(CharacterUiBaker: Content만 CSF, 카드·리스트 VLG는 childControlHeight=true, 행은
        /// LayoutElement)이라 한 패스에 정확하지만, "그룹 밑 CSF" 중첩이 되살아나도 행이 카드 밖으로 넘치지 않게 하는 방어선으로
        /// 남긴다 — 그 구조에서는 부모가 자식의 <i>옛 rect 높이</i>를 읽고 재빌드 중의 더티는 CanvasUpdateRegistry가 버리기 때문이다.
        /// 행 추가/삭제·진단 텍스트 변경·그룹 모션 목록 펼침 등 내용이 바뀐 직후마다 부른다.
        /// </summary>
        void RebuildLayout()
        {
            if (_content == null) return;
            var fitters = _content.GetComponentsInChildren<ContentSizeFitter>(false)
                .Select(f => (RectTransform)f.transform)
                .OrderByDescending(Depth).ToList();
            foreach (var rt in fitters) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_content);
        }

        /// <summary>루트까지의 부모 수 — 깊은 ContentSizeFitter부터 재빌드하기 위한 정렬 키.</summary>
        static int Depth(Transform t) { int d = 0; while (t != null) { d++; t = t.parent; } return d; }

        /// <summary>Destroy는 프레임 끝에 처리되므로 부모에서 먼저 떼어 낸다 — 같은 프레임의 재채우기가 옛 행과 겹치지 않도록.</summary>
        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                c.SetParent(null, false);
                Destroy(c.gameObject);
            }
        }

        /// <summary>
        /// 매니페스트를 캐릭터 폴더에 기록한다. 실패하면 알림 팝업(본문 + '▸ 자세히' — 캐릭터 이름·파일 경로, 캐릭터 앱 C8)을 띄우고 false — 호출부는 메모리 상태를
        /// 유지한 채 진행한다.
        /// </summary>
        bool SaveManifest()
        {
            if (C == null || M == null) return false;
            if (M.Save(C.Entry.Dir)) return true;
            CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedBody, CharacterUiModel.ManifestSaveFailedDetail(M.displayName, C.Entry.Dir));
            return false;
        }
        /// <summary>모션 목록 변경 공용 뒷정리 — 저장 후 모델 재로드 없이 모션만 다시 빌드한다.</summary>
        void SaveAndRebuildMotions() { SaveManifest(); CharacterLoader.RebuildMotions(C); }
    }
}
