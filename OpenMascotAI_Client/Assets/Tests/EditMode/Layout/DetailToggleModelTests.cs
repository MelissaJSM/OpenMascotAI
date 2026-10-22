// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/DetailToggleModelTests.cs
// '▸ 자세히' 접힘 줄 판정(DetailToggleModel, 스펙 2026-10-16 character-app-ui §5-1)과 풍선 도움말 자리(HoverHintPlacement) — 화면 부품
// (GUI/Widgets/DetailToggle·HoverHint)은 EditMode가 참조할 수 없어 순수 판정만 고정한다.
// EN: Pure rules behind the Details fold and the hover hint placement.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class DetailToggleModelTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        [Test]
        public void HeaderText_ShowsTheFoldGlyph()
        {
            Assert.That(DetailToggleModel.HeaderText(false), Is.EqualTo("▸ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(true), Is.EqualTo("▾ 자세히"));
        }

        [Test]
        public void HeaderText_UsesWideTriangles_WhenTheFontLacksTheSmallOnes()
        {
            // 앱 글꼴(Galmuri11)에는 ▸·▾가 없다 — 그대로 쓰면 빈 네모(C3 실빌드). 화면 부품이 글꼴을 보고 smallGlyphs를 정한다.
            Assert.That(DetailToggleModel.HeaderText(false, false), Is.EqualTo("▶ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(true, false), Is.EqualTo("▼ 자세히"));
            Assert.That(DetailToggleModel.HeaderText(false, true), Is.EqualTo(DetailToggleModel.HeaderText(false)));
        }

        [Test]
        public void FoldHeader_SameGlyphRule_OtherLabel()
        {
            // 정보 탭 '▸ 사용한 라이브러리'(캐릭터 앱 C4d) — '▸ 자세히'와 같은 펼침 표시 규칙, 이름만 다르다
            Assert.That(DetailToggleModel.FoldHeader(false, true, "사용한 라이브러리"), Is.EqualTo("▸ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(true, true, "사용한 라이브러리"), Is.EqualTo("▾ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(false, false, "사용한 라이브러리"), Is.EqualTo("▶ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.FoldHeader(true, false, "사용한 라이브러리"), Is.EqualTo("▼ 사용한 라이브러리"));
            Assert.That(DetailToggleModel.HeaderText(true, false), Is.EqualTo(DetailToggleModel.FoldHeader(true, false, "자세히")), "'▸ 자세히'도 같은 함수");
        }

        [Test]
        public void HeaderAndCopy_AreTranslated()
        {
            const string table = "{\"entries\":[{\"ko\":\"자세히\",\"en\":\"Details\",\"ctx\":\"\"},{\"ko\":\"복사\",\"en\":\"Copy\",\"ctx\":\"\"},"
                                 + "{\"ko\":\"복사했어요\",\"en\":\"Copied\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init("en", table), Is.True);
            Assert.That(DetailToggleModel.HeaderText(false), Is.EqualTo("▸ Details"));
            Assert.That(DetailToggleModel.CopyLabel(false), Is.EqualTo("Copy"));
            Assert.That(DetailToggleModel.CopyLabel(true), Is.EqualTo("Copied"));
        }

        [Test]
        public void JustCopied_LastsCopiedLabelSec()
        {
            Assert.That(DetailToggleModel.JustCopied(10f, -1f), Is.False, "누르지 않았다");
            Assert.That(DetailToggleModel.JustCopied(10f, 10f), Is.True);
            Assert.That(DetailToggleModel.JustCopied(10f + DetailToggleModel.CopiedLabelSec - 0.01f, 10f), Is.True);
            Assert.That(DetailToggleModel.JustCopied(10f + DetailToggleModel.CopiedLabelSec, 10f), Is.False);
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("  \n ", false)]
        [TestCase("HTTP 404", true)]
        public void HasDetail_OnlyWithText(string detail, bool expected)
        {
            Assert.That(DetailToggleModel.HasDetail(detail), Is.EqualTo(expected));
        }

        // ── 풍선 도움말 자리 ──
        static readonly Rect Layer = new Rect(0f, 0f, 800f, 600f);   // 판(창) — 왼쪽 아래 (0,0), y 위가 큼

        [Test]
        public void Hint_GoesBelowTheTarget()
        {
            var target = new Rect(100f, 300f, 120f, 30f);   // y 300~330
            var pos = HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer);
            Assert.That(pos, Is.EqualTo(new Vector2(100f, 300f - HoverHintPlacement.Gap - 40f)));
        }

        [Test]
        public void Hint_FlipsAboveWhenNoRoomBelow()
        {
            var target = new Rect(100f, 20f, 120f, 30f);    // 아래 자리 20px뿐
            var pos = HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer);
            Assert.That(pos.y, Is.EqualTo(50f + HoverHintPlacement.Gap));
        }

        [Test]
        public void Hint_IsPushedLeftAtTheRightEdge_AndClampedWhenTooBig()
        {
            var target = new Rect(700f, 300f, 80f, 30f);
            Assert.That(HoverHintPlacement.Place(target, new Vector2(200f, 40f), Layer).x, Is.EqualTo(600f));
            var huge = HoverHintPlacement.Place(target, new Vector2(900f, 700f), Layer);
            Assert.That(huge, Is.EqualTo(new Vector2(0f, 0f)), "판보다 크면 왼쪽·아래에 붙인다");
        }
    }
}
