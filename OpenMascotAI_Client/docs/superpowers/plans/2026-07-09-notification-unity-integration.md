# 알림 감지 유니티 내재화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 외부 `ProjectLucia_Toast.exe` + UDP를 제거하고 카카오톡 팝업 감지·윈도우 토스트 감지를 유니티 프로세스 내부에서 구현한다.

**Architecture:** 카카오톡 감지는 순수 C# Win32 P/Invoke(백그라운드 스레드 + ConcurrentQueue), 토스트 감지는 C++/WinRT 네이티브 DLL(`LuciaToastListener.dll`)을 P/Invoke 폴링. `NotificationManager`가 두 워처를 소유하고 메인 스레드 `Update()`에서 결과를 소비해 기존 `ServerClient.SendNotificationAlert` 인터페이스로 전달한다.

**Tech Stack:** Unity 6000.3.5f2 (Mono, .NET Framework API level), Win32 API (user32/gdi32), C++/WinRT (VS 2022 Build Tools + Windows SDK 10.0.26100 — 설치 확인됨)

**Spec:** `docs/superpowers/specs/2026-07-09-notification-unity-integration-design.md`

**검증 방식에 대한 주석:** 이 프로젝트에는 Unity Test Framework가 설정되어 있지 않고, 두 기능 모두 살아있는 OS 상태(실제 토스트 알림, 실제 카카오톡 팝업 창)에 의존하므로 고전적 TDD 대신 다음으로 검증한다: (1) 네이티브 DLL은 유니티 밖에서 PowerShell 호스트로 스파이크 검증, (2) C# 코드는 태스크마다 컴파일 검증, (3) 마지막에 실기기 종단 검증. 컴파일 검증 명령(유니티 에디터가 이 프로젝트를 **열고 있지 않을 때만** 동작):

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "C:\Users\Administrator\Documents\GitHub\ProjectLucia" -logFile "Z:\TEMP\unity_compile.log"
Select-String -Path "Z:\TEMP\unity_compile.log" -Pattern "error CS|Scripts have compiler errors"
```

기대 결과: `error CS` 매치 0건. 에디터가 열려 있으면 대신 에디터 콘솔에서 컴파일 에러 유무를 확인한다.

**주의(이전 세션 사고 이력):** 이 작업의 이전 시도가 무한 루프로 중단된 적이 있다. 대형 디렉터리 재귀 스캔이나 무감독 장기 루프를 피하고, 각 스텝을 짧게 직접 실행할 것.

---

### Task 1: 네이티브 플러그인 소스 + 빌드 스크립트 작성

**Files:**
- Create: `NativePlugins/LuciaToastListener/LuciaToastListener.cpp`
- Create: `NativePlugins/LuciaToastListener/build.cmd`

- [ ] **Step 1: 소스 작성** — `NativePlugins/LuciaToastListener/LuciaToastListener.cpp`

```cpp
// LuciaToastListener.cpp
// UserNotificationListener(WinRT)를 감싸 유니티(Mono)가 P/Invoke로 쓸 수 있게 하는 래퍼.
// 워커 스레드가 1초 간격으로 새 토스트를 수집해 내부 큐에 쌓고,
// 호출자는 LTL_Poll로 UTF-8 직렬화된 레코드(\x1E 구분, 필드는 \x1F 구분)를 가져간다.
#include <windows.h>

#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.UI.Notifications.h>
#include <winrt/Windows.UI.Notifications.Management.h>
#include <winrt/Windows.ApplicationModel.h>

#include <atomic>
#include <mutex>
#include <string>
#include <thread>

using namespace winrt;
using namespace winrt::Windows::UI::Notifications;
using namespace winrt::Windows::UI::Notifications::Management;

namespace
{
    std::thread g_worker;
    std::atomic<bool> g_running{ false };
    // 0=시작 중, 1=동작 중, 2=접근 권한 거부, 3=초기화 오류
    std::atomic<int> g_status{ 0 };
    std::mutex g_queueMutex;
    std::string g_queue; // UTF-8, 레코드 구분자 \x1E, 필드 구분자 \x1F

    std::string ToUtf8(winrt::hstring const& h)
    {
        if (h.empty()) return {};
        int size = ::WideCharToMultiByte(CP_UTF8, 0, h.c_str(), (int)h.size(), nullptr, 0, nullptr, nullptr);
        std::string out(size, 0);
        ::WideCharToMultiByte(CP_UTF8, 0, h.c_str(), (int)h.size(), out.data(), size, nullptr, nullptr);
        return out;
    }

