# 표시 모니터 선택 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설정에서 표시 모니터를 선택하면 캐릭터 창(투명 전체화면)과 실시간 화면 캡처가 그 모니터로 이동한다.

**Architecture:** Unity 6 공식 API(`Screen.GetDisplayLayout` + `Screen.MoveMainWindowTo`)로 창을 이동하고, 이동 완료 후 Win32 `MonitorFromWindow`+`GetMonitorInfo`로 실제 모니터의 가상 데스크톱 좌표를 얻어 `DesktopCapture`(캡처)와 `WorkAreaProvider`(작업표시줄 회피)에 공급한다. 순수 로직(라벨·매칭·좌표 변환)은 `OpenMascotAI.Layout` asmdef에 두고 EditMode 테스트를 붙인다. 설정 UI는 기존 베이커 패턴(에디터 1회 실행·멱등·SelfCheck)으로 MainScene에 굽는다.

**Tech Stack:** Unity 6000.3.5f2 / C# / Win32 P-Invoke(user32) / NUnit(EditMode)

**적용 시점(스펙 보정):** 스펙의 "설정 변경 시 즉시 적용"은 이 앱의 설정 커밋 모델(Draft → 확인 시 CommitDraft → RunCommitSideEffects)과 어긋난다. RealtimePixel과 같은 방식으로 **확인 버튼 커밋 시 적용**한다(취소 시 창이 이동했다 되돌아오는 복잡성 제거).

**전제:** 브랜치 `feature/monitor-selection`(main 분기). 배치 실행(컴파일·테스트·베이크·빌드)은 Unity 에디터가 프로젝트를 열고 있으면 실패한다 — 실행 전 에디터를 닫는다. Unity 경로는 `C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe`(없으면 `Get-ChildItem "C:\Program Files\Unity\Hub\Editor"`로 확인). 작업 디렉터리 = `OpenMascotAI_Client`.

**검증 기준선(2026-08-22):** EditMode 899/900 — 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존 실패라 무시.

---

### Task 1: MonitorSelectionModel — 라벨 생성·매칭 (순수 로직, TDD)

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Layout/MonitorSelectionModel.cs`
- Test: `Assets/Tests/EditMode/Layout/MonitorSelectionModelTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/MonitorSelectionModelTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class MonitorSelectionModelTests
    {
        static List<MonitorSelectionModel.MonitorDesc> TwoMonitors() => new()
        {
            new MonitorSelectionModel.MonitorDesc("LG ULTRAGEAR", 2560, 1440),
            new MonitorSelectionModel.MonitorDesc("DELL U2419", 1920, 1080),
        };

        [Test]
        public void FormatLabel_Primary_HasIndexNameSizeAndPrimaryMark()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(0, "LG ULTRAGEAR", 2560, 1440),
                Is.EqualTo("1: LG ULTRAGEAR (2560×1440, 주)"));
        }

        [Test]
        public void FormatLabel_Secondary_NoPrimaryMark()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(1, "DELL U2419", 1920, 1080),
                Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void FormatLabel_EmptyName_UsesFallbackName()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(1, "", 1920, 1080),
                Is.EqualTo("2: 모니터 (1920×1080)"));
        }

        [Test]
        public void BuildOptions_FirstIsDefault_ThenOnePerMonitor()
        {
            var opts = MonitorSelectionModel.BuildOptions(TwoMonitors());
            Assert.That(opts.Count, Is.EqualTo(3));
            Assert.That(opts[0], Is.EqualTo(MonitorSelectionModel.DefaultLabel));
            Assert.That(opts[1], Is.EqualTo("1: LG ULTRAGEAR (2560×1440, 주)"));
            Assert.That(opts[2], Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void ResolveIndex_EmptyOrDefault_ReturnsMinusOne()
        {
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex(null, labels), Is.EqualTo(-1));
            Assert.That(MonitorSelectionModel.ResolveIndex("", labels), Is.EqualTo(-1));
            Assert.That(MonitorSelectionModel.ResolveIndex(MonitorSelectionModel.DefaultLabel, labels), Is.EqualTo(-1));
        }

        [Test]
        public void ResolveIndex_SavedLabelFound_ReturnsDisplayIndex()
        {
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex("2: DELL U2419 (1920×1080)", labels),
                Is.EqualTo(1));
        }

        [Test]
        public void ResolveIndex_SavedLabelMissing_ReturnsMinusOne()
        {
            // 모니터가 뽑혔거나 구성이 바뀐 경우 — 주 모니터 폴백 신호
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex("3: 옛날모니터 (1024×768)", labels),
                Is.EqualTo(-1));
        }

        [Test]
        public void SettingFromOption_DefaultLabelBecomesEmpty_OthersKept()
        {
            Assert.That(MonitorSelectionModel.SettingFromOption(MonitorSelectionModel.DefaultLabel),
                Is.EqualTo(""));
            Assert.That(MonitorSelectionModel.SettingFromOption("2: DELL U2419 (1920×1080)"),
                Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }
    }
}
```

- [ ] **Step 2: 컴파일 실패 확인** — `MonitorSelectionModel` 미존재이므로 아직 구현하지 않고 다음 단계로(배치 컴파일은 느려서 Task 단위로만 돌린다. 이 시점의 "실패"는 타입 부재 = 컴파일 에러로 자명하다).

- [ ] **Step 3: 최소 구현**

`Assets/Scripts/OpenMascotAI/Layout/MonitorSelectionModel.cs`:

```csharp
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 표시 모니터 드롭다운의 라벨 생성·저장값 매칭 — 순수 로직.
    ///
    /// 저장값은 드롭다운 라벨 문자열 그대로다(MicDevice 방식). 라벨에 순번을 넣는
    /// 이유는 같은 모델 모니터 2대일 때 이름만으로는 구분할 수 없기 때문이다.
    /// 순번·해상도가 함께 박히므로 모니터 구성이 바뀌면 매칭이 깨지는데, 그때는
    /// ResolveIndex가 -1(주 모니터 폴백)을 돌려준다 — 엉뚱한 모니터로 가느니 폴백이 맞다.
    /// </summary>
    public static class MonitorSelectionModel
    {
        /// <summary>드롭다운 0번 옵션 — 저장값으로는 빈 문자열("")로 환원된다.</summary>
        public const string DefaultLabel = "기본 (주 모니터)";

        public readonly struct MonitorDesc
        {
            public readonly string Name;
            public readonly int Width;
            public readonly int Height;
            public MonitorDesc(string name, int width, int height)
            {
                Name = name; Width = width; Height = height;
            }
        }

        /// <summary>표시 라벨 — "1: 이름 (2560×1440, 주)". index 0이 주 모니터(Screen.GetDisplayLayout 규약).</summary>
        public static string FormatLabel(int index, string name, int width, int height)
        {
            string shown = string.IsNullOrEmpty(name) ? "모니터" : name;
            string primary = index == 0 ? ", 주" : "";
            return $"{index + 1}: {shown} ({width}×{height}{primary})";
        }

        /// <summary>디스플레이 목록 → 라벨 목록 (드롭다운 옵션에서 Default 다음에 온다).</summary>
        public static List<string> BuildLabels(IReadOnlyList<MonitorDesc> displays)
        {
            var labels = new List<string>(displays.Count);
            for (int i = 0; i < displays.Count; i++)
                labels.Add(FormatLabel(i, displays[i].Name, displays[i].Width, displays[i].Height));
            return labels;
        }

        /// <summary>드롭다운 옵션 전체 — [기본, 모니터1, 모니터2, …].</summary>
        public static List<string> BuildOptions(IReadOnlyList<MonitorDesc> displays)
        {
            var options = new List<string>(displays.Count + 1) { DefaultLabel };
            options.AddRange(BuildLabels(displays));
            return options;
        }

        /// <summary>저장 라벨 → 디스플레이 인덱스. 기본값·미발견은 -1(주 모니터 폴백).</summary>
        public static int ResolveIndex(string saved, IReadOnlyList<string> labels)
        {
            if (string.IsNullOrEmpty(saved) || saved == DefaultLabel) return -1;
            for (int i = 0; i < labels.Count; i++)
                if (labels[i] == saved) return i;
            return -1;
        }

        /// <summary>드롭다운 선택 텍스트 → 저장값 (기본 옵션은 ""로 저장).</summary>
        public static string SettingFromOption(string optionText)
            => optionText == DefaultLabel ? "" : optionText;
    }
}
```

- [ ] **Step 4: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Layout/MonitorSelectionModel.cs Assets/Tests/EditMode/Layout/MonitorSelectionModelTests.cs
git commit -m "feat(client): 표시 모니터 라벨·매칭 순수 로직 + 테스트"
```

