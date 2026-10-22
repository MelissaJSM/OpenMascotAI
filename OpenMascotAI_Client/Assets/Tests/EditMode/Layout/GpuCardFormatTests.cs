using NUnit.Framework;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-09-09 §4-2, 화면 말은 2026-10-16 character-app-ui §3-5 — 캐릭터 앱 C4c) — 경계값과 JsonUtility null 계약.</summary>
    public class GpuCardFormatTests
    {
        [TearDown] public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void English_TranslatesLoadRolesAndNotes()
        {
            Loc.Init(Loc.English, "{\"entries\":[" +
                "{\"ko\":\"그래픽카드 {0}\",\"en\":\"Graphics card {0}\",\"ctx\":\"\"}," +
                "{\"ko\":\"사용률 {0}%\",\"en\":\"Usage {0}%\",\"ctx\":\"\"}," +
                "{\"ko\":\"대화 모델\",\"en\":\"Chat model\",\"ctx\":\"\"}," +
                "{\"ko\":\"감정 분석\",\"en\":\"Emotion analysis\",\"ctx\":\"\"}," +
                "{\"ko\":\"목소리\",\"en\":\"Voice\",\"ctx\":\"\"}," +
                "{\"ko\":\"사용 중인 기능 없음\",\"en\":\"No features in use\",\"ctx\":\"\"}," +
                "{\"ko\":\"자동으로 고른 그래픽카드: {0}\",\"en\":\"Picked automatically: {0}\",\"ctx\":\"\"}]}");
            Assert.AreEqual("Graphics card 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
            Assert.AreEqual("44.8 / 47.4 GB · Usage 37%", GpuCardFormat.Usage(45830, 48565, 37));
            Assert.AreEqual("Chat model · Emotion analysis", GpuCardFormat.Roles(new[] { "LLM", "감정분석" }));
            Assert.AreEqual("No features in use", GpuCardFormat.Roles(null));
            Assert.AreEqual("Picked automatically: Voice · Emotion analysis", GpuCardFormat.AutoNote(new[] { "TTS", "감정분석" }));
        }

        [Test] public void Title_JoinsIdAndName() => Assert.AreEqual("그래픽카드 0 · NVIDIA RTX A6000", GpuCardFormat.Title(0, "NVIDIA RTX A6000"));
        [Test] public void Title_EmptyName() => Assert.AreEqual("그래픽카드 1", GpuCardFormat.Title(1, ""));

        [Test] public void Usage_GbOneDecimalWithLoad() => Assert.AreEqual("44.8 / 47.4 GB · 사용률 37%", GpuCardFormat.Usage(45830, 48565, 37));
        [Test] public void Usage_OmitsLoadWhenNegative() => Assert.AreEqual("44.8 / 47.4 GB", GpuCardFormat.Usage(45830, 48565, -1));
        [Test] public void Usage_UnknownUsed() => Assert.AreEqual("? / 24.0 GB · 사용률 4%", GpuCardFormat.Usage(-1, 24576, 4));
        [Test] public void Usage_ZeroTotal() => Assert.AreEqual("? / ? GB", GpuCardFormat.Usage(-1, 0, -1));

        [Test] public void Roles_Joined() => Assert.AreEqual("대화 모델 · 목소리 · 감정 분석", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석" }));
        [Test] public void Roles_EmptyOrNull()
        {
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(new string[0]));
            Assert.AreEqual("사용 중인 기능 없음", GpuCardFormat.Roles(null));
        }

        [Test]
        public void RoleName_GlossaryNamesForServerTags_UnknownStays()
        {
            // 캐릭터 앱 C4c(스펙 2026-10-16 §3-5): 서버 태그(Core/hardware/gpu_roles.py)는 그대로 받고 화면 이름만 용어 사전으로
            Assert.AreEqual("대화 모델", GpuCardFormat.RoleName("LLM"));
            Assert.AreEqual("목소리", GpuCardFormat.RoleName("TTS"));
            Assert.AreEqual("감정 분석", GpuCardFormat.RoleName("감정분석"));
            Assert.AreEqual("음성 인식", GpuCardFormat.RoleName("ASR"));
            Assert.AreEqual("NEW_ROLE", GpuCardFormat.RoleName("NEW_ROLE"), "모르는 태그는 그대로");
            Assert.AreEqual("", GpuCardFormat.RoleName(null));
        }

        [Test] public void AutoNote_Joined() => Assert.AreEqual("자동으로 고른 그래픽카드: 목소리 · 음성 인식", GpuCardFormat.AutoNote(new[] { "TTS", "ASR" }));
        [Test] public void AutoNote_EmptyOrNull()
        {
            Assert.AreEqual("", GpuCardFormat.AutoNote(new string[0]));
            Assert.AreEqual("", GpuCardFormat.AutoNote(null));
        }

        [Test] public void WaitingForServer_IsHaeyo() => Assert.AreEqual("서버에 연결되면 보여요", GpuCardFormat.WaitingForServer);

        [Test] public void JsonUtility_MissingIntKeepsDefault_ButNullBecomesZero()
        {
            // 실측(2026-09-09): 필드 누락은 기본값(-1)이 남지만 JSON null은 int 필드에 0을 쓴다.
            // 그래서 서버(gpu_report)가 측정 불가를 null이 아니라 -1로 보낸다 — 이 계약 위에 Usage(음수 생략)가 서 있다.
            var missing = UnityEngine.JsonUtility.FromJson<Probe>("{}");
            var nul = UnityEngine.JsonUtility.FromJson<Probe>("{\"gpu_load\":null,\"gpu_roles\":null}");
            var neg = UnityEngine.JsonUtility.FromJson<Probe>("{\"gpu_load\":-1,\"gpu_roles\":[]}");
            var val = UnityEngine.JsonUtility.FromJson<Probe>("{\"gpu_load\":37,\"gpu_roles\":[\"LLM\"]}");
            Assert.AreEqual(-1, missing.gpu_load); Assert.IsNull(missing.gpu_roles);
            Assert.AreEqual(0, nul.gpu_load);      // null → 0 (함정: 서버는 null을 보내면 안 된다)
            Assert.AreEqual(-1, neg.gpu_load); Assert.IsTrue(neg.gpu_roles == null || neg.gpu_roles.Length == 0);
            Assert.AreEqual(37, val.gpu_load); Assert.AreEqual("LLM", val.gpu_roles[0]);
        }

        [System.Serializable] class Probe { public int gpu_load = -1; public string[] gpu_roles; }
    }
}
