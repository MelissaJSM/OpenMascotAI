using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenMascotAI.Characters;
using OpenMascotAI.Localization;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>
    /// "캐릭터 매핑" 창(스펙 §6.2 매핑 패널). 열릴 때 현재 캐릭터의 매니페스트로 채우고, 모든 변경은
    /// 즉시 저장(lucia.character.json) + 즉시 반영(표정/모션 재빌드, 모델 재로드 없음).
    /// 가변 행(모션 체크리스트·파츠 그룹)은 프리팹(MotionRow/PartGroupRow)을 런타임 생성 —
    /// 프리팹은 Resources 밖(Assets/Prefabs/UiObject)이라 CharacterUiBaker가 아래 두 필드를 직렬화해 둔다.
    /// </summary>
    public sealed class CharacterMappingController : MonoBehaviour
    {
        [SerializeField] GameObject motionRowPrefab;   // CharacterUiBaker가 채움
        [SerializeField] GameObject groupRowPrefab;    // CharacterUiBaker가 채움

        CharacterHost _host; EmotialController _emotial; CharacterDragController _drag;
        GameObject _motionRowPrefab, _groupRowPrefab;
        Transform _content; TMP_Text _diag; GameObject _confirmCard;
        Button _generateBtn; TMP_Text _actionsHint;
        bool _ownFilesPresent;   // 캐릭터 폴더에 자동 생성물(oma_*)이 있다 → 만들기 버튼이 "삭제"로 바뀐다(2026-08-22, 테스트 편의)
        readonly Dictionary<string, TMP_Dropdown> _exprDd = new Dictionary<string, TMP_Dropdown>();
        readonly Dictionary<string, CharacterUiModel.Options> _exprOpt = new Dictionary<string, CharacterUiModel.Options>();
        /// <summary>목록 카드별 "체크 0개" 경고 행(스펙 2026-09-09 모션 체크리스트 §5-4) — 베이커가 꺼진 채 심어 둔 EmptyHint를 컨트롤러가 켜고 끈다.</summary>
        readonly Dictionary<MotionListKind, GameObject> _emptyHints = new Dictionary<MotionListKind, GameObject>();
        Transform _idleList, _touchList, _reactList, _groupList;
        List<string> _files = new List<string>();
        /// <summary>_files의 배열 사본 — 빈 목록 경고가 "폴더에 실제로 있는 파일"만 세도록(스펙 §5-4) 토글마다 다시 만들지 않는다.</summary>
        string[] _filesArr = new string[0];
        bool _suppress, _wired, _previewing; int _pickingGroup = -1; Coroutine _previewCo;

        // 사용자에게 보이는 이름(2026-08-20, "자동 생성"/"자동 매핑으로 되돌리기"가 헷갈린다는 피드백): 베이커의 버튼 라벨과 같은 말을 쓴다.
        const string GenerateTitle = "표정·모션 만들기";       // loc-key — 이 모델의 파라미터로 파일을 새로 만들어 빈 칸에 연결
        const string AutoMapTitle = "폴더 파일로 자동 배정";   // loc-key — 폴더에 있는 파일을 이름 기준으로 다시 배정(현재 연결 초기화)

        /// <summary>폴더 파일 자동 배정 직후 1회만 진단 맨 앞에 붙는 안내 — 다음 Populate에서 사라진다.</summary>
        const string AutoMapDoneLabel = "폴더 파일로 다시 배정했습니다.";   // loc-key

        /// <summary>표정·모션 만들기 직후 1회만 진단 맨 앞에 붙는 요약(만든 개수) — 다음 Populate에서 사라진다.</summary>
        const string AutoGenDoneFormat = "표정·모션 만들기 완료. 표정 {0}·대기 {1}·터치 {2}·민감 {3}·머리 {4}";   // loc-key

        /// <summary>만든 표정·모션이 이미 있을 때 같은 버튼이 갖는 이름 — 누르면 oma_* 파일 삭제 + 연결 해제(재생성 테스트 편의, 2026-08-22).</summary>
        const string DeleteGeneratedTitle = "만든 표정·모션 삭제";   // loc-key
        const string DeleteGeneratedDoneFormat = "만든 표정·모션 삭제 완료. 파일 {0}개";   // loc-key

        // 버튼 위 안내(ActionsHint) — 베이커(CharacterUiBaker)의 기본 문구와 같고, 버튼이 "삭제"일 때 첫 줄만 바뀐다.
        const string GenerateHint = "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 목록에 [자동 생성]으로 넣습니다(캐릭터 파일은 건드리지 않음).";   // loc-key
        const string DeleteGeneratedHint = "만든 표정·모션 삭제: [자동 생성] oma_ 파일을 지우고 연결을 풉니다(캐릭터 파일은 그대로). 지운 뒤 버튼은 다시 '만들기'가 됩니다.";   // loc-key
        const string AutoMapHint = "폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).";   // loc-key

        /// <summary>목록 카드가 체크 0개일 때 카드 안에 뜨는 한 줄(스펙 2026-09-09 모션 체크리스트 §5-4).</summary>
        const string EmptyListHint = "⚠ 체크된 모션이 없어 이 목록은 재생하지 않습니다.";   // loc-key

        /// <summary>3D(VRM)에서 진단 맨 앞에 붙는 안내 — 목록에 폴더 .vrma와 내장 세트가 함께 뜨는 이유를 창 안에서 설명한다(2026-08-22 테스트 피드백).</summary>
        const string VrmModeHint = "3D 캐릭터: 폴더의 .vrma와 내장 세트(CharacterPacks/DefaultVrma)를 함께 보여 줍니다(내장 행도 체크로 켜고 끕니다). 표정·모션 만들기는 2D 전용입니다.";   // loc-key

        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag)
            => Bind(host, emotial, drag, motionRowPrefab, groupRowPrefab);

        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag, GameObject motionRow, GameObject groupRow)
        {
            // 재바인딩(씬 재로드 등) 시 구 구독을 먼저 떼어 낸다 — 리스너 중복 방지.
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;

            _host = host; _emotial = emotial; _drag = drag; _motionRowPrefab = motionRow; _groupRowPrefab = groupRow;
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
                transform.Find("Actions/AutoMapButton")?.GetComponent<Button>()?.onClick.AddListener(ShowConfirm);
                _content.Find("ConfirmCard/MapConfirm/ConfirmOk")?.GetComponent<Button>()?.onClick.AddListener(OnAutoMap);
                _content.Find("ConfirmCard/MapConfirm/ConfirmCancel")?.GetComponent<Button>()?.onClick.AddListener(() => _confirmCard?.SetActive(false));
            }

            _idleList = _content.Find("IdleCard/IdleList"); _touchList = _content.Find("TouchCard/TouchList");
            _reactList = _content.Find("ReactCard/ReactList"); _groupList = _content.Find("GroupCard/GroupList");
            _emptyHints[MotionListKind.Idle] = _content.Find("IdleCard/EmptyHint")?.gameObject;
            _emptyHints[MotionListKind.Touch] = _content.Find("TouchCard/EmptyHint")?.gameObject;
            _emptyHints[MotionListKind.React] = _content.Find("ReactCard/EmptyHint")?.gameObject;
            _diag = _content.Find("DiagCard/DiagnosticsText")?.GetComponent<TMP_Text>();
            _confirmCard = _content.Find("ConfirmCard")?.gameObject;
            if (_drag != null) _drag.CharacterClicked += OnCharacterClicked;
            if (_host != null) _host.CharacterChanged += OnCharacterChanged;
            if (isActiveAndEnabled) Populate();
        }

        // 창이 열릴 때마다 최신 매니페스트로 다시 채운다(CharacterCardController는 패널을 켜기만 한다).
        void OnEnable() { if (_host != null) Populate(); }
        void OnDisable() { SetPicking(-1); StopPreview(); }
        void OnDestroy()
        {
            if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked;
            if (_host != null) _host.CharacterChanged -= OnCharacterChanged;
        }

        void OnCharacterChanged(LoadedCharacter _) { StopPreview(); if (isActiveAndEnabled) Populate(); }   // 미리보기 코루틴이 새 캐릭터의 표정을 지우지 않게 먼저 정리(2026-08-18 리뷰)

        LoadedCharacter C => _host != null ? _host.Current : null;
        CharacterManifest M => C?.Manifest;

        // ── 채우기 ─────────────────────────────────────────────────────────
        public void Populate()
        {
            SetPicking(-1);   // 다시 채우면 고르기 안내 문구가 사라진다 — 무장도 함께 푼다(억제 해제 포함)
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            // 자동 생성은 Live2D 전용(스펙 §8) — 캐릭터가 없을 때도 비활성(눌러도 아무 일이 없는 버튼을 막는다).
            // 3D에서는 라벨에도 이유를 적는다 — 꺼진 버튼만 보면 "화면이 안 바뀐 것"으로 오인된다(2026-08-22 테스트 피드백).
            if (_generateBtn != null) _generateBtn.interactable = M != null && !vrm;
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
            _confirmCard?.SetActive(false);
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
                }
                _suppress = false;
                // 체크리스트(스펙 2026-09-09 §5-2) — 목록 종류별 후보를 전부 보여주고, 무엇을 재생할지는 체크 상태가 정한다.
                FillChecklist(_idleList, MotionListKind.Idle, null, () => M.idleMotions, v => M.idleMotions = v);
                FillChecklist(_touchList, MotionListKind.Touch, null, () => M.touchMotions, v => M.touchMotions = v);
                FillChecklist(_reactList, MotionListKind.React, null, () => M.reactMotions, v => M.reactMotions = v);
                FillGroups();
                RefreshEmptyHints();
                // 로드 진단(불변) + 최근 재빌드 진단(갈아 끼움) + 재로드 안내 푸터. 3D는 안내 한 줄을 맨 앞에.
                if (_diag != null)
                    _diag.text = (vrm ? Loc.T(VrmModeHint) + "\n" : "") + CharacterUiModel.BuildDiagnosticsText(C.Entry, C.Diagnostics, C.RebuildDiagnostics);
            }
            catch (System.Exception ex)
            {
                // 도중에 실패하면 이전 캐릭터의 행이 남고 _suppress가 박혀 체크박스까지 먹통이 된다 — 목록을 비우고 창 안에 원인을 적는다.
                Debug.LogException(ex);
                ClearLists();
                // 행이 사라진 카드에 "체크가 없다"는 경고만 남으면 원인을 잘못 짚는다 — 캐릭터 없음 경로와 같이 숨긴다.
                foreach (var row in _emptyHints.Values) if (row != null) row.SetActive(false);
                if (_diag != null) _diag.text = Loc.F("⚠ 매핑 정보를 채우지 못했습니다: {0} — {1}", ex.GetType().Name, ex.Message);
            }
            finally
            {
                _suppress = false;
                RebuildLayout();
            }
        }

        /// <summary>만들기/삭제 버튼 라벨과 버튼 위 안내를 현재 상태에 맞춘다 — 3D는 "(2D 전용)", 2D는 생성물 유무로 만들기↔삭제.</summary>
        void RefreshActionLabels(bool vrm)
        {
            if (_generateBtn != null)
            {
                var lbl = _generateBtn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = vrm ? Loc.F("{0} (2D 전용)", Loc.T(GenerateTitle)) : Loc.T(_ownFilesPresent ? DeleteGeneratedTitle : GenerateTitle);
            }
            if (_actionsHint != null)
                _actionsHint.text = Loc.T(_ownFilesPresent ? DeleteGeneratedHint : GenerateHint) + "\n" + Loc.T(AutoMapHint);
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

        static int Depth(Transform t) { int d = 0; while (t != null) { d++; t = t.parent; } return d; }

        /// <summary>로드된 VRM의 표정 키 이름 열거(프리셋·커스텀 모두). VRM이 아니거나 미로드면 빈 열거.</summary>
        IEnumerable<string> VrmExpressionKeys()
        {
            var v = C?.Vrm;
            if (v == null) yield break;
            foreach (var k in v.Runtime.Expression.ExpressionKeys) yield return k.Name;
        }

        /// <summary>로드된 3D 내장 세트의 키 전체(스펙 §3-1). 2D·미로드면 빈 목록 — 내장 행도 일괄 선택도 없다.</summary>
        List<string> BuiltinKeys()
            => C != null && C.Kind == CharacterKind.Vrm && C.VrmMotions != null ? C.VrmMotions.DefaultByKey.Keys.ToList() : new List<string>();

        /// <summary>모션 일괄 선택(스펙 §5-3) — 체크 상태를 통째로 바꾸고 저장·재빌드한 뒤 창을 다시 채운다.</summary>
        void OnPreset(CharacterUiModel.Preset preset)
        {
            if (M == null) return;
            CharacterUiModel.ApplyPreset(M, _files, BuiltinKeys(), preset);
            SaveAndRebuildMotions();
            Populate();
        }

        /// <summary>목록 하나(스펙 2026-09-09 모션 체크리스트 §5-2): 폴더 후보(원작자 → 프로그램, 배지·Ordinal) + 3D면 그 목록 계열의 내장 행(토글 가능,
        /// builtinDisabled 기록) + 후보에 없는데 체크된 파일(단계 토큰 원작자 파일 등)은 "[연결됨]" 행으로 보여 끌 수 있게 한다. 체크 0개면 카드의 EmptyHint를 켠다.</summary>
        void FillChecklist(Transform list, MotionListKind kind, string groupName, Func<string[]> get, Action<string[]> set)
        {
            if (list == null) return;
            bool vrm = M.Kind == CharacterKind.Vrm;
            // 3D 폴더 파일은 확장자와 무관하게 전부 원작자다(스펙 §5-2) — SourceOf의 oma_ 이름 규칙은 2D 전용이라 정렬 키도 갈라 준다.
            var candidates = CharacterUiModel.ListCandidates(kind, _files, vrm, groupName)
                .OrderBy(f => vrm ? CharacterUiModel.MotionSource.Author : CharacterUiModel.SourceOf(f, false))
                .ThenBy(f => f, StringComparer.Ordinal).ToList();
            var candArr = candidates.ToArray();
            var selected = get() ?? new string[0];
            // 후보 밖 체크 파일(폴더에서 사라졌거나 후보 규칙 밖) — 보이지 않으면 끌 수 없다
            var orphans = selected.Where(f => !string.IsNullOrEmpty(f) && !CharacterUiModel.Contains(candArr, f)).ToList();
            var rows = candidates.Concat(orphans).ToList();
            FillMotionList(list, rows, selected,
                (file, on) => { set(CharacterUiModel.ToggleInList(get(), file, on)); SaveAndRebuildMotions(); RefreshEmptyHints(); RebuildLayout(); }, orphans);
            if (vrm)
            {
                // 내장 키는 DefaultByKey에서 온 정규형 그대로다(스펙 §3-1) — builtinDisabled에 넣을 때 다시 정규화할 필요가 없다.
                foreach (var key in CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName))
                {
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, key);
                    var k = key;
                    AddBuiltinRow(list, k, on, o =>
                    { M.builtinDisabled = CharacterUiModel.ToggleInList(M.builtinDisabled, k, !o); SaveManifest(); RefreshEmptyHints(); RebuildLayout(); });
                }
            }
        }

        /// <summary>체크된 수(폴더에 실제로 있는 체크 파일 + 켜진 내장). 카드별 EmptyHint를 그 수로 켜고 끈다 — 토글마다 전체 Populate를 피한다.
        /// 폴더에서 사라진 파일은 세지 않는다 — 목록에 이름만 남아 있고 재생은 안 되는 상태가 정확히 경고 대상이다.</summary>
        int CheckedCount(MotionListKind kind, string groupName, string[] list)
        {
            int n = (list ?? new string[0]).Count(f => !string.IsNullOrEmpty(f) && CharacterUiModel.Contains(_filesArr, f));
            if (M.Kind == CharacterKind.Vrm) n += CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName).Count(k => !CharacterUiModel.Contains(M.builtinDisabled, k));
            return n;
        }

        /// <summary>레이아웃 재구성은 부르는 쪽 몫이다 — Populate는 finally에서 한 번만 돌리고, 토글 콜백만 자기 뒤에 붙인다.</summary>
        void RefreshEmptyHints()
        {
            if (M == null) return;
            SetEmptyHint(MotionListKind.Idle, CheckedCount(MotionListKind.Idle, null, M.idleMotions));
            SetEmptyHint(MotionListKind.Touch, CheckedCount(MotionListKind.Touch, null, M.touchMotions));
            SetEmptyHint(MotionListKind.React, CheckedCount(MotionListKind.React, null, M.reactMotions));
        }

        /// <summary>행 라벨(스펙 §5-2) — 내장 → "[내장]", 후보 밖 체크 파일 → "[연결됨]"(출처 배지를 붙일 근거가 없다),
        /// 그 밖은 출처 배지. 3D 폴더 .vrma는 항상 원작자다(SourceOf의 oma_ 이름 규칙은 2D 생성물 전용).</summary>
        static string RowLabel(string file, bool vrm, bool builtin, bool orphan)
            => builtin ? Loc.T("[내장]") + " " + file
             : orphan ? Loc.T("[연결됨]") + " " + file
             : CharacterUiModel.SourceBadge(vrm ? CharacterUiModel.MotionSource.Author : CharacterUiModel.SourceOf(file, false)) + " " + file;

        void SetEmptyHint(MotionListKind kind, int checkedCount)
        {
            if (!_emptyHints.TryGetValue(kind, out var row) || row == null) return;
            var txt = row.transform.Find("Text")?.GetComponent<TMP_Text>();
            if (txt != null) txt.text = Loc.T(EmptyListHint);
            row.SetActive(checkedCount == 0);
        }

        /// <summary>
        /// 대기·터치·반응·그룹 네 목록이 모두 이 함수로 채워진다. <paramref name="candidateFiles"/>는 FillChecklist가 정한
        /// 후보(폴더 후보 + 후보 밖 체크 파일)이고, <paramref name="orphans"/>에 든 파일은 배지 대신 "[연결됨]"을 단다 —
        /// 후보 규칙 밖이라 출처 배지를 붙일 근거가 없고, 사용자는 "왜 여기 있나"보다 "끌 수 있나"가 필요하다.
        /// </summary>
        void FillMotionList(Transform list, IEnumerable<string> candidateFiles, string[] selected, Action<string, bool> onToggle,
            List<string> orphans = null)
        {
            if (list == null) return;
            Clear(list);   // 프리팹이 없어도 옛 행은 지운다
            if (_motionRowPrefab == null) return;
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            foreach (var file in candidateFiles)
            {
                var row = Instantiate(_motionRowPrefab, list); row.name = file;
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
                var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                if (lbl != null) lbl.text = RowLabel(file, vrm, builtin: false, orphan: orphans != null && orphans.Contains(file));
                var tg = row.GetComponent<Toggle>();
                if (tg != null) { tg.SetIsOnWithoutNotify(CharacterUiModel.Contains(selected, file)); var f = file; tg.onValueChanged.AddListener(on => { if (!_suppress) onToggle(f, on); }); }
                var play = row.transform.Find("Play")?.GetComponent<Button>();
                if (play != null) { var f = file; play.onClick.AddListener(() => PreviewMotion(f)); }
            }
        }

        /// <summary>3D 내장 클립 행(스펙 §5-2) — 체크는 builtinDisabled의 반대이고, 토글·미리보기 모두 가능하다.</summary>
        void AddBuiltinRow(Transform list, string key, bool on, Action<bool> onToggle)
        {
            if (list == null || _motionRowPrefab == null) return;
            var row = Instantiate(_motionRowPrefab, list); row.name = "builtin_" + key;
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
            var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (lbl != null) lbl.text = RowLabel(key, vrm: true, builtin: true, orphan: false);
            var tg = row.GetComponent<Toggle>();
            if (tg != null) { tg.SetIsOnWithoutNotify(on); tg.interactable = true; tg.onValueChanged.AddListener(v => { if (!_suppress) onToggle(v); }); }
            var play = row.transform.Find("Play")?.GetComponent<Button>();
            if (play != null) play.onClick.AddListener(() =>
            { if (C?.VrmMotions != null && C.VrmMotions.DefaultByKey.TryGetValue(key, out var clip) && C.VrmDriver != null) C.VrmDriver.PlayMotion(clip); });
        }

        void FillGroups()
        {
            if (_groupList == null) return;
            Clear(_groupList);   // 프리팹이 없어도 옛 행은 지운다
            if (_groupRowPrefab == null) return;
            for (int gi = 0; gi < M.partGroups.Length; gi++)
            {
                var g = M.partGroups[gi]; int index = gi;
                var row = Instantiate(_groupRowPrefab, _groupList); row.name = "Group_" + gi;
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // PartGroupRow.prefab의 구운 한국어(버튼·placeholder) — 씬 스윕 뒤에 생긴다
                var nameIf = row.transform.Find("Line/Name")?.GetComponent<TMP_InputField>();
                var prefIf = row.transform.Find("Line/Prefixes")?.GetComponent<TMP_InputField>();
                if (nameIf != null) { nameIf.SetTextWithoutNotify(g.name); nameIf.onEndEdit.AddListener(v => { g.name = v.Trim(); SaveManifest(); }); }
                if (prefIf != null)
                {
                    // 같은 입력칸이 2D는 드로어블 ID 접두사, 3D는 본 그룹 토큰(VrmBoneGroups.All 정규화)을 받는다.
                    bool vrm = M.Kind == CharacterKind.Vrm;
                    prefIf.SetTextWithoutNotify(CharacterUiModel.JoinPrefixes(vrm ? g.bones : g.drawableIdPrefixes));
                    if (prefIf.placeholder is TMP_Text ph) ph.text = vrm ? Loc.T("본 그룹(쉼표): Head, Body, LeftArm, RightArm, LeftLeg, RightLeg") : Loc.T("드로어블 ID 접두사(쉼표 구분)");
                    prefIf.onEndEdit.AddListener(v =>
                    {
                        if (vrm)
                        {
                            g.bones = CharacterUiModel.ParseBoneTokens(v);
                            prefIf.SetTextWithoutNotify(CharacterUiModel.JoinPrefixes(g.bones));   // 정규화·미지 토큰 제외 결과를 그대로 보여준다
                        }
                        else g.drawableIdPrefixes = CharacterUiModel.ParsePrefixes(v);
                        SaveManifest();
                    });
                }
                row.transform.Find("Buttons/Pick")?.GetComponent<Button>()?.onClick.AddListener(() => ArmPick(index));
                row.transform.Find("Buttons/Remove")?.GetComponent<Button>()?.onClick.AddListener(() =>
                {
                    if (M == null || index >= M.partGroups.Length) return;
                    var l = M.partGroups.ToList(); l.RemoveAt(index); M.partGroups = l.ToArray(); SaveManifest(); Populate();
                });
                var list = row.transform.Find("MotionList");
                row.transform.Find("Buttons/Motions")?.GetComponent<Button>()?.onClick.AddListener(() =>
                {
                    if (list == null) return;
                    bool open = !list.gameObject.activeSelf; list.gameObject.SetActive(open);
                    if (open) FillChecklist(list, MotionListKind.Group, g.name, () => g.motions, v => g.motions = v);
                    RebuildLayout();
                });
            }
        }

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

        // ── 변경 반영 ───────────────────────────────────────────────────────
        void OnExpression(string slot, int index)
        {
            if (_suppress || M == null || !_exprOpt.TryGetValue(slot, out var opt)) return;
            var file = CharacterUiModel.ExpressionFileFromIndex(opt, index);
            M.SetExpression(slot, file);
            SaveManifest();
            if (C.Kind == CharacterKind.Vrm)
            {
                if (!string.IsNullOrEmpty(file)) StartPreviewVrmExpression(file);
                return;   // 표정은 키 매핑 — 재빌드 불필요(다음 감정 요청부터 새 키)
            }
            CharacterLoader.RebuildExpressions(C);
            if (!string.IsNullOrEmpty(file) && C.SlotToIndex.TryGetValue(slot, out var idx)) StartPreviewExpression(idx);
        }

        void StartPreviewExpression(int index)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewExpressionCo(index));
        }
        void StartPreviewVrmExpression(string key)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewVrmExpressionCo(key));
        }
        IEnumerator PreviewVrmExpressionCo(string key)
        {
            if (C?.VrmDriver == null) yield break;
            _previewing = true;
            C.VrmDriver.SetEmotionKey(key);
            yield return new WaitForSeconds(3f);
            _previewing = false;
            if (C?.VrmDriver != null) C.VrmDriver.ClearEmotion();
            _previewCo = null;
        }
        IEnumerator PreviewExpressionCo(int index)
        {
            if (C?.Expression == null) yield break;
            _previewing = true;
            C.Expression.CurrentExpressionIndex = index;
            yield return new WaitForSeconds(3f);
            _previewing = false;
            if (C?.Expression != null) C.Expression.CurrentExpressionIndex = -1;
            _previewCo = null;
        }
        /// <summary>코루틴을 중단만 하면 미리보기 표정이 얼굴에 그대로 남는다 —
        /// 실제로 돌고 있었을 때만 되돌린다(창을 닫아도 표정이 풀리도록) — Live2D는 인덱스 -1, VRM은 ClearEmotion.</summary>
        void StopPreview()
        {
            if (_previewCo != null) { StopCoroutine(_previewCo); _previewCo = null; }
            if (!_previewing) return;
            _previewing = false;
            if (C == null) return;
            if (C.Kind == CharacterKind.Vrm) C.VrmDriver?.ClearEmotion();
            else if (C.Expression != null) C.Expression.CurrentExpressionIndex = -1;
        }

        void PreviewMotion(string file)
        {
            if (C.Kind == CharacterKind.Vrm)
            {
                if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) C.VrmDriver?.PlayMotion(vc);
                else CharacterAlert.Show(Loc.T("미리보기"), Loc.F("로드되지 않은 모션입니다: {0}", file));
                return;
            }
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show(Loc.T("모션"), Loc.F("모션 파일을 읽을 수 없습니다: {0}", file)); return; }
            _emotial?.PlayMotion(clip);
        }

        bool SaveManifest()
        {
            if (C == null || M == null) return false;
            if (M.Save(C.Entry.Dir)) return true;
            CharacterAlert.Show(Loc.T("저장 실패"), CharacterUiModel.ManifestSaveFailedMessage(M?.displayName));
            return false;
        }
        void SaveAndRebuildMotions() { SaveManifest(); CharacterLoader.RebuildMotions(C); }

        void OnAddGroup()
        {
            if (M == null) return;
            var l = M.partGroups.ToList(); l.Add(new PartGroup { name = Loc.F("그룹 {0}", l.Count + 1) }); M.partGroups = l.ToArray();
            SaveManifest(); Populate();
        }

        // "캐릭터에서 고르기": 다음 캐릭터 클릭 1회를 가로채 드로어블 ID를 접두사에 추가
        void ArmPick(int groupIndex) { SetPicking(groupIndex); if (_diag != null) { _diag.text = Loc.T("캐릭터의 원하는 부위를 클릭하세요… (창을 닫으면 취소)"); RebuildLayout(); } }

        /// <summary>고르기 무장/해제의 단일 출처 — 무장 중에는 터치 모션을 억제한다(스펙 §8-2).
        /// 고르려고 누른 클릭에 모션이 딸려 나오면 정작 고르려던 부위가 움직여 버린다.</summary>
        void SetPicking(int groupIndex)
        {
            _pickingGroup = groupIndex;
            if (_emotial != null) _emotial.SuppressTouch = groupIndex >= 0;
        }

        void OnCharacterClicked(string partId)
        {
            if (_pickingGroup < 0 || M == null) return;
            // 2D: 히트 서비스는 자동 영역 안이면 드로어블 이름 대신 그룹 토큰(Head/Body/Chest/LowerBody)을 준다(스펙 2026-09-09 §3-4·자동 파츠 그룹 §4).
            // 고르기는 실제 드로어블 이름을 접두사로 기록해야 하므로 같은 프레임 캐시에서 드로어블을 다시 꺼낸다(§3-5).
            if (M.Kind != CharacterKind.Vrm)
            {
                var hit = _drag != null ? _drag.HitService : null;
                partId = hit != null && hit.TryHit(Input.mousePosition, out var d) && d != null ? d.name : null;
            }
            if (string.IsNullOrEmpty(partId)) return;
            if (_pickingGroup < M.partGroups.Length)
            {
                var g = M.partGroups[_pickingGroup];
                if (M.Kind == CharacterKind.Vrm) g.bones = CharacterUiModel.ToggleInList(g.bones, partId, true);
                else g.drawableIdPrefixes = CharacterUiModel.ToggleInList(g.drawableIdPrefixes, partId, true);
                SaveManifest();
            }
            SetPicking(-1);
            Populate();
        }

        /// <summary>확인 카드는 스크롤 본문의 맨 아래 카드다 — 켜고 나서 본문을 바닥까지 내려 보이게 한다.</summary>
        void ShowConfirm()
        {
            if (_confirmCard == null) return;
            _confirmCard.SetActive(true);
            var sr = transform.Find("Body")?.GetComponent<ScrollRect>();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
        }

        void OnAutoMap()
        {
            _confirmCard?.SetActive(false);
            if (C == null || M == null) return;
            CharacterManifest fresh;
            if (M.Kind == CharacterKind.Vrm)
            {
                var vinfo = OpenMascotAI.Characters.Vrm.VrmInfo.FromFile(Path.Combine(C.Entry.Dir, M.vrm));
                if (vinfo == null) { CharacterAlert.Show(Loc.T(AutoMapTitle), Loc.F(".vrm을 읽을 수 없습니다: {0}", M.vrm)); return; }
                fresh = CharacterAutoMapper.BuildVrm(vinfo, M.vrm, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            else
            {
                var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
                // model3를 못 읽으면 Build가 빈 Model3Info로 진행해 매핑을 통째로 날린다 — 여기서 멈춘다.
                if (info == null) { CharacterAlert.Show(Loc.T(AutoMapTitle), Loc.F("model3.json을 읽을 수 없습니다: {0}", M.model3)); return; }
                fresh = CharacterAutoMapper.Build(info, M.model3, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            fresh.TextureQuality = M.TextureQuality;   // 품질은 매핑이 아니므로 보존
            // 감정 이미지(말풍선·채팅 프로필)도 표정/모션 매핑이 아니다 — 자동 매핑이 지우면 파일만 고아가 되고 다음 기동에 폴백으로 바뀐다.
            foreach (var slot in EmotionImageSlots.All) fresh.SetEmotionImage(slot, M.EmotionImageFor(slot));
            C.Entry.Manifest = fresh;
            SaveManifest();
            if (M.Kind != CharacterKind.Vrm)
            {
                // 표정 재빌드 진단을 모션 재빌드가 지우지 않게 clearDiagnostics:false —
                // 두 섹션의 진단을 한 목록에 모아 보여줘야 자동 매핑 결과를 한눈에 확인할 수 있다.
                CharacterLoader.RebuildExpressions(C);
                CharacterLoader.RebuildMotions(C, clearDiagnostics: false);
            }
            // (VRM은 표정이 키 매핑이라 즉시 반영 — 다음 감정 요청부터 새 키를 쓴다. 모션 재빌드는 2B.)
            Populate();
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다.
            if (_diag != null) { _diag.text = Loc.T(AutoMapDoneLabel) + "\n" + _diag.text; RebuildLayout(); }
        }

        /// <summary>
        /// 자동 생성(스펙 2026-08-20, 2026-08-29 개정) — 로드된 모델의 파라미터만으로 기본기 세트 **전부**를
        /// model3 옆에 합성한다("일단 만들고 고민": 원작자 자산이 있어도 파일은 다 만든다). 연결은 Apply가 정한다 —
        /// 표정 슬롯은 원작자 유지(만든 파일은 드롭다운 후보로만 노출), 모션 목록은 원작자가 있어도 생성물을 덧붙인다
        /// (안 그러면 일괄 선택 [기본 모션만](스펙 2026-09-09 §5-3)이 빈 목록이 된다). oma_* 파일만 쓰므로 원작자 자산은 건드리지 않는다.
        /// 호출 순서 계약: WriteAll이 기록 실패 항목을 결과에서 지운 뒤에야 Apply가 존재하는 파일만 연결한다.
        /// </summary>
        /// <summary>같은 버튼이 상태에 따라 만들기/삭제를 한다 — 라벨은 Populate의 RefreshActionLabels가 맞춘다.</summary>
        void OnGenerateButton() { if (_ownFilesPresent) OnDeleteGenerated(); else OnGenerate(); }

        /// <summary>
        /// 만든 표정·모션 삭제(2026-08-22) — 캐릭터 폴더의 oma_* 파일만 지우고(원작자 파일은 그대로) 매니페스트의 oma_ 연결을 풀어
        /// 만들기를 다시 시험할 수 있게 한다. 파일은 한 번 더 만들면 복원되므로 확인 카드 없이 바로 지운다.
        /// </summary>
        void OnDeleteGenerated()
        {
            if (C == null || M == null || M.Kind == CharacterKind.Vrm) return;
            var notes = new List<string>();
            var files = CharacterLibrary.RelativeFiles(C.Entry.Dir).ToList();   // 버튼을 누른 시점의 폴더를 다시 읽는다
            int deleted = Live2DAutoSet.DeleteOwnFiles(C.Entry.Dir, files, notes);
            var cleared = Live2DAutoSet.Unapply(M);
            bool saved = SaveManifest();
            CharacterLoader.RebuildExpressions(C);
            CharacterLoader.RebuildMotions(C, clearDiagnostics: false);
            Populate();   // 폴더 재스캔 → 버튼이 다시 "만들기"로
            if (_diag != null)
            {
                var lines = new List<string> { Loc.F(DeleteGeneratedDoneFormat, deleted) };
                if (!saved) lines.Add(Loc.T("⚠ 매니페스트 저장 실패 — 다음 실행에는 연결 해제가 남지 않습니다"));
                lines.AddRange(cleared);
                lines.AddRange(notes);
                _diag.text = string.Join("\n", lines) + "\n" + _diag.text;
                RebuildLayout();
            }
        }

        void OnGenerate()
        {
            if (C == null || M == null || M.Kind == CharacterKind.Vrm) return;
            if (C.Model == null) { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.T("모델이 로드되지 않았습니다.")); return; }

            // 경로는 한 번만 정규화해 읽기·쓰기가 같은 값을 쓴다. 매니페스트는 사용자가 손댈 수 있는 텍스트라
            // 쓰기 대상이 캐릭터 폴더 안인지 반드시 확인한다(읽기와 달리 폴더 밖 쓰기는 되돌릴 수 없다).
            var m3 = CharacterPaths.NormalizeRelative(M.model3);
            var baseDir = m3.Contains("/") ? m3.Substring(0, m3.LastIndexOf('/') + 1) : "";
            string model3Abs, model3DirAbs;
            try
            {
                model3Abs = Path.GetFullPath(Path.Combine(C.Entry.Dir, m3.Replace('/', Path.DirectorySeparatorChar)));
                model3DirAbs = Path.GetDirectoryName(model3Abs);
            }
            catch (System.Exception)   // 잘못된 문자·너무 긴 경로 등 — 매니페스트는 사용자가 손댈 수 있는 텍스트다
            { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3 경로를 해석할 수 없습니다: {0}", M.model3)); return; }
            if (string.IsNullOrEmpty(model3DirAbs) || !CharacterPaths.IsInside(C.Entry.Dir, model3DirAbs))
            { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3 경로가 캐릭터 폴더 밖입니다: {0}", M.model3)); return; }

            var info = Model3Reader.FromFile(model3Abs);
            if (info == null) { CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("model3.json을 읽을 수 없습니다: {0}", M.model3)); return; }

            // 항상 전부 만든다(2026-08-29 결정: "일단 만들고 고민") — 원작자 자산이 있어도 파일은 전 슬롯·전 목록 생성.
            // 예전엔 "채울 수 있는" 곳만 골라 생성해서, 원작자 모션이 있는 캐릭터는 일괄 선택 [기본 모션만](스펙 2026-09-09 §5-3)을
            // 눌러도 체크할 생성물이 아예 없었다. 연결 규칙(표정 유지·모션 덧붙임)은 Live2DAutoSet.Apply가 정한다.
            var slots = EmotionSlots.All.ToList();
            const bool needIdle = true, needTouch = true;

            // 역할 맵 구성은 로더와 공용(스펙 2026-09-09 §5-2) — cdi3 힌트·금지 목록·시선 소유를 같은 함수가 정한다.
            var preNotes = new List<string>();
            var map = CharacterLoader.ResolveRoleMap(C, info, M, model3DirAbs, preNotes);

            var result = Live2DMotionCatalog.Build(map, slots, needIdle, needTouch);
            bool nothingBuilt = result.IsEmpty;   // 기록 전에 잡는다 — WriteAll이 실패 항목을 지우면 원인을 구분할 수 없다
            int written = Live2DAutoSet.WriteAll(model3DirAbs, result);
            if (written == 0)
            {
                // 항상 전 세트를 요청하므로(2026-08-29) "남은 슬롯" 분기는 사라졌다 — 못 만들었다면 파라미터 자체가 없는 것.
                var reason = nothingBuilt
                    ? Loc.T("이 모델에서 표준 ID/cdi3 이름 어느 쪽으로도 쓸 파라미터를 찾지 못했습니다.")
                    : Loc.T("만든 파일을 폴더에 저장하지 못했습니다(권한·잠금 확인).");
                Populate();   // 실패 요약도 성공 경로처럼 카드를 다시 세운 뒤 얹는다(반복 클릭 시 누적 방지)
                if (_diag != null)
                { _diag.text = reason + "\n" + string.Join("\n", preNotes.Concat(result.Notes)) + "\n" + _diag.text; RebuildLayout(); }
                CharacterAlert.Show(Loc.T(GenerateTitle), Loc.F("{0}\n자세한 내용은 진단 카드를 보세요.", reason));
                return;
            }

            var wired = Live2DAutoSet.Apply(M, result, baseDir);
            bool saved = SaveManifest();
            // 표정 재빌드 진단을 모션 재빌드가 지우지 않게 clearDiagnostics:false(OnAutoMap과 동일)
            CharacterLoader.RebuildExpressions(C);
            CharacterLoader.RebuildMotions(C, clearDiagnostics: false);
            Populate();
            if (_diag != null)
            {
                var lines = new List<string>
                { Loc.F(AutoGenDoneFormat, result.Expressions.Count, result.Idle.Count, result.Touch.Count, result.SensitiveChest.Count + result.SensitiveLower.Count, result.HeadTouch.Count) };
                if (!saved) lines.Add(Loc.T("⚠ 매니페스트 저장 실패 — 다음 실행에는 연결이 남지 않습니다"));
                lines.AddRange(wired);
                lines.AddRange(preNotes);
                lines.AddRange(result.Notes);
                // (시선 블렌드가 Additive로 바뀌어 "시선을 끄면 더 풍부" 안내는 더 이상 사실이 아니다 — 2026-08-20)
                _diag.text = string.Join("\n", lines) + "\n" + _diag.text;
                RebuildLayout();   // 진단 텍스트가 길어지면 DiagCard도 커져야 한다(CSF 중첩 — RebuildLayout 요약 참고)
            }
        }
    }
}
