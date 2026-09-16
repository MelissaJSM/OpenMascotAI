using NUnit.Framework;

namespace OpenMascotAI.EditorTools.Live2DSdk.Tests
{
    /// <summary>Core 상태 판정(스펙 2026-09-16 live2d-sdk-in-repo §4.1·§6 테스트 10).</summary>
    public class CubismCoreStatusTests
    {
        const string Known = "c4599835b0349fcae774cedc6dbd0057743fa503d4cc0af8f9022ca3dd845634";

        [Test]
        public void MissingDll_IsMissing()
            => Assert.AreEqual(CubismCoreState.Missing, CubismCoreStatus.Evaluate(false, null, Known));

        [Test]
        public void MatchingHash_IsInstalled()
            => Assert.AreEqual(CubismCoreState.Installed, CubismCoreStatus.Evaluate(true, Known, Known));

        [Test]
        public void MatchingHash_IgnoresCase()
            => Assert.AreEqual(CubismCoreState.Installed, CubismCoreStatus.Evaluate(true, Known.ToUpperInvariant(), Known));

        [Test]
        public void DifferentHash_IsUnverified()
            => Assert.AreEqual(CubismCoreState.Unverified, CubismCoreStatus.Evaluate(true, "00" + Known.Substring(2), Known));

        [Test]
        public void Sha256Hex_IsLowercaseHexOfBytes()
            => Assert.AreEqual("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                CubismCoreStatus.Sha256Hex(new byte[0]));

        [Test]
        public void Spec_PinsBirp542()
        {
            Assert.AreEqual("5-r.4.2", CubismSdkSpec.Version);
            StringAssert.EndsWith("CubismSdkForUnity-5-r.4.2.unitypackage", CubismSdkSpec.DownloadUrl);
            Assert.AreEqual(7, CubismSdkSpec.PlatformFolders.Length);
        }
    }
}
