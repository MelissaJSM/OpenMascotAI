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
        public void DangerLabel_IsRedOnlyWhenPressable()
        {
            // 위험한 동작 버튼(지우기·삭제)은 누를 수 있을 때만 빨강 — 꺼진 빨간 [지우기]가 눌릴 것처럼 보였다(C4b 검토 후속 M5, 캐릭터 앱 C6)
            Assert.That(UiTheme.DangerLabel(true), Is.EqualTo(UiTheme.Danger));
            Assert.That(UiTheme.DangerLabel(false), Is.EqualTo(UiTheme.TextSecondary));
            Assert.That(UiTheme.DangerLabel(false), Is.Not.EqualTo(UiTheme.Danger));
        }

        [Test]
        public void SwitchColors_DimWhenLocked_AndStayOpaque()
        {
            // 잠긴 하위 칸(자비스 묻기 세부·파일 색인)은 글만 회색이고 스위치는 진했다(C4cd 계획 확인 — 캐릭터 앱 C9)
            Assert.That(UiTheme.SwitchTrack(true, true), Is.EqualTo(UiTheme.Accent));
            Assert.That(UiTheme.SwitchTrack(false, true), Is.EqualTo(UiTheme.TrackOff));
            Assert.That(UiTheme.SwitchKnob(true), Is.EqualTo(Color.white), "누를 수 있으면 씬에 구운 색 그대로");
            foreach (bool on in new[] { true, false })
            {
                var live = UiTheme.SwitchTrack(on, true);
                var locked = UiTheme.SwitchTrack(on, false);
                Assert.That(locked.a, Is.EqualTo(1f).Within(0.001f), "불투명 그대로");
                Assert.That(locked, Is.Not.EqualTo(live), on ? "켜짐도 흐려진다" : "꺼짐도 흐려진다");
                Assert.That(locked.maxColorComponent, Is.LessThanOrEqualTo(live.maxColorComponent + 0.001f), "흐려질 뿐 밝아지지 않는다");
            }
            Assert.That(UiTheme.SwitchKnob(false), Is.Not.EqualTo(Color.white));
        }

        [Test]
        public void ModalDim_IsDarkEnoughToHideTheWindowBehind()
        {
            // 설정 창 가운데 확인 카드 뒤 딤 — 0.55에서는 뒤 글이 카드 가장자리 너머로 비쳤다(C5C6 캡처 — 캐릭터 앱 C9)
            Assert.That(UiTheme.ModalDim.a, Is.GreaterThanOrEqualTo(0.75f));
            Assert.That(UiTheme.ModalDim.a, Is.LessThan(1f), "창은 여전히 비쳐 보여야 어느 창의 카드인지 안다");
            Assert.That(UiTheme.ModalDim.maxColorComponent, Is.EqualTo(0f).Within(0.001f), "검은 딤");
        }

        [Test]
        public void FontScale_IsStrictlyOrdered()
        {
            // 크롬 UI 폰트 통일(2026-08-31, 2차) — 토큰 간 위계가 무너지면 다시 들쑥날쑥해진다.
            // 2026-09-04 메뉴별 재조정: FontCaption(메타) < FontSmall(조작) < FontMedium(읽기).
            Assert.That(UiTheme.FontCaption, Is.LessThan(UiTheme.FontSmall));
            Assert.That(UiTheme.FontSmall, Is.LessThan(UiTheme.FontMedium));
            Assert.That(UiTheme.FontMedium, Is.LessThan(UiTheme.FontBody));
            Assert.That(UiTheme.FontTitle, Is.EqualTo(UiTheme.FontBody), "타이틀바는 본문과 같은 크기(배경으로 구분)");
            Assert.That(UiTheme.FontBody, Is.LessThan(UiTheme.FontDialog));
            Assert.That(UiTheme.FontDialog, Is.LessThan(UiTheme.FontHeading));
            Assert.That(UiTheme.FontCaption, Is.GreaterThanOrEqualTo(12f), "메타 텍스트 최소 가독 크기");
            // FHD(1920×1080 기준 CanvasScaler)에서 13pt = 13px는 작다는 피드백(2026-09-04) — 조작 텍스트 하한 15.
            Assert.That(UiTheme.FontSmall, Is.GreaterThanOrEqualTo(15f), "조작 텍스트(버튼·헤더·내비) 하한");
            Assert.That(UiTheme.FontHeading, Is.LessThanOrEqualTo(24f), "크롬 상한");
        }

        [Test]
        public void Durations_ArePositiveAndShort()
        {
            Assert.That(UiTheme.WindowShowDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowHideDuration, Is.InRange(0.05f, 0.5f));
            Assert.That(UiTheme.WindowPopScale, Is.InRange(0.8f, 1f));
        }

        [Test]
        public void EmotionColors_AreOpaqueAndDistinct()
        {
            // 감정 카드 테두리(스펙 2026-09-16 §4) — 어두운 바탕화면·밝은 바탕화면 위 모두에
            // 뜨는 카드라 반투명이면 안 되고, 감정끼리 구분도 되어야 한다.
            var all = new[]
            {
                UiTheme.EmotionIdle, UiTheme.EmotionHappy, UiTheme.EmotionSad,
                UiTheme.EmotionAngry, UiTheme.EmotionLoading,
            };
            foreach (var c in all) Assert.That(c.a, Is.EqualTo(1f).Within(0.001f), "감정색이 반투명이다");
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    Assert.AreNotEqual(all[i], all[j], $"감정색 {i}와 {j}가 같다 — 감정이 구분되지 않는다");
        }

        [Test]
        public void EmotionColors_ReuseExistingTokensWhereTheyMatch()
        {
            // 평상은 일반 창 테두리와 같게, 생각중은 액센트와 같게 — 새 색을 늘리지 않는다.
            Assert.AreEqual(UiTheme.SurfaceBorder, UiTheme.EmotionIdle);
            Assert.AreEqual(UiTheme.Accent, UiTheme.EmotionLoading);
        }

        [Test]
        public void EmotionColors_StandOutOnCardSurface()
        {
            // 테두리가 카드 표면(Surface)과 붙어 보이면 감정이 안 읽힌다.
            float L(UnityEngine.Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            foreach (var c in new[] { UiTheme.EmotionHappy, UiTheme.EmotionSad, UiTheme.EmotionAngry, UiTheme.EmotionLoading })
                Assert.That(L(c) - L(UiTheme.Surface), Is.GreaterThan(0.1f),
                    $"감정색({c})이 카드 표면과 휘도가 비슷해 테두리가 묻힌다");
        }
    }
}
