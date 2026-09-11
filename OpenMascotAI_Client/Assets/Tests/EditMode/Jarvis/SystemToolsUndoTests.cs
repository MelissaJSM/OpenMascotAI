using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>시스템·디스플레이 역연산의 이전 값 파서 — 실기 장치(오디오·WMI·레지스트리) 부분은 수동 실측(스펙 §6).</summary>
    public class SystemToolsUndoTests
    {
        [Test]
        public void ParseFirstInt_ReadsPowerShellOutput()
        {
            Assert.AreEqual(1, SystemTools.ParseFirstInt("1\r\n"));
            Assert.AreEqual(0, SystemTools.ParseFirstInt(" 0 "));
            Assert.AreEqual(75, SystemTools.ParseFirstInt("75"));
            Assert.IsNull(SystemTools.ParseFirstInt(""));
            Assert.IsNull(SystemTools.ParseFirstInt("Get-ItemProperty : Cannot find path"));
        }

        [Test]
        public void ParseInts_ReadsTwoLines_OrNull()
        {
            CollectionAssert.AreEqual(new[] { 0, 1 }, SystemTools.ParseInts("0\r\n1\r\n", 2));
            Assert.IsNull(SystemTools.ParseInts("0\r\n", 2), "줄이 모자라면 null");
            Assert.IsNull(SystemTools.ParseInts("0\r\nabc", 2), "정수가 아니면 null");
        }
    }
}