    void WorkerLoop()
    {
        winrt::init_apartment(); // MTA — IAsyncOperation.get() 블로킹 대기가 안전한 아파트먼트
        try
        {
            UserNotificationListener listener = UserNotificationListener::Current();
            auto access = listener.RequestAccessAsync().get();
            if (access != UserNotificationListenerAccessStatus::Allowed)
            {
                g_status = 2;
                return;
            }

            // 기존 exe와 동일한 증분 감지: 시작 시점의 최대 ID를 기준선으로 삼는다
            uint32_t lastId = 0;
            auto initial = listener.GetNotificationsAsync(NotificationKinds::Toast).get();
            for (auto const& n : initial)
                if (n.Id() > lastId) lastId = n.Id();

            g_status = 1;

            while (g_running)
            {
                try
                {
                    auto notifs = listener.GetNotificationsAsync(NotificationKinds::Toast).get();
                    for (auto const& n : notifs)
                    {
                        if (n.Id() <= lastId) continue;
                        lastId = n.Id();

                        std::string app, title, body;
                        try { app = ToUtf8(n.AppInfo().DisplayInfo().DisplayName()); }
                        catch (...) {} // 일부 알림은 AppInfo 조회가 실패할 수 있음
                        try
                        {
                            auto bindings = n.Notification().Visual().Bindings();
                            if (bindings.Size() > 0)
                            {
                                auto texts = bindings.GetAt(0).GetTextElements();
                                for (uint32_t i = 0; i < texts.Size(); ++i)
                                {
                                    std::string t = ToUtf8(texts.GetAt(i).Text());
                                    if (i == 0) title = t;
                                    else
                                    {
                                        if (!body.empty()) body += " ";
                                        body += t;
                                    }
                                }
                            }
                        }
                        catch (...) {}

                        std::string content = body.empty() ? title : (title + " - " + body);
                        if (app.empty() && content.empty()) continue;

                        std::lock_guard<std::mutex> lock(g_queueMutex);
                        if (!g_queue.empty()) g_queue += '\x1E';
                        g_queue += app;
                        g_queue += '\x1F';
                        g_queue += content;
                    }
                }
                catch (...) { /* 일시적 WinRT 오류 — 루프 유지 */ }

                for (int i = 0; i < 10 && g_running; ++i) ::Sleep(100);
            }
        }
        catch (...)
        {
            g_status = 3;
        }
    }
}

extern "C"
{
    __declspec(dllexport) void LTL_Start()
    {
        if (g_running) return;
        g_running = true;
        g_status = 0;
        g_worker = std::thread(WorkerLoop);
    }

    __declspec(dllexport) int LTL_GetStatus()
    {
        return g_status;
    }

    // 대기 중인 레코드를 buf에 UTF-8로 복사하고 쓴 바이트 수를 반환한다 (0 = 없음).
    // 큐 전체가 버퍼에 들어가지 않는 비정상 상황(호출자는 64KB 사용, 사실상 도달 불가)이면
    // 레코드가 잘려 나가는 것을 막기 위해 큐를 버리고 0을 반환한다.
    __declspec(dllexport) int LTL_Poll(char* buf, int bufSize)
    {
        if (!buf || bufSize <= 1) return 0;
        std::lock_guard<std::mutex> lock(g_queueMutex);
        if (g_queue.empty()) return 0;

        int n = (int)g_queue.size();
        if (n + 1 > bufSize)
        {
            g_queue.clear();
            return 0;
        }
        memcpy(buf, g_queue.data(), n);
        buf[n] = 0;
        g_queue.clear();
        return n;
    }

    __declspec(dllexport) void LTL_Stop()
    {
        if (!g_running) return;
        g_running = false;
        if (g_worker.joinable()) g_worker.join();
        g_status = 0;
    }
}
```

- [ ] **Step 2: 빌드 스크립트 작성** — `NativePlugins/LuciaToastListener/build.cmd`

```bat
@echo off
setlocal
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
cd /d "%~dp0"
cl /nologo /std:c++17 /EHsc /O2 /W3 /LD LuciaToastListener.cpp /link WindowsApp.lib /OUT:LuciaToastListener.dll
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo BUILD OK
```

- [ ] **Step 3: 빌드 실행**

Run (PowerShell): `cmd /c "NativePlugins\LuciaToastListener\build.cmd"`
Expected: 마지막 줄 `BUILD OK`, `NativePlugins/LuciaToastListener/LuciaToastListener.dll` 생성됨 (x64).

- [ ] **Step 4: 커밋**

```powershell
git add NativePlugins/LuciaToastListener/LuciaToastListener.cpp NativePlugins/LuciaToastListener/build.cmd
git commit -m "토스트 감지용 네이티브 플러그인 소스 추가 (LuciaToastListener)"
```

(빌드 산출물 `.dll`/`.obj`/`.lib`/`.exp`는 `NativePlugins/` 안에서는 커밋하지 않는다 — DLL은 Task 3에서 `Assets/Plugins/`에 배치된 사본만 커밋.)

---

### Task 2: 스파이크 — DLL을 유니티 밖(PowerShell 호스트)에서 검증 【결정 게이트】

이 태스크가 스펙의 Phase 0이다. 무패키지 프로세스에서 `UserNotificationListener`가 실제로 동작하는지 확인한다. **실패 시 Task 4 이후로 진행하지 말고 사용자와 상의할 것** (대안: sparse MSIX 등록).

**Files:**
- Create: `NativePlugins/LuciaToastListener/spike_test.ps1`

- [ ] **Step 1: 스파이크 스크립트 작성** — `NativePlugins/LuciaToastListener/spike_test.ps1`

```powershell
# LuciaToastListener.dll 스파이크: PowerShell을 호스트로 리스너를 돌리고,
# PowerShell 자신의 AUMID로 테스트 토스트를 쏜 뒤 DLL이 감지하는지 확인한다.
$ErrorActionPreference = "Stop"
$dllPath = Join-Path $PSScriptRoot "LuciaToastListener.dll"
if (-not (Test-Path $dllPath)) { throw "DLL not found: $dllPath (build.cmd 먼저 실행)" }

