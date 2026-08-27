using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 미디어 도구 결과 포맷 — 모델이 모르는 자리를 지어내지 않도록 라벨과 "모름"을 명시한다.
    /// (2026-08-26 전수조사: 타이머 길이를 지어낸 것과 같은 계열의 정보 누락)
    /// </summary>
    public class MediaToolsTests
    {
        [TestCase("play_pause", "재생/일시정지")]
        [TestCase("next", "다음 곡")]
        [TestCase("prev", "이전 곡")]
        [TestCase("stop", "정지")]
        [TestCase("NEXT", "다음 곡")]
        public void MediaActionName_MapsKnownActions(string action, string expected)
        {
            Assert.AreEqual(expected, MediaTools.MediaActionName(action));
        }

        [Test]
        public void MediaActionName_UnknownIsEchoedNotBlank()
        {
            // 호출부가 이미 모르는 동작을 걸렀지만, 여기서 빈 문자열을 돌려주면 문구가 깨진다.
            Assert.AreEqual("rewind", MediaTools.MediaActionName("rewind"));
            Assert.AreEqual("", MediaTools.MediaActionName(null));
        }

        [Test]
        public void FormatNowPlaying_LabelsEveryField()
        {
            // 라벨이 없으면 모델이 제목과 아티스트를 뒤집는다 — 어느 칸이 무엇인지 못 박는다.
            Assert.AreEqual("제목: Love wins all | 아티스트: IU | 앱: Spotify | 상태: Playing",
                            MediaTools.FormatNowPlaying("Love wins all|IU|Spotify|Playing"));
        }

        [Test]
        public void FormatNowPlaying_BlankFieldsBecomeExplicitNone()
        {
            // 빈 칸을 그대로 두면 모델이 채워 넣는다.
            Assert.AreEqual("제목: 무제 | 아티스트: (없음) | 앱: (없음) | 상태: Paused",
                            MediaTools.FormatNowPlaying("무제||   |Paused"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("NONE")]
        [TestCase("제목만|아티스트만")]
        public void FormatNowPlaying_UnusableInputIsNull(string line)
        {
            Assert.IsNull(MediaTools.FormatNowPlaying(line));
        }

        [Test]
        public void FormatNowPlaying_ExtraPipesDoNotBreakLabels()
        {
            // 스크립트가 '|'를 '/'로 치환하지만, 혹시 새면 앞 4칸만 쓰고 조용히 살아남아야 한다.
            Assert.AreEqual("제목: a | 아티스트: b | 앱: c | 상태: d",
                            MediaTools.FormatNowPlaying("a|b|c|d|e"));
        }
    }
}
