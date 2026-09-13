# 리얼톡 캡처 디스플레이 선택 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기타 탭 "실시간 대화 설정" 카드에 캡처 디스플레이 드롭다운(기본 "캐릭터가 있는 화면")을 추가하고, 리얼톡 캡처·창 정보를 선택 모니터 기준으로 바꾼다.

**Architecture:** 선택·폴백·정렬·라벨 로직은 `OpenMascotAI.Layout`의 순수 모델 `CaptureMonitorModel`(EditMode 테스트). Win32 모니터 열거(`EnumDisplayMonitors` + `QueryDisplayConfig` 친숙 이름)는 `Windows/MonitorInterop`·`Windows/DisplayConfigNames`. `DesktopObserver`가 캡처마다 영역을 정해 `DesktopCapture.CaptureRegionBgrx`로 찍고, `ForegroundProbe.Query(region)`이 다른 모니터 창 정보를 비운다. UI 행은 에디터 베이커로 씬에 굽고 값 배선은 `SettingsBindingInstaller`.

**Tech Stack:** Unity 6000.3.5f2(IL2CPP, Win64), C# 9, NUnit EditMode, Win32 P/Invoke.

**Spec:** `docs/superpowers/specs/2026-09-13-realtalk-capture-monitor-design.md`

**공통 명령** (Unity 에디터가 프로젝트를 열고 있지 않아야 한다):
- 컴파일+EditMode: `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults <xml> -logFile <log>` (**`-quit` 금지**) — 기준선: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 서드파티)만 허용. 로그에 `error CS` 0.
- 특정 테스트만: 위 명령에 `-testFilter <FullName 정규식>`.
- 베이커: `... -batchmode -quit -projectPath <client> -executeMethod OpenMascotAI.EditorTools.CaptureMonitorRowBaker.Bake -logFile <log>` → 로그에 `[CaptureMonitorRowBaker] OK`.
- 빌드: `... -batchmode -quit -projectPath <client> -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <dir> -logFile <log>` → `[PlayerBuild] Succeeded`.

**스펙 대비 조정:** §4-6의 `CaptureMonitorBgrx` 신설 대신 기존 private `CaptureRegionBgrx`를 public으로 연다(같은 역할, 이름만 기존 유지). 호출자가 없어지는 `CaptureFullPrimaryDisplayBgrx`는 삭제. §6의 `MonitorInterop` 콜백 규약 테스트는 EditMode 테스트 asmdef가 Assembly-CSharp을 참조할 수 없어 생략 — Jarvis `Win32.ListMonitors`와 같은 static + `MonoPInvokeCallback` 패턴을 그대로 쓰고 실빌드(IL2CPP) 실측으로 확인한다.

---

## File Structure