(.meta 파일은 Unity가 다음 배치 실행 때 생성한다 — Task 9의 배치 컴파일 후 `git add`로 함께 커밋한다. 이하 모든 신규 파일 동일.)

---

### Task 2: MonitorMath — 모니터 작업영역 → Unity 좌표 변환 (순수 로직, TDD)

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Layout/MonitorMath.cs`
- Test: `Assets/Tests/EditMode/Layout/MonitorMathTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/MonitorMathTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class MonitorMathTests
    {
        [Test]
        public void PrimaryMonitor_TaskbarBottom()
        {
            // 1920x1080 주 모니터, 작업표시줄 높이 48 (아래)
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,      // rcMonitor
                0, 0, 1920, 1032);     // rcWork
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 48f, 1920f, 1080f)));
        }

        [Test]
        public void SecondaryMonitor_NegativeVirtualCoords_TaskbarBottom()
        {
            // 주 모니터 왼쪽에 붙은 2560x1440 보조 모니터 (가상 좌표 음수)
            var r = MonitorMath.WorkAreaToUnity(
                -2560, -200, 0, 1240,
                -2560, -200, 0, 1192); // 작업표시줄 48 (아래)
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 48f, 2560f, 1440f)));
        }

        [Test]
        public void TaskbarLeft()
        {
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,
                64, 0, 1920, 1080);
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(64f, 0f, 1920f, 1080f)));
        }

        [Test]
        public void TaskbarTop()
        {
            var r = MonitorMath.WorkAreaToUnity(
                0, 0, 1920, 1080,
                0, 40, 1920, 1080);
            Assert.That(r, Is.EqualTo(Rect.MinMaxRect(0f, 0f, 1920f, 1040f)));
        }
    }
}
```

- [ ] **Step 2: 최소 구현**

`Assets/Scripts/OpenMascotAI/Layout/MonitorMath.cs`:

```csharp
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// Win32 모니터 좌표(가상 데스크톱, 원점 좌상단·y 아래로) → Unity 창 로컬 좌표
    /// (원점 좌하단·y 위로) 변환 — 순수 로직.
    ///
    /// 앱 창은 대상 모니터를 통째로 덮는 전체화면 창이므로 "창 로컬" = "모니터 로컬"이다.
    /// 보조 모니터는 가상 좌표가 음수일 수 있어 반드시 rcMonitor 원점 기준 상대화가 필요하다
    /// (SPI_GETWORKAREA는 주 모니터 전용이라 여기로 대체).
    /// </summary>
    public static class MonitorMath
    {
        /// <summary>rcMonitor/rcWork(가상 데스크톱 픽셀) → 작업 영역 Rect(모니터 로컬, 원점 좌하단).</summary>
        public static Rect WorkAreaToUnity(
            int monLeft, int monTop, int monRight, int monBottom,
            int workLeft, int workTop, int workRight, int workBottom)
        {
            int height = monBottom - monTop;
            float left = workLeft - monLeft;
            float right = workRight - monLeft;
            float top = workTop - monTop;
            float bottom = workBottom - monTop;
            return Rect.MinMaxRect(left, height - bottom, right, height - top);
        }
    }
}
```

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Layout/MonitorMath.cs Assets/Tests/EditMode/Layout/MonitorMathTests.cs
git commit -m "feat(client): 모니터 작업영역 Win32→Unity 좌표 변환 순수 로직 + 테스트"
```