$src = @"
using System.Runtime.InteropServices;
public static class LTL {
    [DllImport(@"$dllPath")] public static extern void LTL_Start();
    [DllImport(@"$dllPath")] public static extern int  LTL_GetStatus();
    [DllImport(@"$dllPath")] public static extern int  LTL_Poll(byte[] buf, int bufSize);
    [DllImport(@"$dllPath")] public static extern void LTL_Stop();
}
"@
Add-Type -TypeDefinition $src

[LTL]::LTL_Start()

# 리스너 초기화 대기 (최대 15초)
$status = 0
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    $status = [LTL]::LTL_GetStatus()
    if ($status -ne 0) { break }
}
Write-Host "Listener status: $status  (1=동작중, 2=권한거부, 3=오류)"
if ($status -eq 2) {
    Write-Host "권한 거부됨: Windows 설정 > 개인 정보 및 보안 > 알림 > '알림에 액세스할 수 있는 앱'에서 Windows PowerShell을 허용한 뒤 재실행."
    [LTL]::LTL_Stop(); exit 2
}
if ($status -ne 1) { [LTL]::LTL_Stop(); exit 3 }

# PowerShell의 등록된 AUMID로 테스트 토스트 발사
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom, ContentType = WindowsRuntime] | Out-Null
$xml = New-Object Windows.Data.Xml.Dom.XmlDocument
$xml.LoadXml('<toast><visual><binding template="ToastGeneric"><text>Lucia Spike</text><text>toast from powershell</text></binding></visual></toast>')
$aumid = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($aumid).Show(
    (New-Object Windows.UI.Notifications.ToastNotification($xml)))
Write-Host "테스트 토스트 발사 완료. 감지 대기..."

# 최대 15초 폴링
$buf = New-Object byte[] 65536
$found = $false
for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Milliseconds 500
    $n = [LTL]::LTL_Poll($buf, $buf.Length)
    if ($n -gt 0) {
        $payload = [Text.Encoding]::UTF8.GetString($buf, 0, $n)
        Write-Host "SPIKE OK — 수신: $($payload -replace [char]0x1F, ' | ' -replace [char]0x1E, ' || ')"
        $found = $true
        break
    }
}
[LTL]::LTL_Stop()
if (-not $found) { Write-Host "SPIKE FAILED — 15초 내 감지 실패"; exit 1 }
```

- [ ] **Step 2: 스파이크 실행**

Run: `powershell -ExecutionPolicy Bypass -File NativePlugins\LuciaToastListener\spike_test.ps1`
Expected: `SPIKE OK — 수신: Windows PowerShell | Lucia Spike - toast from powershell` (앱 이름은 환경에 따라 다를 수 있음)

exit 2(권한 거부)면: 출력된 안내대로 Windows 설정에서 알림 액세스를 허용하고 재실행. 허용 후에도 실패하면 **중단하고 사용자와 상의** (sparse MSIX 대안 검토).

- [ ] **Step 3: 스파이크 결과 기록 및 커밋**

`docs/superpowers/plans/2026-07-09-spike-results.md`에 실행 결과(성공/실패, 권한 상태, 출력)를 3~5줄로 기록.

```powershell
git add NativePlugins/LuciaToastListener/spike_test.ps1 docs/superpowers/plans/2026-07-09-spike-results.md
git commit -m "토스트 리스너 스파이크 검증 (무패키지 프로세스 동작 확인)"
```

---

### Task 3: DLL을 유니티 플러그인으로 배치

**Files:**
- Create: `Assets/Plugins/x86_64/LuciaToastListener.dll` (Task 1 빌드 산출물 복사)

- [ ] **Step 1: 복사**

```powershell
New-Item -ItemType Directory -Force Assets\Plugins\x86_64 | Out-Null
Copy-Item NativePlugins\LuciaToastListener\LuciaToastListener.dll Assets\Plugins\x86_64\
```

- [ ] **Step 2: 유니티 임포트 확인**

유니티 에디터를 열어(이미 열려 있으면 포커스) `Assets/Plugins/x86_64/LuciaToastListener.dll`이 임포트되고 `.meta`가 생성되는지 확인. Inspector에서 Platform settings가 `Editor` + `Standalone` / CPU `x86_64`인지 확인 (기본값이 대체로 맞음).

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Plugins
git commit -m "LuciaToastListener.dll 플러그인 배치"
```

