// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterMappingController.AutoGenerate.cs
// CharacterMappingController의 "폴더 파일로 자동 배정"(확인 카드 → CharacterAutoMapper)·"표정·모션 만들기"(Live2DMotionCatalog →
// Live2DAutoSet.WriteAll/Apply)·"만든 표정·모션 삭제"(확인 카드 → 지우기) 조각과 그 셋(+ 부위 삭제 — .Motions)이 함께 쓰는 확인 카드(ShowConfirm — 글·확인 버튼 이름·
// 색·할 일을 펼칠 때마다 바꾼다, 스펙 2026-10-16 character-app-ui §7·§9-2, 캐릭터 앱 C6). 버튼 리스너는 본체 Bind가 건다.
// EN: Auto-generation partial of the mapping window: re-map from folder files (CharacterAutoMapper), synthesize the
//     oma_* expression/motion set (Live2DMotionCatalog + Live2DAutoSet) and delete it again (after a confirmation), plus the one
//     confirm card the re-map, delete and part-delete actions share. Wired from Bind.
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
using OpenMascotAI.Live2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>CharacterMappingController의 자동 배정·표정·모션 만들기 부분(partial, 2026-09-17 T6) — 폴더 파일 자동 배정(확인 카드 포함), 표정·모션 생성/삭제.</summary>
    public sealed partial class CharacterMappingController
    {
        /// <summary>
        /// 확인 카드를 그 일의 글·확인 버튼 이름으로 펼치고 본문을 바닥까지 내려 보이게 한다(카드는 스크롤 본문의 맨 아래 카드). danger면 확인 글자를 위험색으로(지우기·삭제
        /// — 공통 설계 §6-2), 아니면 원래 색. onOk는 [확인]을 누를 때 한 번(null이면 카드만 접는다 — 무인 미리보기). 카드가 없으면 아무것도 하지 않는다.
        /// </summary>
        void ShowConfirm(string text, string okLabel, bool danger, Action onOk)
        {
            if (_confirmCard == null) return;
            if (_confirmText != null) _confirmText.text = text;
            if (_confirmOkLabel != null)
            {
                _confirmOkLabel.text = okLabel;
                _confirmOkLabel.color = danger ? OpenMascotAI.Layout.UiTheme.Danger : _confirmOkColor;
            }
            _confirmAction = onOk;
            _confirmCard.SetActive(true);
            KeepButtonWidth(_confirmOkLabel);       // 켠 뒤에 잰다 — 한 번도 켜진 적 없는 라벨은 TMP가 깨어나지 않아 폭이 0으로 재어진다
            KeepButtonWidth(_confirmCancelLabel);
            RebuildLayout();   // 글 줄 수가 일마다 다르다 — 카드 높이를 먼저 맞추고 내린다
            var sr = transform.Find("Body")?.GetComponent<ScrollRect>();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = 0f; }
        }

        /// <summary>
        /// 확인 카드 버튼의 최소 폭을 라벨 폭에 맞춘다 — 글(남는 폭을 받는다, 한 줄 폭이 매우 크다)과 한 줄에 놓여 줄의 가로 배치가 모자란 폭을 최소 폭까지 줄이는데
        /// 씬의 버튼은 최소 폭이 없어, 서너 줄인 지우기 확인 옆에서 영어 'Delete'·'Cancel'이 'D…'로 잘렸다(C5·C6 실빌드). 이제 글이 남는 폭에서 더 감긴다.
        /// 라벨이 켜진 뒤에 부른다(꺼진 채 한 번도 켜진 적 없는 TMP는 폭을 0으로 잰다).
        /// </summary>
        static void KeepButtonWidth(TMP_Text label)
        {
            var button = label != null ? label.transform.parent : null;   // 라벨은 버튼 바로 아래(베이커 NewButton)
            if (button == null || !button.TryGetComponent(out LayoutElement le)) return;
            le.minWidth = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 28f;   // 좌우 14씩 — 라벨은 버튼에 꽉 차고(씬) 넘치면 말줄임이라 여백을 둔다
        }

        /// <summary>[폴더 파일로 자동 배정] — 확인 카드를 씬의 글·버튼 이름 그대로(Bind 때 기억한 것) 펼친다. [다시 배정]이 OnAutoMap.</summary>
        void ShowAutoMapConfirm() => ShowConfirm(_autoMapConfirm ?? "", _autoMapOk ?? "", false, OnAutoMap);

        /// <summary>확인 카드 [확인] — 펼칠 때 받은 일을 한 번 하고(카드는 먼저 접는다) 비운다.</summary>
        void OnConfirmOk()
        {
            var run = _confirmAction;
            HideConfirm();
            run?.Invoke();
        }

        /// <summary>확인 카드를 접고 펼친 일을 비운다([취소]·다시 채우기·무인 미리보기 다음).</summary>
        public void HideConfirm()
        {
            _confirmAction = null;
            if (_confirmCard != null) _confirmCard.SetActive(false);
        }

        /// <summary>
        /// 확인 카드의 글·확인 버튼 글자를 찾아 다시 배정의 씬 글(번역된 뒤 — SceneLocalizer는 Bind보다 먼저 돈다)과 확인 글자 색을 기억하고(Bind 1회), 긴 글이 잘리지
        /// 않게 줄 높이가 글을 따르게 한다 — 씬의 줄은 높이 40·글 32 고정(넘치면 말줄임)이라 서너 줄인 지우기 확인 글이 잘린다(최소 높이는 그대로 둔다).
        /// </summary>
        void BindConfirmCopy()
        {
            var row = _content.Find("ConfirmCard/MapConfirm");
            _confirmText = row != null ? row.Find("ConfirmText")?.GetComponent<TMP_Text>() : null;
            var ok = row != null ? row.Find("ConfirmOk") : null;
            _confirmOkLabel = ok != null ? ok.GetComponentInChildren<TMP_Text>(true) : null;
            var cancel = row != null ? row.Find("ConfirmCancel") : null;
            _confirmCancelLabel = cancel != null ? cancel.GetComponentInChildren<TMP_Text>(true) : null;
            if (_confirmText != null) _autoMapConfirm = _confirmText.text;
            if (_confirmOkLabel != null) { _autoMapOk = _confirmOkLabel.text; _confirmOkColor = _confirmOkLabel.color; }
            if (row != null && row.TryGetComponent(out LayoutElement rowLe) && rowLe.preferredHeight > 0f)
            { rowLe.minHeight = Mathf.Max(rowLe.minHeight, rowLe.preferredHeight); rowLe.preferredHeight = -1f; }
            if (_confirmText != null)
            {
                if (_confirmText.TryGetComponent(out LayoutElement textLe) && textLe.preferredHeight > 0f)
                { textLe.minHeight = Mathf.Max(textLe.minHeight, textLe.preferredHeight); textLe.preferredHeight = -1f; }
                _confirmText.overflowMode = TextOverflowModes.Overflow;
            }
            if (_confirmText == null || _confirmOkLabel == null) Debug.LogError("[CharacterMapping] 확인 카드 글·확인 버튼 없음(ConfirmCard/MapConfirm) — 베이커 미실행?");
        }

        /// <summary>
        /// [만든 표정·모션 삭제] — 지울 파일 수(버튼을 누른 시점의 캐릭터 폴더의 자동 생성 oma_ 파일)를 말하는 확인 카드를 펼친다([지우기](빨강)가 OnDeleteGenerated,
        /// 스펙 §9-2 — 전에는 확인 없이 바로 지웠다).
        /// </summary>
        void ShowDeleteGeneratedConfirm()
        {
            if (C == null || M == null || M.Kind == CharacterKind.Vrm) return;
            int count = CharacterLibrary.RelativeFiles(C.Entry.Dir).Count(Live2DAutoSet.IsOwnFile);
            ShowConfirm(OpenMascotAI.Settings.ConfirmText.GeneratedDelete(count), OpenMascotAI.Settings.ConfirmText.GeneratedDeleteOk, true, OnDeleteGenerated);
        }

        /// <summary>
        /// 무인 미리보기(-confirmpreview mapdelete·mapgroup, 캐릭터 앱 C6) — 실제 버튼과 같은 확인 카드를 펼치되 [확인]은 카드만 접는다(아무것도 지우지 않는다). 만든 파일·
        /// 부위가 없으면 예시 수(자동 생성 한 벌 — 표정 4·대기 11·터치 6·반응 4·민감 6·머리 2 = 33)·이름([그룹 추가]의 첫 이름)으로 보인다. 펼친 카드(없으면 null).
        /// </summary>
        public RectTransform PreviewConfirm(bool groupDelete)
        {
            if (_confirmCard == null) return null;
            if (groupDelete)
            {
                string name = M != null && M.partGroups != null && M.partGroups.Length > 0 ? M.partGroups[0].name : Loc.F("그룹 {0}", 1);
                ShowConfirm(OpenMascotAI.Settings.ConfirmText.GroupDelete(name), OpenMascotAI.Settings.ConfirmText.GroupDeleteOk, true, null);
            }
            else
            {
                int count = C != null ? CharacterLibrary.RelativeFiles(C.Entry.Dir).Count(Live2DAutoSet.IsOwnFile) : 0;
                ShowConfirm(OpenMascotAI.Settings.ConfirmText.GeneratedDelete(count > 0 ? count : 33), OpenMascotAI.Settings.ConfirmText.GeneratedDeleteOk, true, null);
            }
            return _confirmCard.transform as RectTransform;
        }

        /// <summary>확인 카드의 [확인] — 폴더 파일을 이름 기준으로 다시 배정한 새 매니페스트를 만들어 현재 것을 통째로 바꾼다.
        /// 텍스처 품질과 감정 이미지는 매핑이 아니므로 옮겨 싣고, 2D면 표정·모션을 재빌드한 뒤 창을 다시 채운다.</summary>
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

        /// <summary>같은 버튼이 상태에 따라 만들기/삭제를 한다 — 삭제는 확인 카드를 거친다(캐릭터 앱 C6). 라벨은 Populate의 RefreshActionLabels가 맞춘다.</summary>
        void OnGenerateButton() { if (_ownFilesPresent) ShowDeleteGeneratedConfirm(); else OnGenerate(); }

        /// <summary>
        /// 만든 표정·모션 삭제(2026-08-22) — 캐릭터 폴더의 oma_* 파일만 지우고(원작자 파일은 그대로) 매니페스트의 oma_ 연결을 풀어
        /// 만들기를 다시 시험할 수 있게 한다. 직접 고른 켜고 끄기도 처음으로 돌아가므로 확인 카드의 [지우기]에서만 부른다(스펙 §9-2, 캐릭터 앱 C6 — 전에는 확인 없이 지웠다).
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

        /// <summary>
        /// 자동 생성(스펙 2026-08-20, 2026-08-29 개정) — 로드된 모델의 파라미터만으로 기본기 세트 **전부**를
        /// model3 옆에 합성한다("일단 만들고 고민": 원작자 자산이 있어도 파일은 다 만든다). 연결은 Apply가 정한다 —
        /// 표정 슬롯은 원작자 유지(만든 파일은 드롭다운 후보로만 노출), 모션 목록은 원작자가 있어도 생성물을 덧붙인다
        /// (안 그러면 일괄 선택 [기본 모션만](스펙 2026-09-09 §5-3)이 빈 목록이 된다). oma_* 파일만 쓰므로 원작자 자산은 건드리지 않는다.
        /// 호출 순서 계약: WriteAll이 기록 실패 항목을 결과에서 지운 뒤에야 Apply가 존재하는 파일만 연결한다.
        /// </summary>
        /// <summary>"표정·모션 만들기" 본체(설계 배경은 바로 위 설명) — model3 경로를 캐릭터 폴더 안으로 검증하고,
        /// 역할 맵(CharacterLoader.ResolveRoleMap) → 카탈로그 빌드 → 파일 기록 → 매니페스트 연결 → 재빌드 → Populate 순으로 진행한다.
        /// 하나도 못 썼으면 원인(파라미터 없음/저장 실패)을 진단과 팝업에 적고 멈춘다. Live2D 전용.</summary>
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