---

### Task 3: DesktopSettings.targetMonitor 설정 필드

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs:92-97` (DesktopSettings)
- Test: `Assets/Tests/EditMode/Settings/AppSettingsTests.cs` (기존 파일에 테스트 추가)

- [ ] **Step 1: 실패하는 테스트 추가** — `AppSettingsTests.cs`의 기존 클래스 안에 추가:

```csharp
        [Test]
        public void Desktop_TargetMonitor_DefaultsToEmpty()
        {
            Assert.That(new AppSettings().desktop.targetMonitor, Is.EqualTo(""));
        }
```

(기존 파일의 using·네임스페이스를 그대로 따른다. `new AppSettings()` 생성 방식이 기존 테스트와 다르면 기존 테스트의 생성 패턴을 복사한다.)

- [ ] **Step 2: 구현** — `AppSettings.cs`의 `DesktopSettings`에 필드 추가:

```csharp
    [Serializable]
    public class DesktopSettings
    {
        public float minSendInterval = 9f / 59f; // 구 MinSendInterval 기본 InverseLerp(1,60,10)
        public string realTalkPixel = "Low";     // 구 RealTalkPixel
        public bool captureVisible = true;       // 구 IsCaptureVisible
        public string targetMonitor = "";        // 표시 모니터 라벨("" = 주 모니터) — MonitorSelectionModel
    }
```

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs Assets/Tests/EditMode/Settings/AppSettingsTests.cs
git commit -m "feat(client): DesktopSettings.targetMonitor 설정 필드"
```

---

### Task 4: DesktopCapture — 대상 모니터 좌표로 캡처

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Capture/DesktopCapture.cs:107-151`

`CaptureRegionBgrx` 코어는 이미 임의 가상 데스크톱 좌표를 받는다. "주 모니터 (0,0)" 하드코딩 래퍼 2개가 대상 모니터 rect를 쓰게 한다. 캡처는 백그라운드 스레드(DesktopObserver)에서 돌므로 rect는 **불변 객체 참조 교체**(대입 원자성)로 전달한다.

- [ ] **Step 1: 구현** — `DesktopCapture.cs`의 `#region Public Properties` 아래에 추가:

```csharp
        #region Target Monitor (대상 모니터)

        /// <summary>대상 모니터의 가상 데스크톱 rect — 불변 객체라 참조 교체가 원자적(백그라운드 캡처 스레드 안전).</summary>
        private sealed class MonitorRect
        {
            public readonly int Left, Top, Width, Height;
            public MonitorRect(int left, int top, int width, int height)
            {
                Left = left; Top = top; Width = width; Height = height;
            }
        }

        private static volatile MonitorRect s_targetMonitor;

        /// <summary>
        /// 전체 화면 캡처의 대상 모니터를 지정한다(가상 데스크톱 좌표) — 창 이동 완료 후
        /// TransparentApp가 호출. 미지정(기본)이면 종전대로 주 모니터를 캡처한다.
        /// </summary>
        public static void SetTargetMonitorRect(int left, int top, int width, int height)
        {
            s_targetMonitor = width > 0 && height > 0 ? new MonitorRect(left, top, width, height) : null;
        }

        #endregion
```

- [ ] **Step 2: 래퍼 2개 수정** — 기존 `CaptureFullPrimaryDisplay`/`CaptureFullPrimaryDisplayBgrx` 본문을 대상 모니터 우선으로 변경(이름은 호출부 보존을 위해 유지, 주석만 보정):

```csharp
        /// <summary>
        /// 대상 모니터 전체(미지정 시 주 모니터)를 캡처하여 Texture2D로 반환합니다.
        /// (예: Shift + Pause 단축키 기능 등에서 사용)
        /// </summary>
        /// <returns>캡처된 화면 이미지 (Texture2D)</returns>
        public static Texture2D CaptureFullPrimaryDisplay()
        {
            var mon = s_targetMonitor;
            if (mon != null) return CaptureRegion(mon.Left, mon.Top, mon.Width, mon.Height);
            int width = GetSystemMetrics(SM_CXSCREEN);
            int height = GetSystemMetrics(SM_CYSCREEN);
            return CaptureRegion(0, 0, width, height);
        }
```

```csharp
        public static bool CaptureFullPrimaryDisplayBgrx(ref byte[] buffer, out int width, out int height, out bool reallocated)
        {
            var mon = s_targetMonitor;
            if (mon != null)
            {
                width = mon.Width;
                height = mon.Height;
                return CaptureRegionBgrx(mon.Left, mon.Top, width, height, ref buffer, out reallocated);
            }
            width = GetSystemMetrics(SM_CXSCREEN);
            height = GetSystemMetrics(SM_CYSCREEN);
            return CaptureRegionBgrx(0, 0, width, height, ref buffer, out reallocated);
        }
```

(두 번째 메서드의 기존 XML 주석 첫 줄 "윈도우 전체(주 모니터)를"은 "대상 모니터 전체(미지정 시 주 모니터)를"로 바꾼다. 나머지 주석은 유지.)

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Capture/DesktopCapture.cs
git commit -m "feat(client): DesktopCapture 대상 모니터 rect 지원 — 미지정 시 주 모니터(종전 동작)"
```

---

### Task 4b: SnippingOverlay 영역 캡처 좌표 — 대상 모니터 매핑 (Task 4 품질 리뷰 발견)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Capture/DesktopCapture.cs` (대상 rect 읽기 접근자 추가)
- Modify: `Assets/Scripts/OpenMascotAI/Capture/SnippingOverlay.cs:297-333` (CaptureSelectionCoroutine)

