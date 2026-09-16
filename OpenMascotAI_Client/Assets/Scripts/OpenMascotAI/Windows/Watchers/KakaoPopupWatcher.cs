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
        public struct Capture
        {
            public int Width;
            public int Height;
            public byte[] PixelsRgba; // bottom-up RGBA32 — Texture2D.LoadRawTextureData 규격
        }

        private Thread _thread;
        private volatile bool _running;
        private readonly ConcurrentQueue<Capture> _captures = new ConcurrentQueue<Capture>();
        private PopupPresenceTracker _tracker;

        public bool TryDequeueCapture(out Capture capture) => _captures.TryDequeue(out capture);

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
        private static extern bool IsWindowVisible(IntPtr hWnd);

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
