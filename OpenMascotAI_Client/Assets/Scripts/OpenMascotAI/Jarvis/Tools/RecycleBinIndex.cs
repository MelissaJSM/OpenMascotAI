// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/RecycleBinIndex.cs
// 휴지통 $I 메타 파일 파서와 복원기 — 도구가 아니라 FileTools의 휴지통 삭제(recycle)가 등록하는 되돌리기(WithUndo)에서 부른다.
// Shell COM 동사 대신 $I/$R 파일 쌍을 직접 옮기고, 현재 사용자 SID 조회(WindowsIdentity)를 피해 순수 어셈블리에 머문다.
// EN: Parses Explorer's $I recycle-bin metadata (original path + delete time) and restores the matching $R item.
//     Used by FileTools' undo for "recycle" operations; scans every readable SID folder instead of resolving the SID.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.IO;
using System.Text;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 휴지통 복원 — Explorer가 `$Recycle.Bin\<SID>\` 아래에 두는 `$I…`(메타: 원래 경로)·`$R…`(본체) 쌍을 직접 다룬다.
    /// Shell COM 동사("복원"/"Restore")는 로캘마다 이름이 달라 PowerShell 왕복까지 필요하므로 쓰지 않는다.
    /// $I 형식: [0..8) 버전(1=Vista~8.1, 2=Win10+), [8..16) 크기, [16..24) 삭제 FILETIME,
    /// 버전 1: [24..544) 고정 260자 UTF-16 경로(널 종료) / 버전 2: [24..28) 글자 수(널 포함) + UTF-16 경로.
    /// </summary>
    public static class RecycleBinIndex
    {
        /// <summary>$I 파일 바이트에서 원래 경로만 꺼낸다(삭제 시각 불필요한 호출·테스트용).</summary>
        public static bool TryParse(byte[] data, out string originalPath) => TryParse(data, out originalPath, out _);

        /// <summary>$I 파일 바이트를 버전 1·2 형식(클래스 요약 참고)으로 해석한다. 길이가 모자라거나 모르는 버전·빈 경로면 false.</summary>
        /// <param name="deletedAt">삭제 시각(FILETIME 원값) — 같은 경로로 여러 번 지웠을 때 가장 최근 것을 고르는 기준.</param>
        public static bool TryParse(byte[] data, out string originalPath, out long deletedAt)
        {
            originalPath = null; deletedAt = 0;
            if (data == null || data.Length < 24) return false;
            long version = BitConverter.ToInt64(data, 0);
            deletedAt = BitConverter.ToInt64(data, 16);
            string path;
            if (version == 1)
            {
                if (data.Length < 24 + 520) return false;
                path = Encoding.Unicode.GetString(data, 24, 520);
                int z = path.IndexOf('\0');
                if (z >= 0) path = path.Substring(0, z);
            }
            else if (version == 2)
            {
                if (data.Length < 28) return false;
                int chars = BitConverter.ToInt32(data, 24);
                if (chars <= 0 || chars > 32768 || data.Length < 28 + chars * 2) return false;
                path = Encoding.Unicode.GetString(data, 28, chars * 2).TrimEnd('\0');
            }
            else return false;
            if (path.Length == 0) return false;
            originalPath = path;
            return true;
        }

        /// <summary>
        /// originalPath로 지워진 항목을 휴지통에서 찾아 제자리로 옮긴다. 같은 드라이브의 `$Recycle.Bin` 아래
        /// 읽을 수 있는 SID 폴더를 전부 훑는다 — 현재 사용자 SID를 얻으려면 WindowsIdentity(플랫폼 API)가 필요해
        /// 순수 어셈블리에서 피했고, 다른 사용자 폴더는 접근 거부라 자연히 건너뛴다(관리자 권한이면 남의 휴지통도
        /// 보이지만 원래 경로가 그 사용자 폴더라 실사용에서 겹치지 않는다).
        /// 같은 경로가 여러 번 지워져 있으면 삭제 시각이 가장 늦은 것을 되돌린다(리뷰 2026-09-11 #4).
        /// </summary>
        public static ToolOutcome Restore(string originalPath)
        {
            if (string.IsNullOrWhiteSpace(originalPath)) return ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 경로가 비었어요");
            if (File.Exists(originalPath) || Directory.Exists(originalPath))
                return ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 원래 자리에 이미 파일이 있어요");
            // %TEMP%처럼 8.3 짧은 이름(USERNA~1)으로 온 경로는 $I의 긴 경로와 글자가 다르다 — 양쪽을 긴 이름으로 맞춘다.
            var wanted = Native.Win32.LongPath(originalPath);
            string root;
            try { root = Path.GetPathRoot(originalPath); } catch (Exception) { root = null; }
            if (string.IsNullOrEmpty(root)) return ToolOutcome.Failure("undo_stale", "휴지통 위치를 찾지 못했어요: " + originalPath);
            var bin = Path.Combine(root, "$Recycle.Bin");
            if (!Directory.Exists(bin)) return ToolOutcome.Failure("undo_stale", "이 드라이브에는 휴지통이 없어요: " + root);

            string[] sidDirs;
            try { sidDirs = Directory.GetDirectories(bin); } catch (Exception) { sidDirs = Array.Empty<string>(); }
            string bestI = null, bestR = null; long bestAt = long.MinValue;
            foreach (var dir in sidDirs)
            {
                string[] metas;
                try { metas = Directory.GetFiles(dir, "$I*"); } catch (Exception) { continue; }   // 남의 SID 폴더는 접근 거부
                foreach (var iFile in metas)
                {
                    byte[] data;
                    try { data = File.ReadAllBytes(iFile); } catch (Exception) { continue; }
                    if (!TryParse(data, out var orig, out var at)) continue;
                    if (!string.Equals(orig, originalPath, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(Native.Win32.LongPath(orig), wanted, StringComparison.OrdinalIgnoreCase)) continue;
                    var rFile = Path.Combine(dir, "$R" + Path.GetFileName(iFile).Substring(2));
                    if (!File.Exists(rFile) && !Directory.Exists(rFile)) continue;
                    if (at > bestAt) { bestAt = at; bestI = iFile; bestR = rFile; }
                }
            }
            if (bestI == null) return ToolOutcome.Failure("undo_stale", "휴지통에서 찾지 못했어요: " + originalPath);
            try
            {
                var parent = Path.GetDirectoryName(originalPath);
                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                if (File.Exists(bestR)) File.Move(bestR, originalPath); else Directory.Move(bestR, originalPath);
            }
            catch (Exception e) { return ToolOutcome.Failure("undo_failed", "휴지통에서 꺼내지 못했어요: " + e.Message); }
            try { File.Delete(bestI); } catch (Exception) { /* 메타만 남아도 Explorer가 무시한다 */ }
            return ToolOutcome.Success("휴지통에서 되돌렸어요: " + originalPath);
        }
    }
}
