# Live2D UI 전면 재구축 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 월드스페이스 캔버스 추종 구조를 폐기하고, 스크린 오버레이 + 위성 슬롯 레이아웃 엔진 + 실루엣 히트 판정으로 Live2D 마스코트 UI를 재구축한다.

**Architecture:** 순수 C# 레이아웃 솔버(`ProjectLucia.Layout` 어셈블리, EditMode 테스트 가능)가 캐릭터 스크린 바운드를 입력받아 위성 UI 좌표를 계산하고, MonoBehaviour 컨트롤러들이 매 프레임 적용한다. 씬 수술을 피하기 위해 캔버스 전환·컴포넌트 추가·구 컴포넌트 비활성은 전부 런타임 설치기(`UiRebuildInstaller`)가 수행한다. 스펙: `docs/superpowers/specs/2026-08-09-live2d-ui-rebuild-design.md`

**Tech Stack:** Unity 6000.3.5f2, Live2D Cubism SDK(Assets/Live2D, 원본 무수정), NUnit(EditMode), Win32 P/Invoke(기존 TransparentApp 유지)

---

## 실행 환경 주의사항 (모든 태스크 공통)

- **작업 디렉터리:** `C:\Users\USERNAME\Documents\GitHub\ProjectLucia` (이하 상대 경로)
- **git:** 리포 루트가 홈 디렉터리라 커밋이 느리다. Bash 타임아웃을 300000ms로 지정할 것. `git add`는 반드시 상대 경로.
- **Unity CLI:** 배치모드 실행 전 Unity 에디터가 이 프로젝트를 열고 있으면 실패한다. 실행 전 확인: `Get-Process Unity -ErrorAction SilentlyContinue`. 열려 있으면 사용자에게 닫아달라고 요청.
- **컴파일 검증 (PowerShell):**
  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -logFile "$env:TEMP\lucia-compile.log"
  Select-String -Path "$env:TEMP\lucia-compile.log" -Pattern "error CS" | Select-Object -First 20
  ```
  기대: "error CS" 매치 0건. (신규 .cs의 .meta 파일도 이 실행이 생성한다 — 생성된 .meta는 해당 커밋에 포함할 것)
- **EditMode 테스트 (PowerShell):**
  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"
  Select-String -Path "$env:TEMP\lucia-tests.xml" -Pattern 'result="Failed"' | Select-Object -First 5
  [regex]::Match((Get-Content "$env:TEMP\lucia-tests.xml" -Raw), 'total="(\d+)" passed="(\d+)" failed="(\d+)"').Groups | Select-Object -Skip 1 -First 3 -ExpandProperty Value
  ```
  기대: failed=0. 참고로 기존 Audio 테스트들도 함께 돈다(전부 통과 유지 확인).
  **기지 실패 예외:** 서드파티 `Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest` 1건은 본 작업 이전부터 실패하던 테스트다(2026-08-09 T1에서 실측). 이 1건만 실패면 합격으로 취급하고, 그 외 실패는 전부 결함이다.
- **좌표 규약:** 모든 솔버 좌표는 Unity 스크린 픽셀(원점 좌하단, +y 위). `Rect(x, y, w, h)`의 (x,y)는 좌하단 모서리.

## 파일 구조 (전체 조감)

```
Assets/Scripts/ProjectLucia/Layout/                  ← 신규 어셈블리 (순수 계산, 테스트 대상)
  ProjectLucia.Layout.asmdef
  LayoutTypes.cs            입력/출력 구조체, HorizontalSide enum
  SatelliteLayoutSolver.cs  방향 판정·SPEECH 스택·ICONS 배치·클램프
  ScaleMath.cs              곱셈 스케일·발밑 보정·구값 마이그레이션
  IconVisibilityJudge.cs    근접 표시 상태머신(지연 숨김)
Assets/Scripts/ProjectLucia/GUI/                     ← Assembly-CSharp (기존 폴더)
  UiRebuildInstaller.cs     런타임 설치기: 캔버스 전환·컴포넌트 추가·구 컴포넌트 비활성
  SatelliteLayoutEngine.cs  솔버 결과를 RectTransform에 적용
  ClickThroughController.cs 실루엣 ∪ UI Rect → TransparentApp 토글
  IconVisibilityController.cs 근접 페이드 (Judge 사용)
  DraggableWindow.cs        설정/로그 독립 창 드래그+위치 저장
Assets/Scripts/ProjectLucia/Live2D/
  CharacterScreenBoundsProvider.cs  월드 바운드 → 스크린 Rect
  CharacterHitService.cs    2단계 실루엣 히트 (AABB → 삼각형)
  CharacterDragController.cs 드래그 이동(자유 범위)
  CharacterScaleController.cs 휠 줌+슬라이더, 발밑 고정
  CharacterProfile.cs       ScriptableObject: 파츠 그룹→모션 매핑
Assets/Tests/EditMode/
  ProjectLucia.Layout.Tests.asmdef
  SatelliteLayoutSolverTests.cs
  ScaleMathTests.cs
  IconVisibilityJudgeTests.cs
수정: GameManager.cs, SideBarManager.cs, ScrollbarTrigger.cs, FadeController.cs,
      PanelManager.cs, EmotialController.cs
스텁화(로직 제거·직렬화 필드 유지 — 씬 missing script 방지):
      Live2DButtonPosition.cs, CanvasBoundsChecker.cs, CubismHitTest.cs
```

---

### Task 1: ProjectLucia.Layout 어셈블리 골격 + 타입 정의

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/ProjectLucia.Layout.asmdef`
- Create: `Assets/Scripts/ProjectLucia/Layout/LayoutTypes.cs`
- Create: `Assets/Tests/EditMode/Layout/ProjectLucia.Layout.Tests.asmdef`

- [ ] **Step 1: asmdef 두 개 작성**

`Assets/Scripts/ProjectLucia/Layout/ProjectLucia.Layout.asmdef`:
```json
{
    "name": "ProjectLucia.Layout",
    "rootNamespace": "ProjectLucia.Layout",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

`Assets/Tests/EditMode/Layout/ProjectLucia.Layout.Tests.asmdef`:
```json
{
    "name": "ProjectLucia.Layout.Tests",
    "rootNamespace": "ProjectLucia.Layout.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Layout"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: LayoutTypes.cs 작성**

```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    public enum HorizontalSide
    {
        Left,
        Right
    }

    /// <summary>솔버 입력. 모든 좌표는 스크린 픽셀(원점 좌하단).</summary>
    public struct LayoutInput
    {
        public Rect CharacterRect;
        public Vector2 ScreenSize;

        public bool EmotionVisible;
        public Vector2 EmotionSize;
        public bool BubbleVisible;
        public Vector2 BubbleSize;
        public bool InputVisible;
        public Vector2 InputSize;

        public int IconCount;
        public Vector2 IconCellSize;
        public Vector2 StatusSize;

        public bool HasPreviousSide;
        public HorizontalSide PreviousSpeechSide;

        public float Spacing;
        public float EdgeMargin;
    }

    public struct LayoutResult
    {
        public HorizontalSide SpeechSide;
        public Rect EmotionRect;
        public Rect BubbleRect;
        public Rect InputRect;
        public Rect[] IconRects;
        public Rect StatusRect;
        public bool IconsHorizontal;
    }
}
```

- [ ] **Step 3: 컴파일 검증**

공통 컴파일 명령 실행. 기대: error CS 0건, 신규 파일 4개의 .meta 생성됨.

- [ ] **Step 4: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout Assets/Tests/EditMode/Layout/ProjectLucia.Layout.Tests.asmdef Assets/Tests/EditMode/Layout/ProjectLucia.Layout.Tests.asmdef.meta
git commit -m "feat(client): ProjectLucia.Layout 어셈블리 신설 — 위성 레이아웃 타입 정의"
```

---

### Task 2: SatelliteLayoutSolver — 열린 방향 판정 (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs`
- Create: `Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Layout.Tests
{
    public class SatelliteLayoutSolverTests
    {
        static LayoutInput BaseInput()
        {
            return new LayoutInput
            {
                ScreenSize = new Vector2(1920f, 1080f),
                CharacterRect = new Rect(860f, 300f, 200f, 480f), // 중앙 부근
                EmotionVisible = true, EmotionSize = new Vector2(64f, 64f),
                BubbleVisible = true, BubbleSize = new Vector2(400f, 220f),
                InputVisible = true, InputSize = new Vector2(400f, 60f),
                IconCount = 5, IconCellSize = new Vector2(50f, 50f),
                StatusSize = new Vector2(121f, 30f),
                Spacing = 8f, EdgeMargin = 8f,
            };
        }

        [Test]
        public void DecideSide_Centered_PrefersRight()
        {
            var input = BaseInput();
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Right));
        }

        [Test]
        public void DecideSide_CharacterAtRightEdge_FlipsLeft()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1700f, 300f, 200f, 480f);
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Left));
        }

        [Test]
        public void DecideSide_Hysteresis_HoldsPreviousSideNearCenter()
        {
            var input = BaseInput();
            // 왼쪽 공간이 근소하게 넓지만(비율 < 1.5) 직전 방향이 Right면 유지
            input.CharacterRect = new Rect(980f, 300f, 200f, 480f); // left=980, right=740
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Right));
        }

        [Test]
        public void DecideSide_Hysteresis_FlipsWhenClearlyWider()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(1500f, 300f, 200f, 480f); // left=1500, right=220
            input.HasPreviousSide = true;
            input.PreviousSpeechSide = HorizontalSide.Right;
            Assert.That(SatelliteLayoutSolver.DecideSpeechSide(input),
                Is.EqualTo(HorizontalSide.Left));
        }
    }
}
```

- [ ] **Step 2: 테스트 실패 확인**

공통 테스트 명령 실행. 기대: 컴파일 에러(FAIL) — `SatelliteLayoutSolver` 미정의.

- [ ] **Step 3: 최소 구현**

`Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>위성 UI 배치 계산. 상태 없는 순수 함수 집합.</summary>
    public static class SatelliteLayoutSolver
    {
        /// <summary>직전 방향을 뒤집으려면 반대쪽 공간이 이 배율 이상 넓어야 한다.</summary>
        public const float HysteresisRatio = 1.5f;

        public static HorizontalSide DecideSpeechSide(in LayoutInput input)
        {
            float leftSpace = input.CharacterRect.xMin;
            float rightSpace = input.ScreenSize.x - input.CharacterRect.xMax;

            if (!input.HasPreviousSide)
                return rightSpace >= leftSpace ? HorizontalSide.Right : HorizontalSide.Left;

            if (input.PreviousSpeechSide == HorizontalSide.Right)
                return leftSpace > rightSpace * HysteresisRatio
                    ? HorizontalSide.Left : HorizontalSide.Right;

            return rightSpace > leftSpace * HysteresisRatio
                ? HorizontalSide.Right : HorizontalSide.Left;
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

공통 테스트 명령 실행. 기대: failed=0, `SatelliteLayoutSolverTests` 4건 통과.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs.meta Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs.meta
git commit -m "feat(client): 위성 레이아웃 방향 판정 — 히스테리시스 포함"
```

