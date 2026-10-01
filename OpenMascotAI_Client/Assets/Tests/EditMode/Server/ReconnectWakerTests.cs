using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 재접속 대기 깨우개(K8 검토 1) — 깨운 호출이 끝나기 전에는 기다리던 접속 루프가 이어 실행되지 않아야 한다. Unity의 메인 스레드 컨텍스트는
    /// 취소를 건 자리에서 await 뒤를 그대로 이어 실행할 수 있어, 설정 적용이 깨우자마자 같은 호출 안에서 새 접속이 시작되면 바로 뒤의
    /// "기존 연결 닫기"가 그 새 시도를 끊었다. 메인 스레드를 흉내 낸 단일 스레드 컨텍스트에서 확인한다.
    /// </summary>
    public class ReconnectWakerTests
    {
        /// <summary>UnitySynchronizationContext 흉내 — Post는 큐에 넣고, Pump가 꺼내 실행한다(다음 프레임).</summary>
        sealed class FrameContext : SynchronizationContext
        {
            readonly Queue<KeyValuePair<SendOrPostCallback, object>> _q = new Queue<KeyValuePair<SendOrPostCallback, object>>();
            public override void Post(SendOrPostCallback d, object state) { lock (_q) _q.Enqueue(new KeyValuePair<SendOrPostCallback, object>(d, state)); }
            public override void Send(SendOrPostCallback d, object state) => d(state);
            public void Pump()
            {
                while (true)
                {
                    KeyValuePair<SendOrPostCallback, object> it;
                    lock (_q) { if (_q.Count == 0) return; it = _q.Dequeue(); }
                    it.Key(it.Value);
                }
            }
        }

        SynchronizationContext _prev;
        FrameContext _ctx;

        [SetUp]
        public void SetUp()
        {
            _prev = SynchronizationContext.Current;
            _ctx = new FrameContext();
            SynchronizationContext.SetSynchronizationContext(_ctx);
        }

        [TearDown]
        public void TearDown() => SynchronizationContext.SetSynchronizationContext(_prev);

        /// <summary>조건이 설 때까지(최대 timeoutMs) 컨텍스트를 돌린다.</summary>
        bool PumpUntil(System.Func<bool> done, int timeoutMs = 3000)
        {
            var sw = Stopwatch.StartNew();
            while (!done() && sw.ElapsedMilliseconds < timeoutMs) { _ctx.Pump(); if (!done()) Thread.Sleep(2); }
            _ctx.Pump();
            return done();
        }

        [Test]
        public void Wake_ResumesTheWaiterOnlyAfterTheCallerReturns()
        {
            var waker = new ReconnectWaker();
            bool connecting = false;
            int attempts = 0;
            async Task Loop()
            {
                await waker.DelayAsync(60f);   // 거부 뒤 긴 대기
                connecting = true;             // 다음 접속 시도 시작
                attempts++;
            }
            var loop = Loop();
            _ctx.Pump();
            Assert.That(connecting, Is.False, "60초 대기 중");

            waker.Wake();
            // 설정 적용(ApplyServerSettingsAndReconnect)은 깨운 직후 "붙어 있거나 붙는 중이면 닫기"를 판정한다 — 여기서 새 시도가 이미
            // 시작돼 있으면 그 시도를 끊는다.
            Assert.That(connecting, Is.False, "깨운 호출 안에서 새 접속이 시작되면 안 된다");
            Assert.That(attempts, Is.EqualTo(0));

            Assert.That(PumpUntil(() => connecting), Is.True, "다음 차례에는 바로 이어진다");
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(loop.IsCompleted, Is.True);
        }

        [Test]
        public void Delay_EndsByItself_WithoutWake()
        {
            var waker = new ReconnectWaker();
            bool done = false;
            async Task Wait() { await waker.DelayAsync(0.05f); done = true; }
            _ = Wait();
            Assert.That(PumpUntil(() => done), Is.True);
        }

        [Test]
        public void Wake_DoesNotShortenALaterWait()
        {
            var waker = new ReconnectWaker();
            waker.Wake();   // 기다리는 쪽이 없을 때 깨우면 아무 일도 없다
            bool done = false;
            async Task Wait() { await waker.DelayAsync(60f); done = true; }
            _ = Wait();
            PumpUntil(() => done, timeoutMs: 100);
            Assert.That(done, Is.False, "그 뒤에 시작한 대기는 끝까지 기다린다");
            waker.Wake();
            Assert.That(PumpUntil(() => done), Is.True);
        }
    }
}
