using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 상태등 색 팔레트. 아이콘 도형은 기능마다 하나뿐이고 **켜짐/꺼짐/오류는 색으로** 구분한다 —
    /// 앱의 다른 컨트롤이 전부 ColorTint로 도는 것과 같은 방식.
    /// </summary>
    public class StatusLightPaletteTests
    {
        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [Test]
        public void EveryStateHasItsOwnColor()
        {
            var off = StatusLightPalette.For(StatusLightState.Off);
            var on = StatusLightPalette.For(StatusLightState.On);
            var err = StatusLightPalette.For(StatusLightState.Error);
            Assert.AreNotEqual(off, on, "꺼짐과 켜짐이 같은 색이면 상태를 못 읽는다");
            Assert.AreNotEqual(on, err, "켜짐과 오류가 같은 색이면 안 된다");
            Assert.AreNotEqual(off, err, "꺼짐과 오류가 같은 색이면 안 된다");
            var rej = StatusLightPalette.For(StatusLightState.Rejected);
            Assert.AreNotEqual(rej, on); Assert.AreNotEqual(rej, err); Assert.AreNotEqual(rej, off);
        }

        [Test]
        public void StatesUseThemeColors()
        {
            // 팔레트를 따로 만들지 않고 UiTheme을 그대로 쓴다 — 테마를 바꾸면 상태등도 따라온다.
            Assert.AreEqual(UiTheme.TrackOff, StatusLightPalette.For(StatusLightState.Off));
            Assert.AreEqual(UiTheme.Accent, StatusLightPalette.For(StatusLightState.On));
            Assert.AreEqual(UiTheme.Danger, StatusLightPalette.For(StatusLightState.Error));
            Assert.AreEqual(UiTheme.Warning, StatusLightPalette.For(StatusLightState.Rejected));
        }

        [Test]
        public void EveryStateIsOpaqueAndVisibleOnDarkBackground()
        {
            // 상태등은 작업표시줄 위 어두운 바탕에 뜬다 — 반투명하거나 어두우면 안 보인다.
            foreach (StatusLightState s in System.Enum.GetValues(typeof(StatusLightState)))
            {
                var c = StatusLightPalette.For(s);
                Assert.AreEqual(1f, c.a, 1e-3f, $"{s}: 알파가 1이 아니다");
                Assert.Greater(Lum(c), 0.25f, $"{s}: 어두운 바탕에서 묻힌다 (휘도 {Lum(c):F2})");   // TrackOff가 0.30으로 하한에 가장 가깝다
            }
        }

        [Test]
        public void OnIsBrighterThanOff()
        {
            // 켜짐이 꺼짐보다 눈에 띄어야 한다 — 곁눈으로도 구분되도록.
            Assert.Greater(Lum(StatusLightPalette.For(StatusLightState.On)) + 0.05f,
                           Lum(StatusLightPalette.For(StatusLightState.Off)),
                           "켜짐이 꺼짐보다 흐리면 상태가 거꾸로 읽힌다");
        }

        [Test]
        public void UnknownStateFallsBackToOff()
        {
            Assert.AreEqual(StatusLightPalette.For(StatusLightState.Off),
                            StatusLightPalette.For((StatusLightState)999));
        }
    }
}