| 파일 | 역할 |
|---|---|
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/CaptureMonitorModel.cs` | Region·Monitor 값, 정렬, 라벨/옵션, 저장값 변환, 캡처 영역 선택(폴백) |
| Create `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/CaptureMonitorModelTests.cs` | 위 모델 테스트 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `desktop.captureMonitor` |
| Modify `OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs` | 기본값·구 JSON 테스트 |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/DisplayConfigNames.cs` | GDI 장치 이름 → 친숙 이름 표 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/MonitorInterop.cs` | `ListMonitors()` |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Capture/DesktopCapture.cs` | `CaptureRegionBgrx` public, `CaptureFullPrimaryDisplayBgrx` 삭제 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/ForegroundProbe.cs` | `Query(Region)` 필터 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Windows/DesktopObserver.cs` | 캡처 영역 결정·필터 배선 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UISettingEnums.cs` | `DropDownEnum.CaptureMonitor = 19` |
| Create `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CaptureMonitorRowBaker.cs` | 씬 행 베이크 |
| Modify `OpenMascotAI_Client/Assets/Scenes/MainScene.unity` | 베이커 산출물 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/SettingsUi/SettingsBindingInstaller.cs` | 드롭다운 바인딩·옵션 갱신 |
| Modify `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 가이드 한 줄 |

---

### Task 0: 브랜치

- [x] `git checkout -b feature/realtalk-capture-monitor` (main `119735a` 기준)

### Task 1: CaptureMonitorModel (순수 로직, TDD)

**Files:** Create `Layout/CaptureMonitorModel.cs`, `Tests/EditMode/Layout/CaptureMonitorModelTests.cs`

- [x] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Collections.Generic;
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class CaptureMonitorModelTests
    {
        static readonly CaptureMonitorModel.Region Lg = new(0, 0, 2560, 1440);
        static readonly CaptureMonitorModel.Region Dell = new(2560, 0, 1920, 1080);
        static readonly CaptureMonitorModel.Region LeftSide = new(-1920, 200, 1920, 1080);

        static List<CaptureMonitorModel.Monitor> Sorted() => CaptureMonitorModel.Sort(new[]
        {
            new CaptureMonitorModel.Monitor("DELL U2419", Dell, false),
            new CaptureMonitorModel.Monitor("LG ULTRAGEAR", Lg, true),
        });

        [Test]
        public void Sort_PrimaryFirst_ThenLeftToRight()
        {
            var sorted = CaptureMonitorModel.Sort(new[]
            {
                new CaptureMonitorModel.Monitor("B", Dell, false),
                new CaptureMonitorModel.Monitor("P", Lg, true),
                new CaptureMonitorModel.Monitor("A", LeftSide, false),
            });
            Assert.That(sorted.ConvertAll(m => m.Name), Is.EqualTo(new[] { "P", "A", "B" }));
        }

        [Test]
        public void BuildOptions_DefaultThenLabels()
        {
            var opts = CaptureMonitorModel.BuildOptions(Sorted());
            Assert.That(opts, Is.EqualTo(new[]
            {
                "캐릭터가 있는 화면",
                "1: LG ULTRAGEAR (2560×1440, 주)",
                "2: DELL U2419 (1920×1080)",
            }));
        }

        [Test]
        public void BuildOptions_NullList_OnlyDefault()
        {
            Assert.That(CaptureMonitorModel.BuildOptions(null), Is.EqualTo(new[] { CaptureMonitorModel.DefaultLabel }));
        }

        [Test]
        public void SettingOption_RoundTrip()
        {
            Assert.That(CaptureMonitorModel.SettingFromOption(CaptureMonitorModel.DefaultLabel), Is.EqualTo(""));
            Assert.That(CaptureMonitorModel.SettingFromOption("2: DELL U2419 (1920×1080)"), Is.EqualTo("2: DELL U2419 (1920×1080)"));
            Assert.That(CaptureMonitorModel.OptionFromSetting(""), Is.EqualTo(CaptureMonitorModel.DefaultLabel));
            Assert.That(CaptureMonitorModel.OptionFromSetting(null), Is.EqualTo(CaptureMonitorModel.DefaultLabel));
            Assert.That(CaptureMonitorModel.OptionFromSetting("2: DELL U2419 (1920×1080)"), Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void Choose_Default_UsesCharacterMonitor()
        {
            var r = CaptureMonitorModel.Choose("", null, Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Default_NoCharacter_UsesPrimary()
        {
            var r = CaptureMonitorModel.Choose("", null, null, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Lg));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Selected_Found_ReturnsItsBounds()
        {
            var r = CaptureMonitorModel.Choose("2: DELL U2419 (1920×1080)", Sorted(), Lg, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Selected_Missing_FallsBackToCharacter()
        {
            var r = CaptureMonitorModel.Choose("3: BENQ (1920×1080)", Sorted(), Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.True);
        }

        [Test]
        public void Choose_Selected_NullList_MissingAndPrimary()
        {
            var r = CaptureMonitorModel.Choose("2: DELL U2419 (1920×1080)", null, null, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Lg));
            Assert.That(missing, Is.True);
        }

        [Test]
        public void Choose_DefaultLabelSaved_TreatedAsDefault()
        {
            var r = CaptureMonitorModel.Choose(CaptureMonitorModel.DefaultLabel, Sorted(), Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Region_FromLtrb_EqualsSameRect()
        {
            Assert.That(CaptureMonitorModel.Region.FromLtrb(2560, 0, 4480, 1080), Is.EqualTo(Dell));
            Assert.That(CaptureMonitorModel.Region.FromLtrb(0, 0, 1920, 1080), Is.Not.EqualTo(Dell));
            Assert.That(new CaptureMonitorModel.Region(0, 0, 0, 10).IsEmpty, Is.True);
        }
    }
}
```

- [x] **Step 2: 실패 확인** — EditMode `-testFilter CaptureMonitorModelTests` → 컴파일 오류(`CaptureMonitorModel` 없음).

- [x] **Step 3: 구현**