---

### Task 3: SatelliteLayoutSolver — SPEECH 클러스터 스택 배치 + 클램프 (TDD)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs`
- Modify: `Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`SatelliteLayoutSolverTests.cs`의 클래스 안에 추가:
```csharp
        static void AssertInsideScreen(Rect r, Vector2 screen, string label)
        {
            Assert.That(r.xMin, Is.GreaterThanOrEqualTo(0f), label + " xMin");
            Assert.That(r.yMin, Is.GreaterThanOrEqualTo(0f), label + " yMin");
            Assert.That(r.xMax, Is.LessThanOrEqualTo(screen.x), label + " xMax");
            Assert.That(r.yMax, Is.LessThanOrEqualTo(screen.y), label + " yMax");
        }

        [Test]
        public void Speech_Centered_StacksRightOfCharacter_TopAligned()
        {
            var input = BaseInput();
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Right));
            // 스택 x = 캐릭터 오른쪽 + spacing
            Assert.That(r.EmotionRect.xMin, Is.EqualTo(input.CharacterRect.xMax + input.Spacing).Within(0.01f));
            Assert.That(r.BubbleRect.xMin, Is.EqualTo(r.EmotionRect.xMin).Within(0.01f));
            Assert.That(r.InputRect.xMin, Is.EqualTo(r.EmotionRect.xMin).Within(0.01f));
            // 위에서부터 Emotion → Bubble → Input 순서
            Assert.That(r.EmotionRect.yMin, Is.GreaterThan(r.BubbleRect.yMax - 0.01f));
            Assert.That(r.BubbleRect.yMin, Is.GreaterThan(r.InputRect.yMax - 0.01f));
            // 스택 상단 = 캐릭터 상단
            Assert.That(r.EmotionRect.yMax, Is.EqualTo(input.CharacterRect.yMax).Within(0.01f));
        }

        [Test]
        public void Speech_BottomRightCorner_FullyOnScreen()
        {
            var input = BaseInput();
            // 캐릭터가 우측 하단 밖으로 반쯤 나간 상태 ("가슴까지만 보이게")
            input.CharacterRect = new Rect(1800f, -240f, 200f, 480f);
            var r = SatelliteLayoutSolver.Solve(input);

            Assert.That(r.SpeechSide, Is.EqualTo(HorizontalSide.Left));
            AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion");
            AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble");
            AssertInsideScreen(r.InputRect, input.ScreenSize, "input");
        }

        [Test]
        public void Speech_TopEdge_ClampedDown()
        {
            var input = BaseInput();
            input.CharacterRect = new Rect(860f, 900f, 200f, 480f); // 상단 이탈
            var r = SatelliteLayoutSolver.Solve(input);
            AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion");
            AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble");
            AssertInsideScreen(r.InputRect, input.ScreenSize, "input");
        }

        [Test]
        public void Speech_HiddenElements_AreSkippedInStack()
        {
            var input = BaseInput();
            input.EmotionVisible = false;
            var r = SatelliteLayoutSolver.Solve(input);
            // 이모지가 없으면 말풍선이 스택 최상단
            Assert.That(r.BubbleRect.yMax, Is.EqualTo(input.CharacterRect.yMax).Within(0.01f));
        }
```

- [ ] **Step 2: 테스트 실패 확인**

기대: 컴파일 에러 — `Solve` 미정의.

- [ ] **Step 3: 구현**

`SatelliteLayoutSolver.cs`의 클래스 안에 추가:
```csharp
        public static LayoutResult Solve(in LayoutInput input)
        {
            var side = DecideSpeechSide(input);
            var result = new LayoutResult { SpeechSide = side };
            PlaceSpeechCluster(input, side, ref result);
            PlaceIcons(input, side, ref result);
            return result;
        }

        static void PlaceSpeechCluster(in LayoutInput input, HorizontalSide side, ref LayoutResult result)
        {
            float stackWidth = 0f;
            float stackHeight = 0f;
            if (input.EmotionVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.EmotionSize.x);
                stackHeight += input.EmotionSize.y + input.Spacing;
            }
            if (input.BubbleVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.BubbleSize.x);
                stackHeight += input.BubbleSize.y + input.Spacing;
            }
            if (input.InputVisible)
            {
                stackWidth = Mathf.Max(stackWidth, input.InputSize.x);
                stackHeight += input.InputSize.y + input.Spacing;
            }
            if (stackHeight > 0f) stackHeight -= input.Spacing;

            float x = side == HorizontalSide.Right
                ? input.CharacterRect.xMax + input.Spacing
                : input.CharacterRect.xMin - input.Spacing - stackWidth;
            x = Mathf.Clamp(x, input.EdgeMargin,
                Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - stackWidth));

            float top = Mathf.Clamp(input.CharacterRect.yMax,
                input.EdgeMargin + stackHeight, input.ScreenSize.y - input.EdgeMargin);

            float y = top;
            if (input.EmotionVisible)
            {
                y -= input.EmotionSize.y;
                result.EmotionRect = new Rect(x, y, input.EmotionSize.x, input.EmotionSize.y);
                y -= input.Spacing;
            }
            if (input.BubbleVisible)
            {
                y -= input.BubbleSize.y;
                result.BubbleRect = new Rect(x, y, input.BubbleSize.x, input.BubbleSize.y);
                y -= input.Spacing;
            }
            if (input.InputVisible)
            {
                y -= input.InputSize.y;
                result.InputRect = new Rect(x, y, input.InputSize.x, input.InputSize.y);
            }
        }

        static void PlaceIcons(in LayoutInput input, HorizontalSide speechSide, ref LayoutResult result)
        {
            // Task 4에서 구현. 지금은 빈 배열만.
            result.IconRects = new Rect[Mathf.Max(0, input.IconCount)];
        }
```

- [ ] **Step 4: 테스트 통과 확인**

기대: failed=0 (Solver 테스트 8건).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs
git commit -m "feat(client): SPEECH 클러스터 스택 배치 — 플립·클램프·가시성 스킵"
```

---

### Task 4: SatelliteLayoutSolver — ICONS/STATUS 배치 (TDD)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs`
- Modify: `Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        [Test]
        public void Icons_OppositeSideOfSpeech_VerticalStack()
        {
            var input = BaseInput();
            var r = SatelliteLayoutSolver.Solve(input); // speech=Right → icons=Left
            Assert.That(r.IconsHorizontal, Is.False);
            Assert.That(r.IconRects.Length, Is.EqualTo(5));
            // 캐릭터 왼쪽에 세로 스택
            Assert.That(r.IconRects[0].xMax,
                Is.EqualTo(input.CharacterRect.xMin - input.Spacing).Within(0.01f));
            for (int i = 1; i < r.IconRects.Length; i++)
                Assert.That(r.IconRects[i].yMax, Is.LessThan(r.IconRects[i - 1].yMin + 0.01f));
            // STATUS는 아이콘 스택 위
            Assert.That(r.StatusRect.yMin, Is.GreaterThan(r.IconRects[0].yMax - 0.01f));
        }

        [Test]
        public void Icons_NoSideSpace_SwitchesHorizontal()
        {
            var input = BaseInput();
            // 캐릭터가 왼쪽 벽에 붙음 → speech=Right, icons=Left인데 왼쪽 공간 없음
            input.CharacterRect = new Rect(0f, 300f, 200f, 480f);
            var r = SatelliteLayoutSolver.Solve(input);
            Assert.That(r.IconsHorizontal, Is.True);
            for (int i = 0; i < r.IconRects.Length; i++)
                AssertInsideScreen(r.IconRects[i], input.ScreenSize, "icon" + i);
            AssertInsideScreen(r.StatusRect, input.ScreenSize, "status");
        }

        [Test]
        public void Icons_AllRectsInsideScreen_AtEveryCorner()
        {
            var corners = new[]
            {
                new Rect(-100f, -240f, 200f, 480f),
                new Rect(1820f, -240f, 200f, 480f),
                new Rect(-100f, 840f, 200f, 480f),
                new Rect(1820f, 840f, 200f, 480f),
            };
            foreach (var c in corners)
            {
                var input = BaseInput();
                input.CharacterRect = c;
                var r = SatelliteLayoutSolver.Solve(input);
                for (int i = 0; i < r.IconRects.Length; i++)
                    AssertInsideScreen(r.IconRects[i], input.ScreenSize, "icon" + i + " at " + c);
                AssertInsideScreen(r.StatusRect, input.ScreenSize, "status at " + c);
                AssertInsideScreen(r.BubbleRect, input.ScreenSize, "bubble at " + c);
                AssertInsideScreen(r.InputRect, input.ScreenSize, "input at " + c);
                AssertInsideScreen(r.EmotionRect, input.ScreenSize, "emotion at " + c);
            }
        }
```

- [ ] **Step 2: 테스트 실패 확인**

기대: `Icons_*` 3건 FAIL (PlaceIcons가 빈 Rect만 반환).

- [ ] **Step 3: PlaceIcons 본 구현으로 교체**

Task 3에서 만든 스텁 `PlaceIcons` 전체를 다음으로 교체:
```csharp
        static void PlaceIcons(in LayoutInput input, HorizontalSide speechSide, ref LayoutResult result)
        {
            int n = Mathf.Max(0, input.IconCount);
            result.IconRects = new Rect[n];
            if (n == 0)
            {
                result.StatusRect = new Rect(input.EdgeMargin, input.EdgeMargin,
                    input.StatusSize.x, input.StatusSize.y);
                return;
            }

            float cellW = input.IconCellSize.x;
            float cellH = input.IconCellSize.y;
            var iconSide = speechSide == HorizontalSide.Right
                ? HorizontalSide.Left : HorizontalSide.Right;

            float sideSpace = iconSide == HorizontalSide.Left
                ? input.CharacterRect.xMin
                : input.ScreenSize.x - input.CharacterRect.xMax;
            bool horizontal = sideSpace < cellW + input.Spacing + input.EdgeMargin;
            result.IconsHorizontal = horizontal;

            if (!horizontal)
            {
                float stackHeight = input.StatusSize.y + input.Spacing
                    + n * cellH + (n - 1) * input.Spacing;
                float x = iconSide == HorizontalSide.Left
                    ? input.CharacterRect.xMin - input.Spacing - cellW
                    : input.CharacterRect.xMax + input.Spacing;
                x = Mathf.Clamp(x, input.EdgeMargin,
                    input.ScreenSize.x - input.EdgeMargin - cellW);
                float top = Mathf.Clamp(input.CharacterRect.yMax,
                    input.EdgeMargin + stackHeight, input.ScreenSize.y - input.EdgeMargin);

                float statusX = Mathf.Clamp(x, input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - input.StatusSize.x));
                result.StatusRect = new Rect(statusX, top - input.StatusSize.y,
                    input.StatusSize.x, input.StatusSize.y);

                float y = top - input.StatusSize.y - input.Spacing;
                for (int i = 0; i < n; i++)
                {
                    y -= cellH;
                    result.IconRects[i] = new Rect(x, y, cellW, cellH);
                    y -= input.Spacing;
                }
            }
            else
            {
                float rowWidth = n * cellW + (n - 1) * input.Spacing;
                float x0 = Mathf.Clamp(input.CharacterRect.center.x - rowWidth / 2f,
                    input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - rowWidth));

                bool above = input.ScreenSize.y - input.CharacterRect.yMax
                    >= cellH + input.StatusSize.y + 2f * input.Spacing + input.EdgeMargin;
                float rowY = above
                    ? Mathf.Min(input.CharacterRect.yMax + input.Spacing,
                        input.ScreenSize.y - input.EdgeMargin - cellH)
                    : Mathf.Max(input.CharacterRect.yMin - input.Spacing - cellH, input.EdgeMargin);
                rowY = Mathf.Clamp(rowY, input.EdgeMargin,
                    input.ScreenSize.y - input.EdgeMargin - cellH);

                for (int i = 0; i < n; i++)
                    result.IconRects[i] = new Rect(x0 + i * (cellW + input.Spacing), rowY, cellW, cellH);

                float statusY = above
                    ? rowY + cellH + input.Spacing
                    : rowY - input.Spacing - input.StatusSize.y;
                statusY = Mathf.Clamp(statusY, input.EdgeMargin,
                    input.ScreenSize.y - input.EdgeMargin - input.StatusSize.y);
                float statusX2 = Mathf.Clamp(x0, input.EdgeMargin,
                    Mathf.Max(input.EdgeMargin, input.ScreenSize.x - input.EdgeMargin - input.StatusSize.x));
                result.StatusRect = new Rect(statusX2, statusY, input.StatusSize.x, input.StatusSize.y);
            }
        }
```

