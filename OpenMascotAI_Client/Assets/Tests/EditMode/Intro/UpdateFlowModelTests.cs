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
            => Assert.AreEqual("새 버전이 있어요: v1.2.6 (지금 v1.2.5)", UpdateFlowModel.PromptText("1.2.5", "v1.2.6"));
        [Test] public void DownloadingStatus_MentionsVersion()
            => Assert.AreEqual("v1.2.6 버전을 받는 중이에요…", UpdateFlowModel.DownloadingStatus("1.2.6"));
        [Test] public void Labels_AreFixed()
        {
            Assert.AreEqual("지금 업데이트", UpdateFlowModel.UpdateNowLabel);
            Assert.AreEqual("나중에", UpdateFlowModel.LaterLabel);
            Assert.AreEqual("업데이트 받는 중", UpdateFlowModel.DownloadLabel);
        }
        [Test] public void StatusTexts_AreHaeyo()
        {
            // 업데이트 창 상태 문구(스펙 2026-10-16 §5-2 — 캐릭터 앱 C4d): 해요체, '검증'·'내려받기' 대신 '확인'·'받기'
            Assert.AreEqual("받은 파일을 확인하는 중이에요…", UpdateFlowModel.VerifyingStatus);
            Assert.AreEqual("업데이트 파일을 준비하는 중이에요…", UpdateFlowModel.ExtractingStatus);
            Assert.AreEqual("업데이트하려고 다시 시작할게요…", UpdateFlowModel.RestartingStatus);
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

        // ── 무결성 검증 방법(D36) — 사이드카가 없으면 자산 digest·크기로, 둘 다 없으면 묻는다 ──

        static ReleaseInfo Info(string sidecar = "", string digest = "", long size = 0)
            => new ReleaseInfo { Tag = "v1.3.0", ZipUrl = "https://e/x.zip", Sha256Url = sidecar, ZipSha256 = digest, ZipSize = size };

        const string Hex = "afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d";

        [Test] public void Verification_SidecarWins()
            => Assert.AreEqual(UpdateVerification.Sidecar, UpdateFlowModel.VerificationFor(Info("https://e/x.zip.sha256", Hex, 10)));

        [Test] public void Verification_DigestWithoutSidecar()
            => Assert.AreEqual(UpdateVerification.Digest, UpdateFlowModel.VerificationFor(Info("", Hex, 10)));

        [Test] public void Verification_SizeOnly()
            => Assert.AreEqual(UpdateVerification.SizeOnly, UpdateFlowModel.VerificationFor(Info("", "", 10)));

        [Test] public void Verification_Nothing_IsNone()
        {
            Assert.AreEqual(UpdateVerification.None, UpdateFlowModel.VerificationFor(Info()));
            Assert.AreEqual(UpdateVerification.None, UpdateFlowModel.VerificationFor(null));
        }

        [TestCase(100L, 100L, true)]
        [TestCase(100L, 99L, false)]
        [TestCase(0L, 99L, true)]     // 크기를 모르면 크기 검사는 생략
        public void SizeMatches(long expected, long actual, bool ok) => Assert.AreEqual(ok, UpdateFlowModel.SizeMatches(expected, actual));

        [Test] public void UnverifiedPrompt_Texts()
        {
            Assert.AreEqual("이 업데이트 파일이 온전한지 확인할 방법이 없어요. 그래도 설치할까요?", UpdateFlowModel.UnverifiedPromptText);
            Assert.AreEqual("그래도 설치", UpdateFlowModel.InstallAnywayLabel);
        }

        // ── 릴리스 노트 링크(A8 #14) ──

        [TestCase("https://github.com/MelissaJSM/OpenMascotAI/releases/tag/v1.3.0", true)]
        [TestCase("http://github.com/x", false)]
        [TestCase("file:///C:/x.html", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsOpenableNotesUrl(string url, bool ok) => Assert.AreEqual(ok, UpdateFlowModel.IsOpenableNotesUrl(url));

        [Test] public void NotesLabel() => Assert.AreEqual("바뀐 점 보기 ↗", UpdateFlowModel.NotesLabel, "관리 패널 업데이트 탭과 같은 이름");
    }
}
