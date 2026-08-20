# 씬 완전 베이크 + 구식 잔재 정리 (5차 공사) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) 구문으로 추적한다.

**Goal:** 런타임 UI 변형(UiRebuildInstaller)을 에디터 베이크로 씬에 굽고, 구식 오브젝트·스텁·죽은 파일을 삭제해 "에디터 씬 = 실제 앱"을 만든다.

**Architecture:** ① 코드 준비(유틸 이관·직렬화 리팩터) → ② Editor 베이크 도구가 기존 빌더 로직을 에디터에서 호출해 씬 저장(스프라이트는 PNG 에셋화) → ③ 감사 스크립트로 합격 판정 → ④ 설치기를 얇은 `UiRuntimeBootstrap`(트레이·컨트롤러·리스너 배선만)으로 축소하고 죽은 파일 삭제. **모든 onClick/델리게이트 배선은 코드(부트스트랩)에 남긴다 — 퍼시스턴트 리스너 베이크는 하지 않는다** (베이크는 순수 구조·비주얼만).

**Tech Stack:** Unity 6000.3.5f2 (배치 모드), C#, PowerShell. 스펙: `docs/superpowers/specs/2026-08-11-scene-bake-cleanup-design.md`

---

## 공통 사항 (모든 태스크 적용)

- **git**: 홈 디렉터리가 리포 루트다. `git add`는 반드시 cwd(`C:\Users\USERNAME\Documents\GitHub\ProjectLucia`) 기준 **상대 경로**만. `git add .`/`-A`/`commit -a` 절대 금지. `git commit`은 타임아웃 300초 이상, 타임아웃 나면 `git log -1`로 성공 여부 먼저 확인.
- **Unity 배치 실행** (PowerShell): Unity.exe는 비대기이므로 반드시 `Start-Process -Wait`.
  ```powershell
  $unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
  $proj  = "C:\Users\USERNAME\Documents\GitHub\ProjectLucia"
  Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-executeMethod','<메서드>','-logFile','<로그경로>') -Wait -NoNewWindow
  ```
  실행 전 Unity 에디터가 열려 있으면 안 된다(프로젝트 잠금). 로그는 스크래치패드에 저장.
- **EditMode 테스트 배치**: 낡은 결과 XML을 먼저 삭제하고 실행, XML 파일의 타임스탬프 확인 후 신뢰.
  ```powershell
  $out = "$env:TEMP\lucia_editmode_results.xml"
  if (Test-Path $out) { Remove-Item $out }
  Start-Process -FilePath $unity -ArgumentList @('-batchmode','-projectPath',$proj,'-runTests','-testPlatform','EditMode','-testResults',$out,'-logFile',"$env:TEMP\lucia_test.log") -Wait -NoNewWindow
  ```
  현재 기준선: **116 테스트 전부 통과** (Layout 59 + Audio/Notifications 57; 서드파티 OrtUnityEnvTest 1건 실패는 기존 이슈로 무시). Task 9 이후 기준선은 111 (SettingSectionMapTests 5건 삭제).
- **컴파일만 확인**할 때: `-batchmode -quit -logFile` 실행 후 로그에서 `error CS` 검색 — 0건이어야 한다.
- 조사 보고서의 핵심 fileID: `GUI` GO=1084225915, GameManager=911869809, CharacterDragHit의 CubismHitTest 컴포넌트=1199886416, RightClickAlert PI=&834292512(GO 834292515), Canvas/FrameCounter GO=1906012848.

---

### Task 1: Live2DButtonPosition 유틸 이관 (졸업 준비)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (필드 44-47행 부근, Start 221행 부근)
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs` (25, 51, 530행 부근)
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (261-264, 397-403행 부근)

배경: 스텁 `Live2DButtonPosition`에 남은 산 것은 ① `originalLocalScale`(GameManager.Start:221이 캡처, Installer:261이 읽음) ② `CalculateBoundsCenter`(SaveController.cs:530이 사용) 뿐이다. Assembly-CSharp는 테스트 어셈블리가 참조하지 않으므로 EditMode 테스트는 못 쓴다 — 컴파일 확인 + 기존 테스트 무결로 검증한다.

- [ ] **Step 1: CharacterBoundsUtil 생성**

```csharp
using UnityEngine;
using Live2D.Cubism.Core;
using ProjectLucia.Status;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// Live2D 캐릭터 바운드 계산 유틸 — 구 Live2DButtonPosition에서 이관 (5차 공사).
    /// SaveController.LoadLive2DLocation의 화면 밖 복구가 사용한다.
    /// </summary>
    public static class CharacterBoundsUtil
    {
        static Bounds CalculateBounds(GameObject live2dObject)
        {
            var drawables = live2dObject.GetComponentsInChildren<CubismDrawable>();
            if (drawables.Length == 0)
            {
                if (SettingData.IsDebug) Debug.LogError("No CubismDrawable components found.");
                return new Bounds(Vector3.zero, Vector3.zero);
            }
            var firstRenderer = drawables[0].GetComponent<Renderer>();
            if (firstRenderer == null)
            {
                if (SettingData.IsDebug) Debug.LogError("First CubismDrawable has no Renderer.");
                return new Bounds(Vector3.zero, Vector3.zero);
            }
            Bounds bounds = firstRenderer.bounds;
            foreach (var drawable in drawables)
            {
                var rend = drawable.GetComponent<Renderer>();
                if (rend != null) bounds.Encapsulate(rend.bounds);
            }
            return bounds;
        }

        /// <summary>바운드 중심에서 위로 1/4 높이 이동한 지점 (화면 밖 복구 기준점).</summary>
        public static Vector3 CalculateBoundsCenter(GameObject live2dObject)
        {
            Bounds bounds = CalculateBounds(live2dObject);
            return bounds.center + Vector3.up * (bounds.size.y * 0.25f);
        }
    }
}
```

(`CalculateBounds`는 외부 소비자 0이므로 private으로 축소 — 조사 보고서 근거.)

- [ ] **Step 2: GameManager에 원본 스케일 프로퍼티 신설 + 캡처 교체**

GameManager.cs의 `Live2DButtonPosition` 필드/프로퍼티(44-47행 부근)는 **아직 지우지 말고**(씬 컴포넌트가 Task 6에서 제거될 때까지 직렬화 유지), 아래를 추가:

```csharp
/// <summary>Live2D 모델의 초기 로컬 스케일 — 구 시스템이 변조하기 전 원본 (5차: 스텁에서 이관).</summary>
public Vector3 Live2DOriginalScale { get; private set; }
```

Start()의 캡처(221행 부근)를 교체:

```csharp
// 변경 전
live2DButtonPosition.originalLocalScale = live2DGameObject.transform.localScale;
// 변경 후
Live2DOriginalScale = live2DGameObject.transform.localScale;
```

(222행의 관련 디버그 로그가 있으면 `Live2DOriginalScale`을 찍도록 함께 수정.)

- [ ] **Step 3: SaveController를 유틸로 전환**

- 25행 부근 `[SerializeField] ... Live2DButtonPosition ...` 필드와 51행 부근 사용 선언 삭제.
- 530행 부근 `...CalculateBoundsCenter(<live2d오브젝트>)` 호출을 `CharacterBoundsUtil.CalculateBoundsCenter(<동일 인자>)`로 교체 (수신자만 바뀜, 인자 유지). `using ProjectLucia.Live2D;`가 이미 있는지 확인, 없으면 추가.

- [ ] **Step 4: UiRebuildInstaller의 baseScale 읽기 교체 + 스텁 비활성 코드 삭제**

261-264행 부근:

```csharp
// 변경 전
var baseScale = gm.Live2DButtonPosition != null
    ? gm.Live2DButtonPosition.originalLocalScale
    : (gm.Live2DGameObject != null
        ? gm.Live2DGameObject.transform.localScale : Vector3.one);