- [ ] **Step 4: 테스트 통과 확인**

기대: failed=0 (Solver 테스트 11건).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/SatelliteLayoutSolver.cs Assets/Tests/EditMode/Layout/SatelliteLayoutSolverTests.cs
git commit -m "feat(client): 아이콘/상태등 슬롯 배치 — 반대편 세로 스택, 공간 부족 시 가로 전환"
```

---

### Task 5: ScaleMath — 곱셈 스케일·발밑 보정·마이그레이션 (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/ScaleMath.cs`
- Create: `Assets/Tests/EditMode/Layout/ScaleMathTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/ScaleMathTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Layout.Tests
{
    public class ScaleMathTests
    {
        [Test]
        public void SliderRoundTrip_IsIdentity()
        {
            foreach (var s in new[] { 0f, 0.25f, 0.5f, 1f })
                Assert.That(ScaleMath.FactorToSlider(ScaleMath.SliderToFactor(s)),
                    Is.EqualTo(s).Within(1e-4f));
        }

        [Test]
        public void SliderToFactor_CoversRange()
        {
            Assert.That(ScaleMath.SliderToFactor(0f), Is.EqualTo(ScaleMath.MinFactor));
            Assert.That(ScaleMath.SliderToFactor(1f), Is.EqualTo(ScaleMath.MaxFactor));
        }

        [Test]
        public void ApplyWheel_UpIncreases_DownDecreases_Clamped()
        {
            Assert.That(ScaleMath.ApplyWheel(1f, 1f), Is.GreaterThan(1f));
            Assert.That(ScaleMath.ApplyWheel(1f, -1f), Is.LessThan(1f));
            Assert.That(ScaleMath.ApplyWheel(ScaleMath.MaxFactor, 10f),
                Is.EqualTo(ScaleMath.MaxFactor));
            Assert.That(ScaleMath.ApplyWheel(ScaleMath.MinFactor, -10f),
                Is.EqualTo(ScaleMath.MinFactor));
        }

        [Test]
        public void MigrateLegacy_ZeroSize_IsFactorOne()
        {
            // 구식: scale = original + size*150. size=0 → 원본 크기 = factor 1
            Assert.That(ScaleMath.MigrateLegacy(0f, 1000f), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void MigrateLegacy_MatchesLegacyFormula_AndClamps()
        {
            // original=1000, size=4 → (1000 + 4*150)/1000 = 1.6
            Assert.That(ScaleMath.MigrateLegacy(4f, 1000f), Is.EqualTo(1.6f).Within(1e-4f));
            // 극단값은 [Min, Max]로 클램프
            Assert.That(ScaleMath.MigrateLegacy(100f, 1000f), Is.EqualTo(ScaleMath.MaxFactor));
        }

        [Test]
        public void PreserveFoot_KeepsFootWorldPositionFixed()
        {
            var pivot = new Vector3(3f, 7f, 0f);
            var footOffsetAtUnit = new Vector3(0f, -2.5f, 0f);
            float oldScale = 1.0f, newScale = 1.8f;

            var newPivot = ScaleMath.PreserveFoot(pivot, footOffsetAtUnit, oldScale, newScale);

            var footBefore = pivot + footOffsetAtUnit * oldScale;
            var footAfter = newPivot + footOffsetAtUnit * newScale;
            Assert.That(Vector3.Distance(footBefore, footAfter), Is.LessThan(1e-4f));
        }
    }
}
```

- [ ] **Step 2: 테스트 실패 확인**

