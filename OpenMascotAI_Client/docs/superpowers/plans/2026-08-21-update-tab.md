# 설정창 '업데이트' 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설정창에 '업데이트' 탭(현재/최신 버전·최신 확인·시작 시 확인 토글·지금 업데이트)을 추가하고, [지금 업데이트]가 `pendingTag`를 남기고 재시작하면 인트로가 묻지 않고 바로 내려받아 적용하게 한다.

**Architecture:** 순수 판정(`UpdateTabModel`, `UpdateFlowModel.ShouldAutoProceed`)은 엔진 비의존 asmdef `OpenMascotAI.Intro`에 두고 테스트한다. 씬 변경은 1회성 에디터 베이커 `UpdateTabBaker`(Nav 버튼·마커·페이지·직렬화 목록 등록, 멱등·SelfCheck)로 하고, 런타임 배선은 `UpdateTabController` + `UiRuntimeBootstrap.WireUpdateTab`(기존 탭 배선 패턴)으로 한다. 인트로 `RunUpdateCheck`에 `pendingTag` 분기를 더한다.

**Tech Stack:** Unity 6000.3.5f2 · C# · uGUI/TMP · NUnit EditMode · Unity batchmode(`-executeMethod`)

**스펙:** `docs/superpowers/specs/2026-08-21-update-tab-design.md` · 선행 구현: `docs/superpowers/plans/2026-08-21-github-release-auto-update.md`

---

## 실행 규칙 (공통)

- 테스트(Unity 에디터는 닫아 둔다, `-quit` 금지):
```powershell
$U = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$P = "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client"
& $U -batchmode -projectPath $P -runTests -testPlatform EditMode -testFilter "<필터>" -testResults "$env:TEMP\ut-N.xml" -logFile "$env:TEMP\ut-N.log"
Select-String -Path "$env:TEMP\ut-N.xml" -Pattern '<test-run ' | % { $_.Line }
Select-String -Path "$env:TEMP\ut-N.log" -Pattern 'error CS' | Select-Object -First 5
```
- 베이커 실행(Task 3): `& $U -batchmode -quit -projectPath $P -executeMethod OpenMascotAI.EditorTools.UpdateTabBaker.Bake -logFile "$env:TEMP\ut-bake.log"` → 로그에 `[UpdateTabBaker] OK` 와 `error`/`Exception` 0건.
- 새 `.cs`는 `.meta`와 함께 커밋. 커밋 메시지 끝 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 경로 약어 `SRC = OpenMascotAI_Client/Assets/Scripts/OpenMascotAI`, `TEST = OpenMascotAI_Client/Assets/Tests/EditMode`.
- ⚠ **`TabsEnum.Update`를 추가한 커밋에는 베이크된 씬이 반드시 함께 들어가야 한다** — `UiRuntimeBootstrap.WireNavRail`이 `buttons.Count != TabCount`면 모든 탭 전환을 꺼 버린다(Task 3에서 enum·베이커·씬을 한 커밋으로).

## 파일 구조

| 파일 | 책임 |
|---|---|
| `SRC/Settings/AppSettings.cs` (수정) | `UpdateSettings.pendingTag` |
| `SRC/Settings/SettingsService.cs` (수정) | `update` 필드 단위 이월 |
| `SRC/Intro/Model/UpdateFlowModel.cs` (수정) | `ShouldAutoProceed` |
| `SRC/Intro/Model/UpdateTabModel.cs` (신규) | 탭 문구·버튼 활성 판정(순수) |
| `SRC/Status/UISettingEnums.cs` (수정) | `TabsEnum.Update = 10`, `TogglesEnum.IsUpdateCheckOnStartup = 13` |
| `SRC/Editor/UpdateTabBaker.cs` (신규) | 씬 베이크(1회 메뉴) |
| `SRC/Editor/ControlSkinOriginals.cs` (수정) | `Nav_업데이트` 고스트 ColorBlock 등록 |
| `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` (베이크 결과) | Nav 버튼·페이지·목록 |
| `SRC/GUI/SettingsUi/UpdateTabController.cs` (신규) | 버전 표시·조회·재시작 |
| `SRC/GUI/SettingsUi/SettingsBindingInstaller.cs` (수정) | 토글 ↔ `update.checkOnStartup` |
| `SRC/GUI/UiRuntimeBootstrap.cs` (수정) | `WireUpdateTab`, 트레이 `OpenUpdate` |
| `SRC/Layout/TrayMenuModel.cs` (수정) | '업데이트' 항목 |
| `SRC/Intro/IntroFlowController.cs` (수정) | `pendingTag` 분기 |
| 테스트: `TEST/Settings/{AppSettings,SettingsService}Tests.cs`, `TEST/Intro/{UpdateFlowModel,UpdateTabModel}Tests.cs`, `TEST/Layout/TrayMenuModelTests.cs` | |

