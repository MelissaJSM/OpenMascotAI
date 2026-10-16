// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/QuietHotkeyUiBaker.cs
// MainScene 설정창 기타 탭에 클라이언트 기능 2(K9)의 카드 셋을 굽는 증분 베이커 — '리얼톡 검색' 카드 바로 뒤에
// ① 방해 금지(F13): 시간대 토글 · 시작~끝 시각 입력칸 둘 · 앞 창 프로그램 목록 입력칸 · 안내 줄
// ② 알림 필터(F14): 허용 목록 · 차단 목록 · 같은 앱 최소 간격(초) 입력칸 · 바쁠 때 모으기 토글 · 안내 줄
// ③ 단축키(F8/C9): 행 자리(HotkeyRows, 다섯 줄 높이) · 비활성 행 템플릿(자비스 탭 행 템플릿 복제 + 상태 줄) · 안내 줄 — 행 자체는 런타임(HotkeyRowsController)이 조립한다.
// 카드는 '마이크·리얼톡 복원' 카드(머리 스타일)를, 토글 행은 그 카드의 토글 행을, 입력 행은 서버 탭의 '서버 포트 번호' 행을 복제한다. 배선은 전부 런타임
// (QuietCardsBinder·HotkeyRowsController — UiRuntimeBootstrap.QuietHotkeys). 카드 순서 정본은 SettingsWordingBaker.EtcAddedOrder(K7·K8 순서 유지).
// 메뉴 Tools/OpenMascotAI/Bake Quiet & Hotkey Cards 또는 -executeMethod OpenMascotAI.EditorTools.QuietHotkeyUiBaker.Bake(저장)·Verify(저장 없이 검사)·Dump(구조 로그).
// 멱등(있으면 재사용해 값만 맞춘다). 씬만 저장한다 — 동적 폰트 아틀라스(Assets/Fonts, git 제외 사용자 파일)를 저장하지 않으려고 AssetDatabase.SaveAssets는 부르지 않는다.
// EN: Incremental scene baker for the K9 Etc-tab cards (do-not-disturb, notification filter, shortcut slot + row template), inserted right
//     after the RealTalk lookup card. Clones existing card/toggle/input rows for the look; all wiring is runtime. Bake saves the scene
//     only; Verify checks without saving; Dump logs the relevant structure.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Q = OpenMascotAI.GUI.SettingsUi.QuietCardsBinder;
using H = OpenMascotAI.GUI.SettingsUi.HotkeyRowsController;

namespace OpenMascotAI.EditorTools
{
    /// <summary>K9 기타 탭 카드(방해 금지·알림 필터·단축키 자리) 베이크(증분·멱등) + 저장 없는 검증 + 구조 덤프.</summary>
    public static class QuietHotkeyUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>기타 탭 본문.</summary>
        const string EtcContentPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Etc/Viewport/Content";
        /// <summary>서버 탭 본문(입력 행 복제 원본).</summary>
        const string MonitoringContentPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Monitoring/Viewport/Content";
        /// <summary>자비스 탭 카드(행 템플릿 복제 원본).</summary>
        const string JarvisCardPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Jarvis/Viewport/Content/Card";

        /// <summary>카드·토글 행 복제 원본(K8까지의 기타 탭 카드와 같은 외관).</summary>
        const string SourceCardName = "RestoreLastStateCard", SourceToggleName = "IsRestoreLastState";
        /// <summary>새 카드를 끼울 자리 — 이 카드 바로 뒤(리얼톡 묶음 끝).</summary>
        const string AnchorCardName = "RealTalkLookupCard";
        /// <summary>입력 행 복제 원본(서버 탭).</summary>
        const string PortRowName = "ServerPort", PortLabelName = "ServerPortText", PortInputName = "ServerPortInput";
        /// <summary>자비스 행 템플릿 이름(라벨 + 버튼).</summary>
        const string JarvisRowTemplateName = "RowTemplate";

        // ── 치수(px) — 카드 안 행 폭은 686(카드 710 − 좌우 여백 12) ──
        const float RowHeight = 50f;
        const float RightInset = 16f, LabelLeft = 16f, Gap = 8f;
        const float ToggleLabelWidth = 520f;                         // 토글 행 라벨 — 영어 포함 한 줄(하루 첫 인사 카드와 같은 폭)
        const float ListInputWidth = 380f, ListLabelWidth = 250f;    // 목록 입력 행
        const float TimeInputWidth = 110f, SeparatorWidth = 24f;     // 시각 입력 행
        const float IntervalInputWidth = 160f, IntervalLabelWidth = 450f;
        const float HintHeight = 66f, HotkeyHintHeight = 44f, HintInset = 16f;
        /// <summary>단축키 행 높이 — 라벨(위) + 상태 줄(아래) 두 줄.</summary>
        public const float HotkeyRowHeight = 56f;
        /// <summary>목록 입력칸 안쪽 글자 여백(왼쪽 정렬).</summary>
        const float InputTextInset = 10f;