배경: 영역 지정 캡처(Shift+Pause)가 Unity 창 좌표 → 스크린 좌표 변환 시
`PrimaryWidth/Height` + 원점 (0,0)을 하드코딩한다. 창이 보조 모니터로 이동하면
주 모니터의 엉뚱한 픽셀이 잘린다(Task 10 체크리스트 4번이 실패). 대상 모니터
rect가 설정돼 있으면 그 원점·크기를 쓴다.

- [ ] **Step 1: DesktopCapture 접근자** — Target Monitor region에 추가:

```csharp
        /// <summary>현재 대상 모니터 rect 스냅숏(가상 데스크톱 좌표). 미지정이면 false(주 모니터).</summary>
        public static bool TryGetTargetMonitorRect(out int left, out int top, out int width, out int height)
        {
            var mon = s_targetMonitor;
            if (mon == null) { left = 0; top = 0; width = 0; height = 0; return false; }
            left = mon.Left; top = mon.Top; width = mon.Width; height = mon.Height;
            return true;
        }
```

- [ ] **Step 2: CaptureSelectionCoroutine 수정** — 해상도·원점을 대상 모니터 우선으로:

```csharp
            // 실제 창이 덮는 모니터의 해상도·가상 데스크톱 원점 (미지정 시 주 모니터 = 종전 동작)
            int originX = 0, originY = 0, sysW, sysH;
            if (DesktopCapture.TryGetTargetMonitorRect(out int monLeft, out int monTop, out int monW, out int monH))
            {
                originX = monLeft; originY = monTop; sysW = monW; sysH = monH;
            }
            else
            {
                sysW = DesktopCapture.PrimaryWidth;
                sysH = DesktopCapture.PrimaryHeight;
            }
```

`screenX`/`screenY` 계산에 원점 합류:

```csharp
            int screenX      = originX + Mathf.RoundToInt(xMinU * scaleX);
            ...
            int screenY       = originY + Mathf.RoundToInt(sysH - (yMaxU * scaleY));
```

- [ ] **Step 3: 커밋** — `fix(client): 영역 캡처 좌표를 대상 모니터 기준으로 — 보조 모니터에서 어긋남 방지`

---

### Task 5: MonitorInterop + TransparentApp 모니터 적용 경로

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Windows/MonitorInterop.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Windows/TransparentApp.cs`

- [ ] **Step 1: MonitorInterop 작성** (TransparentApp와 WorkAreaProvider가 공용)

`Assets/Scripts/OpenMascotAI/Windows/MonitorInterop.cs`:

```csharp
using System;
using System.Runtime.InteropServices;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 창이 올라간 모니터의 rcMonitor(전체)·rcWork(작업표시줄 제외)를 가상 데스크톱
    /// 좌표로 알려주는 Win32 래퍼 — TransparentApp(캡처 좌표)·WorkAreaProvider(작업 영역) 공용.
    /// </summary>
    public static class MonitorInterop
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect32 { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo
        {
            public int Size;
            public Rect32 Monitor;
            public Rect32 Work;
            public uint Flags;
        }

        const uint MonitorDefaultToNearest = 2;

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

        /// <summary>창이 속한 모니터의 전체/작업 rect. 실패 시 false(호출자가 폴백).</summary>
        public static bool TryGetMonitorRects(IntPtr hWnd, out Rect32 monitor, out Rect32 work)
        {
            monitor = default; work = default;
            if (hWnd == IntPtr.Zero) return false;
            IntPtr hMon = MonitorFromWindow(hWnd, MonitorDefaultToNearest);
            if (hMon == IntPtr.Zero) return false;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(hMon, ref info)) return false;
            monitor = info.Monitor;
            work = info.Work;
            return true;
        }

        /// <summary>창이 속한 모니터의 HMONITOR (이동 성공 판정용). 실패 시 IntPtr.Zero.</summary>
        public static IntPtr MonitorHandleOf(IntPtr hWnd)
            => hWnd == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(hWnd, MonitorDefaultToNearest);
    }
}
```

- [ ] **Step 2: TransparentApp 수정 ① 핸들 공개** — `HWnd` 프로퍼티 아래에 정적 핸들 추가, `Start()`에서 설정:

```csharp
        /// <summary>
        /// 메인 창 핸들 — WorkAreaProvider 등 정적 소비자용. 에디터에서는 Zero
        /// (Start가 실빌드 전용이라 잡지 않는다).
        /// </summary>
        public static IntPtr MainWindowHandle { get; private set; }
```

`Start()`의 `_hWnd = GetActiveWindow();` 직후에 한 줄:

```csharp
            MainWindowHandle = _hWnd;
```

- [ ] **Step 3: TransparentApp 수정 ② 모니터 적용 메서드** — 파일 끝의 `#endregion`(Dialog Interaction Helpers) 앞에 새 region 추가:

