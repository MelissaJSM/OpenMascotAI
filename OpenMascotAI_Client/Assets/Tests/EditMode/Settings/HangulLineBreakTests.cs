// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/HangulLineBreakTests.cs
// 한글 줄바꿈 현대 규칙(캐릭터 앱 C7·C8 Task 1) — TextMeshPro 설정(Assets/TextMesh Pro/Resources/TMP Settings.asset)이 한글을 띄어쓰기에서만 끊게
// (m_UseModernHangulLineBreakingRules: 1 — 옛 규칙은 한글 글자 사이 어디서나 끊어 '비밀/번호'·'서버 연결을 기다리/는 중…'처럼 낱말이 갈라졌다) 되어 있고,
// 그 규칙에서 한 낱말이 되어 좁은 칸을 넘던 줄 이름이 띄어 쓰였으며(그래픽 탭 '비스듬한 면 선명하게 (이방성 필터링)'), 높이가 고정된 안내 칸의 글 높이 맞춤 표
// (SettingsLayoutSpec.FitTexts)가 안내 글 여덟 곳만 가리키는지 본다. 같은 설정 파일의 일반 대체 글꼴(캐릭터 앱 C9 — 바깥 링크 표시 '↗'를 단색 글자로)도 본다.
// 설정 파일은 YAML 글로 읽는다(이 테스트 어셈블리는 TextMeshPro를 참조하지 않는다).
// EN: Pins the modern Hangul line-breaking flag in TMP Settings, the spaced anisotropic label, the hint-box fit table and the
//     general fallback font (so the external-link arrow draws as a plain glyph).
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class HangulLineBreakTests
    {
        [Test]
        public void TmpSettings_BreakHangulAtSpaces()
        {
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "TextMesh Pro", "Resources", "TMP Settings.asset"));
            StringAssert.Contains("\n  m_UseModernHangulLineBreakingRules: 1", yaml.Replace("\r\n", "\n"),
                "한글을 띄어쓰기에서 끊는다(현대 규칙) — 0이면 한글 글자 사이 어디서나 끊는다");
        }

        /// <summary>GalmuriMono9 SDF(Assets/Fonts — 저장소 밖 글꼴 폴더, 씬의 글꼴 참조와 같은 꼴)의 GUID.</summary>
        const string MonoFontGuid = "6c6db18049df8b849946d2a5dd4dcded";

        [Test]
        public void TmpSettings_FallBackToTheMonoFont_ForTheLinkArrow()
        {
            // '↗'(바깥 링크 — 관리 패널과 같은 표시)는 본문 글꼴 Galmuri11에 없어 기본 스프라이트(컬러 이모지 — 파란 화살표)로 그려졌다(C4cd 계획 확인).
            // 일반 대체 글꼴로 GalmuriMono9(단색 — 글 색을 따른다)를 둔다(캐릭터 앱 C9). 글꼴 에셋은 고치지 않는다.
            var yaml = File.ReadAllText(Path.Combine(Application.dataPath, "TextMesh Pro", "Resources", "TMP Settings.asset")).Replace("\r\n", "\n");
            StringAssert.Contains("\n  m_fallbackFontAssets:\n  - {fileID: 11400000, guid: " + MonoFontGuid + ", type: 2}\n", yaml);
        }

        [Test]
        public void AnisotropicLabel_BreaksBeforeTheParenthesis()
        {
            // 현대 규칙은 띄어쓰기에서만 끊는다 — '선명하게(이방성'이 한 낱말이면 200px 칸에서 세 줄이 된다(옛 규칙은 두 줄)
            Assert.That(SettingsLayoutSpec.AnisotropicLabel, Is.EqualTo("비스듬한 면 선명하게 (이방성 필터링)"));
            Assert.That(SettingsLayoutSpec.SceneTexts.Single(t => t.To == SettingsLayoutSpec.AnisotropicLabel).From,
                Is.EqualTo("비스듬한 면 선명하게(이방성 필터링)"), "옛 글자 = 캐릭터 앱 C4a가 구운 글(씬의 지금 글)");
        }

        [Test]
        public void FitTexts_AreTheEightHintTexts()
        {
            var fit = SettingsLayoutSpec.FitTexts;
            Assert.That(fit.Distinct().Count(), Is.EqualTo(fit.Count), "같은 글을 두 번 맞추지 않는다");
            Assert.That(fit.Count(p => p.StartsWith("SettingPanel/ContentArea/")), Is.EqualTo(4), "설정 창 — 일반 탭 안내 셋 + 감정 이미지 안내");
            Assert.That(fit.Count(p => p.StartsWith("CharacterMappingPanel/Body/Viewport/Content/")), Is.EqualTo(4), "표정·모션 창 — 모션 고르기 안내 + 빈 목록 안내 셋");
            Assert.That(fit, Has.Member("SettingPanel/ContentArea/Etc/Viewport/Content/DoNotDisturbCard/DndHint"), "영어 안내가 말줄임으로 잘리던 방해 금지 안내");
        }
    }
}
