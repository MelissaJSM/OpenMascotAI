using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>빌드 산출물 규칙(R5·G13) — 버전 표식 파일 형식과 산출물에서 지우는 폴더.</summary>
    public class ReleaseLayoutTests
    {
        [Test] public void VersionFileName_IsVersionTxt() => Assert.AreEqual("version.txt", ReleaseLayout.VersionFileName);

        [Test] public void FormatVersionFile_IsOneTrimmedLine()
            => Assert.AreEqual("1.2.6\n", ReleaseLayout.FormatVersionFile(" 1.2.6 "));


        [Test] public void PrunedBuildDirs_AreArm64PluginsAndKeywordModel()
            => CollectionAssert.AreEquivalent(
                new[] { "OpenMascotAI_Data/Plugins/ARM64", "OpenMascotAI_Data/StreamingAssets/Keyword" },
                ReleaseLayout.PrunedBuildDirs);

        [Test] public void PrunedBuildDirs_NeverTouchRuntimeFolders()
        {
            // 음성 감지 모델(Vad)과 x64 플러그인은 앱이 실제로 쓴다 — 가지치기 목록에 섞이면 빌드가 깨진다.
            foreach (var d in ReleaseLayout.PrunedBuildDirs)
            {
                StringAssert.DoesNotContain("Vad", d);
                StringAssert.DoesNotContain("x86_64", d);
                Assert.That(d, Does.StartWith(UpdatePlan.DataDirName + "/"), "가지치기는 _Data 안에서만");
            }
        }

        [Test] public void PruneTargets_AreUnderTheBuildDir_WithOsSeparators()
        {
            var build = Path.Combine("C:", "Build");
            var targets = ReleaseLayout.PruneTargets(build).ToList();
            Assert.AreEqual(ReleaseLayout.PrunedBuildDirs.Length, targets.Count);
            foreach (var t in targets) StringAssert.StartsWith(build, t);
            Assert.That(targets, Has.Some.EndsWith(Path.Combine("Plugins", "ARM64")));
            Assert.That(targets, Has.Some.EndsWith(Path.Combine("StreamingAssets", "Keyword")));
        }

        // ── 빌드 산출물의 PC 이름(K1 검토 중 발견) ─────────────────────────────────

        [Test] public void PrunedBuildFiles_IsBuildInfo()
            // Assets/StreamingAssets/build_info("Build from <PC 이름> at …", 코드 참조 0건)가 릴리스 zip에 실려 빌드한 PC 이름이 새어 나갔다.
            => CollectionAssert.AreEquivalent(new[] { "OpenMascotAI_Data/StreamingAssets/build_info" }, ReleaseLayout.PrunedBuildFiles);

        [Test] public void PrunedBuildFiles_StayInsideData_AndNeverTouchRuntimeFiles()
        {
            foreach (var f in ReleaseLayout.PrunedBuildFiles)
            {
                Assert.That(f, Does.StartWith(UpdatePlan.DataDirName + "/"), "가지치기는 _Data 안에서만");
                StringAssert.DoesNotContain("Vad", f);
                Assert.AreNotEqual(ReleaseLayout.VersionFileName, Path.GetFileName(f), "version.txt는 패키징이 대조한다");
            }
        }

        [Test] public void PruneFileTargets_AreUnderTheBuildDir_WithOsSeparators()
        {
            var build = Path.Combine("C:", "Build");
            var targets = ReleaseLayout.PruneFileTargets(build).ToList();
            Assert.AreEqual(ReleaseLayout.PrunedBuildFiles.Length, targets.Count);
            Assert.AreEqual(Path.Combine(build, "OpenMascotAI_Data", "StreamingAssets", "build_info"), targets[0]);
        }

        // ── 패키징 스크립트와의 대조(K1 검토 후속) — 같은 목록이 C#과 PowerShell 두 곳에 있어 한쪽만 고치면 어긋난다 ──

        /// <summary>scripts/package-release.ps1 본문(저장소 루트 = Assets의 두 단계 위).</summary>
        static string PackageScript()
        {
            var path = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "scripts", "package-release.ps1"));
            Assert.IsTrue(File.Exists(path), "패키징 스크립트 없음: " + path);
            return File.ReadAllText(path);
        }

        /// <summary>ps1의 "$Name = @('a', 'b')" 목록 → 문자열 배열. 못 찾으면 실패.</summary>
        static string[] PsList(string script, string name)
        {
            var m = Regex.Match(script, @"^\s*\$" + name + @"\s*=\s*@\(([^)]*)\)", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "$" + name + " 목록을 찾지 못함");
            return Regex.Matches(m.Groups[1].Value, "'([^']*)'").Cast<Match>().Select(x => x.Groups[1].Value).ToArray();
        }

        [Test] public void PackageScript_ExcludedDirs_MatchPrunedBuildDirs()
            => CollectionAssert.AreEquivalent(ReleaseLayout.PrunedBuildDirs, PsList(PackageScript(), "ClientExcludedDirs"));

        [Test] public void PackageScript_ExcludedFiles_MatchPrunedBuildFiles()
            => CollectionAssert.AreEquivalent(ReleaseLayout.PrunedBuildFiles, PsList(PackageScript(), "ClientExcludedFiles"));

        [Test] public void PackageScript_VersionFile_MatchesAndIsAllowed()
        {
            var script = PackageScript();
            var m = Regex.Match(script, @"^\s*\$VersionFileName\s*=\s*'([^']*)'", RegexOptions.Multiline);
            Assert.IsTrue(m.Success, "$VersionFileName을 찾지 못함");
            Assert.AreEqual(ReleaseLayout.VersionFileName, m.Groups[1].Value);
            CollectionAssert.Contains(PsList(script, "ClientRootFiles"), ReleaseLayout.VersionFileName, "버전 표식 파일이 zip 허용 목록에 있어야 한다");
        }
    }
}