```csharp
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 리얼톡 캡처 디스플레이 선택 — 순수 로직(스펙 2026-09-13 realtalk-capture-monitor §4-2).
    ///
    /// 목록 출처는 Win32(MonitorInterop.ListMonitors)라 가상 데스크톱 좌표를 함께 든다 — Unity DisplayInfo에는
    /// 위치가 없다. 라벨 형식은 표시 모니터와 같은 MonitorSelectionModel.FormatLabel이고, 저장값은 라벨 문자열
    /// 그대로("" = 캐릭터가 있는 화면). 구성이 바뀌어 라벨이 안 맞으면 캐릭터 모니터로 폴백한다(오캡처보다 낫다).
    /// </summary>
    public static class CaptureMonitorModel
    {
        /// <summary>드롭다운 0번 옵션 — 저장값으로는 ""로 환원된다.</summary>
        public const string DefaultLabel = "캐릭터가 있는 화면";

        /// <summary>가상 데스크톱 좌표 영역.</summary>
        public readonly struct Region : IEquatable<Region>
        {
            public readonly int Left, Top, Width, Height;

            public Region(int left, int top, int width, int height)
            {
                Left = left; Top = top; Width = width; Height = height;
            }

            public static Region FromLtrb(int left, int top, int right, int bottom)
                => new Region(left, top, right - left, bottom - top);

            public bool IsEmpty => Width <= 0 || Height <= 0;

            public bool Equals(Region o) => Left == o.Left && Top == o.Top && Width == o.Width && Height == o.Height;
            public override bool Equals(object obj) => obj is Region o && Equals(o);
            public override int GetHashCode() => ((Left * 397 ^ Top) * 397 ^ Width) * 397 ^ Height;
            public override string ToString() => $"({Left},{Top} {Width}×{Height})";
        }

        public readonly struct Monitor
        {
            public readonly string Name;
            public readonly Region Bounds;
            public readonly bool Primary;

            public Monitor(string name, Region bounds, bool primary)
            {
                Name = name; Bounds = bounds; Primary = primary;
            }
        }

        /// <summary>주 모니터 먼저, 그다음 왼쪽→오른쪽(Left), 위→아래(Top). 입력은 바꾸지 않는다.</summary>
        public static List<Monitor> Sort(IEnumerable<Monitor> monitors)
        {
            var list = new List<Monitor>(monitors);
            list.Sort((a, b) =>
            {
                if (a.Primary != b.Primary) return a.Primary ? -1 : 1;
                int byLeft = a.Bounds.Left.CompareTo(b.Bounds.Left);
                return byLeft != 0 ? byLeft : a.Bounds.Top.CompareTo(b.Bounds.Top);
            });
            return list;
        }

        /// <summary>정렬된 목록 → 라벨("1: 이름 (W×H, 주)").</summary>
        public static List<string> BuildLabels(IReadOnlyList<Monitor> sorted)
        {
            var labels = new List<string>(sorted?.Count ?? 0);
            if (sorted == null) return labels;
            for (int i = 0; i < sorted.Count; i++)
                labels.Add(MonitorSelectionModel.FormatLabel(i, sorted[i].Name, sorted[i].Bounds.Width, sorted[i].Bounds.Height));
            return labels;
        }

        /// <summary>드롭다운 옵션 전체 — [캐릭터가 있는 화면, 1: …, 2: …].</summary>
        public static List<string> BuildOptions(IReadOnlyList<Monitor> sorted)
        {
            var options = new List<string> { DefaultLabel };
            options.AddRange(BuildLabels(sorted));
            return options;
        }

        /// <summary>드롭다운 선택 텍스트 → 저장값(기본 옵션은 "").</summary>
        public static string SettingFromOption(string option)
            => string.IsNullOrEmpty(option) || option == DefaultLabel ? "" : option;

        /// <summary>저장값 → 드롭다운 표시 텍스트("" → 기본 옵션).</summary>
        public static string OptionFromSetting(string saved)
            => string.IsNullOrEmpty(saved) ? DefaultLabel : saved;

        /// <summary>
        /// 캡처 영역 결정. 저장값이 있으면 라벨이 같은 모니터, 없거나(기본) 못 찾으면 캐릭터 모니터,
        /// 캐릭터 모니터도 모르면(에디터 등) 주 모니터. <paramref name="missing"/> = 저장값이 있는데 못 찾음.
        /// <paramref name="sorted"/>는 기본값일 때 null이어도 된다(열거 생략).
        /// </summary>
        public static Region Choose(string saved, IReadOnlyList<Monitor> sorted, Region? character, Region primary, out bool missing)
        {
            missing = false;
            if (!string.IsNullOrEmpty(saved) && saved != DefaultLabel)
            {
                var labels = BuildLabels(sorted);
                for (int i = 0; i < labels.Count; i++)
                    if (labels[i] == saved && !sorted[i].Bounds.IsEmpty) return sorted[i].Bounds;
                missing = true;
            }
            if (character.HasValue && !character.Value.IsEmpty) return character.Value;
            return primary;
        }
    }
}
```

- [x] **Step 4: 통과 확인** — `-testFilter CaptureMonitorModelTests` → 11 passed.
- [x] **Step 5: 커밋** — `feat(capture): 리얼톡 캡처 디스플레이 선택 순수 모델`

### Task 2: 설정 필드

**Files:** Modify `Settings/AppSettings.cs`(DesktopSettings, `targetMonitor` 다음 줄), `Tests/EditMode/Settings/AppSettingsTests.cs`

- [x] **Step 1: 테스트** (`Desktop_TargetMonitor_DefaultsToEmpty` 다음에)

```csharp
        [Test]
        public void Desktop_CaptureMonitor_DefaultsToEmpty()
        {
            Assert.That(new AppSettings().desktop.captureMonitor, Is.EqualTo(""));
        }

        [Test]
        public void Desktop_CaptureMonitor_MissingKeyInJson_IsEmpty()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"targetMonitor\":\"2: X (1920×1080)\"}}");
            Assert.That(s.desktop.captureMonitor, Is.EqualTo(""));
        }
```

- [x] **Step 2: 구현**

```csharp
        public string captureMonitor = "";       // 리얼톡 캡처 디스플레이 라벨("" = 캐릭터가 있는 화면) — CaptureMonitorModel (스펙 2026-09-13)
```

- [x] **Step 3:** Task 1·2 테스트를 한 번의 EditMode 실행으로 확인(`-testFilter "CaptureMonitorModelTests|AppSettingsTests"`) → 전부 통과.
- [x] **Step 4: 커밋** — `feat(settings): desktop.captureMonitor 설정 필드`

### Task 3: Win32 모니터 열거

**Files:** Create `Windows/DisplayConfigNames.cs`, Modify `Windows/MonitorInterop.cs`

