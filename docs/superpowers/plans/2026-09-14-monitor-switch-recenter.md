# 표시 모니터 전환 뒤 캐릭터 위치 보정·가운데로 불러오기 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 표시 모니터를 세로 모니터로 바꾸거나 그 상태로 기동해도 캐릭터가 화면 밖에 남지 않게 하고, 트레이·캐릭터 우클릭 메뉴에 "가운데로 불러오기"를 추가한다.

**Architecture:** 화면 밖 판정·해상도 반영 판정은 순수 함수(`Layout/PlacementRules`, EditMode 테스트). `TransparentApp.MoveToDisplay`가 해상도 반영까지 기다린 뒤 `DisplayMoved` 이벤트를 내고, `UiRuntimeBootstrap`이 이를 받아 기존 `SaveController.LoadLive2DLocation()`을 다시 부른다. 메뉴 항목은 `TrayMenuModel`에 추가하고 `CharacterDragController.ResetPlacement()`에 배선한다.

**Tech Stack:** Unity 6000.3.5f2(IL2CPP, Win64), C# 9, NUnit EditMode.

**Spec:** `docs/superpowers/specs/2026-09-14-monitor-switch-recenter-design.md`

**브랜치:** `feature/monitor-switch-recenter` (main에서 분기)

**공통 명령** (Unity 에디터가 이 프로젝트를 열고 있지 않아야 한다 — 열려 있으면 사용자에게 닫아 달라고 요청). Bash 기준:
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `CLIENT="C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client"`, `SCRATCH`=세션 스크래치패드.
- 컴파일+EditMode: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/editmode.xml" -logFile "$SCRATCH/editmode.log"` (**`-quit` 금지**). 기준선: 실패는 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 1건만 허용, 로그에 `error CS` 0.
- 특정 테스트만: 위 명령에 `-testFilter "<정규식>"`.
- 빌드: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/build-recenter" -logFile "$SCRATCH/build.log"` → `[PlayerBuild] Succeeded`.

---

## 파일 구조

| 파일 | 변경 | 책임 |
|---|---|---|
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/PlacementRules.cs` | 생성 | 화면 밖 판정·해상도 반영 판정(순수) |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/PlacementRulesTests.cs` | 생성 | 위 테스트 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SaveController.cs` | 수정(232–234행) | 인라인 판정 → `PlacementRules.IsOffScreen` |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs` | 수정 | `CenterMascot` 액션·"가운데로 불러오기" 항목 |
| `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs` | 수정 | 순서·잠금 기대값 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/TransparentApp.cs` | 수정 | `DisplayMoved` 이벤트·해상도 반영 대기 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs` | 수정 | `DisplayMoved` 구독·`InstallTray`에 `drag` 전달 |
| `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Tray.cs` | 수정 | `CenterMascot` 배선 |

---

### Task 0: 브랜치

- [ ] **Step 1: 브랜치 생성**

```bash
git switch -c feature/monitor-switch-recenter
```

---

### Task 1: `PlacementRules` 순수 판정

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/PlacementRules.cs`
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/PlacementRulesTests.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SaveController.cs:229-234`

- [ ] **Step 1: 실패하는 테스트 작성**

`PlacementRulesTests.cs`:

```csharp
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class PlacementRulesTests
    {
        [Test]
        public void IsOffScreen_InsideLandscape_False()
            => Assert.That(PlacementRules.IsOffScreen(960f, 540f, 1920, 1080), Is.False);

        [Test]
        public void IsOffScreen_PortraitScreen_XBeyondWidth_True()
            // 가로 모니터에서 오른쪽에 두었던 캐릭터가 세로 모니터(1080×1920)로 옮겨진 상황
            => Assert.That(PlacementRules.IsOffScreen(1500f, 960f, 1080, 1920), Is.True);

        [TestCase(-0.5f, 100f)]
        [TestCase(100f, -0.5f)]
        [TestCase(1920.5f, 100f)]
        [TestCase(100f, 1080.5f)]
        public void IsOffScreen_EachEdgeExceeded_True(float x, float y)
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.True);

        [TestCase(0f, 0f)]
        [TestCase(1920f, 1080f)]
        public void IsOffScreen_ExactlyOnEdge_False(float x, float y)
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.False);

        [TestCase(float.NaN, 100f)]
        [TestCase(100f, float.NaN)]
        public void IsOffScreen_NaN_True(float x, float y)
            // NaN은 비교가 전부 false라 그대로 두면 "화면 안"으로 통과한다
            => Assert.That(PlacementRules.IsOffScreen(x, y, 1920, 1080), Is.True);

        [Test]
        public void ResolutionApplied_Match_True()
            => Assert.That(PlacementRules.ResolutionApplied(1080, 1920, 1080, 1920), Is.True);

        [TestCase(1920, 1080)]
        [TestCase(1080, 1080)]
        [TestCase(1920, 1920)]
        public void ResolutionApplied_Mismatch_False(int w, int h)
            => Assert.That(PlacementRules.ResolutionApplied(w, h, 1080, 1920), Is.False);
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: 공통 명령 EditMode + `-testFilter "PlacementRulesTests"`
Expected: 컴파일 실패 — 로그에 `error CS0103: The name 'PlacementRules' does not exist`(테스트 결과 XML 없음 또는 실패).

- [ ] **Step 3: 구현**

`PlacementRules.cs`:

```csharp
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 캐릭터 배치 판정(순수) — 저장 위치 복원·표시 모니터 전환 뒤 재검사가 같은 규칙을 쓴다
    /// (스펙 2026-09-14 monitor-switch-recenter §4-1).
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>
        /// 기준점의 스크린 좌표가 화면(0..W, 0..H) 밖인가. 경계 위는 안으로 본다.
        /// NaN은 밖 — 비교가 전부 false라 그대로 두면 "화면 안"으로 통과한다.
        /// </summary>
        public static bool IsOffScreen(float screenX, float screenY, int screenWidth, int screenHeight)
        {
            if (float.IsNaN(screenX) || float.IsNaN(screenY)) return true;
            return screenX < 0f || screenX > screenWidth || screenY < 0f || screenY > screenHeight;
        }

        /// <summary>
        /// 현재 화면 크기가 목표 모니터 크기에 반영됐는가 — <c>Screen.SetResolution</c>은 프레임 지연 반영이라
        /// 반영 전에 판정하면 이전 해상도 기준으로 통과해 버린다.
        /// </summary>
        public static bool ResolutionApplied(int screenWidth, int screenHeight, int targetWidth, int targetHeight)
            => screenWidth == targetWidth && screenHeight == targetHeight;
    }
}
```

`SaveController.cs` 232–234행을 교체한다. 기존:

```csharp
            bool outOfScreen = nanCorrupted ||
                               (screenResult.x < 0 || screenResult.x > Screen.width ||
                                screenResult.y < 0 || screenResult.y > Screen.height);
```

교체 후:

```csharp
            bool outOfScreen = nanCorrupted ||
                               OpenMascotAI.Layout.PlacementRules.IsOffScreen(
                                   screenResult.x, screenResult.y, Screen.width, Screen.height);
```

- [ ] **Step 4: 통과 확인**

Run: 공통 명령 EditMode + `-testFilter "PlacementRulesTests"`
Expected: `editmode.xml`에서 PlacementRulesTests 전부 Passed, 로그 `error CS` 0.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/PlacementRules.cs* OpenMascotAI_Client/Assets/Tests/EditMode/Layout/PlacementRulesTests.cs* OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SaveController.cs
git commit -m "feat(layout): 캐릭터 화면 밖 판정·해상도 반영 판정을 PlacementRules로 분리"
```

(`.meta`는 테스트 실행 중 Unity가 생성한다 — `*` 글롭으로 함께 추가.)

---

### Task 2: 트레이 메뉴 "가운데로 불러오기" 항목

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs:25,63`
- Modify: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs`

- [ ] **Step 1: 테스트 갱신(실패하게)**

`DummyActions()`의 `ShowMascot = () => { },` 뒤에 `CenterMascot = () => { },`를 추가:

```csharp
                OpenSettings = () => { }, OpenLogs = () => { }, ShowMascot = () => { }, CenterMascot = () => { },
```

`Build_MatchesSpecOrderAndKinds`의 첫 줄 기대값:

```csharp
                "설정", "로그", "마스코트 보이기", "가운데로 불러오기", "---",
```

파일 끝 `IsEnabled_IsEvaluatedAtCallTime` 뒤에 테스트 추가:

```csharp
        [Test]
        public void CenterMascot_IsActionDisabledWhileLocked()
        {
            // 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막는다(마스코트 보이기와 다르다).
            var a = DummyActions();
            a.Locked = () => true;
            var center = TrayMenuModel.Build(a).First(i => i.Label == "가운데로 불러오기");
            Assert.That(center.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(center.IsEnabled(), Is.False);
        }

        [Test]
        public void Build_Throws_WhenCenterMascotMissing()
        {
            var a = DummyActions();
            a.CenterMascot = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("가운데로 불러오기"));
        }
```