---

### Task 4: KakaoPopupWatcher 구현

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Windows/KakaoPopupWatcher.cs`

- [ ] **Step 1: 클래스 작성** (전체 코드)

```csharp
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ProjectLucia.Windows
{
    /// <summary>
    /// 카카오톡 알림 팝업(클래스명 EVA_Window*)을 백그라운드 스레드에서 감시하고
    /// 화면에서 픽셀을 캡처해 큐에 쌓는 워처. Unity API를 일절 쓰지 않으므로
    /// 전 과정이 백그라운드 스레드에서 안전하다. 소비는 메인 스레드에서 TryDequeueCapture로.
    /// </summary>
    public class KakaoPopupWatcher
    {
        public struct Capture
        {
            public int Width;
            public int Height;
            public byte[] PixelsRgba; // bottom-up RGBA32 — Texture2D.LoadRawTextureData 규격
        }

        private Thread _thread;
        private volatile bool _running;
        private readonly ConcurrentQueue<Capture> _captures = new ConcurrentQueue<Capture>();
        private readonly Dictionary<IntPtr, DateTime> _processedPopups = new Dictionary<IntPtr, DateTime>();

        public bool TryDequeueCapture(out Capture capture) => _captures.TryDequeue(out capture);

        public void Start()
        {
            if (_running) return;
            _running = true;
            _thread = new Thread(WatchLoop)
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal // 기존 exe의 BelowNormal 우선순위와 동일한 의도
            };
            _thread.Start();
        }

        public void Stop()
        {
            _running = false;
            _thread = null; // IsBackground라 Join 없이 둬도 앱 종료를 막지 않음
        }

        private void WatchLoop()
        {
            while (_running)
            {
                try { ScanOnce(); }
                catch { /* 스캔 1회 실패는 무시하고 계속 (기존 exe와 동일 정책) */ }

                for (int i = 0; i < 10 && _running; i++) Thread.Sleep(100); // 1초 간격, 즉시 정지 가능
            }
        }

        private void ScanOnce()
        {
            // 오래된 창 기록 정리 (60초 경과)
            var now = DateTime.Now;
            var expired = new List<IntPtr>();
            foreach (var kvp in _processedPopups)
                if ((now - kvp.Value).TotalSeconds > 60) expired.Add(kvp.Key);
            foreach (var key in expired) _processedPopups.Remove(key);

            int screenW = GetSystemMetrics(SM_CXSCREEN);
            int screenH = GetSystemMetrics(SM_CYSCREEN);

            var candidates = new List<IntPtr>();
            EnumWindows((hwnd, lParam) =>
            {
                var classBuf = new StringBuilder(256);
                GetClassName(hwnd, classBuf, classBuf.Capacity);
                if (!classBuf.ToString().StartsWith("EVA_Window", StringComparison.Ordinal)) return true;

                var titleBuf = new StringBuilder(256);
                GetWindowText(hwnd, titleBuf, titleBuf.Capacity);
                if (titleBuf.ToString() == "카카오톡") return true; // 본체 창 제외

                candidates.Add(hwnd);
                return true;
            }, IntPtr.Zero);

            foreach (var hwnd in candidates)
            {
                if (!GetWindowRect(hwnd, out RECT r)) continue;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;

                // 팝업 크기 필터 (기존 exe와 동일)
                if (w <= 0 || w >= 600 || h <= 0 || h >= 400) continue;
                // 우측 하단 위치 필터 (기존 exe와 동일)
                if (r.Left <= screenW * 0.65 || r.Top <= screenH * 0.65) continue;

                // 동일 창 10초 내 재캡처 금지 (기존 exe와 동일)
                if (_processedPopups.TryGetValue(hwnd, out var last) && (now - last).TotalSeconds <= 10) continue;
                _processedPopups[hwnd] = now;

                CaptureAfterSettle(hwnd);
            }
        }

        /// <summary>
        /// 팝업이 슬라이드 애니메이션을 끝내고 안착할 때까지 기다린 뒤 캡처한다.
        /// Y좌표가 50ms 간격 2회 연속 그대로면 안착으로 판단, 최대 1.5초 대기 (기존 exe와 동일).
        /// </summary>
        private void CaptureAfterSettle(IntPtr hwnd)
        {
            if (!GetWindowRect(hwnd, out RECT rect)) return;
            int lastY = rect.Top;
            int stableCount = 0;

            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(50);
                if (!_running || !IsWindow(hwnd) || !GetWindowRect(hwnd, out rect)) return;

                if (Math.Abs(rect.Top - lastY) < 1)
                {
                    if (++stableCount >= 2) break;
                }
                else
                {
                    stableCount = 0;
                    lastY = rect.Top;
                }
            }

            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0) return;

            byte[] pixels = CaptureScreenRegion(rect.Left, rect.Top, width, height);
            if (pixels != null)
                _captures.Enqueue(new Capture { Width = width, Height = height, PixelsRgba = pixels });
        }

        /// <summary>화면 영역을 BitBlt로 떠서 bottom-up RGBA32 바이트 배열로 반환. 실패 시 null.</summary>
        private static byte[] CaptureScreenRegion(int x, int y, int width, int height)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return null;

            IntPtr memDc = IntPtr.Zero, dib = IntPtr.Zero, oldObj = IntPtr.Zero;
            try
            {
                memDc = CreateCompatibleDC(screenDc);
                if (memDc == IntPtr.Zero) return null;

                var bmi = new BITMAPINFOHEADER
                {
                    biSize = 40,
                    biWidth = width,
                    biHeight = height, // 양수 = bottom-up (Texture2D 원점과 일치)
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                };
                dib = CreateDIBSection(memDc, ref bmi, 0 /* DIB_RGB_COLORS */, out IntPtr bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || bits == IntPtr.Zero) return null;

                oldObj = SelectObject(memDc, dib);
                if (!BitBlt(memDc, 0, 0, width, height, screenDc, x, y, SRCCOPY)) return null;

                int byteCount = width * height * 4;
                var pixels = new byte[byteCount];
                Marshal.Copy(bits, pixels, 0, byteCount);

                // BGRA → RGBA 스위즐 + 알파 255 고정 (BitBlt는 알파를 0으로 남김)
                for (int i = 0; i < byteCount; i += 4)
                {
                    byte b = pixels[i];
                    pixels[i] = pixels[i + 2];
                    pixels[i + 2] = b;
                    pixels[i + 3] = 255;
                }
                return pixels;
            }
            finally
            {
                if (oldObj != IntPtr.Zero) SelectObject(memDc, oldObj);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        #region Win32

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const int SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage,
            out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height,
            IntPtr hdcSrc, int xSrc, int ySrc, int rop);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        #endregion
    }
}
```

- [ ] **Step 2: 컴파일 확인**

에디터 콘솔 또는 배치 컴파일(플랜 서두의 명령)로 `error CS` 0건 확인.

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/Windows/KakaoPopupWatcher.cs Assets/Scripts/ProjectLucia/Windows/KakaoPopupWatcher.cs.meta
git commit -m "카카오톡 팝업 감지를 유니티 내부 워처로 구현 (Win32 P/Invoke)"
```