- [x] **Step 1: DisplayConfigNames.cs**

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// GDI 장치 이름(\\.\DISPLAY1) → 모니터 친숙 이름(EDID, 예 "LG ULTRAGEAR") 표 — QueryDisplayConfig 활성 경로의
    /// source(GDI 이름)와 target(친숙 이름)을 잇는다(스펙 2026-09-13 realtalk-capture-monitor §4-3).
    /// DISPLAYCONFIG_PATH_INFO(72B)·MODE_INFO(64B, 공용체 포함)는 마샬링 선언 없이 원시 버퍼 오프셋으로 읽는다.
    /// 친숙 이름은 라벨 장식이라 모든 실패는 빈 표로 흡수한다(라벨은 "모니터"로 떨어진다).
    /// </summary>
    static class DisplayConfigNames
    {
        const uint QdcOnlyActivePaths = 0x2;
        const int ErrorSuccess = 0, ErrorInsufficientBuffer = 122;

        const int PathInfoSize = 72, ModeInfoSize = 64;
        // DISPLAYCONFIG_PATH_INFO: sourceInfo{LUID adapterId @0, id @8, …}(20B) + targetInfo{LUID adapterId @20, id @28, …}
        const int SourceAdapterOffset = 0, SourceIdOffset = 8, TargetAdapterOffset = 20, TargetIdOffset = 28;

        // DISPLAYCONFIG_DEVICE_INFO_HEADER{type, size, LUID adapterId, id} = 20B
        const int GetSourceName = 1, GetTargetName = 2;
        const int SourceNameSize = 84;              // header + viewGdiDeviceName[32]
        const int SourceNameOffset = 20;
        const int TargetNameSize = 420;             // header + flags + outputTechnology + edid ids + connectorInstance + friendly[64] + path[128]
        const int TargetFriendlyNameOffset = 36;

        [DllImport("user32.dll")]
        static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, IntPtr pathArray,
            ref uint numModeInfoArrayElements, IntPtr modeInfoArray, IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(IntPtr requestPacket);

        public static Dictionary<string, string> GdiToFriendly()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            IntPtr paths = IntPtr.Zero, modes = IntPtr.Zero;
            try
            {
                uint numPaths = 0, numModes = 0;
                int rc = ErrorInsufficientBuffer;
                // 크기 조회와 실제 조회 사이에 구성이 바뀌면 ERROR_INSUFFICIENT_BUFFER — 몇 번만 다시 시도
                for (int attempt = 0; attempt < 3 && rc == ErrorInsufficientBuffer; attempt++)
                {
                    if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out numPaths, out numModes) != ErrorSuccess) return map;
                    Free(ref paths);
                    Free(ref modes);
                    paths = Marshal.AllocHGlobal((int)Math.Max(1u, numPaths) * PathInfoSize);
                    modes = Marshal.AllocHGlobal((int)Math.Max(1u, numModes) * ModeInfoSize);
                    rc = QueryDisplayConfig(QdcOnlyActivePaths, ref numPaths, paths, ref numModes, modes, IntPtr.Zero);
                }
                if (rc != ErrorSuccess) return map;

                for (int i = 0; i < numPaths; i++)
                {
                    IntPtr path = IntPtr.Add(paths, i * PathInfoSize);
                    string gdi = QueryName(path, SourceAdapterOffset, SourceIdOffset, GetSourceName, SourceNameSize, SourceNameOffset);
                    string friendly = QueryName(path, TargetAdapterOffset, TargetIdOffset, GetTargetName, TargetNameSize, TargetFriendlyNameOffset);
                    // 복제(미러) 구성은 한 source에 target이 여럿 — 첫 이름만 쓴다
                    if (!string.IsNullOrEmpty(gdi) && !string.IsNullOrEmpty(friendly) && !map.ContainsKey(gdi))
                        map[gdi] = friendly;
                }
            }
            catch (Exception)
            {
                // 친숙 이름은 장식 — 실패하면 빈 표
            }
            finally
            {
                Free(ref paths);
                Free(ref modes);
            }
            return map;
        }

        /// <summary>경로의 adapterId·id로 DISPLAYCONFIG_*_DEVICE_NAME 요청을 채워 이름 문자열을 읽는다. 실패는 null.</summary>
        static string QueryName(IntPtr path, int adapterOffset, int idOffset, int type, int size, int nameOffset)
        {
            IntPtr req = Marshal.AllocHGlobal(size);
            try
            {
                for (int k = 0; k < size; k++) Marshal.WriteByte(req, k, 0);   // 이름 버퍼 null 종료 보장
                Marshal.WriteInt32(req, 0, type);
                Marshal.WriteInt32(req, 4, size);
                Marshal.WriteInt32(req, 8, Marshal.ReadInt32(path, adapterOffset));        // LUID.LowPart
                Marshal.WriteInt32(req, 12, Marshal.ReadInt32(path, adapterOffset + 4));   // LUID.HighPart
                Marshal.WriteInt32(req, 16, Marshal.ReadInt32(path, idOffset));
                if (DisplayConfigGetDeviceInfo(req) != ErrorSuccess) return null;
                return Marshal.PtrToStringUni(IntPtr.Add(req, nameOffset));
            }
            finally
            {
                Marshal.FreeHGlobal(req);
            }
        }

        static void Free(ref IntPtr p)
        {
            if (p == IntPtr.Zero) return;
            Marshal.FreeHGlobal(p);
            p = IntPtr.Zero;
        }
    }
}
```

- [x] **Step 2: MonitorInterop.ListMonitors** — `using System.Collections.Generic;`, `using OpenMascotAI.Layout;` 추가, 클래스 끝에:

```csharp
        // ── 모니터 열거 (리얼톡 캡처 디스플레이, 스펙 2026-09-13 realtalk-capture-monitor §4-3) ──

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MonitorInfoEx
        {
            public int Size;
            public Rect32 Monitor;
            public Rect32 Work;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Device;
        }

        const uint MonitorInfoFlagPrimary = 1;

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect32 monitorRect, IntPtr data);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetMonitorInfoEx(IntPtr hMonitor, ref MonitorInfoEx info);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        // IL2CPP는 클로저/인스턴스 델리게이트를 네이티브로 마샬할 수 없다 — static + MonoPInvokeCallback, 상태는 GCHandle로.
        static readonly MonitorEnumProc s_monitorEnumProc = OnEnumMonitor;

        sealed class MonitorEnumState
        {
            public readonly List<(Rect32 Bounds, bool Primary, string Device)> Items = new();
        }

        /// <summary>
        /// 연결된 모니터 목록(가상 데스크톱 좌표, 친숙 이름) — CaptureMonitorModel.Sort 순서(주 모니터 먼저, 왼쪽→오른쪽).
        /// 실패는 빈 목록.
        /// </summary>
        public static List<CaptureMonitorModel.Monitor> ListMonitors()
        {
            var state = new MonitorEnumState();
            var gch = GCHandle.Alloc(state);
            try { EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, s_monitorEnumProc, GCHandle.ToIntPtr(gch)); }
            finally { gch.Free(); }

            var names = state.Items.Count > 0 ? DisplayConfigNames.GdiToFriendly() : null;
            var result = new List<CaptureMonitorModel.Monitor>(state.Items.Count);
            foreach (var item in state.Items)
            {
                string name = null;
                if (names != null && item.Device != null) names.TryGetValue(item.Device, out name);
                var bounds = CaptureMonitorModel.Region.FromLtrb(item.Bounds.Left, item.Bounds.Top, item.Bounds.Right, item.Bounds.Bottom);
                result.Add(new CaptureMonitorModel.Monitor(name, bounds, item.Primary));
            }
            return CaptureMonitorModel.Sort(result);
        }

        [AOT.MonoPInvokeCallback(typeof(MonitorEnumProc))]
        static bool OnEnumMonitor(IntPtr hMonitor, IntPtr hdcMonitor, ref Rect32 monitorRect, IntPtr data)
        {
            try
            {
                if (!(GCHandle.FromIntPtr(data).Target is MonitorEnumState state)) return true;
                var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
                if (GetMonitorInfoEx(hMonitor, ref info))
                    state.Items.Add((info.Monitor, (info.Flags & MonitorInfoFlagPrimary) != 0, info.Device));
            }
            catch (Exception)
            {
                // 한 모니터 실패가 열거 전체를 끊지 않게
            }
            return true;
        }