---

### Task 1: 설정 — `pendingTag` + 필드 단위 이월

**Files:** Modify `SRC/Settings/AppSettings.cs`, `SRC/Settings/SettingsService.cs`; Test `TEST/Settings/AppSettingsTests.cs`, `TEST/Settings/SettingsServiceTests.cs`

- [ ] **Step 1: 테스트**

`AppSettingsTests.cs` — 기존 `Update_Defaults_CheckOn_NothingSkipped_NoOverride`에 한 줄 추가:
```csharp
            Assert.AreEqual("", s.update.pendingTag);
```
`SettingsServiceTests.cs` `CarryOverExternalFields_PreservesExternalWriters_KeepsDraftEdits` — "설정창 편집(Draft만)" 블록에 `draft.update.checkOnStartup = false;`, "설정창 밖 기록(Current만)" 블록에 `cur.update.pendingTag = "v9.9.9";`, 단언에:
```csharp
            Assert.AreEqual("v9.9.9", draft.update.pendingTag, "pendingTag는 탭이 Current에 직접 기록 — 이월");
            Assert.IsFalse(draft.update.checkOnStartup, "checkOnStartup은 설정창 토글이 Draft를 편집 — Draft 값 유지");
```

- [ ] **Step 2: 실패 확인** — `-testFilter "OpenMascotAI.Settings.Tests"` → `error CS1061`(pendingTag 없음).

- [ ] **Step 3: 구현**

`AppSettings.cs` `UpdateSettings`에 추가:
```csharp
        /// <summary>설정창 '업데이트' 탭의 [지금 업데이트]가 남기는 태그 — 재시작 뒤 인트로가 묻지 않고 바로 내려받는다. 인트로가 소비 즉시 비운다.</summary>
        public string pendingTag = "";
```
`SettingsService.CarryOverExternalFields` — `draft.update = cur.update;` 줄(주석 포함)을 교체:
```csharp
            // update: 인트로·업데이트 탭이 Current에 직접 쓰는 필드만 이월. checkOnStartup은 설정창 토글이 Draft를 편집하므로 Draft 값 유지.
            draft.update.skippedVersion  = cur.update.skippedVersion;
            draft.update.pendingTag      = cur.update.pendingTag;
            draft.update.feedUrlOverride = cur.update.feedUrlOverride;
```

- [ ] **Step 4: 통과** — `-testFilter "OpenMascotAI.Settings.Tests"` → `failed="0"`.
- [ ] **Step 5: 커밋** — `feat(client): settings.update.pendingTag + update 섹션 필드 단위 이월 (업데이트 탭 1/7)`

---

### Task 2: 순수 판정 — `ShouldAutoProceed` · `UpdateTabModel`

**Files:** Modify `SRC/Intro/Model/UpdateFlowModel.cs`; Create `SRC/Intro/Model/UpdateTabModel.cs`; Test `TEST/Intro/UpdateFlowModelTests.cs`, `TEST/Intro/UpdateTabModelTests.cs`

- [ ] **Step 1: 테스트**

`UpdateFlowModelTests.cs`에 추가:
```csharp
        [Test] public void ShouldAutoProceed_WhenLatestEqualsPending_AndNewer()
            => Assert.IsTrue(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.6", "1.2.5"));
        [Test] public void ShouldAutoProceed_False_WhenLatestMovedOn()
            => Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.7", "1.2.5"));
        [Test] public void ShouldAutoProceed_False_WhenAlreadyCurrent()
            => Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.6", "1.2.6"));
        [Test] public void ShouldAutoProceed_False_WhenPendingEmptyOrGarbage()
        {
            Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("", "v1.2.6", "1.2.5"));
            Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("nightly", "v1.2.6", "1.2.5"));
        }
```
`TEST/Intro/UpdateTabModelTests.cs`(신규):
```csharp
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdateTabModelTests
    {
        [Test] public void Evaluate_Newer_OffersUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "v1.2.6", null);
            Assert.AreEqual("v1.2.6 사용 가능", v.LatestText);
            Assert.IsTrue(v.CanUpdate);
        }
        [Test] public void Evaluate_SameOrOlder_IsUpToDate()
        {
            Assert.AreEqual("최신 버전입니다", UpdateTabModel.Evaluate("1.2.6", "v1.2.6", null).LatestText);
            Assert.IsFalse(UpdateTabModel.Evaluate("1.2.6", "v1.2.5", null).CanUpdate);
        }
        [Test] public void Evaluate_Error_ShowsFailure_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 0 Cannot connect");
            StringAssert.StartsWith("확인 실패", v.LatestText);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_UnparseableTag_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "nightly", null);
            Assert.IsFalse(v.CanUpdate);
            StringAssert.Contains("nightly", v.LatestText);
        }
        [Test] public void Constants()
        {
            Assert.AreEqual("—", UpdateTabModel.IdleText);
            Assert.AreEqual("확인 중…", UpdateTabModel.CheckingText);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — `-testFilter "OpenMascotAI.Intro.Tests"` → `error CS0117`/`CS0246`.

- [ ] **Step 3: 구현**

`UpdateFlowModel.cs`에 추가:
```csharp
        /// <summary>설정창 [지금 업데이트]가 남긴 pendingTag — 재시작 뒤 인트로가 묻지 않고 바로 내려받을지.
        /// 최신이 그 사이 더 올라갔거나 현재와 같으면 false(일반 흐름으로).</summary>
        public static bool ShouldAutoProceed(string pendingTag, string latestTag, string currentVersion)
        {
            if (!SemVer.TryParse(pendingTag, out var pending) || !SemVer.TryParse(latestTag, out var latest) ||
                !SemVer.TryParse(currentVersion, out var current)) return false;
            return latest.Equals(pending) && latest > current;
        }
