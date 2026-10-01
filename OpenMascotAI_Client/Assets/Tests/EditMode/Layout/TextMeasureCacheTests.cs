using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>로그창 행 실측 캐시(P27) — 키(텍스트·폭·글자 크기·폰트)가 하나라도 바뀌면 다시 재야 창 크기 변경·글자 크기 변경이 깨지지 않는다.</summary>
    public class TextMeasureCacheTests
    {
        static readonly object FontA = new object();
        static readonly object FontB = new object();

        [Test]
        public void SameKey_Hits()
        {
            var c = new TextMeasureCache();
            const string text = "안녕하세요";
            Assert.IsFalse(c.TryGet(text, 300f, 16f, FontA, out _), "비어 있으면 미스");
            c.Store(text, 300f, 16f, FontA, new Vector2(120f, 22f));
            Assert.IsTrue(c.TryGet(text, 300f, 16f, FontA, out var size));
            Assert.AreEqual(new Vector2(120f, 22f), size);
        }

        [Test]
        public void EqualContentDifferentInstance_Hits()
        {
            var c = new TextMeasureCache();
            c.Store(new string('가', 3), 300f, 16f, FontA, new Vector2(1f, 2f));
            Assert.IsTrue(c.TryGet("가가가", 300f, 16f, FontA, out _));
        }

        [Test]
        public void AnyKeyChange_Misses()
        {
            var c = new TextMeasureCache();
            c.Store("a", 300f, 16f, FontA, Vector2.one);
            Assert.IsFalse(c.TryGet("b", 300f, 16f, FontA, out _), "텍스트");
            Assert.IsFalse(c.TryGet("a", 301f, 16f, FontA, out _), "폭(창 크기 변경)");
            Assert.IsFalse(c.TryGet("a", 300f, 18f, FontA, out _), "글자 크기");
            Assert.IsFalse(c.TryGet("a", 300f, 16f, FontB, out _), "폰트 에셋");
            Assert.IsFalse(c.TryGet(null, 300f, 16f, FontA, out _), "null 텍스트");
        }

        [Test]
        public void InfiniteWidth_IsAValidKey()
        {
            // 시간 텍스트는 폭 제한 없이(+∞) 잰다 — 같은 무한대끼리는 같은 키.
            var c = new TextMeasureCache();
            c.Store("오후 3:04", float.PositiveInfinity, 13f, FontA, new Vector2(50f, 17f));
            Assert.IsTrue(c.TryGet("오후 3:04", float.PositiveInfinity, 13f, FontA, out var size));
            Assert.AreEqual(50f, size.x);
        }

        [Test]
        public void Store_ReplacesThePreviousEntry_AndClearForgets()
        {
            var c = new TextMeasureCache();
            c.Store("a", 300f, 16f, FontA, Vector2.one);
            c.Store("a", 200f, 16f, FontA, Vector2.zero);
            Assert.IsFalse(c.TryGet("a", 300f, 16f, FontA, out _), "한 칸 캐시 — 마지막 키만 기억");
            Assert.IsTrue(c.TryGet("a", 200f, 16f, FontA, out _));
            c.Clear();
            Assert.IsFalse(c.TryGet("a", 200f, 16f, FontA, out _));
        }
    }
}
