using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class StartupCommandTests
    {
        [Test]
        public void Format_QuotesExePath()
        {
            Assert.AreEqual("\"C:\\Apps\\OpenMascotAI.exe\"",
                StartupCommand.Format("C:\\Apps\\OpenMascotAI.exe"));
        }

        [Test]
        public void Format_PathWithSpaces_StaysSingleQuotedPair()
        {
            Assert.AreEqual("\"C:\\Program Files\\Open Mascot\\OpenMascotAI.exe\"",
                StartupCommand.Format("C:\\Program Files\\Open Mascot\\OpenMascotAI.exe"));
        }

        [Test]
        public void Format_NullOrEmpty_ReturnsEmpty()
        {
            Assert.AreEqual("", StartupCommand.Format(null));
            Assert.AreEqual("", StartupCommand.Format(""));
            Assert.AreEqual("", StartupCommand.Format("   "));
        }

        [Test]
        public void ValueName_IsStable()
        {
            // 레지스트리 값 이름은 한 번 배포되면 바꿀 수 없다(기존 사용자 등록이 고아가 된다).
            Assert.AreEqual("OpenMascotAI", StartupCommand.ValueName);
        }
    }
}
