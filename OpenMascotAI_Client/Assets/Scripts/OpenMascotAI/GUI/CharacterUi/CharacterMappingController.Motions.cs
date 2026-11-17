// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterMappingController.Motions.cs
// CharacterMappingController의 모션·부위 조각 — 대기/터치/반응/부위 체크리스트 채우기(MotionRow 프리팹), 3D 기본 제공 행(builtinDisabled),
// 빈 목록 경고, 한 번에 고르기, 부위 행(PartGroupRow 프리팹 — 옛 '파츠 그룹', 고급 카드)과 "캐릭터에서 고르기"(CharacterDragController.CharacterClicked 가로채기).
// 줄 글은 표시 이름 + 흐린 출처 표시(캐릭터 앱 C8 — Characters/Ui/MappingNames: 자동 생성 이름표·폴더·확장자 빼기·겹침 괄호), 원래 경로·키는 풍선(GUI/Widgets/HoverHint),
// 파일에서 온 이름은 사용자 데이터 표지(UiTextRole — 기본 화면 글 검사 밖). 3D 기본 제공 줄은 이름표(MappingNames.BuiltinNames — 앱 글이라 표지 없이 글 검사가 본다,
// 캐릭터 앱 C9 — C7·C8 검토 후속 I-5). 후보·정렬·토글 규칙은 Characters/Ui/CharacterUiModel(순수)에 있다.
// EN: Motion/group partial: fills the idle/touch/react/group checklists from MotionRow prefabs, builtin rows for VRM,
//     empty-list hints, bulk presets, part-group rows and the "pick from character" click capture. Rules live in CharacterUiModel.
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
    /// <summary>CharacterMappingController의 모션 체크리스트·파츠 그룹 부분(partial, 2026-09-17 T6) — 목록 채우기·내장 행·빈 목록 경고·일괄 선택·그룹 추가/고르기.</summary>
    public sealed partial class CharacterMappingController
    {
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

        /// <summary>목록 하나(스펙 2026-09-09 모션 체크리스트 §5-2): 폴더 후보(원작자 → 프로그램, 출처·Ordinal) + 3D면 그 목록 계열의 기본 제공 행(토글 가능,
        /// builtinDisabled 기록) + 후보에 없는데 체크된 파일(단계 토큰 원작자 파일 등)은 '목록 밖' 줄로 보여 끌 수 있게 한다. 체크 0개면 카드의 EmptyHint를 켠다.</summary>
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
                var keys = CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName);
                var names = MappingNames.DisplayNames(keys);   // 이름표에 없는 키(사용자가 넣은 파일)의 이름 — 폴더·확장자를 뺀 이름(겹치면 폴더 괄호), 키는 풍선
                for (int i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    bool on = !CharacterUiModel.Contains(M.builtinDisabled, k);
                    bool fromTable = MappingNames.TryBuiltinName(k, out var builtinName);   // 앱이 싣는 52개는 한국어 이름표(I-5)
                    AddBuiltinRow(list, k, fromTable ? builtinName : names[i], fromTable, on, o =>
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

        /// <summary>
        /// 줄의 출처 표시(스펙 §7 — 캐릭터 앱 C8): 후보 밖 체크 파일 → '목록 밖'(출처를 가를 근거가 없다), 그 밖은 SourceOf의 출처('캐릭터'·'자동 생성').
        /// 3D 폴더 .vrma는 항상 캐릭터 파일이다(SourceOf의 oma_ 이름 규칙은 2D 생성물 전용). 기본 제공 줄은 AddBuiltinRow가 붙인다.
        /// </summary>
        static string SourceWordOf(string file, bool vrm, bool orphan)
            => orphan ? MappingNames.OrphanWord
             : MappingNames.SourceWord(vrm ? CharacterUiModel.MotionSource.Author : CharacterUiModel.SourceOf(file, false));

        /// <summary>
        /// 줄 라벨을 쓰고 풍선(원래 경로 — '목록 밖'은 그 뜻 + 경로)을 단다. fromFileName이면 파일 이름에서 온 이름이라 사용자 데이터 표지를 붙인다(이름표의 자동 생성 이름은
        /// 앱 글이라 붙이지 않는다 — 기본 화면 글 검사가 본다).
        /// </summary>
        void SetRowLabel(TMP_Text lbl, string name, string sourceWord, string tip, bool fromFileName)
        {
            if (lbl == null) return;
            lbl.text = MappingNames.RowLabel(name, sourceWord);
            HoverHint.Attach(lbl.rectTransform, _panelRt, tip);
            if (fromFileName) UiTextRole.Mark(lbl.gameObject, UiTextRole.Kind.UserData);
        }

        /// <summary>카드의 EmptyHint 행을 체크 수가 0일 때만 켜고 문구를 채운다.</summary>
        void SetEmptyHint(MotionListKind kind, int checkedCount)
        {
            if (!_emptyHints.TryGetValue(kind, out var row) || row == null) return;
            var txt = row.transform.Find("Text")?.GetComponent<TMP_Text>();
            if (txt != null) txt.text = Loc.T(MappingWindowModel.EmptyListHint);
            row.SetActive(checkedCount == 0);
        }

        /// <summary>
        /// 대기·터치·반응·부위 네 목록이 모두 이 함수로 채워진다. <paramref name="candidateFiles"/>는 FillChecklist가 정한
        /// 후보(폴더 후보 + 후보 밖 체크 파일)이고, <paramref name="orphans"/>에 든 파일은 출처 대신 '목록 밖'을 단다 —
        /// 후보 규칙 밖이라 출처를 붙일 근거가 없고, 사용자는 "왜 여기 있나"보다 "끌 수 있나"가 필요하다. 줄 이름은 목록 전체로 정한다(겹치면 폴더 괄호).
        /// </summary>
        void FillMotionList(Transform list, IEnumerable<string> candidateFiles, string[] selected, Action<string, bool> onToggle,
            List<string> orphans = null)
        {
            if (list == null) return;
            Clear(list);   // 프리팹이 없어도 옛 행은 지운다
            if (_motionRowPrefab == null) return;
            bool vrm = M != null && M.Kind == CharacterKind.Vrm;
            var files = candidateFiles.ToList();
            var names = MappingNames.DisplayNames(files);
            for (int i = 0; i < files.Count; i++)
            {
                var file = files[i];
                var row = Instantiate(_motionRowPrefab, list); row.name = file;
                OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
                var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                bool orphan = orphans != null && orphans.Contains(file);
                // '목록 밖' 풍선은 폴더에 있는지로 가른다(대개는 폴더에 있지만 이 목록의 후보 규칙 밖 — C7·C8 검토 후속 M-7)
                SetRowLabel(lbl, names[i], SourceWordOf(file, vrm, orphan), orphan ? MappingNames.OrphanTipFor(CharacterUiModel.Contains(_filesArr, file)) + "\n" + file : file,
                    fromFileName: orphan || vrm || !MappingNames.TryAutoGenName(file, out _));
                var tg = row.GetComponent<Toggle>();
                if (tg != null) { tg.SetIsOnWithoutNotify(CharacterUiModel.Contains(selected, file)); var f = file; tg.onValueChanged.AddListener(on => { if (!_suppress) onToggle(f, on); }); }
                var play = row.transform.Find("Play")?.GetComponent<Button>();
                if (play != null) { var f = file; play.onClick.AddListener(() => PreviewMotion(f)); }
            }
        }

        /// <summary>
        /// 3D 기본 제공 클립 행(스펙 §5-2·§7 — 옛 '[내장]') — 체크는 builtinDisabled의 반대이고, 토글·미리보기 모두 가능하다. name = 표시 이름(키는 풍선).
        /// fromTable = 이름표(MappingNames.BuiltinNames)의 앱 글 — 아니면(사용자가 넣은 파일의 이름) 사용자 데이터 표지를 단다.
        /// </summary>
        void AddBuiltinRow(Transform list, string key, string name, bool fromTable, bool on, Action<bool> onToggle)
        {
            if (list == null || _motionRowPrefab == null) return;
            var row = Instantiate(_motionRowPrefab, list); row.name = "builtin_" + key;
            OpenMascotAI.GUI.Localize.SceneLocalizer.Apply(row);   // 프리팹 에셋이라 씬 스윕을 못 받았다
            var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            SetRowLabel(lbl, name, MappingNames.BuiltinWord, key, fromFileName: !fromTable);   // 이름표 이름은 앱 글(번역 — 글 검사가 본다), 그 밖은 파일 이름
            var tg = row.GetComponent<Toggle>();
            if (tg != null) { tg.SetIsOnWithoutNotify(on); tg.interactable = true; tg.onValueChanged.AddListener(v => { if (!_suppress) onToggle(v); }); }
            var play = row.transform.Find("Play")?.GetComponent<Button>();
            if (play != null) play.onClick.AddListener(() =>
            { if (C?.VrmMotions != null && C.VrmMotions.DefaultByKey.TryGetValue(key, out var clip) && C.VrmDriver != null) C.VrmDriver.PlayMotion(clip); });
        }

        /// <summary>부위 행(옛 '파츠 그룹' — 고급 카드)을 매니페스트 partGroups 순서로 다시 만든다 — 이름·접두사(2D는 드로어블 ID, 3D는 본 토큰) 입력칸,
        /// [고르기]/[모션…]/[삭제] 버튼(폭은 라벨에 맡긴다 — <see cref="FitRowButtons"/>), 접었다 펴는 그룹 모션 체크리스트. 입력칸 변경은 onEndEdit에서 즉시 저장.</summary>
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
                FitRowButtons(row.transform.Find("Buttons"));   // 번역된 라벨에 맞춘 버튼 폭(영어 'Motions...')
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
                    // 자동 부위(2D 머리·몸·가슴·아래 / 3D 가슴·아래)는 지워도 다음 로드에 되살아난다(CharacterManifest.EnsureAutoGroups) — 지우는 척하지 않고
                    // 상태 줄로 까닭을 알린다(점검 2026-11-17 K-21)
                    if (M.IsAutoGroup(M.partGroups[index].name))
                    {
                        HideConfirm();
                        SetStatus(MappingWindowModel.AutoPartKept(M.partGroups[index].name), warn: true);
                        return;
                    }
                    // 바로 지우지 않고 확인 카드로 — 그 부위 이름과 함께 사라지는 터치 반응을 말한다(스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C6)
                    ShowConfirm(OpenMascotAI.Settings.ConfirmText.GroupDelete(M.partGroups[index].name), OpenMascotAI.Settings.ConfirmText.GroupDeleteOk, true,
                        () => RemoveGroup(index));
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

        /// <summary>
        /// 부위 줄 버튼([캐릭터에서 고르기]·[모션…]·[삭제])의 폭을 라벨에 맡긴다 — 프리팹(CharacterUiBaker)은 폭을 한국어 라벨 길이로 굳혀(최소 72)
        /// 영어 'Motions...'가 'Motion…'으로 잘렸다(캐릭터 앱 C7·C8 실빌드 — 글 쏟기 넘침·확인 카드 미리보기 그림). 버튼 안 가로 배치(좌우 14)가 라벨의 선호 폭을
        /// 올려 보내므로 꺼진 고급 카드 안에서 만들어도 켜질 때 레이아웃이 잰다(라벨 폭을 직접 재면 꺼진 TMP는 0 — C5·C6 교훈). 최소 72는 그대로 둔다 —
        /// 한국어 줄은 전과 같은 폭. 베이커 FitButtonToLabel과 같은 꼴(flexible 0을 명시 — -1이면 가로 배치 값으로 떨어진다), 프리팹은 다시 굽지 않는다.
        /// 있는 컴포넌트는 TryGetComponent로 찾는다 — 'GetComponent ?? AddComponent'는 에디터의 가짜 null을 지나쳐 없는 가로 배치를 만지다 예외가 났고, 창을 채우던
        /// Populate가 목록을 모두 비웠다(에디터 PlayMode에서 자동 부위가 있는 모든 캐릭터 — 캐릭터 앱 C9, C7·C8 검토 후속 I-2; 실빌드는 진짜 null이라 지나갔다).
        /// </summary>
        static void FitRowButtons(Transform buttons)
        {
            if (buttons == null) return;
            foreach (Transform b in buttons)
            {
                if (!b.TryGetComponent(out Button _)) continue;
                if (!b.TryGetComponent(out LayoutElement le)) le = b.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = -1f; le.minWidth = 72f; le.flexibleWidth = 0f; le.flexibleHeight = 0f;
                if (!b.TryGetComponent(out HorizontalLayoutGroup hlg)) hlg = b.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 0, 0); hlg.spacing = 0f; hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            }
        }

        /// <summary>확인 카드 [삭제] — index번째 부위를 지워 저장하고 창을 다시 채운다(범위 밖이면 아무것도 하지 않는다 — 목록이 바뀌면 다시 채우기가 카드를 접는다).</summary>
        void RemoveGroup(int index)
        {
            if (M == null || index < 0 || index >= M.partGroups.Length) return;
            var l = M.partGroups.ToList(); l.RemoveAt(index); M.partGroups = l.ToArray(); SaveManifest(); Populate();
        }

        /// <summary>[부위 추가](옛 [그룹 추가]) — "부위 n" 이름의 빈 부위를 덧붙여 저장하고 창을 다시 채운다.</summary>
        void OnAddGroup()
        {
            if (M == null) return;
            var l = M.partGroups.ToList(); l.Add(new PartGroup { name = MappingWindowModel.NewPartName(l.Count + 1) }); M.partGroups = l.ToArray();
            SaveManifest(); Populate();
        }

        // "캐릭터에서 고르기": 다음 캐릭터 클릭 1회를 가로채 드로어블 ID를 접두사에 추가
        /// <summary>[캐릭터에서 고르기] — 해당 부위를 대기 상태로 무장하고 상태 줄(맨 위 한 줄 아래 — 캐릭터 앱 C8, 옛 진단 칸)에 안내를 띄운다.</summary>
        void ArmPick(int groupIndex) { SetPicking(groupIndex); SetStatus(Loc.T(MappingWindowModel.PickHint)); }

        /// <summary>고르기 무장/해제의 단일 출처 — 무장 중에는 터치 모션을 억제한다(스펙 §8-2).
        /// 고르려고 누른 클릭에 모션이 딸려 나오면 정작 고르려던 부위가 움직여 버린다.</summary>
        void SetPicking(int groupIndex)
        {
            _pickingGroup = groupIndex;
            if (_emotial != null) _emotial.SuppressTouch = groupIndex >= 0;
        }

        /// <summary>CharacterClicked 구독 — 고르기 대기 중일 때만 클릭된 부위(2D는 히트 캐시의 실제 드로어블 이름, 3D는 본 토큰)를
        /// 그룹 접두사에 추가·저장하고 대기를 푼다.</summary>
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
    }
}