// 변경 후
var baseScale = gm.Live2DOriginalScale != Vector3.zero
    ? gm.Live2DOriginalScale
    : (gm.Live2DGameObject != null
        ? gm.Live2DGameObject.transform.localScale : Vector3.one);
```

397-403행 부근의 `Live2DButtonPosition` 탐색·`enabled = false` 블록(주석 "4) 구 시스템 비활성"의 해당 부분) 삭제.

- [ ] **Step 5: 컴파일 확인**

```powershell
Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-logFile',"$env:TEMP\lucia_compile1.log") -Wait -NoNewWindow
Select-String -Path "$env:TEMP\lucia_compile1.log" -Pattern "error CS"
```
Expected: `error CS` 0건.

- [ ] **Step 6: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs.meta Assets/Scripts/ProjectLucia/GUI/GameManager.cs Assets/Scripts/ProjectLucia/Server/SaveController.cs Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m @'
refactor(client): Live2DButtonPosition 산 유틸 이관 — 스텁 졸업 준비 (5차 T1)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```
(.meta는 Unity 컴파일 확인 실행이 생성한다. 없으면 add에서 제외하고 다음 Unity 실행 후 추가 커밋.)

---

### Task 2: 죽은 코드 참조 사전 정리 (RightClickAlert · LogData · CanvasBoundsChecker · CubismHitTest 코드측)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/LogController.cs` (22-25, 34-38, 117, 544, 553행 부근)
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (281-306, 359-360, 392-395, 398, 699행 부근)
- Modify: `Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs` (32, 40행 부근)
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (37-39, 66-68행 부근)

씬·프리팹 측 제거는 Task 6(베이크)에서 수행한다. 여기서는 코드 참조만 걷는다.

- [ ] **Step 1: LogController — rightClickAlert·logData 필드 제거**

  - 34-38행 부근 `rightClickAlert` SerializeField·Tooltip·`RightClickAlert` 프로퍼티 삭제.
  - 544행(`OnFeedbackPanel`)·553행(`EndRightAlertPanel`)의 `if (rightClickAlert) rightClickAlert.SetActive(false);` 줄 삭제 (메서드 자체는 feedbackAlert 때문에 유지).
  - 22-25행 부근 `logData` SerializeField·Tooltip 삭제, 117행의 null 경고 로그 삭제. (267·274·279행의 `LogData`/`logDataList`는 **동명의 데이터 클래스** — 건드리지 말 것.)

- [ ] **Step 2: UiRebuildInstaller — menu(RightClickAlert) 경로 제거**

  - 286행 `var menu = logCtrl != null ? logCtrl.RightClickAlert : null;` 삭제.
  - 359-360행 `if (menu != null) RuntimeReskinner.ApplyPanelLight((RectTransform)menu.transform);` 삭제.
  - 699행 `DarkDialog.Restyle(logPanelRt.Find("RightClickAlert") ..., "대화 설정");` 삭제.
  - 392-395행 CubismHitTest 탐색·`enabled=false` 블록 삭제.
  - 398행 `DisableIfPresent<CanvasBoundsChecker>();` 삭제 (이제 `DisableIfPresent<T>`의 소비자가 0이 되면 헬퍼 855-859행도 삭제).

- [ ] **Step 3: WideWindowBuilder — RightClickAlert 목록 제거**

  - 32행 `LogPopupNames`에서 `"RightClickAlert"` 제거 → `{ "AllDeleteAlert", "FeedbackAlert" }`.
  - 40행 부근 `LogShellWhitelist`에서 `"RightClickAlert"` 제거. (오브젝트 실삭제는 Task 6과 세트 — 이 시점엔 화이트리스트에서 빠져 런타임에 비활성 처리될 뿐, 무해.)

- [ ] **Step 4: GameManager — 죽은 SerializeField 2종 제거**

  - 37-39행 부근 `cubismHitTest` 필드(+Tooltip) 삭제 (public 접근자 없음, 소비자 0 — 조사 확인).
  - 66-68행 부근 `canvasBoundsChecker` 필드+`CanvasBoundsChecker` 프로퍼티 삭제 (프로퍼티 소비자 0 — 조사 확인).

- [ ] **Step 5: 컴파일 확인** — Task 1 Step 5와 동일 명령(로그명 `lucia_compile2.log`). Expected: `error CS` 0건.

