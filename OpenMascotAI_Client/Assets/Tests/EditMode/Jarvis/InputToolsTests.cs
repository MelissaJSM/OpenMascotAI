using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Native;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 입력 도구(type_text·send_hotkey)의 실패 보고(D29) — 지정한 창을 못 찾거나 앞으로 가져오지 못하면 글자를 보내지 않고 실패로 알린다.
    /// 전에는 창을 못 찾아도 그냥 입력해, 글자가 엉뚱한 활성 창에 들어가고 모델은 "입력했어요"라고 했다.
    /// 창 조회·포커스·키 입력은 가짜 창구(InputPort)로 바꿔 실제 키보드를 건드리지 않는다.
    /// </summary>
    public class InputToolsTests
    {
        static readonly IntPtr Target = new IntPtr(1001), Other = new IntPtr(2002);

        /// <summary>가짜 창구 — 창 목록 대신 사전, 포커스는 기록만, 입력은 목록에 쌓는다.</summary>
        sealed class Fake
        {
            public readonly Dictionary<string, Win32.WindowInfo> Windows = new Dictionary<string, Win32.WindowInfo>();
            public IntPtr ForegroundAfterFocus = Target;
            public IntPtr Foreground = Other;
            public readonly List<string> Typed = new List<string>();
            public readonly List<string> Chords = new List<string>();
            public readonly List<IntPtr> Focused = new List<IntPtr>();
            public bool TypeResult = true;
            public int FindCalls;

            public InputPort Port() => new InputPort
            {
                FindWindow = name => { FindCalls++; return Windows.TryGetValue(name, out var w) ? w : null; },
                Focus = h => { Focused.Add(h); Foreground = ForegroundAfterFocus; },
                Foreground = () => Foreground,
                PidOf = h => h == Target ? 10 : h == new IntPtr(1003) ? 10 : 20,
                Sleep = _ => { },
                TypeText = s => { Typed.Add(s); return TypeResult; },
                SendChord = vks => Chords.Add(string.Join("+", vks)),
                Tap = vk => Chords.Add(vk.ToString()),
            };
        }

        static Fake WithNotepad()
        {
            var f = new Fake();
            f.Windows["메모장"] = new Win32.WindowInfo { Handle = Target, Title = "제목 없음 - 메모장", Pid = 10, Process = "notepad" };
            return f;
        }

        static ToolOutcome Run(InputPort port, string tool, Dictionary<string, object> args)
        {
            IJarvisTool t = null;
            foreach (var x in InputTools.Create(port)) if (x.Name == tool) t = x;
            Assert.IsNotNull(t, tool + " 도구 없음");
            return Task.Run(() => t.RunAsync(new ToolArgs(args), null, CancellationToken.None)).GetAwaiter().GetResult();
        }

        [Test]
        public void TypeText_WindowNotFound_FailsWithoutTyping()
        {
            var f = WithNotepad();
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "안녕", ["window"] = "없는창" });
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("window_not_found", r.Error);
            StringAssert.Contains("없는창", r.Output, "어느 창을 못 찾았는지 사유에 적는다");
            Assert.IsEmpty(f.Typed, "엉뚱한 활성 창에 입력하면 안 된다");
            Assert.IsEmpty(f.Focused);
        }

        [Test]
        public void TypeText_FocusDidNotStick_FailsWithoutTyping()
        {
            // 포그라운드 전환이 거부되면(다른 앱이 입력을 쥐고 있음 등) 전경 창은 그대로 다른 창이다 — 입력하지 않는다.
            var f = WithNotepad();
            f.ForegroundAfterFocus = Other;
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "abc", ["window"] = "메모장" });
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("focus_failed", r.Error);
            Assert.IsEmpty(f.Typed);
            CollectionAssert.AreEqual(new[] { Target }, f.Focused, "앞으로 가져오기는 시도했다");
        }

        [Test]
        public void TypeText_ForegroundIsOwnedDialogOfTarget_StillTypes()
        {
            // 대상 앱이 앞으로 오면서 자기 대화상자를 띄운 경우 — 같은 프로세스의 창이면 대상이 맞다.
            var f = WithNotepad();
            f.ForegroundAfterFocus = new IntPtr(1003);   // PidOf → 10(대상과 같은 프로세스)
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "abc", ["window"] = "메모장" });
            Assert.IsTrue(r.Ok, r.Error + " " + r.Output);
            CollectionAssert.AreEqual(new[] { "abc" }, f.Typed);
        }

        [Test]
        public void TypeText_TargetFound_TypesAndSucceeds()
        {
            var f = WithNotepad();
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "abc", ["window"] = "메모장" });
            Assert.IsTrue(r.Ok, r.Error + " " + r.Output);
            CollectionAssert.AreEqual(new[] { "abc" }, f.Typed);
            CollectionAssert.AreEqual(new[] { Target }, f.Focused);
        }

        [Test]
        public void TypeText_NoWindow_TypesIntoActiveWindow_WithoutLookup()
        {
            // window를 안 주면 활성 창에 입력하는 것이 도구 설계다(설명: "active (or named) window") — 창 조회도 하지 않는다.
            var f = WithNotepad();
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "abc" });
            Assert.IsTrue(r.Ok);
            Assert.AreEqual(0, f.FindCalls);
            CollectionAssert.AreEqual(new[] { "abc" }, f.Typed);
        }

        [Test]
        public void TypeText_InputRejected_ReportsFailure()
        {
            // SendInput이 막히면(관리자 권한 창 등 UIPI) 하나도 들어가지 않는다 — 성공이라고 하지 않는다.
            var f = WithNotepad();
            f.TypeResult = false;
            var r = Run(f.Port(), "type_text", new Dictionary<string, object> { ["text"] = "abc", ["window"] = "메모장" });
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("input_blocked", r.Error);
        }

        [Test]
        public void SendHotkey_WindowNotFound_FailsWithoutKeys()
        {
            var f = WithNotepad();
            var r = Run(f.Port(), "send_hotkey", new Dictionary<string, object> { ["keys"] = "ctrl+s", ["window"] = "없는창" });
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("window_not_found", r.Error);
            Assert.IsEmpty(f.Chords);
        }

        [Test]
        public void SendHotkey_TargetFound_SendsChord()
        {
            var f = WithNotepad();
            var r = Run(f.Port(), "send_hotkey", new Dictionary<string, object> { ["keys"] = "ctrl+s", ["window"] = "메모장" });
            Assert.IsTrue(r.Ok, r.Error + " " + r.Output);
            Assert.AreEqual(1, f.Chords.Count);
        }

        [Test]
        public void SendHotkey_Dangerous_StillRefusedBeforeLookup()
        {
            var f = WithNotepad();
            var r = Run(f.Port(), "send_hotkey", new Dictionary<string, object> { ["keys"] = "alt+f4", ["window"] = "메모장" });
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("refused", r.Error);
            Assert.IsEmpty(f.Focused);
            Assert.IsEmpty(f.Chords);
        }

        // ── Win32.TypeUnicode 누름·뗌 짝(K3 검토) ──

        [Test]
        public void TypeUnicode_SendsKeyUp_EvenWhenKeyDownFails()
        {
            // 누름이 막혀도 뗌은 보낸다 — 일부만 들어간 누름이 눌린 채로 남지 않게. 실패한 글자에서 멈추고 false.
            var sent = new List<string>();
            bool ok = Win32.TypeUnicode("ab", (ch, keyUp) => { sent.Add(ch + (keyUp ? " up" : " down")); return keyUp; });
            Assert.IsFalse(ok);
            CollectionAssert.AreEqual(new[] { "a down", "a up" }, sent);
        }

        [Test]
        public void TypeUnicode_KeyUpFails_IsFalse_AndStops()
        {
            var sent = new List<string>();
            bool ok = Win32.TypeUnicode("ab", (ch, keyUp) => { sent.Add(ch + (keyUp ? " up" : " down")); return !keyUp; });
            Assert.IsFalse(ok);
            CollectionAssert.AreEqual(new[] { "a down", "a up" }, sent);
        }

        [Test]
        public void TypeUnicode_AllSent_IsTrue_InPairs()
        {
            var sent = new List<string>();
            Assert.IsTrue(Win32.TypeUnicode("가b", (ch, keyUp) => { sent.Add(ch + (keyUp ? " up" : " down")); return true; }));
            CollectionAssert.AreEqual(new[] { "가 down", "가 up", "b down", "b up" }, sent);
        }

        [Test]
        public void TypeUnicode_Empty_IsTrue_SendsNothing()
        {
            int calls = 0;
            Assert.IsTrue(Win32.TypeUnicode("", (ch, keyUp) => { calls++; return true; }));
            Assert.IsTrue(Win32.TypeUnicode(null, (ch, keyUp) => { calls++; return true; }));
            Assert.AreEqual(0, calls);
        }
    }
}
