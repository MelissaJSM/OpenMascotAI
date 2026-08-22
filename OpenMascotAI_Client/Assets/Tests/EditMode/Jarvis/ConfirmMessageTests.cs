using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 확인 패널 문구 — 사용자가 "무엇에" 동의하는지가 여기서 결정된다.
    /// 분기가 빠지면 전부 기본 문구로 새어 나가므로 대표 분기를 못 박아 둔다.
    /// </summary>
    public class ConfirmMessageTests
    {
        static ToolArgs A(params string[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return new ToolArgs(d);
        }

        [Test]
        public void Powershell_AsksAboutTheScript_AndDetailCarriesItInFull()
        {
            // 문구는 "아래 스크립트" — 전문은 ConfirmRequest.Detail(스크롤 박스)이 보여준다.
            StringAssert.Contains("PowerShell", JarvisDispatcher.BuildConfirmMessage("run_powershell", A("script", "Get-Process")));
            StringAssert.Contains("명령", JarvisDispatcher.BuildConfirmMessage("run_command", A("cmd", "dir")));
        }

        [Test]
        public void FileOverwrite_NamesTheDestination()
        {
            StringAssert.Contains("a.txt", JarvisDispatcher.BuildConfirmMessage("write_text_file", A("path", "a.txt")));
            StringAssert.Contains("b.txt", JarvisDispatcher.BuildConfirmMessage("copy", A("src", "a.txt", "dst", "b.txt")));
            StringAssert.Contains("b.txt", JarvisDispatcher.BuildConfirmMessage("move", A("src", "a.txt", "dst", "b.txt")));
        }

        [Test]
        public void Recycle_And_Power_And_Kill_HaveTheirOwnWording()
        {
            StringAssert.Contains("휴지통", JarvisDispatcher.BuildConfirmMessage("move_to_recycle_bin", A("path", "a.txt")));
            StringAssert.Contains("휴지통", JarvisDispatcher.BuildConfirmMessage("empty_recycle_bin", A()));
            StringAssert.Contains("shutdown", JarvisDispatcher.BuildConfirmMessage("power", A("action", "shutdown")));
            StringAssert.Contains("강제 종료", JarvisDispatcher.BuildConfirmMessage("kill_process", A("name_or_pid", "notepad")));
        }

        [Test]
        public void Input_ShowsWhatWillBeTyped_Trimmed()
        {
            var msg = JarvisDispatcher.BuildConfirmMessage("type_text", A("text", new string('가', 200)));
            StringAssert.Contains("…", msg);           // 60자에서 끊는다
            Assert.Less(msg.Length, 200);
            StringAssert.Contains("ctrl+s", JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s")));
        }

        [Test]
        public void UnknownTool_FallsBackToNameAndArgs()
        {
            var msg = JarvisDispatcher.BuildConfirmMessage("some_new_tool", A("k", "v"));
            StringAssert.Contains("some_new_tool", msg);
            StringAssert.Contains("k=v", msg);
        }
    }
}
