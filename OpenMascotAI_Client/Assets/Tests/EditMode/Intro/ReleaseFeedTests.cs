using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class ReleaseFeedTests
    {
        // 실제 GitHub 응답의 함정을 담은 표본: 본문 문자열 안의 가짜 키·중괄호, 중첩 객체 안의 같은 이름 키, 자산 순서 뒤섞임.
        const string Json = @"{
  ""url"": ""https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/1"",
  ""tag_name"": ""v1.2.6"",
  ""name"": ""OpenMascotAI 1.2.6"",
  ""body"": ""assets: \""fake\"" {not an asset} [tag_name: v9.9.9]"",
  ""author"": { ""login"": ""x"", ""name"": ""OpenMascotAI-v9.9.9-win64.zip"" },
  ""assets"": [
    { ""name"": ""OpenMascotAI-v1.2.6-win64.zip.sha256"", ""size"": 91,
      ""browser_download_url"": ""https://example.com/d/OpenMascotAI-v1.2.6-win64.zip.sha256"" },
    { ""name"": ""Source.zip"", ""size"": 5, ""browser_download_url"": ""https://example.com/d/Source.zip"" },
    { ""name"": ""OpenMascotAI-v1.2.6-win64.zip"", ""size"": 268435456,
      ""browser_download_url"": ""https://example.com/d/OpenMascotAI-v1.2.6-win64.zip"",
      ""uploader"": { ""name"": ""{}"", ""size"": 1 } }
  ]
}";

        [Test] public void TryParse_PicksTag_Win64Zip_AndSha256Sidecar()
        {
            Assert.IsTrue(ReleaseFeed.TryParse(Json, out var r, out var err), err);
            Assert.AreEqual("v1.2.6", r.Tag);
            Assert.AreEqual("OpenMascotAI-v1.2.6-win64.zip", r.ZipName);
            Assert.AreEqual("https://example.com/d/OpenMascotAI-v1.2.6-win64.zip", r.ZipUrl);
            Assert.AreEqual(268435456L, r.ZipSize);
            Assert.AreEqual("https://example.com/d/OpenMascotAI-v1.2.6-win64.zip.sha256", r.Sha256Url);
        }

        [Test] public void TryParse_WithoutSidecar_LeavesSha256UrlEmpty()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":10,""browser_download_url"":""https://e/x.zip""}]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out _));
            Assert.AreEqual("", r.Sha256Url);
            Assert.AreEqual("https://e/x.zip", r.ZipUrl);
        }

        [Test] public void TryParse_NoWin64Zip_Fails()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""Source.zip"",""browser_download_url"":""https://e/s.zip""}]}";
            Assert.IsFalse(ReleaseFeed.TryParse(j, out _, out var err));
            StringAssert.Contains("-win64.zip", err);
        }

        [Test] public void TryParse_NoAssets_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _));

        [Test] public void TryParse_NoClientZip_IsTheOnlyNoReleaseFailure()
        {
            // 설정창 업데이트 탭(캐릭터 앱 C4d)이 '아직 올라온 새 버전이 없어요'로 보이는 실패는 zip이 없는 릴리스뿐 — 다른 해석 실패는 아니다
            const string serverOnly = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI_Server-v1.0.0.zip"",""browser_download_url"":""https://e/s.zip""}]}";
            Assert.IsFalse(ReleaseFeed.TryParse(serverOnly, out _, out _, out var noZip));
            Assert.IsTrue(noZip);
            Assert.IsFalse(ReleaseFeed.TryParse(@"{""tag_name"":""v1.0.0""}", out _, out _, out noZip));
            Assert.IsFalse(noZip, "assets 없음은 응답 문제");
            Assert.IsFalse(ReleaseFeed.TryParse("not json", out _, out _, out noZip));
            Assert.IsFalse(noZip);
            Assert.IsTrue(ReleaseFeed.TryParse(Json, out _, out _, out noZip));
            Assert.IsFalse(noZip);
        }

        [Test] public void TryParse_NoTag_Fails()
            => Assert.IsFalse(ReleaseFeed.TryParse(@"{""assets"":[]}", out _, out _));

        [TestCase("")] [TestCase(null)] [TestCase("not json")] [TestCase("{\"tag_name\": \"v1\", \"assets\": [ {\"name\": \"x")]
        public void TryParse_Garbage_FailsWithoutThrowing(string j)
            => Assert.IsFalse(ReleaseFeed.TryParse(j, out _, out _));

        [Test] public void LatestApiUrl()
            => Assert.AreEqual("https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest",
                ReleaseFeed.LatestApiUrl("MelissaJSM", "OpenMascotAI"));

        [Test] public void TryParse_BomPrefixed_StillParses()
        {
            Assert.IsTrue(ReleaseFeed.TryParse("\uFEFF" + Json, out var r, out var err), err);
            Assert.AreEqual("v1.2.6", r.Tag);
        }

        [Test] public void TryParse_RealGitHubKeyOrder_NestedUploaderBeforeSize()
        {
            const string j = @"{""tag_name"":""v1.2.6"",""assets"":[
  { ""url"": ""https://api.github.com/x"", ""id"": 1, ""name"": ""OpenMascotAI-v1.2.6-win64.zip"", ""label"": null,
    ""uploader"": { ""login"": ""x"", ""id"": 2 }, ""content_type"": ""application/zip"", ""size"": 123,
    ""browser_download_url"": ""https://e/real.zip"" }
]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out var err), err);
            Assert.AreEqual("https://e/real.zip", r.ZipUrl);
            Assert.AreEqual(123L, r.ZipSize);
        }

        // ── 릴리스 노트 주소·자산 digest(D36·A8 #14) ──

        // 중첩된 html_url(author·uploader)이 최상위보다 먼저 나오게 둔다 — 앞에서부터 처음 만난 키를 쓰는 구현이면 여기서 걸린다(K3 검토).
        const string WithNotes = @"{
  ""url"": ""https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/1"",
  ""author"": { ""login"": ""x"", ""html_url"": ""https://github.com/x"" },
  ""assets"": [
    { ""name"": ""OpenMascotAI-v1.3.0-win64.zip"", ""size"": 100,
      ""uploader"": { ""html_url"": ""https://github.com/u"" },
      ""digest"": ""sha256:AFE49E9AFFA232FAA8212AED035417166F6ADE9B9470ACB53D4DBD28C0504E8D"",
      ""browser_download_url"": ""https://e/x.zip"" }
  ],
  ""tag_name"": ""v1.3.0"",
  ""html_url"": ""https://github.com/MelissaJSM/OpenMascotAI/releases/tag/v1.3.0""
}";

        [Test] public void TryParse_ReadsReleasePageUrl_NotNestedOnes()
        {
            Assert.IsTrue(ReleaseFeed.TryParse(WithNotes, out var r, out var err), err);
            Assert.AreEqual("https://github.com/MelissaJSM/OpenMascotAI/releases/tag/v1.3.0", r.HtmlUrl);
        }

        [Test] public void TryParse_OnlyNestedHtmlUrl_LeavesEmpty()
        {
            const string j = @"{""author"":{""html_url"":""https://github.com/x""},""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":10,""uploader"":{""html_url"":""https://github.com/u""},""browser_download_url"":""https://e/x.zip""}]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out var err), err);
            Assert.AreEqual("", r.HtmlUrl, "최상위 html_url이 없으면 중첩된 것을 대신 쓰지 않는다");
        }

        [Test] public void TryParse_ReadsZipDigest_AsLowercaseHex()
        {
            Assert.IsTrue(ReleaseFeed.TryParse(WithNotes, out var r, out _));
            Assert.AreEqual("afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d", r.ZipSha256);
        }

        [Test] public void TryParse_NoNotesNoDigest_LeavesEmpty()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[{""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":10,""digest"":null,""browser_download_url"":""https://e/x.zip""}]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out _));
            Assert.AreEqual("", r.HtmlUrl);
            Assert.AreEqual("", r.ZipSha256);
        }

        [TestCase("sha256:afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d", "afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d")]
        [TestCase("SHA256:AFE49E9AFFA232FAA8212AED035417166F6ADE9B9470ACB53D4DBD28C0504E8D", "afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d")]
        [TestCase("sha512:abcd", "")]
        [TestCase("sha256:xyz", "")]
        [TestCase("afe49e9affa232faa8212aed035417166f6ade9b9470acb53d4dbd28c0504e8d", "")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void ParseSha256Digest(string digest, string expected)
            => Assert.AreEqual(expected, ReleaseFeed.ParseSha256Digest(digest));

        [Test] public void TryParse_AssetWithEmptyUrl_IsIgnored()
        {
            const string j = @"{""tag_name"":""v1.0.0"",""assets"":[
  {""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":1,""browser_download_url"":""""},
  {""name"":""OpenMascotAI-v1.0.0-win64.zip"",""size"":2,""browser_download_url"":""https://e/real.zip""}
]}";
            Assert.IsTrue(ReleaseFeed.TryParse(j, out var r, out var err), err);
            Assert.AreEqual("https://e/real.zip", r.ZipUrl);
            Assert.AreEqual(2L, r.ZipSize);
        }
    }
}
