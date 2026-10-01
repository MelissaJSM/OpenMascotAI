using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>메인 창 핸들 고르기(D20) — 정적 캐시 → 활성 창 → 자기 pid의 UnityWndClass 최상위 창 순. 다른 인스턴스 창 찾기(D23)도 같은 규칙.</summary>
    public class MainWindowPickTests
    {
        const int Own = 100, Other = 200;

        static WindowCandidate W(long h, int pid, string cls = MainWindowPick.UnityWindowClass, bool visible = true, bool owned = false, string proc = "OpenMascotAI")
            => new WindowCandidate { Handle = h, Pid = pid, ClassName = cls, Visible = visible, Owned = owned, ProcessName = proc };

        static readonly List<WindowCandidate> None = new List<WindowCandidate>();
        const string Unity = MainWindowPick.UnityWindowClass;

        [Test]
        public void CachedHandle_AliveAndOwn_IsReused()
            => Assert.AreEqual(11, MainWindowPick.ChooseOwn(11, cachedAlive: true, cachedPid: Own, active: 22, activePid: Own, activeClass: Unity, None, Own));

        [Test]
        public void CachedHandle_Dead_FallsBackToActive()
            => Assert.AreEqual(22, MainWindowPick.ChooseOwn(11, cachedAlive: false, cachedPid: Own, active: 22, activePid: Own, activeClass: Unity, None, Own));

        [Test]
        public void CachedHandle_OfAnotherProcess_IsRejected()
            => Assert.AreEqual(22, MainWindowPick.ChooseOwn(11, true, cachedPid: Other, active: 22, activePid: Own, activeClass: Unity, None, Own));

        [Test]
        public void ActiveWindow_Null_FallsBackToEnumeration()
        {
            // 다른 앱이 전경이면 GetActiveWindow는 NULL — 자동 실행·인트로 중 다른 창 클릭이 이 경로다.
            var list = new List<WindowCandidate> { W(5, Other), W(6, Own, cls: "IME"), W(7, Own) };
            Assert.AreEqual(7, MainWindowPick.ChooseOwn(0, false, 0, active: 0, activePid: 0, activeClass: null, list, Own));
        }

        [Test]
        public void ActiveWindow_OfAnotherProcess_IsIgnored()
        {
            var list = new List<WindowCandidate> { W(7, Own) };
            Assert.AreEqual(7, MainWindowPick.ChooseOwn(0, false, 0, active: 99, activePid: Other, activeClass: Unity, list, Own));
        }

        [Test]
        public void ActiveWindow_OwnButNotUnityWindow_IsIgnored()
        {
            // 자기 pid라도 대화상자·IME 같은 다른 클래스의 창이 활성일 수 있다 — 메인 창은 UnityWndClass뿐(검토 사소 6).
            var list = new List<WindowCandidate> { W(7, Own) };
            Assert.AreEqual(7, MainWindowPick.ChooseOwn(0, false, 0, active: 55, activePid: Own, activeClass: "#32770", list, Own));
            Assert.AreEqual(0, MainWindowPick.ChooseOwn(0, false, 0, active: 55, activePid: Own, activeClass: null, None, Own));
        }

        [Test]
        public void Enumeration_PrefersVisibleUnownedWindow()
        {
            var list = new List<WindowCandidate> { W(3, Own, visible: false), W(4, Own, owned: true), W(8, Own) };
            Assert.AreEqual(8, MainWindowPick.ChooseOwn(0, false, 0, 0, 0, null, list, Own));
        }

        [Test]
        public void Enumeration_FallsBackToHiddenUnityWindow()
        {
            // 자비스 'mascot hide'로 숨긴 뒤 소프트 재시작 — 보이지 않아도 우리 창이다.
            var list = new List<WindowCandidate> { W(3, Own, visible: false) };
            Assert.AreEqual(3, MainWindowPick.ChooseOwn(0, false, 0, 0, 0, null, list, Own));
        }

        [Test]
        public void NothingFound_IsZero()
        {
            var list = new List<WindowCandidate> { W(5, Other), W(6, Own, cls: "ConsoleWindowClass") };
            Assert.AreEqual(0, MainWindowPick.ChooseOwn(0, false, 0, 0, 0, null, list, Own));
            Assert.AreEqual(0, MainWindowPick.ChooseOwn(0, false, 0, 0, 0, null, null, Own));
        }

        [Test]
        public void OtherInstance_SameAppDifferentPid()
        {
            var list = new List<WindowCandidate>
            {
                W(1, Own),                                  // 나 자신
                W(2, Other, proc: "Unity"),                 // 다른 Unity 앱(에디터·게임)
                W(3, 300, cls: "Chrome_WidgetWin_1", proc: "OpenMascotAI"),
                W(4, 400, visible: false),                  // 숨긴 창(자비스 hide)이어도 찾는다
            };
            Assert.AreEqual(4, MainWindowPick.ChooseOtherInstance(list, Own, "OpenMascotAI"));
        }

        [Test]
        public void OtherInstance_PrefersVisible_AndIgnoresCase()
        {
            var list = new List<WindowCandidate> { W(4, 400, visible: false), W(5, 401, proc: "openmascotai") };
            Assert.AreEqual(5, MainWindowPick.ChooseOtherInstance(list, Own, "OpenMascotAI"));
        }

        [Test]
        public void OtherInstance_NoneFound_IsZero()
            => Assert.AreEqual(0, MainWindowPick.ChooseOtherInstance(new List<WindowCandidate> { W(1, Own) }, Own, "OpenMascotAI"));
    }
}
