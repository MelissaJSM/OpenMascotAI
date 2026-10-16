// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/CharacterUiBaker.cs — CharacterUiBaker의 본체(진입점·조립 헬퍼) 조각(partial).
// MainScene에 캐릭터 탭 CharacterCard/EmotionImageCard, Dimmers/CharacterAlert, TotalCanvas/CharacterMappingPanel(PanelManager.panels[3])과
// 행 프리팹 MotionRow/PartGroupRow를 굽는 에디터 베이커. 런타임 배선은 CharacterCardController/CharacterMappingController가 담당.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Character UI 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.CharacterUiBaker.Bake.
// 멱등 — 기존 산출물을 지우고 다시 만든다. 나머지 조각: .Widgets(팩토리) · .Prefabs(행 프리팹) · .SelfCheck(검증).
// EN: Main partial of the character-UI baker: builds the character/emotion-image cards, the character alert popup, the mapping window
//     and the row prefabs in MainScene, then self-checks and saves. Menu item or -executeMethod ...CharacterUiBaker.Bake; idempotent.
//     Runtime wiring lives in CharacterCardController / CharacterMappingController.
// ──────────────────────────────────────────────────────────────────────────────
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

using OpenMascotAI.GUI.Window;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 캐릭터 교체 UI 1회 베이크(스펙 §6.2). 멱등: 이미 구운 오브젝트가 있으면 지우고 다시 만든다.
    /// 만드는 것: ① 캐릭터 탭(구 Live2D 탭) 맨 위 `CharacterCard`(+ 3D 슬라이더 3행 조명·상하·좌우, + 바로 아래 `EmotionImageCard`) ② `Dimmers/CharacterAlert` ③ `TotalCanvas/CharacterMappingPanel`
    /// ④ 행 프리팹 `Assets/Prefabs/UiObject/MotionRow.prefab`, `PartGroupRow.prefab`
    /// ⑤ 설정 탭 라벨 Live2D→캐릭터(NavRail 탭 버튼 TMP 라벨, 멱등).
    /// 런타임 배선(리스너)은 굽지 않는다 — CharacterCardController/CharacterMappingController가 담당.
    /// </summary>
    public static partial class CharacterUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string MotionRowPrefabPath = "Assets/Prefabs/UiObject/MotionRow.prefab";
        const string PartGroupRowPrefabPath = "Assets/Prefabs/UiObject/PartGroupRow.prefab";
        const string AlertPrefabPath = "Assets/Prefabs/AlartDimmer Variant.prefab";
        /// <summary>설정 행 높이(50)와 버튼 높이(32) — 설정 탭의 기존 행·버튼과 같은 값.</summary>
        const float RowH = 50f, ButtonH = 32f;
        // 매핑 창 타이포 — UiTheme 공통 스케일(2026-08-31 크롬 UI 폰트 통일). 설정 카드 행도 같은 값으로 구워졌다.
        const float MapLabelSize = UiTheme.FontBody;      // 매핑 창 행 라벨(표정 슬롯 등)
        const float MapInputSize = UiTheme.FontMedium;    // 매핑 창 입력칸 글자
        const float ButtonFontSize = UiTheme.FontSmall;   // 버튼 라벨 공통
        const float DiagFontSize = UiTheme.FontSmall;     // 진단 문단
        const float MapRowH = 44f;         // 매핑 창 드롭다운 행 높이
        const float EmotionRowH = 56f;     // 감정 이미지 슬롯 행(썸네일 48 + 여백)
        /// <summary>감정 이미지 썸네일 한 변(px).</summary>
        const float ThumbSize = 48f;
        /// <summary>안내·상태·확인 문구 글자 크기.</summary>
        const float HintFontSize = UiTheme.FontSmall;
        /// <summary>감정 이미지 행의 변경/기본으로 버튼 폭.</summary>
        const float EmotionButtonW = 84f;
        /// <summary>슬라이더 행 오른쪽 초기화 버튼 폭.</summary>
        const float ResetButtonWidth = 55f;
        /// <summary>행 오른쪽 여백 — 다른 행과 같은 값.</summary>
        const float RowRightPad = 16f;
        /// <summary>슬라이더 트랙과 리셋 버튼 사이 간격. 0이면 딱 붙어 보인다(2026-08-19 피드백).</summary>
        const float ResetButtonGap = 10f;
        /// <summary>슬라이더 행 초기화 버튼 오브젝트 이름 — 컨트롤러가 이 이름으로 찾는다.</summary>
        const string ResetButtonName = "ResetButton";

        /// <summary>베이크 중 공유하는 캡처값 — 라운드 컨트롤 스프라이트 / 프로젝트 폰트(드롭다운 행에서) / 행 라벨 견본(토글 행에서). Bake 초입에 채운다.</summary>
        static Sprite s_control; static TMP_FontAsset s_font; static TMP_Text s_rowLabel;

        /// <summary>
        /// 진입점. 순서: 템플릿 캡처 → ⑤ 탭 라벨 → 기존 산출물 제거 → ① 캐릭터 카드·감정 이미지 카드 → ①-3 설정 탭 높이 제어형 전환 →
        /// ② 알림 팝업(프리팹 복제 + 씬 스킨 복사) → ④ 행 프리팹 → ③ 매핑 창(로그창 복제 후 재구성, 컨트롤러 부착) → panels[3] 등록 →
        /// ControlSkinBaker.NormalizeTree → SelfCheck → 저장 → 계층 덤프. 실패 시 예외로 중단(씬 저장 안 함; 프리팹은 저장됐을 수 있다).
        /// </summary>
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
            var sizeCard = CardByHeader("캐릭터 사이즈 설정");
            var reactionCard = CardByHeader("캐릭터 반응 설정");
            // 구 '사용자 설정' 카드는 유저 프로필 서버 이관(2026-08-27)으로 삭제됨 —
            // 드롭다운/입력 행 템플릿은 다른 탭의 동종 행에서 가져온다
            // (AddDropdownRow/CloneRow가 Normalize를 돌리므로 배치 차이는 무해).
            var dropdownRow = FindDeep(settingPanel, "IconFade") ?? throw new Exception("IconFade 행 없음");
            var inputRow = FindDeep(settingPanel, "ServerPort") ?? throw new Exception("ServerPort 행 없음");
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
            AddButtonRow(card, "CharacterButtons", ButtonFontSize, true, ("ImportButton", "가져오기"), ("DeleteButton", "삭제"));
            AddButtonRow(card, "CharacterButtons2", ButtonFontSize, true, ("OpenFolderButton", "폴더 열기"), ("MappingButton", "매핑 편집"));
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
                AddEmotionImageRow(emoCard, "Slot_" + slot, OpenMascotAI.Characters.EmotionImageSlots.RawLabel(slot));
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
            foreach (var body in new[] { "ToolBar", "ChatScroll", "AllDeleteAlert" })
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
            // 창 세로 배치는 루트 VLG가 제어한다(아래 "하단 액션 행" 참고) — Body는 남는 높이를 전부 받는 유연 항목.
            // 고정 앵커 오프셋으로 두면 하단 안내가 줄바꿈으로 길어질 때(창 폭 축소·라벨 교체) 본문 위로 넘친다(2026-09-09 실측).
            var bodyRt = (RectTransform)bodyGo.transform;
            var bodyLe = bodyGo.GetComponent<LayoutElement>() ?? bodyGo.AddComponent<LayoutElement>();
            bodyLe.minHeight = 160f; bodyLe.preferredHeight = 0f; bodyLe.flexibleHeight = 1f;   // preferred 0 = Image(ILayoutElement, 우선순위 0)의 스프라이트 높이를 덮는다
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
            // 모션 일괄 선택(스펙 2026-09-09 모션 체크리스트 §5-1) — 옛 MotionSourceCard(드롭다운) 자리. 정책이 아니라 체크 상태를 한 번에 바꾸는 버튼.
            var presetCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "MotionPresetCard", "모션 일괄 선택"));
            AddHintRow(presetCard, "PresetHint", "체크된 모션만 재생됩니다. [캐릭터]는 캐릭터 폴더에 있던 모션, [자동 생성]은 만들기로 만든 모션, [내장]은 앱에 들어 있는 3D 기본 세트입니다. 아래 버튼은 대기·터치·반응·파츠 그룹의 체크 상태를 한 번에 바꿉니다.");
            AddButtonRow(presetCard, "PresetActions", 0f, true, ("PresetAuthor", "캐릭터 모션 우선"), ("PresetProgram", "기본 모션만"), ("PresetAll", "모두 켜기"));
            var idleCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "IdleCard", "대기 모션")); AddEmptyHint(idleCard); AddListContainer(idleCard, "IdleList");
            var touchCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "TouchCard", "터치 모션")); AddEmptyHint(touchCard); AddListContainer(touchCard, "TouchList");
            var reactCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "ReactCard", "반응 모션")); AddEmptyHint(reactCard); AddListContainer(reactCard, "ReactList");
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
            // 버튼 바로 위 안내(ActionsHint)가 같은 설명을 상시 보여준다.
            //
            // 세로 배치(2026-09-09 근본 수리): 창 루트 VLG(childControlHeight) → Body(flexible 1) / ActionsHint(TMP preferred) / Actions(HLG preferred 40).
            // 이전엔 안내가 고정 34px(두 줄)·Overflow였고 Body 바닥도 고정 오프셋(100)이라, 창을 MinSize(640) 쪽으로 좁히거나
            // 컨트롤러가 더 긴 문구(만든 표정·모션 삭제)로 바꾸면 3~4줄로 늘어난 안내가 본문의 "그룹 추가" 버튼 위로 넘쳤다.
            // 안내 높이는 TMP가 폭에 맞춰 ILayoutElement로 보고하고(가로 패스 뒤 세로 패스), Body는 남는 높이를 받는다.
            // 크롬 부품(제목줄·배경·그림자·외곽선·리사이즈 그립)은 ignoreLayout으로 제외해 기존 앵커를 유지한다.
            var hint = NewText("ActionsHint", win.transform,
                "표정·모션 만들기: 이 모델의 파라미터로 표정·모션을 새로 만들어 빈 칸에 연결합니다(원작자 파일은 건드리지 않음).\n" +
                "폴더 파일로 자동 배정: 폴더에 있는 표정·모션 파일을 이름 기준으로 다시 배정합니다(현재 연결 초기화).",
                ButtonFontSize, UiTheme.TextSecondary);
            hint.textWrappingMode = TextWrappingModes.Normal; hint.overflowMode = TextOverflowModes.Overflow; hint.alignment = TextAlignmentOptions.BottomLeft; hint.raycastTarget = false;
            var actions = NewUi("Actions", win.transform);   // ActionsHint 다음 형제 — VLG는 형제 순서대로 위→아래
            var hlg = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(0, 0, 4, 4);   // 버튼 32 + 위아래 4 = 행 40(이전 고정 높이와 동일)
            hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleRight; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            var actionsLe = actions.gameObject.AddComponent<LayoutElement>(); actionsLe.flexibleHeight = 0f;   // 남는 높이는 Body만 받는다(버튼 쪽 flexible 누출 방어)
            // 폭은 라벨을 따른다 — 컨트롤러가 라벨을 "만든 표정·모션 삭제"/"표정·모션 만들기 (2D 전용)"으로 바꾸므로
            // 베이크 시점 라벨 길이로 굳힌 preferredWidth(163)는 긴 라벨을 말줄임으로 자른다.
            FitButtonToLabel(NewButton("GenerateButton", actions, "표정·모션 만들기"));
            FitButtonToLabel(NewButton("RescanButton", actions, "목록 새로고침"));
            FitButtonToLabel(NewButton("AutoMapButton", actions, "폴더 파일로 자동 배정"));
            var winVlg = win.GetComponent<VerticalLayoutGroup>() ?? win.AddComponent<VerticalLayoutGroup>();
            winVlg.padding = new RectOffset(12, 12, 52, 16);   // 좌우 12·제목줄 아래 52·바닥 16(이전 앵커 오프셋과 동일)
            winVlg.spacing = 6f; winVlg.childAlignment = TextAnchor.UpperCenter;
            winVlg.childControlWidth = true; winVlg.childControlHeight = true; winVlg.childForceExpandWidth = true; winVlg.childForceExpandHeight = false;
            foreach (var child in Children(win.transform))
            {
                if (child == bodyRt || child == hint.transform || child == actions) continue;
                var le = child.GetComponent<LayoutElement>() ?? child.gameObject.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
            }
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
        /// <summary>"루트/경로" 형식으로 활성 씬에서 Transform을 찾는다. 루트는 비활성이어도 잡는다(SceneRoots 폴백). 없으면 예외.</summary>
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
        /// <summary>활성 씬의 루트 오브젝트들.</summary>
        static IEnumerable<GameObject> SceneRoots() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        /// <summary>직계 자식 열거(지연). 순회 중 자식을 지우려면 ToList()로 먼저 고정할 것.</summary>
        static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }
        /// <summary>parent 직계에 같은 이름의 자식이 있으면 즉시 파괴(멱등 재베이크용).</summary>
        static void DestroyIfExists(Transform parent, string name) { var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject); }

        /// <summary>root 아래 전체(비활성 포함)에서 이름이 정확히 일치하는 첫 Transform을 찾는다 — Transform.Find와
        /// 달리 직계 자식 경로가 아니라 임의 깊이에 있는 다른 탭의 행 템플릿을 찾을 때 쓴다(Task 11: 사용자 설정 카드 삭제 후
        /// 드롭다운/입력 행 템플릿을 다른 탭에서 빌려올 때).</summary>
        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>씬 루트부터의 전체 경로 문자열(로그·예외 메시지용).</summary>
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

        /// <summary>프리팹 인스턴스의 일부면 변경을 오버라이드로 기록한다 — 없으면 씬 저장 시 프리팹 값으로 되돌아간다(베이크 함정 #2).</summary>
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

        /// <summary>root 기준 상대 경로("A/B/C"). t == root면 빈 문자열. Transform.Find에 그대로 넣을 수 있다.</summary>
        internal static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
            parts.Reverse(); return string.Join("/", parts);
        }

        /// <summary>앵커·피벗·오프셋·스케일·회전을 통째로 복사(루트 rect용 — CopyPopupSkin은 루트 rect를 건너뛴다).</summary>
        static void CopyRect(RectTransform src, RectTransform dst)
        {
            dst.anchorMin = src.anchorMin; dst.anchorMax = src.anchorMax; dst.pivot = src.pivot;
            dst.offsetMin = src.offsetMin; dst.offsetMax = src.offsetMax;
            dst.localScale = src.localScale; dst.localRotation = src.localRotation;
        }

        /// <summary>설정 카드를 복제해 CardHeader만 남기고 자식을 비운 뒤 헤더 문구를 바꾼다(빈 카드 껍데기). 프리팹 인스턴스면 언팩.</summary>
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

        /// <summary>설정 행을 복제해 이름·라벨을 바꾸고 씬 배선(영속 이벤트)을 전부 지운 뒤 행 높이(RowH)를 LayoutElement로 고정한다.</summary>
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
    }
}
