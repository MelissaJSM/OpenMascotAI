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
            => Assert.AreEqual("새 버전이 있습니다: v1.2.6 (현재 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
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

        [Test] public void ApplyArgs_Build_TrailingBackslash_IsDoubled()
            // CommandLineToArgvW는 \" 를 이스케이프된 따옴표로 해석 — "D:\" 는 인자 파싱을 깨뜨린다.
            => Assert.AreEqual("-batchmode -nographics --apply-update \"D:\\\\\" 7",
                UpdateFlowModel.BuildApplyArguments(@"D:\", 7));

        [Test] public void ApplyArgs_Build_TwoTrailingBackslashes_AreDoubled()
            // 끝 백슬래시가 여럿이면 전부 이스케이프 — 하나만 더 붙이면 "D:\\\" 꼴로 다시 깨진다.
            => Assert.AreEqual("-batchmode -nographics --apply-update \"D:\\\\\\\\\" 7",
                UpdateFlowModel.BuildApplyArguments(@"D:\\", 7));

        [Test] public void HasApplyFlag_True_WhenPresent()
            => Assert.IsTrue(UpdateFlowModel.HasApplyFlag(new[] { "OpenMascotAI.exe", "--apply-update", "C:\\x", "12" }));

        [Test] public void HasApplyFlag_False_WhenAbsentOrNull()
        {
            Assert.IsFalse(UpdateFlowModel.HasApplyFlag(new[] { "OpenMascotAI.exe" }));
            Assert.IsFalse(UpdateFlowModel.HasApplyFlag(null));
        }

        [Test] public void ApplyArgs_AppDirLooksLikeFlag_IsFalse()
            => Assert.IsFalse(UpdateFlowModel.TryParseApplyArgs(new[] { "--apply-update", "-nographics", "12" }, out _, out _));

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

        [Test] public void ShouldAutoProceed_WhenLatestEqualsPending_AndNewer()
            => Assert.IsTrue(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.6", "1.2.5"));
        [Test] public void ShouldAutoProceed_False_WhenLatestMovedOn()
            => Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.7", "1.2.5"));
        [Test] public void ShouldAutoProceed_False_WhenAlreadyCurrent()
            => Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("v1.2.6", "v1.2.6", "1.2.6"));
        [Test] public void ShouldAutoProceed_False_WhenPendingEmptyOrGarbage()
        {
            Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("", "v1.2.6", "1.2.5"));
            Assert.IsFalse(UpdateFlowModel.ShouldAutoProceed("nightly", "v1.2.6", "1.2.5"));
        }
    }
}