(`WhenLocked_OnlyShowMascotRestartAndQuitStayEnabled` 기대값은 그대로 — 새 항목은 잠금 중 비활성이라 목록에 들어가지 않는다.)

- [ ] **Step 2: 실패 확인**

Run: 공통 명령 EditMode + `-testFilter "TrayMenuModelTests"`
Expected: 컴파일 실패 `error CS0117: 'TrayMenuActions' does not contain a definition for 'CenterMascot'`.

- [ ] **Step 3: 구현**

`TrayMenuModel.cs`의 `public Action ShowMascot;` 다음 줄에 추가:

```csharp
        /// <summary>화면 밖으로 사라진 캐릭터를 지금 화면 중앙으로 — 크기는 유지하고 위치는 저장한다
        /// (표시 모니터 전환 등으로 캐릭터를 잃었을 때의 복구 경로, 스펙 2026-09-14 monitor-switch-recenter §4-4).</summary>
        public Action CenterMascot;
```

`Build()`의 `Always("마스코트 보이기", a.ShowMascot),` 다음 줄에 추가:

```csharp
                // 위치를 설정 파일에 기록하므로 잠금 중에는 막는다(마스코트 보이기와 달리 복구 필수 경로가 아니다).
                Act("가운데로 불러오기", a.CenterMascot),
```

- [ ] **Step 4: 통과 확인**

Run: 공통 명령 EditMode + `-testFilter "TrayMenuModelTests|ContextMenuModel"`
Expected: 전부 Passed. 이 시점에 `UiRuntimeBootstrap.Tray.cs`는 `CenterMascot`을 배선하지 않았지만 컴파일은 된다(런타임 Build 즉사는 Task 3에서 해소 — Task 3까지 한 번에 진행할 것).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/TrayMenuModel.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/TrayMenuModelTests.cs
git commit -m "feat(tray): 트레이 메뉴에 가운데로 불러오기 항목 추가"
```

---

### Task 3: 런타임 배선 — `DisplayMoved` 이벤트·재검사·메뉴 액션

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/TransparentApp.cs:248-321`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Tray.cs:30-32,61-67`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs:~347`

MonoBehaviour·Win32 경로라 EditMode 테스트 대상이 아니다(스펙 §6: 실빌드 실측). 컴파일·기존 테스트·빌드로 검증한다.

- [ ] **Step 1: `TransparentApp` 이벤트 선언**

`#region Monitor Selection (표시 모니터)` 바로 다음, `#if !UNITY_EDITOR` 앞에 추가:

```csharp
        /// <summary>
        /// 표시 모니터 이동이 끝나고 해상도가 목표 모니터 크기로 반영된 뒤 발화 — 캐릭터 위치 재검사용
        /// (스펙 2026-09-14 monitor-switch-recenter §4-2). 새 이동 요청으로 중단된 이동은 발화하지 않는다.
        /// 에디터에서는 모니터 이동이 no-op이라 발화하지 않는다.
        /// </summary>
        public event System.Action DisplayMoved;
```

- [ ] **Step 2: `MoveToDisplay` 끝에 반영 대기·발화**

기존(319–320행):

```csharp
            UpdateCaptureRect();
            _moveRoutine = null;
        }
```

교체 후:

```csharp
            UpdateCaptureRect();

            // SetResolution은 프레임 지연 반영 — 이전 해상도로 위치를 판정하면 화면 밖인데도 통과한다.
            const int MaxResolutionWaitFrames = 30;
            int waited = 0;
            while (!Layout.PlacementRules.ResolutionApplied(Screen.width, Screen.height, target.width, target.height)
                   && waited < MaxResolutionWaitFrames)
            {
                waited++;
                yield return null;
            }
            if (!Layout.PlacementRules.ResolutionApplied(Screen.width, Screen.height, target.width, target.height))
                Debug.LogWarning($"[TransparentApp] 해상도 반영 대기 초과 — Screen {Screen.width}×{Screen.height}, 목표 {target.width}×{target.height} (위치 재검사는 진행)");

            _moveRoutine = null;
            DisplayMoved?.Invoke();
        }
```

