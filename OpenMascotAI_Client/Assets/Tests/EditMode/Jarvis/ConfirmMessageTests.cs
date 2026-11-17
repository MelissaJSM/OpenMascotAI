using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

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
            StringAssert.Contains("강제 종료", JarvisDispatcher.BuildConfirmMessage("kill_process", A("name_or_pid", "notepad")));
        }

        /// <summary>C8·결정 G5 — 전원 동작은 원시 값('sleep'·'shutdown')이 아니라 사람 말로 물어본다.</summary>
        [Test]
        public void Power_UsesHumanWording_NotRawAction()
        {
            StringAssert.Contains("끌까요", JarvisDispatcher.BuildConfirmMessage("power", A("action", "shutdown")));
            StringAssert.Contains("절전", JarvisDispatcher.BuildConfirmMessage("power", A("action", "sleep")));
            StringAssert.Contains("최대 절전", JarvisDispatcher.BuildConfirmMessage("power", A("action", "hibernate")));
            StringAssert.Contains("다시 시작", JarvisDispatcher.BuildConfirmMessage("power", A("action", "restart")));
            StringAssert.Contains("잠", JarvisDispatcher.BuildConfirmMessage("power", A("action", "lock")));
            StringAssert.Contains("로그아웃", JarvisDispatcher.BuildConfirmMessage("power", A("action", "sign_out")));
            // 원시 값이 그대로 새어 나오지 않는다.
            StringAssert.DoesNotContain("sleep", JarvisDispatcher.BuildConfirmMessage("power", A("action", "sleep")));
            StringAssert.DoesNotContain("shutdown", JarvisDispatcher.BuildConfirmMessage("power", A("action", "shutdown")));
        }

        [Test]
        public void Input_ShowsWhatWillBeTyped_Trimmed()
        {
            var msg = JarvisDispatcher.BuildConfirmMessage("type_text", A("text", new string('가', 200)));
            StringAssert.Contains("…", msg);           // 60자에서 끊는다
            Assert.Less(msg.Length, 200);
            StringAssert.Contains("ctrl+s", JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s")));
        }

        /// <summary>
        /// 검토(최종) 2 — 쓰기·복사·이동 확인은 왜 묻는지 말한다: 새 실행·스크립트 파일 / 보호 위치 / 기존 파일 덮어쓰기 / 새 파일.
        /// 새 파일인데 "덮어쓸까요"라고 묻던 것을 고친다(서버만 확인을 요청한 경우 클라 그룹은 없다).
        /// </summary>
        [Test]
        public void WriteCopyMove_SayWhyTheyAsk()
        {
            var ps = JarvisRiskGroups.Powershell; var ow = JarvisRiskGroups.FileOverwrite;
            var w1 = JarvisDispatcher.BuildConfirmMessage("write_text_file", A("path", "run.bat"), ps);
            StringAssert.Contains("run.bat", w1); StringAssert.Contains("실행", w1); StringAssert.DoesNotContain("덮어", w1);
            var w2 = JarvisDispatcher.BuildConfirmMessage("write_text_file", A("path", @"C:\Startup\note.txt"), ps);
            StringAssert.Contains("보호 위치", w2); StringAssert.DoesNotContain("덮어", w2);
            StringAssert.Contains("덮어쓸까요", JarvisDispatcher.BuildConfirmMessage("write_text_file", A("path", "a.txt"), ow));
            var w4 = JarvisDispatcher.BuildConfirmMessage("write_text_file", A("path", "new.txt"));
            StringAssert.Contains("새 파일", w4); StringAssert.DoesNotContain("덮어", w4);

            StringAssert.Contains("실행", JarvisDispatcher.BuildConfirmMessage("copy", A("src", "a", "dst", "x.exe"), ps));
            StringAssert.Contains("보호 위치", JarvisDispatcher.BuildConfirmMessage("move", A("src", "a", "dst", @"C:\Startup\x.txt"), ps));
            StringAssert.Contains("덮어쓸까요", JarvisDispatcher.BuildConfirmMessage("copy", A("src", "a", "dst", "b.txt"), ow));

            // rename·unzip도 도구 이름(기본 문장) 대신 사유를 말한다
            var r = JarvisDispatcher.BuildConfirmMessage("rename", A("path", "a.txt", "new_name", "run.bat"), ps);
            StringAssert.Contains("run.bat", r); StringAssert.DoesNotContain("'rename'", r);
            StringAssert.Contains("보호 위치", JarvisDispatcher.BuildConfirmMessage("rename", A("path", @"C:\Startup\a.txt", "new_name", "b.txt"), ps));
            StringAssert.Contains("보호 위치", JarvisDispatcher.BuildConfirmMessage("unzip", A("src", "a.zip", "dst", @"C:\Startup\x"), ps));
            StringAssert.Contains("덮어", JarvisDispatcher.BuildConfirmMessage("unzip", A("src", "a.zip", "dst", "out"), ow));
        }

        /// <summary>검토(최종) 5 — send_hotkey도 window 인자가 있으면 대상 창 이름을 보여 준다(C17).</summary>
        [Test]
        public void SendHotkey_NamesTargetWindow_WhenGiven()
        {
            var m = JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s", "window", "메모장"));
            StringAssert.Contains("메모장", m); StringAssert.Contains("ctrl+s", m);
            StringAssert.DoesNotContain("메모장", JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s")));
        }

        /// <summary>C17 — window 인자가 있으면 "활성 창"이 아니라 대상 창 이름을 보여 준다.</summary>
        [Test]
        public void Input_NamesTargetWindow_WhenGiven()
        {
            var withWindow = JarvisDispatcher.BuildConfirmMessage("type_text", A("text", "안녕", "window", "메모장"));
            StringAssert.Contains("메모장", withWindow);
            StringAssert.DoesNotContain("활성 창", withWindow);
            var active = JarvisDispatcher.BuildConfirmMessage("type_text", A("text", "안녕"));
            StringAssert.Contains("활성 창", active);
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
            // 화면 이름은 용어 사전의 '캐릭터 앱'(옛 '마스코트' — 캐릭터 앱 C10, C9 검토 후속)
            Assert.That(quit, Is.EqualTo("지금 캐릭터 앱을 종료할까요? 다시 부르려면 바탕화면에서 직접 실행해야 해요."));
            Assert.That(restart, Is.EqualTo("캐릭터 앱을 다시 시작할까요?"));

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

            // 관찰 모드(화면 이름 '리얼톡', C16 표기 통일)는 "먼저 말을 건다"가 핵심 — 사용자가 무엇에 동의하는지 문장이 말해 준다.
            var obsOn = JarvisDispatcher.BuildConfirmMessage("mascot", A("action", "toggle_observe", "value", "on"));
            StringAssert.Contains("리얼톡을 켤까요", obsOn);
            StringAssert.DoesNotContain("관찰 모드", obsOn, "트레이·기타 탭과 같은 이름(리얼톡)으로 묻는다");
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

        /// <summary>
        /// view_file(보고서 F21) — 서버 risk가 safe라 K5 규칙(JarvisRiskPolicy.ShouldConfirm)으로는 확인 없이 실행되지만, 서버가 확인을 요청하는 경우를 위해
        /// 사유별 문장(K5 BuildConfirmMessage 구조)을 둔다 — 원시 도구 이름 대신 무엇을 보여 주는지 말한다.
        /// </summary>
        [Test]
        public void ViewFile_AsksToShowTheFile()
        {
            var msg = JarvisDispatcher.BuildConfirmMessage("view_file", A("path", @"바탕화면\고양이.png"));
            StringAssert.Contains("고양이.png", msg);
            StringAssert.Contains("보여 줄까요", msg);
            StringAssert.DoesNotContain("view_file", msg);
        }

        /// <summary>단축키·키 이름은 사용자 값이라 받침을 알 수 없다 — 같은 파일의 다른 확인 글처럼 '을(를)'(C4cd 검토 후속, 캐릭터 앱 C9 — 전에는 "'alt+tab'를").</summary>
        [Test]
        public void HotkeyAndKey_UseTheParticleThatFitsAnyName()
        {
            var hotkey = JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "alt+tab"));
            var toWindow = JarvisDispatcher.BuildConfirmMessage("send_hotkey", A("keys", "ctrl+s", "window", "메모장"));
            var key = JarvisDispatcher.BuildConfirmMessage("press_key", A("key", "enter"));
            StringAssert.Contains("'alt+tab'을(를)", hotkey);
            StringAssert.Contains("'ctrl+s'을(를)", toWindow);
            StringAssert.Contains("'메모장' 창에", toWindow);
            StringAssert.Contains("'enter'을(를)", key);
            foreach (var msg in new[] { hotkey, toWindow, key })
                StringAssert.DoesNotContain("'를", msg, "받침을 모르는 이름 뒤에 '를'만 붙이지 않는다");
        }

        /// <summary>
        /// 점검 2026-11-17 T1 — 예약 종료·재시작의 확인 문장은 언제 꺼지는지를 보인다. "컴퓨터를 끌까요?"만으로는 모델이 넣은 시간(2시간 → 720초)이
        /// 보이지 않아 사용자가 걸러 낼 수 없었다.
        /// </summary>
        [Test]
        public void Power_DelayedShutdown_ShowsWhen()
        {
            var twelve = JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "shutdown", ["delay_sec"] = 720.0 }));
            StringAssert.Contains("12분 뒤에 컴퓨터를 끌까요", twelve);
            var twoHours = JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "restart", ["delay_sec"] = 7200.0 }));
            StringAssert.Contains("2시간 뒤에 컴퓨터를 다시 시작할까요", twoHours);
            // 지연이 없거나 지연이 뜻 없는 동작(잠금·절전)은 종전 문장
            StringAssert.StartsWith("컴퓨터를 끌까요", JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "shutdown", ["delay_sec"] = 0.0 })));
            StringAssert.StartsWith("컴퓨터를 잠글까요", JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "lock", ["delay_sec"] = 600.0 })));
        }

        [TestCase(45, "45초")]
        [TestCase(60, "1분")]
        [TestCase(90, "1분 30초")]
        [TestCase(720, "12분")]
        [TestCase(3600, "1시간")]
        [TestCase(5400, "1시간 30분")]
        [TestCase(86400, "24시간")]
        [TestCase(-5, "0초")]
        public void DelayText_DropsZeroUnits(int seconds, string expected) => Assert.AreEqual(expected, JarvisDispatcher.DelayText(seconds));

        [Test]
        public void UnknownTool_FallsBackToNameAndArgs()
        {
            var msg = JarvisDispatcher.BuildConfirmMessage("some_new_tool", A("k", "v"));
            StringAssert.Contains("some_new_tool", msg);
            StringAssert.Contains("k=v", msg);
        }
    }
}
