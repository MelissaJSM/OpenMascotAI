// ──────────────────────────────────────────────────────────────────────────────
// Editor/CharacterUiBaker.SelfCheck.cs — CharacterUiBaker의 검증 조각(partial).
// Bake가 씬을 저장하기 직전에 부르는 SelfCheck(경로 계약·레이아웃 규칙·직렬화 참조·스킨 승계)와
// 매핑 창 실제 레이아웃 검사(CheckMappingWindowLayout), 후속 배선용 계층 덤프(DumpHierarchy)를 담는다.
// EN: Partial of CharacterUiBaker holding the pre-save self-check (path contracts, layout rules, serialized refs,
//     skin inheritance), a real layout pass over the mapping window, and a hierarchy dump for runtime wiring.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.EditorTools
{
    /// <summary>CharacterUiBaker의 베이크 결과 자가 검증(SelfCheck)·계층 덤프 부분(partial).</summary>
    public static partial class CharacterUiBaker
    {
        /// <summary>
        /// 베이크 산출물 전체를 검증한다 — 탭 라벨, CharacterCard/EmotionImageCard/CharacterAlert/CharacterMappingPanel의 경로 계약,
        /// 매핑 창 루트 VLG 배치(Body/ActionsHint/Actions), 행 프리팹(디스크 되읽기), PanelManager.panels[3], 스킨 승계(Viewport 배경·팝업 외관),
        /// 높이 제어형 구조("레이아웃 그룹 밑 CSF" 금지 — 디버그 탭은 DebugTabBaker 소유라 그 규칙만 제외). 하나라도 어긋나면 예외.
        /// 런타임 컨트롤러가 Find로 잡는 경로가 유일한 계약이므로, 경로를 바꾸면 여기와 컨트롤러를 함께 고쳐야 한다.
        /// </summary>
        static void SelfCheck(Transform card, Transform emoCard, GameObject alert, GameObject win, PanelManager pm, Transform settingPanel)
        {
            // ⑤ 탭 라벨: 'Live2D' 잔존 없음 · '캐릭터' 라벨 존재(매핑 창은 SettingPanel 밖이라 여기 검색에 안 잡힌다).
            var stale = settingPanel.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(l => l.text == "Live2D");
            if (stale != null) throw new Exception("SelfCheck: 설정 패널에 'Live2D' 라벨 잔존: " + PathOf(stale.transform));
            if (!TabLabels(settingPanel).Any(l => l.text == "캐릭터")) throw new Exception("SelfCheck: 설정 탭 버튼(NavRail)에 '캐릭터' 라벨 없음");
            foreach (var n in new[] { "CardHeader", "CharacterSelect", "CharacterButtons/ImportButton", "CharacterButtons/DeleteButton", "CharacterButtons2/OpenFolderButton", "CharacterButtons2/MappingButton", "TextureQuality", "LightIntensity/Scrollbar", "CameraPitch/Scrollbar", "CameraYaw/Scrollbar", "LightIntensity/ResetButton", "CameraPitch/ResetButton", "CameraYaw/ResetButton", "CharacterConfirm/ConfirmOk", "CharacterConfirm/ConfirmCancel", "CharacterConfirm/ConfirmText", "CharacterStatus" })
                if (card.Find(n) == null) throw new Exception("SelfCheck: CharacterCard/" + n + " 없음");
            foreach (var slot in OpenMascotAI.Characters.EmotionImageSlots.All)
                foreach (var n in new[] { "Thumb/Picture", "Label", "ChangeButton", "ResetButton" })
                    if (emoCard.Find("Slot_" + slot + "/" + n) == null) throw new Exception("SelfCheck: EmotionImageCard/Slot_" + slot + "/" + n + " 없음");
            foreach (var n in new[] { "CardHeader", "EmotionImageHint", "EmotionImageStatus" })
                if (emoCard.Find(n) == null) throw new Exception("SelfCheck: EmotionImageCard/" + n + " 없음");
            if (emoCard.GetSiblingIndex() != card.GetSiblingIndex() + 1) throw new Exception("SelfCheck: EmotionImageCard가 CharacterCard 바로 아래가 아님");
            var picChk = emoCard.Find("Slot_Idle/Thumb/Picture").GetComponent<Image>();
            if (picChk == null || !picChk.preserveAspect) throw new Exception("SelfCheck: 썸네일 Picture가 정비율(preserveAspect)이 아님");
            foreach (var n in new[] { "Alert/Head/Text (TMP)", "Alert/Main/Text (TMP)", "Alert/Bottom/ok", "Alert/DialogClose" })
                if (alert.transform.Find(n) == null) throw new Exception("SelfCheck: CharacterAlert/" + n + " 없음");
            foreach (var n in new[] { "ChromeTitleBar/Close", "ResizeGrip", "Body/Viewport/Content/ExpressionCard/Expr_Happy", "Body/Viewport/Content/ExpressionCard/Expr_Loading", "Body/Viewport/Content/MotionPresetCard/PresetActions/PresetAuthor", "Body/Viewport/Content/MotionPresetCard/PresetActions/PresetProgram", "Body/Viewport/Content/MotionPresetCard/PresetActions/PresetAll", "Body/Viewport/Content/IdleCard/IdleList", "Body/Viewport/Content/TouchCard/TouchList", "Body/Viewport/Content/ReactCard/ReactList", "Body/Viewport/Content/IdleCard/EmptyHint", "Body/Viewport/Content/TouchCard/EmptyHint", "Body/Viewport/Content/ReactCard/EmptyHint", "Body/Viewport/Content/GroupCard/GroupList", "Body/Viewport/Content/GroupCard/GroupActions/AddGroup", "Body/Viewport/Content/DiagCard/DiagnosticsText", "Body/Viewport/Content/ConfirmCard/MapConfirm/ConfirmOk", "Actions/GenerateButton", "Actions/RescanButton", "Actions/AutoMapButton", "ActionsHint" })
                if (win.transform.Find(n) == null) throw new Exception("SelfCheck: CharacterMappingPanel/" + n + " 없음");
            if (win.GetComponent<WindowChrome>().CloseButton == null) throw new Exception("SelfCheck: WindowChrome.CloseButton 미배선");
            // 세로 배치 계약(2026-09-09): 루트 VLG가 Body(flexible)/ActionsHint/Actions 순으로 쌓고, 그 밖의 루트 자식(크롬 부품)은 전부 ignoreLayout.
            // 이게 깨지면 안내가 줄바꿈으로 길어질 때 본문 위로 넘치던 회귀(창 폭 축소·라벨 교체)가 되살아난다.
            var winVlgChk = win.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("SelfCheck: CharacterMappingPanel 루트에 VerticalLayoutGroup 없음");
            if (!winVlgChk.childControlHeight || !winVlgChk.childControlWidth) throw new Exception("SelfCheck: 루트 VLG가 자식 폭/높이를 제어하지 않음");
            var managed = new[] { "Body", "ActionsHint", "Actions" };
            var stacked = Children(win.transform).Where(c => c.GetComponent<LayoutElement>()?.ignoreLayout != true).Select(c => c.name).ToList();
            if (!stacked.SequenceEqual(managed)) throw new Exception("SelfCheck: 루트 VLG 배치 대상이 Body/ActionsHint/Actions 순이 아님: " + string.Join(", ", stacked));
            var bodyLeChk = win.transform.Find("Body").GetComponent<LayoutElement>() ?? throw new Exception("SelfCheck: Body에 LayoutElement 없음");
            if (bodyLeChk.flexibleHeight < 1f || bodyLeChk.preferredHeight != 0f) throw new Exception("SelfCheck: Body가 남는 높이를 받는 유연 항목이 아님(flexibleHeight " + bodyLeChk.flexibleHeight + ", preferredHeight " + bodyLeChk.preferredHeight + ")");
            var hintChk = win.transform.Find("ActionsHint").GetComponent<TMP_Text>();
            if (hintChk.textWrappingMode != TextWrappingModes.Normal) throw new Exception("SelfCheck: ActionsHint가 줄바꿈하지 않음");
            if (hintChk.GetComponent<LayoutElement>() != null && hintChk.GetComponent<LayoutElement>().preferredHeight >= 0f) throw new Exception("SelfCheck: ActionsHint 높이가 고정됨 — TMP preferred에 맡겨야 함");
            foreach (var n in new[] { "Actions/GenerateButton", "Actions/RescanButton", "Actions/AutoMapButton" })
            {
                var b = win.transform.Find(n);
                if (b.GetComponent<LayoutElement>().preferredWidth >= 0f) throw new Exception("SelfCheck: " + n + " 폭이 베이크 시점 라벨로 고정됨(런타임 긴 라벨이 잘린다)");
                if (b.GetComponent<HorizontalLayoutGroup>() == null) throw new Exception("SelfCheck: " + n + "에 라벨 폭을 올려 보낼 HorizontalLayoutGroup 없음");
            }
            CheckMappingWindowLayout(win);
            // 행 프리팹은 저장본을 되읽어 검사한다 — 런타임 컨트롤러가 Find로 잡는 경로가 유일한 계약이다.
            var motionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MotionRowPrefabPath) ?? throw new Exception("SelfCheck: MotionRow.prefab 없음");
            if (motionPrefab.transform.Find("Play") == null) throw new Exception("SelfCheck: MotionRow/Play 없음");
            var motionLbl = motionPrefab.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? throw new Exception("SelfCheck: MotionRow/Text (TMP) 없음");
            if (motionLbl.overflowMode != TextOverflowModes.Ellipsis) throw new Exception("SelfCheck: MotionRow 라벨이 말줄임이 아님 → 긴 파일명이 ▶/스위치를 덮는다");
            var groupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PartGroupRowPrefabPath) ?? throw new Exception("SelfCheck: PartGroupRow.prefab 없음");
            foreach (var n in new[] { "Line/Name", "Line/Prefixes", "Buttons/Pick", "Buttons/Motions", "Buttons/Remove", "MotionList" })
                if (groupPrefab.transform.Find(n) == null) throw new Exception("SelfCheck: PartGroupRow/" + n + " 없음");
            // PanelManager.panels[3] — 직렬화된 실제 값을 되읽어 확인(창 열기 경로의 유일한 출처).
            var pmSo = new SerializedObject(pm);
            var panelsProp = pmSo.FindProperty("panels") ?? throw new Exception("SelfCheck: PanelManager.panels 없음");
            if (panelsProp.arraySize < 4) throw new Exception("SelfCheck: PanelManager.panels 길이 < 4");
            if (panelsProp.GetArrayElementAtIndex(3).objectReferenceValue != win) throw new Exception("SelfCheck: PanelManager.panels[3] != CharacterMappingPanel");
            var dragChk = win.GetComponent<DraggableWindow>() ?? throw new Exception("SelfCheck: DraggableWindow 없음");
            if (dragChk.PrefsKeyPrefix != "Win_CharMap") throw new Exception("SelfCheck: DraggableWindow.PrefsKeyPrefix != Win_CharMap (" + dragChk.PrefsKeyPrefix + ")");
            // ConfirmCard는 본문 맨 아래(하단 액션 버튼과 맞닿는 자리)여야 한다.
            var contentChk = win.transform.Find("Body/Viewport/Content") ?? throw new Exception("SelfCheck: Body/Viewport/Content 없음");
            var confirmChk = contentChk.Find("ConfirmCard") ?? throw new Exception("SelfCheck: ConfirmCard 없음");
            if (confirmChk.GetSiblingIndex() != contentChk.childCount - 1) throw new Exception("SelfCheck: ConfirmCard가 Content의 마지막 자식이 아님");
            if (confirmChk.gameObject.activeSelf) throw new Exception("SelfCheck: ConfirmCard가 활성 상태");
            if (win.transform.Find("Body")?.GetComponent<ScrollRect>() == null) throw new Exception("SelfCheck: Body에 ScrollRect 없음");
            // 스킨이 딸려 왔는가 — SettingContent 프리팹 기본은 Viewport Image가 흰색·스프라이트 없음이고,
            // 씬의 설정 탭 인스턴스만 UiTheme.Surface 오버라이드를 갖는다. 복제 대신 프리팹을
            // 새로 인스턴스화하면 이 검사가 걸린다(= 매핑 창 본문이 흰 배경으로 노출되는 회귀).
            var skinChk = win.transform.Find("Body/Viewport")?.GetComponent<Image>() ?? throw new Exception("SelfCheck: Body/Viewport Image 없음");
            if (Mathf.Abs(skinChk.color.r - UiTheme.Surface.r) > 0.01f
                || Mathf.Abs(skinChk.color.g - UiTheme.Surface.g) > 0.01f
                || Mathf.Abs(skinChk.color.b - UiTheme.Surface.b) > 0.01f)
                throw new Exception("SelfCheck: Body/Viewport 배경색이 UiTheme.Surface가 아님(" + skinChk.color + ") → 설정 탭 인스턴스 복제가 아니라 프리팹 원본을 쓴 것");
            if (skinChk.sprite == null) throw new Exception("SelfCheck: Body/Viewport 스프라이트 미설정 → 설정 탭 인스턴스 오버라이드가 복제되지 않음");
            var cancelChk = alert.transform.Find("Alert/Bottom/cancel");
            if (cancelChk != null && cancelChk.gameObject.activeSelf) throw new Exception("SelfCheck: CharacterAlert/Alert/Bottom/cancel 이 활성 상태");
            // 알림 팝업은 씬의 다크 팝업(AlartDimmerReset)과 같은 외관이어야 한다 — 프리팹 원본(구 디자인)이 되살아나면 여기서 걸린다.
            var darkSrc = alert.transform.parent.Find("AlartDimmerReset") ?? throw new Exception("SelfCheck: AlartDimmerReset 없음");
            foreach (var rel in new[] { "", "Alert", "Alert/Head", "Alert/Main" })
            {
                var a = (rel.Length == 0 ? darkSrc : darkSrc.Find(rel))?.GetComponent<Image>();
                var b = (rel.Length == 0 ? alert.transform : alert.transform.Find(rel))?.GetComponent<Image>();
                if (a == null || b == null) continue;
                bool colorDiffers = Mathf.Abs(a.color.r - b.color.r) > 0.01f || Mathf.Abs(a.color.g - b.color.g) > 0.01f
                                 || Mathf.Abs(a.color.b - b.color.b) > 0.01f || Mathf.Abs(a.color.a - b.color.a) > 0.01f;
                if (a.sprite != b.sprite || colorDiffers || a.type != b.type)
                    throw new Exception("SelfCheck: CharacterAlert/" + rel + " 외관이 AlartDimmerReset과 다름(구 디자인 잔존): " + b.color + " vs " + a.color);
            }
            var ctrl = win.GetComponent<OpenMascotAI.GUI.CharacterUi.CharacterMappingController>() ?? throw new Exception("SelfCheck: CharacterMappingController 미부착");
            var ctrlSo = new SerializedObject(ctrl);
            foreach (var f in new[] { "motionRowPrefab", "groupRowPrefab" })
            {
                var p = ctrlSo.FindProperty(f) ?? throw new Exception("SelfCheck: CharacterMappingController." + f + " 없음");
                if (p.objectReferenceValue == null) throw new Exception("SelfCheck: CharacterMappingController." + f + " 미배선");
            }
            // 높이 제어형 구조(2026-08-20) — "그룹 밑 CSF" 중첩이 되살아나면 행이 많을 때 카드 밖으로 넘친다.
            foreach (var csf in contentChk.GetComponentsInChildren<ContentSizeFitter>(true))
                if (csf.transform != contentChk) throw new Exception("SelfCheck: 레이아웃 그룹 밑 ContentSizeFitter: " + PathOf(csf.transform));
            if (contentChk.GetComponent<ContentSizeFitter>() == null) throw new Exception("SelfCheck: Content에 ContentSizeFitter 없음(스크롤 본문 루트는 있어야 한다)");
            foreach (var vlg in contentChk.GetComponentsInChildren<VerticalLayoutGroup>(true))
                if (!vlg.childControlHeight) throw new Exception("SelfCheck: 자식 높이를 제어하지 않는 VLG: " + PathOf(vlg.transform));
            foreach (var cardT in Children(contentChk))
                foreach (var ch in Children(cardT))
                    if (ch.GetComponent<LayoutElement>() == null && ch.GetComponent<LayoutGroup>() == null && ch.GetComponent<TMP_Text>() == null)
                        throw new Exception("SelfCheck: 선호 높이를 말하지 못하는 카드 자식(0으로 접힌다): " + PathOf(ch));
            // 설정 탭 본문(프리팹 인스턴스 5 + 일반 5)도 높이 제어형이어야 2D↔3D 전환·대기 모션 토글 때 카드가 정확히 늘고 준다.
            var areaChk = settingPanel.Find("ContentArea") ?? throw new Exception("SelfCheck: ContentArea 없음");
            int tabCount = 0;
            foreach (var tab in Children(areaChk))
            {
                var content = tab.Find("Viewport/Content"); var tvlg = content?.GetComponent<VerticalLayoutGroup>();
                if (tvlg == null) continue;
                tabCount++;
                if (!tvlg.childControlHeight) throw new Exception("SelfCheck: 설정 탭 Content가 자식 높이를 제어하지 않음: " + PathOf(content));
                if (content.GetComponent<ContentSizeFitter>() == null) throw new Exception("SelfCheck: 설정 탭 Content에 CSF 없음(스크롤 루트): " + PathOf(content));
                // 디버그 탭은 DebugTabBaker 소유 — 그쪽 SelfCheck(DebugTabBaker.cs:400 부근)는 MeasureResultRow의 CSF를
                // 오히려 요구한다. 두 베이커의 규칙이 충돌해 2026-08-2X 이후 CharacterUiBaker.Bake가 항상 실패했다
                // (2026-08-28 발견). 각 베이커는 자기 영역만 검증한다 — 이 규칙(레이아웃 그룹 밑 CSF 금지)만
                // 디버그 탭 서브트리를 제외하고, 위의 다른 검사(childControlHeight·루트 CSF)는 그대로 적용한다.
                if (tab.name != DebugTabBaker.PageName)
                    foreach (var csf in content.GetComponentsInChildren<ContentSizeFitter>(true))
                        if (csf.transform != content && csf.transform.parent != null && csf.transform.parent.GetComponent<LayoutGroup>() != null)
                            throw new Exception("SelfCheck: 설정 탭의 레이아웃 그룹 밑 ContentSizeFitter: " + PathOf(csf.transform));
            }
            if (tabCount < 10) throw new Exception("SelfCheck: 설정 탭 Content가 " + tabCount + "개뿐 — ContentArea 구조가 바뀌었나?");
            var settingContentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SettingContent.prefab") ?? throw new Exception("SelfCheck: SettingContent.prefab 없음");
            var prefabVlg = settingContentPrefab.transform.Find("Viewport/Content")?.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("SelfCheck: SettingContent.prefab Viewport/Content VLG 없음");
            if (!prefabVlg.childControlHeight) throw new Exception("SelfCheck: SettingContent.prefab Content VLG childControlHeight=false — 프리팹 에셋을 고쳐야 새 인스턴스도 높이 제어형이 된다");
            var motionLe = motionPrefab.GetComponent<LayoutElement>() ?? throw new Exception("SelfCheck: MotionRow에 LayoutElement 없음 → 높이 제어형 리스트에서 0으로 접힌다");
            if (Mathf.Abs(motionLe.preferredHeight - 40f) > 0.01f) throw new Exception("SelfCheck: MotionRow preferredHeight != 40 (" + motionLe.preferredHeight + ")");
            if (groupPrefab.GetComponentsInChildren<ContentSizeFitter>(true).Length > 0) throw new Exception("SelfCheck: PartGroupRow에 ContentSizeFitter 잔존");
            foreach (var vlg in groupPrefab.GetComponentsInChildren<VerticalLayoutGroup>(true))
                if (!vlg.childControlHeight) throw new Exception("SelfCheck: PartGroupRow VLG가 자식 높이를 제어하지 않음: " + vlg.name);
        }

        /// <summary>매핑 창 세로 배치를 실제로 레이아웃해 확인한다(2026-09-09) — 기본 폭(760)과 MinSize 폭(640)에서
        /// 안내(ActionsHint)가 줄바꿈으로 3~4줄이 돼도 Body 아래·Actions 위에 겹치지 않고, 액션 행은 40으로 유지되며
        /// (버튼 HLG의 flexible 누출 회귀 방지) 버튼 세 개가 행 폭 안에 들어가야 한다. 창은 잠시 켰다가 원상 복구한다.</summary>
        static void CheckMappingWindowLayout(GameObject win)
        {
            var rt = (RectTransform)win.transform;
            bool wasActive = win.activeSelf; var savedSize = rt.sizeDelta;
            win.SetActive(true);
            try
            {
                float Bottom(string n) { var r = (RectTransform)win.transform.Find(n); return r.localPosition.y + r.rect.yMin; }
                float Top(string n) { var r = (RectTransform)win.transform.Find(n); return r.localPosition.y + r.rect.yMax; }
                float Width(string n) => ((RectTransform)win.transform.Find(n)).rect.width;
                foreach (var w in new[] { 760f, 640f })
                {
                    rt.sizeDelta = new Vector2(w, 640f);
                    // 두 번 돌린다 — 첫 패스에서 TMP가 새 폭으로 줄바꿈을 다시 계산하고, 둘째 패스가 그 높이를 VLG에 반영한다.
                    for (int i = 0; i < 2; i++) { Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(rt); }
                    string ctx = " (창 폭 " + w + ")";
                    if (Top("ActionsHint") > Bottom("Body") + 0.5f) throw new Exception("SelfCheck: 안내가 본문 위로 넘침" + ctx + ": hintTop=" + Top("ActionsHint") + " bodyBottom=" + Bottom("Body"));
                    if (Top("Actions") > Bottom("ActionsHint") + 0.5f) throw new Exception("SelfCheck: 버튼 행이 안내와 겹침" + ctx);
                    float actionsH = Top("Actions") - Bottom("Actions");
                    if (Mathf.Abs(actionsH - 40f) > 0.5f) throw new Exception("SelfCheck: 액션 행 높이 != 40" + ctx + ": " + actionsH + " — 버튼 flexibleHeight 누출?");
                    float buttons = Width("Actions/GenerateButton") + Width("Actions/RescanButton") + Width("Actions/AutoMapButton") + 16f;
                    if (buttons > Width("Actions") + 0.5f) throw new Exception("SelfCheck: 버튼 세 개가 행 폭을 넘음" + ctx + ": " + buttons + " > " + Width("Actions"));
                }
            }
            finally { rt.sizeDelta = savedSize; win.SetActive(wasActive); }
        }

        /// <summary>후속 태스크(런타임 배선)가 참조할 실제 경로를 로그로 남긴다.</summary>
        static void DumpHierarchy(params Transform[] roots)
        {
            var sb = new System.Text.StringBuilder("[CharacterUiBaker] 계층 덤프\n");
            void Walk(Transform t, int d, string prefix)
            {
                sb.Append(new string(' ', d * 2)).Append(prefix).Append(t.name).Append('\n');
                if (d >= 4) return;
                foreach (var c in Children(t)) Walk(c, d + 1, "");
            }
            foreach (var r in roots) Walk(r, 0, "");
            foreach (var p in new[] { MotionRowPrefabPath, PartGroupRowPrefabPath })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                sb.Append("PREFAB ").Append(p).Append('\n');
                if (go != null) Walk(go.transform, 1, "");
            }
            Debug.Log(sb.ToString());
        }
    }
}
