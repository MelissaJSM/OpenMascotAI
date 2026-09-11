using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Jarvis.Tools.Native;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 프로세스 계층(Win32 스냅샷·창 열거·WM_CLOSE·종료 확인) — 사용자 제보 "잘 껐다는데 안 꺼짐 / 켜져 있는데 이미 꺼졌다"(2026-09-11).
    /// 순수 선택 로직은 주입으로, 실제 닫기는 메모장으로 검증한다.
    /// </summary>
    public class AppToolsProcessTests
    {
        static Win32Process.ProcessInfo P(int pid, string name) => new Win32Process.ProcessInfo { Pid = pid, Name = name };
        static Win32.WindowInfo W(int pid, string title, string proc) => new Win32.WindowInfo { Pid = pid, Title = title, Process = proc, Handle = (IntPtr)pid };

        [Test]
        public void SelectProcs_Priority_ExactAliasTitleFuzzy_AndSelfExcluded()
        {
            var procs = new List<Win32Process.ProcessInfo> { P(1, "KakaoTalk"), P(2, "EXCEL"), P(3, "chrome"), P(4, "Discord"), P(99, "OpenMascotAI") };
            var wins = new List<Win32.WindowInfo> { W(1, "카카오톡", "KakaoTalk"), W(3, "치지직 - 방송 - Chrome", "chrome"), W(2, "통합 문서1 - Excel", "EXCEL") };

            var kakao = AppTools.SelectProcs("카카오톡", procs, wins, 99, out var t1, out var p1);
            Assert.AreEqual(1, kakao.Single().Pid); Assert.IsFalse(t1); Assert.IsNull(p1);
            var excel = AppTools.SelectProcs("엑셀", procs, wins, 99, out _, out _);
            Assert.AreEqual(2, excel.Single().Pid, "별칭 표 → EXCEL.EXE → 프로세스 EXCEL");
            var word = AppTools.SelectProcs("위드", procs.Concat(new[] { P(5, "WINWORD") }).ToList(), wins, 99, out _, out var p2);
            Assert.AreEqual(5, word.Single().Pid); Assert.AreEqual("워드", p2, "별칭 유사(위드→워드)");
            var tab = AppTools.SelectProcs("치지직", procs, wins, 99, out var t3, out _);
            Assert.AreEqual(3, tab.Single().Pid); Assert.IsTrue(t3, "창 제목 폴백");
            var disc = AppTools.SelectProcs("디스코드", procs, wins, 99, out _, out var p4);
            Assert.AreEqual(4, disc.Single().Pid); Assert.IsNull(p4, "디스코드는 별칭 표에 있어 정확 매칭");
            var fuzzy = AppTools.SelectProcs("조테로", procs.Concat(new[] { P(6, "Zotero") }).ToList(), wins, 99, out _, out var p5);
            Assert.AreEqual(6, fuzzy.Single().Pid); Assert.AreEqual("Zotero", p5, "별칭에 없는 앱은 실행 중 이름에 발음 유사");
            Assert.AreEqual(0, AppTools.SelectProcs("OpenMascotAI", procs, wins, 99, out _, out _).Count, "자기 자신은 제외");
            Assert.AreEqual(0, AppTools.SelectProcs("없는앱", procs, wins, 99, out _, out _).Count);
        }

        [Test]
        public void Close_NotRunning_IsHonest()
        {
            // 실행마다 유일한 이름 — 실제 스냅샷·창 목록을 훑으므로 어떤 앱과도 맞물리지 않아야 한다.
            var r = AppTools.Close("nope-" + Guid.NewGuid().ToString("N"), false);
            Assert.IsFalse(r.Ok); Assert.AreEqual("not_running", r.Error);
            Assert.AreEqual("not_running", AppTools.Kill("999999").Error, "없는 pid는 손대지 않고 not_running");
        }

        /// <summary>
        /// 실제 닫기 검증은 테스트가 직접 띄운 cmd 창(pid 한정)으로만 한다 — 이름으로 닫으면 사용자가 쓰고 있는 같은 이름의 앱을 건드린다
        /// (2026-09-11: 메모장 이름으로 정리하다 사용자의 미저장 메모장을 종료한 사고. 다른 프로세스는 절대 건드리지 않는다).
        /// </summary>
        [Test]
        public void ClosePids_OwnWindow_ReallyCloses_AndKillWorks()
        {
            // winver.exe = "Windows 정보" 대화상자: 자기 pid가 창을 소유하고(콘솔은 Windows Terminal 소유), 사용자가 쓰는 앱이 아니다.
            var p = Process.Start("winver.exe");
            try
            {
                Assert.IsTrue(Win32Process.ProcessExists(p.Id));
                if (!WaitForWindow(p.Id)) Assert.Ignore("창이 뜨지 않는 세션(비대화형 스테이션) — 실닫기 검증은 건너뜀");
                Assert.IsTrue(Win32Process.HasVisibleWindow(p.Id), "winver 창은 보이는 앱 창으로 잡혀야 한다");
                var r = AppTools.ClosePids(new List<int> { p.Id }, "winver", false, "");
                Assert.IsTrue(r.Ok, r.Output);
                StringAssert.StartsWith("closed: ", r.Output, "프로세스가 사라졌으니 '창만 닫힘'이 아니라 closed");
                Assert.IsFalse(Win32Process.ProcessExists(p.Id), "closed라고 했으면 정말 사라져야 한다");
            }
            finally { try { if (!p.HasExited) p.Kill(); } catch { } }

            var q = Process.Start("winver.exe");
            try
            {
                if (!WaitForWindow(q.Id)) Assert.Ignore("창이 뜨지 않는 세션 — 강제 종료 검증은 건너뜀");
                var r = AppTools.Kill(q.Id.ToString());
                Assert.IsTrue(r.Ok, r.Output);
                Assert.IsFalse(Win32Process.ProcessExists(q.Id));
                // 죽은 pid로 Kill을 다시 부르지 않는다 — 그 사이 pid가 재사용되면 남의 프로세스를 끄게 된다(not_running 검증은 999999로).
            }
            finally { try { if (!q.HasExited) q.Kill(); } catch { } }
        }

        /// <summary>창 생성은 시간이 걸린다 — 고정 대기 대신 보이는 창이 뜰 때까지 최대 4초 폴링.</summary>
        static bool WaitForWindow(int pid)
        {
            for (int i = 0; i < 40; i++)
            {
                if (Win32Process.HasVisibleWindow(pid)) return true;   // 숨은 소유자 창이 먼저 생기므로 보이는 창 기준
                Thread.Sleep(100);
            }
            return false;
        }

        [Test]
        public void Win32Process_Snapshot_SeesSelf_AndWindowsOfPid()
        {
            int self = Win32Process.GetCurrentProcessId();
            Assert.IsTrue(Win32Process.ProcessExists(self));
            Assert.IsTrue(Win32Process.ListProcesses().Any(x => x.Pid == self && !string.IsNullOrEmpty(x.Name)));
            Assert.IsTrue(Win32Process.ProcessNameMap().ContainsKey(self));
            Assert.IsFalse(Win32Process.ProcessExists(999999));
            Assert.AreEqual(0, Win32Process.TopLevelWindowsOf(999999, true).Count);
            Assert.AreEqual(0, Win32Process.VisiblePids(new[] { 999999 }).Count);
            Assert.IsTrue(Win32Process.PidSet().Contains(self));
        }
    }
}
