// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/TextFitRulesTests.cs
// 글 높이 맞춤의 순수 규칙(Layout/TextFitRules, 캐릭터 앱 C7·C8 Task 1) — 고정 높이를 풀어도 처음 높이가 바닥이고, 부모가 높이를 정하지 않을 때만 칸 스스로
// 맞추며, 늘여 담긴 글의 안쪽 여백을 그대로 옮긴다.
// EN: Pure rules for the hint-box height fit — release keeps the old height as the floor, self-fit only when the parent does not
//     control child height, and the stretched text's inset carries over.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class TextFitRulesTests
    {
        [TestCase(66f, 66f, 66f)]    // 일반 탭 방해 금지 안내 — 최소·선호 66
        [TestCase(-1f, 44f, 44f)]    // 표정·모션 창 안내 칸 — 선호 44만(최소 없음)
        [TestCase(34f, -1f, 34f)]    // 이미 글을 따르는 칸 — 최소 그대로
        public void Release_KeepsTheOldHeightAsTheFloor(float min, float preferred, float floor)
        {
            var (newMin, newPreferred) = TextFitRules.Release(min, preferred);
            Assert.That(newMin, Is.EqualTo(floor), "처음 높이가 바닥 — 칸이 줄어들지 않는다");
            Assert.That(newPreferred, Is.EqualTo(-1f), "선호 높이는 글이 정한다");
        }

        [Test]
        public void SelfFitter_OnlyWhenTheParentDoesNotControlChildHeight()
        {
            Assert.That(TextFitRules.NeedsSelfFitter(parentControlsChildHeight: false), Is.True, "설정 창 카드(childControlHeight 꺼짐)");
            Assert.That(TextFitRules.NeedsSelfFitter(parentControlsChildHeight: true), Is.False, "표정·모션 창 카드(부모가 선호 높이를 읽는다)");
        }

        [Test]
        public void InsetOf_CarriesTheStretchedTextMargins()
        {
            // 칸 안 글 — 좌우 16px씩 들였다(sizeDelta.x -32, 가운데) · 위아래는 칸 그대로
            Assert.That(TextFitRules.InsetOf(16f, 0f, -16f, 0f), Is.EqualTo((16, 16, 0, 0)));
            Assert.That(TextFitRules.InsetOf(8f, 4f, -12f, -6f), Is.EqualTo((8, 12, 6, 4)));
        }

        [Test]
        public void GroupAlignment_KeepsTheTextsVerticalAlignment()
        {
            // 가운데 정렬이던 짧은 안내 글이 묶음의 기본값(위)으로 칸 맨 위에 붙었다(캐릭터 앱 C9 — C7·C8 검토 후속 M-1)
            Assert.That(TextFitRules.GroupAlignment(textTop: false, textBottom: false), Is.EqualTo(FitAlign.Middle), "가운데·기준선 등");
            Assert.That(TextFitRules.GroupAlignment(textTop: true, textBottom: false), Is.EqualTo(FitAlign.Top));
            Assert.That(TextFitRules.GroupAlignment(textTop: false, textBottom: true), Is.EqualTo(FitAlign.Bottom));
        }
    }
}
