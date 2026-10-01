// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/DirectoryProbe.cs
// 폴더에 실제로 쓸 수 있는지 확인 — 없으면 만들고 시험 파일을 썼다 지운다. 실패하면 사유(쓰기 권한·디스크 공간)를 돌려준다.
// IntroFlowController(앱 폴더 쓰기 가능 여부·VAD 저장 위치)·AudioModelDownloader·FileDownloadService가 쓴다(D36·A8 #17).
// EN: Checks a folder is actually writable (create if missing, write and delete a probe file) and reports why not
//     (permission / disk full). Used to choose the VAD location and to warn when the app folder is read-only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;

namespace OpenMascotAI.Intro
{
    /// <summary>폴더 쓰기 가능 확인(파일 I/O). 읽기 전용 특성이나 ACL만 보는 것보다 실제로 써 보는 쪽이 Program Files·동기화 폴더에서 정확하다.</summary>
    public static class DirectoryProbe
    {
        /// <summary>시험 파일 이름 앞부분 — 뒤에 무작위 꼬리를 붙여 다른 프로세스와 겹치지 않게 한다.</summary>
        const string ProbePrefix = ".omai-write-probe-";

        /// <summary>dir에 쓸 수 있으면 true(없으면 만든다). 못 쓰면 false와 사유(WriteDenied·DiskFull·Other). 빈 경로는 false·WriteDenied.</summary>
        public static bool CanWrite(string dir, out DownloadFailureKind kind)
        {
            kind = DownloadFailureKind.WriteDenied;
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string probe = null;
            try
            {
                Directory.CreateDirectory(dir);
                probe = Path.Combine(dir, ProbePrefix + Guid.NewGuid().ToString("N"));
                File.WriteAllBytes(probe, new byte[] { 0 });
                kind = DownloadFailureKind.None;
                return true;
            }
            catch (Exception e)
            {
                kind = DownloadFailures.Classify(e);
                return false;
            }
            finally
            {
                if (probe != null)
                {
                    try { if (File.Exists(probe)) File.Delete(probe); } catch (Exception) { /* 시험 파일 정리 실패는 무시 */ }
                }
            }
        }
    }
}
