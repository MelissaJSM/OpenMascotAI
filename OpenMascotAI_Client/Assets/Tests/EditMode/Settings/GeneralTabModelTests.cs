// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/GeneralTabModelTests.cs
// '일반' 탭 순수 쪽(Settings/GeneralTabModel — 캐릭터 앱 C4c, 스펙 2026-10-16 character-app-ui §3-6): 안내 줄 둘의 글(해요체·금지어 없음),
// '화면 읽는 해상도' 드롭다운 자리 ↔ 저장값(옛 영어 이름 그대로 — 저장 파일·DesktopObserver가 바뀌지 않는다), '화면 보는 간격' 값 글("10초").
// EN: General tab pure side — hint lines, the capture-resolution index ↔ stored value mapping and the interval label.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class GeneralTabModelTests
    {
        [Test]
        public void HintLines_AreTheSpecSentences()
        {
            Assert.That(GeneralTabModel.RealTalkIntro, Is.EqualTo("화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."));
            Assert.That(GeneralTabModel.EmotionHint, Is.EqualTo("켜면 대화 모델에 내 감정 상태를 함께 보내요. 지금은 감정을 읽지 않고 늘 '보통'으로 보내요."));
            // 점검 2026-11-17 CU-16·CU-06 — '알림 읽어 주기' 첫 설명과 캐릭터 탭 '반응' 카드 스위치 셋의 한 줄 설명
            StringAssert.Contains("읽어 줘요", GeneralTabModel.NotificationIntro);
            StringAssert.Contains("'고급 설정 보기'", GeneralTabModel.NotificationIntro, "앱 목록 칸이 어디 있는지");
            foreach (var text in new[] { GeneralTabModel.RealTalkIntro, GeneralTabModel.EmotionHint, GeneralTabModel.NotificationIntro,
                                         GeneralTabModel.IdleMotionHint, GeneralTabModel.TouchMotionHint, GeneralTabModel.EmotionCardHint })
            {
                Assert.That(text, Is.Not.Empty);
                StringAssert.DoesNotContain("니다", text, "해요체");
                StringAssert.DoesNotContain("LLM", text);
            }
        }

        [Test]
        public void PixelIndex_KeepsTheStoredEnglishNames()
        {
            // 선택지 글은 쉬운 말(낮음·보통·높음·최고 — 씬), 저장값은 옛 이름 그대로 — 저장 파일이 바뀌지 않는다
            Assert.That(GeneralTabModel.PixelValues, Is.EqualTo(new[] { "Low", "Medium", "High", "Ultra" }));
            for (int i = 0; i < GeneralTabModel.PixelValues.Length; i++)
            {
                Assert.That(GeneralTabModel.PixelIndexOf(GeneralTabModel.PixelValues[i]), Is.EqualTo(i));
                Assert.That(GeneralTabModel.PixelValueAt(i), Is.EqualTo(GeneralTabModel.PixelValues[i]));
            }
            Assert.That(GeneralTabModel.PixelIndexOf("ultra"), Is.EqualTo(3), "대소문자 무시");
        }

        [Test]
        public void PixelHeight_FollowsTheSameRuleAsTheDropdown()
        {
            // 캡처 세로 픽셀도 드롭다운과 같은 해석 하나(캐릭터 앱 C9, C4cd 검토 후속 M5 — 옛 DesktopObserver는 Enum.TryParse라 대소문자를 가리고 숫자 글을 받았다)
            Assert.That(GeneralTabModel.PixelHeights, Is.EqualTo(new[] { 180, 360, 720, 1080 }));
            Assert.That(GeneralTabModel.PixelHeightOf("Low"), Is.EqualTo(180));
            Assert.That(GeneralTabModel.PixelHeightOf("ultra"), Is.EqualTo(1080), "대소문자 무시 — 드롭다운과 같다");
            Assert.That(GeneralTabModel.PixelHeightOf("5"), Is.EqualTo(720), "숫자 글은 저장값이 아니다(옛 해석은 세로 5px로 읽었다)");
            Assert.That(GeneralTabModel.PixelHeightOf(null), Is.EqualTo(720));
            Assert.That(GeneralTabModel.PixelHeightOf("높음"), Is.EqualTo(720), "화면 글은 저장값이 아니다");
        }

        [Test]
        public void PixelIndex_UnknownOrOutOfRange_FallsBackToHigh()
        {
            Assert.That(GeneralTabModel.PixelIndexOf(null), Is.EqualTo(2));
            Assert.That(GeneralTabModel.PixelIndexOf("낮음"), Is.EqualTo(2), "화면 글은 저장값이 아니다");
            Assert.That(GeneralTabModel.PixelValueAt(-1), Is.EqualTo("High"));
            Assert.That(GeneralTabModel.PixelValueAt(4), Is.EqualTo("High"));
        }

        [Test]
        public void IntervalLabel_RoundsToWholeSeconds()
        {
            Assert.That(GeneralTabModel.IntervalLabel(10f), Is.EqualTo("10초"));
            Assert.That(GeneralTabModel.IntervalLabel(9.5f), Is.EqualTo("10초"), "반올림(0.5는 올림)");
            Assert.That(GeneralTabModel.IntervalLabel(1.2f), Is.EqualTo("1초"));
            Assert.That(GeneralTabModel.IntervalLabel(60f), Is.EqualTo("60초"));
        }
    }
}
