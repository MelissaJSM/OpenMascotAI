using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>대화 기록 창 말풍선 최대 폭(캐릭터 앱 C11) — 행 폭 70%를 넘지 않고, 버블 옆 시간 글이 행 안에 들어갈 자리를 남긴다.</summary>
    public class ChatBubbleWidthTests
    {
        // ChatRowBuilder의 값 — 프로필 원 32 + 간격 8, 시간 간격 6, 시간 글 'yyyy-MM-dd HH:mm:ss' 약 144px, 비율 0.7, 최소 폭 패딩 2×14 + 10
        const float Lead = 40f, Gap = 6f, Time = 144f, Fraction = 0.7f, Min = 38f;

        [Test]
        public void AssistantRow_LeavesRoomForTheTime()
        {
            // 기본 크기 창의 행 폭쯤(588px) — 70%(411.6px)였을 때는 버블 오른쪽의 시간 글이 행 끝을 약 14px 넘어 잘렸다
            float max = ChatBubbleWidth.Max(588f, Lead, Gap, Time, Fraction, Min);
            Assert.That(max, Is.EqualTo(398f).Within(0.001f));
            Assert.That(Lead + max + Gap + Time, Is.LessThanOrEqualTo(588f + 0.001f), "프로필 + 버블 + 간격 + 시간이 행 안에");
        }

        [Test]
        public void WideRow_KeepsTheFraction()
            => Assert.That(ChatBubbleWidth.Max(1000f, Lead, Gap, Time, Fraction, Min), Is.EqualTo(700f).Within(0.001f));

        [Test]
        public void UserRow_TimeOnTheLeft_KeepsTheFractionWhenItFits()
        {
            // 사용자 행은 버블이 오른쪽 끝에 붙고 시간이 왼쪽에 붙는다(lead 0) — 이 폭에서는 70% 그대로도 시간이 들어간다
            float max = ChatBubbleWidth.Max(588f, 0f, Gap, Time, Fraction, Min);
            Assert.That(max, Is.EqualTo(588f * Fraction).Within(0.001f));
            Assert.That(Time + Gap + max, Is.LessThanOrEqualTo(588f + 0.001f));
        }

        [Test]
        public void NarrowRow_NeverBelowTheMinimum()
            => Assert.That(ChatBubbleWidth.Max(100f, Lead, Gap, Time, Fraction, Min), Is.EqualTo(Min));
    }
}
