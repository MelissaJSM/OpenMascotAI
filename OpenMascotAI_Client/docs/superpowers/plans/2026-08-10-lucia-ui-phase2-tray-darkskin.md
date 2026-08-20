# Lucia UI 2차 공사 구현 계획 — 트레이 전환 + 다크 커스텀 리스킨

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 액션 아이콘을 시스템 트레이(네이티브 메뉴)로 옮기고, 상태등을 화면 우측 하단에 도킹하며, 전 UI를 다크 커스텀(C안) 스타일로 런타임 리스킨 + 창 등장/퇴장 애니메이션을 넣는다.

**Architecture:** 1차 공사 구조(UiRebuildInstaller 런타임 설치, 씬 무수정) 위에 증축. 디자인 토큰·메뉴 모델·도킹 좌표는 순수 C#(`ProjectLucia.Layout`)으로 분리해 EditMode 테스트, Win32(트레이/WndProc)는 `TrayIconService`에 격리. 스프라이트는 전부 코드 절차 생성.

**Tech Stack:** Unity 6000.3.5f2, uGUI+TMP, Win32 P/Invoke(Shell_NotifyIcon/TrackPopupMenu), NUnit(EditMode)

스펙: `docs/superpowers/specs/2026-08-10-lucia-ui-phase2-tray-darkskin-design.md`

---

## 실행 환경 주의사항 (1차와 동일)

- 작업 디렉터리 `C:\Users\USERNAME\Documents\GitHub\ProjectLucia`, git 루트는 홈(느림 — timeout 300000ms, 상대 경로 add)
- Unity 배치 실행: 에디터 닫힘 확인, PowerShell `&`는 Unity를 기다리지 않음 — **`Start-Process -Wait`** 사용, 테스트 전 낡은 XML 삭제(`Remove-Item "$env:TEMP\lucia-tests.xml" -ErrorAction SilentlyContinue`)
- 테스트 합격 기준: **failed=1이고 그 1건이 `Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest`인 경우만** (기지 서드파티 실패). total은 태스크별 기재.
- 컴파일: `-batchmode -quit -logFile` 후 `error CS` 0건.
- 씬/프리팹 파일 수정 금지 — 전부 런타임 적용.
- 기존 소스는 수정 전 반드시 Read. 네임스페이스: GUI=`ProjectLucia.GUI`, Live2D=`ProjectLucia.Live2D`, Windows=`ProjectLucia.Windows`, 순수=`ProjectLucia.Layout`.

## 파일 구조 (전체 조감)

```
Assets/Scripts/ProjectLucia/Layout/          ← 순수 (EditMode 테스트 대상)
  UiTheme.cs          디자인 토큰 단일 출처
  StatusDockMath.cs   상태등 도킹 좌표 계산
  TrayMenuModel.cs    트레이 메뉴 항목 테이블 (Win32 비의존)
Assets/Scripts/ProjectLucia/GUI/
  UiSprites.cs        절차 생성 스프라이트 캐시 (라운드/원/그림자)
  WindowAnimator.cs   등장/퇴장 페이드+스케일 팝
  WindowChrome.cs     타이틀바+✕+라운드 배경+그림자 (런타임 조립)
  RuntimeReskinner.cs 컨트롤 리스킨 정적 유틸
  ToggleSwitchVisual.cs 토글→스위치 비주얼 (노브 이동)
  StatusDock.cs       상태등 우측 하단 도킹 컨트롤러
Assets/Scripts/ProjectLucia/Windows/
  TrayIconService.cs  Shell_NotifyIcon+WndProc 후킹+네이티브 메뉴
Assets/Tests/EditMode/Layout/
  UiThemeTests.cs / StatusDockMathTests.cs / TrayMenuModelTests.cs
수정: UiRebuildInstaller.cs(설치·배선 다수), TransparentApp.cs(WS_EX_TOOLWINDOW),
      SatelliteLayoutEngine.cs(Icons/Status 슬롯 중단), IconVisibilityController.cs(축소),
      DraggableWindow.cs(TitleStripHeight 동기화만 — WindowChrome이 설정)
```

---