```csharp
        #region Monitor Selection (표시 모니터)

        /// <summary>
        /// 저장된 표시 모니터(desktop.targetMonitor)로 창을 옮긴다 — 기동 시(Start)와
        /// 설정 확인 커밋 시(RunCommitSideEffects) 호출. 라벨이 현재 목록에 없으면
        /// (모니터 분리·구성 변경) 주 모니터 폴백 — 설정값은 지우지 않는다(재연결 시 복귀).
        /// 에디터에서는 창 핸들이 없어 아무 일도 하지 않는다.
        /// </summary>
        public void ApplyMonitorSelection()
        {
#if !UNITY_EDITOR
            if (_hWnd == IntPtr.Zero) return;
            S.EnsureInitialized();
            string saved = S.Current.desktop.targetMonitor;

            var displays = new System.Collections.Generic.List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            if (displays.Count == 0)
            {
                Debug.LogWarning("[TransparentApp] 디스플레이 목록이 비어 있음 — 모니터 이동 생략");
                return;
            }

            var descs = new System.Collections.Generic.List<Layout.MonitorSelectionModel.MonitorDesc>(displays.Count);
            foreach (var d in displays)
                descs.Add(new Layout.MonitorSelectionModel.MonitorDesc(d.name, d.width, d.height));
            var labels = Layout.MonitorSelectionModel.BuildLabels(descs);

            int idx = Layout.MonitorSelectionModel.ResolveIndex(saved, labels);
            if (idx < 0 && !string.IsNullOrEmpty(saved))
                Debug.LogWarning($"[TransparentApp] 저장된 모니터 '{saved}' 미발견 — 주 모니터 폴백 (설정은 보존)");
            StartCoroutine(MoveToDisplay(displays[Mathf.Max(0, idx)]));
#endif
        }

#if !UNITY_EDITOR
        /// <summary>
        /// 이동 → 해상도 재설정 → 캡처 좌표 갱신. FullScreenWindow 상태의 직접 이동이
        /// 무시되는 환경이 보고되면 창모드 경유 폴백을 탄다(이동 성공은 HMONITOR 변화 +
        /// 모니터 크기 일치로 판정).
        /// </summary>
        System.Collections.IEnumerator MoveToDisplay(DisplayInfo target)
        {
            IntPtr before = MonitorInterop.MonitorHandleOf(_hWnd);

            var op = Screen.MoveMainWindowTo(in target, Vector2Int.zero);
            while (op != null && !op.isDone) yield return null;
            Screen.SetResolution(target.width, target.height, FullScreenMode.FullScreenWindow);
            yield return null; // 해상도 적용 프레임

            bool moved = MonitorInterop.MonitorHandleOf(_hWnd) != before;
            bool sizeOk = MonitorInterop.TryGetMonitorRects(_hWnd, out var mon, out _)
                          && mon.Right - mon.Left == target.width && mon.Bottom - mon.Top == target.height;
            if (!moved && !sizeOk)
            {
                Debug.LogWarning("[TransparentApp] 전체화면 직접 이동 실패 — 창모드 경유 폴백");
                Screen.SetResolution(Mathf.Min(target.width, 1280), Mathf.Min(target.height, 720), FullScreenMode.Windowed);
                yield return null;
                var op2 = Screen.MoveMainWindowTo(in target, Vector2Int.zero);
                while (op2 != null && !op2.isDone) yield return null;
                Screen.SetResolution(target.width, target.height, FullScreenMode.FullScreenWindow);
                yield return null;
            }

            UpdateCaptureRect();
        }

        /// <summary>창이 실제로 올라간 모니터의 가상 데스크톱 rect를 캡처에 공급한다.</summary>
        void UpdateCaptureRect()
        {
            if (!MonitorInterop.TryGetMonitorRects(_hWnd, out var mon, out _))
            {
                Debug.LogWarning("[TransparentApp] GetMonitorInfo 실패 — 캡처는 주 모니터 유지");
                return;
            }
            Capture.DesktopCapture.SetTargetMonitorRect(
                mon.Left, mon.Top, mon.Right - mon.Left, mon.Bottom - mon.Top);
            DebugLog.Verbose($"[TransparentApp] 캡처 대상 모니터 rc=({mon.Left},{mon.Top})~({mon.Right},{mon.Bottom})");
        }
#endif

        #endregion
```

- [ ] **Step 4: TransparentApp 수정 ③ 기동 시 적용** — `Start()` 끝(`Screen.SetResolution(...)` 다음)에 추가:

```csharp
            // 표시 모니터 — 주 모니터가 아니면 이동(스타일 적용 후, 프레임 0).
            // 기본("")이면 종전 경로 그대로 두어 이동·캡처 좌표 계산을 생략한다.
            if (!string.IsNullOrEmpty(S.Current.desktop.targetMonitor))
                ApplyMonitorSelection();
```

- [ ] **Step 5: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Windows/MonitorInterop.cs Assets/Scripts/OpenMascotAI/Windows/TransparentApp.cs
git commit -m "feat(client): TransparentApp 표시 모니터 이동 경로 — Unity MoveMainWindowTo + 캡처 좌표 갱신"
```

---

### Task 6: WorkAreaProvider — 창이 속한 모니터의 작업 영역

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Windows/WorkAreaProvider.cs`

- [ ] **Step 1: 구현** — `Get()`의 `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` 블록을 다음으로 교체(SPI 경로는 핸들 부재 시 폴백으로 유지, MinPlausibleRatio 방어 유지):

```csharp
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                Rect area;
                // 창이 속한 모니터 기준(보조 모니터 지원). SPI_GETWORKAREA는 주 모니터 전용이라
                // 핸들을 못 얻은 경우에만 폴백으로 쓴다.
                if (MonitorInterop.TryGetMonitorRects(TransparentApp.MainWindowHandle,
                        out var mon, out var work))
                {
                    area = OpenMascotAI.Layout.MonitorMath.WorkAreaToUnity(
                        mon.Left, mon.Top, mon.Right, mon.Bottom,
                        work.Left, work.Top, work.Right, work.Bottom);
                }
                else if (SystemParametersInfo(SpiGetWorkArea, 0, out var wa, 0))
                {
                    // Win32 RECT는 원점이 좌상단이고 y가 아래로 자란다 — Unity와 y가 뒤집혀 있다.
                    float left = wa.Left;
                    float right = screenWidth - wa.Right;
                    float bottom = screenHeight - wa.Bottom;   // 작업표시줄이 아래에 있을 때의 높이
                    float top = wa.Top;
                    area = Rect.MinMaxRect(left, bottom, screenWidth - right, screenHeight - top);
                }
                else return full;

                if (area.width < screenWidth * MinPlausibleRatio ||
                    area.height < screenHeight * MinPlausibleRatio)
                {
                    Debug.LogWarning($"[WorkArea] 값이 이상해 무시한다 — {area} / 화면 {screenWidth}x{screenHeight}");
                    return full;
                }
                return area;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WorkArea] 조회 실패 — 화면 전체를 쓴다: " + e.Message);
                return full;
            }
#else
```