```
`SRC/Intro/Model/UpdateTabModel.cs`:
```csharp
namespace OpenMascotAI.Intro
{
    /// <summary>설정창 '업데이트' 탭의 표시 상태 — 순수 판정. 네트워크·UI는 UpdateTabController.</summary>
    public readonly struct UpdateTabView
    {
        public readonly string LatestText;
        public readonly bool CanUpdate;
        public UpdateTabView(string latestText, bool canUpdate) { LatestText = latestText; CanUpdate = canUpdate; }
    }

    public static class UpdateTabModel
    {
        public const string IdleText = "—";
        public const string CheckingText = "확인 중…";

        /// <summary>조회 결과 → '최신 버전' 라벨 문구와 [지금 업데이트] 활성 여부.</summary>
        public static UpdateTabView Evaluate(string currentVersion, string latestTag, string error)
        {
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(latestTag))
                return new UpdateTabView("확인 실패 — " + Short(error ?? "응답 없음"), false);
            if (!SemVer.TryParse(latestTag, out var latest))
                return new UpdateTabView($"알 수 없는 버전 형식: {latestTag}", false);
            if (!SemVer.TryParse(currentVersion, out var current) || !(latest > current))
                return new UpdateTabView("최신 버전입니다", false);
            return new UpdateTabView($"{UpdateFlowModel.Display(latestTag)} 사용 가능", true);
        }

        static string Short(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "…";
    }
}
```

- [ ] **Step 4: 통과** — `-testFilter "OpenMascotAI.Intro.Tests"` → `failed="0"`.
- [ ] **Step 5: 커밋** — `feat(client): UpdateFlowModel.ShouldAutoProceed · UpdateTabModel (업데이트 탭 2/7)`

---

### Task 3: 씬 베이크 — enum + `UpdateTabBaker` + ControlSkinOriginals + MainScene (한 커밋)

**Files:** Modify `SRC/Status/UISettingEnums.cs`, `SRC/Editor/ControlSkinOriginals.cs`; Create `SRC/Editor/UpdateTabBaker.cs`; Result `OpenMascotAI_Client/Assets/Scenes/MainScene.unity`

- [ ] **Step 1: enum**

`UISettingEnums.cs` `TabsEnum` — `Reset = 9,` 뒤에:
```csharp
            [Tooltip("업데이트 탭 — 현재/최신 버전, 시작 시 확인 토글, 지금 업데이트")]
            Update = 10,
```
`TogglesEnum` — 마지막 `IsCaptureVisible = 12,` 뒤에:
```csharp
            [Tooltip("시작할 때 업데이트 확인 (업데이트 탭)")]
            IsUpdateCheckOnStartup = 13,
```

- [ ] **Step 2: ControlSkinOriginals** — `Blocks` 사전에서 `["SettingPanel/NavRail/NavButtons/Nav_About me"] = …` 줄 바로 아래에 같은 값으로 한 줄 추가(키만 다름):
```csharp
            ["SettingPanel/NavRail/NavButtons/Nav_업데이트"] = new ColorBlock { normalColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), highlightedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0600f), pressedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.1200f), selectedColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), disabledColor = new Color(1.0000f, 1.0000f, 1.0000f, 0.0000f), colorMultiplier = 1.00f, fadeDuration = 0.1f },
