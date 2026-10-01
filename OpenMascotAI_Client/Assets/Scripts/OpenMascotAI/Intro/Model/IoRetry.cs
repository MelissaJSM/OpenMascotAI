// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/IoRetry.cs
// 파일·폴더 작업의 짧은 재시도 — 권한·공유 위반(UnauthorizedAccessException, IOException HRESULT 0x80070005·0x80070020)만
// 0.2·0.5·1·2초 간격으로 다시 해 본다. 백신·검색 색인이 갓 만든 파일을 잠깐 잡아 폴더 이동·이름 변경이 거부되는 경우를 넘긴다.
// UpdateApplier(업데이트 적용 모드의 _Data 스왑·정리·롤백)가 쓴다. 대기 함수는 주입(테스트는 기다리지 않는다).
// EN: Short retry for file/folder operations — only permission and sharing violations are retried, with a 0.2/0.5/1/2 s
//     backoff, to ride out antivirus or indexer handles on freshly written files. Used by UpdateApplier; wait is injected.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Threading;

namespace OpenMascotAI.Intro
{
    /// <summary>
    /// 일시적인 잠금만 짧게 다시 해 보는 재시도(서버 D3에서 고친 것과 같은 유형 — EditMode 전체 실행 중 UpdateApplierTests가 %TEMP% 폴더
    /// 이동에서 간헐적으로 "Access denied"로 실패했고, 실제 업데이트 적용도 같은 이동을 한다). 파일 없음·디스크 부족 같은 진짜 실패는
    /// 기다려도 소용없으므로 바로 던진다. 백오프를 다 써도 실패하면 마지막 예외를 그대로 던진다(호출부의 롤백·로그가 평소대로 돈다).
    /// </summary>
    public static class IoRetry
    {
        /// <summary>재시도 사이 대기 — 합쳐 약 3.7초.</summary>
        public static readonly TimeSpan[] Backoff =
        {
            TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2),
        };

        const int HResultAccessDenied = unchecked((int)0x80070005);       // E_ACCESSDENIED (ERROR_ACCESS_DENIED)
        const int HResultSharingViolation = unchecked((int)0x80070020);   // ERROR_SHARING_VIOLATION

        /// <summary>다시 해 볼 만한 실패인가 — 접근 거부(UnauthorizedAccessException·HRESULT 0x80070005)와 공유 위반(0x80070020)만.</summary>
        public static bool IsTransient(Exception e)
        {
            if (e is UnauthorizedAccessException) return true;
            if (e is FileNotFoundException || e is DirectoryNotFoundException) return false;
            return e is IOException && (e.HResult == HResultAccessDenied || e.HResult == HResultSharingViolation);
        }

        /// <summary>
        /// op를 실행하고, 일시적 실패면 Backoff 간격으로 다시 한다(wait이 null이면 Thread.Sleep). 재시도할 때마다 log에 한 줄(what 포함).
        /// 일시적이지 않은 실패와 마지막 실패는 그대로 던진다.
        /// </summary>
        public static void Run(Action op, Action<TimeSpan> wait = null, Action<string> log = null, string what = null)
        {
            if (op == null) return;
            wait = wait ?? (t => Thread.Sleep(t));
            for (int attempt = 0; ; attempt++)
            {
                try { op(); return; }
                catch (Exception e) when (attempt < Backoff.Length && IsTransient(e))
                {
                    log?.Invoke($"retry {attempt + 1}/{Backoff.Length} after {Backoff[attempt].TotalMilliseconds:0}ms ({what ?? "io"}): {e.Message}");
                    wait(Backoff[attempt]);
                }
            }
        }
    }
}
