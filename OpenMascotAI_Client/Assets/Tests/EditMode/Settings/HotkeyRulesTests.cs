using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>전역 핫키 설정(보고서 F8/C9) — 스키마 기본값(옛 고정 키 유지)·키 입력 해석·표시·동작 사이 충돌·등록 실패 문구.</summary>
    public class HotkeyRulesTests
    {
        const int A = 0x41, M = 0x4D, S = 0x53, L = 0x4C, F5 = 0x74;
        static HotkeyCombo C(int mods, int key) => new HotkeyCombo(mods, key);

        // ── 스키마 ───────────────────────────────────────────────────────────

        [Test]
        public void Defaults_KeepTheOldFixedKeys_OthersOff()
        {
            var h = new AppSettings().hotkeys;
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), h.screenCapture, "화면 캡처 = Shift+Pause(예전 그대로)");
            Assert.AreEqual(C(0, HotkeyRules.VkPause), h.regionCapture, "영역 캡처 = Pause(예전 그대로)");
            Assert.IsTrue(h.micToggle.IsEmpty, "예전에 없던 핫키는 비어 있다(끔)");
            Assert.IsTrue(h.stopSpeaking.IsEmpty);
            Assert.IsTrue(h.openInput.IsEmpty);
        }

        [Test]
        public void OldFileWithoutSection_LoadsDefaults()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":5,\"misc\":{\"uiLanguage\":\"ko\"}}");
            s.Normalize();
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), s.hotkeys.screenCapture);
            Assert.AreEqual(C(0, HotkeyRules.VkPause), s.hotkeys.regionCapture);
            Assert.IsTrue(s.hotkeys.micToggle.IsEmpty);
        }

        [Test]
        public void PartialSection_KeepsDefaultsForMissingActions_AndClearedStaysCleared()
        {
            var s = JsonUtility.FromJson<AppSettings>(
                "{\"version\":5,\"hotkeys\":{\"regionCapture\":{\"modifiers\":0,\"key\":0},\"micToggle\":{\"modifiers\":6,\"key\":77}}}");
            s.Normalize();
            Assert.IsTrue(s.hotkeys.regionCapture.IsEmpty, "사용자가 지운 키는 지운 채로");
            Assert.AreEqual(C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, M), s.hotkeys.micToggle);
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), s.hotkeys.screenCapture, "파일에 없는 동작은 기본값");
        }

        [Test]
        public void Json_RoundTrips()
        {
            var s = new AppSettings();
            s.hotkeys.Set(HotkeyAction.OpenInput, C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, 0x49));
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.AreEqual(C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, 0x49), back.hotkeys.openInput);
            Assert.AreEqual(s.hotkeys.screenCapture, back.hotkeys.screenCapture);
        }

        [Test]
        public void GetSet_CoverEveryAction()
        {
            var h = new HotkeySettings();
            int key = 0x70;   // F1~F5 — 동작마다 다른 값
            foreach (var a in HotkeyRules.Actions)
                h.Set(a, C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, key++));
            key = 0x70;
            foreach (var a in HotkeyRules.Actions)
                Assert.AreEqual(C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, key++), h.Get(a), a.ToString());
            Assert.AreEqual(5, HotkeyRules.Actions.Length, "화면 캡처·영역 캡처·마이크·말 멈추기·입력창 열기");
        }

        [Test]
        public void Normalize_ClearsBrokenOrUnsafeValues()
        {
            var h = new HotkeySettings
            {
                screenCapture = C(0, A),                                     // 수식키 없는 글자 — 타이핑을 가로챈다
                regionCapture = C(HotkeyRules.ModCtrl, HotkeyRules.VkShift), // 수식키만
                micToggle = C(0x7FF0 | HotkeyRules.ModCtrl | HotkeyRules.ModShift, M),   // 모르는 비트는 걷어 낸다
                stopSpeaking = C(0, 0x7B),                                   // F12 — 디버거 예약
                openInput = C(HotkeyRules.ModCtrl, 999),                     // 범위 밖
            };
            h.Normalize();
            Assert.IsTrue(h.screenCapture.IsEmpty);
            Assert.IsTrue(h.regionCapture.IsEmpty);
            Assert.AreEqual(C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, M), h.micToggle);
            Assert.IsTrue(h.stopSpeaking.IsEmpty);
            Assert.IsTrue(h.openInput.IsEmpty);
        }

        [Test]
        public void Normalize_DuplicateCombo_KeepsTheFirstAction()
        {
            var h = new HotkeySettings();
            h.Set(HotkeyAction.StopSpeaking, C(HotkeyRules.ModShift, HotkeyRules.VkPause));   // 화면 캡처와 같은 조합(손으로 고친 파일)
            h.Normalize();
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), h.screenCapture);
            Assert.IsTrue(h.stopSpeaking.IsEmpty, "같은 조합은 한 동작만 — 뒤 동작을 비운다");
        }

        // ── 키 입력 해석 ───────────────────────────────────────────────────────

        [Test]
        public void Interpret_EscCancels_BackspaceOrDeleteClears()
        {
            Assert.AreEqual(HotkeyPressKind.Cancel, HotkeyRules.Interpret(HotkeyRules.VkEscape, false, false, false, false).Kind);
            Assert.AreEqual(HotkeyPressKind.Cancel, HotkeyRules.Interpret(HotkeyRules.VkEscape, true, true, false, false).Kind, "수식키와 함께여도 취소");
            Assert.AreEqual(HotkeyPressKind.Clear, HotkeyRules.Interpret(HotkeyRules.VkBack, false, false, false, false).Kind);
            Assert.AreEqual(HotkeyPressKind.Clear, HotkeyRules.Interpret(HotkeyRules.VkDelete, false, false, false, false).Kind);
        }

        [Test]
        public void Interpret_ModifierAloneOrImeKey_WaitsForMore()
        {
            foreach (int vk in new[] { HotkeyRules.VkShift, HotkeyRules.VkControl, HotkeyRules.VkMenu, 0xA0, 0xA3, 0xA5, HotkeyRules.VkLWin, HotkeyRules.VkRWin,
                                       0x15 /* 한/영 */, 0x19 /* 한자 */, 0x01 /* 마우스 */, HotkeyRules.VkCapital, HotkeyRules.VkNumLock, 0xE5 })
                Assert.AreEqual(HotkeyPressKind.Ignore, HotkeyRules.Interpret(vk, true, false, false, false).Kind, "0x" + vk.ToString("X2"));
        }

        [Test]
        public void Interpret_FreeKeys_WorkAlone()
        {
            var pause = HotkeyRules.Interpret(HotkeyRules.VkPause, false, false, false, false);
            Assert.AreEqual(HotkeyPressKind.Accept, pause.Kind);
            Assert.AreEqual(C(0, HotkeyRules.VkPause), pause.Combo);
            Assert.AreEqual(HotkeyPressKind.Accept, HotkeyRules.Interpret(HotkeyRules.VkScroll, false, false, false, false).Kind);
            Assert.AreEqual(HotkeyPressKind.Accept, HotkeyRules.Interpret(0x7C /* F13 */, false, false, false, false).Kind);
            var shiftPause = HotkeyRules.Interpret(HotkeyRules.VkPause, false, false, true, false);
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), shiftPause.Combo);
        }

        [Test]
        public void Interpret_TypingKeys_NeedTwoModifiersOrWin()
        {
            Assert.AreEqual(HotkeyRejectReason.NeedsModifiers, HotkeyRules.Interpret(A, false, false, false, false).Reason, "글자 하나");
            Assert.AreEqual(HotkeyRejectReason.NeedsModifiers, HotkeyRules.Interpret(S, true, false, false, false).Reason, "Ctrl+S는 저장 단축키");
            Assert.AreEqual(HotkeyRejectReason.NeedsModifiers, HotkeyRules.Interpret(F5, false, false, false, false).Reason, "F5는 새로 고침");
            Assert.AreEqual(HotkeyRejectReason.NeedsModifiers, HotkeyRules.Interpret(F5, false, false, true, false).Reason, "Shift 하나로는 부족");
            Assert.AreEqual(HotkeyPressKind.Reject, HotkeyRules.Interpret(0xAF /* 볼륨 */, false, false, false, false).Kind, "미디어 키를 가로채지 않는다");

            var ctrlShiftS = HotkeyRules.Interpret(S, true, false, true, false);
            Assert.AreEqual(HotkeyPressKind.Accept, ctrlShiftS.Kind);
            Assert.AreEqual(C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, S), ctrlShiftS.Combo);
            Assert.AreEqual(HotkeyPressKind.Accept, HotkeyRules.Interpret(M, false, false, false, true).Kind, "Win+M");
            Assert.AreEqual(HotkeyPressKind.Accept, HotkeyRules.Interpret(F5, true, true, false, false).Kind, "Ctrl+Alt+F5");
        }

        [Test]
        public void Interpret_ReservedCombos_AreRejected()
        {
            Assert.AreEqual(HotkeyRejectReason.Reserved, HotkeyRules.Interpret(0x7B /* F12 */, false, false, false, false).Reason);
            Assert.AreEqual(HotkeyRejectReason.Reserved, HotkeyRules.Interpret(0x7B, true, true, false, false).Reason, "F12는 조합으로도 예약");
            Assert.AreEqual(HotkeyRejectReason.Reserved, HotkeyRules.Interpret(L, false, false, false, true).Reason, "Win+L은 잠금");
            Assert.AreEqual(HotkeyPressKind.Accept, HotkeyRules.Interpret(L, false, false, true, true).Kind, "Win+Shift+L은 써도 된다");
        }

        // ── 키 입력받기 훑기(GetAsyncKeyState 비트) ─────────────────────────────

        /// <summary>
        /// 가짜 키보드 — GetAsyncKeyState처럼 최상위 비트 = 지금 눌림, 최하위 비트 = 직전 읽기 뒤 눌린 적 있음(읽으면 지워진다).
        /// Tap은 눌렀다 뗀 것이 두 번 읽는 사이에 끝난 경우다(Pause는 늘 이렇게 온다 — 눌림·뗌이 한꺼번에 처리된다).
        /// </summary>
        sealed class FakeKeys
        {
            readonly int[] _state = new int[256];
            public int Reads;
            public void Hold(int vk) => _state[vk] |= HotkeyRules.KeyStateHeld | HotkeyRules.KeyStateTapped;
            public void Release(int vk) => _state[vk] &= ~HotkeyRules.KeyStateHeld;
            public void Tap(int vk) => _state[vk] |= HotkeyRules.KeyStateTapped;
            public short Read(int vk)
            {
                Reads++;
                int s = _state[vk];
                _state[vk] = s & ~HotkeyRules.KeyStateTapped;
                return unchecked((short)s);
            }
        }

        static HotkeyPress Scan(FakeKeys keys, bool[] held) => HotkeyRules.ScanPress(keys.Read, held);

        [Test]
        public void IsNewPress_TapBitAlone_IsAPress_ButRepeatOrReleaseOfAHeldKeyIsNot()
        {
            short held = unchecked((short)HotkeyRules.KeyStateHeld);
            short heldTapped = unchecked((short)(HotkeyRules.KeyStateHeld | HotkeyRules.KeyStateTapped));
            short tapped = HotkeyRules.KeyStateTapped;
            Assert.IsTrue(HotkeyRules.IsNewPress(tapped, false), "Pause — 눌림·뗌이 두 읽기 사이에 끝나 최하위 비트만 남는다");
            Assert.IsTrue(HotkeyRules.IsNewPress(held, false));
            Assert.IsTrue(HotkeyRules.IsNewPress(heldTapped, false));
            Assert.IsFalse(HotkeyRules.IsNewPress(heldTapped, true), "누르고 있던 키의 자동 반복은 새 눌림이 아니다");
            Assert.IsFalse(HotkeyRules.IsNewPress(tapped, true), "누르고 있던 키를 뗀 직후(마지막 반복 비트)도 아니다");
            Assert.IsFalse(HotkeyRules.IsNewPress(0, false));
            Assert.IsTrue(HotkeyRules.IsHeld(held));
            Assert.IsFalse(HotkeyRules.IsHeld(tapped));
        }

        [Test]
        public void ScanPress_PauseTap_IsCaughtByTheTapBit()
        {
            var keys = new FakeKeys();
            var held = new bool[256];
            HotkeyRules.PrimeScan(keys.Read, held);
            Assert.AreEqual(HotkeyPressKind.Ignore, Scan(keys, held).Kind, "아무것도 안 눌렀다");
            keys.Tap(HotkeyRules.VkPause);
            var p = Scan(keys, held);
            Assert.AreEqual(HotkeyPressKind.Accept, p.Kind);
            Assert.AreEqual(C(0, HotkeyRules.VkPause), p.Combo, "기본 영역 캡처 키(Pause)를 행에서 다시 지정할 수 있다");
        }

        [Test]
        public void ScanPress_ShiftPause_ShiftHeld_OrTappedWithinTheSameFrame()
        {
            var keys = new FakeKeys();
            var held = new bool[256];
            keys.Hold(HotkeyRules.VkShift);
            keys.Hold(0xA0);   // VK_LSHIFT
            HotkeyRules.PrimeScan(keys.Read, held);
            keys.Tap(HotkeyRules.VkPause);
            var p = Scan(keys, held);
            Assert.AreEqual(HotkeyPressKind.Accept, p.Kind);
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), p.Combo, "기본 화면 캡처 키(Shift+Pause)");

            var quick = new FakeKeys();
            var held2 = new bool[256];
            HotkeyRules.PrimeScan(quick.Read, held2);
            quick.Tap(HotkeyRules.VkShift);   // 한 프레임 안에 Shift를 누르고 Pause를 친 뒤 Shift를 뗐다(프레임이 느릴 때)
            quick.Tap(0xA0);
            quick.Tap(HotkeyRules.VkPause);
            Assert.AreEqual(C(HotkeyRules.ModShift, HotkeyRules.VkPause), Scan(quick, held2).Combo, "같은 프레임에 눌렸다 뗀 Shift도 빠지지 않는다");

            var modOnly = new FakeKeys();
            var held3 = new bool[256];
            HotkeyRules.PrimeScan(modOnly.Read, held3);
            modOnly.Tap(HotkeyRules.VkShift);
            Assert.AreEqual(HotkeyPressKind.Ignore, Scan(modOnly, held3).Kind, "수식키만이면 다음 키를 기다린다");
        }

        [Test]
        public void ScanPress_KeyHeldBeforeCapture_CountsOnlyAfterReleaseAndPressAgain()
        {
            var keys = new FakeKeys();
            var held = new bool[256];
            keys.Hold(HotkeyRules.VkF13);
            HotkeyRules.PrimeScan(keys.Read, held);
            keys.Tap(HotkeyRules.VkF13);   // 누르고 있는 동안의 자동 반복
            Assert.AreEqual(HotkeyPressKind.Ignore, Scan(keys, held).Kind, "입력받기 전부터 누르고 있던 키");
            keys.Release(HotkeyRules.VkF13);
            keys.Tap(HotkeyRules.VkF13);   // 떼기 직전 마지막 반복 비트
            Assert.AreEqual(HotkeyPressKind.Ignore, Scan(keys, held).Kind, "뗀 것은 새 눌림이 아니다");
            keys.Tap(HotkeyRules.VkF13);
            Assert.AreEqual(C(0, HotkeyRules.VkF13), Scan(keys, held).Combo, "다시 누르면 받는다");
        }

        [Test]
        public void ScanPress_ReadsEveryKey_SoNoTapBitLingers_AndSkipsImeKeys()
        {
            var keys = new FakeKeys();
            var held = new bool[256];
            HotkeyRules.PrimeScan(keys.Read, held);
            keys.Reads = 0;
            keys.Tap(0x15);   // 한/영 — 무시 키는 건너뛴다
            keys.Tap(HotkeyRules.VkF13);
            keys.Tap(HotkeyRules.VkF24);
            Assert.AreEqual(C(0, HotkeyRules.VkF13), Scan(keys, held).Combo, "무시 키 다음의 첫 일반 키");
            Assert.AreEqual(HotkeyRules.ScanLastVk - HotkeyRules.ScanFirstVk + 1, keys.Reads, "찾은 뒤에도 끝까지 읽어 최하위 비트를 비운다");
            Assert.AreEqual(HotkeyPressKind.Ignore, Scan(keys, held).Kind, "같은 프레임의 다른 키가 다음 훑기에 남지 않는다");
        }

        [Test]
        public void ScanPress_EscTapCancels_BackspaceTapClears()
        {
            var keys = new FakeKeys();
            var held = new bool[256];
            HotkeyRules.PrimeScan(keys.Read, held);
            keys.Tap(HotkeyRules.VkEscape);
            Assert.AreEqual(HotkeyPressKind.Cancel, Scan(keys, held).Kind);
            keys.Tap(HotkeyRules.VkBack);
            Assert.AreEqual(HotkeyPressKind.Clear, Scan(keys, held).Kind);
        }

        // ── 표시 ─────────────────────────────────────────────────────────────

        [Test]
        public void Format_ModifierOrderThenKey()
        {
            Assert.AreEqual("Ctrl+Alt+Shift+Win+S", HotkeyRules.Format(C(HotkeyRules.ModWin | HotkeyRules.ModShift | HotkeyRules.ModAlt | HotkeyRules.ModCtrl, S)));
            Assert.AreEqual("Shift+Pause", HotkeyRules.Format(C(HotkeyRules.ModShift, HotkeyRules.VkPause)));
            Assert.AreEqual("Pause", HotkeyRules.Format(C(0, HotkeyRules.VkPause)));
            Assert.AreEqual("", HotkeyRules.Format(default(HotkeyCombo)), "빈 조합은 빈 문자열(화면은 ComboLabel의 '없음')");
        }

        [TestCase(0x41, "A")]
        [TestCase(0x5A, "Z")]
        [TestCase(0x30, "0")]
        [TestCase(0x70, "F1")]
        [TestCase(0x87, "F24")]
        [TestCase(0x60, "Num 0")]
        [TestCase(0x6B, "Num +")]
        [TestCase(0x91, "ScrollLock")]
        [TestCase(0x20, "Space")]
        [TestCase(0x0D, "Enter")]
        [TestCase(0x25, "Left")]
        [TestCase(0x21, "PageUp")]
        [TestCase(0xBC, ",")]
        [TestCase(0xC0, "`")]
        [TestCase(0xDC, "\\")]
        [TestCase(0xB3, "PlayPause")]
        public void KeyName_IsKeyboardLabel(int vk, string expected) => Assert.AreEqual(expected, HotkeyRules.KeyName(vk));

        [Test]
        public void KeyName_Unknown_ShowsCode() => Assert.AreEqual("0xE9", HotkeyRules.KeyName(0xE9));

        [Test]
        public void ComboLabel_EmptyIsNone() => Assert.AreEqual("없음", HotkeyRules.ComboLabel(default(HotkeyCombo)));

        [Test]
        public void ActionNames_AreDistinct_AndHaveNoPersonalNames()
        {
            var names = HotkeyRules.Actions.Select(HotkeyRules.ActionName).ToList();
            CollectionAssert.AllItemsAreUnique(names);
            Assert.AreEqual("화면 캡처", HotkeyRules.ActionName(HotkeyAction.ScreenCapture), "트레이 항목과 같은 이름");
            foreach (var n in names)
            {
                Assert.IsFalse(string.IsNullOrEmpty(n));
                StringAssert.DoesNotContain("루시아", n);
                StringAssert.DoesNotContain("멜리사", n);
            }
        }

        // ── 충돌·실패 ─────────────────────────────────────────────────────────

        [Test]
        public void TryFindConflict_OtherActionWithSameCombo()
        {
            var h = new HotkeySettings();
            h.Set(HotkeyAction.MicToggle, C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, M));
            Assert.IsTrue(HotkeyRules.TryFindConflict(h, HotkeyAction.OpenInput, C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, M), out var other));
            Assert.AreEqual(HotkeyAction.MicToggle, other);
            Assert.IsTrue(HotkeyRules.TryFindConflict(h, HotkeyAction.StopSpeaking, C(0, HotkeyRules.VkPause), out other), "기본값과도 겹침을 본다");
            Assert.AreEqual(HotkeyAction.RegionCapture, other);
            Assert.IsFalse(HotkeyRules.TryFindConflict(h, HotkeyAction.MicToggle, C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, M), out _), "자기 자신은 충돌이 아니다");
            Assert.IsFalse(HotkeyRules.TryFindConflict(h, HotkeyAction.OpenInput, C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, M), out _), "수식키가 다르면 다른 조합");
            Assert.IsFalse(HotkeyRules.TryFindConflict(h, HotkeyAction.OpenInput, default(HotkeyCombo), out _), "빈 조합끼리는 충돌이 아니다");
        }

        [Test]
        public void Texts_SayItInPlainWords()
        {
            StringAssert.Contains("다른 프로그램", HotkeyRules.FailureText(HotkeyRules.ErrorAlreadyRegistered));
            StringAssert.Contains("87", HotkeyRules.FailureText(87), "모르는 실패는 코드를 남긴다");
            StringAssert.Contains("마이크", HotkeyRules.ConflictText(HotkeyAction.MicToggle));
            Assert.IsFalse(string.IsNullOrEmpty(HotkeyRules.RejectText(HotkeyRejectReason.NeedsModifiers)));
            Assert.IsFalse(string.IsNullOrEmpty(HotkeyRules.RejectText(HotkeyRejectReason.Reserved)));
        }

        [Test]
        public void RowStatus_PendingFailedOrQuiet()
        {
            var combo = C(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, M);
            var ok = new HotkeyRegistration(HotkeyAction.MicToggle, combo, true, 0);
            var failed = new HotkeyRegistration(HotkeyAction.MicToggle, combo, false, HotkeyRules.ErrorAlreadyRegistered);
            Assert.AreEqual("", HotkeyRules.RowStatus(combo, true, ok, out bool w));
            Assert.IsFalse(w, "등록됐으면 조용히");
            StringAssert.Contains("다른 프로그램", HotkeyRules.RowStatus(combo, true, failed, out w));
            Assert.IsTrue(w, "실패는 경고 색");
            Assert.AreEqual("확인을 누르면 적용돼요", HotkeyRules.RowStatus(C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, M), true, failed, out w), "바꾼 뒤 확인 전");
            Assert.IsFalse(w);
            Assert.AreEqual("", HotkeyRules.RowStatus(default(HotkeyCombo), true, failed, out _), "비운 행");
            Assert.AreEqual("", HotkeyRules.RowStatus(combo, false, default(HotkeyRegistration), out _), "등록 결과를 모르면(에디터·기동 전) 아무것도 적지 않는다");
            Assert.IsTrue(failed.Failed);
            Assert.IsFalse(new HotkeyRegistration(HotkeyAction.OpenInput, default(HotkeyCombo), false, 0).Failed, "빈 조합은 실패가 아니다");
        }

        [Test]
        public void NativeModifiers_AddNoRepeat()
        {
            int native = HotkeyRules.NativeModifiers(C(HotkeyRules.ModCtrl | HotkeyRules.ModShift, S));
            Assert.AreEqual(HotkeyRules.ModCtrl | HotkeyRules.ModShift | HotkeyRules.ModNoRepeat, native, "누르고 있어도 한 번만(마이크 토글이 깜빡이지 않게)");
        }

        // ── 눌림 버퍼 ──────────────────────────────────────────────────────────

        [Test]
        public void PressBuffer_TakeConsumesOnce_AndCoalescesRepeats()
        {
            var b = new HotkeyPressBuffer();
            Assert.IsFalse(b.Any);
            b.Request(HotkeyAction.MicToggle);
            b.Request(HotkeyAction.MicToggle);
            b.Request(HotkeyAction.ScreenCapture);
            Assert.IsTrue(b.Any);
            Assert.IsTrue(b.Take(HotkeyAction.MicToggle));
            Assert.IsFalse(b.Take(HotkeyAction.MicToggle), "두 번 눌러도 한 번으로 합친다");
            Assert.IsFalse(b.Take(HotkeyAction.OpenInput));
            b.Clear();
            Assert.IsFalse(b.Take(HotkeyAction.ScreenCapture), "비우면 남은 눌림도 버린다");
            Assert.IsFalse(b.Any);
        }
    }
}