        /// <summary>요소를 굽고 SelfCheck 뒤 씬을 저장한다. 원본·대상 경로가 없으면 예외(저장하지 않는다).</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Quiet & Hotkey Cards")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var monitoring = FindInScene(scene, MonitoringContentPath) ?? throw new Exception(MonitoringContentPath + " 없음");
            var jarvisCard = FindInScene(scene, JarvisCardPath) ?? throw new Exception(JarvisCardPath + " 없음");
            var srcCard = etc.Find(SourceCardName) as RectTransform ?? throw new Exception(SourceCardName + " 없음 — RestoreLastStateRowBaker 먼저");
            var srcToggle = srcCard.Find(SourceToggleName) as RectTransform ?? throw new Exception(SourceCardName + "/" + SourceToggleName + " 없음");
            var portRow = FindByName(monitoring, PortRowName) as RectTransform ?? throw new Exception("서버 탭 " + PortRowName + " 행 없음");
            var rowTemplate = jarvisCard.Find(JarvisRowTemplateName) as RectTransform ?? throw new Exception("자비스 탭 " + JarvisRowTemplateName + " 없음 — JarvisTabBaker 먼저");
            var anchor = etc.Find(AnchorCardName) ?? throw new Exception(AnchorCardName + " 없음 — RealTalkLookupRowBaker 먼저");

            var dnd = EnsureCard(etc, srcCard, Q.DndCardName, Q.DndHeader);
            var dndToggle = EnsureToggleRow(dnd, srcToggle, Q.DndScheduleToggle, Q.DndScheduleLabel, false);
            var dndTime = EnsureTimeRow(dnd, portRow);
            var dndApps = EnsureInputRow(dnd, portRow, Q.DndAppsRow, Q.DndAppsLabel, Q.DndAppsInput, Q.DndAppsLabelText, ListLabelWidth, ListInputWidth,
                                         Q.DndAppsPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, leftAlign: true);
            var dndHint = EnsureHint(dnd, Q.DndHint, Q.DndHintText, HintHeight);
            Order(dnd, dndToggle, dndTime, dndApps, dndHint);

            var filter = EnsureCard(etc, srcCard, Q.FilterCardName, Q.FilterHeader);
            var allow = EnsureInputRow(filter, portRow, Q.AllowRow, Q.AllowLabel, Q.AllowInput, Q.AllowLabelText, ListLabelWidth, ListInputWidth,
                                       Q.AllowPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, leftAlign: true);
            var block = EnsureInputRow(filter, portRow, Q.BlockRow, Q.BlockLabel, Q.BlockInput, Q.BlockLabelText, ListLabelWidth, ListInputWidth,
                                       Q.BlockPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, leftAlign: true);
            var interval = EnsureInputRow(filter, portRow, Q.IntervalRow, Q.IntervalLabel, Q.IntervalInput, Q.IntervalLabelText, IntervalLabelWidth, IntervalInputWidth,
                                          Q.IntervalPlaceholder, TMP_InputField.ContentType.IntegerNumber, Q.IntervalMaxChars, leftAlign: false);
            var collect = EnsureToggleRow(filter, srcToggle, Q.CollectToggle, Q.CollectLabel, true);
            var filterHint = EnsureHint(filter, Q.FilterHint, Q.FilterHintText, HintHeight);
            Order(filter, allow, block, interval, collect, filterHint);

            var hotkeys = EnsureCard(etc, srcCard, H.CardName, H.HeaderText);
            var rows = EnsureHotkeyRows(hotkeys);
            var template = EnsureHotkeyTemplate(hotkeys, rowTemplate);
            var hotkeyHint = EnsureHint(hotkeys, H.HintName, H.HintText, HotkeyHintHeight);
            Order(hotkeys, rows, template, hotkeyHint);

            // 리얼톡 묶음 끝 바로 뒤에 방해 금지 → 알림 필터 → 단축키 (세로 레이아웃이라 형제 순서 = 화면 순서, SettingsWordingBaker.EtcAddedOrder와 같다)
            dnd.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            filter.SetSiblingIndex(dnd.GetSiblingIndex() + 1);
            hotkeys.SetSiblingIndex(filter.GetSiblingIndex() + 1);
            MarkChanged(etc);