```
(이게 없으면 나중에 `Bake Control Skin`을 다시 돌릴 때 Nav 버튼이 불투명 표준 스킨으로 덮인다.)

- [ ] **Step 3: 베이커 작성** — `SRC/Editor/UpdateTabBaker.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '업데이트' 탭 베이크(1회, 멱등). MainScene의 SettingPanel에
    ///  - NavRail/NavButtons/Nav_업데이트 (Nav_초기화 복제, 마지막),  NavRailSelection.Markers[10]
    ///  - ContentArea/Update (Reset 페이지 복제 → 행 5개: 현재 버전 / 최신 버전 / 최신 확인 / 시작 시 확인 토글 / 지금 업데이트)
    ///  - PanelManager.tabs[10] · SettingController.tabButtons[10] · ToggleManager.toggles[13] 등록
    /// 을 만들고 SelfCheck 뒤 씬을 저장한다. onClick/onValueChanged 배선은 전부 런타임(UiRuntimeBootstrap) — 5차 베이크 원칙.
    /// 스킨 정규화(ControlSkinBaker.NormalizeTree)는 돌리지 않는다 — 복제 원본의 비주얼을 그대로 물려받는다.
    /// </summary>
    public static class UpdateTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string NavName = "Nav_업데이트";
        public const string PageName = "Update";
        public const string ToggleName = "IsUpdateCheckOnStartup";
        public const string CurrentRow = "CurrentVersionRow", LatestRow = "LatestVersionRow", CheckRow = "CheckRow", UpdateNowRow = "UpdateNowRow";
        public const string CheckButtonName = "CheckButton", UpdateNowButtonName = "UpdateNowButton", ValueName = "Value";
        const int TabIndex = 10;      // UISettingEnums.TabsEnum.Update
        const int ToggleIndex = 13;   // UISettingEnums.TogglesEnum.IsUpdateCheckOnStartup

        [MenuItem("Tools/OpenMascotAI/Bake Update Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");

            // 멱등 — 재실행 시 기존 산출물 제거
            DestroyIfExists(navButtons, NavName);
            DestroyIfExists(contentArea, PageName);

            // 1) Nav 버튼 — Nav_초기화 복제
            var navSrc = navButtons.Find("Nav_초기화") ?? throw new Exception("Nav_초기화 없음(복제 원본)");
            var nav = Object.Instantiate(navSrc.gameObject, navButtons);
            nav.name = NavName; nav.transform.SetAsLastSibling();
            UnpackIfInstance(nav);
            SetText(nav.transform.Find("Label"), "업데이트");
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            ClearPersistentCallsInTree(nav.transform);
            ((RectTransform)navButtons).sizeDelta = new Vector2(-16f, 496f);   // 11 × 40 + 10 × 4 = 480 (+여유)

            // 2) 페이지 — Reset 복제 후 카드 내용 재구성
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName; page.transform.SetAsLastSibling(); page.SetActive(false);
            UnpackIfInstance(page);
            var card = page.transform.Find("Viewport/Content/Card") ?? throw new Exception("Update/Viewport/Content/Card 없음");
            SetText(card.Find("CardHeader"), "업데이트");
            var rowTemplate = card.Find("ResetRow") ?? throw new Exception("Card/ResetRow 없음(행 템플릿)");

            var curRow = CloneRow(rowTemplate, card, CurrentRow, "현재 버전");
            ReplaceButtonWithValue(curRow, UpdateTabModelIdle());
            var latRow = CloneRow(rowTemplate, card, LatestRow, "최신 버전");
            ReplaceButtonWithValue(latRow, UpdateTabModelIdle());
            var chkRow = CloneRow(rowTemplate, card, CheckRow, "GitHub에서 최신 릴리스를 조회합니다");
            RenameButton(chkRow, CheckButtonName, "최신 버전 확인", UiTheme.TextPrimary, interactable: true);
            var toggleRow = CloneToggleRow(settingPanel, card, ToggleName, "시작할 때 업데이트 확인");
            var updRow = CloneRow(rowTemplate, card, UpdateNowRow, "내려받아 적용하고 다시 시작합니다");
            RenameButton(updRow, UpdateNowButtonName, "지금 업데이트", UiTheme.Accent, interactable: false);
            Object.DestroyImmediate(rowTemplate.gameObject);   // 복제 페이지 안의 원본 ResetRow 제거

            // 3) 직렬화 목록 등록
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var markers = selection.Markers.ToList();
            while (markers.Count < TabIndex + 1) markers.Add(null);
            markers[TabIndex] = selected;
            selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);

            var pm = FindComponent<PanelManager>("PanelManager");
            SetListElement(pm, "tabs", TabIndex, page);
            var sc = FindComponent<SettingController>("SettingController");
            SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());
            var tm = FindComponent<ToggleManager>("ToggleManager");
            SetListElement(tm, "toggles", ToggleIndex, toggleRow.GetComponent<Toggle>());

            // 4) 검증 → 저장
            SelfCheck(navButtons, contentArea, nav, page, toggleRow, selection, pm, sc, tm);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[UpdateTabBaker] OK — " + PathOf(nav.transform) + " / " + PathOf(page.transform));
        }

        // ── 조립 ────────────────────────────────────────────────────────────────
        static string UpdateTabModelIdle() => "—";   // UpdateTabModel.IdleText와 같은 값(에디터 asmdef에서 Intro 참조를 늘리지 않기 위해 리터럴)

        /// <summary>ResetRow(라벨 좌 + 버튼 우) 복제. 라벨 교체, 서브트리 영속 콜 제거, 행 높이 50.</summary>
        static RectTransform CloneRow(Transform template, Transform parent, string name, string label)
        {
            var go = Object.Instantiate(template.gameObject, parent);
            go.name = name; go.SetActive(true);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(0f, 50f);
            SetText(rt.Find("Label"), label);
            ClearPersistentCallsInTree(rt);
            return rt;
        }

        /// <summary>행의 버튼(ResetButton)을 오른쪽 정렬 값 라벨(TMP)로 바꾼다.</summary>
        static void ReplaceButtonWithValue(RectTransform row, string initial)
        {
            var btn = row.Find("ResetButton") ?? throw new Exception(row.name + ": ResetButton 없음");
            var labelTmp = row.Find("Label").GetComponent<TMP_Text>();
            Object.DestroyImmediate(btn.gameObject);
            var go = new GameObject(ValueName, typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(row, false);
            rt.anchorMin = new Vector2(1f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-16f, 0f); rt.sizeDelta = new Vector2(340f, 34f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = labelTmp.font; tmp.fontSize = 22f; tmp.color = UiTheme.TextPrimary; tmp.text = initial;
            tmp.alignment = TextAlignmentOptions.MidlineRight; tmp.textWrappingMode = TextWrappingModes.NoWrap; tmp.raycastTarget = false;
        }

        /// <summary>행의 버튼 이름·문구·색·활성 상태 변경.</summary>
        static void RenameButton(RectTransform row, string name, string label, Color labelColor, bool interactable)
        {
            var btn = row.Find("ResetButton") ?? throw new Exception(row.name + ": ResetButton 없음");
            btn.name = name;
            var b = btn.GetComponent<Button>(); b.interactable = interactable;
            var tmp = btn.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(name + ": 라벨 TMP 없음");
            tmp.text = label; tmp.color = labelColor;
            ((RectTransform)btn).sizeDelta = new Vector2(Mathf.Max(160f, label.Length * 14f + 40f), 34f);
        }

        /// <summary>IsCaptureVisible 토글 행을 통째 복제(스위치 비주얼 포함). ToggleSwitchVisual 참조는 Instantiate가 서브트리 안으로 재매핑한다 — SelfCheck에서 확인.</summary>
        static RectTransform CloneToggleRow(Transform settingPanel, Transform parent, string name, string label)
        {
            var src = FindByName(settingPanel, "IsCaptureVisible") ?? throw new Exception("IsCaptureVisible 토글 행 없음(복제 원본)");
            var go = Object.Instantiate(src.gameObject, parent);
            go.name = name; go.SetActive(true);
            UnpackIfInstance(go);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 50f);
            SetText(rt.Find("Text (TMP)"), label);
            ClearPersistentCallsInTree(rt);
            return rt;
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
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
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T FindComponent<T>(string label) where T : Component =>
            Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) ?? throw new Exception(label + " 없음");
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }
        /// <summary>서브트리의 Button.onClick / Toggle.onValueChanged 영속 콜 제거 — 배선은 런타임 전용.</summary>
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true)) ClearCalls(b, "m_OnClick");
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) ClearCalls(t, "onValueChanged");
        }
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static int ListSize(Component target, string listField) => new SerializedObject(target).FindProperty(listField).arraySize;
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page, RectTransform toggleRow,
            NavRailSelection selection, PanelManager pm, SettingController sc, ToggleManager tm)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(navButtons.childCount == TabIndex + 1, $"NavButtons 자식 {navButtons.childCount}개 (기대 {TabIndex + 1})");
            Must(navButtons.GetChild(TabIndex).name == NavName, "Nav_업데이트가 마지막이 아님");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(contentArea.childCount == TabIndex + 1 && contentArea.GetChild(TabIndex).name == PageName, "ContentArea/Update가 마지막 페이지가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성이어야 함");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.viewport != null && sr.content.IsChildOf(page.transform) && sr.viewport.IsChildOf(page.transform), "ScrollRect 참조가 복제 페이지 안을 가리키지 않음");
            var card = page.transform.Find("Viewport/Content/Card");
            foreach (var n in new[] { CurrentRow, LatestRow, CheckRow, ToggleName, UpdateNowRow }) Must(card.Find(n) != null, "행 없음: " + n);
            Must(card.Find("ResetRow") == null, "템플릿 ResetRow가 남아 있음");
            Must(card.Find(CurrentRow + "/" + ValueName)?.GetComponent<TMP_Text>() != null, "CurrentVersionRow/Value 없음");
            Must(card.Find(CheckRow + "/" + CheckButtonName)?.GetComponent<Button>() != null, "CheckButton 없음");
            Must(card.Find(UpdateNowRow + "/" + UpdateNowButtonName)?.GetComponent<Button>()?.interactable == false, "UpdateNowButton은 기본 비활성");
            var tv = toggleRow.GetComponent<ToggleSwitchVisual>();
            Must(tv != null, "토글 행에 ToggleSwitchVisual 없음");
            var tso = new SerializedObject(tv);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = tso.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(toggleRow), "ToggleSwitchVisual." + f + " 참조가 복제 행 밖을 가리킴");
            }
            foreach (var b in page.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onClick 잔존: " + b.name);
            Must(selection.Markers.Length == TabIndex + 1 && selection.Markers[TabIndex] == nav.transform.Find("Selected").gameObject, "NavRailSelection.Markers[10] 불일치");
            Must(ListSize(pm, "tabs") == TabIndex + 1, "PanelManager.tabs 길이 != 11");
            Must(ListSize(sc, "tabButtons") == TabIndex + 1, "SettingController.tabButtons 길이 != 11");
            Must(ListSize(tm, "toggles") == ToggleIndex + 1, "ToggleManager.toggles 길이 != 14");
        }
    }
}
```
(`ToggleSwitchVisual`의 필드 `_toggle/_track/_knob`은 `SRC/GUI/ToggleSwitchVisual.cs`에 private [SerializeField]로 있다 — SerializedObject로 읽는다. `TextWrappingModes`/`textWrappingMode`가 이 TMP 버전에 없으면 `tmp.enableWordWrapping = false;`로 대체.)

- [ ] **Step 4: 베이크 실행**

```powershell
& $U -batchmode -quit -projectPath $P -executeMethod OpenMascotAI.EditorTools.UpdateTabBaker.Bake -logFile "$env:TEMP\ut-bake.log"
Select-String -Path "$env:TEMP\ut-bake.log" -Pattern 'UpdateTabBaker|SelfCheck|Exception|error CS' | Select-Object -First 20
git -C C:\Users\USERNAME\Documents\GitHub\OpenMascotAI status --short
```
Expected: `[UpdateTabBaker] OK — …/NavButtons/Nav_업데이트 / …/ContentArea/Update`, 예외 0, `MainScene.unity` 수정됨. 실패하면 로그의 `SelfCheck 실패:` 문구대로 베이커를 고치고 다시 실행(멱등).

- [ ] **Step 5: 컴파일·기존 테스트** — `-testFilter "OpenMascotAI.Layout.Tests"` → `failed="0"`, `error CS` 0.
- [ ] **Step 6: 커밋(한 번에)** — `UISettingEnums.cs` + `ControlSkinOriginals.cs` + `UpdateTabBaker.cs(+meta)` + `MainScene.unity`:
  `feat(client): 설정창 '업데이트' 탭 베이크 — Nav_업데이트·페이지(행 5)·목록 등록 + TabsEnum.Update/TogglesEnum.IsUpdateCheckOnStartup (업데이트 탭 3/7)`

---

### Task 4: 런타임 — `UpdateTabController` + 배선 + 토글 바인딩 + 트레이

**Files:** Create `SRC/GUI/SettingsUi/UpdateTabController.cs`; Modify `SRC/GUI/UiRuntimeBootstrap.cs`, `SRC/GUI/SettingsUi/SettingsBindingInstaller.cs`, `SRC/Layout/TrayMenuModel.cs`; Test `TEST/Layout/TrayMenuModelTests.cs`

- [ ] **Step 1: 트레이 테스트 먼저** — `TrayMenuModelTests.DummyActions()`에 `OpenUpdate = () => { },` 추가; `Build_MatchesSpecOrderAndKinds` 기대 배열의 `"설정 초기화",` 뒤에 `"업데이트",` 추가(즉 `"잠금", "가이드", "About me", "비밀번호 관리", "설정 초기화", "업데이트", "---",`). `WhenLocked_OnlyRestartAndQuitStayEnabled`는 그대로(업데이트도 잠금 중 비활성).
- [ ] **Step 2: 실패 확인** — `-testFilter "OpenMascotAI.Layout.Tests.TrayMenuModelTests"` → `error CS0117`(OpenUpdate 없음).
- [ ] **Step 3: TrayMenuModel** — `TrayMenuActions`에 `OpenUpdate` 추가(`ResetSettings` 옆), `Build` 테이블에서 `Act("설정 초기화", a.ResetSettings),` 다음 줄에 `Act("업데이트", a.OpenUpdate),`.
- [ ] **Step 4: UpdateTabController** — `SRC/GUI/SettingsUi/UpdateTabController.cs`:
```csharp
using System;
using System.Collections;
using OpenMascotAI.Intro;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정창 '업데이트' 탭 — 현재/최신 버전 표시, [최신 버전 확인](GitHub 조회), [지금 업데이트](pendingTag 저장 후 재시작).
    /// 문구·활성 판정은 UpdateTabModel(순수). 토글은 SettingsBindingInstaller가 따로 묶는다.</summary>
    public sealed class UpdateTabController : MonoBehaviour
    {
        TMP_Text _current, _latest;
        Button _check, _updateNow;
        Action _restart;
        ReleaseInfo _info;
        Coroutine _fetch;

        /// <param name="page">SettingPanel/ContentArea/Update</param>
        /// <param name="restart">기존 재시작 액션(TrayMenuActions.Restart — 이중 실행 가드·에디터 분기 포함)</param>
        public void Bind(Transform page, Action restart)
        {
            _restart = restart;
            var card = page.Find("Viewport/Content/Card");
            _current = card.Find("CurrentVersionRow/Value").GetComponent<TMP_Text>();
            _latest = card.Find("LatestVersionRow/Value").GetComponent<TMP_Text>();
            _check = card.Find("CheckRow/CheckButton").GetComponent<Button>();
            _updateNow = card.Find("UpdateNowRow/UpdateNowButton").GetComponent<Button>();

            _current.text = UpdateFlowModel.Display(Application.version);
            _latest.text = UpdateTabModel.IdleText;
            _updateNow.interactable = false;
            _check.onClick.AddListener(OnCheck);
            _updateNow.onClick.AddListener(OnUpdateNow);
        }

        void OnCheck()
        {
            if (_fetch != null) return;
            _fetch = StartCoroutine(Fetch());
        }

        IEnumerator Fetch()
        {
            _check.interactable = false;
            _latest.text = UpdateTabModel.CheckingText;
            _updateNow.interactable = false;
            var u = S.Current.update;
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            _info = info;
            var view = UpdateTabModel.Evaluate(Application.version, info?.Tag, err);
            _latest.text = view.LatestText;
            _updateNow.interactable = view.CanUpdate;
            _check.interactable = true;
            _fetch = null;
        }

        void OnUpdateNow()
        {
            if (_info == null) return;
            var u = S.Current.update;
            u.pendingTag = _info.Tag;     // 인트로가 묻지 않고 바로 내려받도록
            u.skippedVersion = "";        // '나중에'로 건너뛴 기록도 해제
            if (!S.Save()) { _latest.text = "설정 저장 실패 — 다시 시도해 주세요"; return; }
            _restart?.Invoke();
        }
    }
}
```
- [ ] **Step 5: SettingsBindingInstaller** — `IsCaptureVisible` AddToggle 줄 뒤에:
```csharp
            AddToggle(Pick(tg, (int)UISettingEnums.TogglesEnum.IsUpdateCheckOnStartup, "IsUpdateCheckOnStartup"),
                () => S.update.checkOnStartup, v => S.update.checkOnStartup = v);
