// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisStoreFile.cs
// 자비스 저장소 파일 하나(메모·할 일·휴지통·타이머·루틴·확인 기억)의 읽기·쓰기 규칙 — 최상위 JSON 배열, 원자적 쓰기(Settings.AtomicFile),
// 깨진 파일 격리(.corrupt-<시각>.bak), 기동 때 못 읽은 파일은 첫 쓰기 전에 한 번 다시 읽고, 그래도 못 읽은 원본은 덮기 전에 옮겨 두기
// (.unreadable-<시각>.bak). NotesStore·TimerStore·RoutineStore·JarvisConfirmAllow가 파일마다 하나씩 들고, 락은 그 저장소가 잡는다(스레드 안전 아님).
// EN: Read/write rules for one Jarvis data file (top-level JSON array): atomic writes via Settings.AtomicFile, corrupt files
//     quarantined as .corrupt-<timestamp>.bak, and an unreadable original moved aside before the first overwrite.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>
    /// 자비스 저장소 파일 규칙(스펙 2026-09-29 D25). 전에는 본파일에 바로 써서 쓰는 도중 전원이 나가면 목록이 통째로 사라졌고,
    /// 깨진 파일은 빈 목록으로 시작해 다음 저장이 그대로 덮었다.
    /// <list type="bullet">
    /// <item>쓰기: 설정 저장과 같은 임시 파일 → 교체(<see cref="AtomicFile.WriteAllText"/>). 인코딩은 예전과 같은 BOM 있는 UTF-8.</item>
    /// <item>없음: 빈 목록(null).</item>
    /// <item>깨짐(JSON 아님·최상위가 배열 아님·빈 파일): 원본을 "&lt;파일&gt;.corrupt-&lt;시각&gt;.bak"으로 옮기고 빈 목록.
    ///   "손상 파일은 빈 목록으로 시작" 계약(RoutineStoreTests·JarvisConfirmAllowTests)은 그대로다.</item>
    /// <item>못 읽음(잠김·접근 거부 — 재시도 뒤에도): 원본은 제자리에 두고 빈 목록으로 시작한다. 저장소는 첫 변경 직전에 한 번 다시 읽어
    ///   (<see cref="TakeRetryRead"/>) 성공하면 그 내용 위에 쓴다. 그래도 못 읽었으면 첫 저장 직전에 "&lt;파일&gt;.unreadable-&lt;시각&gt;.bak"으로
    ///   옮기고, 옮기지 못하면 그 저장은 건너뛴다 — 못 읽은 원본을 새 목록으로 덮어 잃지 않게.</item>
    /// </list>
    /// </summary>
    public sealed class JarvisStoreFile
    {
        /// <summary>깨진 원본을 옮긴 사본의 태그 — "&lt;파일&gt;.corrupt-&lt;시각&gt;.bak".</summary>
        public const string CorruptTag = "corrupt";
        /// <summary>못 읽은 원본을 첫 저장 전에 옮긴 사본의 태그 — "&lt;파일&gt;.unreadable-&lt;시각&gt;.bak".</summary>
        public const string UnreadableTag = "unreadable";

        // 공유 위반 등 일시적 IO 실패의 재시도 횟수·간격(ms) — SettingsStore와 같은 값
        const int ReadRetries = 3;
        const int ReadRetryDelayMs = 20;

        readonly string _path;
        // 제자리에 남아 있는, 반영하지 못한 원본의 태그(null = 없음) — 다음 쓰기 전에 이 태그로 옆으로 옮긴다.
        string _pendingSetAsideTag;
        // 못 읽었고(잠김), 아직 다시 읽어 보지도 쓰지도 않았다 — 저장소가 첫 쓰기 전에 한 번 다시 읽는다(TakeRetryRead).
        bool _retryReadAvailable;
        // 다시 읽기 기회를 이미 썼다 — 두 번째 실패는 기회를 다시 주지 않는다(메모리에 쌓인 변경을 덮지 않게).
        bool _retryReadUsed;

        /// <summary>path가 null/빈 문자열이면 메모리 전용(읽기 null, 쓰기 false).</summary>
        public JarvisStoreFile(string path) { _path = path; }

        /// <summary>대상 파일 경로(null 가능).</summary>
        public string FilePath => _path;

        /// <summary>
        /// 최상위 배열로 읽는다. 없으면 null. 깨졌으면 원본을 .corrupt 사본으로 옮기고 null. 못 읽으면(잠김) 원본을 두고 null —
        /// 다음 <see cref="WriteList"/>가 먼저 옆으로 옮긴다.
        /// </summary>
        public List<object> ReadList()
        {
            if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) return null;
            string text;
            try { text = ReadAllTextWithRetry(_path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _pendingSetAsideTag = UnreadableTag;
                if (!_retryReadUsed) _retryReadAvailable = true;
                return null;
            }
            object root;
            try { root = JarvisJson.Parse(text); }
            catch (Exception) { root = null; }
            if (root is List<object> list)
            {
                // 읽혔다 — 앞서 미뤄 둔 "옆으로 옮기기"는 필요 없다(이제 그 내용 위에 쓴다). "[]"(모두 지운 저장소)도 정상 목록이다.
                _pendingSetAsideTag = null;
                _retryReadAvailable = false;
                return list;
            }
            // 깨짐 — 원본을 치워 다음 저장이 덮지 못하게 한다. 옮기지 못하면(드묾) 쓰기 직전에 다시 옮긴다.
            _pendingSetAsideTag = AtomicFile.MoveAside(_path, CorruptTag, DateTime.Now) == null ? CorruptTag : null;
            _retryReadAvailable = false;
            return null;
        }

        /// <summary>
        /// 저장소가 첫 쓰기(변경) 직전에 부른다 — 기동 때 못 읽었고(잠김) 아직 다시 읽지도 쓰지도 않았으면 true를 한 번만 돌려준다.
        /// 저장소는 그때 파일을 다시 읽어(ReadList) 성공하면 그 내용 위에 변경을 더한다(검토 사소 5 — 전에는 첫 쓰기가 새 항목만 남기고
        /// 원본을 옆으로 치웠다). 다시 읽기도 실패하면 기존 규칙대로 쓰기 전에 원본을 옆으로 옮긴다.
        /// </summary>
        public bool TakeRetryRead()
        {
            if (!_retryReadAvailable) return false;
            _retryReadAvailable = false;
            _retryReadUsed = true;
            return true;
        }

        /// <summary>
        /// 목록을 원자적으로 쓴다(폴더가 없으면 만든다). 반영하지 못한 원본이 제자리에 있으면 먼저 옆으로 옮기고, 옮기지 못하면 쓰지 않는다.
        /// 성공하면 true — 실패해도 예외는 던지지 않는다(메모리 상태는 저장소가 유지하고 다음 변경에서 다시 쓴다).
        /// </summary>
        public bool WriteList(List<object> list)
        {
            if (string.IsNullOrEmpty(_path)) return false;
            // 쓰기를 시도했다 = 메모리에 변경이 생겼다 — 이후로는 다시 읽어 덮지 않는다(그 변경을 잃는다).
            _retryReadAvailable = false;
            try
            {
                if (_pendingSetAsideTag != null)
                {
                    if (File.Exists(_path) && AtomicFile.MoveAside(_path, _pendingSetAsideTag, DateTime.Now) == null) return false;
                    _pendingSetAsideTag = null;
                }
                var dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                AtomicFile.WriteAllText(_path, JarvisJson.Write(list ?? new List<object>()), Encoding.UTF8);
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>IOException이면 ReadRetryDelayMs 간격으로 ReadRetries회까지 재시도, 마지막 실패는 예외 전파.</summary>
        static string ReadAllTextWithRetry(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return File.ReadAllText(path, Encoding.UTF8); }
                catch (IOException) when (attempt < ReadRetries)
                {
                    System.Threading.Thread.Sleep(ReadRetryDelayMs);
                }
            }
        }
    }
}