(`TransparentApp`은 `OpenMascotAI.Windows` 네임스페이스라 `Layout.PlacementRules`는 `OpenMascotAI.Layout`으로 해석된다 — 같은 파일이 이미 `Layout.MonitorSelectionModel`을 이 형태로 쓴다.)

- [ ] **Step 3: `InstallTray`에 `drag` 인자와 `CenterMascot` 배선**

`UiRuntimeBootstrap.Tray.cs` 시그니처 교체. 기존:

```csharp
        static TrayIconService InstallTray(GameManager gm, GameObject host,
            SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo,
            out TrayMenuActions actionsOut)
```

교체 후:

```csharp
        static TrayIconService InstallTray(GameManager gm, GameObject host,
            SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo,
            OpenMascotAI.Live2D.CharacterDragController drag,
            out TrayMenuActions actionsOut)
```

`ShowMascot = () => { ... },` 블록(61–67행) 바로 다음에 추가:

```csharp
                // 표시 모니터 전환 등으로 캐릭터가 화면 밖에 남았을 때의 복구 — 크기는 그대로 두고 위치만 중앙
                // (로그 말풍선 '위치 초기화'는 스케일 1 복원까지 한다 — 용도가 다르다). ResetPlacement가 위치를 저장한다.
                CenterMascot = () => { if (unlocked() && drag != null) drag.ResetPlacement(); },
```

같은 파일 상단 `<summary>` 경로 근거 목록의 `- 종료:` 줄 앞에 한 줄 추가:

```csharp
        /// - 가운데로 불러오기: CharacterDragController.ResetPlacement (스케일 유지)
```

- [ ] **Step 4: 호출부 수정과 `DisplayMoved` 구독**

`UiRuntimeBootstrap.cs` 347행 기존:

```csharp
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo, out var trayActions);
```

교체 후:

```csharp
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo, drag, out var trayActions);
```

(`drag`는 같은 `Install(GameManager gm)` 메서드 160행 `var drag = host.AddComponent<CharacterDragController>();`로 이미 있다.)

`// ── 5) 컨텍스트 메뉴 "위치 초기화" 델리게이트` 주석 바로 앞(캐릭터 교체 재바인드 블록 뒤)에 추가:

```csharp
            // ── 표시 모니터 이동 뒤 위치 재검사 ─────────────────────────────────
            // 가로 모니터에서 둔 월드 좌표가 세로 모니터에선 화면 밖일 수 있다. 기동 시 LoadLive2DLocation은
            // 모니터 이동(코루틴)이 끝나기 전에 돌아 이전 해상도로 판정하므로, 이동 완료 뒤 한 번 더 돌린다.
            // 자동 복구 위치는 저장하지 않는다 — 원래 모니터로 돌아가면 저장 위치가 복원된다(스펙 2026-09-14 §3).
            if (gm.TransparentApp != null)
                gm.TransparentApp.DisplayMoved += () =>
                {
                    if (gm != null && gm.SaveController != null) gm.SaveController.LoadLive2DLocation();
                };
```

- [ ] **Step 5: 컴파일·전체 EditMode**

Run: 공통 명령 EditMode(필터 없음)
Expected: 로그 `error CS` 0, 실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 1건만.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/TransparentApp.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.Tray.cs
git commit -m "fix(display): 표시 모니터 이동 뒤 캐릭터 위치 재검사·가운데로 불러오기 배선"
```

---

### Task 4: 빌드·스펙 상태 갱신

**Files:**
- Modify: `docs/superpowers/specs/2026-09-14-monitor-switch-recenter-design.md:1-3`

- [ ] **Step 1: Win64 빌드**

Run: 공통 명령 빌드
Expected: 로그에 `[PlayerBuild] Succeeded`, `$SCRATCH/build-recenter/OpenMascotAI.exe` 존재.

- [ ] **Step 2: 스펙 상단에 구현 상태 추가**

제목 줄 다음에:

```markdown
> **구현 상태:** 브랜치 `feature/monitor-switch-recenter` 구현 완료(계획 `docs/superpowers/plans/2026-09-14-monitor-switch-recenter.md`). 남은 것 = §6 사용자 실측 5항목.
```

- [ ] **Step 3: 커밋**

```bash
git add docs/superpowers/specs/2026-09-14-monitor-switch-recenter-design.md docs/superpowers/plans/2026-09-14-monitor-switch-recenter.md
git commit -m "docs(display): 모니터 전환 위치 보정 구현 상태 기록"
```
