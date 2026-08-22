using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class PrefetchSlotTests
    {
        [Test] public void 시작_완료_꺼내기_한번만()
        {
            var slot = new PrefetchSlot<bool>();
            Assert.IsFalse(slot.IsPending); Assert.IsFalse(slot.HasValue);

            int token = slot.Begin();
            Assert.IsTrue(slot.IsPending);
            Assert.IsFalse(slot.TryTake(out _), "완료 전에는 꺼낼 것이 없다");

            Assert.IsTrue(slot.Complete(token, true));
            Assert.IsFalse(slot.IsPending); Assert.IsTrue(slot.HasValue);

            Assert.IsTrue(slot.TryTake(out var v)); Assert.IsTrue(v);
            Assert.IsFalse(slot.HasValue);
            Assert.IsFalse(slot.TryTake(out _), "한 번 꺼낸 결과는 다시 나오지 않는다");
        }

        [Test] public void 재시작하면_이전세대_늦은완료는_무시()
        {
            var slot = new PrefetchSlot<bool>();
            int old = slot.Begin();
            int fresh = slot.Begin();     // 재시도 — 이전 검사 결과를 버린다

            Assert.IsFalse(slot.Complete(old, true), "이전 세대 완료는 거부");
            Assert.IsTrue(slot.IsPending); Assert.IsFalse(slot.HasValue);

            Assert.IsTrue(slot.Complete(fresh, false));
            Assert.IsTrue(slot.TryTake(out var v)); Assert.IsFalse(v);
            Assert.IsFalse(slot.Complete(fresh, true), "같은 세대라도 이미 완료된 뒤의 중복 보고는 거부");
        }

        [Test] public void 완료전_Discard하면_이전토큰_완료는_거부되고_꺼낼것이_없다()
        {
            var slot = new PrefetchSlot<bool>();
            int token = slot.Begin();
            Assert.IsTrue(slot.IsPending);

            slot.Discard();                                  // 대기 만료 → 폴백 직전
            Assert.IsFalse(slot.IsPending); Assert.IsFalse(slot.HasValue);

            Assert.IsFalse(slot.Complete(token, true), "버린 세대의 늦은 완료는 거부");
            Assert.IsFalse(slot.HasValue);
            Assert.IsFalse(slot.TryTake(out _), "다음 재시도가 늦은 결과를 소비하면 안 된다");
        }

        [Test] public void 결과가_남아있어도_Begin이_비운다()
        {
            var slot = new PrefetchSlot<bool>();
            slot.Complete(slot.Begin(), true);
            Assert.IsTrue(slot.HasValue);
            slot.Begin();
            Assert.IsFalse(slot.HasValue); Assert.IsTrue(slot.IsPending);
        }
    }
}
