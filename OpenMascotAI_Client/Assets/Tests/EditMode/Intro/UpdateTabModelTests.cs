using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdateTabModelTests
    {
        [Test] public void Evaluate_Newer_OffersUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "v1.2.6", null);
            Assert.AreEqual("새 버전이 있어요: v1.2.6", v.LatestText, "조사 없는 꼴(버전 숫자에 따라 조사가 갈리지 않게 — 캐릭터 앱 C4d)");
            Assert.IsTrue(v.CanUpdate);
            Assert.AreEqual("", v.Detail);
        }
        [Test] public void Evaluate_SameOrOlder_IsUpToDate()
        {
            Assert.AreEqual("최신 버전이에요", UpdateTabModel.Evaluate("1.2.6", "v1.2.6", null).LatestText);
            Assert.IsFalse(UpdateTabModel.Evaluate("1.2.6", "v1.2.5", null).CanUpdate);
        }
        [Test] public void Evaluate_Error_SaysCheckTheInternet_AndKeepsTheRawForDetails()
        {
            // 관리 패널 업데이트 탭과 같게 둘로(스펙 2026-10-16 §3-8) — 원문(응답 코드·오류 글)은 '▸ 자세히'에만
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 0 Cannot connect");
            Assert.AreEqual("새 버전 정보를 가져오지 못했어요. 인터넷 연결을 확인해 주세요.", v.LatestText);
            Assert.AreEqual("API 실패: 0 Cannot connect", v.Detail);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_NoRelease_SaysNothingIsOutYet()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 404 HTTP/1.1 404 Not Found", noRelease: true);
            Assert.AreEqual("아직 올라온 새 버전이 없어요", v.LatestText);
            StringAssert.Contains("404", v.Detail, "응답 코드는 '▸ 자세히'에");
            StringAssert.DoesNotContain("404", v.LatestText);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_UnparseableTag_NoUpdate_TagGoesToDetails()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "nightly", null);
            Assert.IsFalse(v.CanUpdate);
            Assert.AreEqual(UpdateTabModel.FetchFailedText, v.LatestText);
            StringAssert.Contains("nightly", v.Detail);
        }
        [Test] public void ServerNote_NamesTheControlPanelUpdateTab()
            => Assert.AreEqual("서버도 같은 버전으로 맞춰 주세요(서버 PC 관리 패널의 '업데이트' 탭).", UpdateTabModel.ServerNote);
        [Test] public void Constants()
        {
            Assert.AreEqual("—", UpdateTabModel.IdleText);
            Assert.AreEqual("확인 중…", UpdateTabModel.CheckingText);
        }
    }
}
