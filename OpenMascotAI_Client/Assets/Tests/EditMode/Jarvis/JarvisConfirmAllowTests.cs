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
        [TearDown] public void TearDown() { if (File.Exists(_file)) File.Delete(_file); }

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
            Assert.AreEqual(@"C:\a.txt", JarvisConfirmAllow.TargetOf("move_to_recycle_bin", Args("path", @"C:\a.txt")));
            Assert.AreEqual(@"D:\out", JarvisConfirmAllow.TargetOf("copy", Args("src", "x", "dst", @"D:\out")));
            Assert.AreEqual("in.zip", JarvisConfirmAllow.TargetOf("unzip", Args("src", "in.zip")));
            Assert.AreEqual("lock", JarvisConfirmAllow.TargetOf("power", Args("action", "lock")));
            Assert.AreEqual("set_character:루시아", JarvisConfirmAllow.TargetOf("mascot", Args("action", "set_character", "value", "루시아")));
            Assert.AreEqual("toggle_think", JarvisConfirmAllow.TargetOf("mascot", Args("action", "toggle_think")));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("type_text", Args("text", "hi")));
            Assert.AreEqual("메모장", JarvisConfirmAllow.TargetOf("type_text", Args("text", "hi", "window", "메모장")));
            Assert.AreEqual("출근 모드", JarvisConfirmAllow.TargetOf("routine", Args("action", "run", "name", "출근 모드")));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("empty_recycle_bin", Args()));
            Assert.AreEqual("*", JarvisConfirmAllow.TargetOf("delete_note", null));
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
            Assert.IsFalse(JarvisConfirmAllow.CanRememberGroup(JarvisRiskGroups.AppExit), "앱 종료는 되돌릴 수 없다");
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
    }
}
