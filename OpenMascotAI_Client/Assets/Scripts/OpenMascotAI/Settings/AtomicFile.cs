// ──────────────────────────────────────────────────────────────────────────────
// Settings/AtomicFile.cs
// 작은 설정·데이터 파일의 원자적 쓰기(임시 파일에 다 쓴 뒤 교체)와 원본을 옆 이름(.<태그>-<시각>.bak)으로 치워 두는 헬퍼 — 순수 파일 I/O.
// Settings/SettingsStore(설정 저장)·SettingsService(못 읽은 원본 보존)·Jarvis/JarvisStoreFile(메모·타이머·루틴·확인 기억)이 같이 쓴다.
// EN: Atomic write (temp file, then replace) and set-aside (".<tag>-<timestamp>.bak") helpers for small JSON files,
//     shared by the settings store and the Jarvis data stores so a crash mid-write never leaves a half-written file.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 원자적 쓰기와 옆으로 치우기(스펙 2026-09-29 D22·D25). 본파일에 바로 쓰면 쓰는 도중 전원이 나가거나 강제 종료될 때
    /// 반쯤 쓰인 파일이 남아 다음 기동에 통째로 버려진다 — 옆 임시 파일에 다 쓴 뒤 한 번에 교체한다.
    /// 치워 둔 파일 이름은 "&lt;원본&gt;.&lt;태그&gt;-yyyyMMdd-HHmmss.bak"(태그: corrupt = 파싱 실패, unreadable = 못 읽은 채 덮기 전 사본).
    /// </summary>
    public static class AtomicFile
    {
        /// <summary>임시 파일 꼬리표 — 저장 도중 죽으면 이 이름만 남고 본파일은 온전하다.</summary>
        public const string TempSuffix = ".tmp";

        /// <summary>
        /// path에 text를 원자적으로 쓴다 — 옆 임시 파일에 다 쓴 뒤, 본파일이 있으면 교체(File.Replace), 없으면 이름만 바꾼다(File.Move).
        /// 실패하면 예외를 그대로 던지고 본파일은 이전 내용 그대로다(남은 임시 파일은 치운다). 폴더는 호출부가 만든다.
        /// </summary>
        public static void WriteAllText(string path, string text, Encoding encoding)
        {
            var tmp = path + TempSuffix;
            try
            {
                File.WriteAllText(tmp, text ?? "", encoding ?? new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch
            {
                // Replace/Move 실패로 임시 파일이 남으면 다음 저장 전까지 고아가 된다 — 즉시 정리한다.
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* 정리 실패 무시 */ }
                throw;
            }
        }

        /// <summary>옆으로 치운 파일 이름 — "&lt;path&gt;.&lt;tag&gt;-yyyyMMdd-HHmmss.bak"(예: settings.json.unreadable-20261001-093015.bak).</summary>
        public static string SideFilePath(string path, string tag, DateTime now)
            => path + "." + tag + "-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".bak";

        /// <summary>
        /// 원본을 옆 이름으로 옮긴다(손상 파일 격리 — 다음 저장이 덮지 못하게). 같은 초에 만든 사본이 이미 있으면 "-2"·"-3"…을 붙인다.
        /// 성공하면 옮긴 경로, 원본이 없거나 옮기지 못하면(잠김 등) null — 그때 원본은 그대로다.
        /// </summary>
        public static string MoveAside(string path, string tag, DateTime now)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                var dst = FreeSidePath(path, tag, now);
                File.Move(path, dst);
                return dst;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// 원본을 옆 이름으로 복사한다(원본은 그대로 — 덮어쓰기 전에 남겨 두는 사본). 다른 프로그램이 쓰는 중이어도 읽을 수 있게
        /// 공유 모드를 넓혀 연다. 성공하면 사본 경로, 원본이 없거나 읽지 못하면 null(반쯤 만든 사본은 지운다).
        /// </summary>
        public static string CopyAside(string path, string tag, DateTime now)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            string dst = null;
            try
            {
                // 원본을 먼저 연다 — 못 열면 사본 파일을 만들지도 않는다.
                using (var src = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    dst = FreeSidePath(path, tag, now);
                    using (var outStream = new FileStream(dst, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        src.CopyTo(outStream);
                }
                return dst;
            }
            catch (Exception)
            {
                if (dst != null) { try { if (File.Exists(dst)) File.Delete(dst); } catch { /* 정리 실패 무시 */ } }
                return null;
            }
        }

        /// <summary>아직 없는 옆 이름 — 기본 이름이 있으면 ".bak" 앞에 "-2"부터 붙여 빈 자리를 찾는다.</summary>
        static string FreeSidePath(string path, string tag, DateTime now)
        {
            var first = SideFilePath(path, tag, now);
            if (!File.Exists(first)) return first;
            var stem = first.Substring(0, first.Length - ".bak".Length);
            for (int n = 2; ; n++)
            {
                var candidate = stem + "-" + n.ToString(CultureInfo.InvariantCulture) + ".bak";
                if (!File.Exists(candidate)) return candidate;
            }
        }
    }
}