기대: 컴파일 에러 — `ScaleMath` 미정의.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Layout/ScaleMath.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>캐릭터 스케일 계산. 곱셈식 factor 기반 (구 가산식 대체).</summary>
    public static class ScaleMath
    {
        public const float MinFactor = 0.3f;
        public const float MaxFactor = 3.0f;

        /// <summary>휠 1스텝당 배율.</summary>
        public const float WheelStepRatio = 1.1f;

        public static float SliderToFactor(float slider01)
        {
            return Mathf.Lerp(MinFactor, MaxFactor, Mathf.Clamp01(slider01));
        }

        public static float FactorToSlider(float factor)
        {
            return Mathf.InverseLerp(MinFactor, MaxFactor, factor);
        }

        public static float ApplyWheel(float factor, float wheelSteps)
        {
            return Mathf.Clamp(factor * Mathf.Pow(WheelStepRatio, wheelSteps),
                MinFactor, MaxFactor);
        }

        /// <summary>
        /// 구 저장값(live2dSizeValue, 구식 scale = originalScale + size*150)을
        /// 신 factor로 변환. originalScale은 부팅 시 캡처한 모델 원본 localScale.x.
        /// </summary>
        public static float MigrateLegacy(float legacySizeValue, float originalScale)
        {
            if (originalScale <= 0f) return 1f;
            float legacyScale = originalScale + legacySizeValue * 150f;
            return Mathf.Clamp(legacyScale / originalScale, MinFactor, MaxFactor);
        }

        /// <summary>
        /// 스케일 변경 후에도 발밑 월드 좌표가 고정되도록 피벗 위치를 보정.
        /// footWorld = pivot + footOffsetAtUnit * scale 이 불변이 되게 한다.
        /// </summary>
        public static Vector3 PreserveFoot(Vector3 pivotPos, Vector3 footOffsetAtUnitScale,
            float oldScale, float newScale)
        {
            return pivotPos + footOffsetAtUnitScale * (oldScale - newScale);
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

기대: failed=0.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/ScaleMath.cs Assets/Scripts/ProjectLucia/Layout/ScaleMath.cs.meta Assets/Tests/EditMode/Layout/ScaleMathTests.cs Assets/Tests/EditMode/Layout/ScaleMathTests.cs.meta
git commit -m "feat(client): 곱셈식 스케일 수학 — 슬라이더/휠/발밑 고정/구값 마이그레이션"
```

---

### Task 6: IconVisibilityJudge — 근접 표시 상태머신 (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/IconVisibilityJudge.cs`
- Create: `Assets/Tests/EditMode/Layout/IconVisibilityJudgeTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/IconVisibilityJudgeTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class IconVisibilityJudgeTests
    {
        [Test]
        public void Enter_ShowsImmediately()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            Assert.That(judge.Update(inProximity: true, now: 10f), Is.True);
        }

        [Test]
        public void Leave_StaysVisibleDuringDelay_ThenHides()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            judge.Update(true, 10f);
            Assert.That(judge.Update(false, 10.3f), Is.True);   // 지연 중
            Assert.That(judge.Update(false, 10.69f), Is.True);  // 아직 지연 중
            Assert.That(judge.Update(false, 10.71f), Is.False); // 지연 만료
        }

        [Test]
        public void ReenterDuringDelay_CancelsHide()
        {
            var judge = new IconVisibilityJudge(hideDelaySeconds: 0.7f);
            judge.Update(true, 10f);
            judge.Update(false, 10.3f);
            judge.Update(true, 10.5f);                          // 재진입
            Assert.That(judge.Update(false, 11.1f), Is.True);   // 10.5+0.7=11.2 전이므로 표시 유지
            Assert.That(judge.Update(false, 11.3f), Is.False);
        }

        [Test]
        public void InitialState_Hidden()
        {
            var judge = new IconVisibilityJudge(0.7f);
            Assert.That(judge.Update(false, 10f), Is.False);
        }
    }
}
```

- [ ] **Step 2: 테스트 실패 확인**

기대: 컴파일 에러 — `IconVisibilityJudge` 미정의.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Layout/IconVisibilityJudge.cs`:
```csharp
namespace ProjectLucia.Layout
{
    /// <summary>
    /// 근접 표시 판정: 진입 즉시 표시, 이탈 후 hideDelay 경과 시 숨김.
    /// 시간은 호출자가 주입(테스트 가능성).
    /// </summary>
    public sealed class IconVisibilityJudge
    {
        readonly float _hideDelay;
        bool _visible;
        float _lastInProximityTime = float.NegativeInfinity;

        public IconVisibilityJudge(float hideDelaySeconds)
        {
            _hideDelay = hideDelaySeconds;
        }

        public bool Update(bool inProximity, float now)
        {
            if (inProximity)
            {
                _lastInProximityTime = now;
                _visible = true;
                return true;
            }
            if (_visible && now - _lastInProximityTime > _hideDelay)
                _visible = false;
            return _visible;
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

기대: failed=0.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/IconVisibilityJudge.cs Assets/Scripts/ProjectLucia/Layout/IconVisibilityJudge.cs.meta Assets/Tests/EditMode/Layout/IconVisibilityJudgeTests.cs Assets/Tests/EditMode/Layout/IconVisibilityJudgeTests.cs.meta
git commit -m "feat(client): 아이콘 근접 표시 상태머신 — 지연 숨김 히스테리시스"
```

---
## MonoBehaviour 태스크 공통 규칙 (Task 7~15)

- 순수 로직은 이미 Layout 어셈블리에서 테스트됨. MonoBehaviour는 **컴파일 검증 + 배선 정확성**이 게이트다. 각 태스크 마지막에 공통 컴파일 명령 실행 → error CS 0건 확인 → 커밋.
- 기존 파일을 수정할 때는 **반드시 파일 전체를 먼저 Read**하고, 아래 "수정 지침"의 앵커(메서드명/필드명)를 실제 코드에서 찾아 적용한다. 조사 시점 줄 번호는 참고용이다.
- 기존 네임스페이스 관행: GUI 폴더 = `ProjectLucia.GUI`, Live2D 폴더 = `ProjectLucia.Live2D`.
- 마우스 입력은 반드시 Legacy Input(`Input.mousePosition`, `Input.GetMouseButton*`, `Input.mouseScrollDelta`)을 쓴다 — 투명 윈도우 호환 때문에 의도된 선택이다. 새 Input System 마우스 API 금지.

### Task 7: CharacterScreenBoundsProvider + SatelliteLayoutEngine + UiRebuildInstaller

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterScreenBoundsProvider.cs`
- Create: `Assets/Scripts/ProjectLucia/GUI/SatelliteLayoutEngine.cs`
- Create: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (초기화 말미에 설치기 호출)

- [ ] **Step 1: CharacterScreenBoundsProvider.cs 작성**

```csharp
using UnityEngine;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// Live2D 모델의 월드 바운드를 매 프레임 1회 스크린 Rect로 계산해 캐시한다.
    /// 다른 모든 컨트롤러는 이 값을 소비한다 (캐릭터 비의존 — 모델 참조만 갈아끼우면 됨).
    /// </summary>
    public class CharacterScreenBoundsProvider : MonoBehaviour
    {
        GameObject _model;
        Camera _cam;
        Renderer[] _renderers;

        public bool HasBounds { get; private set; }
        /// <summary>스크린 픽셀 Rect (원점 좌하단).</summary>
        public Rect ScreenRect { get; private set; }
        /// <summary>월드 바운드 (발밑 계산 등에 사용).</summary>
        public Bounds WorldBounds { get; private set; }
        public Camera Cam => _cam;

        public void Bind(GameObject model, Camera cam)
        {
            _model = model;
            _cam = cam;
            _renderers = model != null ? model.GetComponentsInChildren<Renderer>(true) : null;
            HasBounds = false;
        }

        void Update()
        {
            Recalculate();
        }

        /// <summary>드래그/스케일 직후 같은 프레임에 최신값이 필요할 때 직접 호출.</summary>
        public void Recalculate()
        {
            HasBounds = false;
            if (_model == null || _cam == null || _renderers == null) return;

            var has = false;
            var bounds = new Bounds();
            foreach (var r in _renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!has) return;

            WorldBounds = bounds;
            var min = bounds.min;
            var max = bounds.max;
            // 8코너 투영 (원근 카메라 대응)
            Vector2 sMin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 sMax = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                var s = _cam.WorldToScreenPoint(corner);
                sMin = Vector2.Min(sMin, s);
                sMax = Vector2.Max(sMax, s);
            }
            ScreenRect = Rect.MinMaxRect(sMin.x, sMin.y, sMax.x, sMax.y);
            HasBounds = true;
        }
    }
}
```

- [ ] **Step 2: SatelliteLayoutEngine.cs 작성**

```csharp
using ProjectLucia.Layout;
using ProjectLucia.Live2D;
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>
    /// 매 프레임 솔버를 호출해 위성 UI(RectTransform)를 스크린 좌표에 배치한다.
    /// 전제: 오버레이 캔버스, 각 요소는 pivot/anchor (0,0)으로 정규화됨(설치기 담당).
    /// </summary>
    public class SatelliteLayoutEngine : MonoBehaviour
    {
        public RectTransform Emotion;   // ThinkPanel
        public RectTransform Bubble;    // TalkingPanel
        public RectTransform InputField; // TextInput
        public RectTransform Status;    // StatusPanel
        public RectTransform[] Icons;   // OptionPanel의 버튼들 (개별 배치)

        public CharacterScreenBoundsProvider BoundsProvider;
        public float Spacing = 8f;
        public float EdgeMargin = 8f;
        /// <summary>캐릭터 스케일 factor에 연동되는 위성 UI 배율 (ScaleController가 갱신).</summary>
        public float UiScale = 1f;

        HorizontalSide _prevSide;
        bool _hasPrev;

        public HorizontalSide CurrentSpeechSide => _prevSide;

        void LateUpdate()
        {
            if (BoundsProvider == null || !BoundsProvider.HasBounds) return;

            float uiScale = Mathf.Clamp(UiScale, 0.6f, 1.4f);
            var input = new LayoutInput
            {
                CharacterRect = BoundsProvider.ScreenRect,
                ScreenSize = new Vector2(Screen.width, Screen.height),
                EmotionVisible = IsShown(Emotion),
                EmotionSize = ScaledSize(Emotion, uiScale),
                BubbleVisible = IsShown(Bubble),
                BubbleSize = ScaledSize(Bubble, uiScale),
                InputVisible = IsShown(InputField),
                InputSize = ScaledSize(InputField, uiScale),
                IconCount = Icons != null ? Icons.Length : 0,
                IconCellSize = Icons != null && Icons.Length > 0
                    ? ScaledSize(Icons[0], uiScale) : Vector2.zero,
                StatusSize = ScaledSize(Status, uiScale),
                HasPreviousSide = _hasPrev,
                PreviousSpeechSide = _prevSide,
                Spacing = Spacing * uiScale,
                EdgeMargin = EdgeMargin,
            };
            var result = SatelliteLayoutSolver.Solve(input);

            ApplyScale(Emotion, uiScale); Apply(Emotion, result.EmotionRect);
            ApplyScale(Bubble, uiScale); Apply(Bubble, result.BubbleRect);
            ApplyScale(InputField, uiScale); Apply(InputField, result.InputRect);
            ApplyScale(Status, uiScale); Apply(Status, result.StatusRect);
            if (Icons != null)
                for (int i = 0; i < Icons.Length && i < result.IconRects.Length; i++)
                {
                    ApplyScale(Icons[i], uiScale);
                    Apply(Icons[i], result.IconRects[i]);
                }

            _prevSide = result.SpeechSide;
            _hasPrev = true;
        }

        static bool IsShown(RectTransform rt)
        {
            return rt != null && rt.gameObject.activeInHierarchy;
        }

        static Vector2 ScaledSize(RectTransform rt, float scale)
        {
            return rt != null ? rt.rect.size * scale : Vector2.zero;
        }

        static void Apply(RectTransform rt, Rect rect)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return;
            // 오버레이 캔버스 + pivot(0,0): position = 스크린 픽셀 좌하단
            rt.position = new Vector3(rect.x, rect.y, 0f);
        }

        static void ApplyScale(RectTransform rt, float scale)
        {
            if (rt == null) return;
            rt.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
```

- [ ] **Step 3: UiRebuildInstaller.cs 작성**

설치기는 GameManager 초기화 말미에 1회 실행된다. 씬을 편집하지 않고 모든 배선을 코드로 한다.

```csharp
using ProjectLucia.Live2D;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI
{
    /// <summary>
    /// UI 재구축 런타임 설치기. 씬 수정 없이:
    /// 1) TotalCanvas를 Screen Space Overlay로 전환
    /// 2) 위성 UI RectTransform 정규화(pivot/anchor 0,0)
    /// 3) 신규 컨트롤러 AddComponent + 배선
    /// 4) 구 컴포넌트(CubismHitTest 로직/CanvasBoundsChecker/Live2DButtonPosition) 비활성
    /// </summary>
    public static class UiRebuildInstaller
    {
        public static void Install(GameManager gm)
        {
            var panelManager = Object.FindFirstObjectByType<PanelManager>();
            var canvasRect = panelManager.CanvasRect;
            var canvas = canvasRect.GetComponent<Canvas>();
            var cam = Camera.main;

            // 1) 캔버스 전환
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
            canvasRect.localScale = Vector3.one;

            // 2) 위성 요소 수집·정규화
            // 씬 오브젝트 이름은 조사로 확정된 값: TalkingPanel/TextInput/ThinkPanel/
            // StatusPanel/OptionPanel (전부 TotalCanvas 자식)
            var bubble = FindRect(canvasRect, "TalkingPanel");
            var input = FindRect(canvasRect, "TextInput");
            var emotion = FindRect(canvasRect, "ThinkPanel");
            var status = FindRect(canvasRect, "StatusPanel");
            var optionPanel = FindRect(canvasRect, "OptionPanel");

            NormalizeRect(bubble);
            NormalizeRect(input);
            NormalizeRect(emotion);
            NormalizeRect(status);

            // OptionPanel의 자식 버튼들을 개별 위성으로 승격 (레이아웃 그룹 우회)
            var layoutGroup = optionPanel != null
                ? optionPanel.GetComponent<VerticalLayoutGroup>() : null;
            if (layoutGroup != null) layoutGroup.enabled = false;
            RectTransform[] icons;
            if (optionPanel != null)
            {
                icons = new RectTransform[optionPanel.childCount];
                for (int i = 0; i < optionPanel.childCount; i++)
                {
                    icons[i] = (RectTransform)optionPanel.GetChild(i);
                    NormalizeRect(icons[i]);
                }
                NormalizeRect(optionPanel);
            }
            else icons = new RectTransform[0];

            // 3) 신규 컨트롤러 설치
            var host = gm.gameObject;
            var bounds = host.AddComponent<CharacterScreenBoundsProvider>();
            bounds.Bind(gm.Live2DGameObject, cam);

            var engine = host.AddComponent<SatelliteLayoutEngine>();
            engine.BoundsProvider = bounds;
            engine.Emotion = emotion;
            engine.Bubble = bubble;
            engine.InputField = input;
            engine.Status = status;
            engine.Icons = icons;

            // 후속 태스크에서 이 지점에 HitService/ClickThrough/Drag/Scale/IconVisibility
            // 설치 코드를 추가한다. (각 태스크의 수정 지침 참조)

            // 4) 구 시스템 비활성
            DisableIfPresent<CanvasBoundsChecker>(null);
            var legacyButtonPos = gm.Live2DGameObject != null
                ? gm.Live2DGameObject.GetComponentInChildren<Live2DButtonPosition>(true) : null;
            if (legacyButtonPos == null)
                legacyButtonPos = Object.FindFirstObjectByType<Live2DButtonPosition>();
            if (legacyButtonPos != null) legacyButtonPos.enabled = false;
        }

        static RectTransform FindRect(RectTransform root, string childName)
        {
            var t = root.Find(childName);
            if (t == null)
            {
                Debug.LogError($"[UiRebuild] '{childName}'를 TotalCanvas에서 찾지 못함");
                return null;
            }
            return (RectTransform)t;
        }

        /// <summary>pivot/anchor를 (0,0)으로 통일 — 엔진이 rt.position(스크린 픽셀)으로 배치.</summary>
        static void NormalizeRect(RectTransform rt)
        {
            if (rt == null) return;
            var size = rt.rect.size; // 정규화 전 크기 보존
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        static void DisableIfPresent<T>(GameObject scope) where T : MonoBehaviour
        {
            var c = Object.FindFirstObjectByType<T>();
            if (c != null) c.enabled = false;
        }
    }
}
```

- [ ] **Step 4: GameManager 수정**

`GameManager.cs`를 Read. 초기화 시퀀스 말미(조사 기준: `LoadLive2DLocation()` → `DrawLive2dBound()` 호출 부근, 대략 236-237행)에서 `DrawLive2dBound()` 호출 **다음 줄**에 추가:

```csharp
            UiRebuildInstaller.Install(this);
```

주의: `GameManager`가 `ProjectLucia.GUI` 네임스페이스가 아니면 `using ProjectLucia.GUI;` 추가. `Live2DGameObject` 프로퍼티가 public인지 확인(조사 기준 GameManager.cs:32-47에 인스펙터 참조 존재) — private이면 public 프로퍼티로 노출.

- [ ] **Step 5: 컴파일 검증**

공통 컴파일 명령. 기대: error CS 0건.

- [ ] **Step 6: 에디터 플레이 모드 확인 안내 (수동, 선택)**

에디터에서는 투명 윈도우가 동작하지 않지만 레이아웃은 확인 가능하다. 사용자가 원하면: 플레이 → 캐릭터 드래그 후 말풍선/아이콘이 캐릭터를 따라오는지 확인. (자동 검증은 Step 5의 컴파일과 Task 16의 스모크로 대체)

- [ ] **Step 7: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterScreenBoundsProvider.cs* Assets/Scripts/ProjectLucia/GUI/SatelliteLayoutEngine.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs* Assets/Scripts/ProjectLucia/GUI/GameManager.cs
git commit -m "feat(client): 오버레이 캔버스 전환 + 위성 레이아웃 엔진 런타임 설치"
```

---

### Task 8: CharacterHitService — 2단계 실루엣 히트

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterHitService.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: SDK 멤버 확인**

`Assets/Live2D/Cubism/Core/CubismDrawable.cs`를 Read해서 다음 멤버명을 확인:
- 정점 배열: `VertexPositions` (Vector3[], 매 프레임 SDK가 갱신)
- 인덱스 배열: `Indices` (int[], 정적 토폴로지)

이름이 다르면 아래 코드의 해당 참조를 실제 멤버명으로 바꾼다. 또 `Assets/Live2D/Cubism/Framework/Raycasting/CubismRaycastHit.cs`에서 히트 구조체 필드(`Drawable`, `Distance`, `WorldPosition` 또는 `Position`)를 확인해 코드에 반영한다.

- [ ] **Step 2: CharacterHitService.cs 작성**

```csharp
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework.Raycasting;
using UnityEngine;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// 실루엣 히트 판정. 1차: CubismRaycaster AABB(전 드로어블 Precision=BoundingBox 유지,
    /// SDK 빠른 경로). 2차: AABB 통과 후보만 캐시된 인덱스로 삼각형 내부 판정(무할당).
    /// 프레임당 결과 캐시 — 여러 소비자(클릭스루/드래그/터치)가 공유.
    /// </summary>
    public class CharacterHitService : MonoBehaviour
    {
        CubismRaycaster _raycaster;
        Camera _cam;
        readonly CubismRaycastHit[] _hits = new CubismRaycastHit[16];
        readonly Dictionary<CubismDrawable, int[]> _indexCache = new();

        int _cachedFrame = -1;
        Vector2 _cachedPos;
        bool _cachedResult;
        CubismDrawable _cachedDrawable;

        public void Bind(GameObject model, Camera cam)
        {
            _cam = cam;
            _raycaster = model != null ? model.GetComponent<CubismRaycaster>() : null;
            _indexCache.Clear();
            if (model == null) return;

            // 런타임 Precision 통일: AABB 1차 필터로만 쓰므로 BoundingBox 유지가 목적.
            // (씬에 다른 값이 있어도 여기서 정규화 — 캐릭터 교체 시에도 재호출만 하면 됨)
            foreach (var rc in model.GetComponentsInChildren<CubismRaycastable>(true))
                rc.Precision = CubismRaycastablePrecision.BoundingBox;

            foreach (var d in model.GetComponentsInChildren<CubismDrawable>(true))
                _indexCache[d] = d.Indices; // 정적 토폴로지 1회 캐시
        }

        /// <summary>스크린 좌표가 캐릭터 실루엣 위인지. 프레임당 동일 좌표는 캐시.</summary>
        public bool IsPointOnCharacter(Vector2 screenPos)
        {
            return TryHit(screenPos, out _);
        }

        public bool TryHit(Vector2 screenPos, out CubismDrawable drawable)
        {
            if (Time.frameCount == _cachedFrame && (screenPos - _cachedPos).sqrMagnitude < 1f)
            {
                drawable = _cachedDrawable;
                return _cachedResult;
            }

            drawable = null;
            var result = false;
            if (_raycaster != null && _cam != null)
            {
                var ray = _cam.ScreenPointToRay(screenPos);
                var count = _raycaster.Raycast(ray, _hits); // 1차: AABB
                for (int i = 0; i < count; i++)
                {
                    var d = _hits[i].Drawable;
                    if (d == null) continue;
                    if (HitTriangles(d, _hits[i].WorldPosition)) // 2차: 삼각형
                    {
                        drawable = d;
                        result = true;
                        break;
                    }
                }
            }

            _cachedFrame = Time.frameCount;
            _cachedPos = screenPos;
            _cachedResult = result;
            _cachedDrawable = drawable;
            return result;
        }

        bool HitTriangles(CubismDrawable d, Vector3 worldPoint)
        {
            if (!_indexCache.TryGetValue(d, out var indices) || indices == null) return false;
            var verts = d.VertexPositions;
            if (verts == null) return false;
            Vector2 p = d.transform.InverseTransformPoint(worldPoint);

            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector2 a = verts[indices[i]];
                Vector2 b = verts[indices[i + 1]];
                Vector2 c = verts[indices[i + 2]];
                if (PointInTriangle(p, a, b, c)) return true;
            }
            return false;
        }

        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b);
            float d2 = Cross(p, b, c);
            float d3 = Cross(p, c, a);
            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(hasNeg && hasPos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b)
        {
            return (a.x - p.x) * (b.y - p.y) - (a.y - p.y) * (b.x - p.x);
        }
    }
}
```

(`_hits[i].WorldPosition`이 실제로는 `Position`이면 그에 맞춘다 — Step 1에서 확인한 이름 사용.)

- [ ] **Step 3: 설치기에 배선 추가**

`UiRebuildInstaller.Install()`의 "후속 태스크에서 이 지점에" 주석 아래에 추가:
```csharp
            var hit = host.AddComponent<CharacterHitService>();
            hit.Bind(gm.Live2DGameObject, cam);
```

- [ ] **Step 4: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterHitService.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m "feat(client): 2단계 실루엣 히트 서비스 — AABB 필터 + 무할당 삼각형 판정"
```

---

### Task 9: ClickThroughController — 실루엣 ∪ UI Rect 클릭스루

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/ClickThroughController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: 기존 API 확인**

`Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs`를 Read — `Toggle` 멤버(bool)와 `SetWindows()` 시그니처 확인 (조사 기준 TransparentApp.cs:170-186). `Assets/Scripts/ProjectLucia/Capture/SnippingOverlay.cs`에서 `overlayRoot` 멤버 확인.

- [ ] **Step 2: ClickThroughController.cs 작성**

```csharp
using System.Collections.Generic;
using ProjectLucia.Live2D;
using ProjectLucia.Windows;
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>
    /// 창 클릭 가능 영역 = 캐릭터 실루엣 ∪ 표시 중인 UI Rect들.
    /// 기존 CanvasBoundsChecker의 "캔버스 사각형" 판정을 대체한다.
    /// </summary>
    public class ClickThroughController : MonoBehaviour
    {
        public CharacterHitService HitService;
        public TransparentApp App;
        public GameObject SnippingOverlayRoot; // null 허용

        /// <summary>클릭을 받아야 하는 UI 요소 목록 (설치기·각 컨트롤러가 등록).</summary>
        public readonly List<RectTransform> InteractiveRects = new();

        /// <summary>마우스가 현재 UI 위인지 (드래그 게이트로 소비 — 구 IsMouseOverButton 대체).</summary>
        public bool IsPointerOverUi { get; private set; }

        void Update()
        {
            if (App == null) return;
            Vector2 mouse = Input.mousePosition;

            bool overUi = AnyRectContains(mouse);
            IsPointerOverUi = overUi;

            bool interactive =
                (SnippingOverlayRoot != null && SnippingOverlayRoot.activeSelf)
                || overUi
                || (HitService != null && HitService.IsPointOnCharacter(mouse));

            if (App.Toggle != interactive)
            {
                App.Toggle = interactive;
                App.SetWindows();
            }
        }

        bool AnyRectContains(Vector2 screenPos)
        {
            for (int i = 0; i < InteractiveRects.Count; i++)
            {
                var rt = InteractiveRects[i];
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var cg = rt.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha < 0.5f) continue; // 페이드 아웃 상태는 통과
                // 오버레이 캔버스이므로 camera = null
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null))
                    return true;
            }
            return false;
        }
    }
}
```

(`TransparentApp`의 실제 네임스페이스가 `ProjectLucia.Windows`가 아니면 Step 1에서 확인한 것으로 수정.)

- [ ] **Step 3: 설치기에 배선 추가**

`UiRebuildInstaller.Install()`의 HitService 설치 코드 아래에 추가:
```csharp
            var clickThrough = host.AddComponent<ClickThroughController>();
            clickThrough.HitService = hit;
            clickThrough.App = Object.FindFirstObjectByType<TransparentApp>();
            var snipping = Object.FindFirstObjectByType<SnippingOverlay>();
            clickThrough.SnippingOverlayRoot = snipping != null ? snipping.overlayRoot : null;
            // 위성 요소 + 패널 전부 등록
            clickThrough.InteractiveRects.Add(bubble);
            clickThrough.InteractiveRects.Add(input);
            clickThrough.InteractiveRects.Add(emotion);
            clickThrough.InteractiveRects.Add(status);
            foreach (var icon in icons) clickThrough.InteractiveRects.Add(icon);
            foreach (var panel in panelManager.Panels)
                if (panel != null) clickThrough.InteractiveRects.Add((RectTransform)panel.transform);
```

(`panelManager.Panels`의 실제 프로퍼티명은 PanelManager.cs Read로 확인 — 조사 기준 `Panels` 리스트 존재. `SnippingOverlay` 네임스페이스도 확인해 using 추가.)

- [ ] **Step 4: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/GUI/ClickThroughController.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m "feat(client): 클릭스루 재설계 — 실루엣 ∪ 표시 중 UI Rect"
```

---

### Task 10: CharacterDragController + 구 CubismHitTest 무력화

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterDragController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: 기존 코드 확인**

`Assets/Scripts/ProjectLucia/Live2D/CubismHitTest.cs`를 Read — 저장 경로(`Live2DButtonPosition.DrawLive2dBound()` → SaveController의 PlayerPrefs `Live2D_X/Y/Z`)와 터치 모션 호출(`EmotialController.PlayMotion()`, `SettingData.L2dClicked` 게이트)을 확인. `Assets/Scripts/ProjectLucia/Server/SaveController.cs`의 저장 메서드(조사 기준 481-489행)를 확인해 직접 호출 가능하면 재사용, private이면 아래 코드처럼 PlayerPrefs 직접 기록.

- [ ] **Step 2: CharacterDragController.cs 작성**

```csharp
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// 캐릭터 드래그 이동. 범위 무제한(사용자 결정), 임계값 4px,
    /// 드래그 중에도 레이아웃 엔진이 매 프레임 따라온다.
    /// 클릭(임계값 미만)이면 터치 이벤트를 발화한다.
    /// </summary>
    public class CharacterDragController : MonoBehaviour
    {
        public const float DragThresholdPx = 4f;

        public CharacterHitService HitService;
        public GUI.ClickThroughController ClickThrough;
        public Transform Model;
        public Camera Cam;

        /// <summary>클릭(비드래그) 시 히트 드로어블과 함께 발화. Task 14에서 구독.</summary>
        public event System.Action<Live2D.Cubism.Core.CubismDrawable> CharacterClicked;

        Vector2 _downPos;
        bool _pressing;
        bool _dragging;
        Vector3 _offset; // 모델 위치 - 마우스 월드

        void Update()
        {
            if (Model == null || Cam == null) return;

            if (Input.GetMouseButtonDown(0))
            {
                Vector2 mouse = Input.mousePosition;
                bool overUi = (ClickThrough != null && ClickThrough.IsPointerOverUi)
                    || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
                if (!overUi && HitService != null && HitService.IsPointOnCharacter(mouse))
                {
                    _pressing = true;
                    _dragging = false;
                    _downPos = mouse;
                }
            }

            if (_pressing && Input.GetMouseButton(0))
            {
                Vector2 mouse = Input.mousePosition;
                if (!_dragging && (mouse - _downPos).magnitude > DragThresholdPx)
                {
                    _dragging = true;
                    _offset = Model.position - MouseWorld(mouse);
                }
                if (_dragging)
                    Model.position = MouseWorld(mouse) + _offset;
            }

            if (_pressing && Input.GetMouseButtonUp(0))
            {
                if (_dragging)
                {
                    SavePosition();
                }
                else
                {
                    HitService.TryHit(Input.mousePosition, out var drawable);
                    CharacterClicked?.Invoke(drawable);
                }
                _pressing = false;
                _dragging = false;
            }
        }

        Vector3 MouseWorld(Vector2 mouse)
        {
            float depth = Cam.WorldToScreenPoint(Model.position).z;
            return Cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, depth));
        }

        void SavePosition()
        {
            // 기존 키 호환 (SaveController.LoadLive2DLocation이 그대로 읽음)
            PlayerPrefs.SetFloat("Live2D_X", Model.position.x);
            PlayerPrefs.SetFloat("Live2D_Y", Model.position.y);
            PlayerPrefs.SetFloat("Live2D_Z", Model.position.z);
            PlayerPrefs.Save();
        }

        /// <summary>위치·스케일 기본값 복원 (우클릭 메뉴 "위치 초기화"에서 호출).</summary>
        public void ResetPlacement()
        {
            var center = Cam.ScreenToWorldPoint(
                new Vector3(Screen.width / 2f, Screen.height / 2f,
                    Cam.WorldToScreenPoint(Model.position).z));
            Model.position = center;
            SavePosition();
        }
    }
}
```

주의: PlayerPrefs 키 문자열은 SaveController Read 결과의 실제 키와 반드시 일치시킬 것 (조사 기준 `Live2D_X/Live2D_Y/Live2D_Z`).

- [ ] **Step 3: 설치기에 배선 + 구 CubismHitTest 비활성**

`UiRebuildInstaller.Install()`에 추가:
```csharp
            var drag = host.AddComponent<CharacterDragController>();
            drag.HitService = hit;
            drag.ClickThrough = clickThrough;
            drag.Model = gm.Live2DGameObject.transform;
            drag.Cam = cam;

            var oldHitTest = gm.Live2DGameObject.GetComponentInChildren<CubismHitTest>(true);
            if (oldHitTest == null) oldHitTest = Object.FindFirstObjectByType<CubismHitTest>();
            if (oldHitTest != null) oldHitTest.enabled = false;
