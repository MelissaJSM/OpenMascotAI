using NUnit.Framework;
using UnityEngine;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class UiThemeTests
    {
        [Test]
        public void Background_IsOpaqueDark()
        {
            // 실빌드 피드백(6차 F5)으로 반투명(구 0.96)을 폐기했다 — 창 뒤 캐릭터·
            // 바탕화면이 비쳐 보인다는 지적. 창 배경은 완전 불투명이어야 한다.
            Assert.That(UiTheme.Background.a, Is.EqualTo(1f).Within(0.001f));
            Assert.That(UiTheme.Background.maxColorComponent, Is.LessThan(0.2f)); // 다크
        }

        [Test]
        public void TitleBar_IsOpaqueAndDistinctFromBackground()
        {
            // 구 값은 흰색 4% 오버레이 틴트라 사이드바·타이틀바가 반투명하게 겹쳤다.
            // 이제 불투명 단색이되, 배경과 구분은 되어야 한다(경계 인지).
            Assert.That(UiTheme.TitleBar.a, Is.EqualTo(1f).Within(0.001f));
            float diff = Mathf.Abs(UiTheme.TitleBar.r - UiTheme.Background.r)
                       + Mathf.Abs(UiTheme.TitleBar.g - UiTheme.Background.g)
                       + Mathf.Abs(UiTheme.TitleBar.b - UiTheme.Background.b);
            Assert.That(diff, Is.GreaterThan(0.02f), "타이틀바가 배경과 구분되지 않는다");
            Assert.That(UiTheme.TitleBar.maxColorComponent, Is.LessThan(0.3f)); // 여전히 다크
        }

        [Test]
        public void TextOnBackground_HasReadableContrast()
        {
            // 간이 상대 휘도 대비 — WCAG 근사 4.5:1 이상
            float L(UnityEngine.Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            float contrast = (L(UiTheme.TextPrimary) + 0.05f) / (L(UiTheme.Background) + 0.05f);
            Assert.That(contrast, Is.GreaterThan(4.5f));
        }

        [Test]
        public void Durations_ArePositiveAndShort()
        {
            Assert.That(UiTheme.WindowShowDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowHideDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowPopScale, Is.InRange(0.8f, 1f));
        }
    }
}