```

- [x] **Step 3:** 컴파일은 Task 4와 함께 확인(단독 호출자 없음). 커밋 — `feat(windows): Win32 모니터 열거·친숙 이름(캡처 디스플레이 목록)`

### Task 4: 캡처·창 정보 배선

**Files:** Modify `Capture/DesktopCapture.cs`, `Windows/ForegroundProbe.cs`, `Windows/DesktopObserver.cs`

- [x] **Step 1: DesktopCapture** — `CaptureFullPrimaryDisplayBgrx` 메서드(요약 주석 포함) 삭제. `CaptureRegionBgrx`를 `public static bool`로 바꾸고 요약 첫 줄에 "(메인 스레드가 아닌 곳에서도 호출 가능 — DesktopObserver 관찰 경로가 워커에서 부른다)"를 덧붙인다.

- [x] **Step 2: ForegroundProbe** — 기존 `Query()` 본문의 hwnd 이후를 `Describe(IntPtr h)`로 추출하고 필터 오버로드 추가:

```csharp
        /// <summary>활성 창의 프로세스명·제목(제목 200자 절단). 메인 스레드에서 부른다.</summary>
        public static ScreenMeta Query()
        {
            try
            {
                return Describe(GetForegroundWindow());
            }
            catch (Exception e)
            {
                LogQueryFailureOnce(e);
                return ScreenMeta.Empty;
            }
        }

        /// <summary>
        /// 캡처 모니터 필터판(스펙 2026-09-13 realtalk-capture-monitor §4-7) — 활성 창이 올라간 모니터가
        /// <paramref name="captureRegion"/>과 같을 때만 창 정보를 채운다. 다른 모니터이거나 판정 실패면 빈 메타
        /// (화면에 없는 창 이름을 LLM에 보내지 않는다). 메인 스레드에서 부른다.
        /// </summary>
        public static ScreenMeta Query(CaptureMonitorModel.Region captureRegion)
        {
            try
            {
                var h = GetForegroundWindow();
                if (h == IntPtr.Zero) return ScreenMeta.Empty;
                if (!MonitorInterop.TryGetMonitorRects(h, out var mon, out _)) return ScreenMeta.Empty;
                if (!CaptureMonitorModel.Region.FromLtrb(mon.Left, mon.Top, mon.Right, mon.Bottom).Equals(captureRegion))
                    return ScreenMeta.Empty;
                return Describe(h);
            }
            catch (Exception e)
            {
                LogQueryFailureOnce(e);
                return ScreenMeta.Empty;
            }
        }

        static ScreenMeta Describe(IntPtr h)
        {
            if (h == IntPtr.Zero) return ScreenMeta.Empty;

            var sb = new StringBuilder(MaxTitleChars + 1);   // GetWindowText는 nMaxCount-1자까지 복사
            GetWindowText(h, sb, MaxTitleChars + 1);

            string proc = "";
            GetWindowThreadProcessId(h, out int pid);
            if (pid > 0) proc = Win32Process.NameOf(pid) ?? "";
            return new ScreenMeta(proc, sb.ToString());
        }

        static void LogQueryFailureOnce(Exception e)
        {
            if (s_loggedQueryFailure) return;
            s_loggedQueryFailure = true;   // 스펙 §6: 빈 메타로 계속 보내되 원인은 1회만 남긴다
            DebugLog.Verbose($"[ForegroundProbe] 활성 창 조회 실패(이후 로그 생략): {e.GetType().Name}: {e.Message}");
        }
