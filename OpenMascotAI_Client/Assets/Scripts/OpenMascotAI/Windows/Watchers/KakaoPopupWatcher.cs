// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/KakaoPopupWatcher.cs
// 카카오톡 알림 팝업 감시 워처 — 백그라운드 스레드가 1초마다 EVA_Window* 창을 열거해 우측 하단의 새 팝업만 BitBlt로 떠서
// 큐에 쌓는다. NotificationManager가 Start/Stop하고 메인 스레드 Update에서 TryDequeueCapture로 꺼내 PNG 저장·서버 전송한다.
// 새 창 판정은 PopupPresenceTracker(순수). Unity API를 쓰지 않아 전 과정이 워커 스레드에서 안전하다.
// EN: Background watcher for KakaoTalk popup windows (class EVA_Window*): enumerates once a second, captures
//     newly appeared bottom-right popups with GDI BitBlt and queues RGBA pixels. Driven by NotificationManager;
//     newness is decided by PopupPresenceTracker. No Unity API, so the whole loop runs off the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using OpenMascotAI.Notifications;

namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>
    /// 카카오톡 알림 팝업(클래스명 EVA_Window*)을 백그라운드 스레드에서 감시하고
    /// 화면에서 픽셀을 캡처해 큐에 쌓는 워처. Unity API를 일절 쓰지 않으므로
    /// 전 과정이 백그라운드 스레드에서 안전하다. 소비는 메인 스레드에서 TryDequeueCapture로.
    /// 보이는 창만 대상으로 하며, 이전 스캔에 없다가 새로 나타난 창만 캡처한다 —
    /// 카카오톡이 숨겨둔 채 유지하는 창이나 우측 하단에 상주하는 창을 반복 캡처하지 않기 위함.
    /// </summary>
    public class KakaoPopupWatcher
    {
        /// <summary>팝업 하나의 캡처 결과 — 메인 스레드가 Texture2D로 올려 PNG로 저장한다.</summary>
        public struct Capture
        {
            /// <summary>픽셀 너비.</summary>
            public int Width;
            /// <summary>픽셀 높이.</summary>
            public int Height;
            public byte[] PixelsRgba; // bottom-up RGBA32 — Texture2D.LoadRawTextureData 규격
        }

        private Thread _thread;
        private volatile bool _running;   // 워치 스레드 정지 신호(volatile — 다른 스레드가 쓴다)
        private readonly ConcurrentQueue<Capture> _captures = new ConcurrentQueue<Capture>();
        private PopupPresenceTracker _tracker;   // 이전 스캔 대비 새 창 판정(워치 스레드 전용)

        /// <summary>쌓인 캡처를 하나 꺼낸다. 메인 스레드에서 매 프레임 비운다.</summary>
        public bool TryDequeueCapture(out Capture capture) => _captures.TryDequeue(out capture);

        /// <summary>워치 스레드 시작(이미 돌고 있으면 무시). 기준선 트래커를 새로 만들어 이전 실행의 상태를 물려받지 않는다.</summary>
        public void Start()
        {
            if (_running) return;
            _running = true;
            _tracker = new PopupPresenceTracker(); // 재시작 시 기준선 재설정 (이전 스레드와 상태 공유 금지)
            _thread = new Thread(WatchLoop)
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal // 기존 exe의 BelowNormal 우선순위와 동일한 의도
            };
            _thread.Start();
        }

        /// <summary>정지 신호만 세운다 — 스레드는 최대 100ms 안에 루프를 빠져나온다(Join하지 않음).</summary>
        public void Stop()
        {
            _running = false;
            _thread = null; // IsBackground라 Join 없이 둬도 앱 종료를 막지 않음
        }

        /// <summary>워치 스레드 본체 — 1초마다 ScanOnce. 100ms 단위로 쪼개 자서 Stop에 빠르게 반응한다.</summary>
        private void WatchLoop()
        {
            while (_running)
            {
                try { ScanOnce(); }
                catch { /* 스캔 1회 실패는 무시하고 계속 (기존 exe와 동일 정책) */ }

                for (int i = 0; i < 10 && _running; i++) Thread.Sleep(100); // 1초 간격, 즉시 정지 가능
            }
        }

        /// <summary>스캔 1회 — 보이는 EVA_Window* 창 중 크기·우측 하단 위치 필터를 통과한 것을 트래커에 넘기고, 새로 나타난 창만 캡처한다.</summary>
        private void ScanOnce()
        {
            int screenW = GetSystemMetrics(SM_CXSCREEN);
            int screenH = GetSystemMetrics(SM_CYSCREEN);

            // IL2CPP는 네이티브로 넘기는 델리게이트가 [MonoPInvokeCallback] static 메서드여야 하므로
            // 수집 리스트는 GCHandle로 lParam에 실어 보낸다.
            var candidates = new List<IntPtr>();
            var handle = GCHandle.Alloc(candidates);
            try
            {
                EnumWindows(EnumWindowsCallback, GCHandle.ToIntPtr(handle));
            }
            finally
            {
                handle.Free();
            }

            // 크기·위치 필터까지 통과한 "지금 팝업으로 보이는" 창 집합
            var matching = new List<IntPtr>();
            foreach (var hwnd in candidates)
            {
                if (!GetWindowRect(hwnd, out RECT r)) continue;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;

                // 팝업 크기 필터 (기존 exe와 동일)
                if (w <= 0 || w >= 600 || h <= 0 || h >= 400) continue;
                // 우측 하단 위치 필터 (기존 exe와 동일)
                if (r.Left <= screenW * 0.65 || r.Top <= screenH * 0.65) continue;

                matching.Add(hwnd);
            }

            // 이전 스캔에 없다가 새로 나타난 창만 캡처.
            // 워처 시작 후 첫 스캔은 기준선으로만 쓰여 이미 떠 있던 상주 창은 캡처하지 않는다.
            foreach (var hwnd in _tracker.Update(matching))
                CaptureAfterSettle(hwnd);
        }

        // EnumWindowsCallback은 static(MonoPInvokeCallback 요구)이고 백그라운드 워치 스레드에서만 불리지만,
        // 인스턴스에 묶을 수 없어 [ThreadStatic]으로 스레드당 1개씩 재사용한다 — 스캔 1회(창 여러 개)마다
        // StringBuilder를 새로 만들지 않는다(A10, 2026-09-17).
        [ThreadStatic] private static StringBuilder t_classBuf;
        [ThreadStatic] private static StringBuilder t_titleBuf;

        /// <summary>EnumWindows 콜백 — 보이는 EVA_Window* 창(본체 창 제외)을 lParam의 GCHandle이 가리키는 목록에 모은다. 워치 스레드에서만 불린다.</summary>
        [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
        private static bool EnumWindowsCallback(IntPtr hwnd, IntPtr lParam)
        {
            // 카카오톡은 닫힌 채팅창·지나간 팝업 창을 파괴하지 않고 숨겨서 유지하므로,
            // 보이지 않는 창은 후보에서 제외해야 한다 (숨은 창도 GetWindowRect는 유효 좌표를 반환함)
            if (!IsWindowVisible(hwnd)) return true;

            var classBuf = t_classBuf ??= new StringBuilder(256);
            classBuf.Clear();
            GetClassName(hwnd, classBuf, classBuf.Capacity);
            // ToString() 없이 StringBuilder를 직접 스캔한다 — 창마다(대부분 매칭 실패) 문자열을 새로 할당하지 않는다(리뷰 M8).
            if (!StartsWithOrdinal(classBuf, "EVA_Window")) return true;

            var titleBuf = t_titleBuf ??= new StringBuilder(256);
            titleBuf.Clear();
            GetWindowText(hwnd, titleBuf, titleBuf.Capacity);
            if (EqualsOrdinal(titleBuf, "카카오톡")) return true; // loc-ignore 본체 창 제목 매칭 — 본체 창 제외

            ((List<IntPtr>)GCHandle.FromIntPtr(lParam).Target).Add(hwnd);
            return true;
        }

        /// <summary>StringBuilder가 고정 문자열로 시작하는지 ToString() 없이 확인한다(Ordinal).</summary>
        private static bool StartsWithOrdinal(StringBuilder sb, string prefix)
        {
            if (sb.Length < prefix.Length) return false;
            for (int i = 0; i < prefix.Length; i++)
                if (sb[i] != prefix[i]) return false;
            return true;
        }

        /// <summary>StringBuilder가 고정 문자열과 같은지 ToString() 없이 확인한다(Ordinal).</summary>
        private static bool EqualsOrdinal(StringBuilder sb, string other)
        {
            if (sb.Length != other.Length) return false;
            for (int i = 0; i < other.Length; i++)
                if (sb[i] != other[i]) return false;
            return true;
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
        // 자체 P/Invoke를 둔다 — Native.Win32와 일부 겹치지만 워치 스레드 전용 GDI 캡처(DC·DIB·BitBlt)까지 한 파일에 모아 둔다(ForegroundProbe와 같은 방식).

        private const int SM_CXSCREEN = 0;        // GetSystemMetrics — 주 모니터 너비(우측 하단 판정 기준)
        private const int SM_CYSCREEN = 1;        // GetSystemMetrics — 주 모니터 높이
        private const int SRCCOPY = 0x00CC0020;   // BitBlt 래스터 연산 — 원본 그대로 복사

        /// <summary>Win32 RECT(좌상단 원점).</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        /// <summary>CreateDIBSection에 넘기는 비트맵 헤더 — 32bpp BI_RGB, 양수 높이(bottom-up).</summary>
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

        /// <summary>EnumWindows 콜백 서명 — IL2CPP에서는 정적 메서드 + [AOT.MonoPInvokeCallback]만 넘길 수 있다.</summary>
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        /// <summary>최상위 창 전부 열거 — 팝업 후보 수집.</summary>
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        /// <summary>창 클래스명 — "EVA_Window" 접두 판정.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        /// <summary>창 제목 — 카카오톡 본체 창 제외 판정.</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        /// <summary>창 화면 rect — 크기·위치 필터와 캡처 영역.</summary>
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        /// <summary>핸들이 아직 유효한가 — 안착 대기 중 팝업이 사라졌는지.</summary>
        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        /// <summary>창이 보이는가 — 카카오톡이 숨겨 둔 창 제외.</summary>
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        /// <summary>주 모니터 크기(SM_CXSCREEN/SM_CYSCREEN) — 우측 하단 판정.</summary>
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        /// <summary>화면 DC(hWnd Zero) — BitBlt 원본.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        /// <summary>화면 DC 반환.</summary>
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        /// <summary>화면 DC와 호환되는 메모리 DC — DIB를 선택해 그린다.</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        /// <summary>픽셀 버퍼(ppvBits)에 직접 접근 가능한 비트맵 — 캡처 결과를 Marshal.Copy로 읽는다.</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage,
            out IntPtr ppvBits, IntPtr hSection, uint offset);

        /// <summary>DC에 비트맵 선택(이전 객체 반환 — 끝나면 되돌려야 한다).</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        /// <summary>화면 영역을 메모리 DC로 복사(SRCCOPY).</summary>
        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int width, int height,
            IntPtr hdcSrc, int xSrc, int ySrc, int rop);

        /// <summary>DIB 해제.</summary>
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>메모리 DC 해제.</summary>
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        #endregion
    }
}
