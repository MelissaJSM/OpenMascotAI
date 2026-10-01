// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/DownloadFailure.cs
// 다운로드·업데이트 실패 사유(네트워크·멈춤·쓰기 권한·디스크 공간·무결성)의 분류와 파일 쓰기 예외의 사유 판정 — 순수.
// Server/Downloads/FileDownloadService·Intro/UpdateChecker가 실패에 사유를 붙이고, IntroFlowModel.FailureText가 사유별 문구를 고른다(A8 #17).
// EN: Download/update failure reasons and a pure classifier for file-write exceptions, so the intro can say "no write
//     permission" or "disk full" instead of always blaming the network.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>다운로드·업데이트 실패 사유 — 인트로 실패 화면 문구를 고르는 기준.</summary>
    public enum DownloadFailureKind
    {
        /// <summary>실패 아님(또는 취소).</summary>
        None,
        /// <summary>연결·HTTP 실패.</summary>
        Network,
        /// <summary>받은 바이트가 일정 시간 늘지 않아 끊었다.</summary>
        Stalled,
        /// <summary>저장할 폴더에 쓸 수 없다(권한·잠김·경로).</summary>
        WriteDenied,
        /// <summary>디스크 공간 부족.</summary>
        DiskFull,
        /// <summary>내려받은 파일이 기대와 다르다(해시·크기·zip 내용).</summary>
        Integrity,
        /// <summary>그 밖의 실패(적용기 기동 실패 등).</summary>
        Other,
    }

    /// <summary>파일 쓰기 예외 → 실패 사유(순수).</summary>
    public static class DownloadFailures
    {
        /// <summary>HRESULT가 디스크 가득 참인가 — ERROR_HANDLE_DISK_FULL(39)·ERROR_DISK_FULL(112), HRESULT_FROM_WIN32 꼴(0x8007xxxx).</summary>
        public static bool IsDiskFull(int hresult)
        {
            int code = hresult & 0xFFFF;
            bool win32 = (hresult & unchecked((int)0xFFFF0000)) == unchecked((int)0x80070000) || hresult == code;
            return win32 && (code == 39 || code == 112);
        }

        /// <summary>
        /// 파일·폴더 쓰기 중 난 예외의 사유. 접근 거부·보안 예외 → WriteDenied, 디스크 가득 IOException → DiskFull,
        /// 그 밖의 IOException(공유 위반·경로 없음·경로 너무 김) → WriteDenied, 나머지(null 포함) → Other. AggregateException·내부 예외는 풀어서 본다.
        /// </summary>
        public static DownloadFailureKind Classify(Exception e)
        {
            while (e is AggregateException ae && ae.InnerException != null) e = ae.InnerException;
            switch (e)
            {
                case null: return DownloadFailureKind.Other;
                case UnauthorizedAccessException _: return DownloadFailureKind.WriteDenied;
                case System.Security.SecurityException _: return DownloadFailureKind.WriteDenied;
                case IOException io: return IsDiskFull(io.HResult) ? DownloadFailureKind.DiskFull : DownloadFailureKind.WriteDenied;
                default: return e.InnerException != null ? Classify(e.InnerException) : DownloadFailureKind.Other;
            }
        }
    }
}
