using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>
    /// 다운로드 멈춤 감지(D36) — 전송이 멎으면 인트로가 끝없이 기다렸다(timeout 0, 버튼도 숨김). 받은 바이트가 30초 늘지 않으면 끊는다.
    /// 전체 시간 제한은 두지 않는다 — 큰 업데이트 zip은 느린 회선에서 오래 걸려도 계속 받아지고 있으면 정상이다.
    /// </summary>
    public class DownloadStallWatchTests
    {
        [Test]
        public void Progressing_NeverStalls_EvenIfSlow()
        {
            var w = new DownloadStallWatch();
            w.Start(0.0);
            for (int i = 1; i <= 100; i++)
                Assert.IsFalse(w.IsStalled(i * 25.0, (ulong)i * 10), "25초마다 조금씩이라도 받으면 멈춤이 아니다");
        }

        [Test]
        public void NoNewBytes_ForStallSec_IsStalled()
        {
            var w = new DownloadStallWatch();
            w.Start(0.0);
            Assert.IsFalse(w.IsStalled(1.0, 1000));
            Assert.IsFalse(w.IsStalled(30.9, 1000), "마지막 증가(1초) 뒤 30초가 안 됐다");
            Assert.IsTrue(w.IsStalled(1.0 + DownloadStallWatch.StallSec, 1000));
        }

        [Test]
        public void NothingEverArrives_IsStalledAfterStallSec()
        {
            var w = new DownloadStallWatch();
            w.Start(5.0);
            Assert.IsFalse(w.IsStalled(34.0, 0));
            Assert.IsTrue(w.IsStalled(35.0, 0));
        }

        [Test]
        public void Restart_ResetsTheClock()
        {
            // 5xx 재시도는 새 요청이라 바이트가 0부터 다시 센다 — 감시도 다시 시작한다.
            var w = new DownloadStallWatch();
            w.Start(0.0);
            w.IsStalled(10.0, 5000);
            w.Start(20.0);
            Assert.IsFalse(w.IsStalled(40.0, 0), "다시 시작한 뒤 20초");
            Assert.IsFalse(w.IsStalled(45.0, 10));
            Assert.IsTrue(w.IsStalled(75.0, 10));
        }
    }
}
