using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdateFlowModelTests
    {
        [Test] public void ShouldAsk_Newer_AndNotSkipped() => Assert.IsTrue(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.6", ""));
        [Test] public void ShouldAsk_False_WhenDisabled() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(false, "1.2.5", "v1.2.6", ""));
        [Test] public void ShouldAsk_False_WhenSameOrOlder()
        {
            Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.5", ""));
            Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.4", ""));
        }
        [Test] public void ShouldAsk_False_WhenSkippedSameVersion() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.6", "v1.2.6"));
        [Test] public void ShouldAsk_True_WhenSkippedIsOlderThanLatest() => Assert.IsTrue(UpdateFlowModel.ShouldAsk(true, "1.2.5", "v1.2.7", "v1.2.6"));
        [Test] public void ShouldAsk_False_WhenTagUnparseable() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "1.2.5", "nightly", ""));
        [Test] public void ShouldAsk_False_WhenCurrentUnparseable() => Assert.IsFalse(UpdateFlowModel.ShouldAsk(true, "dev", "v1.2.6", ""));

        [Test] public void PromptText_UsesVPrefixBothSides()
            => Assert.AreEqual("새 버전 v1.2.6을 사용할 수 있습니다 (현재 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
        [Test] public void DownloadingStatus_MentionsVersion()
            => Assert.AreEqual("v1.2.6 빌드를 내려받고 있습니다…", UpdateFlowModel.DownloadingStatus("1.2.6"));
        [Test] public void Labels_AreFixed()
        {
            Assert.AreEqual("지금 업데이트", UpdateFlowModel.UpdateNowLabel);
            Assert.AreEqual("나중에", UpdateFlowModel.LaterLabel);
            Assert.AreEqual("업데이트 내려받는 중", UpdateFlowModel.DownloadLabel);
        }

        [Test] public void ApplyArgs_Build()
            => Assert.AreEqual("-batchmode -nographics --apply-update \"C:\\Apps\\Open Mascot\" 1234",
                UpdateFlowModel.BuildApplyArguments(@"C:\Apps\Open Mascot", 1234));

        [Test] public void ApplyArgs_Parse_AfterRuntimeUnquoting()
        {
            // 런타임(GetCommandLineArgs)은 따옴표를 벗겨 준다 — 벗겨진 형태로 파싱
            Assert.IsTrue(UpdateFlowModel.TryParseApplyArgs(
                new[] { "OpenMascotAI.exe", "-batchmode", "-nographics", "--apply-update", @"C:\Apps\Open Mascot", "1234" },
                out var dir, out var pid));
            Assert.AreEqual(@"C:\Apps\Open Mascot", dir);
            Assert.AreEqual(1234, pid);
        }
        [Test] public void ApplyArgs_MissingPid_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "--apply-update", "C:\\x" }, out _, out _));
        [Test] public void ApplyArgs_NonNumericPid_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "--apply-update", "C:\\x", "abc" }, out _, out _));
        [Test] public void ApplyArgs_NoFlag_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "OpenMascotAI.exe" }, out _, out _));
        [Test] public void ApplyArgs_Null_IsFalse() => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(null, out _, out _));
    }
}