(파일 하단의 `SpiGetWorkArea`·`Rect32`·`SystemParametersInfo` P-Invoke는 폴백용으로 그대로 둔다.)

- [ ] **Step 2: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/Windows/WorkAreaProvider.cs
git commit -m "feat(client): WorkAreaProvider — 창이 속한 모니터의 작업 영역(GetMonitorInfo), SPI는 폴백"
```

---

### Task 7: 설정 배선 — enum·바인딩·옵션 갱신·커밋 부수효과

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs:51-88` (DropDownEnum)
- Modify: `Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` (Desktop 섹션·LoadAll)
- Modify: `Assets/Scripts/OpenMascotAI/Server/SettingController.cs:330-360, 400-420` (커밋 부수효과)

- [ ] **Step 1: DropDownEnum 항목 추가** — `Notification = 16,` 다음 줄에:

```csharp
            [Tooltip("표시 모니터 선택")]
            TargetMonitor = 17,
```

- [ ] **Step 2: SettingsBindingInstaller 바인딩** — 클래스에 필드 추가:

```csharp
        // 표시 모니터 드롭다운 — 옵션은 설정을 열 때마다 현재 모니터 목록으로 갱신(LoadAll).
        TMP_Dropdown _monitorDropdown;
```

`Install()`의 `// ── Desktop ──` 섹션, `IsCaptureVisible` 토글 바인딩 다음에 추가:

```csharp
            _monitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.TargetMonitor, "TargetMonitor");
            RefreshMonitorOptions();
            AddDropdownText(_monitorDropdown,
                () => string.IsNullOrEmpty(S.desktop.targetMonitor)
                    ? OpenMascotAI.Layout.MonitorSelectionModel.DefaultLabel
                    : S.desktop.targetMonitor,
                v => S.desktop.targetMonitor = OpenMascotAI.Layout.MonitorSelectionModel.SettingFromOption(v));
```

`LoadAll()`의 `Bindings.LoadAll();` **앞에** 추가:

```csharp
            RefreshMonitorOptions();   // 모니터 연결/해제 반영 — 저장값 매칭은 LoadAll의 SetSilently가 수행
```

클래스에 메서드 추가(등록 헬퍼 region 근처):

```csharp
        /// <summary>표시 모니터 드롭다운 옵션 재구성 — [기본, 1: …, 2: …]. 저장 라벨이 목록에
        /// 없으면 DropdownTextWidget.SetSilently가 0번(기본)을 표시한다(저장값은 보존).</summary>
        void RefreshMonitorOptions()
        {
            if (_monitorDropdown == null) return;
            var displays = new List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            var descs = new List<OpenMascotAI.Layout.MonitorSelectionModel.MonitorDesc>(displays.Count);
            foreach (var d in displays)
                descs.Add(new OpenMascotAI.Layout.MonitorSelectionModel.MonitorDesc(d.name, d.width, d.height));
            var options = OpenMascotAI.Layout.MonitorSelectionModel.BuildOptions(descs);
            _monitorDropdown.options = options.ConvertAll(t => new TMP_Dropdown.OptionData(t));
        }
```

(파일 상단 using에 `System.Collections.Generic`·`UnityEngine`이 이미 있는지 확인하고 없으면 추가. `DisplayInfo`는 `UnityEngine`.)

- [ ] **Step 3: SettingController 커밋 부수효과** — 확인 커밋 메서드(`SettingController.cs:330` 부근)에서 `prevIp`/`prevPort` 캡처 옆에 추가:

```csharp
            string prevMonitor = cur != null ? cur.desktop.targetMonitor : null;
```

`RunCommitSideEffects(prevIp, prevPort);` 호출을 `RunCommitSideEffects(prevIp, prevPort, prevMonitor);`로 변경. `RunCommitSideEffects` 시그니처를 다음으로 변경:

```csharp
        private void RunCommitSideEffects(string prevIp, string prevPort, string prevMonitor)
```

본문의 DesktopObserver 갱신 블록 다음에 추가:

```csharp
            // 표시 모니터 — 바뀌었을 때만 창 이동(이동은 화면이 출렁이므로 무조건 부르지 않는다)
            if (s != null && s.desktop.targetMonitor != prevMonitor)
            {
                var app = FindFirstObjectByType<OpenMascotAI.Windows.TransparentApp>();
                if (app != null) app.ApplyMonitorSelection();
                else Debug.LogWarning("[Setting] TransparentApp 미발견 — 모니터 이동 생략(에디터에선 정상)");
            }
```

- [ ] **Step 4: 커밋**

```powershell
git add Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs Assets/Scripts/OpenMascotAI/Server/SettingController.cs
git commit -m "feat(client): 표시 모니터 드롭다운 바인딩·옵션 갱신·확인 커밋 시 이동"
```

---