```
  `using OpenMascotAI.Layout;` 추가.

- [x] **Step 3: DesktopObserver** — `using OpenMascotAI.Layout;` 추가. 비공개 필드 영역에:

```csharp
        // 저장된 캡처 디스플레이를 못 찾았을 때 경고를 저장값당 1회만 남기기 위한 마지막 경고 대상
        private string _missingMonitorWarnedFor;
```

  `CaptureAndSend()` 첫 부분을:

```csharp
            _isProcessing = true;

            // 캡처 영역과 활성 창 정보는 캡처와 같은 시점에 메인 스레드에서 정한다(워커가 캡처하는 동안 창이 바뀔 수 있으니 먼저).
            // 창 정보는 캡처 모니터 위의 창일 때만 채운다(스펙 2026-09-13 realtalk-capture-monitor §4-7).
            var region = ResolveCaptureRegion();
            var meta = ForegroundProbe.Query(region);
```

  워커의 캡처 호출을:

```csharp
                int width = region.Width, height = region.Height;
                bool ok = DesktopCapture.CaptureRegionBgrx(region.Left, region.Top, width, height, ref _bgrx, out bool bgrxRealloc);
```

  메서드 추가(`CaptureAndSend` 위):

```csharp
        /// <summary>
        /// 리얼톡 캡처 영역 — 캡처 디스플레이 설정(스펙 2026-09-13 realtalk-capture-monitor §4-6).
        /// 기본값("")이면 열거 없이 캐릭터 모니터(모르면 주 모니터). 고른 모니터는 캡처마다 다시 열거한다 —
        /// 캐시하면 모니터 분리를 놓쳐 화면 밖 영역(검은 화면)을 보낼 수 있다. 못 찾으면 캐릭터 모니터로 폴백, 설정은 보존.
        /// </summary>
        CaptureMonitorModel.Region ResolveCaptureRegion()
        {
            string saved = S.Current.desktop.captureMonitor;
            var monitors = string.IsNullOrEmpty(saved) ? null : MonitorInterop.ListMonitors();
            CaptureMonitorModel.Region? character = null;
            if (DesktopCapture.TryGetTargetMonitorRect(out int left, out int top, out int w, out int h))
                character = new CaptureMonitorModel.Region(left, top, w, h);
            var primary = new CaptureMonitorModel.Region(0, 0, DesktopCapture.PrimaryWidth, DesktopCapture.PrimaryHeight);

            var region = CaptureMonitorModel.Choose(saved, monitors, character, primary, out bool missing);
            if (!missing) _missingMonitorWarnedFor = null;
            else if (_missingMonitorWarnedFor != saved)
            {
                _missingMonitorWarnedFor = saved;
                UnityEngine.Debug.LogWarning($"[Observer] 캡처 디스플레이 '{saved}' 미발견 — 캐릭터가 있는 화면으로 폴백 (설정은 보존)");
            }
            return region;
        }
```

- [x] **Step 4:** 컴파일+EditMode 전체 실행 → `error CS` 0, 기준선 유지. `grep -r CaptureFullPrimaryDisplayBgrx Assets` 0건.
- [x] **Step 5: 커밋** — `feat(observe): 리얼톡 캡처를 캡처 디스플레이 기준으로·다른 모니터 창 정보 비움`

### Task 5: 드롭다운 행 베이크

**Files:** Modify `GUI/UISettingEnums.cs`, Create `Editor/CaptureMonitorRowBaker.cs`, Modify `Scenes/MainScene.unity`(베이커 산출)

- [x] **Step 1: 열거값** — `SpeakLevel = 18,` 다음:

```csharp
            [Tooltip("리얼톡 캡처 디스플레이 선택")]
            CaptureMonitor = 19,
