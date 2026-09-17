// ──────────────────────────────────────────────────────────────────────────────
// Capture/DesktopCapture.cs
// GDI(BitBlt → GetDIBits)로 화면 영역을 32bpp로 찍는 정적 유틸. 모든 캡처 경로의 코어(CaptureRegionBgrx) 위에
// RGBA 변환·Texture2D 생성을 얹는다. SnippingOverlay(핫키 캡처)·DesktopObserver(리얼톡 관찰, 워커 스레드)·JarvisHost.Tools(스크린샷 도구)가
// 부르고, TransparentApp가 창이 놓인 모니터를 SetTargetMonitorRect로 알려 준다.
// EN: GDI screen capture (BitBlt/GetDIBits) with a raw BGRX core reused by the hotkey snipper (main thread, Texture2D)
//     and the RealTalk observer (worker thread, PixelSampler). Target monitor rect is set by TransparentApp.
// ──────────────────────────────────────────────────────────────────────────────
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
// ReSharper disable InconsistentNaming
// ReSharper disable IdentifierTypo

namespace OpenMascotAI.Capture
{
    /// <summary>
    /// Windows 환경에서 화면 캡처 기능을 제공하는 정적 클래스입니다.
    /// GDI32 및 User32 API를 사용하여 화면의 특정 영역이나 전체 화면을 캡처합니다.
    /// </summary>
    public static class DesktopCapture
    {
        #region Win32 Constants & Structures (Win32 상수 및 구조체)

        // ─────────────────────────────────────────
        // Win32 상수 / 구조체
        // ─────────────────────────────────────────
        private const int SRCCOPY = 0x00CC0020;   // BitBlt 래스터 연산: 원본 그대로 복사
        private const uint BI_RGB = 0;            // 비압축 DIB
        private const uint DIB_RGB_COLORS = 0;    // 팔레트 없이 실제 RGB 값
        private const int SM_CXSCREEN = 0;        // GetSystemMetrics: 주 모니터 가로
        private const int SM_CYSCREEN = 1;        // GetSystemMetrics: 주 모니터 세로

        /// <summary>Win32 BITMAPINFOHEADER — GetDIBits에 원하는 포맷(32bpp, bottom-up)을 알려 주는 헤더.</summary>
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

        /// <summary>Win32 BITMAPINFO — 헤더 + 색 테이블 1칸(32bpp에선 쓰지 않지만 구조체 크기를 맞춘다).</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public int bmiColors; // 32bpp RGB에서는 팔레트 안 씀
        }

        #endregion

        #region Win32 P/Invoke Declarations (Win32 API 선언)

        // ─────────────────────────────────────────
        // Win32 P/Invoke
        // ─────────────────────────────────────────
        /// <summary>화면 DC(hWnd = 0이면 데스크톱 전체, 가상 데스크톱 좌표).</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        /// <summary>GetDC로 얻은 DC 반환.</summary>
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        /// <summary>시스템 메트릭(SM_CXSCREEN/SM_CYSCREEN = 주 모니터 해상도).</summary>
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        /// <summary>화면 DC와 호환되는 메모리 DC.</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        /// <summary>메모리 DC 삭제.</summary>
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        /// <summary>화면 포맷의 비트맵(BitBlt 대상).</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        /// <summary>DC에 GDI 객체를 선택하고 이전 객체를 돌려준다(끝나면 되돌려 놓아야 한다).</summary>
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

        /// <summary>GDI 객체(비트맵) 삭제.</summary>
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>화면 DC의 사각 영역을 메모리 DC로 복사.</summary>
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool BitBlt(
            IntPtr hdcDest,
            int nXDest,
            int nYDest,
            int nWidth,
            int nHeight,
            IntPtr hdcSrc,
            int nXSrc,
            int nYSrc,
            int dwRop);