### Task P1: 순수 계층 — UiTheme + StatusDockMath + TrayMenuModel (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/UiTheme.cs`, `StatusDockMath.cs`, `TrayMenuModel.cs`
- Test: `Assets/Tests/EditMode/Layout/UiThemeTests.cs`, `StatusDockMathTests.cs`, `TrayMenuModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 3파일 작성**

`StatusDockMathTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Layout.Tests
{
    public class StatusDockMathTests
    {
        static readonly Vector2 Screen = new(1920f, 1080f);
        static readonly Vector2 Cell = new(30f, 30f);

        [Test]
        public void Right_AnchorsToRightEdge_StacksUpward()
        {
            var r = StatusDockMath.Solve(4, Cell, Screen, left: false, margin: 12f, spacing: 6f);
            Assert.That(r.Length, Is.EqualTo(4));
            Assert.That(r[0].xMax, Is.EqualTo(Screen.x - 12f).Within(0.01f));
            Assert.That(r[0].yMin, Is.EqualTo(12f).Within(0.01f));
            for (int i = 1; i < 4; i++)
                Assert.That(r[i].yMin, Is.EqualTo(r[i - 1].yMax + 6f).Within(0.01f));
        }

        [Test]
        public void Left_AnchorsToLeftEdge()
        {
            var r = StatusDockMath.Solve(4, Cell, Screen, left: true, margin: 12f, spacing: 6f);
            Assert.That(r[0].xMin, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void ZeroCount_ReturnsEmpty()
        {
            Assert.That(StatusDockMath.Solve(0, Cell, Screen, false, 12f, 6f), Is.Empty);
        }
    }
}
```

`TrayMenuModelTests.cs`:
```csharp
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class TrayMenuModelTests
    {
        static TrayMenuActions DummyActions()
        {
            return new TrayMenuActions
            {
                OpenSettings = () => { }, OpenLogs = () => { },
                ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
                ToggleDockLeft = () => { },
                OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
                Restart = () => { }, Quit = () => { },
                MicOn = () => true, RealTalkOn = () => false, ThinkOn = () => false,
                DockLeft = () => false,
            };
        }

        [Test]
        public void Build_MatchesSpecOrderAndKinds()
        {
            var items = TrayMenuModel.Build(DummyActions());
            var labels = items.Select(i => i.Kind == TrayItemKind.Separator ? "---" : i.Label).ToArray();
            Assert.That(labels, Is.EqualTo(new[]
            {
                "설정", "로그", "---",
                "마이크", "리얼톡", "생각 모드", "상태등 왼쪽에 표시", "---",
                "가이드", "About me", "비밀번호 관리", "---",
                "재시작", "종료",
            }));
        }

        [Test]
        public void CommandIds_AreUniqueAndPositive_ForNonSeparators()
        {
            var items = TrayMenuModel.Build(DummyActions()).Where(i => i.Kind != TrayItemKind.Separator).ToList();
            Assert.That(items.Select(i => i.CommandId).Distinct().Count(), Is.EqualTo(items.Count));
            Assert.That(items.All(i => i.CommandId > 0), Is.True);
        }

        [Test]
        public void ToggleItems_ReflectCheckDelegates()
        {
            var items = TrayMenuModel.Build(DummyActions());
            var mic = items.First(i => i.Label == "마이크");
            Assert.That(mic.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(mic.IsChecked(), Is.True);   // MicOn = () => true
            var rt = items.First(i => i.Label == "리얼톡");
            Assert.That(rt.IsChecked(), Is.False);
        }

        [Test]
        public void ExecuteDelegates_AreWired()
        {
            bool called = false;
            var a = DummyActions();
            a.Quit = () => called = true;
            var quit = TrayMenuModel.Build(a).First(i => i.Label == "종료");
            quit.Execute();
            Assert.That(called, Is.True);
        }
    }
}
```

`UiThemeTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class UiThemeTests
    {
        [Test]
        public void Background_IsSemiOpaqueDark()
        {
            Assert.That(UiTheme.Background.a, Is.EqualTo(0.96f).Within(0.001f));
            Assert.That(UiTheme.Background.maxColorComponent, Is.LessThan(0.2f)); // 다크
        }

        [Test]
        public void TextOnBackground_HasReadableContrast()
        {
            // 간이 상대 휘도 대비 — WCAG 근사 4.5:1 이상
            float L(UnityEngine.Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            float contrast = (L(UiTheme.TextPrimary) + 0.05f) / (L(UiTheme.Background) + 0.05f);
            Assert.That(contrast, Is.GreaterThan(4.5f));
        }

        [Test]
        public void Durations_ArePositiveAndShort()
        {
            Assert.That(UiTheme.WindowShowDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowHideDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowPopScale, Is.InRange(0.8f, 1f));
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 세 타입 미정의 컴파일 에러.

- [ ] **Step 3: 구현**

`UiTheme.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>디자인 토큰 단일 출처 — 다크 커스텀(C안). 액센트 교체는 Accent 하나만 수정.</summary>
    public static class UiTheme
    {
        // 색상
        public static readonly Color Background     = new(0.110f, 0.118f, 0.149f, 0.96f); // #1C1E26 96%
        public static readonly Color Surface        = new(0.149f, 0.161f, 0.224f, 1f);    // #262939
        public static readonly Color SurfaceBorder  = new(0.227f, 0.243f, 0.322f, 1f);    // #3A3E52
        public static readonly Color Accent         = new(0.486f, 0.361f, 1f, 1f);        // #7C5CFF
        public static readonly Color AccentPressed  = new(0.404f, 0.290f, 0.878f, 1f);
        public static readonly Color TextPrimary    = new(0.910f, 0.918f, 0.949f, 1f);    // #E8EAF2
        public static readonly Color TextSecondary  = new(0.545f, 0.565f, 0.659f, 1f);    // #8B90A8
        public static readonly Color Danger         = new(1f, 0.373f, 0.341f, 1f);        // #FF5F57
        public static readonly Color TrackOff       = new(0.290f, 0.302f, 0.369f, 1f);    // #4A4D5E
        public static readonly Color TitleBar       = new(1f, 1f, 1f, 0.04f);

        // 형태
        public const float WindowCornerRadius  = 12f;
        public const float ControlCornerRadius = 6f;
        public const float TitleBarHeight      = 40f;
        public const float ShadowSize          = 24f;

        // 애니메이션
        public const float WindowShowDuration = 0.15f;
        public const float WindowHideDuration = 0.12f;
        public const float WindowPopScale     = 0.96f;

        // 상태등 도킹
        public const float DockMargin  = 12f;
        public const float DockSpacing = 6f;
    }
}
```

`StatusDockMath.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>상태등 도킹 좌표 — 화면 좌/우 하단에서 위로 쌓는 세로 스택 (스크린 픽셀, 원점 좌하단).</summary>
    public static class StatusDockMath
    {
        public static Rect[] Solve(int count, Vector2 cellSize, Vector2 screen,
            bool left, float margin, float spacing)
        {
            var rects = new Rect[Mathf.Max(0, count)];
            float x = left ? margin : screen.x - margin - cellSize.x;
            float y = margin;
            for (int i = 0; i < rects.Length; i++)
            {
                rects[i] = new Rect(x, y, cellSize.x, cellSize.y);
                y += cellSize.y + spacing;
            }
            return rects;
        }
    }
}
```

`TrayMenuModel.cs`:
```csharp
using System;
using System.Collections.Generic;

namespace ProjectLucia.Layout
{
    public enum TrayItemKind { Action, Toggle, Separator }

    public sealed class TrayMenuItem
    {
        public TrayItemKind Kind;
        public int CommandId;         // Win32 메뉴 커맨드 ID (>0, 고유)
        public string Label;
        public Func<bool> IsChecked;  // Toggle 전용
        public Action Execute;        // Action/Toggle
    }

    /// <summary>트레이 메뉴 실행/상태 델리게이트 묶음 — 설치기가 기존 기능 경로로 채운다.</summary>
    public sealed class TrayMenuActions
    {
        public Action OpenSettings, OpenLogs;
        public Action ToggleMic, ToggleRealTalk, ToggleThink, ToggleDockLeft;
        public Action OpenGuide, OpenAbout, OpenPassword, Restart, Quit;
        public Func<bool> MicOn, RealTalkOn, ThinkOn, DockLeft;
    }

    /// <summary>메뉴 항목 테이블 — Win32 비의존(EditMode 테스트 대상). 순서는 스펙 3-3.</summary>
    public static class TrayMenuModel
    {
        public static List<TrayMenuItem> Build(TrayMenuActions a)
        {
            int id = 0;
            TrayMenuItem Act(string label, Action run) =>
                new() { Kind = TrayItemKind.Action, CommandId = ++id, Label = label, Execute = run };
            TrayMenuItem Tog(string label, Action run, Func<bool> chk) =>
                new() { Kind = TrayItemKind.Toggle, CommandId = ++id, Label = label, Execute = run, IsChecked = chk };
            TrayMenuItem Sep() => new() { Kind = TrayItemKind.Separator };

            return new List<TrayMenuItem>
            {
                Act("설정", a.OpenSettings),
                Act("로그", a.OpenLogs),
                Sep(),
                Tog("마이크", a.ToggleMic, a.MicOn),
                Tog("리얼톡", a.ToggleRealTalk, a.RealTalkOn),
                Tog("생각 모드", a.ToggleThink, a.ThinkOn),
                Tog("상태등 왼쪽에 표시", a.ToggleDockLeft, a.DockLeft),
                Sep(),
                Act("가이드", a.OpenGuide),
                Act("About me", a.OpenAbout),
                Act("비밀번호 관리", a.OpenPassword),
                Sep(),
                Act("재시작", a.Restart),
                Act("종료", a.Quit),
            };
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — 신규 10건 포함 total=99, failed=1(기지).

- [ ] **Step 5: 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Layout Assets/Tests/EditMode/Layout
git commit -m "feat(client): 2차 순수 계층 — 디자인 토큰·도킹 좌표·트레이 메뉴 모델"
```
(메시지 끝에 Co-Authored-By: Claude Fable 5 <noreply@anthropic.com> — 이하 전 태스크 동일)

---

### Task P2: UiSprites + WindowAnimator

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/UiSprites.cs`, `Assets/Scripts/ProjectLucia/GUI/WindowAnimator.cs`

- [ ] **Step 1: UiSprites.cs 작성** — 절차 생성 스프라이트 캐시:

```csharp
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>절차 생성 UI 스프라이트 캐시. 부팅 시 1회 생성, 9-slice(border) 지원.
    /// 생성 실패 시 null 반환 — 소비자(리스키너)는 null이면 원본 비주얼 유지.</summary>
    public static class UiSprites
    {
        static Sprite _window, _control, _circle, _shadow;

        public static Sprite RoundedWindow  => _window  ??= MakeRounded((int)Layout.UiTheme.WindowCornerRadius);
        public static Sprite RoundedControl => _control ??= MakeRounded((int)Layout.UiTheme.ControlCornerRadius);
        public static Sprite Circle         => _circle  ??= MakeCircle(24);
        public static Sprite Shadow         => _shadow  ??= MakeShadow(32, 12);

        /// <summary>흰색 라운드 사각형 (radius px 코너, 9-slice). 색은 Image.color로 입힌다.</summary>
        static Sprite MakeRounded(int radius)
        {
            int size = radius * 2 + 4; // 중앙 2px 스트레치 영역
            var tex = NewTex(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, RoundedAlpha(x, y, size, size, radius)));
            tex.Apply();
            var border = Vector4.one * (radius + 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>모서리 반경 기반 커버리지 알파 (1px 안티에일리어싱).</summary>
        static float RoundedAlpha(int x, int y, int w, int h, int radius)
        {
            float cx = Mathf.Clamp(x + 0.5f, radius, w - radius);
            float cy = Mathf.Clamp(y + 0.5f, radius, h - radius);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            return Mathf.Clamp01(radius - d + 0.5f);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = NewTex(size, size);
            float r = size / 2f - 0.5f;
            var c = new Vector2(size / 2f, size / 2f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>부드러운 그림자: 중심 불투명 코어 + falloff px 가장자리 감쇠 (9-slice).</summary>
        static Sprite MakeShadow(int size, int falloff)
        {
            var tex = NewTex(size, size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Min(x + 0.5f, size - x - 0.5f);
                float dy = Mathf.Min(y + 0.5f, size - y - 0.5f);
                float t = Mathf.Clamp01(Mathf.Min(dx, dy) / falloff);
                float a = t * t * (3f - 2f * t); // SmoothStep 감쇠
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
            tex.Apply();
            var border = Vector4.one * (falloff + 2);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }
    }
}
```

- [ ] **Step 2: WindowAnimator.cs 작성**

```csharp
using System;
using System.Collections;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>창/패널 등장·퇴장: 페이드 + 스케일 팝(0.96→1).
    /// OnEnable에서 자동 등장 재생 — SetActive(true)만 부르는 기존 열기 경로와 호환.
    /// 퇴장은 Hide() 호출자(크롬 ✕ 등)만 애니메이션 — 기존 SetActive(false) 경로는 즉시 닫힘(허용).</summary>
    public class WindowAnimator : MonoBehaviour
    {
        public float ShowDuration = UiTheme.WindowShowDuration;
        public float HideDuration = UiTheme.WindowHideDuration;

        CanvasGroup _cg;
        Coroutine _running;

        void Awake()
        {
            _cg = GetComponent<CanvasGroup>();
            if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>();
        }

        void OnEnable()
        {
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(CoPlay(show: true, null));
        }

        public void Hide(Action onHidden = null)
        {
            if (!gameObject.activeInHierarchy)
            {
                onHidden?.Invoke();
                return;
            }
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(CoPlay(show: false, () =>
            {
                gameObject.SetActive(false);
                onHidden?.Invoke();
            }));
        }

        IEnumerator CoPlay(bool show, Action onDone)
        {
            float dur = show ? ShowDuration : HideDuration;
            float from = show ? 0f : 1f;
            float to = 1f - from;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float eased = p * p * (3f - 2f * p);
                float k = Mathf.Lerp(from, to, eased);
                _cg.alpha = k;
                float s = Mathf.Lerp(UiTheme.WindowPopScale, 1f, k);
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            _cg.alpha = to;
            transform.localScale = to >= 1f ? Vector3.one
                : new Vector3(UiTheme.WindowPopScale, UiTheme.WindowPopScale, 1f);
            if (to >= 1f) transform.localScale = Vector3.one;
            _running = null;
            onDone?.Invoke();
        }

        void OnDisable()
        {
            // 외부 SetActive(false)로 즉시 닫힌 경우 상태 원복 (다음 열기 대비)
            _cg.alpha = 1f;
            transform.localScale = Vector3.one;
            _running = null;
        }
    }
}
```

주의: `transform.localScale` 조작은 1차 시스템과의 충돌 확인 필요 — 위성(말풍선)은 `SatelliteLayoutEngine.ApplyScale`이 매 프레임 localScale=uiScale로 덮는다. **말풍선에는 WindowAnimator의 스케일 트랙이 무력화되므로**, 말풍선용은 페이드만 동작(engine이 덮는 건 x/y뿐이라 충돌은 없고 팝만 안 보임 — 허용, 주석 명시). 설정/로그 창은 엔진 관리 밖이라 정상 동작.

- [ ] **Step 3: 컴파일 검증 → 커밋**
```bash
git add Assets/Scripts/ProjectLucia/GUI/UiSprites.cs* Assets/Scripts/ProjectLucia/GUI/WindowAnimator.cs*
git commit -m "feat(client): 절차 생성 스프라이트 + 창 등장/퇴장 애니메이터"
```

---

### Task P3: WindowChrome + 설정/로그 창 장착

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/WindowChrome.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (AttachWindow 확장)

- [ ] **Step 1: 기존 닫기 경로 확인** — `SettingController.cs`/`LogController.cs`를 Read해서 설정창/로그창을 닫는 기존 public 메서드(씬 닫기 버튼의 onClick 대상)를 확정. (조사 기준 설정창은 CallSettingData(false) 계열, 로그창은 열기/닫기 토글 — 실코드로 확정하고 보고에 명시)

- [ ] **Step 2: WindowChrome.cs 작성**

```csharp
using ProjectLucia.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI
{
    /// <summary>다크 커스텀 창 크롬: 라운드 배경 + 그림자 + 타이틀바(제목/✕). 런타임 조립(씬 무수정).</summary>
    public class WindowChrome : MonoBehaviour
    {
        public string Title = "";
        /// <summary>✕ 클릭 시 실행 — 설치기가 기존 닫기 경로로 배선. null이면 애니메이터 Hide→SetActive(false).</summary>
        public System.Action CloseAction;

        RectTransform _rt;

        public void Build()
        {
            _rt = (RectTransform)transform;

            // 1) 그림자 — 첫 자식(가장 뒤) 스트레치 + 사방 확장
            if (UiSprites.Shadow != null && transform.Find("ChromeShadow") == null)
            {
                var shadow = NewChild("ChromeShadow", _rt, first: true);
                Stretch(shadow, -UiTheme.ShadowSize);
                var img = shadow.gameObject.AddComponent<Image>();
                img.sprite = UiSprites.Shadow;
                img.type = Image.Type.Sliced;
                img.color = new Color(0f, 0f, 0f, 0.5f);
                img.raycastTarget = false;
            }

            // 2) 배경 — 루트 Image를 라운드 다크로 교체
            var bg = GetComponent<Image>();
            if (bg != null && UiSprites.RoundedWindow != null)
            {
                bg.sprite = UiSprites.RoundedWindow;
                bg.type = Image.Type.Sliced;
                bg.color = UiTheme.Background;
            }

            // 3) 타이틀바
            if (transform.Find("ChromeTitleBar") == null)
            {
                var bar = NewChild("ChromeTitleBar", _rt, first: false);
                bar.anchorMin = new Vector2(0f, 1f);
                bar.anchorMax = new Vector2(1f, 1f);
                bar.pivot = new Vector2(0.5f, 1f);
                bar.offsetMin = new Vector2(0f, -UiTheme.TitleBarHeight);
                bar.offsetMax = Vector2.zero;
                var barImg = bar.gameObject.AddComponent<Image>();
                barImg.sprite = UiSprites.RoundedWindow;
                barImg.type = Image.Type.Sliced;
                barImg.color = UiTheme.TitleBar;

                var titleGo = NewChild("Title", bar, first: false);
                titleGo.anchorMin = new Vector2(0f, 0f);
                titleGo.anchorMax = new Vector2(1f, 1f);
                titleGo.offsetMin = new Vector2(14f, 0f);
                titleGo.offsetMax = new Vector2(-46f, 0f);
                var text = titleGo.gameObject.AddComponent<TextMeshProUGUI>();
                text.text = Title;
                text.fontSize = 15f;
                text.color = UiTheme.TextPrimary;
                text.alignment = TextAlignmentOptions.MidlineLeft;
                text.raycastTarget = false;

                var closeGo = NewChild("Close", bar, first: false);
                closeGo.anchorMin = new Vector2(1f, 0.5f);
                closeGo.anchorMax = new Vector2(1f, 0.5f);
                closeGo.pivot = new Vector2(1f, 0.5f);
                closeGo.sizeDelta = new Vector2(36f, 28f);
                closeGo.anchoredPosition = new Vector2(-6f, 0f);
                var closeImg = closeGo.gameObject.AddComponent<Image>();
                closeImg.sprite = UiSprites.RoundedControl;
                closeImg.type = Image.Type.Sliced;
                closeImg.color = new Color(1f, 1f, 1f, 0f); // 평시 투명, 호버 틴트
                var btn = closeGo.gameObject.AddComponent<Button>();
                var colors = btn.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 0.28f, 0.25f, 0.85f);
                colors.pressedColor = new Color(0.8f, 0.2f, 0.18f, 0.95f);
                colors.fadeDuration = 0.08f;
                btn.colors = colors;
                btn.onClick.AddListener(OnCloseClicked);

                var xGo = NewChild("X", closeGo, first: false);
                Stretch(xGo, 0f);
                var x = xGo.gameObject.AddComponent<TextMeshProUGUI>();
                x.text = "\u2715";
                x.fontSize = 13f;
                x.color = UiTheme.TextPrimary;
                x.alignment = TextAlignmentOptions.Center;
                x.raycastTarget = false;
            }

            // 4) 드래그 스트립 높이를 타이틀바와 동기화
            var win = GetComponent<DraggableWindow>();
            if (win != null) win.TitleStripHeight = UiTheme.TitleBarHeight;
        }

        void OnCloseClicked()
        {
            var anim = GetComponent<WindowAnimator>();
            if (anim != null)
                anim.Hide(() => CloseAction?.Invoke());
            else
            {
                gameObject.SetActive(false);
                CloseAction?.Invoke();
            }
        }

        static RectTransform NewChild(string name, RectTransform parent, bool first)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            if (first) rt.SetAsFirstSibling();
            return rt;
        }

        static void Stretch(RectTransform rt, float expand)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-expand, -expand);
            rt.offsetMax = new Vector2(expand, expand);
        }
    }
}
```

주의: `CloseAction`은 크롬이 이미 SetActive(false)를 끝낸 **뒤에** 호출된다 — 기존 닫기 메서드가 SetActive(false)를 또 불러도 무해(이미 비활성)여야 한다. Step 1에서 확인한 닫기 메서드가 토글식(현재 상태 반전)이면 CloseAction에 넣지 말고 상태 동기화 메서드만 호출하도록 조정(구현자 판단, 보고 명시).

- [ ] **Step 3: 설치기 확장** — `AttachWindow` 헬퍼에서 DraggableWindow 부착 후:
```csharp
            var anim = panel.GetComponent<WindowAnimator>() ?? panel.AddComponent<WindowAnimator>();
            var chrome = panel.GetComponent<WindowChrome>() ?? panel.AddComponent<WindowChrome>();
            chrome.Title = title;       // AttachWindow에 string title 매개변수 추가 ("설정"/"로그")
            chrome.CloseAction = close; // AttachWindow에 System.Action close 매개변수 추가 (Step 1 확인 경로)
            chrome.Build();
```
(호출부 2곳에 title/close 인자 전달. close는 SettingController/LogController의 실제 상태 동기화 경로.)

- [ ] **Step 4: 컴파일 → 테스트(total=99, failed=1) → 커밋**
```bash
git commit -m "feat(client): 다크 창 크롬 — 타이틀바·닫기·그림자·라운드 (런타임 조립)"
```

---
### Task P4: RuntimeReskinner + ToggleSwitchVisual

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/RuntimeReskinner.cs`, `Assets/Scripts/ProjectLucia/GUI/ToggleSwitchVisual.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs`

- [ ] **Step 1: 대상 구조 확인** — 설정창(SidePanel 프리팹)과 씬에서 실제 컨트롤 구성을 Read/grep으로 확인: Toggle의 Background/Checkmark 구조, TMP_Dropdown 템플릿, Slider/Scrollbar 파트, Button 이미지, TMP_InputField. 아이콘성 Image(스프라이트가 `option_*`/`Emojis`/`CalenderImg` 계열)는 **리스킨 제외 목록**으로 잡는다.

- [ ] **Step 2: ToggleSwitchVisual.cs 작성**

```csharp
using ProjectLucia.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI
{
    /// <summary>Toggle을 스위치 형태로: 트랙(라운드) + 노브(원). 상태에 따라 노브 이동·트랙 색 전환.</summary>
    public class ToggleSwitchVisual : MonoBehaviour
    {
        Toggle _toggle;
        Image _track;
        RectTransform _knob;
        const float TrackW = 38f, TrackH = 20f, KnobD = 14f, Pad = 3f;

        public static void Apply(Toggle toggle)
        {
            if (toggle == null || toggle.GetComponent<ToggleSwitchVisual>() != null) return;
            var v = toggle.gameObject.AddComponent<ToggleSwitchVisual>();
            v.BuildInternal(toggle);
        }

        void BuildInternal(Toggle toggle)
        {
            _toggle = toggle;
            // 기존 그래픽 숨김 (원본 보존 — 비활성만)
            if (toggle.targetGraphic != null) toggle.targetGraphic.gameObject.SetActive(false);
            if (toggle.graphic != null && toggle.graphic.gameObject != toggle.gameObject)
                toggle.graphic.gameObject.SetActive(false);

            // 트랙
            var trackGo = new GameObject("SwitchTrack", typeof(RectTransform));
            var trackRt = (RectTransform)trackGo.transform;
            trackRt.SetParent(toggle.transform, false);
            trackRt.anchorMin = new Vector2(1f, 0.5f);
            trackRt.anchorMax = new Vector2(1f, 0.5f);
            trackRt.pivot = new Vector2(1f, 0.5f);
            trackRt.sizeDelta = new Vector2(TrackW, TrackH);
            trackRt.anchoredPosition = Vector2.zero;
            _track = trackGo.AddComponent<Image>();
            _track.sprite = UiSprites.RoundedControl;
            _track.type = Image.Type.Sliced;
            _track.raycastTarget = false;

            // 노브
            var knobGo = new GameObject("SwitchKnob", typeof(RectTransform));
            _knob = (RectTransform)knobGo.transform;
            _knob.SetParent(trackRt, false);
            _knob.sizeDelta = new Vector2(KnobD, KnobD);
            _knob.anchorMin = new Vector2(0f, 0.5f);
            _knob.anchorMax = new Vector2(0f, 0.5f);
            var knobImg = knobGo.AddComponent<Image>();
            knobImg.sprite = UiSprites.Circle;
            knobImg.color = Color.white;
            knobImg.raycastTarget = false;

            toggle.onValueChanged.AddListener(_ => Refresh(true));
            Refresh(false);
        }

        void Refresh(bool animate)
        {
            bool on = _toggle.isOn;
            _track.color = on ? UiTheme.Accent : UiTheme.TrackOff;
            float x = on ? TrackW - Pad - KnobD / 2f : Pad + KnobD / 2f;
            _knob.anchoredPosition = new Vector2(x, 0f);
            // animate는 1차 구현에서는 즉시 반영 — 부드러운 이동은 선택(코루틴 3줄, 구현자 재량)
        }
    }
}
```

- [ ] **Step 3: RuntimeReskinner.cs 작성** — 정적 유틸, 두 프리셋:

```csharp
using ProjectLucia.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI
{
    /// <summary>다크 커스텀 런타임 리스킨(씬 무수정). 아이콘성 스프라이트는 건드리지 않는다.</summary>
    public static class RuntimeReskinner
    {
        /// <summary>설정/로그 창 내부: 컨트롤 전면 리스킨.</summary>
        public static void ApplyWindow(RectTransform root)
        {
            if (root == null || UiSprites.RoundedControl == null) return;

            foreach (var toggle in root.GetComponentsInChildren<Toggle>(true))
                ToggleSwitchVisual.Apply(toggle);

            foreach (var sel in root.GetComponentsInChildren<Selectable>(true))
            {
                var img = sel.targetGraphic as Image;
                if (sel is Toggle) continue; // 스위치가 처리
                if (img != null && !IsIconSprite(img.sprite))
                {
                    img.sprite = UiSprites.RoundedControl;
                    img.type = Image.Type.Sliced;
                    img.color = UiTheme.Surface;
                }
                var colors = sel.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.15f, 1.15f, 1.25f, 1f);
                colors.pressedColor = new Color(0.85f, 0.85f, 0.95f, 1f);
                colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
                sel.colors = colors;
            }

            foreach (var slider in root.GetComponentsInChildren<Slider>(true))
                TintSliderParts(slider.fillRect, slider.targetGraphic as Image);
            foreach (var sb in root.GetComponentsInChildren<Scrollbar>(true))
                if (sb.handleRect != null && sb.handleRect.GetComponent<Image>() is { } h)
                { h.sprite = UiSprites.RoundedControl; h.type = Image.Type.Sliced; h.color = UiTheme.Accent; }

            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (!text.transform.IsChildOf(FindChromeBar(root))) // 크롬 텍스트는 이미 처리됨
                    text.color = NearWhite(text.color) ? UiTheme.TextPrimary : text.color;
        }

        /// <summary>말풍선/입력창/이모지/메뉴/잠금: 배경+텍스트만 가볍게.</summary>
        public static void ApplyPanelLight(RectTransform root)
        {
            if (root == null || UiSprites.RoundedControl == null) return;
            var bg = root.GetComponent<Image>();
            if (bg != null && !IsIconSprite(bg.sprite))
            {
                bg.sprite = UiSprites.RoundedWindow != null ? UiSprites.RoundedWindow : UiSprites.RoundedControl;
                bg.type = Image.Type.Sliced;
                bg.color = UiTheme.Background;
            }
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (NearWhite(text.color) || NearBlack(text.color)) text.color = UiTheme.TextPrimary;
        }

        static void TintSliderParts(RectTransform fillRect, Image handle)
        {
            if (fillRect != null && fillRect.GetComponent<Image>() is { } fill)
            { fill.sprite = UiSprites.RoundedControl; fill.type = Image.Type.Sliced; fill.color = UiTheme.Accent; }
            if (handle != null) handle.color = Color.white;
        }

        static bool IsIconSprite(Sprite s)
        {
            if (s == null) return false;
            var n = s.name;
            return n.StartsWith("option_") || n.StartsWith("ws_") || n.Contains("Emoji")
                || n.Contains("Calender") || n.Contains("emotion");
        }

        static bool NearWhite(Color c) => c.r > 0.7f && c.g > 0.7f && c.b > 0.7f;
        static bool NearBlack(Color c) => c.r < 0.35f && c.g < 0.35f && c.b < 0.35f;

        static Transform FindChromeBar(RectTransform root)
        {
            var bar = root.Find("ChromeTitleBar");
            return bar != null ? bar : root; // 없으면 root 반환(IsChildOf(root)는 항상 참 → 스킵 없음 방지용 아님 — 크롬 없을 땐 전 텍스트 대상)
        }
    }
}
```
주의: `FindChromeBar`의 root 폴백은 "크롬 없으면 모든 텍스트가 root의 자식이라 스킵됨"이 되는 논리 오류가 있다 — **null 반환 + 호출부 null 체크로 구현**하라(위 코드를 그대로 쓰지 말 것, 계획 단계에서 인지된 결함).

- [ ] **Step 4: 설치기 배선** — AttachWindow 뒤에 창 2종 `RuntimeReskinner.ApplyWindow`, 말풍선/입력창/이모지/우클릭 메뉴(RightClickAlert)/LockPanel에 `ApplyPanelLight`. TMP_Dropdown의 런타임 생성 리스트("Dropdown List")는 열릴 때 생성되므로 템플릿(child "Template")에 ApplyWindow가 닿는지 확인(GetComponentsInChildren(true)가 비활성 템플릿 포함 — 확인만).

- [ ] **Step 5: 컴파일 → 테스트 → 커밋**
```bash
git commit -m "feat(client): 다크 리스킨 — 스위치 토글·컨트롤 팔레트·패널 배경 (런타임)"
```

---

### Task P5: TrayIconService + 작업표시줄 숨김

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Windows/TrayIconService.cs`
- Modify: `Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs` (WS_EX_TOOLWINDOW), `Assets/Scripts/ProjectLucia/GUI/UiRebuildInstaller.cs` (설치+델리게이트 배선)

- [ ] **Step 1: 기존 기능 경로 확인** — Read로 확정: 설정창 열기(씬 Settings 버튼 onClick 대상), 로그창 열기, 마이크 토글(StreamingSampleMic 경유 Mics 버튼 경로), RealTalk 토글(SettingController:627 부근), Think 토글(ToggleManager:342 부근), 가이드/About(InstructionController), 비밀번호 관리(SettingController의 비밀번호 다이얼로그 열기), 종료(PowerController). 각각의 public 진입 메서드와 현재 상태 읽기(Func<bool>용 SettingData/필드)를 표로 보고.

- [ ] **Step 2: TrayIconService.cs 작성** — 핵심 구조 (P/Invoke 시그니처는 표준 그대로):

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Windows
{
    /// <summary>시스템 트레이 아이콘 + 네이티브 우클릭 메뉴. 에디터에서는 비활성(#if !UNITY_EDITOR 게이트).
    /// 메뉴 항목은 TrayMenuModel(순수)이 정의 — 이 클래스는 Win32 어댑터만 담당.</summary>
    public class TrayIconService : MonoBehaviour
    {
        const int WmTrayIcon = 0x0400 + 1; // WM_USER+1
        const int WmRButtonUp = 0x0205;
        const int WmLButtonUp = 0x0202;
        const int WmCommandDispatch = 0;   // TrackPopupMenu TPM_RETURNCMD 사용 — WM_COMMAND 미사용

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NotifyIconData
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            // (이후 필드는 NIF_INFO 미사용이라 생략 가능하지만 cbSize 정합을 위해 전체 선언 권장 — 구현 시 표준 정의 사용)
        }

        delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int msg, ref NotifyIconData data);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr newProc);
        [DllImport("user32.dll")] static extern IntPtr CallWindowProc(IntPtr prevProc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(IntPtr hMenu, int flags, IntPtr idNewItem, string content);
        [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr hMenu, int flags, int x, int y, int reserved, IntPtr hWnd, IntPtr rect);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr hMenu);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pt);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ExtractIcon(IntPtr hInst, string file, int index);
        [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }

        const int NimAdd = 0, NimDelete = 2;
        const int NifMessage = 1, NifIcon = 2, NifTip = 4;
        const int GwlpWndProc = -4;
        const int MfString = 0, MfSeparator = 0x800, MfChecked = 8;
        const int TpmReturnCmd = 0x100, TpmRightButton = 2;

        List<TrayMenuItem> _items;
        IntPtr _hWnd;
        IntPtr _prevProc;
        WndProcDelegate _proc; // GC 보호 — 필드 유지 필수
        NotifyIconData _data;
        readonly Queue<int> _pendingCommands = new();
        public bool Installed { get; private set; }

        public void Install(List<TrayMenuItem> items, string tooltip)
        {
            _items = items;
#if !UNITY_EDITOR
            _hWnd = GetActiveWindow();
            if (_hWnd == IntPtr.Zero) { Debug.LogError("[Tray] 창 핸들 없음"); return; }

            _proc = HookProc;
            _prevProc = SetWindowLongPtr(_hWnd, GwlpWndProc, Marshal.GetFunctionPointerForDelegate(_proc));

            var icon = ExtractIcon(IntPtr.Zero, Application.dataPath.Replace("_Data", ".exe").Replace('/', '\\'), 0);
            _data = new NotifyIconData
            {
                cbSize = Marshal.SizeOf<NotifyIconData>(),
                hWnd = _hWnd, uID = 1,
                uFlags = NifMessage | NifIcon | NifTip,
                uCallbackMessage = WmTrayIcon,
                hIcon = icon, szTip = tooltip,
            };
            Installed = Shell_NotifyIcon(NimAdd, ref _data);
            if (!Installed) Debug.LogError("[Tray] 아이콘 등록 실패 — 작업표시줄 유지");
#endif
        }

        IntPtr HookProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (msg == WmTrayIcon)
                {
                    int ev = (int)lParam & 0xFFFF;
                    if (ev == WmRButtonUp || ev == WmLButtonUp) ShowMenu();
                    return IntPtr.Zero;
                }
            }
            catch (Exception e) { Debug.LogError("[Tray] " + e.Message); }
            return CallWindowProc(_prevProc, hWnd, msg, wParam, lParam);
        }

        void ShowMenu()
        {
            var menu = CreatePopupMenu();
            foreach (var item in _items)
            {
                if (item.Kind == TrayItemKind.Separator)
                    AppendMenu(menu, MfSeparator, IntPtr.Zero, null);
                else
                {
                    int flags = MfString;
                    if (item.Kind == TrayItemKind.Toggle && item.IsChecked != null && item.IsChecked())
                        flags |= MfChecked;
                    AppendMenu(menu, flags, (IntPtr)item.CommandId, item.Label);
                }
            }
            SetForegroundWindow(_hWnd);
            GetCursorPos(out var pt);
            int cmd = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, 0, _hWnd, IntPtr.Zero);
            DestroyMenu(menu);
            if (cmd > 0) lock (_pendingCommands) _pendingCommands.Enqueue(cmd);
        }

        void Update()
        {
            while (true)
            {
                int cmd;
                lock (_pendingCommands)
                {
                    if (_pendingCommands.Count == 0) return;
                    cmd = _pendingCommands.Dequeue();
                }
                var item = _items?.Find(i => i.CommandId == cmd);
                item?.Execute?.Invoke();
            }
        }

        void OnApplicationQuit() => Remove();
        void OnDestroy() => Remove();

        void Remove()
        {
#if !UNITY_EDITOR
            if (Installed) { Shell_NotifyIcon(NimDelete, ref _data); Installed = false; }
            if (_prevProc != IntPtr.Zero && _hWnd != IntPtr.Zero)
            { SetWindowLongPtr(_hWnd, GwlpWndProc, _prevProc); _prevProc = IntPtr.Zero; }
#endif
        }
    }
}
```
구현 시 확인: (a) NotifyIconData는 표준 전체 필드 선언(cbSize 정합), (b) `GetActiveWindow`는 TransparentApp이 캐시한 핸들이 있으면 그걸 재사용(Read로 확인, public 노출 필요 시 프로퍼티 추가), (c) 64비트 전용이므로 SetWindowLongPtr 직접 호출 OK.

- [ ] **Step 3: 작업표시줄 숨김** — `TransparentApp.cs` Read 후: EXSTYLE 상수에 `WsExToolWindow = 0x80` 추가, 초기 설정과 `SetWindows()`의 두 분기 모두에 `| WsExToolWindow` 합류. **단, 트레이 설치 성공 후에만** 적용(진입점 상실 방지) — TrayIconService.Installed를 설치기가 확인하고 TransparentApp에 `EnableToolWindow()` 같은 메서드를 추가해 호출하는 구조(플래그 필드 + SetWindows 재호출).

- [ ] **Step 4: 설치기 배선** — Step 1에서 확정한 경로로 TrayMenuActions 채우고:
```csharp
            var tray = host.AddComponent<TrayIconService>();
            var actions = new TrayMenuActions { /* Step 1 표의 실제 경로들 */ };
            tray.Install(TrayMenuModel.Build(actions), "Lucia");
            if (tray.Installed) transparentApp.EnableToolWindow();
```
StatusDockLeft 토글은 P6의 StatusDock과 연동(신규 SettingData.StatusDockLeft + PlayerPrefs 키 "StatusDockLeft" — P6에서 정의하므로 이 태스크에서는 임시로 필드만 추가).

- [ ] **Step 5: 컴파일 → 테스트 → 커밋**
```bash
git commit -m "feat(client): 시스템 트레이 아이콘 + 네이티브 메뉴 + 작업표시줄 숨김"
```

---

### Task P6: 아이콘 재편 — 액션 퇴역 + StatusDock

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/StatusDock.cs`
- Modify: `UiRebuildInstaller.cs`, `SatelliteLayoutEngine.cs`(변경 없음이 이상적 — Icons 배열을 빈 배열로 주입), `IconVisibilityController.cs`(축소), `Assets/Scripts/ProjectLucia/Status/SettingData.cs`(StatusDockLeft)

- [ ] **Step 1: StatusDock.cs 작성**

```csharp
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.GUI
{
    /// <summary>상태등을 화면 좌/우 하단에 상시 도킹. SettingData.StatusDockLeft 변경 즉시 반영.</summary>
    public class StatusDock : MonoBehaviour
    {
        public RectTransform[] Lights; // 상태등 4개 (StatusPanel 자식들)
        bool _lastLeft;
        int _lastW, _lastH;

        void LateUpdate()
        {
            bool left = ProjectLucia.Status.SettingData.StatusDockLeft;
            if (left == _lastLeft && Screen.width == _lastW && Screen.height == _lastH) return;
            _lastLeft = left; _lastW = Screen.width; _lastH = Screen.height;
            Apply(left);
        }

        public void Apply(bool left)
        {
            if (Lights == null || Lights.Length == 0) return;
            var cell = Lights[0].rect.size;
            var rects = StatusDockMath.Solve(Lights.Length, cell,
                new Vector2(Screen.width, Screen.height), left, UiTheme.DockMargin, UiTheme.DockSpacing);
            for (int i = 0; i < Lights.Length && i < rects.Length; i++)
            {
                Lights[i].localScale = Vector3.one;
                Lights[i].position = new Vector3(rects[i].x, rects[i].y, 0f); // pivot(0,0) 전제 — 설치기가 정규화
            }
        }
    }
}
```

- [ ] **Step 2: 설치기 재편** — Read 후 다음을 수정:
- `engine.Icons`에 빈 배열 주입(또는 배선 자체 제거) — OptionPanel 아이콘 5개는 `SetActive(false)`로 퇴역(씬 보존, 기능은 트레이가 대체). `engine.Status = null`(엔진 Status 슬롯 중단).
- StatusPanel 자식 4개를 NormalizeRect(pivot(0,0)) 후 `StatusDock` 설치(`Lights` 배선) + `Apply(SettingData.StatusDockLeft)` 1회.
- `IconVisibilityController`: IconGroup 배선 제거(빈 리스트), StatusGroup 배선 제거(상시 — CanvasGroup alpha 1 고정), InputGroup 유지. **IconVisibilityController.cs에서 StatusGroup 관련 분기 삭제**하고 클래스 주석을 "입력창 표시 정책"으로 갱신. IsIconFade 의미 축소(0=항상, 1·2=근접) — 기존 설정값 호환(1/2 동작 동일).
- ClickThrough: 퇴역 아이콘 5개는 비활성이라 판정에서 자연 제외(activeInHierarchy 가드) — 등록 정리는 불필요하나 상태등 rect 등록은 유지.
- `SettingData.cs`에 `public static bool StatusDockLeft = false;` + SaveController에 PlayerPrefs "StatusDockLeft" 저장/로드 1쌍 추가(기존 항목 패턴 모방). 트레이 토글 델리게이트가 이 값을 뒤집고 저장.

- [ ] **Step 3: 컴파일 → 테스트 → 커밋**
```bash
git commit -m "feat(client): 액션 아이콘 트레이 이관·퇴역 + 상태등 우측 하단 도킹"
```

---

### Task P7: 설정창 정리 + 통합 마무리

**Files:**
- Modify: `UiRebuildInstaller.cs` (설정창 항목 숨김), 필요 시 `SettingController.cs`

- [ ] **Step 1: 설정창에서 트레이 이관 항목 숨김** — 설정창(Etc 탭 등)에서 종료/비밀번호 변경/가이드/About me 버튼 오브젝트를 이름으로 찾아 `SetActive(false)` (씬 보존). 이름/위치는 씬 grep + SettingController Read로 확정. 레이아웃 그룹이 있으면 숨김만으로 재배치되고, 절대 배치면 남은 항목 y 보정(P14 우클릭 메뉴에서 쓴 실측 재배치 패턴 재사용).

- [ ] **Step 2: 전체 테스트** — total=99, failed=1(기지)만.

- [ ] **Step 3: 실빌드 스모크 체크리스트 (사용자와 함께)**
1. 트레이 아이콘 표시, 우클릭 메뉴 전 항목 동작(설정/로그/토글 3종 체크 반영/가이드/About/비밀번호/재시작/종료)
2. 작업표시줄에 앱 없음, Alt+Tab에도 없음
3. 상태등 우측 하단 상시 표시, 트레이 메뉴로 좌측 전환 즉시 반영
4. 설정/로그 창: 다크 크롬(타이틀바 드래그·✕ 닫기), 등장 팝 애니메이션, 리스킨 후 전 컨트롤 조작 가능(토글 스위치·드롭다운·슬라이더)
5. 말풍선/입력창 다크 스타일, 캐릭터 곁에는 이 둘+이모지만 남음
6. 설정창에서 이관 항목 사라짐 + 남은 항목 정상
7. 재시작 메뉴 동작(앱 재기동)
8. 1차 잔여 확인: 잠금 화면 중앙, 드롭다운 오버플로 클릭 (1차 체크리스트 병행)
9. Explorer 강제 재시작(작업 관리자) 후 트레이 아이콘 자동 복구
10. 잠금 화면 중 트레이: 종료/재시작/상태등 토글만 동작, 나머지 차단
11. IconFade 구 저장값(2)으로 부팅 → "입력창 근접 시 표시" 표시·저장 후 1 유지
12. GPU VRAM 행 다크 텍스트 + 80% 초과 시 Danger 색
13. 트레이 '재시작' 연타 → 새 프로세스 1개만
14. 창 ✕ 직후 즉시 트레이 '설정' 재열기 — 알파 스냅·상태 꼬임 없음
15. 로그 창 닫힘 애니메이션 중 설정 열기 — 로그 재진입 없음
16. 마이크 환경 미충족 상태 트레이 '마이크' → 에러 액션 + 체크 미변경
17. DPI 150%·다중 모니터에서 상태등 도킹·트레이 메뉴 위치
18. 에디터 플레이 모드 — 트레이 미설치 폴백으로 캐릭터 곁 아이콘 표시(개발 흐름)
19. [사용자 결정 확인] 트레이 '설정'/'로그'가 토글(열려 있으면 닫힘) — 항상 열기로 바꿀지
20. [사용자 결정 확인] 트레이 '종료'가 확인 팝업 없이 즉시 종료 — 유지할지

- [ ] **Step 4: 커밋**
```bash
git commit -m "feat(client): 설정창 정리 — 트레이 이관 항목 숨김·재배치"
```

---

## 계획 자체 검토 노트

- 스펙 커버리지: 요구1(C안 스킨)=P2·P3·P4, 요구2(상태등 도킹)=P1·P6, 요구3·4·5(트레이+메뉴+작업표시줄)=P1·P5, 요구6(애니메이션)=P2·P3, 요구7(설정창 정리)=P7, 요구8(씬 무수정·절차 스프라이트)=전 태스크 공통.
- 알려진 리스크: (a) TrackPopupMenu가 Unity 메시지 펌프 안에서 모달로 도는 동안 렌더링이 멈출 수 있음 — 메뉴 표시 중 앱 프리즈는 트레이 메뉴 특성상 수용(다른 트레이 앱과 동일). (b) WndProc 후킹은 IL2CPP에서 [MonoPInvokeCallback]이 필요할 수 있음 — 빌드 백엔드가 Mono면 불필요, 구현 시 ProjectSettings 확인(문제 시 보고). (c) 리스킨 휴리스틱(IsIconSprite)은 스프라이트 이름 의존 — 스모크에서 아이콘 오염 발견 시 제외 목록 보강.
- RuntimeReskinner의 FindChromeBar 폴백 결함은 계획 단계에서 인지 — 구현 시 null 반환으로 수정할 것(P4 Step 3 주의).