---

### Task 5: WindowsToastWatcher 구현

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Windows/WindowsToastWatcher.cs`

- [ ] **Step 1: 클래스 작성** (전체 코드)

```csharp
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace ProjectLucia.Windows
{
    /// <summary>
    /// LuciaToastListener.dll(C++/WinRT)을 P/Invoke로 감싸 윈도우 토스트 알림을 폴링하는 워처.
    /// Poll은 메인 스레드에서 매 프레임 호출하되 내부 타이머로 1초에 한 번만 실제 폴링한다.
    /// </summary>
    public class WindowsToastWatcher
    {
        public struct Toast
        {
            public string AppName;
            public string Content;
        }

        private const string DllName = "LuciaToastListener";
        private const char RecordSeparator = '\x1E';
        private const char FieldSeparator = '\x1F';

        [DllImport(DllName)] private static extern void LTL_Start();
        [DllImport(DllName)] private static extern void LTL_Stop();
        [DllImport(DllName)] private static extern int LTL_GetStatus();
        [DllImport(DllName)] private static extern int LTL_Poll(byte[] buffer, int bufferSize);

        private readonly byte[] _buffer = new byte[65536];
        private bool _running;
        private bool _statusWarned;
        private float _pollTimer;

        public void Start()
        {
            if (_running) return;
            try
            {
                LTL_Start();
                _running = true;
                _statusWarned = false;
                _pollTimer = 0f;
            }
            catch (DllNotFoundException)
            {
                Debug.LogWarning("[WindowsToastWatcher] LuciaToastListener.dll을 찾을 수 없어 토스트 감지를 비활성화합니다.");
            }
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            try { LTL_Stop(); } catch { }
        }

        /// <summary>새 토스트를 results에 추가한다. 메인 스레드 Update에서 매 프레임 호출.</summary>
        public void Poll(float deltaTime, List<Toast> results)
        {
            if (!_running) return;

            _pollTimer += deltaTime;
            if (_pollTimer < 1f) return;
            _pollTimer = 0f;

            int status = LTL_GetStatus();
            if (status == 2)
            {
                if (!_statusWarned)
                {
                    Debug.LogWarning("[WindowsToastWatcher] 알림 접근 권한이 거부되었습니다. " +
                        "Windows 설정 > 개인 정보 및 보안 > 알림 > '알림에 액세스할 수 있는 앱'에서 허용해 주세요. " +
                        "(카카오톡 팝업 감지는 계속 동작합니다)");
                    _statusWarned = true;
                }
                return;
            }
            if (status == 3)
            {
                if (!_statusWarned)
                {
                    Debug.LogWarning("[WindowsToastWatcher] 토스트 리스너 초기화 실패 — 토스트 감지 비활성화. (카카오톡 팝업 감지는 계속 동작합니다)");
                    _statusWarned = true;
                }
                return;
            }
            if (status != 1) return; // 아직 시작 중

            int bytes = LTL_Poll(_buffer, _buffer.Length);
            if (bytes <= 0) return;

            string payload = Encoding.UTF8.GetString(_buffer, 0, bytes);
            foreach (string record in payload.Split(RecordSeparator))
            {
                int sep = record.IndexOf(FieldSeparator);
                if (sep < 0) continue;
                results.Add(new Toast
                {
                    AppName = record.Substring(0, sep),
                    Content = record.Substring(sep + 1)
                });
            }
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인**

에디터 콘솔 또는 배치 컴파일로 `error CS` 0건 확인.

- [ ] **Step 3: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/Windows/WindowsToastWatcher.cs Assets/Scripts/ProjectLucia/Windows/WindowsToastWatcher.cs.meta
git commit -m "윈도우 토스트 감지를 네이티브 플러그인 폴링 워처로 구현"
```

---

### Task 6: NotificationManager 재작성 + 호출부 갱신

**Files:**
- Rewrite: `Assets/Scripts/ProjectLucia/Windows/NotificationManager.cs` (전체 교체)
- Modify: `Assets/Scripts/ProjectLucia/GUI/DropdownManager.cs:669,673`

- [ ] **Step 1: NotificationManager.cs 전체 교체**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using ProjectLucia.Server;
using UnityEngine;

namespace ProjectLucia.Windows
{
    /// <summary>
    /// 카카오톡 팝업·윈도우 토스트 알림을 프로세스 내부 워처로 감시한다.
    /// (구버전의 외부 ProjectLucia_Toast.exe + UDP 방식을 대체 — 프로세스 기동/종료 지연 없음)
    /// </summary>
    public class NotificationManager : MonoBehaviour
    {
        [Header("Server Reference")]
        public ServerClient serverClient;

        private readonly KakaoPopupWatcher _kakaoWatcher = new KakaoPopupWatcher();
        private readonly WindowsToastWatcher _toastWatcher = new WindowsToastWatcher();
        private readonly List<WindowsToastWatcher.Toast> _toastResults = new List<WindowsToastWatcher.Toast>();

        private string _captureDir;
        private bool _watching;

        private void Awake()
        {
            _captureDir = Path.Combine(Application.persistentDataPath, "Captures");

            if (serverClient == null)
                serverClient = FindObjectOfType<ServerClient>();
        }

        public void StartWatchers()
        {
            if (_watching) return;
            _watching = true;

            if (!Directory.Exists(_captureDir)) Directory.CreateDirectory(_captureDir);

            _kakaoWatcher.Start();
            _toastWatcher.Start();
            Debug.Log("<color=cyan>[NotificationManager]</color> 알림 감시 시작 (내부 워처)");
        }

        public void StopWatchers()
        {
            if (!_watching) return;
            _watching = false;

            _kakaoWatcher.Stop();
            _toastWatcher.Stop();
            Debug.Log("<color=yellow>[NotificationManager]</color> 알림 감시 중지");
        }

        private void Update()
        {
            if (!_watching) return;

            while (_kakaoWatcher.TryDequeueCapture(out var capture))
                HandleKakaoCapture(capture);

            _toastResults.Clear();
            _toastWatcher.Poll(Time.unscaledDeltaTime, _toastResults);
            foreach (var toast in _toastResults)
            {
                Debug.Log($"<color=green>[일반 알림]</color> {toast.AppName}: {toast.Content}");
                if (serverClient != null)
                    serverClient.SendNotificationAlert(toast.AppName, toast.Content, null);
            }
        }

        private void HandleKakaoCapture(KakaoPopupWatcher.Capture capture)
        {
            try
            {
                var tex = new Texture2D(capture.Width, capture.Height, TextureFormat.RGBA32, false);
                tex.LoadRawTextureData(capture.PixelsRgba);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                Destroy(tex);

                string path = Path.Combine(_captureDir, $"Kakao_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
                File.WriteAllBytes(path, png);

                Debug.Log($"<color=yellow>[카톡 캡처 감지]</color> 경로: {path}");
                if (serverClient != null)
                    serverClient.SendNotificationAlert("카카오톡", "이미지 알림", path);
            }
            catch (Exception e)
            {
                Debug.LogError($"카톡 캡처 처리 실패: {e.Message}");
            }
        }

        private void OnDestroy() => StopWatchers();
        private void OnApplicationQuit() => StopWatchers();
    }
}
```

- [ ] **Step 2: DropdownManager 호출부 갱신** — `SetAlertNotification` 내부 (현재 669/673행)

변경 전:
```csharp
            if (value == 0)
            {
                _notificationManager.StopToastProcess();
            }
            else
            {
                _notificationManager.StartToastProcess();
            }
```
변경 후:
```csharp
            if (value == 0)
            {
                _notificationManager.StopWatchers();
            }
            else
            {
                _notificationManager.StartWatchers();
            }
```

- [ ] **Step 3: 컴파일 확인**

에디터 콘솔 또는 배치 컴파일로 `error CS` 0건 확인.

- [ ] **Step 4: 커밋**

```powershell
git add Assets/Scripts/ProjectLucia/Windows/NotificationManager.cs Assets/Scripts/ProjectLucia/GUI/DropdownManager.cs
git commit -m "NotificationManager를 내부 워처 방식으로 재작성 (외부 exe/UDP 제거)"
```

---

### Task 7: 구 exe 기반 코드 삭제

**Files:**
- Delete: `Assets/Scripts/ProjectLucia/Server/AlertModelDownloader.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Intro/IntroController.cs:28,165-167,179-180`
- Modify: `Assets/Scripts/ProjectLucia/Server/SettingController.cs:150,179,490-492`
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs:153-154`
- Modify: `Assets/Scripts/ProjectLucia/Status/SettingData.cs:227,234,331,370`

사전 확인 완료: `AlertModelDownloader`의 public static 헬퍼(`SafeDeleteFile`/`SafeComputeSHA1`)는 외부에서 사용되지 않음 (`WhisperManager`는 `AudioModelDownloader`의 동명 메서드 사용). 파일 통째 삭제 안전.

- [ ] **Step 1: IntroController.cs 수정**

28행 필드 삭제:
```csharp
        [SerializeField]private AlertModelDownloader alertModelDownloader;
```

165~167행 블록 삭제:
```csharp
            loadingText.text = "Alert 프로그램 파일을 확인하고 있습니다.";
            SettingData.IsExistedAlert = alertModelDownloader.IsExistedAlertFind();
            yield return new WaitForSeconds(0.5f);
```

179~180행(로딩 결과 판별 내부) 삭제:
```csharp
                if (!SettingData.IsExistedAlert)
                    resultText += "Alert 프로그램 ";
```

- [ ] **Step 2: SettingController.cs 수정**

150행 필드, 179행 할당 삭제:
```csharp
        private AlertModelDownloader _alertModelDownloader;
```
```csharp
            _alertModelDownloader = GameManager.Instance.AlertModelDownloader;
```

`OnTabEtc()` 내부 490~492행 삭제:
```csharp
            SettingData.IsExistedAlert = _alertModelDownloader.IsExistedAlertFind();
            _alertModelDownloader.AlertDownloadScreen.SetActive(!SettingData.IsExistedAlert);
            _alertModelDownloader.AlertDownloadStatus.SetActive(SettingData.IsExistedAlert);
```
(참고: 이 세 줄이 설정 > 기타 탭을 열 때마다 파일 존재 검사를 하던 코드 — 삭제로 탭 진입도 가벼워진다.)

- [ ] **Step 3: GameManager.cs 수정** — 153~154행 삭제:

```csharp
        [Tooltip("알림 프로그램")] [SerializeField] private AlertModelDownloader alertModelDownloader;
        public AlertModelDownloader AlertModelDownloader => alertModelDownloader;
```

- [ ] **Step 4: SettingData.cs 수정** — 4개 항목 삭제:

227행: `public static bool IsExistedAlert;`
234행: `public static string AlertModelPath;`
331행 (DownloadUrl 클래스 내부): `public static readonly string alertUrl = "https://github.com/MelissaJSM/ProjectLucia_Toast/releases/download/1.0.0/ProjectLucia_Toast.exe";`
370행 (DownloadSha1 클래스 내부): `public static readonly string alertSAH1 = "cf332a5ccfcd3574a162a4b16500e585188e1937";`

(주의: `SettingData.AlertNotification`(170행)과 `UISettingEnums.AlertNotificationEnums`는 알림 켜기/끄기 설정값이므로 **남긴다**.)

- [ ] **Step 5: AlertModelDownloader.cs 삭제**

```powershell
Remove-Item Assets\Scripts\ProjectLucia\Server\AlertModelDownloader.cs, Assets\Scripts\ProjectLucia\Server\AlertModelDownloader.cs.meta
```

- [ ] **Step 6: 잔여 참조 확인 + 컴파일 확인**

Run: Grep으로 `Assets\Scripts`에서 `AlertModelDownloader|IsExistedAlert|alertUrl|alertSAH1|AlertModelPath|StartToastProcess|StopToastProcess` 검색
Expected: 0건. 이후 에디터 콘솔 또는 배치 컴파일로 `error CS` 0건 확인.

- [ ] **Step 7: 커밋**

```powershell
git add -A Assets/Scripts
git commit -m "외부 알림 exe 관련 코드 삭제 (AlertModelDownloader 및 참조)"
```

---

### Task 8: 씬/에셋 정리(수동) + 종단 검증

씬(YAML) 직접 편집은 하지 않는다. 아래 에디터 수동 작업은 사용자(또는 에디터를 조작하는 세션)가 수행한다.

- [ ] **Step 1: 에디터 수동 정리 체크리스트** (사용자 안내)

1. **IntroScene**: `AlertModelDownloader` 컴포넌트가 붙어 있던 GameObject에서 "Missing Script" 컴포넌트 제거. `IntroController`의 인스펙터에서 사라진 `alertModelDownloader` 참조 슬롯은 필드 삭제로 자동 소멸.
2. **MainScene**: 동일하게 "Missing Script" 제거. 설정 > 기타 탭의 `AlertDownloadScreen`/`AlertDownloadStatus` UI GameObject 삭제 (Alert 다운로드 화면 — 더 이상 접근 코드 없음).
3. 두 씬 저장.

- [ ] **Step 2: 배포 exe 제거**

```powershell
if (Test-Path Assets\StreamingAssets\Alert) { Remove-Item -Recurse -Force Assets\StreamingAssets\Alert, Assets\StreamingAssets\Alert.meta }
```

- [ ] **Step 3: 종단 검증 (에디터 플레이 모드)**

1. 플레이 시작 → 설정에서 알림을 켬 → 콘솔에 `알림 감시 시작 (내부 워처)` 로그 확인.
2. 별도 PowerShell에서 테스트 토스트 발사 (Task 2 스크립트의 토스트 발사 부분만):
   ```powershell
   [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
   $xml = New-Object Windows.Data.Xml.Dom.XmlDocument
   $xml.LoadXml('<toast><visual><binding template="ToastGeneric"><text>E2E Test</text><text>hello lucia</text></binding></visual></toast>')
   [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe').Show((New-Object Windows.UI.Notifications.ToastNotification($xml)))
   ```
   Expected: 콘솔에 `[일반 알림] ...: E2E Test - hello lucia`. 권한 거부 경고가 뜨면 Windows 설정에서 Unity(에디터는 "Unity Editor")의 알림 액세스 허용 후 알림 토글 재시작.
3. 휴대폰으로 카카오톡 메시지 전송 → 콘솔에 `[카톡 캡처 감지]` + `persistentDataPath/Captures/Kakao_*.png` 생성 확인, 이미지가 팝업을 올바르게 담았는지 열어서 확인.
4. **회귀 핵심**: 설정 메뉴에서 알림 켬/끔을 5회 연타 → 멈춤 없음, 로그 중복 없음 확인. 설정 > 기타 탭 진입 시 멈춤 없음 확인.
5. 플레이 중지 → 에러 로그 없이 워처가 정지하는지 확인.

- [ ] **Step 4: 스탠드얼론 빌드 검증**

빌드 후 Step 3의 2~4를 반복. 빌드된 exe는 알림 액세스 권한 주체가 에디터와 다르므로 첫 실행 시 권한 허용이 다시 필요할 수 있음.

- [ ] **Step 5: 최종 커밋**

```powershell
git add -A
git commit -m "알림 감지 유니티 내재화 완료 (씬 정리 및 배포 exe 제거)"
```

메모리 파일(`notification_unity_integration_plan.md`)의 Status를 "구현 완료"로 갱신.
