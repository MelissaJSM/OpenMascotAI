// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/Win32DirectoryWatcher.cs
// 파일 이름 색인(FileIndex)용 폴더 변경 감시자 — BCL FileSystemWatcher 대신 kernel32 ReadDirectoryChangesW를 전용 스레드에서 직접 돈다.
// FileIndex.Scan.cs가 감시 루트마다 하나씩 만들고, 생성·삭제 콜백으로 색인을 증분 갱신하며 유실(onLost) 시 재스캔한다.
// 도구가 아니라 인프라라 확인창·메인스레드 조건이 없다. 콜백은 감시 스레드에서 불린다.
// EN: Directory-change watcher built directly on ReadDirectoryChangesW (Mono's FileSystemWatcher dies on access-denied
//     junctions under Documents). One instance per FileIndex root; callbacks fire on the watcher's own thread and
//     onLost signals that a rescan is needed (buffer overflow or handle failure).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// ReadDirectoryChangesW 직접 호출 감시자 — Unity(Mono)의 FileSystemWatcher는 감시 시작 시
    /// 하위 폴더를 스스로 열거하는 구현이라, Documents 안의 접근 거부 정션("My Music" 등 —
    /// 숨김·시스템 + 목록 거부 ACL)에 걸려 루트 전체 감시가 죽는다(실측 2026-08-28).
    /// 커널 알림은 열거가 필요 없어 정션과 무관하다 — BCL이 반쪽이면 Win32 직행
    /// (ShellExecuteW·Win32Process와 같은 결론).
    /// 콜백은 이 감시자의 전용 스레드에서 불린다(FileIndex의 Notify*는 잠금 보호라 안전).
    /// </summary>
    public sealed class Win32DirectoryWatcher : IDisposable
    {
        // CreateFileW 인자 — 디렉터리 변경 알림용 핸들은 FILE_LIST_DIRECTORY 접근 + FILE_FLAG_BACKUP_SEMANTICS가 필요하다.
        const uint FileListDirectory = 0x0001;
        const uint ShareAll = 0x1 | 0x2 | 0x4;              // READ | WRITE | DELETE
        const uint OpenExisting = 3;
        const uint BackupSemantics = 0x02000000;            // 디렉터리 핸들에 필수
        // ReadDirectoryChangesW 필터 — 이름 색인이므로 파일·폴더 이름 변화만(내용 수정은 안 본다).
        const uint NotifyFileName = 0x1, NotifyDirName = 0x2;

        /// <summary>감시할 폴더 핸들을 연다(BackupSemantics 플래그 필수).</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security,
                                         uint disposition, uint flags, IntPtr template);
        /// <summary>동기(overlapped 없음) 호출 — 변경이 생길 때까지 감시 스레드를 막고, FILE_NOTIFY_INFORMATION 배열을 buffer에 채운다.</summary>
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadDirectoryChangesW(IntPtr handle, byte[] buffer, uint length, bool watchSubtree,
                                                 uint filter, out uint bytesReturned, IntPtr overlapped, IntPtr completion);
        /// <summary>핸들의 진행 중 I/O를 취소 — Dispose가 막혀 있는 ReadDirectoryChangesW를 깨울 때 쓴다.</summary>
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CancelIoEx(IntPtr handle, IntPtr overlapped);
        /// <summary>폴더 핸들 닫기.</summary>
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr handle);

        static readonly IntPtr InvalidHandle = new IntPtr(-1);   // INVALID_HANDLE_VALUE

        readonly string _root;                       // 감시 루트(알림의 상대 경로를 이 아래로 합친다)
        readonly Action<string> _created, _deleted;  // 전체 경로를 받는 콜백(감시 스레드에서 호출)
        readonly Action _lost;   // 버퍼 넘침·핸들 오류 — 변경 목록이 유실됐으니 재스캔이 필요하다
        IntPtr _handle;
        volatile bool _stop;                         // Dispose가 세우는 종료 플래그(감시 스레드가 읽는다)

        /// <summary>루트를 열 수 없으면 IOException — 호출자가 로그하고 재스캔만으로 동작한다.</summary>
        public Win32DirectoryWatcher(string root, Action<string> onCreated, Action<string> onDeleted, Action onLost)
        {
            _root = root; _created = onCreated; _deleted = onDeleted; _lost = onLost;
            _handle = CreateFileW(root, FileListDirectory, ShareAll, IntPtr.Zero, OpenExisting, BackupSemantics, IntPtr.Zero);
            if (_handle == InvalidHandle || _handle == IntPtr.Zero)
                throw new System.IO.IOException($"CreateFileW 실패 (Win32 {Marshal.GetLastWin32Error()}): {root}");
            var t = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "FileIndexWatch" };
            t.Start();
        }

        /// <summary>감시 스레드 본체 — ReadDirectoryChangesW를 반복 호출해 알림을 Parse로 넘긴다. 실패(핸들 무효)면 onLost 뒤 종료, 버퍼 넘침(0바이트)이면 onLost 뒤 계속.</summary>
        void Loop()
        {
            var buf = new byte[64 * 1024];
            while (!_stop)
            {
                bool ok; uint got;
                try { ok = ReadDirectoryChangesW(_handle, buf, (uint)buf.Length, true, NotifyFileName | NotifyDirName, out got, IntPtr.Zero, IntPtr.Zero); }
                catch (Exception) { break; }
                if (_stop) break;
                if (!ok) { _lost?.Invoke(); break; }          // 핸들 무효 등 — 감시 종료(재스캔이 대신한다)
                if (got == 0) { _lost?.Invoke(); continue; }  // 버퍼 넘침 — 어떤 변경인지 모른다
                try { Parse(buf, (int)got); } catch (Exception) { }
            }
        }

        /// <summary>알림 버퍼를 FILE_NOTIFY_INFORMATION 연결 목록으로 훑어 생성/삭제 콜백을 부른다. 이름 바꾸기는 Old=삭제, New=생성으로 취급.</summary>
        // FILE_NOTIFY_INFORMATION: NextEntryOffset(0) · Action(4) · FileNameLength(8, 바이트) · FileName(12, UTF-16)
        void Parse(byte[] buf, int len)
        {
            int off = 0;
            while (off + 12 <= len)
            {
                int next = BitConverter.ToInt32(buf, off);
                int action = BitConverter.ToInt32(buf, off + 4);
                int nameLen = BitConverter.ToInt32(buf, off + 8);
                if (nameLen < 0 || off + 12 + nameLen > len) break;
                var full = System.IO.Path.Combine(_root, Encoding.Unicode.GetString(buf, off + 12, nameLen));
                switch (action)
                {
                    case 1: case 5: _created?.Invoke(full); break;   // Added · RenamedNew
                    case 2: case 4: _deleted?.Invoke(full); break;   // Removed · RenamedOld
                    // 3(Modified)은 이름 색인과 무관
                }
                if (next == 0) break;
                off += next;
            }
        }

        /// <summary>감시 종료 — 플래그를 세우고 I/O를 취소한 뒤 핸들을 닫는다. 스레드 합류는 기다리지 않는다(백그라운드 스레드라 프로세스 종료를 막지 않는다).</summary>
        public void Dispose()
        {
            _stop = true;
            var h = _handle; _handle = InvalidHandle;
            if (h != InvalidHandle && h != IntPtr.Zero)
            {
                // 동기 ReadDirectoryChangesW에 막혀 있는 스레드를 깨운다 — CancelIoEx는 핸들의
                // 모든 진행 중 I/O(동기 포함)를 취소한다. 이어서 핸들을 닫아 재진입도 실패시킨다.
                try { CancelIoEx(h, IntPtr.Zero); } catch (Exception) { }
                try { CloseHandle(h); } catch (Exception) { }
            }
        }
    }
}