- [ ] **Step 6: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/GUI/LogController.cs Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs Assets/Scripts/ProjectLucia/GUI/GameManager.cs
git commit -m @'
refactor(client): 죽은 참조 사전 정리 — RightClickAlert/LogData/스텁 코드측 (5차 T2)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 3: 직렬화 리팩터 3종 (베이크 가능하게)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/ToggleSwitchVisual.cs` (12-14행, Apply/BuildInternal)
- Modify: `Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs` (1025-1039행 NavRailSelection)
- Modify: `Assets/Scripts/ProjectLucia/GUI/WindowChrome.cs` (98-121, 141-151행 부근)

베이크된 씬이 도메인 리로드 후에도 동작하려면 런타임 컴포넌트의 참조가 직렬화돼야 한다 (조사 보고서 "함정 5가지" §2·3 + WindowChrome ✕ 리스너).

- [ ] **Step 1: ToggleSwitchVisual — private 참조 승격**

12-14행 부근:

```csharp
// 변경 전
Toggle _toggle; RectTransform _track; RectTransform _knob;   // (실제 선언 형태 유지하며)
// 변경 후
[SerializeField] Toggle _toggle;
[SerializeField] RectTransform _track;
[SerializeField] RectTransform _knob;
```

`BuildInternal`(구조 생성부)이 `_toggle/_track/_knob`에 대입하는 기존 코드는 그대로 두면 된다 — 에디터에서 Apply를 실행하면 SerializeField에 값이 실려 씬에 저장된다. 추가로 `Refresh()` 초입에 null 가드 1줄:

```csharp
if (_toggle == null || _track == null || _knob == null) return;
```

- [ ] **Step 2: NavRailSelection.Markers — 직렬화 배열로 전환**

WideWindowBuilder.cs 1025-1039행 부근의 `NavRailSelection` 클래스:

```csharp
// 변경 전
public readonly List<GameObject> Markers = new List<GameObject>();
// 변경 후
public GameObject[] Markers = new GameObject[0];
```

`Markers`를 채우던 빌더 코드(NavButton 생성 루프 안 `selection.Markers.Add(selected)` 형태)를 리스트 수집 후 마지막에 배열 대입으로 교체:

```csharp
// 루프 밖에 임시 리스트
var markerList = new List<GameObject>();
// 루프 안: markerList.Add(selected);
// 루프 뒤: selection.Markers = markerList.ToArray();
```

`Select(int)` 내부가 `Markers.Count`를 쓰면 `Markers.Length`로 수정. `OnEnable`의 `Select(0)` 경로는 그대로.

- [ ] **Step 3: WindowChrome — ✕ 버튼 직렬화 + Awake 바인딩**

필드 추가(13행 `Title` 근처):

```csharp
/// <summary>크롬 ✕ 버튼 — 베이크 시 할당. Awake에서 리스너 바인딩.</summary>
public UnityEngine.UI.Button CloseButton;
```

Build()의 Close 버튼 생성부(98-121행 부근)에서 `btn.onClick.AddListener(OnCloseClicked);` 줄을 다음으로 교체:

```csharp
CloseButton = btn;
```

그리고 Awake 신설(기존 Awake 없음 확인 후):

```csharp
void Awake()
{
    if (CloseButton != null) CloseButton.onClick.AddListener(OnCloseClicked);
}
```

(에디터 베이크에서 Build()가 실행되면 CloseButton이 직렬화되고, 런타임 Awake가 리스너를 단다. 기존 런타임 경로도 Build→Awake 순서 무관하게 동작: Build는 부트스트랩 슬림화 후 호출되지 않는다.)

- [ ] **Step 4: 컴파일 확인** (로그명 `lucia_compile3.log`). Expected: `error CS` 0건.

- [ ] **Step 5: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/GUI/ToggleSwitchVisual.cs Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs Assets/Scripts/ProjectLucia/GUI/WindowChrome.cs
git commit -m @'
refactor(client): 직렬화 승격 3종 — 토글 스위치/NavRail 마커/크롬 ✕ (5차 T3)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 4: 베이크 지원 노출 + 스프라이트 에셋화 도구

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (3개 static을 public으로)
- Create: `Assets/Editor/UiBake/UiBakeSprites.cs`

- [ ] **Step 1: 설치기 내부 3종 public 승격 (임시 — Task 8에서 파일째 재편)**

`UiRebuildInstaller.cs`에서 다음 3개 메서드의 `static` 앞에 `public` 추가:
- `HideTraySupersededButtons(PanelManager pm)` (553행 부근)
- `InstallIndependentPopups(...)` (627행 부근)
- `ReshapeIconFadeDropdown(GameManager gm)` (741행 부근)

- [ ] **Step 2: UiBakeSprites 생성** (`Assets/Editor/`는 에디터 전용 특수 폴더 — asmdef 불요, Assembly-CSharp-Editor로 컴파일되어 Assembly-CSharp 참조 가능)

```csharp
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectLucia.GUI;

namespace ProjectLucia.EditorTools
{
    /// <summary>절차 생성 스프라이트 4종을 PNG 에셋으로 저장 (5차 베이크 1단계).</summary>
    public static class UiBakeSprites
    {
        public const string Dir = "Assets/UI/Baked";

        // (이름, 소스 스프라이트 게터, 9-slice border) — border 값은 UiSprites 생성 코드 실측:
        // RoundedWindow=radius12+1=13, RoundedControl=6+1=7, Shadow=falloff12+2=14, Circle=없음
        static (string name, Sprite src, Vector4 border)[] Specs() => new[]
        {
            ("RoundedWindow",  UiSprites.RoundedWindow,  new Vector4(13, 13, 13, 13)),
            ("RoundedControl", UiSprites.RoundedControl, new Vector4(7, 7, 7, 7)),
            ("Circle",         UiSprites.Circle,         Vector4.zero),
            ("Shadow",         UiSprites.Shadow,         new Vector4(14, 14, 14, 14)),
        };

        [MenuItem("Lucia/Bake/1. Sprites → PNG")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            foreach (var (name, src, border) in Specs())
            {
                var path = $"{Dir}/{name}.png";
                File.WriteAllBytes(path, src.texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = border;
                imp.spritePixelsPerUnit = 100f;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.alphaIsTransparency = true;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(settings);
                imp.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[UiBake] 스프라이트 4종 에셋화 완료");
        }

        /// <summary>런타임 스프라이트 → 베이크 에셋 매핑. 못 찾으면 null.</summary>
        public static Sprite BakedFor(Sprite runtime)
        {
            if (runtime == UiSprites.RoundedWindow)  return Load("RoundedWindow");
            if (runtime == UiSprites.RoundedControl) return Load("RoundedControl");
            if (runtime == UiSprites.Circle)         return Load("Circle");
            if (runtime == UiSprites.Shadow)         return Load("Shadow");
            return null;
        }

        static Sprite Load(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/{name}.png");
    }
}
```

- [ ] **Step 3: 컴파일 확인** (로그명 `lucia_compile4.log`). Expected: `error CS` 0건.

- [ ] **Step 4: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs Assets/Editor Assets/Editor.meta
git commit -m @'
feat(client): 베이크 도구 1부 — 스프라이트 에셋화 + 설치기 노출 (5차 T4)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---### Task 5: 베이크 본체 (UiBakeTool)

**Files:**
- Create: `Assets/Editor/UiBake/UiBakeTool.cs`

베이크 순서는 설치기의 순서 계약을 그대로 따른다: 캔버스 전환 → 정규화 → 창 컴포넌트 부착+크롬 Build → BuildSettings/BuildLog → ApplyWindow/ApplyPanelLight → HideTraySupersededButtons → InstallIndependentPopups(재부모화·다크팝업·잠금) → ReshapeIconFadeDropdown → 스프라이트 스왑 → 삭제 → 저장. 런타임 리스너(AddListener)는 에디터에서 실행돼도 **직렬화되지 않아 자연 소멸** — 의도된 동작(부트스트랩이 재배선).

- [ ] **Step 1: UiBakeTool 작성**

```csharp
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ProjectLucia.GUI;
using ProjectLucia.Status;

namespace ProjectLucia.EditorTools
{
    public static class UiBakeTool
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string SidePanelPrefab = "Assets/Prefabs/UiObject/SidePanel.prefab";

        /// <summary>배치 모드 엔트리 — 스프라이트 에셋화 → 씬 베이크 → 저장.</summary>
        public static void RunBatch()
        {
            UiBakeSprites.Run();
            Run();
        }

        [MenuItem("Lucia/Bake/2. Scene Bake")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var gm = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include);
            if (gm == null || pm == null) { Fail("GameManager/PanelManager 미발견"); return; }

            var canvasRect = pm.CanvasRect;
            var canvas = canvasRect.GetComponent<Canvas>();

            // ── 1) 캔버스 전환 (설치기 :41-48 이관) ──
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
            canvasRect.localScale = Vector3.one;
            var mesh = canvasRect.GetComponent<MeshRenderer>(); // 월드캔버스 잔재
            if (mesh != null) Object.DestroyImmediate(mesh);

            // ── 2) 위성 정규화 + 이모티콘 배경 (설치기 :53-82 이관) ──
            var bubble = (RectTransform)canvasRect.Find("TalkingPanel");
            var input = (RectTransform)canvasRect.Find("TextInput");
            var emotion = (RectTransform)canvasRect.Find("ThinkPanel");
            var status = (RectTransform)canvasRect.Find("StatusPanel");
            for (int i = 0; i < canvasRect.childCount; i++)
                canvasRect.GetChild(i).localScale = Vector3.one;
            Normalize(bubble); Normalize(input); Normalize(emotion); Normalize(status);
            if (emotion != null)
            {
                var bg = emotion.GetComponent<Image>();
                if (bg != null) bg.enabled = false; // 삭제 아님 — FadeController류가 참조할 가능성 (설치기 정책 유지)
                foreach (var img in emotion.GetComponentsInChildren<Image>(true))
                    img.raycastTarget = false;
            }
            // 상태등: HLG 제거 + 자식 정규화 + CanvasGroup 선부착 (설치기 :123-163 이관)
            if (status != null)
            {
                var hlg = status.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null) Object.DestroyImmediate(hlg);
                for (int i = 0; i < status.childCount; i++)
                {
                    var light = (RectTransform)status.GetChild(i);
                    Normalize(light);
                    var cg = Ensure<CanvasGroup>(light.gameObject);
                    cg.alpha = 1f; cg.interactable = true; cg.blocksRaycasts = true;
                }
            }
            if (input != null) Ensure<CanvasGroup>(input.gameObject);

            // ── 3) 창 컴포넌트 + 크롬 (설치기 AttachWindow :817-840 이관, CloseAction 제외) ──
            var settingGo = pm.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel];
            var logGo = pm.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel];
            var settingRt = BakeWindow(settingGo, "Win_Setting", "설정");
            var logRt = BakeWindow(logGo, "Win_Log", "로그");