### Task 8: TargetMonitorRowBaker — 설정 UI 씬 베이크

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs`
- (베이크 산출물) Modify: `Assets/Scenes/MainScene.unity`

씬 사실관계(실측): RealtimePixel 드롭다운(`DropdownManager.dropdowns[11]`)은 기타 탭의
`Card`(710×156, CardHeader + `DropDown.prefab` 인스턴스 + `SideBar.prefab`(스크롤바) 인스턴스,
부모 = `SettingContent.prefab` 인스턴스의 Content) 안에 있다. 카드는 절대 배치(top-left 앵커,
pivot 0.5/0.5)다. 이 카드를 복제해 스크롤바를 제거하고 "표시 모니터" 카드로 만든다.

- [ ] **Step 1: 베이커 작성**

`Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs`:

```csharp
using System;
using System.Linq;
using OpenMascotAI.GUI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '표시 모니터' 드롭다운 카드 베이크(1회, 멱등). 기타 탭의 RealtimePixel 카드
    /// (CardHeader + 드롭다운 + 스크롤바)를 복제해 스크롤바를 떼고 헤더를 바꾼 뒤
    /// 콘텐츠 맨 아래에 배치하고 DropdownManager.dropdowns[17]에 등록한다.
    /// 옵션·onValueChanged 배선은 전부 런타임(SettingsBindingInstaller) — 5차 베이크 원칙.
    /// </summary>
    public static class TargetMonitorRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string CardName = "TargetMonitorCard";
        const string HeaderText = "표시 모니터";
        const int SrcDropdownIndex = 11;   // UISettingEnums.DropDownEnum.RealtimePixel
        const int DropdownIndex = 17;      // UISettingEnums.DropDownEnum.TargetMonitor
        const float CardGap = 16f;
        const float BottomPad = 16f;

        [MenuItem("Tools/OpenMascotAI/Bake Target Monitor Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            var srcCard = (RectTransform)srcDd.transform.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception($"복제 원본이 카드 구조가 아님: {PathOf(srcCard)}");
            var content = (RectTransform)srcCard.parent;

            // 멱등 — 재실행 시 기존 산출물 제거
            var old = content.Find(CardName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 1) 카드 복제 → 스크롤바 제거 → 헤더 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            var scrollbar = card.GetComponentInChildren<Scrollbar>(true)
                            ?? throw new Exception("복제 카드에 스크롤바 없음(구조 변화?)");
            // 스크롤바의 카드 직계 조상(SideBar 프리팹 인스턴스 루트)을 통째로 제거
            var sbRoot = scrollbar.transform;
            while (sbRoot.parent != card) sbRoot = sbRoot.parent;
            float removedTop = HighestChildTop(card);   // 제거 전 기록(검증용)
            Object.DestroyImmediate(sbRoot.gameObject);
            SetText(card.Find("CardHeader"), HeaderText);
            ClearPersistentCalls(card);

            // 2) 높이 축소 — 남은 자식(헤더·드롭다운)의 최하단 + 여백
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true)
                     ?? throw new Exception("복제 카드에 드롭다운 없음");
            float newHeight = LowestChildBottom(card) + BottomPad;
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);

            // 3) 콘텐츠 맨 아래 배치 (카드 절대 배치·pivot 0.5/0.5·top-left 앵커 규약)
            float minBottom = 0f;   // 콘텐츠 상단 기준 아래 방향(음수)
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(srcCard.anchoredPosition.x,
                minBottom - CardGap - newHeight * 0.5f);

            // 4) 콘텐츠 높이 확장 (스크롤 범위)
            float needed = -(card.anchoredPosition.y - newHeight * 0.5f) + BottomPad;
            if (content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                MarkChanged(content);
            }

            // 5) 드롭다운 정규화(폭 스트레치·줄바꿈 차단) + 자리표시 옵션
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            dd.options.Add(new TMP_Dropdown.OptionData("기본 (주 모니터)"));
            dd.RefreshShownValue();

            // 6) 직렬화 목록 등록 — dropdowns[17]
            SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            SelfCheck(dm, content, card, dd, removedTop);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[TargetMonitorRowBaker] OK — " + PathOf(card));
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>카드 상단 기준 자식 최하단(양수 px). 자식은 top 앵커·절대 배치 규약.</summary>
        static float LowestChildBottom(RectTransform card)
        {
            float lowest = 0f;
            foreach (RectTransform child in card)
            {
                float bottom = -(child.anchoredPosition.y - child.sizeDelta.y * child.pivot.y);
                if (bottom > lowest) lowest = bottom;
            }
            if (lowest <= 0f) throw new Exception("카드 자식 배치 계산 실패(앵커 규약 변화?)");
            return lowest;
        }

        static float HighestChildTop(RectTransform card)
        {
            float highest = float.MinValue;
            foreach (RectTransform child in card)
            {
                float top = child.anchoredPosition.y + child.sizeDelta.y * (1f - child.pivot.y);
                if (top > highest) highest = top;
            }
            return highest;
        }

        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }

        /// <summary>복제 서브트리의 영속 이벤트 제거 — 배선은 런타임 전용(원본 드롭다운의
        /// 씬 onValueChanged(SetRealtimePixel)가 딸려 오는 것을 끊는다).</summary>
        static void ClearPersistentCalls(Transform root)
        {
            foreach (var d in root.GetComponentsInChildren<TMP_Dropdown>(true)) Clear(d, "m_OnValueChanged");
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Clear(b, "m_OnClick");
        }

        static void Clear(Component c, string eventField)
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

        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card,
            TMP_Dropdown dd, float removedTop)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(dm);
            var list = so.FindProperty("dropdowns");
            Must(list.arraySize == DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[17]이 새 드롭다운이 아님");
            Must(list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue != null, "원본 dropdowns[11]이 사라짐");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            Must(card.GetComponentInChildren<Scrollbar>(true) == null, "스크롤바가 남아 있음");
            Must(card.sizeDelta.y >= LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0,
                "영속 onValueChanged 잔존");
            // 원본 카드 무결성 — 복제·제거가 원본을 건드리지 않았는지
            var srcCard = (RectTransform)dm.Dropdowns[SrcDropdownIndex].transform.parent;
            Must(srcCard.GetComponentInChildren<Scrollbar>(true) != null, "원본 카드의 스크롤바가 사라짐");
            // 콘텐츠가 새 카드를 다 담는지
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(content.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
            Must(dd.options.Count >= 1, "자리표시 옵션 없음");
        }
    }
}
```

- [ ] **Step 2: 베이크 배치 실행** (에디터 닫힌 상태에서; PowerShell)

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -executeMethod OpenMascotAI.EditorTools.TargetMonitorRowBaker.Bake -logFile "$env:TEMP\bake_monitor.log"
Select-String -Path "$env:TEMP\bake_monitor.log" -Pattern "TargetMonitorRowBaker|SelfCheck|error CS|Exception"
```

