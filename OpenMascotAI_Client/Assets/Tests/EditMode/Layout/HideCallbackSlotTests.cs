using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>창 퇴장 완료 콜백의 "정확히 1회 · 비활성화가 끝난 뒤" 계약(D33).</summary>
    public class HideCallbackSlotTests
    {
        [Test]
        public void Complete_RunsCallbackOnce_AfterDeactivationReturns()
        {
            // 이 테스트가 D33 자체다 — 비활성화(SetActive(false)) 도중 OnDisable이 콜백을 부르면
            // 콜백 안의 SetActive가 "already being activated or deactivated" 오류를 낸다.
            var slot = new HideCallbackSlot();
            var log = new List<string>();
            slot.Arm(() => log.Add("callback"));
            slot.Complete(() =>
            {
                log.Add("deactivate-begin");
                var flushed = slot.TakeOnDisable();   // 비활성화 중 OnDisable이 보는 값
                log.Add(flushed == null ? "disable-empty" : "disable-flush");
                flushed?.Invoke();
                log.Add("deactivate-end");
            });
            CollectionAssert.AreEqual(new[] { "deactivate-begin", "disable-empty", "deactivate-end", "callback" }, log);
        }

        [Test]
        public void TakeOnDisable_GivesPendingExactlyOnce()
        {
            var slot = new HideCallbackSlot();
            int calls = 0;
            slot.Arm(() => calls++);
            Assert.That(slot.HasPending, Is.True);
            slot.TakeOnDisable()?.Invoke();
            Assert.That(slot.TakeOnDisable(), Is.Null, "두 번째로 가져가면 비어 있어야 한다");
            slot.Complete(() => { });
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(slot.HasPending, Is.False);
        }

        [Test]
        public void Cancel_DropsPending_ReopenIsNotAClose()
        {
            var slot = new HideCallbackSlot();
            int calls = 0;
            slot.Arm(() => calls++);
            slot.Cancel();
            slot.Complete(() => { });
            Assert.That(slot.TakeOnDisable(), Is.Null);
            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void Arm_ReplacesPrevious()
        {
            var slot = new HideCallbackSlot();
            var log = new List<string>();
            slot.Arm(() => log.Add("a"));
            slot.Arm(() => log.Add("b"));
            slot.Complete(() => { });
            CollectionAssert.AreEqual(new[] { "b" }, log);
        }

        [Test]
        public void Complete_WithoutPending_StillDeactivatesOnce()
        {
            var slot = new HideCallbackSlot();
            int deactivations = 0;
            slot.Complete(() => deactivations++);
            Assert.That(deactivations, Is.EqualTo(1));
        }
    }
}