            // ── 4) 셸 개조 (기존 공개 API 재사용 — clickThrough는 null 허용 확인됨) ──
            var settingCtrl = Object.FindFirstObjectByType<Server.SettingController>(FindObjectsInactive.Include);
            var logCtrl = Object.FindFirstObjectByType<LogController>(FindObjectsInactive.Include);
            WideWindowBuilder.BuildSettings(settingRt, settingCtrl, null);
            WideWindowBuilder.BuildLog(logRt, logCtrl, null);
            RuntimeReskinner.ApplyWindow(settingRt);
            RuntimeReskinner.ApplyWindow(logRt);
            RuntimeReskinner.ApplyPanelLight(bubble);
            RuntimeReskinner.ApplyPanelLight(input);
            var lockGo = pm.Panels[(int)UISettingEnums.PanelsEnum.LockPanel];
            RuntimeReskinner.ApplyPanelLight((RectTransform)lockGo.transform);

            // ── 5) 트레이 이관 버튼 → 삭제 승격 + 팝업 독립화 (기존 로직 재사용) ──
            UiRebuildInstaller.HideTraySupersededButtons(pm); // 슬롯 재배치 포함 — 숨김은 아래 삭제 단계에서 오브젝트째 제거
            CenterPanel((RectTransform)lockGo.transform);
            var lockCtrl = Object.FindFirstObjectByType<LockController>(FindObjectsInactive.Include);
            UiRebuildInstaller.InstallIndependentPopups(pm, canvasRect, null, logRt, lockGo, lockCtrl);
            UiRebuildInstaller.ReshapeIconFadeDropdown(gm);

            // ── 6) 스프라이트 스왑 (런타임 생성 → 베이크 에셋) ──
            int swapped = 0;
            foreach (var img in canvasRect.GetComponentsInChildren<Image>(true))
            {
                var baked = UiBakeSprites.BakedFor(img.sprite);
                if (baked != null) { img.sprite = baked; swapped++; }
            }
            Debug.Log($"[UiBake] 스프라이트 스왑 {swapped}건");
            // 잔존 검사 — 비영속 스프라이트는 씬 저장 시 None이 된다 (T4 리뷰 I2).
            // 총량 로그는 "50 중 3건 누락"을 못 잡으므로 개별 검출이 필요하다.
            int orphan = 0;
            foreach (var img in canvasRect.GetComponentsInChildren<Image>(true))
                if (img.sprite != null && !EditorUtility.IsPersistent(img.sprite))
                {
                    Debug.LogError($"[UiBake] 비영속 스프라이트 잔존 → None 저장 위험: " +
                        $"{img.name} / {img.sprite.name}");
                    orphan++;
                }
            if (orphan > 0) { Fail($"비영속 스프라이트 {orphan}건 — 저장 중단"); return; }

            // ── 7) 구식 삭제 ──
            DeleteLegacy(canvasRect, settingRt, logRt, lockGo, gm);

            // ── 8) SidePanel 프리팹의 CubismHitTest EventTrigger 제거 ──
            StripSidePanelEventTrigger();

