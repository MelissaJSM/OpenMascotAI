using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>확인 기억 목록 — 3차 스펙 §2.1.</summary>
    public class JarvisConfirmAllowTests
    {
        string _file;
        [SetUp] public void SetUp() => _file = Path.Combine(Path.GetTempPath(), "jarvis-allow-" + Guid.NewGuid().ToString("N") + ".json");
        [TearDown] public void TearDown()
        {
            if (File.Exists(_file)) File.Delete(_file);
            // 손상 파일 시험이 남긴 옆 사본(.corrupt-시각.bak, D25)도 치운다.
            foreach (var bak in Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".*.bak")) File.Delete(bak);
        }

        static ToolArgs Args(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        [Test]
        public void TargetOf_Table()
        {
            Assert.AreEqual("chrome", JarvisConfirmAllow.TargetOf("launch_app", Args("name_or_path", " chrome ")));
            StringAssert.StartsWith("powershell|sha1:", JarvisConfirmAllow.TargetOf("launch_app", Args("name_or_path", "powershell", "args", "-NoExit Get-Date")), "인자가 있으면 인자 해시까지 — 셸 호스트 우회 방지(리뷰 C1)");
            Assert.AreNotEqual(JarvisConfirmAllow.TargetOf("launch_app", Args("name_or_path", "powershell", "args", "Get-Date")),
                               JarvisConfirmAllow.TargetOf("launch_app", Args("name_or_path", "powershell", "args", "Remove-Item x")));
            Assert.AreEqual(@"C:\a.txt|notepad", JarvisConfirmAllow.TargetOf("open_with", Args("path", @"C:\a.txt", "app", "notepad")));
            Assert.AreEqual(@"C:\shot.png", JarvisConfirmAllow.TargetOf("save_screenshot", Args("path", @"C:\shot.png")));
            Assert.AreEqual(@"C:\cat.png", JarvisConfirmAllow.TargetOf("view_file", Args("path", @" C:\cat.png ")), "보여 주기 기억은 파일 단위(S9)");
            Assert.AreEqual("유튜브|https://youtube.com", JarvisConfirmAllow.TargetOf("register_alias", Args("name", "유튜브", "target", "https://youtube.com")));
            Assert.AreEqual("save:출근 모드", JarvisConfirmAllow.TargetOf("routine", Args("action", "Save", "name", "출근 모드")));
            Assert.AreNotEqual(JarvisConfirmAllow.TargetOf("routine", Args("action", "save", "name", "x")), JarvisConfirmAllow.TargetOf("routine", Args("action", "delete", "name", "x")));
            Assert.AreEqual("메모장|ctrl+s", JarvisConfirmAllow.TargetOf("send_hotkey", Args("keys", "Ctrl+S", "window", "메모장")));
            Assert.AreEqual("enter", JarvisConfirmAllow.TargetOf("press_key", Args("key", "Enter")));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("zip", Args("paths", "x")), "키 인자가 비면 도구 전체");
            Assert.AreEqual(@"C:\a.txt", JarvisConfirmAllow.TargetOf("move_to_recycle_bin", Args("path", @"C:\a.txt")));
            Assert.AreEqual(@"D:\out", JarvisConfirmAllow.TargetOf("copy", Args("src", "x", "dst", @"D:\out")));
            Assert.AreEqual("in.zip", JarvisConfirmAllow.TargetOf("unzip", Args("src", "in.zip")));
            Assert.AreEqual("lock", JarvisConfirmAllow.TargetOf("power", Args("action", "lock")));
            Assert.AreEqual("set_character:루시아", JarvisConfirmAllow.TargetOf("mascot", Args("action", "set_character", "value", "루시아")));
            Assert.AreEqual("toggle_think", JarvisConfirmAllow.TargetOf("mascot", Args("action", "toggle_think")));
            StringAssert.StartsWith("*|sha1:", JarvisConfirmAllow.TargetOf("type_text", Args("text", "hi")), "창이 없어도 내용 해시는 붙는다");
            StringAssert.StartsWith("메모장|sha1:", JarvisConfirmAllow.TargetOf("type_text", Args("text", "hi", "window", "메모장")));
            Assert.AreNotEqual(JarvisConfirmAllow.TargetOf("type_text", Args("text", "hi")), JarvisConfirmAllow.TargetOf("type_text", Args("text", "bye")));
            Assert.AreEqual("run:출근 모드", JarvisConfirmAllow.TargetOf("routine", Args("action", "run", "name", "출근 모드")));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("empty_recycle_bin", Args()));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("delete_note", null));
            // 검토(최종) 1 — rename은 경로+새 이름으로 기억한다("이 동작만 기억합니다"와 맞게, 도구 전체가 아니다).
            Assert.AreEqual(@"C:\a.txt|run.bat", JarvisConfirmAllow.TargetOf("rename", Args("path", @" C:\a.txt ", "new_name", " run.bat ")));
            Assert.AreNotEqual(JarvisConfirmAllow.TargetOf("rename", Args("path", "a.txt", "new_name", "b.bat")),
                               JarvisConfirmAllow.TargetOf("rename", Args("path", "a.txt", "new_name", "c.bat")));
        }

        /// <summary>확인이 붙는 도구는 전부 대상 키가 "*"보다 좁아야 한다 — 도구 전체를 기억하는 것은 명시된 넷뿐(리뷰 I4).</summary>
        [Test]
        public void EveryConfirmTool_HasNarrowTarget_UnlessListed()
        {
            var wholeToolOk = new HashSet<string> { "empty_recycle_bin", "delete_note", "toggle_wifi", "toggle_bluetooth" };
            var samples = new Dictionary<string, ToolArgs>
            {
                ["launch_app"] = Args("name_or_path", "cmd", "args", "/c dir"), ["open_path"] = Args("path", "a.exe"), ["open_with"] = Args("path", "a", "app", "b"),
                ["play_file"] = Args("path", "a.exe"), ["close_app"] = Args("name", "x", "force", true), ["kill_process"] = Args("name_or_pid", "x"),
                ["power"] = Args("action", "lock"), ["empty_recycle_bin"] = Args(), ["toggle_wifi"] = Args("on", true), ["toggle_bluetooth"] = Args("on", true),
                ["write_text_file"] = Args("path", "a"), ["copy"] = Args("src", "a", "dst", "b"), ["move"] = Args("src", "a", "dst", "b"),
                ["move_to_recycle_bin"] = Args("path", "a"), ["zip"] = Args("paths", "a", "dst", "b.zip"), ["unzip"] = Args("src", "a.zip"),
                ["run_powershell"] = Args("script", "x"), ["run_command"] = Args("cmd", "x"), ["type_text"] = Args("text", "x"),
                ["send_hotkey"] = Args("keys", "ctrl+s"), ["press_key"] = Args("key", "enter"), ["delete_note"] = Args("id", "1"),
                ["save_screenshot"] = Args("path", "a.png"), ["mascot"] = Args("action", "set_character", "value", "x"),
                ["register_alias"] = Args("name", "a", "target", "b"), ["routine"] = Args("action", "save", "name", "x"),
                ["rename"] = Args("path", "a.txt", "new_name", "b.bat"),   // 부록 S4로 확인 대상이 됐다
            };
            foreach (var kv in samples)
            {
                var t = JarvisConfirmAllow.TargetOf(kv.Key, kv.Value);
                if (wholeToolOk.Contains(kv.Key)) Assert.AreEqual("*", t, kv.Key);
                else Assert.AreNotEqual("*", t, $"{kv.Key}의 기억 대상이 도구 전체다");
            }
        }

        [Test]
        public void Script_IsHashed_WhitespaceInsensitive()
        {
            var a = JarvisConfirmAllow.TargetOf("run_powershell", Args("script", "Get-Process |  Sort CPU\r\n"));
            var b = JarvisConfirmAllow.TargetOf("run_powershell", Args("script", "  Get-Process | Sort CPU"));
            var c = JarvisConfirmAllow.TargetOf("run_powershell", Args("script", "Get-Process | Sort Memory"));
            StringAssert.StartsWith("sha1:", a);
            Assert.AreEqual(a, b, "공백 차이는 같은 스크립트");
            Assert.AreNotEqual(a, c);
            Assert.AreEqual(16, a.Length - 5);
            Assert.AreEqual(JarvisConfirmAllow.TargetOf("run_command", Args("cmd", "dir")), JarvisConfirmAllow.TargetOf("run_command", Args("cmd", " dir ")));
        }

        [Test]
        public void CanRememberGroup_Rules()
        {
            Assert.IsTrue(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.Powershell));
            Assert.IsTrue(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.Recycle));
            Assert.IsTrue(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.FileOverwrite));
            Assert.IsTrue(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.Input));
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.AppExit), "앱 종료는 되돌릴 수 없다");
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.Power), "전원은 기억 대상에서 제외(G5)");
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.ForceKill), "강제 종료는 기억 대상에서 제외(G5)");
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup("unknown"));
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(null));
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(""));
        }

        [Test]
        public void Add_IsAllowed_Update_Clear_Persist()
        {
            var al = new JarvisConfirmAllow(_file);
            Assert.IsFalse(al.IsAllowed("launch_app", Args("name_or_path", "chrome")));
            al.Add("launch_app", Args("name_or_path", "chrome"), JarvisRiskGroups.Powershell);
            Assert.IsTrue(al.IsAllowed("launch_app", Args("name_or_path", "Chrome ")), "대상 비교는 대소문자·공백 무시");
            Assert.IsFalse(al.IsAllowed("launch_app", Args("name_or_path", "slack")));
            Assert.IsFalse(al.IsAllowed("close_app", Args("name", "chrome")), "도구가 다르면 별개");

            al.Add("launch_app", Args("name_or_path", "chrome"), JarvisRiskGroups.Powershell);   // 같은 쌍은 갱신
            Assert.AreEqual(1, al.Count);
            al.Add("empty_recycle_bin", Args(), JarvisRiskGroups.Recycle);
            Assert.IsTrue(al.IsAllowed("empty_recycle_bin", Args()));

            var al2 = new JarvisConfirmAllow(_file);
            Assert.AreEqual(2, al2.Count);
            Assert.IsTrue(al2.IsAllowed("launch_app", Args("name_or_path", "chrome")));
            StringAssert.Contains("launch_app(chrome)", JarvisConfirmAllow.Describe(al2.All[0]));

            al2.Clear();
            Assert.AreEqual(0, new JarvisConfirmAllow(_file).Count);
        }

        [Test]
        public void Cap_DropsOldest_AndCorruptFileStartsEmpty()
        {
            var al = new JarvisConfirmAllow(_file);
            for (int i = 0; i < JarvisConfirmAllow.Max + 5; i++) al.Add("launch_app", Args("name_or_path", "app" + i), "x");
            Assert.AreEqual(JarvisConfirmAllow.Max, al.Count);
            Assert.IsFalse(al.IsAllowed("launch_app", Args("name_or_path", "app0")), "가장 오래된 것부터 빠진다");
            Assert.IsTrue(al.IsAllowed("launch_app", Args("name_or_path", "app" + (JarvisConfirmAllow.Max + 4))));
            File.WriteAllText(_file, "[nope");
            Assert.AreEqual(0, new JarvisConfirmAllow(_file).Count);
        }

        [Test]
        public void LockedFileAtLoad_ReReadBeforeFirstAdd_KeepsOldEntries()
        {
            new JarvisConfirmAllow(_file).Add("launch_app", Args("name_or_path", "chrome"), JarvisRiskGroups.Powershell);
            JarvisConfirmAllow al;
            using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                al = new JarvisConfirmAllow(_file);
            al.Add("empty_recycle_bin", Args(), JarvisRiskGroups.Recycle);
            var reopened = new JarvisConfirmAllow(_file);
            Assert.AreEqual(2, reopened.Count, "다시 읽은 옛 기억 위에 더했다(검토 사소 5)");
            Assert.IsTrue(reopened.IsAllowed("launch_app", Args("name_or_path", "chrome")));
        }

        [Test]
        public void CorruptFile_IsMovedAside_NotRestored()
        {
            // 확인 기억은 빈 목록이 안전 쪽(다시 묻는다) — 사본은 남기되 되살리지 않는다(D25).
            File.WriteAllText(_file, "[nope");
            var al = new JarvisConfirmAllow(_file);
            Assert.AreEqual(0, al.Count);
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(_file), Path.GetFileName(_file) + ".corrupt-*.bak").Length);
            Assert.IsFalse(File.Exists(_file), "깨진 원본은 제자리에 남지 않는다");
            Assert.AreEqual(0, new JarvisConfirmAllow(_file).Count, "다시 열어도 빈 목록(사본에서 되살리지 않음)");
        }
    }
}