```

- [x] **Step 2: 베이커**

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
    /// 설정창 '캡처 디스플레이' 드롭다운 행 베이크(1회, 멱등) — 스펙 2026-09-13 realtalk-capture-monitor §4-4.
    /// 기타 탭 실시간 대화 설정 카드(분석 해상도 드롭다운 행 + 최소 전송 간격 스크롤바 행) **안에서**
    /// 분석 해상도 행을 복제해 최소 전송 간격 행 아래에 같은 행 간격으로 붙이고, 카드가 늘어난 만큼
    /// 아래 형제(발화 적극성 카드 등)를 밀어 내린 뒤 DropdownManager.dropdowns[19]에 등록한다.
    /// 옵션(모니터 목록)·onValueChanged 배선은 런타임(SettingsBindingInstaller) — 여기선 자리표시 1개만.
    /// </summary>
    public static class CaptureMonitorRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string RowName = "CaptureMonitor";
        const string RowLabelText = "캡처 디스플레이";
        const string PlaceholderOption = "캐릭터가 있는 화면";   // CaptureMonitorModel.DefaultLabel
        const int SrcDropdownIndex = 11;     // UISettingEnums.DropDownEnum.RealtimePixel
        const int TargetMonitorIndex = 17;   // UISettingEnums.DropDownEnum.TargetMonitor
        const int SpeakLevelIndex = 18;      // UISettingEnums.DropDownEnum.SpeakLevel
        const int DropdownIndex = 19;        // UISettingEnums.DropDownEnum.CaptureMonitor
        const float Eps = 0.5f;

        [MenuItem("Tools/OpenMascotAI/Bake Capture Monitor Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            var srcRow = (RectTransform)srcDd.transform.parent;
            var card = (RectTransform)srcRow.parent;
            if (card.Find("CardHeader") == null)
                throw new Exception("원본이 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(card));
            var content = (RectTransform)card.parent;

            // 멱등 — 기존 행 제거, 카드 높이·아래 형제 되감기
            var old = card.Find(RowName) as RectTransform;
            if (old != null)
            {
                float pad = card.sizeDelta.y - SpeakLevelRowBaker.BottomOf(old);
                Object.DestroyImmediate(old.gameObject);
                ResizeCardKeepingTop(card, content, TargetMonitorRowBaker.LowestChildBottom(card) + pad);
                SpeakLevelRowBaker.RefitContent(content, shrink: true);
            }

            // 1) 기준 행 — 최소 전송 간격(드롭다운 행 밖 스크롤바가 속한 카드 직계 자식)
            var barScroll = card.GetComponentsInChildren<Scrollbar>(true).FirstOrDefault(s => !s.transform.IsChildOf(srcRow))
                            ?? throw new Exception("카드에 최소 전송 간격 행 없음(구조 변화?)");
            var barRow = (RectTransform)TargetMonitorRowBaker.CardChildOf(card, barScroll.transform);
            float lowest = TargetMonitorRowBaker.LowestChildBottom(card);
            if (Mathf.Abs(SpeakLevelRowBaker.BottomOf(barRow) - lowest) > Eps)
                throw new Exception("최소 전송 간격 행이 카드 맨 아래가 아님 — 배치 규약 확인 필요");
            float spacing = Mathf.Max(0f, SpeakLevelRowBaker.TopOf(barRow) - SpeakLevelRowBaker.BottomOf(srcRow));
            float cardPad = card.sizeDelta.y - lowest;

            // 2) 행 복제 → 이름·라벨 교체 → 영속 이벤트 제거
            var row = (RectTransform)Object.Instantiate(srcRow.gameObject, card).transform;
            TargetMonitorRowBaker.UnpackIfInstance(row.gameObject);
            row.name = RowName;
            foreach (var t in row.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RealtimePixel", StringComparison.Ordinal))
                    t.name = RowName + t.name.Substring("RealtimePixel".Length);
            var dd = row.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("복제 행에 드롭다운 없음");
            TargetMonitorRowBaker.SetText(TargetMonitorRowBaker.RowLabelOf(row, dd), RowLabelText);
            TargetMonitorRowBaker.ClearPersistentCalls(row);

            // 3) 배치 — 최소 전송 간격 행 아래, 같은 행 간격
            SpeakLevelRowBaker.SetTop(row, srcRow.anchoredPosition.x, SpeakLevelRowBaker.BottomOf(barRow) + spacing);

            // 4) 카드 확장(상단 고정) + 아래 형제 밀어 내림 + 콘텐츠 높이
            ResizeCardKeepingTop(card, content, TargetMonitorRowBaker.LowestChildBottom(card) + cardPad);
            SpeakLevelRowBaker.RefitContent(content, shrink: false);

            // 5) 드롭다운 정규화 + 자리표시 옵션
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            dd.options.Add(new TMP_Dropdown.OptionData(PlaceholderOption));
            dd.value = 0;
            dd.RefreshShownValue();

            // 6) dropdowns[19] 등록
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            Debug.Log("[CaptureMonitorRowBaker] 기타 탭 카드 순서\n" + SpeakLevelRowBaker.DumpOrder(content));
            SelfCheck(dm, content, card, srcRow, barRow, row, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[CaptureMonitorRowBaker] OK — " + TargetMonitorRowBaker.PathOf(row));
        }

        /// <summary>카드 높이를 바꾸되 상단은 고정하고, 원래 카드 아래에 있던 형제를 같은 양만큼 옮긴다.</summary>
        static void ResizeCardKeepingTop(RectTransform card, RectTransform content, float newHeight)
        {
            float top = SpeakLevelRowBaker.TopOf(card);
            float oldBottom = SpeakLevelRowBaker.BottomOf(card);
            float delta = newHeight - card.sizeDelta.y;
            if (Mathf.Abs(delta) < 0.01f) return;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                if (SpeakLevelRowBaker.TopOf(sibling) > oldBottom - Eps) SpeakLevelRowBaker.ShiftDown(sibling, delta);
            }
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);
            SpeakLevelRowBaker.SetTop(card, card.anchoredPosition.x, top);
            TargetMonitorRowBaker.MarkChanged(card);
        }

        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card, RectTransform srcRow,
            RectTransform barRow, RectTransform row, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var list = new SerializedObject(dm).FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[19]가 새 드롭다운이 아님");
            foreach (int i in new[] { SrcDropdownIndex, TargetMonitorIndex, SpeakLevelIndex })
                Must(list.GetArrayElementAtIndex(i).objectReferenceValue != null, $"dropdowns[{i}]이 사라짐");
            Must(dm.Dropdowns[SrcDropdownIndex] != dd, "원본 드롭다운이 복제본으로 바뀜");
            Must(row.parent == card && card.Find(RowName) == row, "새 행이 실시간 대화 설정 카드 안에 있지 않음");
            Must(card.Cast<Transform>().Count(t => t.name == RowName) == 1, "캡처 디스플레이 행 중복");
            Must(TargetMonitorRowBaker.RowLabelOf(row, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(SpeakLevelRowBaker.TopOf(row) >= SpeakLevelRowBaker.BottomOf(barRow) - Eps, "새 행이 최소 전송 간격 행과 겹침");
            Must(card.sizeDelta.y + Eps >= TargetMonitorRowBaker.LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(dd.options.Count == 1 && dd.options[0].text == PlaceholderOption, "자리표시 옵션");
            Must(srcRow.GetComponentInChildren<TMP_Dropdown>(true) == dm.Dropdowns[SrcDropdownIndex], "원본 분석 해상도 행 훼손");

            var cards = content.Cast<RectTransform>().Where(SpeakLevelRowBaker.IsCard).OrderBy(SpeakLevelRowBaker.TopOf).ToList();
            for (int i = 1; i < cards.Count; i++)
                Must(SpeakLevelRowBaker.TopOf(cards[i]) >= SpeakLevelRowBaker.BottomOf(cards[i - 1]) - Eps,
                    $"카드가 겹침: {cards[i - 1].name} ↔ {cards[i].name}");
            Must(content.sizeDelta.y + Eps >= cards.Max(SpeakLevelRowBaker.BottomOf), "콘텐츠 높이가 카드보다 짧음");
        }
    }
}
```

