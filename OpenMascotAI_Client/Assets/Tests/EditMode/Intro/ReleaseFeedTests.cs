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