```

주의: 구 `CubismHitTest.Update`가 CanvasBoundsChecker에 마우스 좌표를 push하던 경로(조사 기준 :97-98)는 CanvasBoundsChecker 자체가 비활성이므로 함께 죽는다. `UiClick()`을 씬 버튼 OnClick이 호출하는 배선(조사 기준 :153-156)은 남아 있어도 무해하지만, Task 15에서 스텁화할 때 메서드 시그니처는 유지할 것(씬 UnityEvent 참조 깨짐 방지).

- [ ] **Step 4: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterDragController.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m "feat(client): 드래그 이동 재작성 — 자유 범위·4px 임계값·실루엣 시작 판정"
```

---

### Task 11: CharacterScaleController — 휠 줌 + 슬라이더 통합

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/SideBarManager.cs` (ScrollbarController에서 신 컨트롤러 호출)

- [ ] **Step 1: 기존 코드 확인**

`SideBarManager.cs` Read — `ScrollbarController(bool isClick)`(조사 기준 211-224행), 슬라이더 참조 필드, `minValue/maxValue`. `SaveController.cs`에서 `Live2DSizeValue` 저장/로드 위치(조사 기준 70, 175, 262행) 확인.

- [ ] **Step 2: CharacterScaleController.cs 작성**

```csharp
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// 곱셈식 스케일 + 발밑 고정. 입력: Ctrl+휠(실루엣 위에서만) + 슬라이더.
    /// 구 가산식 저장값은 최초 1회 마이그레이션.
    /// </summary>
    public class CharacterScaleController : MonoBehaviour
    {
        public const string FactorPrefsKey = "Live2DScaleFactor";
        public const string LegacyPrefsKey = "Live2DSizeValue";

        public CharacterHitService HitService;
        public CharacterScreenBoundsProvider BoundsProvider;
        public GUI.SatelliteLayoutEngine Engine;
        public Transform Model;

        Vector3 _baseScale;      // 부팅 시 원본 localScale (factor 1 기준)
        Vector3 _footOffsetAtUnit; // factor 1 기준 피벗→발밑 오프셋
        float _factor = 1f;

        public float Factor => _factor;
        /// <summary>factor 변경 시 발화 (슬라이더 UI 동기화용).</summary>
        public event System.Action<float> FactorChanged;

        public void Bind(Transform model, Vector3 baseScale, Bounds worldBounds)
        {
            Model = model;
            _baseScale = baseScale;
            float current = baseScale.x > 0f ? model.localScale.x / baseScale.x : 1f;
            var footWorld = new Vector3(worldBounds.center.x, worldBounds.min.y, model.position.z);
            _footOffsetAtUnit = current > 0f ? (footWorld - model.position) / current : Vector3.zero;
            _factor = LoadFactor(baseScale.x);
            ApplyFactor(_factor, notify: true);
        }

        float LoadFactor(float originalScaleX)
        {
            if (PlayerPrefs.HasKey(FactorPrefsKey))
                return Mathf.Clamp(PlayerPrefs.GetFloat(FactorPrefsKey),
                    ScaleMath.MinFactor, ScaleMath.MaxFactor);
            if (PlayerPrefs.HasKey(LegacyPrefsKey))
                return ScaleMath.MigrateLegacy(
                    PlayerPrefs.GetFloat(LegacyPrefsKey), originalScaleX);
            return 1f;
        }

        void Update()
        {
            if (Model == null) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!ctrl) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Approximately(wheel, 0f)) return;
            if (HitService == null || !HitService.IsPointOnCharacter(Input.mousePosition)) return;

            ApplyFactor(ScaleMath.ApplyWheel(_factor, wheel), notify: true);
        }

        public void SetFromSlider(float slider01)
        {
            ApplyFactor(ScaleMath.SliderToFactor(slider01), notify: false);
        }

        void ApplyFactor(float newFactor, bool notify)
        {
            float old = _factor;
            _factor = newFactor;
            Model.localScale = new Vector3(
                _baseScale.x * newFactor, _baseScale.y * newFactor, _baseScale.z);
            Model.position = ScaleMath.PreserveFoot(
                Model.position, _footOffsetAtUnit, old, newFactor);

            if (Engine != null) Engine.UiScale = newFactor;
            if (BoundsProvider != null) BoundsProvider.Recalculate();

            PlayerPrefs.SetFloat(FactorPrefsKey, newFactor);
            PlayerPrefs.Save();
            if (notify) FactorChanged?.Invoke(newFactor);
        }
    }
}
```

- [ ] **Step 3: SideBarManager 수정**

`ScrollbarController(bool isClick)`의 **본문 맨 앞**에 다음 분기를 삽입한다(기존 본문은 삭제하지 않고 아래 폴백으로 그대로 둔다 — 메서드 시그니처와 씬 UnityEvent 배선 유지). `scrollbar`는 Step 1에서 확인한 실제 슬라이더 참조 필드명으로 치환:

```csharp
        // [UI 재구축] 신 스케일 컨트롤러가 설치돼 있으면 그쪽으로 위임
        var newScale = Object.FindFirstObjectByType<ProjectLucia.Live2D.CharacterScaleController>();
        if (newScale != null)
        {
            newScale.SetFromSlider(scrollbar.value);
            return;
        }
        // (이하 기존 본문 = 신 시스템 미설치 시 폴백)