```
- [ ] **Step 6: UiRuntimeBootstrap** — (a) `InstallTray`의 actions에 `OpenUpdate = () => OpenTab(settingCtrl, unlocked, UISettingEnums.TabsEnum.Update),`(ResetSettings 줄 뒤); (b) 설치 흐름에서 **트레이 설치(14) 직후**에 호출 추가:
```csharp
            // ── 14-2) 업데이트 탭 — 재시작 액션을 트레이와 공유(이중 실행 가드 포함)
            WireUpdateTab(settingRt, host, trayActions != null ? trayActions.Restart : null);
```
(c) 메서드 추가(`WireResetTab` 근처):
```csharp
        /// <summary>설정창 '업데이트' 탭(베이크: UpdateTabBaker) 배선 — 버전 표시·최신 확인·지금 업데이트(재시작). 토글은 SettingsBindingInstaller.</summary>
        static void WireUpdateTab(RectTransform settingRt, GameObject host, System.Action restart)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Update") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 업데이트 탭 미발견 — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.UpdateTabController>();
            ctrl.Bind(page, restart);
        }
```
(`SettingsUi` 네임스페이스는 `OpenMascotAI.GUI.SettingsUi` — 파일 상단 using에 따라 전체 이름 사용.) 주석 `NavRail 탭 버튼 5개 …`(:39, :461-463)를 "11개(= TabsEnum)"로 갱신.
- [ ] **Step 7: 컴파일·테스트** — `-testFilter "OpenMascotAI.Layout.Tests|OpenMascotAI.Intro.Tests"` → `failed="0"`, `error CS` 0.
- [ ] **Step 8: 커밋** — `feat(client): UpdateTabController·토글 바인딩·트레이 '업데이트' 항목·부트스트랩 배선 (업데이트 탭 4/7)`

---

### Task 5: 인트로 — `pendingTag` 분기

**Files:** Modify `SRC/Intro/IntroFlowController.cs`

- [ ] **Step 1: 구현** — `RunUpdateCheck` 앞부분을 아래로 교체(`CleanupLeftovers` 직후 ~ 프롬프트 블록까지):
```csharp
            var u = S.Current.update;
            // [지금 업데이트](설정창)가 남긴 태그 — 소비 즉시 비운다(실패해도 다음 부팅에 자동 재시도하지 않음)
            string pending = u.pendingTag ?? "";
            if (pending.Length > 0) { u.pendingTag = ""; S.Save(); }

            if (!u.checkOnStartup && pending.Length == 0) { onDone(true); yield break; }
            bool overrideActive = !string.IsNullOrWhiteSpace(u.feedUrlOverride);
            if (Application.isEditor && !overrideActive) { onDone(true); yield break; }

            ReleaseInfo info = null; string err = null;
            yield return UpdateChecker.FetchLatest(UpdateChecker.ApiUrl(u.feedUrlOverride), overrideActive, (i, e) => { info = i; err = e; });
            if (info == null)
            {
                if (S.Current.misc.debug) Debug.Log("[Intro] 업데이트 확인 건너뜀: " + err);
                onDone(true); yield break;
            }

            bool autoProceed = pending.Length > 0 && UpdateFlowModel.ShouldAutoProceed(pending, info.Tag, Application.version);
            if (!autoProceed)
            {
                if (!UpdateFlowModel.ShouldAsk(true, Application.version, info.Tag, u.skippedVersion)) { onDone(true); yield break; }

                view.ShowPrompt(UpdateFlowModel.PromptText(Application.version, info.Tag),
                    UpdateFlowModel.UpdateNowLabel, UpdateFlowModel.LaterLabel);
                _decision = Decision.None;
                yield return new WaitUntil(() => _decision != Decision.None);
                if (_decision == Decision.Continue)   // 나중에
                {
                    u.skippedVersion = info.Tag;
                    if (!S.Save() && S.Current.misc.debug) Debug.LogWarning("[Intro] skippedVersion 저장 실패 — 다음 부팅에 다시 묻는다");
                    onDone(true); yield break;
                }
            }
            else if (S.Current.misc.debug) Debug.Log("[Intro] pendingTag " + pending + " — 묻지 않고 바로 업데이트");

            // 지금 업데이트 (또는 pendingTag 자동 진행)