            // ── 9) 저장 ──
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[UiBake] 씬 베이크 완료 — SUCCESS");
        }

        static RectTransform BakeWindow(GameObject panel, string prefsKey, string title)
        {
            var win = Ensure<DraggableWindow>(panel);
            win.PrefsKeyPrefix = prefsKey;
            Ensure<WindowAnimator>(panel);
            Ensure<CanvasGroup>(panel);
            var chrome = Ensure<WindowChrome>(panel);
            chrome.Title = title;
            chrome.Build(); // CloseButton 직렬화 (T3), 런타임 리스너는 Awake가 담당
            return (RectTransform)panel.transform;
        }

        static void DeleteLegacy(RectTransform canvasRect, RectTransform settingRt,
            RectTransform logRt, GameObject lockGo, GameManager gm)
        {
            // 퇴역 아이콘 + OptionPanel (폴백 제거 확정)
            Kill(canvasRect.Find("OptionPanel"));
            // 설정창 구 셸: 탭바·Subject(Shutdown PI, Instruction 포함)·NavFooter(잠금/전원 폴백)
            Kill(settingRt.Find("Tab"));
            Kill(settingRt.Find("Shutdown"));       // Subject.prefab 인스턴스 (씬 이름 "Shutdown")
            Kill(settingRt.Find("NavRail/NavFooter"));
            // 잠금 구 장식 스트립
            Kill(lockGo.transform.Find("Panel"));
            // 로그 우클릭 구 팝업 (ContextMenu 대체)
            Kill(logRt.Find("RightClickAlert"));
            // 전원 계열 — NavFooter 삭제로 도달 불가 (트레이는 직행 경로 사용)
            var dimmers = canvasRect.Find("Dimmers"); // InstallIndependentPopups가 이미 직계로 옮김
            Kill(dimmers.Find("PowerController"));
            Kill(dimmers.Find("AlartDimmerShutdown"));
            Kill(dimmers.Find("AlartDimmerReboot"));
            // 트레이로 이관돼 숨겨졌던 버튼 3종 → 오브젝트째 삭제
            Kill(dimmers.Find("LockDimmer/Alert/Password"));
            Kill(dimmers.Find("InstructionDimmer/Alert/AboutMe"));
            // (PowerController/Alert/Shutdown은 부모째 위에서 삭제됨)
            // split 장식 전부 (settingRt 하위)
            foreach (var t in settingRt.GetComponentsInChildren<Transform>(true)
                         .Where(t => t != null && t.name.StartsWith("split")).ToArray())
                if (t != null) Kill(t);
            // 스텁 컴포넌트: GUI GO의 CanvasBoundsChecker·Live2DButtonPosition
            KillComponent<CanvasBoundsChecker>(gm);
            KillComponent<Live2D.Live2DButtonPosition>(gm);
            KillComponent<ScrollbarTrigger>(gm);
            // CharacterDragHit의 CubismHitTest (컴포넌트만 — GO에 다른 컴포넌트 있으면 보존)
            var hit = Object.FindFirstObjectByType<Live2D.CubismHitTest>(FindObjectsInactive.Include);
            if (hit != null)
            {
                var go = hit.gameObject;
                Object.DestroyImmediate(hit);
                if (go.GetComponents<Component>().Length == 1) Object.DestroyImmediate(go);
            }
            // 고아 FrameCounter 중복 (Canvas/FrameCounter — 코드 참조 0)
            var orphanFc = GameObject.Find("Canvas/FrameCounter");
            if (orphanFc != null) Object.DestroyImmediate(orphanFc);
        }

        static void KillComponent<T>(GameManager _) where T : Component
        {
            var c = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (c != null) Object.DestroyImmediate(c);
        }

        static void StripSidePanelEventTrigger()
        {
            var root = PrefabUtility.LoadPrefabContents(SidePanelPrefab);
            try
            {
                var trigger = root.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (trigger != null)
                {
                    Object.DestroyImmediate(trigger);
                    PrefabUtility.SaveAsPrefabAsset(root, SidePanelPrefab);
                    Debug.Log("[UiBake] SidePanel EventTrigger(UiClick) 제거");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void Kill(Transform t)
        {
            if (t != null) Object.DestroyImmediate(t.gameObject);
            else Debug.LogWarning("[UiBake] 삭제 대상 미발견 — 스킵 (감사에서 재확인)");
        }

        static void Normalize(RectTransform rt)
        {
            if (rt == null) return;
            var size = rt.rect.size;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero; rt.sizeDelta = size; rt.localScale = Vector3.one;
        }

        static void CenterPanel(RectTransform rt)
        {
            var size = rt.rect.size;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero; rt.localScale = Vector3.one;
        }

        static T Ensure<T>(GameObject go) where T : Component =>
            go.GetComponent<T>() ?? go.AddComponent<T>();

        static void Fail(string msg)
        {
            Debug.LogError("[UiBake] FAIL — " + msg);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
```

주의: `Server.SettingController`/`UISettingEnums`의 실제 네임스페이스는 파일 상단 using으로 맞출 것 (SettingController는 `Assets/Scripts/ProjectLucia/Server/`에 있다). `Live2D.CubismHitTest`도 실제 네임스페이스(`ProjectLucia.Live2D`) 기준으로.

- [ ] **Step 2: 컴파일 확인** (로그명 `lucia_compile5.log`). Expected: `error CS` 0건.

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Editor/UiBake
git commit -m @'
feat(client): 베이크 도구 2부 — UiBakeTool 씬 베이크 본체 (5차 T5)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 6: 베이크 실행 (전/후 커밋 분리)

- [ ] **Step 1: 베이크 전 씬 상태 커밋 확인** — `git status -- Assets/Scenes/` 로 씬 미변경 상태인지 확인 (변경돼 있으면 먼저 커밋해 복구 지점 확보).

- [ ] **Step 2: 베이크 실행**

```powershell
$bakeLog = "C:\Users\RPIO_D~1\AppData\Local\Temp\claude\...\scratchpad\bake.log"  # 스크래치패드 실경로 사용
Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-executeMethod','ProjectLucia.EditorTools.UiBakeTool.RunBatch','-logFile',$bakeLog) -Wait -NoNewWindow
Select-String -Path $bakeLog -Pattern "\[UiBake\]"
```
Expected: `스프라이트 4종 에셋화 완료`, `스프라이트 스왑 N건`(N ≥ 50 예상 — 창 2종+팝업+카드 전반), `SidePanel EventTrigger(UiClick) 제거`, `씬 베이크 완료 — SUCCESS`. `FAIL`/`error CS`/예외 스택 0건. `삭제 대상 미발견` 경고가 있으면 대상 이름을 확인하고 원인 규명 후 재실행 (씬 이름 오타 가능성 — A-4 트리 참조).

- [ ] **Step 3: 베이크 결과 커밋**

```powershell
git add Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject/SidePanel.prefab Assets/UI
git commit -m @'
feat(client): 씬 완전 베이크 — 신 셸/다크 스킨/재부모화 직렬화 + 구식 삭제 (5차 T6)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```
(`Assets/UI.meta`·`Assets/UI/Baked` 하위 .png/.meta 포함 여부를 `git status -- Assets/UI`로 확인해 함께 add.)

---

### Task 7: 씬 감사 스크립트 (베이크 합격 판정)

**Files:**
- Create: `Assets/Editor/UiBake/UiSceneAudit.cs`

- [ ] **Step 1: 감사 스크립트 작성**

```csharp
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.EditorTools
{
    /// <summary>베이크 합격 판정 — 구식 0건·깨진 참조 0건·필수 배선 존재.</summary>
    public static class UiSceneAudit
    {
        static readonly List<string> Errors = new List<string>();

        public static void RunBatch()
        {
            Run();
            if (Errors.Count > 0) EditorApplication.Exit(1);
        }

        [MenuItem("Lucia/Bake/3. Audit")]
        public static void Run()
        {
            Errors.Clear();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            // 1) 구식 오브젝트 부재
            foreach (var n in new[] { "OptionPanel", "RightClickAlert", "NavFooter",
                "AlartDimmerShutdown", "AlartDimmerReboot" })
                if (all.Any(t => t.name == n)) Errors.Add($"구식 오브젝트 잔존: {n}");
            // PowerController는 Windows/PowerController(매니저 GO)와 동명 — Dimmers 하위만 검사
            var canvas = GameObject.Find("GUI/TotalCanvas")?.transform;
            var dimmers = canvas != null ? canvas.Find("Dimmers") : null;
            if (dimmers == null) Errors.Add("Dimmers가 TotalCanvas 직계에 없음");
            else if (dimmers.Find("PowerController") != null) Errors.Add("구식 팝업 잔존: Dimmers/PowerController");
            if (all.Any(t => t.name.StartsWith("split") && t.GetComponentInParent<Canvas>(true) != null))
                Errors.Add("split 장식 잔존");

            // 2) 구식 컴포넌트/깨진 스크립트 부재
            Check<GUI.CanvasBoundsChecker>("CanvasBoundsChecker");
            Check<Live2D.Live2DButtonPosition>("Live2DButtonPosition");
            Check<Live2D.CubismHitTest>("CubismHitTest");
            Check<GUI.ScrollbarTrigger>("ScrollbarTrigger");
            foreach (var t in all)
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                    Errors.Add($"Missing Script: {Path(t)}");

            // 3) 필수 구조 존재
            Require(canvas, "GUI/TotalCanvas");
            var settingRt = Find(canvas, "SettingPanel");
            Require(settingRt?.Find("NavRail/NavButtons"), "SettingPanel/NavRail/NavButtons");
            Require(settingRt?.Find("ContentArea"), "SettingPanel/ContentArea");
            Require(settingRt?.Find("BottomBar/Ok"), "SettingPanel/BottomBar/Ok");
            Require(settingRt?.Find("BottomBar/Cancel"), "SettingPanel/BottomBar/Cancel");
            Require(settingRt?.Find("ChromeTitleBar"), "SettingPanel/ChromeTitleBar");
            var logRt = Find(canvas, "LogPanel");
            Require(logRt?.Find("ToolBar/AllDeleteButton"), "LogPanel/ToolBar/AllDeleteButton");
            Require(logRt?.Find("ChatScroll/Viewport/Content"), "LogPanel/ChatScroll/Viewport/Content");
            Require(logRt?.Find("ChromeTitleBar"), "LogPanel/ChromeTitleBar");
            if (dimmers != null)
            {
                string[] popups = { "LockDimmer", "AlartDimmerLock", "LockPasswordChange",
                    "InstructionDimmer", "InstructionAboutMe", "AlartDimmerReset" };
                foreach (var p in popups) Require(dimmers.Find(p), $"Dimmers/{p}");
                if (dimmers.childCount != popups.Length)
                    Errors.Add($"Dimmers 자식 수 이상: {dimmers.childCount} (기대 {popups.Length})");
            }
            var lockPanel = Find(canvas, "LockPanel");
            if (lockPanel != null && canvas != null
                && lockPanel.GetSiblingIndex() != canvas.childCount - 1)
                Errors.Add("LockPanel이 최후단 sibling이 아님 (잠금 < 팝업 역전 위험)");
            var cv = canvas != null ? canvas.GetComponent<Canvas>() : null;
            if (cv == null || cv.renderMode != RenderMode.ScreenSpaceOverlay)
                Errors.Add("TotalCanvas가 ScreenSpaceOverlay가 아님");

            // 4) 스프라이트 참조 전부 영속 에셋인지 (HideAndDontSave 잔재 검출)
            if (canvas != null)
                foreach (var img in canvas.GetComponentsInChildren<Image>(true))
                    if (img.sprite != null && !EditorUtility.IsPersistent(img.sprite))
                        Errors.Add($"비영속 스프라이트 참조: {Path(img.transform)}");

            if (Errors.Count == 0) Debug.Log("[UiAudit] PASS — 0 errors");
            else foreach (var e in Errors) Debug.LogError("[UiAudit] " + e);
        }

        static void Check<T>(string name) where T : Component
        {
            if (Object.FindFirstObjectByType<T>(FindObjectsInactive.Include) != null)
                Errors.Add($"구식 컴포넌트 잔존: {name}");
        }
        static Transform Find(Transform root, string child) => root != null ? root.Find(child) : null;
        static void Require(Transform t, string desc)
        { if (t == null) Errors.Add($"필수 구조 부재: {desc}"); }
        static string Path(Transform t)
        {
            var p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
```

(네임스페이스 using은 실제 코드 기준으로 조정 — `ProjectLucia.GUI`, `ProjectLucia.Live2D`.)

- [ ] **Step 2: 감사 실행**

```powershell
Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-executeMethod','ProjectLucia.EditorTools.UiSceneAudit.RunBatch','-logFile',"<스크래치패드>\audit.log") -Wait -NoNewWindow
Select-String -Path "<스크래치패드>\audit.log" -Pattern "\[UiAudit\]"
```
Expected: `[UiAudit] PASS — 0 errors`, 프로세스 exit code 0. 오류가 나오면 **베이크 도구를 고쳐 씬을 git으로 복원 후 재베이크** (`git checkout -- Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject/SidePanel.prefab` 후 Task 6 재실행) — 베이크 결과를 손으로 고치지 않는다.

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Editor/UiBake/UiSceneAudit.cs Assets/Editor/UiBake/UiSceneAudit.cs.meta
git commit -m @'
feat(client): 씬 감사 스크립트 — 베이크 합격 판정 (5차 T7)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 8: 부트스트랩 슬림화 (UiRebuildInstaller → UiRuntimeBootstrap)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` (설치기의 잔존 로직 이주)
- Delete: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (230행 호출부)

**유지(이주)하는 블록** — 설치기 현행 코드 기준:
- FindRect/위성 참조 취득 (`:53-57`) — 정규화 없이 참조만
- CharacterScreenBoundsProvider/SatelliteLayoutEngine/StatusDock 설치 (`:106-136`, `NormalizeRect` 호출 제거 — 씬에 구움)
- CharacterHitService/ClickThroughController 설치 + Register 루프 (`:140-213`, 퇴역 아이콘·optionPanel 관련 제거)
- Drag/Scale/터치 프로필 (`:215-279`), ResetPlacementAction (`:281-306`)
- 창 델리게이트: DraggableWindow/WindowAnimator/WindowChrome **참조 취득**(GetComponent — AddComponent 불요, 씬에 있음) + `chrome.CloseAction = ...` (`:313-334`의 닫기 람다 유지, `chrome.Build()` 호출 제거)
- 로그 채팅 뷰 재바인딩: `logCtrl.RebindChatView(content, scrollRect)` — content는 `logRt.Find("ChatScroll/Viewport/Content")`, scrollRect는 `logRt.Find("ChatScroll").GetComponent<ScrollRect>()`
- 신규: **다이얼로그 ✕ 재배선 루프** (DarkDialog.CreateClose의 런타임 리스너가 씬에 직렬화되지 않았으므로):
```csharp
static void WireDialogCloses(RectTransform canvasRect, LockController lockCtrl)
{
    var dimmers = canvasRect.Find("Dimmers");
    if (dimmers == null) return;
    for (int i = 0; i < dimmers.childCount; i++)
    {
        var popup = dimmers.GetChild(i);
        WireClose(popup, popup.name == "LockPasswordChange" && lockCtrl != null
            ? lockCtrl.ClearPasswordChangeInputs : (System.Action)null);
    }
}
static void WireClose(Transform popupRoot, System.Action onClose)
{
    var btnTr = popupRoot.Find("Alert/DialogClose");
    var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
    if (btn == null) { Debug.LogWarning($"[Bootstrap] DialogClose 미발견: {popupRoot.name}"); return; }
    var go = popupRoot.gameObject;
    btn.onClick.AddListener(() => { go.SetActive(false); onClose?.Invoke(); });
}
```
로그 팝업 2종(AllDeleteAlert/FeedbackAlert)도 동일하게 `WireClose(logRt.Find("AllDeleteAlert"), null)` 등으로 배선.
- 신규: **NavRail 탭 재배선** — `settingRt.Find("NavRail/NavButtons")`의 자식 Button 5개 수집 → `settingCtrl.ReplaceTabButtons(list)` + 순서대로 `OnTabLive2D/OnTabGrapic/OnTabServer/OnTabVoice/OnTabEtc` AddListener + `settingCtrl.TabSelected += navSelection.Select` (NavRailSelection은 씬 컴포넌트 GetComponent)
- 신규: **로그 툴바 재배선** — `logRt.Find("ToolBar/AllDeleteButton")` Button에 `logCtrl.AlertDisplay` AddListener
- 가이드 버튼 onClick 교체 (`:659-684` 그대로 — Dimmers는 이제 씬에서 직계)
- `DraggableWindow.TopBoundary = dimmers` (`:686-688`)
- IconFade 값 정규화만 유지 (`ReshapeIconFadeDropdown`에서 옵션·라벨 재작성은 베이크됨 — `SettingData.IsIconFade = SettingData.IsIconFade == 0 ? 0 : 1;` + `dd.SetValueWithoutNotify` 2줄만 이주)
- IconVisibilityController 설치 (`:383-388`)
- InstallTray 전체 (`:444-533`) + `tray.Installed && app != null → EnableToolWindow()`
- QuitNow/GetOrAddCanvasGroup 헬퍼
- 신규: **에디터 전용 단축키** — 부트스트랩 말미에:
```csharp
#if UNITY_EDITOR
    var hotkeys = host.AddComponent<EditorPlayHotkeys>();
    hotkeys.OpenSettings = () => { if (settingCtrl != null) settingCtrl.OnSettings(); };
    hotkeys.OpenLogs = () => { if (logCtrl != null) logCtrl.OnLogs(); };
#endif
```
같은 파일 하단에:
```csharp
#if UNITY_EDITOR
    /// <summary>에디터 플레이 모드 전용 진입 수단 — 트레이 부재 보완 (빌드 미포함).</summary>
    public class EditorPlayHotkeys : MonoBehaviour
    {
        public System.Action OpenSettings, OpenLogs;
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9)) OpenSettings?.Invoke();
            if (Input.GetKeyDown(KeyCode.F10)) OpenLogs?.Invoke();
        }
    }
#endif
```

**삭제하는 블록**: 캔버스 전환(:41-48), 정규화·이모티콘·아이콘 퇴역(:50-104), 상태등 정규화/CanvasGroup 선부착(:123-132, :150-170 중 베이크된 부분 — Register용 CanvasGroup 캐시는 씬에 이미 있으므로 GetComponent로 충분), AttachWindow의 AddComponent·Build(:817-840 — GetComponent 취득으로 대체), BuildSettings/BuildLog/ApplyWindow/ApplyPanelLight 호출(:336-362), HideTraySupersededButtons·CompactAlertButtons·HideChild(:535-606), InstallIndependentPopups의 구조 변형부(재부모화·풀스트레치·Restyle·RestyleLock·SetAsLastSibling — ✕/가이드/TopBoundary 배선만 남김), ReshapeIconFadeDropdown 옵션 재작성부, 트레이 폴백 블록(:409-441), NormalizeRect/CenterPanel/PreAttachCanvasGroup/DisableIfPresent 헬퍼, 스텁 비활성부.

- [ ] **Step 1: UiRuntimeBootstrap.cs 작성** — 위 유지 목록을 `public static void Install(GameManager gm)` 아래 현행 순서대로 이주. 클래스 주석은 "5차: 베이크 후 순수 런타임 부트스트랩 — 구조·비주얼은 씬이 원천, 여기는 동작 배선만"으로 교체. s_restarting 가드 유지.
- [ ] **Step 2: GameManager 호출부 교체** — `UiRebuildInstaller.Install(this);` → `UiRuntimeBootstrap.Install(this);`
- [ ] **Step 3: UiRebuildInstaller.cs + .meta 삭제**
- [ ] **Step 4: 컴파일 확인** (로그명 `lucia_compile8.log`). Expected: `error CS` 0건. (WideWindowBuilder 등이 아직 남아 있어 컴파일된다 — 파일 삭제는 Task 9.)
- [ ] **Step 5: 에디터 플레이 모드 스모크 (사용자 협조)** — 배치로는 플레이 모드 UI 확인 불가. 사용자에게 요청: 에디터 플레이 → F9로 설정창(NavRail 탭 전환·토글 스위치 애니·✕ 닫기), F10으로 로그창(채팅 행·전체 삭제 팝업 ✕), 트레이 없음 확인. 문제 발견 시 여기서 수정 후 재확인.
- [ ] **Step 6: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs.meta Assets/Scripts/ProjectLucia/GUI/GameManager.cs
git rm Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs.meta
git commit -m @'
refactor(client): UiRebuildInstaller → UiRuntimeBootstrap 슬림화 + F9/F10 (5차 T8)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 9: 죽은 파일 일괄 삭제 + 베이크 도구 철거

**Files (Delete, 각 .meta 포함):**
- `Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs` — NavRailSelection은 **T3b(커밋 211f8c8c)에서 이미 전용 파일로 이주 완료** (베이크 직렬화가 파일명 일치를 요구해 순서를 앞당김). 통째 삭제 가능
- `Assets/Scripts/ProjectLucia/GUI/RuntimeReskinner.cs`
- `Assets/Scripts/ProjectLucia/GUI/DarkDialog.cs` (GuideViewer는 자체 구현 — 의존 없음 확인됨)
- `Assets/Scripts/ProjectLucia/Layout/SettingSectionMap.cs` + `Assets/Tests/EditMode/Layout/SettingSectionMapTests.cs` (소비자가 WideWindowBuilder뿐)
- `Assets/Scripts/ProjectLucia/Live2D/Live2DButtonPosition.cs`
- `Assets/Scripts/ProjectLucia/Live2D/CubismHitTest.cs`
- `Assets/Scripts/ProjectLucia/GUI/CanvasBoundsChecker.cs`
- `Assets/Scripts/ProjectLucia/GUI/ScrollbarTrigger.cs`
- `Assets/Prefabs/LogData.prefab`
- `Assets/Editor/UiBake/UiBakeSprites.cs`, `Assets/Editor/UiBake/UiBakeTool.cs` (역할 종료). **`UiSceneAudit.cs`는 존치** — 회귀 그물로 계속 쓴다 (Step 0 참조)
- `Assets/Scripts/ProjectLucia/GUI/UiSprites.cs`의 `InjectBakedCache` (베이크 전용 `#if UNITY_EDITOR` API — 도구와 함께 제거)
- Modify: `Assets/Scripts/ProjectLucia/GUI/WindowChrome.cs` — `Build()` 본문 삭제(베이크 전용이었음), `Title` 필드는 유지(직렬화 값), `CloseButton`/`Awake`/`OnCloseClicked`/`CloseAction`만 남김
- Modify: `Assets/Scripts/ProjectLucia/GUI/WindowResizeGrip.cs` — `Attach()` 정적 팩토리 삭제 (그립 오브젝트는 씬에 있음; 드래그 핸들러·필드는 유지). **주의**: 부트스트랩이 그립 `OnResized`/`ResizeGrips.Add`를 배선해야 하므로 Task 8에서 `settingRt.Find("ResizeGrip")`/`logRt.Find("ResizeGrip")`의 GetComponent로 배선했는지 재확인
- Modify: `Assets/Scripts/ProjectLucia/GUI/ToggleSwitchVisual.cs` — `Apply()`/`BuildInternal()` 구조 생성부 삭제, 런타임부(Refresh/SlideTo/LateUpdate/OnEnable류)만 유지

- [ ] **Step 0: (T7에서 선행 해결)** — 실제 구현된 `UiSceneAudit`은 스텁 4종을 타입 참조가 아니라 `GetType().Name` 문자열로 검사하고, 베이크 에셋 경로도 인라인해 `UiBakeSprites` 의존을 끊었다. 따라서 T9의 소스 삭제 후에도 컴파일된다. **감사 파일은 삭제하지 말고 남긴다** (`Assets/Editor/UiBake/`에서 `UiSceneAudit.cs`만 존치, 나머지 베이크 도구는 삭제). T9 완료 후 감사를 재실행해 PASS를 확인하는 것이 이 태스크의 합격 기준이다.

- [ ] **Step 1: (T3b로 선행 완료)** — NavRailSelection은 이미 전용 파일 `Assets/Scripts/ProjectLucia/GUI/NavRailSelection.cs`에 있다. 본 태스크에서는 WideWindowBuilder.cs를 통째 삭제하면 된다. 감사(T7 재실행)의 Missing Script 0건 확인은 유지.
- [ ] **Step 2: 삭제 실행 + 수정 3종 적용**
- [ ] **Step 3: 컴파일 + EditMode 테스트 배치 실행** — Expected: 컴파일 0 에러, **111 테스트 통과** (116 − SettingSectionMapTests 5).
- [ ] **Step 4: 감사 재실행** (UiSceneAudit 삭제 전 마지막 실행) — Expected: PASS. 특히 Missing Script 0건 (Step 1 주의사항 검증).
- [ ] **Step 5: 커밋**

```powershell
git rm Assets/Scripts/ProjectLucia/GUI/RuntimeReskinner.cs Assets/Scripts/ProjectLucia/GUI/RuntimeReskinner.cs.meta Assets/Scripts/ProjectLucia/GUI/DarkDialog.cs Assets/Scripts/ProjectLucia/GUI/DarkDialog.cs.meta Assets/Scripts/ProjectLucia/Layout/SettingSectionMap.cs Assets/Scripts/ProjectLucia/Layout/SettingSectionMap.cs.meta Assets/Tests/EditMode/Layout/SettingSectionMapTests.cs Assets/Tests/EditMode/Layout/SettingSectionMapTests.cs.meta Assets/Scripts/ProjectLucia/Live2D/Live2DButtonPosition.cs Assets/Scripts/ProjectLucia/Live2D/Live2DButtonPosition.cs.meta Assets/Scripts/ProjectLucia/Live2D/CubismHitTest.cs Assets/Scripts/ProjectLucia/Live2D/CubismHitTest.cs.meta Assets/Scripts/ProjectLucia/GUI/CanvasBoundsChecker.cs Assets/Scripts/ProjectLucia/GUI/CanvasBoundsChecker.cs.meta Assets/Scripts/ProjectLucia/GUI/ScrollbarTrigger.cs Assets/Scripts/ProjectLucia/GUI/ScrollbarTrigger.cs.meta Assets/Prefabs/LogData.prefab Assets/Prefabs/LogData.prefab.meta
# WideWindowBuilder는 Step 1 결과에 따라 rm 또는 수정 add
git add Assets/Scripts/ProjectLucia/GUI
git rm -r Assets/Editor/UiBake
git commit -m @'
chore(client): 죽은 파일 일괄 삭제 + 베이크 도구 철거 (5차 T9)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 10: 최종 검증

- [ ] **Step 1: 전체 EditMode 테스트** — 111 통과 확인 (명령은 공통 사항 참조).
- [ ] **Step 2: 최종 리뷰** — superpowers:requesting-code-review 스킬로 T1~T9 누적 diff 리뷰.
- [ ] **Step 3: 실빌드 스모크 (사용자)** — 체크리스트:
  1. 에디터: 하이어라키에서 SettingPanel 클릭 → NavRail·카드·BottomBar가 보이는가 (공사의 원래 목적)
  2. 빌드: 트레이 메뉴 전 항목 (설정/로그/마이크/리얼톡/생각/도킹/잠금/가이드/About/비밀번호/초기화/재시작/종료)
  3. 설정창: 탭 5종 전환, 토글 스위치 애니, 슬라이더, 드롭다운(IconFade 2옵션), Ok/Cancel, 리사이즈 그립, ✕
  4. 로그창: 채팅 행, 우클릭 컨텍스트 메뉴, 전체 삭제 팝업 ✕, 피드백 팝업
  5. 팝업: 잠금(트레이) → 잠금 화면 카드, 비밀번호 변경 ✕ 후 입력 정리, 가이드 인앱 뷰어, About, 설정 초기화 확인 팝업
  6. 위성: 말풍선/입력창/이모티콘 배치, 휠 줌, 드래그, 상태등 도킹 토글
  7. 삭제 확인: 캐릭터 곁 아이콘 5개 부재, 전원 메뉴 부재(트레이 직행만), FrameCounter 이상 무
- [ ] **Step 4: 메모리 갱신** — `lucia-live2d-ui-rebuild` 메모리에 5차 결과 추가.

## 리스크 노트 (실행 중 판단 기준)

- **PowerController 팝업 삭제**는 "NavFooter 삭제로 도달 불가" 논리에 근거한다. T6 실행 전 씬에서 `PowerController` 팝업을 여는 UnityEvent(OnSystemMenu 계열)의 발신자가 NavFooter(Lock/Shutdown 버튼)·구 Subject 외에 더 있는지 grep으로 재확인하라: `grep -n "OnSystemMenu\|TurnShutdownMenu\|TurnRebooterMenu" Assets/Scenes/MainScene.unity` — 발신 오브젝트가 삭제 대상 외라면 삭제를 보류하고 사용자에게 보고.
- **`Windows/PowerController` 매니저 GO**(스크립트)는 이번에 삭제하지 않는다 — 팝업 삭제 후 죽었는지 T10에서 참조 재분석해 후속 정리 후보로 보고만.
- **AlartDimmerLock**은 LockController 경로(OnLockAlertDimmer)가 살아 있으므로 유지.
- 베이크 재실행이 필요하면 반드시 `git checkout -- Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject/SidePanel.prefab` 후 처음부터 — 이중 베이크 금지 (Reskinner는 우연히 멱등이지만 삭제 로직·Ensure는 검증 안 됨).