        /// <summary>비트맵 픽셀을 지정 포맷(BITMAPINFO)으로 바이트 배열에 복사. 반환은 복사한 스캔라인 수(0 = 실패).</summary>
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int GetDIBits(
            IntPtr hdc,
            IntPtr hbmp,
            uint uStartScan,
            uint cScanLines,
            byte[] lpvBits,
            ref BITMAPINFO lpbi,
            uint uUsage);

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 주 모니터의 가로 해상도를 반환합니다.
        /// </summary>
        public static int PrimaryWidth => GetSystemMetrics(SM_CXSCREEN);

        /// <summary>
        /// 주 모니터의 세로 해상도를 반환합니다.
        /// </summary>
        public static int PrimaryHeight => GetSystemMetrics(SM_CYSCREEN);

        #endregion

        #region Target Monitor (대상 모니터)

        /// <summary>대상 모니터의 가상 데스크톱 rect — 불변 객체라 참조 교체가 원자적(백그라운드 캡처 스레드 안전).</summary>
        private sealed class MonitorRect
        {
            /// <summary>가상 데스크톱 좌표의 왼쪽/위 원점과 크기(px).</summary>
            public readonly int Left, Top, Width, Height;
            /// <summary>값 객체 생성(이후 불변).</summary>
            public MonitorRect(int left, int top, int width, int height)
            {
                Left = left; Top = top; Width = width; Height = height;
            }
        }

        private static volatile MonitorRect s_targetMonitor;   // null = 미지정(주 모니터). 참조 교체만 하므로 스레드 안전

        /// <summary>
        /// 전체 화면 캡처의 대상 모니터를 지정한다(가상 데스크톱 좌표) — 창 이동 완료 후
        /// TransparentApp가 호출. 미지정(기본)이면 종전대로 주 모니터를 캡처한다.
        /// </summary>
        public static void SetTargetMonitorRect(int left, int top, int width, int height)
        {
            s_targetMonitor = width > 0 && height > 0 ? new MonitorRect(left, top, width, height) : null;
        }

        /// <summary>현재 대상 모니터 rect 스냅숏(가상 데스크톱 좌표). 미지정이면 false(주 모니터).</summary>
        public static bool TryGetTargetMonitorRect(out int left, out int top, out int width, out int height)
        {
            var mon = s_targetMonitor;
            if (mon == null) { left = 0; top = 0; width = 0; height = 0; return false; }
            left = mon.Left; top = mon.Top; width = mon.Width; height = mon.Height;
            return true;
        }

        #endregion

        #region Public API (공개 메서드)

        // ─────────────────────────────────────────
        // 공개 API
        // ─────────────────────────────────────────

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

        /// <summary>
        /// 화면의 특정 영역을 캡처하여 Texture2D로 반환합니다.
        /// </summary>
        public static Texture2D CaptureRegion(int screenX, int screenY, int width, int height)
        {
            byte[] rgba = CaptureRegionRaw(screenX, screenY, width, height);
            if (rgba == null) return null;

            // Texture2D 생성 및 데이터 로드 (메인 스레드에서만 호출 가능)
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.LoadRawTextureData(rgba);
            tex.Apply();

            return tex;
        }

        /// <summary>
        /// 화면의 특정 영역을 캡처하여 Raw Byte Array (RGBA)로 반환합니다.
        /// (메인 스레드가 아닌 곳에서도 호출 가능)
        /// 행 순서는 GDI bottom-up 그대로(row 0 = 아래쪽) — Unity 텍스처 원시 데이터 규약과 같아 LoadRawTextureData에 바로 넣으면 화면과 같은 방향이 된다.
        /// </summary>
        public static byte[] CaptureRegionRaw(int screenX, int screenY, int width, int height)
        {
            byte[] bgrx = null;
            if (!CaptureRegionBgrx(screenX, screenY, width, height, ref bgrx, out _)) return null;

            // BGRX → RGBA 채널 변환(행 순서 유지)
            int n = width * height;
            byte[] rgba = new byte[n * 4];
            for (int i = 0; i < n; i++)
            {
                int o = i * 4;
                rgba[o + 0] = bgrx[o + 2]; // R
                rgba[o + 1] = bgrx[o + 1]; // G
                rgba[o + 2] = bgrx[o + 0]; // B
                rgba[o + 3] = 255;         // A
            }
            return rgba;
        }

