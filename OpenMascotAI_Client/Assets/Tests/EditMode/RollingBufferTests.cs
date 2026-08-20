using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class RollingBufferTests
    {
        [Test]
        public void Append_UnderCapacity_KeepsAll()
        {
            var buf = new RollingBuffer(5);
            buf.Append(new float[] { 1, 2, 3 }, 0, 3);
            Assert.That(buf.Count, Is.EqualTo(3));
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 1, 2, 3 }));
        }

        [Test]
        public void Append_OverCapacity_KeepsNewestInOrder()
        {
            var buf = new RollingBuffer(3);
            buf.Append(new float[] { 1, 2, 3, 4, 5 }, 0, 5);
            Assert.That(buf.Count, Is.EqualTo(3));
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 3, 4, 5 }));
        }

        [Test]
        public void Append_MultipleCalls_WrapsCorrectly()
        {
            var buf = new RollingBuffer(4);
            buf.Append(new float[] { 1, 2, 3 }, 0, 3);
            buf.Append(new float[] { 4, 5 }, 0, 2);
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 2, 3, 4, 5 }));
        }

        [Test]
        public void Clear_EmptiesBuffer()
        {
            var buf = new RollingBuffer(3);
            buf.Append(new float[] { 1, 2 }, 0, 2);
            buf.Clear();
            Assert.That(buf.Count, Is.EqualTo(0));
            Assert.That(buf.ToArray(), Is.Empty);
        }
    }
}
