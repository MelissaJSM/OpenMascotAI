using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>외부 전송 표시(보고서 F5) — /health의 llm_mode·api_preset·web_tools 해석과 상태 줄 꼬리·상태등 표시·라벨 줄.</summary>
    public class OutboundStatusTests
    {
        const string OldServer = "{\"status\":\"ok\",\"version\":\"1.2.0\",\"model_name\":\"gemma\",\"character_name\":\"x\"}";
        const string Local = "{\"status\":\"ok\",\"model_name\":\"m\",\"character_name\":\"c\",\"llm_mode\":\"local\",\"api_preset\":\"\",\"web_tools\":false,\"tts_enabled\":true}";
        const string LocalWeb = "{\"status\":\"ok\",\"llm_mode\":\"local\",\"api_preset\":\"\",\"web_tools\":true,\"tts_enabled\":true}";
        const string ApiWeb = "{\"status\":\"ok\",\"llm_mode\":\"api\",\"api_preset\":\"openai\",\"web_tools\":true,\"tts_enabled\":false}";
        const string ApiNoPreset = "{\"llm_mode\":\"api\",\"api_preset\":\"\",\"web_tools\":false}";

        [Test]
        public void OldServer_IsUnknown_AndShowsNothing()
        {
            var o = OutboundStatus.Parse(OldServer);
            Assert.That(o.Known, Is.False);
            Assert.That(o.ShowsBadge, Is.False);
            Assert.That(o.StatusTail(), Is.Empty);
            Assert.That(o.LightLine(), Is.Empty, "구 서버(필드 없음)는 표시 없음");
        }

        [Test]
        public void NullOrGarbage_IsUnknown()
        {
            Assert.That(OutboundStatus.Parse(null).Known, Is.False);
            Assert.That(OutboundStatus.Parse("").Known, Is.False);
            Assert.That(OutboundStatus.Parse("not json").Known, Is.False);
            Assert.That(OutboundStatus.Parse("{\"llm_mode\":null}").Known, Is.False, "문자열이 아닌 값은 모름");
        }

        [Test]
        public void LocalWithoutWeb_SendsNothingOut()
        {
            var o = OutboundStatus.Parse(Local);
            Assert.That(o.Known, Is.True);
            Assert.That(o.ApiMode, Is.False);
            Assert.That(o.WebTools, Is.False);
            Assert.That(o.ShowsBadge, Is.False);
            Assert.That(o.StatusTail(), Is.Empty, "밖으로 나가는 것이 없으면 꼬리도 없다");
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 없음"));
        }

        [Test]
        public void LocalWithWeb_TailOnly_NoBadge()
        {
            var o = OutboundStatus.Parse(LocalWeb);
            Assert.That(o.ShowsBadge, Is.False, "배지는 API 모드일 때만");
            Assert.That(o.StatusTail(), Is.EqualTo(" · 웹 검색 켜짐"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 웹 검색 켜짐"));
        }

        [Test]
        public void ApiWithWeb_FullTail_AndBadge()
        {
            var o = OutboundStatus.Parse(ApiWeb);
            Assert.That(o.Known && o.ApiMode && o.WebTools, Is.True);
            Assert.That(o.Preset, Is.EqualTo("openai"));
            Assert.That(o.ShowsBadge, Is.True);
            Assert.That(o.Detail(), Is.EqualTo("외부 서비스(openai) · 웹 검색 켜짐"), "스펙 2026-10-16 character-app-ui §3-5");
            Assert.That(o.StatusTail(), Is.EqualTo(" · 외부 서비스(openai) · 웹 검색 켜짐"));
            Assert.That(o.LightLine(), Is.EqualTo("외부 전송: 외부 서비스(openai) · 웹 검색 켜짐"));
        }

        [Test]
        public void ApiWithoutPreset_SaysApiModeOnly()
        {
            var o = OutboundStatus.Parse(ApiNoPreset);
            Assert.That(o.ShowsBadge, Is.True);
            Assert.That(o.StatusTail(), Is.EqualTo(" · 외부 서비스"));
        }

        [Test]
        public void Parse_ToleratesWhitespaceAndCase()
        {
            var o = OutboundStatus.Parse("{ \"llm_mode\" : \"API\" , \"api_preset\" : \"anthropic\" , \"web_tools\" : true }");
            Assert.That(o.ApiMode, Is.True);
            Assert.That(o.Preset, Is.EqualTo("anthropic"));
            Assert.That(o.WebTools, Is.True);
        }

        [Test]
        public void Parse_UnescapesPreset_AndIgnoresKeysInsideStrings()
        {
            // 캐릭터 이름 같은 값 안의 따옴표는 \"로 이스케이프돼 있어 진짜 키("llm_mode" 바로 뒤 따옴표)와 헷갈리지 않는다.
            var json = "{\"character_name\":\"a\\\"llm_mode\\\":\\\"api\\\"\",\"llm_mode\":\"api\",\"api_preset\":\"my \\\"x\\\"\",\"web_tools\":false}";
            var o = OutboundStatus.Parse(json);
            Assert.That(o.ApiMode, Is.True);
            Assert.That(o.Preset, Is.EqualTo("my \"x\""));

            var trap = "{\"character_name\":\"\\\"llm_mode\\\":\\\"api\\\"\",\"llm_mode\":\"local\",\"web_tools\":false}";
            Assert.That(OutboundStatus.Parse(trap).ApiMode, Is.False, "값 안의 글자는 키가 아니다");
        }

        [Test]
        public void Preset_IgnoredInLocalMode_AndLongPresetTruncated()
        {
            Assert.That(OutboundStatus.Parse("{\"llm_mode\":\"local\",\"api_preset\":\"openai\",\"web_tools\":false}").Preset, Is.Empty,
                "로컬 모드면 프리셋 이름을 보이지 않는다");
            var longName = new string('p', 40);
            var o = OutboundStatus.Parse("{\"llm_mode\":\"api\",\"api_preset\":\"" + longName + "\",\"web_tools\":false}");
            Assert.That(o.Preset.Length, Is.EqualTo(OutboundStatus.MaxPresetChars + 1), "자른 뒤 말줄임표 한 글자");
            StringAssert.EndsWith("…", o.Preset);
        }

        [Test]
        public void BadgeText_IsExternalSend()
            => Assert.That(OutboundStatus.BadgeText, Is.EqualTo("외부 전송"));
    }
}