```
그 아래(`view.ShowDownload(...)`부터)는 그대로. 요약 주석에 "설정창 [지금 업데이트] → pendingTag → 재시작 뒤 프롬프트 없이 진행" 한 줄 추가.
- [ ] **Step 2: 컴파일** — `-testFilter "OpenMascotAI.Intro.Tests"` → `failed="0"`, `error CS` 0.
- [ ] **Step 3: 커밋** — `feat(client): 인트로 UpdateCheck — pendingTag면 묻지 않고 바로 다운로드 (업데이트 탭 5/7)`

---

### Task 6: 전체 테스트 + 문서

- [ ] **Step 1** — 전체 EditMode(필터 없음): 기존 실패 1건(OnnxRuntime)만.
- [ ] **Step 2** — 스펙 `2026-08-21-update-tab-design.md` 끝에 `## 구현 결과` 절(커밋 범위·테스트 수·베이크 산출물 경로·남은 수동 확인) 추가, 커밋 `docs(client): 업데이트 탭 구현 결과 (업데이트 탭 6/7)`.

### Task 7: 수동 확인(빌드) — 사용자/E2E

- [ ] 1.2.5·1.2.6 빌드(선행 계획 Task 13 절차) 후: 설정창 NavRail 마지막에 '업데이트' 탭, 현재 버전 `v1.2.5`, [최신 버전 확인] → `v1.2.6 사용 가능` + [지금 업데이트] 활성, 토글 on/off가 [확인]으로 `settings.json`의 `checkOnStartup`에 반영, [지금 업데이트] → 재시작 → 인트로가 **묻지 않고** 내려받아 적용 → 새 앱 v1.2.6. `skippedVersion`이 있던 상태에서도 동일하게 동작.
- [ ] 트레이/캐릭터 우클릭 메뉴에 '업데이트' 항목 → 설정창이 업데이트 탭으로 열림. 잠금 중엔 회색.

---

## 자체 점검
- 스펙 §1 탭 구성 → Task 3(행 5개)·4(문구/활성) / §2 동작 → Task 4(버튼)·5(인트로) / §3 설정 → Task 1 / §4 배치 → 파일 구조 표 1:1 / §5 테스트 → Task 1·2·4 + 7.
- 이름 일관성: `UpdateTabBaker.{NavName,PageName,ToggleName,CurrentRow,LatestRow,CheckRow,UpdateNowRow,CheckButtonName,UpdateNowButtonName,ValueName}` ↔ `UpdateTabController.Bind`의 `card.Find("CurrentVersionRow/Value")` 등 리터럴 경로 일치(컨트롤러는 Editor asmdef을 참조할 수 없어 리터럴). `TabsEnum.Update=10`·`TogglesEnum.IsUpdateCheckOnStartup=13` ↔ 베이커 `TabIndex/ToggleIndex`.
