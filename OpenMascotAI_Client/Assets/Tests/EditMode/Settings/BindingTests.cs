using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    class FakeWidget<T> : IValueWidget<T>
    {
        public T Value { get; private set; }
        public readonly List<T> SilentSets = new List<T>();
        public event Action<T> Changed;
        public void SetSilently(T value) { Value = value; SilentSets.Add(value); }
        public void SimulateUserChange(T value) { Value = value; Changed?.Invoke(value); }
    }

    public class BindingTests
    {
        [Test]
        public void LoadFromSource_PushesValueSilently_AndRunsOnChanged()
        {
            int source = 3;
            int previewed = -1;
            var w = new FakeWidget<int>();
            var set = new BindingSet();
            set.Add(w, () => source, v => source = v, v => previewed = v);
            set.LoadAll();
            Assert.AreEqual(3, w.Value);
            Assert.AreEqual(1, w.SilentSets.Count, "로드는 notify 없이(SetSilently)");
            Assert.AreEqual(3, previewed, "로드 시에도 미리보기 훅 실행(부팅/취소 재적용 경로)");
        }

        [Test]
        public void UserChange_WritesSource_AndRunsOnChanged()
        {
            bool source = false;
            bool previewed = false;
            var w = new FakeWidget<bool>();
            var set = new BindingSet();
            set.Add(w, () => source, v => source = v, v => previewed = v);
            w.SimulateUserChange(true);
            Assert.IsTrue(source, "위젯 변경 → set 호출");
            Assert.IsTrue(previewed);
            Assert.AreEqual(0, w.SilentSets.Count, "사용자 변경 경로에서 위젯을 되쓰지 않는다(루프 방지)");
        }

        [Test]
        public void OnChangedIsOptional()
        {
            float source = 0.5f;
            var w = new FakeWidget<float>();
            new BindingSet().Add(w, () => source, v => source = v);
            Assert.DoesNotThrow(() => w.SimulateUserChange(0.7f));
            Assert.AreEqual(0.7f, source);
        }

        [Test]
        public void LoadAll_RunsAllBindingsInRegistrationOrder()
        {
            var order = new List<string>();
            var wa = new FakeWidget<int>();
            var wb = new FakeWidget<int>();
            var set = new BindingSet();
            set.Add(wa, () => 1, _ => { }, _ => order.Add("a"));
            set.Add(wb, () => 2, _ => { }, _ => order.Add("b"));
            set.LoadAll();
            CollectionAssert.AreEqual(new[] { "a", "b" }, order);
        }
    }
}