```

역방향 동기화(휠 줌 → 슬라이더)는 SideBarManager에 메서드를 추가해 처리한다:
```csharp
    public void SyncSliderFromFactor(float factor)
    {
        // 실제 슬라이더 필드명으로 치환
        scrollbar.SetValueWithoutNotify(ProjectLucia.Layout.ScaleMath.FactorToSlider(factor));
    }
```

- [ ] **Step 4: 설치기에 배선 추가**

```csharp
            var scaleCtrl = host.AddComponent<CharacterScaleController>();
            scaleCtrl.HitService = hit;
            scaleCtrl.BoundsProvider = bounds;
            scaleCtrl.Engine = engine;
            bounds.Recalculate();
            scaleCtrl.Bind(gm.Live2DGameObject.transform,
                gm.Live2DGameObject.transform.localScale, bounds.WorldBounds);
            var sideBar = Object.FindFirstObjectByType<SideBarManager>();
            if (sideBar != null)
                scaleCtrl.FactorChanged += f => sideBar.SyncSliderFromFactor(f);
```

주의: `Bind`에 넘기는 localScale은 **구 시스템이 스케일을 건드리기 전** 원본이어야 한다. 설치 시점이 GameManager 초기화 말미이므로, GameManager Read 시 `SetCharacterRatio()`/`LoadSettings()`가 설치 전에 스케일을 바꿨는지 확인하고, 바꿨다면 원본 캡처를 `originalLocalScale` 필드(조사 기준 GameManager.cs:221-230에서 캡처됨)에서 가져온다.

- [ ] **Step 5: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs Assets/Scripts/ProjectLucia/GUI/SideBarManager.cs
git commit -m "feat(client): 곱셈식 스케일 컨트롤러 — Ctrl+휠 줌·발밑 고정·구값 마이그레이션"
```

