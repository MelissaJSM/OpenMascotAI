using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Diagnostics.Tests
{
    public class DebugTabModelTests
    {
        static readonly DateTime T0 = new DateTime(2026, 8, 21, 12, 1, 3, 120);

        [Test] public void FormatFps_ZeroOrNegative_IsDash()
        {
            Assert.AreEqual("—", DebugTabModel.FormatFps(0f));
            Assert.AreEqual("—", DebugTabModel.FormatFps(-1f));
        }
        [Test] public void FormatFps_Sixty() => Assert.AreEqual("60 (16.7 ms)", DebugTabModel.FormatFps(1f / 60f));
        [Test] public void FormatMemory_Megabytes()
            => Assert.AreEqual("할당 412 MB / 관리힙 38 MB", DebugTabModel.FormatMemory(412L * 1024 * 1024 + 1, 38L * 1024 * 1024));
        [Test] public void FormatCharacter_EmptyId_IsDash()
        {
            Assert.AreEqual("—", DebugTabModel.FormatCharacter("", "Live2D"));
            Assert.AreEqual("haru (Live2D)", DebugTabModel.FormatCharacter("haru", "Live2D"));
        }
        [Test] public void FormatPositionScale()
        {
            Assert.AreEqual("—", DebugTabModel.FormatPositionScale(false, 0, 0, 1));
            Assert.AreEqual("(120.0, -40.0)  ×1.25", DebugTabModel.FormatPositionScale(true, 120f, -40f, 1.25f));
        }
        [Test] public void FormatScreenBounds()
        {
            Assert.AreEqual("—", DebugTabModel.FormatScreenBounds(false, 0, 0, 0, 0));
            Assert.AreEqual("x 312~688, y 80~720", DebugTabModel.FormatScreenBounds(true, 312.4f, 688f, 80f, 720f));
        }
        [Test] public void FormatFocus()
        {
            Assert.AreEqual("—", DebugTabModel.FormatFocus(null));
            Assert.AreEqual("프로그램 집중 모드", DebugTabModel.FormatFocus(true));
            Assert.AreEqual("윈도우 집중 모드", DebugTabModel.FormatFocus(false));
        }
        [Test] public void FormatMouse() => Assert.AreEqual("(812, 433)  캐릭터 위: 예", DebugTabModel.FormatMouse(812, 433, true));
        [Test] public void FormatHitPart_Empty_IsDash()
        {
            Assert.AreEqual("—", DebugTabModel.FormatHitPart(null));
            Assert.AreEqual("HitAreaHead", DebugTabModel.FormatHitPart("HitAreaHead"));
        }

        [Test] public void FormatLine_TimeTagMessage_NewlinesFlattened()
        {
            var e = new DebugLogEntry(T0, DebugLogLevel.Warning, "a\r\nb");
            Assert.AreEqual("12:01:03.120 [W] a b", DebugTabModel.FormatLine(e));
        }
        [Test] public void FormatLine_TruncatesTo300Chars()
        {
            var e = new DebugLogEntry(T0, DebugLogLevel.Log, new string('x', 400));
            var line = DebugTabModel.FormatLine(e);
            var msg = line.Substring("12:01:03.120 [L] ".Length);
            Assert.AreEqual(DebugTabModel.MaxLineChars, msg.Length);
            Assert.IsTrue(msg.EndsWith("…"));
        }
        [Test] public void RenderRichText_Empty_Placeholder() => Assert.AreEqual("(기록 없음)", DebugTabModel.RenderRichText(new List<DebugLogEntry>()));
        [Test] public void WarningText_SaysChatMayBeInside()
        {
            // 개발자 도구 탭 맨 위 경고(공통 §4-1·스펙 2026-10-16 §3-8 — 캐릭터 앱 C4d)
            Assert.AreEqual("문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요.", DebugTabModel.WarningText);
        }
        [Test] public void RenderRichText_KeepsLatest200_WithLevelColor()
        {
            var list = new List<DebugLogEntry>();
            for (int i = 0; i < 250; i++) list.Add(new DebugLogEntry(T0, DebugLogLevel.Error, "m" + i));
            var s = DebugTabModel.RenderRichText(list);
            Assert.IsFalse(s.Contains("] m49<"));
            Assert.IsTrue(s.Contains("] m50<"));
            Assert.IsTrue(s.Contains("] m249<"));
            Assert.AreEqual(200, s.Split('\n').Length - 1);
            Assert.IsTrue(s.StartsWith("<color=#" + DebugTabModel.ErrorHex + ">"));
        }
        [Test] public void RenderRichText_EscapesAngleBrackets()
        {
            var s = DebugTabModel.RenderRichText(new List<DebugLogEntry> { new DebugLogEntry(T0, DebugLogLevel.Log, "<b>x</b>") });
            Assert.IsFalse(s.Contains("<b>"));
            Assert.IsTrue(s.Contains("b>x"));
        }
        [Test] public void RenderRichText_ExactlyMaxLines_NoTrimming()
        {
            var list = new List<DebugLogEntry>();
            for (int i = 0; i < DebugTabModel.MaxLines; i++) list.Add(new DebugLogEntry(T0, DebugLogLevel.Log, "m" + i));
            var s = DebugTabModel.RenderRichText(list);
            Assert.IsTrue(s.Contains("] m0<"));
            Assert.AreEqual(DebugTabModel.MaxLines, s.Split('\n').Length - 1);
        }
        [Test] public void RenderRichText_TotalCharBudget_DropsOldestLines()
        {
            // 한 줄 ≈ 17(접두) + 300 = 317자 → 14000/317 ≈ 44줄만 남아야 한다
            var list = new List<DebugLogEntry>();
            for (int i = 0; i < 100; i++) list.Add(new DebugLogEntry(T0, DebugLogLevel.Log, i.ToString("000") + new string('x', 297)));
            var s = DebugTabModel.RenderRichText(list);
            int lines = s.Split('\n').Length - 1;
            Assert.Less(lines, 100);
            Assert.IsTrue(s.Contains("] 099x"));                     // 최신은 항상 포함
            Assert.IsFalse(s.Contains("] 000x"));                    // 가장 오래된 줄은 탈락
            Assert.LessOrEqual(lines * 317, DebugTabModel.MaxTotalChars);
            Assert.Greater((lines + 1) * 317, DebugTabModel.MaxTotalChars);   // 예산에 딱 맞게 채운다
        }
        [Test] public void RenderRichText_NullList_Placeholder() => Assert.AreEqual(DebugTabModel.EmptyText, DebugTabModel.RenderRichText(null));
        [Test] public void RenderRichText_EscapeInsertsZeroWidthSpace()
        {
            var s = DebugTabModel.RenderRichText(new List<DebugLogEntry> { new DebugLogEntry(T0, DebugLogLevel.Log, "<b>x</b>") });
            Assert.IsTrue(s.Contains("<​b>x<​/b>"));
        }
        [Test] public void RenderPlainText_AllLines_NoTags()
        {
            var list = new List<DebugLogEntry>();
            for (int i = 0; i < 3; i++) list.Add(new DebugLogEntry(T0, DebugLogLevel.Verbose, "v" + i));
            var s = DebugTabModel.RenderPlainText(list);
            Assert.AreEqual("12:01:03.120 [V] v0\n12:01:03.120 [V] v1\n12:01:03.120 [V] v2\n", s);
        }
    }
}