- [x] **Step 3: 베이커 실행** — batch `-executeMethod OpenMascotAI.EditorTools.CaptureMonitorRowBaker.Bake` → `[CaptureMonitorRowBaker] OK`, 로그의 카드 순서 덤프에서 실시간 대화 설정 카드가 늘고 아래 카드가 같은 양 밀렸는지 확인.
- [x] **Step 4: 멱등 확인** — 같은 명령 재실행 → OK, `git diff --stat Assets/Scenes/MainScene.unity`가 1회차와 동일(추가 이동 없음).
- [x] **Step 5: 커밋** — `feat(ui): 기타 탭 실시간 대화 설정에 캡처 디스플레이 행 베이크`

### Task 6: 바인딩·가이드

**Files:** Modify `GUI/SettingsUi/SettingsBindingInstaller.cs`, `GUI/GuideViewer.cs`

- [x] **Step 1: 필드** — `_monitorDropdown` 선언 다음:

```csharp
        // 리얼톡 캡처 디스플레이 드롭다운 — 옵션은 Win32 모니터 목록, 설정을 열 때마다 갱신(LoadAll).
        TMP_Dropdown _captureMonitorDropdown;
```

- [x] **Step 2: 등록** — RealtimePixel `AddDropdownText` 다음:

```csharp
            // 리얼톡 캡처 디스플레이 — 미리보기 없음(옵저버가 캡처마다 설정을 읽는다; 스펙 2026-09-13 realtalk-capture-monitor §4-5)
            _captureMonitorDropdown = Pick(dd, (int)UISettingEnums.DropDownEnum.CaptureMonitor, "CaptureMonitor");
            RefreshCaptureMonitorOptions();
            AddDropdownText(_captureMonitorDropdown,
                () => OpenMascotAI.Layout.CaptureMonitorModel.OptionFromSetting(S.desktop.captureMonitor),
                v => S.desktop.captureMonitor = OpenMascotAI.Layout.CaptureMonitorModel.SettingFromOption(v));
```

- [x] **Step 3: LoadAll** — `RefreshMonitorOptions();` 다음 줄에 `RefreshCaptureMonitorOptions();`

- [x] **Step 4: 메서드** — `RefreshMonitorOptions()` 다음:

```csharp
        /// <summary>캡처 디스플레이 드롭다운 옵션 재구성 — [캐릭터가 있는 화면, 1: …, 2: …](Win32 목록).
        /// 저장 라벨이 목록에 없으면 DropdownTextWidget.SetSilently가 0번(기본)을 표시한다(저장값은 보존).</summary>
        void RefreshCaptureMonitorOptions()
        {
            if (_captureMonitorDropdown == null) return;
            var options = OpenMascotAI.Layout.CaptureMonitorModel.BuildOptions(MonitorInterop.ListMonitors());
            _captureMonitorDropdown.options = options.ConvertAll(t => new TMP_Dropdown.OptionData(t));
        }
```

- [x] **Step 5: 가이드** — `GuideViewer.cs` 분석 해상도 두 줄 다음에:

```csharp
             "· 기타 > 실시간 대화 설정 > 캡처 디스플레이 — 리얼톡이 읽을 모니터입니다. 기본은 캐릭터가 " +
             "있는 화면이며, 고른 모니터가 연결돼 있지 않으면 캐릭터가 있는 화면을 읽습니다. 다른 모니터에 " +
             "있는 창의 이름은 보내지 않습니다.\n" +
```

- [x] **Step 6:** 컴파일+EditMode 전체 → `error CS` 0, 기준선(실패 1건 서드파티) 유지.
- [x] **Step 7: 커밋** — `feat(ui): 캡처 디스플레이 드롭다운 바인딩·가이드`

### Task 7: 빌드·마무리

- [x] **Step 1:** `PlayerBuild.Win64 -buildDir <scratchpad>/build-capture-monitor` → Succeeded.
- [x] **Step 2:** 스펙 머리에 구현 상태(브랜치·커밋) 한 줄, 계획 체크박스 갱신 → 커밋 `docs(observe): 캡처 디스플레이 구현 상태`.
- [ ] **Step 3:** 사용자에게 스펙 §6 실측 6항목 전달, 병합 방식 확인(기존 관례: main ff).