기대: `[TargetMonitorRowBaker] OK — …/TargetMonitorCard` 1건, `error CS`·`Exception` 0건.
SelfCheck 예외가 나면 씬은 저장되지 않는다 — 예외 메시지의 항목(카드 자식 배치·앵커 규약 등)을 보고 베이커의 해당 계산을 실측에 맞게 수정 후 재실행(멱등).

- [ ] **Step 3: 씬 diff 확인 후 커밋**

```powershell
git diff --stat Assets/Scenes/MainScene.unity
git add Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs Assets/Scenes/MainScene.unity
git commit -m "feat(client): 기타 탭 '표시 모니터' 드롭다운 카드 베이크 + 베이커"
```

---

### Task 9: 전체 검증 — 배치 컴파일·EditMode·빌드

- [ ] **Step 1: 배치 컴파일 + .meta 생성 확인**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -logFile "$env:TEMP\compile_monitor.log"
Select-String -Path "$env:TEMP\compile_monitor.log" -Pattern "error CS"
```

기대: `error CS` 0건.

- [ ] **Step 2: 신규 .meta 커밋**

```powershell
git status --short
git add Assets/Scripts/OpenMascotAI/Layout/MonitorSelectionModel.cs.meta Assets/Scripts/OpenMascotAI/Layout/MonitorMath.cs.meta Assets/Tests/EditMode/Layout/MonitorSelectionModelTests.cs.meta Assets/Tests/EditMode/Layout/MonitorMathTests.cs.meta Assets/Scripts/OpenMascotAI/Windows/MonitorInterop.cs.meta Assets/Scripts/OpenMascotAI/Editor/TargetMonitorRowBaker.cs.meta
git commit -m "chore(client): 신규 스크립트 .meta"
```

- [ ] **Step 3: EditMode 테스트**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults "$env:TEMP\editmode_monitor.xml" -logFile "$env:TEMP\editmode_monitor.log"
Select-String -Path "$env:TEMP\editmode_monitor.xml" -Pattern 'result="Failed"' | Select-Object -First 20
```

기대: 실패는 기존 `OrtUnityEnvTest.GetOrtLibPathExists` 1건뿐. 신규 테스트(MonitorSelectionModelTests 8건, MonitorMathTests 4건, AppSettings 1건) 전부 통과 — 총 912/913.

- [ ] **Step 4: 플레이어 빌드**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$env:TEMP\monitor_build" -logFile "$env:TEMP\build_monitor.log"
Select-String -Path "$env:TEMP\build_monitor.log" -Pattern "Build succeeded|error CS|Exception" | Select-Object -First 10
```

기대: `Build succeeded`(또는 PlayerBuild의 성공 로그), 에러 0건.

- [ ] **Step 5: 실패 시** — superpowers:systematic-debugging 스킬로 원인 규명 후 수정. 통과할 때까지 다음 Task로 넘어가지 않는다.

---

### Task 10: 스펙 보정·문서·마무리

- [ ] **Step 1: 스펙 갱신** — `docs/superpowers/specs/2026-08-27-monitor-selection-design.md`의 "② 창 이동" 절에서 "설정 변경 시(즉시 적용)"를 "설정 확인(커밋) 시 적용 — Draft 커밋 모델(RunCommitSideEffects)과 일치, RealtimePixel과 같은 방식"으로 수정. "⑤ UI" 절의 "목록은 설정 창을 열 때마다 갱신"은 그대로(LoadAll에서 수행).

- [ ] **Step 2: 커밋**

```powershell
git add docs/superpowers/specs/2026-08-27-monitor-selection-design.md docs/superpowers/plans/2026-08-27-monitor-selection.md
git commit -m "docs: 표시 모니터 스펙 보정(커밋 시 적용)·구현 계획"
```

- [ ] **Step 3: 사용자 PlayMode 실측 체크리스트 제시** (자동화 불가 — 모니터 2대 필요):
  1. 설정 → 기타 탭 → "표시 모니터" 카드 표시·옵션 목록(기본 + 모니터별 라벨) 확인
  2. 모니터 2 선택 → 확인 → 창(캐릭터·UI 전체)이 모니터 2로 이동
  3. 리얼톡(화면 인식)이 모니터 2 내용을 설명하는지
  4. Shift+Pause 영역 캡처가 모니터 2 화면을 캡처하는지
  5. 상태등이 모니터 2의 작업표시줄 위에 정렬되는지
  6. 재시작 후 모니터 2에서 기동하는지
  7. 모니터 2를 뽑고 재시작 → 주 모니터 폴백 + 경고 로그, 다시 꽂고 재시작 → 모니터 2 복귀
  8. (가능하면) 모니터별 DPI 배율이 다른 구성에서 캡처 좌표 어긋남 여부

---

## Self-Review 결과 (계획 작성 후 점검)

- 스펙 커버리지: ①설정 필드=Task 3, ②창 이동=Task 5, ③캡처 추종=Task 4+5, ④작업 영역=Task 2+6, ⑤UI=Task 7+8, 오류 처리(폴백)=Task 1(ResolveIndex)+5(경고·보존)+6(SPI 폴백), 테스트=Task 1·2·3·9. 즉시 적용→커밋 시 적용 보정은 Task 10에서 스펙에 반영.
- 타입 일관성: `MonitorSelectionModel.MonitorDesc/BuildLabels/BuildOptions/ResolveIndex/SettingFromOption`, `MonitorMath.WorkAreaToUnity`, `MonitorInterop.TryGetMonitorRects/MonitorHandleOf/Rect32`, `DesktopCapture.SetTargetMonitorRect`, `TransparentApp.ApplyMonitorSelection/MainWindowHandle` — 정의 Task와 사용 Task 시그니처 일치 확인.
- 알려진 불확실성(계획에 반영됨): FullScreenWindow 상태의 `MoveMainWindowTo` 직접 이동이 환경에 따라 무시될 수 있음 → Task 5의 창모드 경유 폴백. 베이커의 카드 배치 계산은 씬 실측 규약(절대 배치·top-left 앵커) 가정 → SelfCheck가 위반 시 저장 전에 세움.
