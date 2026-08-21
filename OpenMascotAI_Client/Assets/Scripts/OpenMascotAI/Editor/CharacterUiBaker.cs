using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 캐릭터 교체 UI 1회 베이크(스펙 §6.2). 멱등: 이미 구운 오브젝트가 있으면 지우고 다시 만든다.
    /// 만드는 것: ① 캐릭터 탭(구 Live2D 탭) 맨 위 `CharacterCard`(+ 3D 슬라이더 3행 조명·상하·좌우, + 바로 아래 `EmotionImageCard`) ② `Dimmers/CharacterAlert` ③ `TotalCanvas/CharacterMappingPanel`
    /// ④ 행 프리팹 `Assets/Prefabs/UiObject/MotionRow.prefab`, `PartGroupRow.prefab`
    /// ⑤ 설정 탭 라벨 Live2D→캐릭터(NavRail 탭 버튼 TMP 라벨, 멱등).
    /// 런타임 배선(리스너)은 굽지 않는다 — CharacterCardController/CharacterMappingController가 담당.
    /// </summary>
    public static class CharacterUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string MotionRowPrefabPath = "Assets/Prefabs/UiObject/MotionRow.prefab";
        const string PartGroupRowPrefabPath = "Assets/Prefabs/UiObject/PartGroupRow.prefab";
        const string AlertPrefabPath = "Assets/Prefabs/AlartDimmer Variant.prefab";
        const float RowH = 50f, ButtonH = 32f;
        // 매핑 창 타이포 — 설정 행 프리팹의 라벨 TMP는 기본 30px(오토사이즈 없음)이라 12~13px 버튼/진단과
        // 섞이면 라벨만 거대해 보인다. 매핑 창 안에서만 명시 축소하고 설정 카드 행은 원래 모습을 유지한다.
        const float MapLabelSize = 18f;    // 매핑 창 행 라벨(표정 슬롯 등)
        const float MapInputSize = 14f;    // 매핑 창 입력칸 글자
        const float ButtonFontSize = 13f;  // 버튼 라벨 공통
        const float DiagFontSize = 13f;    // 진단 문단
        const float MapRowH = 44f;         // 매핑 창 드롭다운 행 높이
        const float EmotionRowH = 56f;     // 감정 이미지 슬롯 행(썸네일 48 + 여백)
        const float ThumbSize = 48f;
        const float HintFontSize = 13f;
        const float EmotionButtonW = 84f;
        const float ResetButtonWidth = 55f;
        /// <summary>행 오른쪽 여백 — 다른 행과 같은 값.</summary>
        const float RowRightPad = 16f;
        /// <summary>슬라이더 트랙과 리셋 버튼 사이 간격. 0이면 딱 붙어 보인다(2026-08-19 피드백).</summary>
        const float ResetButtonGap = 10f;
        const string ResetButtonName = "ResetButton";

        static Sprite s_control; static TMP_FontAsset s_font; static TMP_Text s_rowLabel;

        [MenuItem("Tools/OpenMascotAI/Bake Character UI")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            s_control = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath) ?? throw new Exception("스프라이트 없음: " + ControlSpritePath);

            var totalCanvas = Find("GUI/TotalCanvas");
            var settingPanel = totalCanvas.Find("SettingPanel") ?? throw new Exception("SettingPanel 없음");
            var logPanel = totalCanvas.Find("LogPanel") ?? throw new Exception("LogPanel 없음");
            var dimmers = totalCanvas.Find("Dimmers") ?? throw new Exception("Dimmers 없음");
            var live2dContent = settingPanel.Find("ContentArea/Menu/Viewport/Content") ?? throw new Exception("Live2D 탭 Content 없음");
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");

            var cards = Children(live2dContent).Where(t => t.name == "Card").ToList();
            Transform CardByHeader(string header) => cards.FirstOrDefault(c => c.Find("CardHeader")?.GetComponent<TMP_Text>()?.text == header)
                                                     ?? throw new Exception("Card 없음: " + header);
            var userCard = CardByHeader("사용자 설정");
            var sizeCard = CardByHeader("캐릭터 사이즈 설정");
            var reactionCard = CardByHeader("캐릭터 반응 설정");
            var dropdownRow = userCard.Find("UserGender") ?? throw new Exception("UserGender 행 없음");
            var inputRow = userCard.Find("UserName") ?? throw new Exception("UserName 행 없음");
            var toggleRow = reactionCard.Find("IsTouchMotion") ?? throw new Exception("IsTouchMotion 행 없음");
            s_font = dropdownRow.GetComponentInChildren<TMP_Text>(true)?.font ?? throw new Exception("폰트 캡처 실패");
            s_rowLabel = toggleRow.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? toggleRow.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("행 라벨 캡처 실패");

            // ⑤ 설정 탭 라벨 Live2D→캐릭터 — 탭 전환은 TabsEnum 인덱스/자식 순서로 동작하므로 라벨 텍스트만 바꾼다.
            RenameTabLabel(settingPanel, "Live2D", "캐릭터");

            // 멱등: 기존 산출물 제거
            DestroyIfExists(live2dContent, "CharacterCard");
            DestroyIfExists(live2dContent, "EmotionImageCard");
            DestroyIfExists(dimmers, "CharacterAlert");
            DestroyIfExists(totalCanvas, "CharacterMappingPanel");

            // ① 캐릭터 카드
            var card = CloneCard(sizeCard, live2dContent, "CharacterCard", "캐릭터");
            card.SetAsFirstSibling();   // Live2D 탭 맨 위
            AddDropdownRow(card, dropdownRow, "CharacterSelect", "캐릭터", new[] { "(캐릭터 없음)" });
            // 말줄임표 없는 라벨 + 행 폭을 반씩 채우는 버튼(fill) — 라벨 폭 기반 버튼이 좁아 어색하다는 피드백(2026-08-16).
            AddButtonRow(card, "CharacterButtons", 14f, true, ("ImportButton", "가져오기"), ("DeleteButton", "삭제"));
            AddButtonRow(card, "CharacterButtons2", 14f, true, ("OpenFolderButton", "폴더 열기"), ("MappingButton", "매핑 편집"));
            AddDropdownRow(card, dropdownRow, "TextureQuality", "텍스처 품질", new[] { "원본", "압축(BC3)", "축소 4096", "축소 2048" });
            // 3D(VRM) 전용 뷰 설정 3행 — 2D 캐릭터 선택 시 컨트롤러가 접는다(스펙 2026-08-17 §4.7·§5).
            var scrollbarRow = Children(sizeCard).FirstOrDefault(t => t.GetComponentInChildren<Scrollbar>(true) != null) ?? throw new Exception("사이즈 카드에 Scrollbar 행 없음");
            AddScrollbarRow(card, scrollbarRow, "LightIntensity", "조명 밝기 (3D)");
            AddScrollbarRow(card, scrollbarRow, "CameraPitch", "상하 회전 (3D)");
            AddScrollbarRow(card, scrollbarRow, "CameraYaw", "좌우 회전 (3D)");
            var confirm = AddConfirmRow(card, "CharacterConfirm", "정말 삭제할까요? 폴더가 통째로 지워집니다.", "삭제", "취소");
            confirm.gameObject.SetActive(false);
            AddStatusRow(card, "CharacterStatus");

            // ①-2 감정 이미지 카드 — 캐릭터 카드 바로 아래(스펙 2026-08-16 §5.1). 즉시 반영·즉시 저장(Draft 무관).
            var emoCard = CloneCard(sizeCard, live2dContent, "EmotionImageCard", "감정 이미지");
            emoCard.SetSiblingIndex(card.GetSiblingIndex() + 1);
            AddHintRow(emoCard, "EmotionImageHint", "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.");
            foreach (var slot in OpenMascotAI.Characters.EmotionImageSlots.All)
                AddEmotionImageRow(emoCard, "Slot_" + slot, OpenMascotAI.Characters.EmotionImageSlots.Label(slot));
            AddStatusRow(emoCard, "EmotionImageStatus");

            // ①-3 설정 탭 본문을 높이 제어형으로(2026-08-20): 탭 Content VLG childControlHeight=true, 카드의 CSF 제거.
            // 2D↔3D 전환(3D 전용 행 접힘)·대기 모션 토글(행 표시 전환)처럼 카드 내용이 바뀔 때 카드 높이가 옛 값으로 남아
            // 잘리거나 강제 여백이 생기던 문제의 근본 원인이 "그룹 밑 CSF" 중첩이었다(매핑 창과 동일 — MakeHeightDriven 요약 참고).
            MakeSettingsContentsHeightDriven(settingPanel);

            // ② 알림 팝업
            var alertSrc = dimmers.Find("AlartDimmerReset") ?? throw new Exception("AlartDimmerReset 없음");
            var alert = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AlertPrefabPath), dimmers);
            alert.name = "CharacterAlert";
            // 다크 팝업의 현재 디자인(어두운 패널·반투명 배경·헤더 띠·늘어난 행)은 프리팹이 아니라 씬 인스턴스
            // AlartDimmerReset의 오버라이드에만 있다 → 프리팹에서 갓 복제한 알림은 구 디자인으로 나온다
            // (2026-08-20 실측: "자동 생성을 다시 눌렀을 때 팝업이 옛 디자인"). 같은 경로의 외관을 통째로 복사한다.
            CopyPopupSkin(alertSrc, alert.transform);
            CopyRect((RectTransform)alertSrc, (RectTransform)alert.transform);
            SetText(alert.transform, "Alert/Head/Text (TMP)", "캐릭터");
            SetText(alert.transform, "Alert/Main/Text (TMP)", "");
            // cancel은 안 쓰지만 프리팹이 ProgramShutdown.QuitGame 영속 콜을 달고 있다 —
            // 숨기는 것만으로는 부족(다시 켜지면 앱이 종료된다)하므로 배선도 지운다.
            var cancel = alert.transform.Find("Alert/Bottom/cancel");
            if (cancel != null) { ClearPersistentCalls(cancel.GetComponent<Button>()); cancel.gameObject.SetActive(false); }
            var ok = alert.transform.Find("Alert/Bottom/ok") as RectTransform;
            if (ok != null)
            {
                ok.anchorMin = ok.anchorMax = new Vector2(0.5f, 0.5f); ok.pivot = new Vector2(0.5f, 0.5f); ok.anchoredPosition = Vector2.zero;
                RecordIfInstance(ok);   // 프리팹 인스턴스 부분 — Record 없이는 씬에 저장되지 않는다(베이크 함정 #2)
                ClearPersistentCalls(ok.GetComponent<Button>());
            }
            var srcClose = dimmers.Find("AlartDimmerReset/Alert/DialogClose") ?? throw new Exception("AlartDimmerReset/Alert/DialogClose 없음");
            var close = Object.Instantiate(srcClose.gameObject, alert.transform.Find("Alert"));
            UnpackIfInstanceRoot(close);
            close.name = "DialogClose";
            ClearPersistentCalls(close.GetComponent<Button>());
            alert.SetActive(false);

            // ④ 행 프리팹(씬 임시 → 프리팹 저장 → 임시 삭제)
            BakeMotionRowPrefab(toggleRow);
            BakePartGroupRowPrefab(inputRow);

            // ③ 매핑 창
            var win = Object.Instantiate(logPanel.gameObject, totalCanvas);
            UnpackIfInstanceRoot(win);   // 복제본은 SidePanel 프리팹 인스턴스 — 구조 개편이 자유롭도록 언팩
            win.name = "CharacterMappingPanel";
            win.transform.SetSiblingIndex(logPanel.GetSiblingIndex() + 1);   // Dimmers 아래 유지
            foreach (var body in new[] { "ToolBar", "ChatScroll", "AllDeleteAlert", "FeedbackAlert" })
            { var t = win.transform.Find(body); if (t != null) Object.DestroyImmediate(t.gameObject); }
            var winRt = (RectTransform)win.transform;
            winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(760f, 640f); winRt.anchoredPosition = Vector2.zero;
            var drag = win.GetComponent<DraggableWindow>() ?? throw new Exception("복제 창에 DraggableWindow 없음");
            drag.PrefsKeyPrefix = "Win_CharMap"; drag.MinSize = new Vector2(640f, 480f);
            var chrome = win.GetComponent<WindowChrome>() ?? throw new Exception("WindowChrome 없음");
            chrome.Title = "캐릭터 매핑";
            SetText(win.transform, "ChromeTitleBar/Title", "캐릭터 매핑");
            var closeBtn = win.transform.Find("ChromeTitleBar/Close")?.GetComponent<Button>() ?? throw new Exception("ChromeTitleBar/Close 없음");
            ClearPersistentCalls(closeBtn);
            WireSerialized(chrome, new Dictionary<string, Object> { { "CloseButton", closeBtn } });
            var grip = win.transform.Find("ResizeGrip")?.GetComponent<WindowResizeGrip>() ?? throw new Exception("ResizeGrip 없음");
            grip.Target = winRt; grip.Window = drag; grip.MinSize = drag.MinSize;
            // 본문 스크롤 — 제목줄 아래~하단 액션 행 위.
            // SettingContent.prefab을 **새로 인스턴스화하면 안 된다**: 설정 탭 인스턴스들은 씬에서
            // 배경 Image 색(UiTheme.Surface)·스크롤바 핸들/트랙 색을 오버라이드로 갖고 있어서,
            // 갓 인스턴스화한 프리팹은 오버라이드 0 → 흰 배경·흰 스크롤바가 그대로 노출된다(실측).
            // 대신 Live2D 탭의 SettingContent 인스턴스를 통째로 복제한다 — 에디터에서
            // Object.Instantiate는 프리팹 인스턴스 루트의 오버라이드를 함께 복제한다(실측).
            var live2dTabRoot = live2dContent.parent.parent;   // ContentArea/Menu (Live2D 탭 SettingContent 인스턴스)
            var bodyGo = Object.Instantiate(live2dTabRoot.gameObject, win.transform);
            UnpackIfInstanceRoot(bodyGo);
            bodyGo.name = "Body";
            bodyGo.SetActive(true);   // 탭은 기본 비활성(m_IsActive 0)이라 복제본도 꺼진 채로 온다
            // 탭에서 딸려 온 설정 카드·행은 전부 버린다 — 아래에서 매핑 창 섹션을 새로 만든다.
            var clonedContent = bodyGo.transform.Find("Viewport/Content") ?? throw new Exception("복제 Body에 Viewport/Content 없음");
            for (int i = clonedContent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(clonedContent.GetChild(i).gameObject);
            var bodyRt = (RectTransform)bodyGo.transform;
            bodyRt.anchorMin = new Vector2(0, 0); bodyRt.anchorMax = new Vector2(1, 1); bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.offsetMin = new Vector2(12f, 64f); bodyRt.offsetMax = new Vector2(-12f, -52f);
            var bodyContent = (RectTransform)bodyGo.transform.Find("Viewport/Content");
            bodyContent.anchorMin = new Vector2(0, 1); bodyContent.anchorMax = new Vector2(1, 1); bodyContent.pivot = new Vector2(0.5f, 1);
            bodyContent.sizeDelta = new Vector2(0, 0); bodyContent.anchoredPosition = Vector2.zero;
            var bodyVlg = bodyContent.GetComponent<VerticalLayoutGroup>(); if (bodyVlg != null) { bodyVlg.spacing = 8f; bodyVlg.padding = new RectOffset(0, 0, 8, 8); }
            // 섹션 카드 — 높이는 전부 **위에서 아래로 제어**한다(2026-08-20 근본 수리): Content(VLG childControlHeight=true + CSF, 루트 1곳만)
            // → 카드(VLG childControlHeight=true, CSF 없음) → 리스트(VLG childControlHeight=true, CSF 없음) → 행(LayoutElement preferredHeight).
            // 이전 구조(카드·리스트마다 CSF, VLG는 childControlHeight=false)는 "그룹 밑 CSF" 중첩이라 한 번의 레이아웃 패스에서
            // 부모가 자식의 옛 rect 높이를 읽었고, 재빌드 중 CSF가 거는 더티는 CanvasUpdateRegistry가 버려 행이 많으면 카드 밖으로 넘쳤다.
            // 이제 모든 높이가 계산 단계(아래→위)에서 ILayoutElement로 전파되므로 한 패스에 정확하다.
            if (bodyVlg != null) bodyVlg.childControlHeight = true;
            var exprCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "ExpressionCard", "표정 슬롯"));
            AddDropdownRow(exprCard, dropdownRow, "Expr_Happy", "기쁨", new[] { "없음" }, labelSize: MapLabelSize);
            AddDropdownRow(exprCard, dropdownRow, "Expr_Sad", "슬픔", new[] { "없음" }, labelSize: MapLabelSize);
            AddDropdownRow(exprCard, dropdownRow, "Expr_Angry", "화남", new[] { "없음" }, labelSize: MapLabelSize);
            AddDropdownRow(exprCard, dropdownRow, "Expr_Loading", "로딩", new[] { "없음" }, labelSize: MapLabelSize);
            var idleCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "IdleCard", "대기 모션")); AddListContainer(idleCard, "IdleList");
            var touchCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "TouchCard", "터치 모션")); AddListContainer(touchCard, "TouchList");
            var groupCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "GroupCard", "파츠 그룹")); AddListContainer(groupCard, "GroupList");
            AddButtonRow(groupCard, "GroupActions", ("AddGroup", "그룹 추가"));
            var diagCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "DiagCard", "진단")); AddDiagnosticsText(diagCard, "DiagnosticsText");
            // 인라인 확인 행(초기 숨김) — 자동 매핑 되돌리기 확인용. 본문 **맨 아래**에 둬야
            // 하단 "자동 매핑으로 되돌리기" 버튼 바로 옆에 뜬다(컨트롤러가 켤 때 바닥으로 스크롤).
            var mapConfirm = AddConfirmRow(MakeHeightDriven(CloneCard(sizeCard, bodyContent, "ConfirmCard", "확인")), "MapConfirm", "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다.", "다시 배정", "취소");
            mapConfirm.parent.gameObject.SetActive(false);
            // 하단 액션 행(스크롤 밖). 라벨은 "무엇을 하는지"가 드러나게(2026-08-20 피드백: "자동 생성"과 "자동 매핑으로 되돌리기"가 헷갈림):
            //  · 표정·모션 만들기 = 이 모델의 파라미터로 파일을 새로 만들어 빈 칸에 연결(원작자 파일 불가침)
            //  · 폴더 파일로 자동 배정 = 폴더에 이미 있는 파일을 이름 기준으로 다시 배정(현재 연결 초기화)
            // 버튼 바로 위 두 줄 안내(ActionsHint)가 같은 설명을 상시 보여준다.
            var actions = NewUi("Actions", win.transform);
            actions.anchorMin = new Vector2(0, 0); actions.anchorMax = new Vector2(1, 0); actions.pivot = new Vector2(0.5f, 0);
            actions.anchoredPosition = new Vector2(0, 16f); actions.sizeDelta = new Vector2(-24f, 40f);
            var hlg = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleRight; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            NewButton("GenerateButton", actions, "표정·모션 만들기");
            NewButton("RescanButton", actions, "목록 새로고침");
            NewButton("AutoMapButton", actions, "폴더 파일로 자동 배정");
            var hint = NewText("ActionsHint", win.transform,
                "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 빈 칸에 연결합니다(원작자 파일은 건드리지 않음).\n" +
                "폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).",
                12f, UiTheme.TextSecondary);
            hint.textWrappingMode = TextWrappingModes.Normal; hint.overflowMode = TextOverflowModes.Overflow; hint.alignment = TextAlignmentOptions.BottomLeft; hint.raycastTarget = false;
            var hintRt = (RectTransform)hint.transform;
            hintRt.anchorMin = new Vector2(0, 0); hintRt.anchorMax = new Vector2(1, 0); hintRt.pivot = new Vector2(0.5f, 0);
            hintRt.anchoredPosition = new Vector2(0, 60f); hintRt.sizeDelta = new Vector2(-24f, 34f);
            bodyRt.offsetMin = new Vector2(12f, 100f);   // 본문 바닥을 안내 두 줄만큼 올린다(안내 60~94, 버튼 16~56)
            // 런타임 컨트롤러를 미리 붙이고 행 프리팹 참조를 직렬화한다 —
            // 프리팹이 Resources 밖(Assets/Prefabs/UiObject)이라 런타임 Resources.Load가 불가.
            var mapCtrl = win.GetComponent<OpenMascotAI.GUI.CharacterUi.CharacterMappingController>()
                          ?? win.AddComponent<OpenMascotAI.GUI.CharacterUi.CharacterMappingController>();
            WireSerialized(mapCtrl, new Dictionary<string, Object> {
                { "motionRowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MotionRowPrefabPath) },
                { "groupRowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PartGroupRowPrefabPath) } });
            win.SetActive(false);

            // PanelManager.panels[3] 등록
            var so = new SerializedObject(pm);
            var panels = so.FindProperty("panels") ?? throw new Exception("PanelManager.panels 없음");
            if (panels.arraySize < 4) panels.arraySize = 4;
            panels.GetArrayElementAtIndex(3).objectReferenceValue = win;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 이 베이크가 만든 컨트롤을 다크 스킨 규약에 맞춘다. 저장 **전에** 해야 한 번에 끝난다.
            // 필요한 이유 두 가지(2026-08-19 실측):
            //  · 알림창은 씬이 아니라 프리팹에서 복제된다 — 프리팹은 스킨 베이크를 안 받아
            //    구 스킨(분홍 확인/흰 취소)이 씬에 되살아난다.
            //  · NewButton은 자체 팔레트를 쓴다 — 재베이크마다 기존 버튼 색이 되돌아간다.
            // 이걸 여기서 하지 않으면 "캐릭터 UI를 구운 뒤 스킨 베이커도 돌려야 한다"는
            // 암묵적 순서 의존이 남는다.
            ControlSkinBaker.NormalizeTree(totalCanvas);

            SelfCheck(card, emoCard, alert, win, pm, settingPanel);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            DumpHierarchy(card, emoCard, alert.transform, win.transform);
            Debug.Log("[CharacterUiBaker] 완료 — CharacterCard / EmotionImageCard / CharacterAlert / CharacterMappingPanel / MotionRow.prefab / PartGroupRow.prefab");
        }

        // ── 조립 헬퍼 ───────────────────────────────────────────────────────
        static Transform Find(string path)
        {
            var root = path.Split('/')[0];
            var go = GameObject.Find(root);
            if (go == null) foreach (var r in SceneRoots()) if (r.name == root) go = r;
            var t = go?.transform; if (t == null) throw new Exception("루트 없음: " + root);
            var rest = path.Substring(root.Length).TrimStart('/');
            var found = rest.Length == 0 ? t : t.Find(rest);
            return found ?? throw new Exception("경로 없음: " + path);
        }
        static IEnumerable<GameObject> SceneRoots() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }
        static void DestroyIfExists(Transform parent, string name) { var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject); }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null; c = c.parent) parts.Add(c.name);
            parts.Reverse(); return string.Join("/", parts);
        }

        /// <summary>탭 버튼 라벨만(SettingPanel/NavRail 아래 TMP). NavRail이 없으면 패널 전체로 폴백.</summary>
        static TMP_Text[] TabLabels(Transform settingPanel) => (settingPanel.Find("NavRail") ?? settingPanel).GetComponentsInChildren<TMP_Text>(true);

        /// <summary>
        /// 설정 패널 안의 TMP 라벨 중 text == <paramref name="from"/>인 것을 <paramref name="to"/>로 바꾼다(⑤).
        /// 정확히 1개여야 하고, 0개면 이미 <paramref name="to"/> 라벨이 있어야 통과(멱등), 2개 이상이면 예외.
        /// </summary>
        static void RenameTabLabel(Transform settingPanel, string from, string to)
        {
            var labels = settingPanel.GetComponentsInChildren<TMP_Text>(true);
            var hits = labels.Where(l => l.text == from).ToList();
            if (hits.Count > 1) throw new Exception($"탭 라벨 '{from}' {hits.Count}개 — 1개여야 함: " + string.Join(", ", hits.Select(h => PathOf(h.transform))));
            if (hits.Count == 0)
            {
                // '캐릭터'는 카드 헤더/행 라벨에도 쓰이므로 탭 버튼 영역(NavRail)으로 좁혀 확인한다.
                var already = TabLabels(settingPanel).FirstOrDefault(l => l.text == to) ?? throw new Exception($"탭 라벨 '{from}'도 '{to}'도 없음");
                Debug.Log($"[CharacterUiBaker] 탭 라벨 이미 '{to}' — 변경 없음: {PathOf(already.transform)}");
                return;
            }
            var lbl = hits[0];
            Undo.RecordObject(lbl, "Rename tab label");
            lbl.text = to;
            EditorUtility.SetDirty(lbl);
            Debug.Log($"[CharacterUiBaker] 탭 라벨 '{from}' → '{to}': {PathOf(lbl.transform)}");
        }

        /// <summary>복제본이 프리팹 인스턴스의 **최외곽 루트**일 때만 언팩(중간 자식이면 언팩 API가 예외).</summary>
        static void UnpackIfInstanceRoot(GameObject go)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(go)) return;
            if (PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go) return;
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        static void RecordIfInstance(Component c)
        {
            if (c != null && PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>
        /// src 팝업(씬의 다크 팝업 인스턴스) 서브트리의 외관 — Image(스프라이트·색·타입), TMP(색·크기·폰트·정렬), RectTransform(앵커·피벗·위치·크기) —
        /// 을 같은 상대 경로의 dst에 복사하고 프리팹 인스턴스 수정으로 기록한다. 텍스트 내용·활성 상태·리스너는 복사하지 않는다.
        /// src에만 있는 추가 오브젝트(DialogClose)는 건너뛴다 — 호출부가 따로 복제한다. 루트 rect는 CopyRect가 맡는다.
        /// </summary>
        internal static void CopyPopupSkin(Transform src, Transform dst, bool copyRects = true)
        {
            foreach (var s in src.GetComponentsInChildren<Transform>(true))
            {
                var rel = RelPath(src, s);
                if (rel.EndsWith("DialogClose")) continue;
                var d = s == src ? dst : dst.Find(rel);
                if (d == null) continue;
                var si = s.GetComponent<Image>(); var di = d.GetComponent<Image>();
                if (si != null && di != null)
                {
                    di.sprite = si.sprite; di.color = si.color; di.type = si.type; di.fillCenter = si.fillCenter;
                    di.pixelsPerUnitMultiplier = si.pixelsPerUnitMultiplier; di.raycastTarget = si.raycastTarget;
                    RecordIfInstance(di);
                }
                var st = s.GetComponent<TMP_Text>(); var dt = d.GetComponent<TMP_Text>();
                if (st != null && dt != null)
                {
                    dt.color = st.color; dt.font = st.font; dt.fontSize = st.fontSize; dt.fontStyle = st.fontStyle;
                    dt.enableAutoSizing = st.enableAutoSizing; dt.fontSizeMin = st.fontSizeMin; dt.fontSizeMax = st.fontSizeMax;
                    dt.alignment = st.alignment; dt.textWrappingMode = st.textWrappingMode; dt.overflowMode = st.overflowMode;
                    RecordIfInstance(dt);
                }
                if (copyRects && s != src && s is RectTransform sr && d is RectTransform dr)
                {
                    dr.anchorMin = sr.anchorMin; dr.anchorMax = sr.anchorMax; dr.pivot = sr.pivot;
                    dr.anchoredPosition = sr.anchoredPosition; dr.sizeDelta = sr.sizeDelta;
                    RecordIfInstance(dr);
                }
            }
        }

        internal static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
            parts.Reverse(); return string.Join("/", parts);
        }

        static void CopyRect(RectTransform src, RectTransform dst)
        {
            dst.anchorMin = src.anchorMin; dst.anchorMax = src.anchorMax; dst.pivot = src.pivot;
            dst.offsetMin = src.offsetMin; dst.offsetMax = src.offsetMax;
            dst.localScale = src.localScale; dst.localRotation = src.localRotation;
        }

        static Transform CloneCard(Transform templateCard, Transform parent, string name, string header)
        {
            var go = Object.Instantiate(templateCard.gameObject, parent);
            UnpackIfInstanceRoot(go);
            go.name = name;
            foreach (var c in Children(go.transform).ToList()) if (c.name != "CardHeader") Object.DestroyImmediate(c.gameObject);
            var h = go.transform.Find("CardHeader")?.GetComponent<TMP_Text>() ?? throw new Exception("CardHeader 없음: " + templateCard.name);
            h.text = header;
            go.SetActive(true);
            return go.transform;
        }

        static RectTransform CloneRow(Transform templateRow, Transform parent, string name, string label)
        {
            var go = Object.Instantiate(templateRow.gameObject, parent);
            UnpackIfInstanceRoot(go);
            go.name = name;
            var lbl = go.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? go.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null) lbl.text = label;
            foreach (var ev in go.GetComponentsInChildren<Component>(true)) ClearPersistentCalls(ev);   // 씬 배선(구 매니저) 제거
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(398f, RowH);
            // 높이 제어형 카드(매핑 창) 안에서는 행이 선호 높이를 스스로 말해야 한다 — 설정 카드(childControlHeight=false)에서는 무시되어 무해.
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>(); le.preferredHeight = RowH; le.minHeight = RowH;
            go.SetActive(true);
            return rt;
        }

        /// <summary>
        /// 카드/컨테이너의 VLG가 자식 높이를 제어하게 하고(childControlHeight=true) 자기 CSF를 떼어 낸다 — 부모 그룹이 이 VLG의
        /// ILayoutElement 선호 높이(= 자식 선호 높이 합)로 크기를 정한다. Unity가 "레이아웃 그룹 밑 ContentSizeFitter"를
        /// 지원하지 않는 대신 권장하는 구조. 설정 탭 카드(템플릿)는 건드리지 않는다 — 거기 Content는 childControlHeight=false다.
        /// </summary>
        static Transform MakeHeightDriven(Transform t)
        {
            var vlg = t.GetComponent<VerticalLayoutGroup>() ?? throw new Exception("VerticalLayoutGroup 없음: " + t.name);
            vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            var csf = t.GetComponent<ContentSizeFitter>(); if (csf != null) Object.DestroyImmediate(csf);
            return t;
        }

        /// <summary>
        /// 설정 패널의 모든 탭(ContentArea/*/Viewport/Content) 본문을 높이 제어형으로: Content VLG childControlHeight=true(루트 CSF 유지),
        /// 직계 카드의 CSF 제거. 카드 VLG는 childControlHeight=false 그대로 둔다 — 설정 행 대부분이 LayoutElement 없는 고정 rect라
        /// 카드 VLG가 자식을 제어하면 0으로 접힌다; 대신 카드 VLG의 ILayoutElement 선호 높이(= 활성 자식 rect 합)로 Content가 카드를 키운다.
        /// 결과는 정적일 땐 CSF와 동일하고, 행이 켜지고 꺼질 땐 한 패스에 정확하다. 프리팹 인스턴스 부분(SettingContent의 Content)은
        /// 프리팹 에셋 자체를 childControlHeight=true로 고쳐 두었고 여기서는 Record로 오버라이드를 남긴다(베이크 함정 #2).
        /// </summary>
        static void MakeSettingsContentsHeightDriven(Transform settingPanel)
        {
            var area = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            foreach (var tab in Children(area))
            {
                var content = tab.Find("Viewport/Content");
                var vlg = content?.GetComponent<VerticalLayoutGroup>();
                if (vlg == null) continue;
                if (!vlg.childControlHeight)
                {
                    vlg.childControlHeight = true;
                    if (PrefabUtility.IsPartOfPrefabInstance(vlg)) PrefabUtility.RecordPrefabInstancePropertyModifications(vlg);
                }
                foreach (var card in Children(content))
                {
                    var csf = card.GetComponent<ContentSizeFitter>();
                    if (csf != null) Object.DestroyImmediate(csf);
                }
            }
        }

        /// <summary><paramref name="labelSize"/>&gt;0이면 매핑 창용으로 라벨·드롭다운 글자를 축소하고 행 높이를 줄인다.
        /// 0(기본)이면 설정 카드 원래 모습 유지.</summary>
        static TMP_Dropdown AddDropdownRow(Transform card, Transform templateDropdownRow, string name, string label, string[] options, float labelSize = 0f)
        {
            var row = CloneRow(templateDropdownRow, card, name, label);
            var dd = row.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("TMP_Dropdown 없음: " + name);
            dd.gameObject.name = "Dropdown";   // 원본(UserGenderDropDown) 이름을 런타임이 찾기 쉬운 고정 이름으로
            dd.ClearOptions(); dd.AddOptions(options.ToList()); dd.SetValueWithoutNotify(0);
            if (labelSize > 0f)
            {
                var lbl = row.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? row.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) { lbl.enableAutoSizing = false; lbl.fontSize = labelSize; }
                // 드롭다운 안쪽 글자(캡션 Label · 템플릿 Item Label)는 별도 TMP다 — 함께 줄이지 않으면 라벨만 작아진다.
                foreach (var t in dd.GetComponentsInChildren<TMP_Text>(true)) { t.enableAutoSizing = false; t.fontSize = labelSize - 2f; }
                row.sizeDelta = new Vector2(row.sizeDelta.x, MapRowH);
                var rle = row.GetComponent<LayoutElement>();
                if (rle != null) { rle.preferredHeight = MapRowH; if (rle.minHeight > 0f) rle.minHeight = MapRowH; }
            }
            // 복제 원본(UserGender 행)이 아직 옛 배치면 여기서 바로잡는다 — 캐릭터 이름·표정 키가
            // 길어도 두 줄로 흐르지 않고, 라벨 오른쪽의 남는 폭을 드롭다운이 쓴다.
            SettingRowLayoutBaker.Normalize(dd);
            // 복제 원본이 구 스킨 SpriteSwap이면 상태 변화 때 배경이 통째로 갈아끼워진다.
            ControlSkinBaker.Normalize(dd);
            return dd;
        }

        /// <summary>스크롤바(슬라이더) 행 복제 — 라벨 + Scrollbar(이름 "Scrollbar"로 고정). 값 0..1은 컨트롤러가 실제 범위로 환산한다.
        /// 템플릿(L2dSize 행)의 상태 텍스트(L2dSizeBarStatus, "100%")는 구 SideBarManager가 채우던 것이라 복제본에서는 비운다.</summary>
        static Scrollbar AddScrollbarRow(Transform card, Transform templateScrollbarRow, string name, string label)
        {
            var row = CloneRow(templateScrollbarRow, card, name, label);
            var sb = row.GetComponentInChildren<Scrollbar>(true) ?? throw new Exception("Scrollbar 없음: " + name);
            sb.gameObject.name = "Scrollbar";
            sb.SetValueWithoutNotify(0.5f);
            var lbl = row.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            foreach (var t in row.GetComponentsInChildren<TMP_Text>(true))
                if (t != lbl && !t.transform.IsChildOf(sb.transform)) t.text = "";
            // 3D 뷰 설정 라벨("상하 회전 (3D)" 등)은 템플릿의 130px 라벨 열보다 넓다 — 열을 넓혀 두 줄을 막는다.
            SettingRowLayoutBaker.WidenScrollbarLabel(sb);
            AddSliderResetButton(row, sb);
            return sb;
        }

        /// <summary>
        /// 슬라이더 오른쪽 끝의 리셋 버튼. 손으로 기본값(회전 0°)에 맞추기가 어렵다는 피드백(2026-08-19).
        ///
        /// 템플릿(L2dSize 행)이 물려준 상태 텍스트(L2dSizeBarStatus, 사이즈 행의 "100%")는 이 카드에선
        /// 빈 문자열로 지워진 채 자리만 차지한다 — 그 잔재를 치우고 같은 자리에 버튼을 놓는다.
        /// 스크롤바 끝(-71)과 잔재 슬롯(-59) 사이 여유까지 써서 라벨이 여유롭게 들어가고,
        /// 스크롤바 길이는 건드리지 않는다.
        /// </summary>
        static void AddSliderResetButton(RectTransform row, Scrollbar sb)
        {
            DestroyIfExists(row, ResetButtonName);
            // 잔재 상태 텍스트 제거 — 빈 채로 두면 버튼과 겹쳐 레이캐스트를 먹는다.
            foreach (var t in row.GetComponentsInChildren<TMP_Text>(true).ToList())
                if (t.transform.parent == row && t.transform != row.Find("Text (TMP)") && !t.transform.IsChildOf(sb.transform))
                    Object.DestroyImmediate(t.gameObject);

            var btn = NewButton(ResetButtonName, row, "초기화", ResetButtonWidth, ButtonFontSize);
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(ResetButtonWidth, ButtonH);
            rt.anchoredPosition = new Vector2(-RowRightPad, 0f);

            // 슬라이더 트랙 끝을 버튼 폭 + 간격만큼 물려 준다.
            // 템플릿의 트랙은 -71에서 끝나고 버튼도 -71에서 시작해 간격이 0이었다.
            var srt = (RectTransform)sb.transform;
            srt.offsetMax = new Vector2(-(RowRightPad + ResetButtonWidth + ResetButtonGap), srt.offsetMax.y);
        }

        static RectTransform AddButtonRow(Transform card, string name, params (string name, string label)[] buttons)
            => AddButtonRow(card, name, 0f, buttons);

        static RectTransform AddButtonRow(Transform card, string name, float fontSize, params (string name, string label)[] buttons)
            => AddButtonRow(card, name, fontSize, false, buttons);

        /// <summary><paramref name="fill"/>이면 버튼들이 행 폭을 균등하게 나눠 채운다(라벨 폭은 최소 폭으로만 작용).</summary>
        static RectTransform AddButtonRow(Transform card, string name, float fontSize, bool fill, params (string name, string label)[] buttons)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, ButtonH + 8f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = ButtonH + 8f;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            foreach (var b in buttons)
            {
                var btn = NewButton(b.name, row, b.label, 0f, fontSize);
                if (!fill) continue;
                var ble = btn.GetComponent<LayoutElement>();
                ble.minWidth = ble.preferredWidth; ble.preferredWidth = -1f; ble.flexibleWidth = 1f;
            }
            return row;
        }

        static RectTransform AddConfirmRow(Transform card, string name, string message, string okLabel, string cancelLabel)
        {
            var row = AddButtonRow(card, name, ("ConfirmOk", okLabel), ("ConfirmCancel", cancelLabel));
            var txt = NewText("ConfirmText", row, message, 13f, UiTheme.Danger); txt.transform.SetAsFirstSibling();
            var le = txt.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredHeight = ButtonH;
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.textWrappingMode = TextWrappingModes.Normal;
            return row;
        }

        static void AddStatusRow(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 24f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 24f;
            var txt = NewText("Text", row, "", 12f, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft;
        }

        /// <summary>안내 문단(줄바꿈 허용, 회색 13px).</summary>
        static void AddHintRow(Transform card, string name, string text)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 44f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 44f;
            var txt = NewText("Text", row, text, HintFontSize, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.textWrappingMode = TextWrappingModes.Normal; txt.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// 감정 이미지 슬롯 행: [Thumb(48, 둥근 Surface 프레임)/Picture(정비율)] [Label 신축] [ChangeButton] [ResetButton].
        /// 설정 행 프리팹은 라벨+위젯 2열 구조라 재사용하지 않고 새로 만든다. 라벨 글꼴은 이웃 행(IsTouchMotion) 라벨에서 복사.
        /// </summary>
        static RectTransform AddEmotionImageRow(Transform card, string name, string label)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, EmotionRowH);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = EmotionRowH;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 10f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;

            var frame = NewUi("Thumb", row); frame.sizeDelta = new Vector2(ThumbSize, ThumbSize);
            var fimg = frame.gameObject.AddComponent<Image>(); fimg.sprite = s_control; fimg.type = Image.Type.Sliced; fimg.color = UiTheme.Surface; fimg.raycastTarget = false;
            var fle = frame.gameObject.AddComponent<LayoutElement>(); fle.preferredWidth = ThumbSize; fle.preferredHeight = ThumbSize; fle.minWidth = ThumbSize; fle.minHeight = ThumbSize;
            var pic = NewUi("Picture", frame); Stretch(pic, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var pimg = pic.gameObject.AddComponent<Image>(); pimg.preserveAspect = true; pimg.raycastTarget = false;

            var lbl = NewText("Label", row, label, s_rowLabel.fontSize, s_rowLabel.color);
            lbl.enableAutoSizing = s_rowLabel.enableAutoSizing; lbl.fontSizeMin = s_rowLabel.fontSizeMin; lbl.fontSizeMax = s_rowLabel.fontSizeMax; lbl.fontStyle = s_rowLabel.fontStyle;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            var lle = lbl.gameObject.AddComponent<LayoutElement>(); lle.flexibleWidth = 1f; lle.preferredHeight = ThumbSize;

            NewButton("ChangeButton", row, "변경", EmotionButtonW);
            NewButton("ResetButton", row, "기본으로", EmotionButtonW);
            return row;
        }

        /// <summary>행 컨테이너 — 높이 제어형(childControlHeight=true, CSF 없음): 행의 LayoutElement 선호 높이 합이 곧 컨테이너 선호 높이라
        /// 부모 카드가 한 패스에 정확한 높이를 읽는다. 런타임이 MotionRow/PartGroupRow 프리팹을 채운다.</summary>
        static RectTransform AddListContainer(Transform card, string name)
        {
            var list = NewUi(name, card); list.sizeDelta = new Vector2(398f, 0f);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f; vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            return list;
        }

        /// <summary>진단 문단 — TMP가 ILayoutElement로 글 높이를 말하고(줄바꿈 반영) 카드 VLG가 그 높이로 맞춘다(CSF 불필요). 최소 40.</summary>
        static void AddDiagnosticsText(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 60f);
            var txt = row.gameObject.AddComponent<TextMeshProUGUI>();
            txt.font = s_font; txt.fontSize = DiagFontSize; txt.color = UiTheme.TextSecondary; txt.textWrappingMode = TextWrappingModes.Normal; txt.alignment = TextAlignmentOptions.TopLeft; txt.text = "(진단 없음)";
            var le = row.gameObject.AddComponent<LayoutElement>(); le.minHeight = 40f;
        }

        // ── 행 프리팹 ───────────────────────────────────────────────────────
        static void BakeMotionRowPrefab(Transform toggleRow)
        {
            var temp = CloneRow(toggleRow, null, "MotionRow", "motion");
            temp.sizeDelta = new Vector2(398f, 40f);
            var tle = temp.GetComponent<LayoutElement>(); tle.preferredHeight = 40f; tle.minHeight = 40f;   // 리스트 VLG가 이 값으로 행 높이를 정한다
            // 라벨은 설정 행에서 물려받은 고정 290px 사각형(x=16, 좌측 고정)이라 긴 파일명이 ▶ 버튼과 스위치를
            // 그대로 덮었다. 좌 16px에서 우측 여백 120px 앞까지 신축시키고 넘치면 말줄임 처리한다.
            var lbl = temp.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? temp.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = new Vector2(0f, 0.5f); lrt.anchorMax = new Vector2(1f, 0.5f); lrt.pivot = new Vector2(0f, 0.5f);
                lrt.offsetMin = new Vector2(16f, -20f); lrt.offsetMax = new Vector2(-120f, 20f);
                lbl.enableAutoSizing = false; lbl.fontSize = 16f;
                lbl.overflowMode = TextOverflowModes.Ellipsis; lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
            }
            // 스위치가 우측 -16..-72를 쓴다 — ▶는 그 앞(-84), 라벨 끝(-120)과 8px 간격.
            var play = NewButton("Play", temp, "▶", 28f);
            var prt = (RectTransform)play.transform; prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f); prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-84f, 0f); prt.sizeDelta = new Vector2(28f, 24f);
            var ple = play.GetComponent<LayoutElement>(); if (ple != null) Object.DestroyImmediate(ple);
            SavePrefab(temp.gameObject, MotionRowPrefabPath);
        }

        static void BakePartGroupRowPrefab(Transform inputRow)
        {
            var root = NewUi("PartGroupRow", null); root.sizeDelta = new Vector2(398f, 88f);
            var img = root.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            // 높이 제어형: 부모 GroupList(VLG childControlHeight=true)가 이 VLG의 선호 높이(줄 34+34+접힌 목록)로 행을 키운다 — CSF 없음.
            var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(8, 8, 6, 6); vlg.spacing = 4f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            // UserName 인스턴스는 InputObject를 "UserNameInput"으로 개명해 뒀다(씬 실측) — 이름 대신 컴포넌트로 찾는다.
            var srcInputField = inputRow.GetComponentInChildren<TMP_InputField>(true) ?? throw new Exception("UserName 행에 TMP_InputField 없음");
            var srcInput = srcInputField.transform;
            // 1행: 입력 2개. 한 줄에 버튼 3개까지 밀어 넣으면 접두사 칸이 60px로 찌그러져 글자가 겹쳤다 → 2줄로 나눈다.
            var line = NewUi("Line", root); line.sizeDelta = new Vector2(0, 34f);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var hlg = line.gameObject.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 6f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            CloneInput(srcInput, line, "Name", "그룹 이름", 160f, 0f);
            CloneInput(srcInput, line, "Prefixes", "드로어블 ID 접두사(쉼표 구분)", 120f, 1f);
            // 2행: 버튼 3(폭은 라벨 길이에서 계산 — 손으로 적은 폭이 글자보다 좁아 잘리던 걸 막는다)
            var buttons = NewUi("Buttons", root); buttons.sizeDelta = new Vector2(0, 34f);
            buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var bhlg = buttons.gameObject.AddComponent<HorizontalLayoutGroup>(); bhlg.spacing = 6f; bhlg.childAlignment = TextAnchor.MiddleLeft;
            bhlg.childControlWidth = true; bhlg.childControlHeight = true; bhlg.childForceExpandWidth = false; bhlg.childForceExpandHeight = false;
            NewButton("Pick", buttons, "캐릭터에서 고르기");
            NewButton("Motions", buttons, "모션…");
            NewButton("Remove", buttons, "삭제");
            // 3행: 접힌 모션 목록(런타임에 MotionRow 채움)
            var list = AddListContainer(root, "MotionList"); list.gameObject.SetActive(false);
            SavePrefab(root.gameObject, PartGroupRowPrefabPath);
        }

        static TMP_InputField CloneInput(Transform srcInputObject, Transform parent, string name, string placeholder, float minWidth, float flexible)
        {
            var go = Object.Instantiate(srcInputObject.gameObject, parent);
            UnpackIfInstanceRoot(go);
            go.name = name;
            var f = go.GetComponent<TMP_InputField>() ?? throw new Exception("TMP_InputField 없음");
            foreach (var c in go.GetComponentsInChildren<Component>(true)) ClearPersistentCalls(c);
            f.SetTextWithoutNotify("");
            // 설정 화면 입력칸(SettingInput)의 글자 크기를 그대로 물려받으면 매핑 창 폭에서 겹치고 잘린다.
            // pointSize 세터는 값이 같으면 아무것도 안 하므로(기본 14) SetGlobalPointSize를 직접 부른다.
            f.pointSize = MapInputSize;
            f.SetGlobalPointSize(MapInputSize);
            if (f.placeholder is TMP_Text ph)   // placeholder는 Graphic — TMP_Text로 좁혀 캐스팅
            { ph.text = placeholder; ph.enableAutoSizing = false; ph.fontSize = MapInputSize; }
            if (f.textComponent != null) { f.textComponent.enableAutoSizing = false; f.textComponent.fontSize = MapInputSize; }
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>(); le.minWidth = minWidth; le.flexibleWidth = flexible; le.preferredHeight = 30f;
            go.SetActive(true);
            return f;
        }

        static void SavePrefab(GameObject temp, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(temp, path, out bool ok);
            Object.DestroyImmediate(temp);
            if (!ok) throw new Exception("프리팹 저장 실패: " + path);
        }

        // ── 기본 팩토리(IntroSceneBaker 관례) ───────────────────────────────
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return rt;
        }
        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax; }
        static TMP_Text NewText(string name, Transform parent, string text, float size, Color color)
        {
            var rt = NewUi(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = s_font; t.text = text; t.fontSize = size; t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
        /// <summary>라벨 길이 기반 버튼 폭(최소 72) — 손으로 적어 둔 폭이 글자보다 좁아 잘리던 걸 막는다.</summary>
        static float ButtonWidth(string label) => Mathf.Max(72f, (label?.Length ?? 0) * 13f + 28f);

        /// <summary><paramref name="width"/>/<paramref name="fontSize"/>가 0 이하면 각각 라벨 길이 기반 폭·<see cref="ButtonFontSize"/>.</summary>
        static Button NewButton(string name, Transform parent, string label, float width = 0f, float fontSize = 0f)
        {
            if (width <= 0f) width = ButtonWidth(label);
            if (fontSize <= 0f) fontSize = ButtonFontSize;
            var rt = NewUi(name, parent); rt.sizeDelta = new Vector2(width, ButtonH);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            var colors = btn.colors; colors.highlightedColor = new Color(1, 1, 1, 0.9f); colors.pressedColor = UiTheme.AccentPressed; btn.colors = colors;
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = width; le.preferredHeight = ButtonH; le.minHeight = ButtonH;
            var txt = NewText("Label", rt, label, fontSize, UiTheme.TextPrimary); Stretch((RectTransform)txt.transform, Vector2.zero, Vector2.zero);
            txt.alignment = TextAlignmentOptions.Center; txt.raycastTarget = false;
            return btn;
        }
        static void SetText(Transform root, string path, string text)
        {
            var t = root.Find(path)?.GetComponent<TMP_Text>() ?? throw new Exception("텍스트 없음: " + path);
            t.text = text;
        }
        /// <summary>컴포넌트의 모든 UnityEvent 영속 리스너 제거(씬 배선 승계 방지).
        /// 반복자를 돌며 즉석 수정하면 이터레이터가 무효화되므로 **경로를 먼저 모으고** 나중에 지운다.</summary>
        static void ClearPersistentCalls(Component c)
        {
            if (c == null) return;
            var so = new SerializedObject(c);
            var paths = new List<string>();
            var it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.name == "m_PersistentCalls")
                {
                    var calls = it.FindPropertyRelative("m_Calls");
                    if (calls != null && calls.arraySize > 0) paths.Add(calls.propertyPath);
                }
            if (paths.Count == 0) return;
            foreach (var p in paths) { var prop = so.FindProperty(p); if (prop != null) prop.arraySize = 0; }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void WireSerialized(Component target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var p = so.FindProperty(kv.Key) ?? throw new Exception($"{target.GetType().Name}.{kv.Key} 없음");
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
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
            foreach (var n in new[] { "ChromeTitleBar/Close", "ResizeGrip", "Body/Viewport/Content/ExpressionCard/Expr_Happy", "Body/Viewport/Content/ExpressionCard/Expr_Loading", "Body/Viewport/Content/IdleCard/IdleList", "Body/Viewport/Content/TouchCard/TouchList", "Body/Viewport/Content/GroupCard/GroupList", "Body/Viewport/Content/GroupCard/GroupActions/AddGroup", "Body/Viewport/Content/DiagCard/DiagnosticsText", "Body/Viewport/Content/ConfirmCard/MapConfirm/ConfirmOk", "Actions/GenerateButton", "Actions/RescanButton", "Actions/AutoMapButton", "ActionsHint" })
                if (win.transform.Find(n) == null) throw new Exception("SelfCheck: CharacterMappingPanel/" + n + " 없음");
            if (win.GetComponent<WindowChrome>().CloseButton == null) throw new Exception("SelfCheck: WindowChrome.CloseButton 미배선");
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