---
### Task 12: IconVisibilityController + FadeController 이징·누수 수정

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/IconVisibilityController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/FadeController.cs` (이징 + `_running` 정리)
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: FadeController 수정**

`FadeController.cs`를 Read. 두 가지 수정:

(a) `CoFade` 코루틴(조사 기준 113-165행)의 선형 보간 줄
```csharp
// 변경 전 (조사 기준 158행)
cg.alpha = Mathf.Lerp(from, toAlpha, lerp);
```
```csharp
// 변경 후 — SmoothStep 이징
float eased = lerp * lerp * (3f - 2f * lerp);
cg.alpha = Mathf.Lerp(from, toAlpha, eased);
```
(변수명 `lerp`/`from`/`toAlpha`는 실제 코드 기준으로 맞춘다.)

(b) `CoFade` 종료 지점(조사 기준 163-164행 부근)에서 `_running` 딕셔너리 정리:
```csharp
// 코루틴 마지막에 추가 (target은 _running의 키로 쓰는 GameObject/컴포넌트 변수)
_running.Remove(target);
```
`StartFade`(조사 기준 97-108행)에서 키를 넣는 변수명을 확인해 동일 키로 제거한다.

- [ ] **Step 2: IconVisibilityController.cs 작성**

```csharp
using System.Collections.Generic;
using ProjectLucia.Layout;
using ProjectLucia.Live2D;
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>
    /// 근접 기반 아이콘 그룹 표시. IsIconFade 모드:
    /// 0 = 항상 표시, 1 = 상태등 상시 + 나머지 근접, 2 = 전부 근접 시.
    /// 기존 CanvasBoundsChecker의 개별 rect hover 판정을 대체한다.
    /// </summary>
    public class IconVisibilityController : MonoBehaviour
    {
        public const float ProximityMarginPx = 80f;
        public const float HideDelaySeconds = 0.7f;

        public CharacterScreenBoundsProvider BoundsProvider;
        public FadeControllerUser Fade;

        public List<CanvasGroup> IconGroup = new();   // 설정·로그·마이크 등 액션 아이콘
        public List<CanvasGroup> StatusGroup = new(); // VAD/WS/Real/Think 상태등
        public CanvasGroup InputGroup;                // TextInput (포커스 시 유지 특례)

        readonly IconVisibilityJudge _judge = new(HideDelaySeconds);
        bool _lastVisible;
        bool _initialized;

        void Update()
        {
            if (BoundsProvider == null || !BoundsProvider.HasBounds) return;

            int mode = ProjectLucia.Status.SettingData.IsIconFade;
            Vector2 mouse = Input.mousePosition;

            var prox = BoundsProvider.ScreenRect;
            prox.xMin -= ProximityMarginPx; prox.yMin -= ProximityMarginPx;
            prox.xMax += ProximityMarginPx; prox.yMax += ProximityMarginPx;
            bool near = prox.Contains(mouse);
            bool visible = _judge.Update(near, Time.unscaledTime);

            bool iconTarget = mode == 0 || visible;
            bool statusTarget = mode == 0 || mode == 1 || visible;

            if (!_initialized || iconTarget != _lastVisible)
            {
                foreach (var cg in IconGroup) SetVisible(cg, iconTarget);
                SetInputVisible(iconTarget);
            }
            if (!_initialized || statusTarget != (_lastVisible || mode == 1))
                foreach (var cg in StatusGroup) SetVisible(cg, statusTarget);

            _lastVisible = iconTarget;
            _initialized = true;
        }

        void SetInputVisible(bool target)
        {
            if (InputGroup == null) return;
            // 포커스 중이거나 입력 텍스트가 있으면 숨기지 않음 (기존 특례 유지)
            var field = InputGroup.GetComponentInChildren<TMPro.TMP_InputField>(true);
            bool hold = field != null && (field.isFocused || !string.IsNullOrEmpty(field.text));
            SetVisible(InputGroup, target || hold);
        }

        void SetVisible(CanvasGroup cg, bool target)
        {
            if (cg == null) return;
            if (Fade != null)
            {
                if (target) Fade.StartFadeIn(cg.gameObject);
                else Fade.StartFadeOut(cg.gameObject);
            }
            else
            {
                cg.alpha = target ? 1f : 0f;
                cg.interactable = target;
                cg.blocksRaycasts = target;
            }
        }
    }
}
```

주의: `FadeControllerUser`의 실제 메서드 시그니처(조사 기준 `StartFadeIn/StartFadeOut`, FadeControllerUser.cs:40-52)를 Read로 확인해 맞춘다. 인자가 `CanvasGroup`이면 그에 맞춘다. `SettingData`의 네임스페이스(조사 기준 `ProjectLucia.Status`)와 `IsIconFade` 멤버도 확인. TMP_InputField가 아니라 레거시 InputField면 해당 타입으로.

- [ ] **Step 3: 설치기에 배선 추가**

```csharp
            var iconVis = host.AddComponent<IconVisibilityController>();
            iconVis.BoundsProvider = bounds;
            iconVis.Fade = Object.FindFirstObjectByType<FadeControllerUser>();
            foreach (var icon in icons)
                iconVis.IconGroup.Add(GetOrAddCanvasGroup(icon.gameObject));
            if (status != null)
                for (int i = 0; i < status.childCount; i++)
                    iconVis.StatusGroup.Add(GetOrAddCanvasGroup(status.GetChild(i).gameObject));
            if (input != null)
                iconVis.InputGroup = GetOrAddCanvasGroup(input.gameObject);
```

`UiRebuildInstaller`에 헬퍼 추가:
```csharp
        static CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            return cg != null ? cg : go.AddComponent<CanvasGroup>();
        }
```

- [ ] **Step 4: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/GUI/IconVisibilityController.cs* Assets/Scripts/ProjectLucia/GUI/FadeController.cs Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m "feat(client): 근접 기반 아이콘 표시 + 페이드 이징·딕셔너리 누수 수정"
```

---

### Task 13: DraggableWindow — 설정/로그 독립 창

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/DraggableWindow.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: DraggableWindow.cs 작성**

```csharp
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLucia.GUI
{
    /// <summary>
    /// 독립 드래그 창 (설정/로그). 상단 스트립을 잡고 드래그, 화면 안 클램프,
    /// 위치는 PlayerPrefs 저장. 오버레이 캔버스 + pivot 무관 동작(position 기반).
    /// </summary>
    public class DraggableWindow : MonoBehaviour, IPointerDownHandler, IDragHandler, IEndDragHandler
    {
        public string PrefsKeyPrefix; // 예: "Win_Setting", "Win_Log"
        public float TitleStripHeight = 48f;

        RectTransform _rt;
        bool _draggingWindow;
        Vector2 _grabOffset;

        void Awake()
        {
            _rt = (RectTransform)transform;
        }

        void OnEnable()
        {
            if (string.IsNullOrEmpty(PrefsKeyPrefix)) return;
            if (PlayerPrefs.HasKey(PrefsKeyPrefix + "_X"))
            {
                var pos = new Vector2(
                    PlayerPrefs.GetFloat(PrefsKeyPrefix + "_X"),
                    PlayerPrefs.GetFloat(PrefsKeyPrefix + "_Y"));
                _rt.position = ClampToScreen(pos);
            }
        }

        public void OnPointerDown(PointerEventData e)
        {
            // 창 위 어디든 누르면 최상단으로
            _rt.SetAsLastSibling();
            // 상단 스트립에서만 드래그 시작
            var local = _rt.InverseTransformPoint(e.position);
            var rect = _rt.rect;
            _draggingWindow = local.y >= rect.yMax - TitleStripHeight;
            if (_draggingWindow)
                _grabOffset = (Vector2)_rt.position - e.position;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_draggingWindow) return;
            _rt.position = ClampToScreen(e.position + _grabOffset);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_draggingWindow || string.IsNullOrEmpty(PrefsKeyPrefix)) return;
            _draggingWindow = false;
            PlayerPrefs.SetFloat(PrefsKeyPrefix + "_X", _rt.position.x);
            PlayerPrefs.SetFloat(PrefsKeyPrefix + "_Y", _rt.position.y);
            PlayerPrefs.Save();
        }

        Vector2 ClampToScreen(Vector2 pos)
        {
            var size = _rt.rect.size * _rt.lossyScale;
            var pivotOffset = new Vector2(size.x * _rt.pivot.x, size.y * _rt.pivot.y);
            var min = pivotOffset;
            var max = new Vector2(Screen.width, Screen.height) - (size - pivotOffset);
            return new Vector2(
                Mathf.Clamp(pos.x, min.x, Mathf.Max(min.x, max.x)),
                Mathf.Clamp(pos.y, min.y, Mathf.Max(min.y, max.y)));
        }
    }
}
```

- [ ] **Step 2: 설치기에 배선 추가**

설정/로그 패널은 `panelManager.Panels`의 SettingPanel(인덱스 1)·LOGPanel(인덱스 2) — `UISettingEnums.PanelsEnum` 상수를 사용:
```csharp
            AttachWindow(panelManager, (int)Status.UISettingEnums.PanelsEnum.SettingPanel, "Win_Setting");
            AttachWindow(panelManager, (int)Status.UISettingEnums.PanelsEnum.LOGPanel, "Win_Log");
```
헬퍼:
```csharp
        static void AttachWindow(PanelManager pm, int panelIndex, string prefsKey)
        {
            if (pm.Panels == null || panelIndex >= pm.Panels.Count) return;
            var panel = pm.Panels[panelIndex];
            if (panel == null) return;
            var win = panel.GetComponent<DraggableWindow>();
            if (win == null) win = panel.AddComponent<DraggableWindow>();
            win.PrefsKeyPrefix = prefsKey;
        }
```

주의: `PanelsEnum` 철자는 실제 코드가 `TalikngPanel`처럼 오타를 포함한다(조사 확인). enum 멤버명은 Read로 확인해 그대로 사용. `Panels`가 배열이면 `.Count` 대신 `.Length`.

- [ ] **Step 3: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/GUI/DraggableWindow.cs* Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs
git commit -m "feat(client): 설정/로그 독립 드래그 창 — 위치 저장·화면 클램프"
```

---

### Task 14: CharacterProfile + 파츠별 터치 + 위치 초기화 메뉴

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterProfile.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` (클립 지정 재생 오버로드)
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (클릭 구독 + 초기화 메뉴)

- [ ] **Step 1: CharacterProfile.cs 작성**

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// 캐릭터 고유 데이터 (교체 시스템 대비 격리).
    /// 파츠 그룹은 드로어블 ID 접두사 매칭 — 프로필이 비어 있으면 전신 랜덤(기존 동작).
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterProfile", menuName = "ProjectLucia/Character Profile")]
    public class CharacterProfile : ScriptableObject
    {
        [Serializable]
        public class PartGroup
        {
            public string GroupName;             // 예: "Head", "Face", "Body"
            public string[] DrawableIdPrefixes;  // 예: ["ArtMesh_Hair", "ArtMesh_Head"]
            public AnimationClip[] TouchClips;
        }

        public List<PartGroup> Groups = new();

        public PartGroup FindGroup(string drawableId)
        {
            if (string.IsNullOrEmpty(drawableId)) return null;
            foreach (var g in Groups)
            {
                if (g.DrawableIdPrefixes == null) continue;
                foreach (var prefix in g.DrawableIdPrefixes)
                    if (!string.IsNullOrEmpty(prefix) && drawableId.StartsWith(prefix))
                        return g;
            }
            return null;
        }
    }
}
```

- [ ] **Step 2: EmotialController에 오버로드 추가**

`EmotialController.cs`를 Read — 기존 `PlayMotion()`(조사 기준 155-185행, `TouchAnimationClips`에서 랜덤 재생)의 재생 메커니즘(Animator? CubismMotionController?)을 그대로 사용하는 오버로드 추가:
```csharp
    /// <summary>지정 클립 재생 (파츠별 터치용). 기존 PlayMotion()과 동일 경로.</summary>
    public void PlayMotion(AnimationClip clip)
    {
        if (clip == null) { PlayMotion(); return; }
        // 기존 PlayMotion() 본문에서 "랜덤 클립 선택" 부분만 clip으로 치환한 코드.
        // 재생 호출부(Animator.Play/CrossFade 또는 CubismMotionController.PlayAnimation)는
        // 기존 메서드에서 그대로 복사한다.
    }
