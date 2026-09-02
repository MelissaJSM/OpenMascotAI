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

        /// <summary>app_exit — 종료와 재시작은 되돌림 비용이 달라 문장이 갈라져야 한다.
        /// 그 밖의 mascot 동작(창 열기 등)까지 "종료할까요?"로 물으면 동의의 뜻이 달라진다.</summary>
        [Test]
        public void AppExit_QuitAndRestart_HaveDistinctWording()
        {
            var quit = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "quit"));
            StringAssert.Contains("종료할까요", quit);
            StringAssert.Contains("바탕화면", quit);          // 다시 부르는 방법을 알려 준다
            var restart = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "restart"));
            StringAssert.Contains("다시 시작할까요", restart);
            Assert.AreNotEqual(quit, restart);

            var other = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "open_log"));
            StringAssert.DoesNotContain("종료", other);
            StringAssert.Contains("mascot", other);           // 기본 문구로 떨어진다
        }

        /// <summary>mascot_mode — 되돌릴 수 있지만 대화의 인상이 통째로 바뀐다. 무엇이 바뀌는지 문장이 말해 줘야
        /// 사용자가 "예"의 뜻을 안다. on/off를 모를 때(값 없는 토글)는 단정하지 않고 기본 문구로 떨어진다.</summary>
        [Test]
        public void MascotMode_SetCharacterAndToggleThink_SayWhatChanges()
        {
            var ch = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "set_character", "value", "루시아"));
            StringAssert.Contains("루시아", ch);
            StringAssert.Contains("말투", ch);

            StringAssert.Contains("켤까요", JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_think", "value", "on")));
            StringAssert.Contains("끌까요", JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_think", "value", "꺼줘")));

            // 관찰 모드는 "먼저 말을 건다"가 핵심 — 사용자가 무엇에 동의하는지 문장이 말해 준다.
            var obsOn = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_observe", "value", "on"));
            StringAssert.Contains("관찰 모드를 켤까요", obsOn);
            StringAssert.Contains("먼저 말을 걸어요", obsOn);
            StringAssert.Contains("끌까요", JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_observe", "value", "꺼줘")));

            // 값이 없으면 현재 상태의 반대라 켠다/끈다를 단정할 수 없다 — 기본 문구.
            var noValue = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_think"));
            StringAssert.DoesNotContain("켤까요", noValue);
            StringAssert.DoesNotContain("끌까요", noValue);
            StringAssert.Contains("mascot", noValue);

            var obsNoValue = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_observe"));
            StringAssert.DoesNotContain("켤까요", obsNoValue);
            StringAssert.DoesNotContain("끌까요", obsNoValue);
            StringAssert.Contains("mascot", obsNoValue);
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