        /// <summary>
        /// 화면의 특정 영역을 GDI(BitBlt→GetDIBits)로 32bpp BGRX(bottom-up, stride = width*4) 버퍼에 캡처합니다 — 모든 캡처 경로의 공통 코어.
        /// (메인 스레드가 아닌 곳에서도 호출 가능 — DesktopObserver 관찰 경로가 워커에서 캡처 디스플레이 영역으로 부른다)
        /// <paramref name="buffer"/>는 충분히 크면 그대로 재사용하고, null이거나 작으면 새로 할당한다(<paramref name="reallocated"/>).
        /// 변환·복사는 하지 않는다 — 저해상 샘플링은 PixelSampler가 맡는다.
        /// </summary>
        /// <returns>성공 여부(실패 시 buffer 내용은 정의되지 않음)</returns>
        public static bool CaptureRegionBgrx(int screenX, int screenY, int width, int height, ref byte[] buffer, out bool reallocated)
        {
            reallocated = false;
            if (width <= 0 || height <= 0)
            {
                DebugLog.Verbose($"CaptureRegion: 유효하지 않은 크기입니다 ({width}x{height})");
                return false;
            }

            IntPtr hScreenDC = IntPtr.Zero;
            IntPtr hMemDC = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr hOld = IntPtr.Zero;

            try
            {
                // 화면 DC 가져오기
                hScreenDC = GetDC(IntPtr.Zero);
                if (hScreenDC == IntPtr.Zero)
                {
                    DebugLog.Verbose("CaptureRegion: GetDC 실패");
                    return false;
                }

                // 호환 DC 생성
                hMemDC = CreateCompatibleDC(hScreenDC);
                if (hMemDC == IntPtr.Zero)
                {
                    DebugLog.Verbose("CaptureRegion: CreateCompatibleDC 실패");
                    return false;
                }

                // 호환 비트맵 생성
                hBitmap = CreateCompatibleBitmap(hScreenDC, width, height);
                if (hBitmap == IntPtr.Zero)
                {
                    DebugLog.Verbose("CaptureRegion: CreateCompatibleBitmap 실패");
                    return false;
                }

                // 비트맵 선택
                hOld = SelectObject(hMemDC, hBitmap);
                if (hOld == IntPtr.Zero)
                {
                    DebugLog.Verbose("CaptureRegion: SelectObject 실패");
                    return false;
                }

                // 화면 → 메모리 비트맵 복사 (BitBlt)
                if (!BitBlt(hMemDC, 0, 0, width, height, hScreenDC, screenX, screenY, SRCCOPY))
                {
                    DebugLog.Verbose("CaptureRegion: BitBlt 실패");
                    return false;
                }

                // 32bpp BGRX DIB 설정 (※ 여기서 높이는 "양수" = bottom-up 방식)
                BITMAPINFO bmi = new BITMAPINFO();
                bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = width;
                bmi.bmiHeader.biHeight = height; // ★ 양수 사용 (Bottom-Up)
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = (int)BI_RGB;
                bmi.bmiHeader.biSizeImage = width * height * 4;

                int needed = width * height * 4;
                if (buffer == null || buffer.Length < needed)
                {
                    buffer = new byte[needed];
                    reallocated = true;
                }

                // 비트맵 데이터 가져오기 (32bpp라 행 패딩 없음: stride = width*4)
                int scanLines = GetDIBits(
                    hScreenDC,
                    hBitmap,
                    0,
                    (uint)height,
                    buffer,
                    ref bmi,
                    DIB_RGB_COLORS);

                if (scanLines == 0)
                {
                    DebugLog.Verbose("CaptureRegion: GetDIBits 실패");
                    return false;
                }

                return true;
            }
            finally
            {
                // 리소스 해제
                if (hOld != IntPtr.Zero && hMemDC != IntPtr.Zero) SelectObject(hMemDC, hOld);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                if (hMemDC != IntPtr.Zero) DeleteDC(hMemDC);
                if (hScreenDC != IntPtr.Zero) ReleaseDC(IntPtr.Zero, hScreenDC);
            }
        }

        #endregion
    }
}
#endif