```
기존 본문을 Read한 뒤 랜덤 선택 줄만 `clip` 인자로 바꾼 코드를 넣는다. 게이트(`SettingData.L2dClicked`)도 기존과 동일하게 존중.

- [ ] **Step 3: 설치기에 클릭 구독 + 초기화 메뉴 추가**

(a) 클릭 → 파츠 매핑 → 모션:
```csharp
            var profile = Resources.Load<CharacterProfile>("CharacterProfile"); // 없으면 null → 전신 랜덤
            var emotial = Object.FindFirstObjectByType<EmotialController>();
            drag.CharacterClicked += drawable =>
            {
                if (!Status.SettingData.L2dClicked) return;
                var group = profile != null && drawable != null
                    ? profile.FindGroup(drawable.name) : null;
                if (group != null && group.TouchClips != null && group.TouchClips.Length > 0)
                    emotial.PlayMotion(group.TouchClips[Random.Range(0, group.TouchClips.Length)]);
                else
                    emotial.PlayMotion(); // 기존 전신 랜덤
            };
```
(`SettingData.L2dClicked` 접근 경로는 Read로 확인. `CubismDrawable.name`은 GameObject 이름 = 드로어블 ID.)

(b) 우클릭 메뉴 "위치 초기화": `LogController.cs`를 Read — `rightClickAlert`(조사 기준 34행)의 자식 버튼 구조를 확인하고, 설치기에서 기존 버튼 하나를 복제해 항목 추가:
```csharp
            var logCtrl = Object.FindFirstObjectByType<LogController>();
            var menu = /* logCtrl의 rightClickAlert 접근 — private이면 public getter 추가 */;
            if (menu != null && menu.transform.childCount > 0)
            {
                var template = menu.transform.GetChild(menu.transform.childCount - 1).gameObject;
                var resetItem = Object.Instantiate(template, menu.transform);
                resetItem.name = "ResetPlacement";
                var label = resetItem.GetComponentInChildren<TMPro.TMP_Text>();
                if (label != null) label.text = "위치 초기화";
                var btn = resetItem.GetComponent<UnityEngine.UI.Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() =>
                {
                    drag.ResetPlacement();
                    scaleCtrl.SetFromSlider(
                        ProjectLucia.Layout.ScaleMath.FactorToSlider(1f));
                    menu.SetActive(false);
                });
            }
```
`rightClickAlert`가 private이면 `LogController`에 `public GameObject RightClickAlert => rightClickAlert;` 프로퍼티를 추가한다. 메뉴 항목이 Button+TMP_Text 구조가 아니면 실제 구조에 맞춰 복제 코드를 조정한다.

- [ ] **Step 4: 프로필 에셋 생성 (수동 단계 — 사용자 안내)**

파츠별 드로어블 ID는 실행 중에만 확인 가능하다. 이 단계는 다음을 사용자에게 안내하고 넘어간다:
1. 에디터 플레이 중 캐릭터 클릭 → Console에서 히트 드로어블 이름 확인 (`drag.CharacterClicked` 구독부에 임시 `Debug.Log(drawable?.name)` 한 줄을 넣어두고, 프로필 완성 후 제거)
2. `Assets/Resources/CharacterProfile.asset` 생성 (Create → ProjectLucia → Character Profile)
3. Head/Face/Body 그룹에 접두사와 원하는 터치 클립 배정
프로필이 없어도 앱은 기존 전신 랜덤으로 동작한다(퇴행 없음).

- [ ] **Step 5: 컴파일 검증 → 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterProfile.cs* Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs Assets/Scripts/ProjectLucia/GUI/LogController.cs
git commit -m "feat(client): 파츠별 터치 반응 프로필 + 우클릭 위치 초기화"
```

---

### Task 15: 구코드 스텁화·정리

씬 직렬화 참조가 남아 있으므로 **파일 삭제 금지** — 클래스와 직렬화 필드, 씬 UnityEvent가 부르는 public 메서드 시그니처는 유지하고 본문만 비운다(missing script 방지).

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/CanvasBoundsChecker.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CubismHitTest.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/Live2DButtonPosition.cs`
- Modify: `DrawLive2dBound()` 호출처들 (SettingController.cs, LogController.cs, ScrollbarTrigger.cs, GameManager.cs, SaveController.cs)

- [ ] **Step 1: 호출처 정리**

각 파일을 Read하고 `DrawLive2dBound()` / `UpdateUIElementPositionAndSize()` / `Live2dSize()` / `SetCharacterRatio()` 호출 줄을 제거 (조사 기준: GameManager.cs:230,237 / SettingController.cs:216,401 / LogController.cs:177,217 / ScrollbarTrigger.cs:40 / SaveController.cs:262 부근). `ScrollbarTrigger.OnPointerUp`은 SideBarManager 경유로 이미 신 컨트롤러를 타므로 `DrawLive2dBound()` 줄만 삭제.

- [ ] **Step 2: 세 클래스 스텁화**

각 파일에서: `Update()`/`LateUpdate()` 본문 삭제(메서드 자체 제거 가능), 내부 로직 메서드 제거. 유지할 것:
- `[SerializeField]`/public 인스펙터 필드 전부 (씬 직렬화 호환)
- 씬 UnityEvent가 참조하는 public 메서드는 빈 본문으로 유지 — 특히 `CubismHitTest.UiClick()` (조사 기준 씬 버튼 OnClick 배선 존재)
- 다른 클래스가 아직 참조하는 프로퍼티는 상수 반환 스텁으로 유지 (컴파일 게이트가 알려줌)
각 클래스 상단에 주석 추가: `// [UI 재구축] 구 시스템 스텁 — 씬 참조 보존용. 로직은 UiRebuildInstaller 계열로 이관됨.`

- [ ] **Step 3: 전체 테스트 + 컴파일 검증**

공통 테스트 명령 실행. 기대: failed=0 (Layout 테스트 + 기존 Audio 테스트 전부).

- [ ] **Step 4: 커밋**

```bash
git add Assets/Scripts/ProjectLucia
git commit -m "refactor(client): 구 UI 시스템 스텁화 — 씬 참조 보존, 로직은 신 컨트롤러로 이관 완료"
```

---

### Task 16: 최종 검증 — 전체 테스트 + 빌드 스모크

- [ ] **Step 1: 전체 EditMode 테스트**

공통 테스트 명령. 기대: failed=0, Layout 신규 테스트 ≥ 21건 포함.

- [ ] **Step 2: 빌드 생성**

기존 빌드 절차 확인: `Builds/` 폴더 존재. 빌드 스크립트가 없으면 사용자에게 에디터 빌드를 요청한다 (File → Build And Run). 투명 윈도우 동작은 빌드에서만 검증 가능.

- [ ] **Step 3: 스모크 체크리스트 실행 (사용자와 함께)**

스펙 5절의 8항목을 사용자에게 안내하고 결과를 받는다:
1. 캐릭터 우측 하단 모서리 → 말풍선·입력창 화면 안 플립 표시
2. 실루엣 클릭 → 모션 / 실루엣 밖 사각 영역 클릭 → 바탕화면 통과
3. 드래그 중 위성 UI 실시간 추종
4. Ctrl+휠 줌 발밑 고정 + 슬라이더 값 일치
   4-1. 줌 전후 캐릭터 파츠 렌더 정렬 이상 없음 (신 스케일은 z를 프리팹 원본 유지 — 구 시스템은 z=1000 강제, T11 리뷰 관찰)
5. 근접 시 아이콘 그룹 페이드 인 / 이탈 0.7초 후 아웃 / 틈새 깜빡임 없음
6. 설정창 드래그 이동 → 재시작 후 위치 복원
7. 말풍선 위 클릭이 데스크톱으로 통과되지 않음
   7-1. 설정 패널 하단 드롭다운을 펼쳐 패널 밖으로 넘친 항목 클릭이 정상 동작 (T9 리뷰 발견 리스크)
8. 파츠별 터치 모션 차이 (프로필 작성 후)
9. 첫 실행(위치 키 없음) 상태에서 설정창/로그창이 화면 안에 뜨는지 (`Win_Setting_X` 삭제 후 재현)
10. 설정창을 화면 가장자리로 빠르게 드래그 — 클램프 후에도 드래그 유지
11. 구버전 저장값 마이그레이션: `Live2DSizeValue`만 있는 상태로 부팅 → 크기 근사 유지, 재부팅 후 동일 (`Live2DScaleFactor` 생성 + legacy 키 삭제 확인)
12. IconFade 모드 3종 전환 즉시 반영 (특히 모드 1: 상태등 상시+아이콘 근접)
13. 긴 응답 수신 순간 말풍선 1프레임 위치 지터 여부 (알려진 한계 — 심하면 후속 보정)
14. 설정창 위에서 Ctrl+휠이 캐릭터 줌으로 새지 않는지
15. 우클릭 "위치 초기화"를 스케일≠100%·화면 구석 상태에서 실행 → 중앙+100% 정확 복원
16. 잠금 화면 중 캐릭터 클릭 → 터치 모션 억제 유지
17. DPI 150% 모니터에서 드래그 시작 임계값·창 클램프 체감 (알려진 한계: 임계값 고정 4px)

- [ ] **Step 4: 이슈 수정 후 최종 커밋**

스모크에서 발견된 문제를 수정하고 커밋. 메시지 예: `fix(client): 스모크 발견 이슈 수정 — <내용>`

---

## 계획 자체 검토 노트

- 스펙 대비 커버리지: 요구 1(이동)=T10, 2(실루엣)=T8·T9, 3(크기)=T5·T11, 4·5(아이콘)=T6·T12, 6(패널)=T7·T13, 7(말풍선)=T2~T4·T7, 파츠터치=T14, 버그수리=T12(페이드)·T9(IsMouseOverButton 대체)·T15(스텁화), 교체 대비=T8(런타임 Precision)·T14(프로필).
- 의도적 제외: 말풍선 꼬리 그래픽(비주얼 유지 결정에 따라 미도입), 씬 YAML 편집(전부 런타임 설치로 대체).
- 리스크: 씬 오브젝트 이름 의존(FindRect) — 이름 변경 시 LogError로 즉시 드러남. SDK 멤버명(T8 Step 1에서 확인 절차 포함).