            SelfCheck(etc);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[QuietHotkeyUiBaker] OK — 방해 금지·알림 필터·단축키 카드\n" + DumpOrder(etc));
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Quiet & Hotkey Cards")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            SelfCheck(etc);
            Debug.Log("[QuietHotkeyUiBaker] VERIFY OK\n" + DumpOrder(etc));
        }

        /// <summary>이 베이커와 기타 탭을 함께 굽는 앞 베이커들(표기·카드 순서 SettingsWordingBaker, 하루 첫 인사 ServerFeatureUiBaker)의 저장 없는 검증을 한 번에.</summary>
        public static void VerifyWithNeighbors()
        {
            Verify();
            SettingsWordingBaker.Verify();
            ServerFeatureUiBaker.Verify();
            Debug.Log("[QuietHotkeyUiBaker] VERIFY WITH NEIGHBORS OK");
        }

        // ── 카드·행 ───────────────────────────────────────────────────────────

        /// <summary>카드 — 있으면 재사용, 없으면 원본 카드를 복제해 머리만 남기고 비운다. 머리 문구를 맞춘다.</summary>
        static RectTransform EnsureCard(Transform etc, RectTransform srcCard, string name, string header)
        {
            var card = etc.Find(name) as RectTransform;
            if (card == null)
            {
                var go = Object.Instantiate(srcCard.gameObject, etc);
                go.name = name;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                card = (RectTransform)go.transform;
                for (int i = card.childCount - 1; i >= 0; i--)
                {
                    var child = card.GetChild(i);
                    if (child.name != "CardHeader") Object.DestroyImmediate(child.gameObject);
                }
            }
            var head = card.Find("CardHeader") ?? throw new Exception(name + "/CardHeader 없음");
            SetText(head, header);
            ClearPersistentCalls(card);
            return card;
        }

        /// <summary>토글 행 — 원본 토글 행 복제(스위치 외관·ToggleSwitchVisual 참조는 복제본 안으로 따라온다). 라벨·폭·기본값을 맞춘다.</summary>
        static RectTransform EnsureToggleRow(RectTransform card, RectTransform srcToggle, string name, string label, bool defaultOn)
        {
            var row = card.Find(name) as RectTransform;
            if (row == null)
            {
                var go = Object.Instantiate(srcToggle.gameObject, card);
                go.name = name;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                row = (RectTransform)go.transform;
            }
            var labelRt = row.Find("Text (TMP)") as RectTransform ?? throw new Exception(name + "/Text (TMP) 없음");
            SetText(labelRt, label);
            labelRt.sizeDelta = new Vector2(ToggleLabelWidth, labelRt.sizeDelta.y);
            MarkChanged(labelRt);
            var toggle = row.GetComponent<Toggle>() ?? throw new Exception(name + " 행에 Toggle 없음");
            toggle.SetIsOnWithoutNotify(defaultOn);   // 런타임 LoadAll이 저장값으로 맞추지만 씬 값도 기본과 같게
            MarkChanged(toggle);
            ClearPersistentCalls(row);
            return row;
        }

        /// <summary>
        /// 입력 행 — 서버 포트 행 복제(라벨 + 입력칸). 라벨은 왼쪽 위 기준 labelWidth, 입력칸은 오른쪽 위 기준 inputWidth. 자리표시·내용 형식·글자 수 상한을 맞추고,
        /// 목록 입력칸은 왼쪽 정렬 + 안쪽 여백. 값은 비워 둔다(런타임 LoadAll이 저장값을 넣는다).
        /// </summary>
        static RectTransform EnsureInputRow(RectTransform card, RectTransform portRow, string name, string labelName, string inputName, string label,
                                            float labelWidth, float inputWidth, string placeholder, TMP_InputField.ContentType contentType, int maxChars, bool leftAlign)
        {
            var row = card.Find(name) as RectTransform;
            if (row == null)
            {
                var go = Object.Instantiate(portRow.gameObject, card);
                go.name = name;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                row = (RectTransform)go.transform;
                (row.Find(PortLabelName) ?? throw new Exception("복제 행에 " + PortLabelName + " 없음")).name = labelName;
                (row.Find(PortInputName) ?? throw new Exception("복제 행에 " + PortInputName + " 없음")).name = inputName;
            }
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            MarkChanged(row);
            var labelRt = row.Find(labelName) as RectTransform ?? throw new Exception(name + "/" + labelName + " 없음");
            SetText(labelRt, label);
            labelRt.anchorMin = labelRt.anchorMax = new Vector2(0f, 1f);
            labelRt.pivot = new Vector2(0f, 1f);
            labelRt.anchoredPosition = new Vector2(LabelLeft, 0f);
            labelRt.sizeDelta = new Vector2(labelWidth, RowHeight);
            MarkChanged(labelRt);
            var inputRt = row.Find(inputName) as RectTransform ?? throw new Exception(name + "/" + inputName + " 없음");
            ConfigureInput(inputRt, -RightInset, inputWidth, placeholder, contentType, maxChars, leftAlign);
            ClearPersistentCalls(row);
            return row;
        }

        /// <summary>
        /// 시각 행 — 입력 행 하나(라벨 "시간" + 끝 시각 입력칸)에 구분자 "~"와 시작 시각 입력칸(끝 입력칸 복제)을 왼쪽에 더한다: [시간] … [시작] ~ [끝].
        /// </summary>
        static RectTransform EnsureTimeRow(RectTransform card, RectTransform portRow)
        {
            var row = EnsureInputRow(card, portRow, Q.DndTimeRow, Q.DndTimeLabel, Q.DndEndInput, Q.DndTimeLabelText, 200f, TimeInputWidth,
                                     "07:00", TMP_InputField.ContentType.Standard, Q.TimeMaxChars, leftAlign: false);
            var end = (RectTransform)row.Find(Q.DndEndInput);
            float sepRight = RightInset + TimeInputWidth + 4f;
            var sep = row.Find(Q.DndTimeSeparator) as RectTransform;
            if (sep == null)
            {
                var go = new GameObject(Q.DndTimeSeparator, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                sep = (RectTransform)go.transform;
                sep.SetParent(row, false);
            }
            sep.anchorMin = sep.anchorMax = new Vector2(1f, 1f);
            sep.pivot = new Vector2(1f, 1f);
            sep.anchoredPosition = new Vector2(-sepRight, 0f);
            sep.sizeDelta = new Vector2(SeparatorWidth, RowHeight);
            MarkChanged(sep);
            var sepTmp = sep.GetComponent<TMP_Text>();
            var font = row.Find(Q.DndTimeLabel).GetComponent<TMP_Text>();
            sepTmp.font = font.font;
            sepTmp.fontSharedMaterial = font.fontSharedMaterial;
            sepTmp.text = "~";
            sepTmp.fontSize = UiTheme.FontBody;
            sepTmp.color = UiTheme.TextSecondary;
            sepTmp.alignment = TextAlignmentOptions.Center;
            sepTmp.textWrappingMode = TextWrappingModes.NoWrap;
            sepTmp.raycastTarget = false;
            MarkChanged(sepTmp);

            var start = row.Find(Q.DndStartInput) as RectTransform;
            if (start == null)
            {
                var go = Object.Instantiate(end.gameObject, row);
                go.name = Q.DndStartInput;
                start = (RectTransform)go.transform;
            }
            ConfigureInput(start, -(sepRight + SeparatorWidth + 4f), TimeInputWidth, "23:00", TMP_InputField.ContentType.Standard, Q.TimeMaxChars, false);
            // 라벨 → 시작 → 구분자 → 끝 순으로 고정한다(그리기 순서는 서로 겹치지 않아 상관없지만 읽기 쉽게). 라벨 기준 절대 자리라 다시 구워도 순서가 바뀌지 않는다.
            int first = row.Find(Q.DndTimeLabel).GetSiblingIndex() + 1;
            start.SetSiblingIndex(first);
            sep.SetSiblingIndex(first + 1);
            end.SetSiblingIndex(first + 2);
            ClearPersistentCalls(row);
            return row;
        }

        /// <summary>입력칸 하나 — 오른쪽 위 기준 x 위치·폭, 자리표시, 내용 형식, 상한, 정렬. 값은 비운다.</summary>
        static void ConfigureInput(RectTransform inputRt, float x, float width, string placeholder, TMP_InputField.ContentType contentType, int maxChars, bool leftAlign)
        {
            inputRt.anchorMin = inputRt.anchorMax = new Vector2(1f, 1f);
            inputRt.pivot = new Vector2(1f, 1f);
            inputRt.anchoredPosition = new Vector2(x, 0f);
            inputRt.sizeDelta = new Vector2(width, RowHeight);
            MarkChanged(inputRt);
            var input = inputRt.GetComponent<TMP_InputField>() ?? throw new Exception(inputRt.name + "에 TMP_InputField 없음");
            input.contentType = contentType;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = maxChars;
            input.SetTextWithoutNotify("");
            MarkChanged(input);
            var align = leftAlign ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            if (input.placeholder is TMP_Text ph)
            {
                ph.text = placeholder;
                ph.alignment = align;
                ph.fontSize = UiTheme.FontMedium;
                var c = UiTheme.TextSecondary;
                ph.color = c;
                ph.raycastTarget = false;
                MarkChanged(ph);
            }
            if (input.textComponent != null)
            {
                input.textComponent.alignment = align;
                MarkChanged(input.textComponent);
            }
            if (input.textViewport != null)
            {
                float inset = leftAlign ? InputTextInset : 0f;
                input.textViewport.offsetMin = new Vector2(inset, input.textViewport.offsetMin.y);
                input.textViewport.offsetMax = new Vector2(-inset, input.textViewport.offsetMax.y);
                MarkChanged(input.textViewport);
            }
        }

        /// <summary>카드 아래 안내 줄 — 접속 토큰 안내 줄과 같은 규칙(작은 글씨·보조색·클릭 투과·말줄임). 높이는 LayoutElement로 고정.</summary>
        static RectTransform EnsureHint(RectTransform card, string name, string text, float height)
        {
            var hint = card.Find(name) as RectTransform;
            if (hint == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
                hint = (RectTransform)go.transform;
                hint.SetParent(card, false);
            }
            hint.anchorMin = hint.anchorMax = new Vector2(0f, 1f);
            hint.pivot = new Vector2(0.5f, 1f);
            hint.sizeDelta = new Vector2(686f, height);
            MarkChanged(hint);
            var le = hint.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            MarkChanged(le);
            var tmp = hint.GetComponent<TMP_Text>();
            var body = card.Find("CardHeader").GetComponent<TMP_Text>();
            tmp.font = body.font;
            tmp.fontSharedMaterial = body.fontSharedMaterial;
            tmp.text = text;
            tmp.fontSize = UiTheme.FontSmall;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.margin = new Vector4(HintInset, 4f, HintInset, 0f);
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            MarkChanged(tmp);
            return hint;
        }

        /// <summary>단축키 행 자리 — 세로 레이아웃(행 높이는 행이 정한다) + 다섯 줄 높이. 런타임 HotkeyRowsController가 여기에 행을 쌓는다.</summary>
        static RectTransform EnsureHotkeyRows(RectTransform card)
        {
            var rows = card.Find(H.RowsName) as RectTransform;
            if (rows == null)
            {
                var go = new GameObject(H.RowsName, typeof(RectTransform), typeof(VerticalLayoutGroup));
                rows = (RectTransform)go.transform;
                rows.SetParent(card, false);
            }
            for (int i = rows.childCount - 1; i >= 0; i--) Object.DestroyImmediate(rows.GetChild(i).gameObject);   // 행은 런타임 전용
            rows.anchorMin = rows.anchorMax = new Vector2(0f, 1f);
            rows.pivot = new Vector2(0.5f, 1f);
            rows.sizeDelta = new Vector2(686f, HotkeyRowHeight * HotkeyRules.Actions.Length);
            MarkChanged(rows);
            var vlg = rows.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = 0f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            MarkChanged(vlg);
            return rows;
        }

        /// <summary>
        /// 단축키 행 템플릿(비활성) — 자비스 탭 행 템플릿(라벨 + 버튼) 복제에 상태 줄(Status)을 더한다: 라벨은 위, 상태 줄은 아래(작은 글씨·보조색·클릭 투과),
        /// 버튼은 오른쪽 가운데. 버튼 라벨은 기본 글자색("초기화"의 빨강을 쓰지 않는다).
        /// </summary>
        static RectTransform EnsureHotkeyTemplate(RectTransform card, RectTransform jarvisTemplate)
        {
            var t = card.Find(H.RowTemplateName) as RectTransform;
            if (t == null)
            {
                var go = Object.Instantiate(jarvisTemplate.gameObject, card);
                go.name = H.RowTemplateName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                t = (RectTransform)go.transform;
            }
            t.gameObject.SetActive(false);
            t.sizeDelta = new Vector2(t.sizeDelta.x, HotkeyRowHeight);
            MarkChanged(t);

            var label = t.Find(H.LabelName) as RectTransform ?? throw new Exception(H.RowTemplateName + "/" + H.LabelName + " 없음");
            label.anchorMin = new Vector2(0f, 0.5f);
            label.anchorMax = new Vector2(1f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.anchoredPosition = new Vector2(LabelLeft, 9f);
            label.sizeDelta = new Vector2(-204f, 26f);
            MarkChanged(label);
            var labelTmp = label.GetComponent<TMP_Text>();
            labelTmp.text = HotkeyRules.ActionName(HotkeyAction.ScreenCapture);   // 런타임이 동작 이름으로 바꾼다(씬에서도 읽히는 문구로)
            labelTmp.fontSize = UiTheme.FontBody;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.overflowMode = TextOverflowModes.Ellipsis;
            MarkChanged(labelTmp);

            var status = t.Find(H.StatusName) as RectTransform;
            if (status == null)
            {
                var go = Object.Instantiate(label.gameObject, t);
                go.name = H.StatusName;
                status = (RectTransform)go.transform;
            }
            status.anchorMin = new Vector2(0f, 0.5f);
            status.anchorMax = new Vector2(1f, 0.5f);
            status.pivot = new Vector2(0f, 0.5f);
            status.anchoredPosition = new Vector2(LabelLeft, -15f);
            status.sizeDelta = new Vector2(-204f, 20f);
            MarkChanged(status);
            var statusTmp = status.GetComponent<TMP_Text>();
            statusTmp.text = "";
            statusTmp.fontSize = UiTheme.FontSmall;
            statusTmp.color = UiTheme.TextSecondary;
            statusTmp.textWrappingMode = TextWrappingModes.NoWrap;
            statusTmp.overflowMode = TextOverflowModes.Ellipsis;
            statusTmp.raycastTarget = false;
            MarkChanged(statusTmp);

            var button = t.Find(H.ButtonName) ?? throw new Exception(H.RowTemplateName + "/" + H.ButtonName + " 없음");
            var buttonLabel = button.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("단축키 버튼 라벨 TMP 없음");
            buttonLabel.text = "Shift+Pause";
            buttonLabel.color = UiTheme.TextPrimary;
            buttonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            buttonLabel.overflowMode = TextOverflowModes.Ellipsis;
            MarkChanged(buttonLabel);
            ClearPersistentCalls(t);
            return t;
        }

        /// <summary>카드 자식 순서 — 머리 다음에 주어진 순서대로.</summary>
        static void Order(RectTransform card, params Transform[] children)
        {
            var head = card.Find("CardHeader");
            if (head != null) head.SetSiblingIndex(0);
            for (int i = 0; i < children.Length; i++) children[i].SetSiblingIndex(i + 1);
            MarkChanged(card);
        }

        // ── 검증 ──────────────────────────────────────────────────────────────

        /// <summary>
        /// 구운 결과 검사 — 세 카드가 리얼톡 검색 카드 바로 뒤에 순서대로 있고 SettingsWordingBaker.EtcAddedOrder와 맞는지, 머리·행 문구, 토글 기본값·스위치 시각 참조,
        /// 입력칸 형식·상한·자리표시·값 비움·서로 겹치지 않음, 안내 줄(작은 글씨·클릭 투과), 단축키 자리 높이·템플릿(비활성·라벨·상태 줄·버튼), 영속 호출 없음,
        /// 글자 크기 토큰. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform etc)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var allowed = new HashSet<float> { UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle, UiTheme.FontMedium, UiTheme.FontSmall };

            var anchor = etc.Find(AnchorCardName);
            var dnd = etc.Find(Q.DndCardName);
            var filter = etc.Find(Q.FilterCardName);
            var hotkeys = etc.Find(H.CardName);
            Must(anchor != null && dnd != null && filter != null && hotkeys != null, "카드 결손(리얼톡 검색·방해 금지·알림 필터·단축키)");
            Must(dnd.GetSiblingIndex() == anchor.GetSiblingIndex() + 1, "방해 금지 카드가 리얼톡 검색 바로 뒤가 아님");
            Must(filter.GetSiblingIndex() == dnd.GetSiblingIndex() + 1, "알림 필터 카드가 방해 금지 바로 뒤가 아님");
            Must(hotkeys.GetSiblingIndex() == filter.GetSiblingIndex() + 1, "단축키 카드가 알림 필터 바로 뒤가 아님");
            var order = SettingsWordingBaker.EtcAddedOrder;
            int iLookup = Array.IndexOf(order, AnchorCardName);
            Must(iLookup >= 0 && iLookup + 3 < order.Length && order[iLookup + 1] == Q.DndCardName && order[iLookup + 2] == Q.FilterCardName
                 && order[iLookup + 3] == H.CardName, "SettingsWordingBaker.EtcAddedOrder에 K9 카드 순서가 없다");
            foreach (var name in order) Must(etc.Find(name) != null, "EtcAddedOrder의 카드가 씬에 없다: " + name);
            for (int i = 0; i < order.Length - 1; i++)
                Must(etc.Find(order[i]).GetSiblingIndex() < etc.Find(order[i + 1]).GetSiblingIndex(), "카드 순서가 EtcAddedOrder와 다르다: " + order[i] + " / " + order[i + 1]);

            foreach (var card in new[] { dnd, filter, hotkeys })
            {
                Must(card.GetComponent<VerticalLayoutGroup>() != null, card.name + " 카드에 세로 레이아웃 없음(높이가 자식 합으로 정해지지 않는다)");
                foreach (var tmp in card.GetComponentsInChildren<TMP_Text>(true))
                    Must(allowed.Contains(tmp.fontSize), $"글자 크기 {tmp.fontSize}가 UiTheme 토큰이 아님: {TargetMonitorRowBaker.PathOf(tmp.transform)}");
                NoPersistentCalls(card, Must);
            }

            // ① 방해 금지
            Must(TextOf(dnd.Find("CardHeader")) == Q.DndHeader, "방해 금지 카드 머리");
            CheckToggleRow(dnd, Q.DndScheduleToggle, Q.DndScheduleLabel, false, Must);
            var time = dnd.Find(Q.DndTimeRow);
            Must(time != null && TextOf(time.Find(Q.DndTimeLabel)) == Q.DndTimeLabelText, "시각 행 라벨");
            var start = CheckInput(time, Q.DndStartInput, TMP_InputField.ContentType.Standard, Q.TimeMaxChars, Must);
            var end = CheckInput(time, Q.DndEndInput, TMP_InputField.ContentType.Standard, Q.TimeMaxChars, Must);
            Must(TextOf(time.Find(Q.DndTimeSeparator)) == "~", "시각 구분자");
            int labelAt = time.Find(Q.DndTimeLabel).GetSiblingIndex();
            Must(start.GetSiblingIndex() == labelAt + 1 && time.Find(Q.DndTimeSeparator).GetSiblingIndex() == labelAt + 2 && end.GetSiblingIndex() == labelAt + 3,
                 "시각 행 형제 순서가 라벨 → 시작 → 구분자 → 끝이 아니다");
            float startRight = -start.anchoredPosition.x, startLeft = startRight + start.sizeDelta.x;
            float endRight = -end.anchoredPosition.x, endLeft = endRight + end.sizeDelta.x;
            Must(startRight >= endLeft, "시작·끝 입력칸이 겹친다");
            var timeLabel = (RectTransform)time.Find(Q.DndTimeLabel);
            Must(timeLabel.anchoredPosition.x + timeLabel.sizeDelta.x <= ((RectTransform)time).sizeDelta.x - startLeft, "시각 입력칸이 라벨과 겹친다");
            CheckInputRow(dnd, Q.DndAppsRow, Q.DndAppsLabel, Q.DndAppsInput, Q.DndAppsLabelText, Q.DndAppsPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, Must);
            CheckHint(dnd, Q.DndHint, Q.DndHintText, Must);

            // ② 알림 필터
            Must(TextOf(filter.Find("CardHeader")) == Q.FilterHeader, "알림 필터 카드 머리");
            CheckInputRow(filter, Q.AllowRow, Q.AllowLabel, Q.AllowInput, Q.AllowLabelText, Q.AllowPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, Must);
            CheckInputRow(filter, Q.BlockRow, Q.BlockLabel, Q.BlockInput, Q.BlockLabelText, Q.BlockPlaceholder, TMP_InputField.ContentType.Standard, Q.ListMaxChars, Must);
            CheckInputRow(filter, Q.IntervalRow, Q.IntervalLabel, Q.IntervalInput, Q.IntervalLabelText, Q.IntervalPlaceholder, TMP_InputField.ContentType.IntegerNumber, Q.IntervalMaxChars, Must);
            CheckToggleRow(filter, Q.CollectToggle, Q.CollectLabel, true, Must);
            CheckHint(filter, Q.FilterHint, Q.FilterHintText, Must);

            // ③ 단축키 자리
            Must(TextOf(hotkeys.Find("CardHeader")) == H.HeaderText, "단축키 카드 머리");
            var rows = hotkeys.Find(H.RowsName) as RectTransform;
            Must(rows != null && rows.GetComponent<VerticalLayoutGroup>() != null, "단축키 행 자리(세로 레이아웃) 없음");
            Must(rows.childCount == 0, "단축키 행 자리에 구운 행이 남아 있다(행은 런타임 전용)");
            Must(Mathf.Approximately(rows.sizeDelta.y, HotkeyRowHeight * HotkeyRules.Actions.Length), "단축키 행 자리 높이가 다섯 줄이 아님");
            var template = hotkeys.Find(H.RowTemplateName) as RectTransform;
            Must(template != null && !template.gameObject.activeSelf, "단축키 행 템플릿 없음 또는 켜져 있음");
            Must(Mathf.Approximately(template.sizeDelta.y, HotkeyRowHeight), "단축키 행 템플릿 높이");
            Must(template.Find(H.LabelName)?.GetComponent<TMP_Text>() != null, "템플릿 라벨");
            var status = template.Find(H.StatusName)?.GetComponent<TMP_Text>();
            Must(status != null && !status.raycastTarget && Mathf.Approximately(status.fontSize, UiTheme.FontSmall), "템플릿 상태 줄(작은 글씨·클릭 투과)");
            Must(template.Find(H.ButtonName)?.GetComponent<Button>() != null, "템플릿 버튼");
            CheckHint(hotkeys, H.HintName, H.HintText, Must);
        }

        /// <summary>토글 행 검사 — 라벨·기본값·스위치 시각 참조가 복제 행 안.</summary>
        static void CheckToggleRow(Transform card, string name, string label, bool defaultOn, Action<bool, string> must)
        {
            var row = card.Find(name);
            must(row != null, name + " 행 없음");
            must(TextOf(row.Find("Text (TMP)")) == label, name + " 라벨");
            var toggle = row.GetComponent<Toggle>();
            must(toggle != null && toggle.isOn == defaultOn, name + " 기본값");
            var visual = row.GetComponent<ToggleSwitchVisual>();
            must(visual != null, name + " 행에 ToggleSwitchVisual 없음");
            var so = new SerializedObject(visual);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = so.FindProperty(f)?.objectReferenceValue as Component;
                must(obj != null && obj.transform.IsChildOf(row), name + " ToggleSwitchVisual." + f + " 참조가 복제 행 밖을 가리킴");
            }
        }

        /// <summary>입력 행 검사 — 라벨·입력칸(형식·상한·자리표시·값 비움)·라벨과 겹치지 않음.</summary>
        static void CheckInputRow(Transform card, string rowName, string labelName, string inputName, string label, string placeholder,
                                  TMP_InputField.ContentType contentType, int maxChars, Action<bool, string> must)
        {
            var row = card.Find(rowName) as RectTransform;
            must(row != null, rowName + " 행 없음");
            must(TextOf(row.Find(labelName)) == label, rowName + " 라벨");
            var input = CheckInput(row, inputName, contentType, maxChars, must);
            var inputField = input.GetComponent<TMP_InputField>();
            must(inputField.placeholder is TMP_Text ph && ph.text == placeholder, rowName + " 자리표시");
            var labelRt = (RectTransform)row.Find(labelName);
            float inputLeft = -input.anchoredPosition.x + input.sizeDelta.x;
            must(labelRt.anchoredPosition.x + labelRt.sizeDelta.x <= row.sizeDelta.x - inputLeft, rowName + " 입력칸이 라벨과 겹친다");
        }

        /// <summary>입력칸 검사 — 형식·한 줄·상한·값 비움.</summary>
        static RectTransform CheckInput(Transform row, string name, TMP_InputField.ContentType contentType, int maxChars, Action<bool, string> must)
        {
            var rt = row != null ? row.Find(name) as RectTransform : null;
            var input = rt != null ? rt.GetComponent<TMP_InputField>() : null;
            must(input != null, name + " 입력칸 없음");
            must(input.contentType == contentType, name + " 내용 형식");
            must(input.lineType == TMP_InputField.LineType.SingleLine, name + " 한 줄");
            must(input.characterLimit == maxChars, name + " 글자 수 상한");
            must(string.IsNullOrEmpty(input.text), name + "에 값이 구워져 있다");
            return rt;
        }

        /// <summary>안내 줄 검사 — 문구·작은 글씨·클릭 투과·카드 마지막.</summary>
        static void CheckHint(Transform card, string name, string text, Action<bool, string> must)
        {
            var hint = card.Find(name);
            var tmp = hint != null ? hint.GetComponent<TMP_Text>() : null;
            must(tmp != null && tmp.text == text, name + " 문구");
            must(!tmp.raycastTarget, name + "이 클릭을 받는다");
            must(Mathf.Approximately(tmp.fontSize, UiTheme.FontSmall), name + " 글자 크기가 FontSmall이 아님");
            must(hint.GetSiblingIndex() == card.childCount - 1, name + "이 카드 마지막이 아님");
        }

        /// <summary>영속 호출이 없는가(배선은 런타임 전용).</summary>
        static void NoPersistentCalls(Transform root, Action<bool, string> must)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true))
                must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
            foreach (var tg in root.GetComponentsInChildren<Toggle>(true))
                must(new SerializedObject(tg).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존: " + tg.name);
            foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                var so = new SerializedObject(f);
                foreach (var ev in new[] { "m_OnEndEdit", "m_OnValueChanged", "m_OnSubmit", "m_OnSelect", "m_OnDeselect" })
                {
                    var calls = so.FindProperty(ev + ".m_PersistentCalls.m_Calls");
                    must(calls == null || calls.arraySize == 0, $"입력칸 영속 {ev} 잔존: {f.name}");
                }
            }
        }

        // ── 덤프 ──────────────────────────────────────────────────────────────

        /// <summary>기타 탭 활성 카드 순서(로그용).</summary>
        static string DumpOrder(Transform etc)
            => string.Join("\n", etc.Cast<Transform>().Where(c => c.gameObject.activeSelf)
                .Select(c => $"  {c.GetSiblingIndex(),2} {c.name} '{TextOf(c.Find("CardHeader"))}'"));

        /// <summary>기타 탭·서버 탭 입력 행·자비스 행 템플릿·K9 카드 구조를 로그로 남긴다(씬 저장 없음).</summary>
        public static void Dump()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            void Line(Transform t, int depth)
            {
                var rt = t as RectTransform;
                sb.Append(new string(' ', depth * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
                if (rt != null)
                    sb.Append($" a=({rt.anchorMin.x:F2},{rt.anchorMin.y:F2})-({rt.anchorMax.x:F2},{rt.anchorMax.y:F2}) p=({rt.pivot.x:F2},{rt.pivot.y:F2}) pos=({rt.anchoredPosition.x:F1},{rt.anchoredPosition.y:F1}) size=({rt.sizeDelta.x:F1},{rt.sizeDelta.y:F1})");
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) { sb.Append(" [missing]"); continue; }
                    if (c is Transform) continue;
                    sb.Append(" [").Append(c.GetType().Name);
                    if (c is HorizontalOrVerticalLayoutGroup lg)
                        sb.Append($" pad={lg.padding.left},{lg.padding.right},{lg.padding.top},{lg.padding.bottom} sp={lg.spacing} ctrlW={lg.childControlWidth} ctrlH={lg.childControlHeight}");
                    if (c is LayoutElement le) sb.Append($" min={le.minHeight} pref={le.preferredHeight}");
                    if (c is TMP_Text tx) sb.Append($" '{(tx.text ?? "").Replace("\n", "⏎")}' fs={tx.fontSize} ray={tx.raycastTarget}");
                    if (c is TMP_InputField inf) sb.Append($" ct={inf.contentType} lim={inf.characterLimit}");
                    if (c is Toggle tg) sb.Append($" on={tg.isOn}");
                    sb.Append(']');
                }
                sb.Append('\n');
            }
            void Tree(Transform t, int depth, int max)
            {
                Line(t, depth);
                if (depth >= max) return;
                foreach (Transform ch in t) Tree(ch, depth + 1, max);
            }
            var etc = FindInScene(scene, EtcContentPath);
            if (etc != null)
            {
                Line(etc, 0);
                foreach (Transform card in etc)
                {
                    if (card.name == Q.DndCardName || card.name == Q.FilterCardName || card.name == H.CardName) Tree(card, 1, 4);
                    else Line(card, 1);
                }
            }
            Debug.Log("[QuietHotkeyUiBaker] DUMP\n" + sb);
        }

        // ── 유틸 ──────────────────────────────────────────────────────────────

        /// <summary>t의 TMP 문구를 바꾸고 dirty로 표시한다(없으면 예외).</summary>
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? TargetMonitorRowBaker.PathOf(t) : "(null)"));
            tmp.text = text;
            MarkChanged(tmp);
        }

        /// <summary>t의 TMP 문구(없으면 null).</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        /// <summary>비활성 자식까지 이름으로 찾는다(첫 번째).</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>서브트리 Button·Toggle·입력칸의 영속 호출 제거 — 배선은 런타임 전용(복제 원본의 호출이 딸려 오면 엉뚱한 동작을 한다).</summary>
        static void ClearPersistentCalls(Transform root)
        {
            void Clear(Component c, string field)
            {
                var so = new SerializedObject(c);
                var calls = so.FindProperty(field + ".m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Clear(b, "m_OnClick");
            foreach (var tg in root.GetComponentsInChildren<Toggle>(true)) Clear(tg, "onValueChanged");
            foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true))
                foreach (var ev in new[] { "m_OnEndEdit", "m_OnValueChanged", "m_OnSubmit", "m_OnSelect", "m_OnDeselect" })
                    Clear(f, ev);
        }

        /// <summary>"루트이름/자식/경로" 형식의 경로를 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다(안 하면 씬 저장에서 사라진다).</summary>
        static void MarkChanged(Object c)
        {
            if (c == null) return;
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
