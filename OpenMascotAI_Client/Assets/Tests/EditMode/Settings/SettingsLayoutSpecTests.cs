// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsLayoutSpecTests.cs
// 설정 탭 카드 순서의 단일 진실(SettingsLayoutSpec)이 스펙 2026-10-07 §2와 같고 자기모순이 없는지, 그리고 MainScene에
// 새 카드 머리글이 구워져 있고 없어진 머리글이 남아 있지 않은지(베이커 실행 여부) 검사한다.
// EN: Guards the settings-card order spec (single source of truth) against the design doc and checks MainScene carries
//     the merged-card headers while the retired ones are gone.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsLayoutSpecTests
    {
        static string[] Ids(string page) => SettingsLayoutSpec.CardsOf(page).Select(c => c.Id).ToArray();
        static string[] Rows(string page, string card) => SettingsLayoutSpec.CardsOf(page).First(c => c.Id == card).Rows;

        [Test]
        public void Pages_AreTheFiveSceneBakedTabs()
        {
            // 자비스·사운드·음성은 코드가 행을 만들어 스펙 밖(JarvisTabController.BuildRows 순서)이다.
            Assert.That(SettingsLayoutSpec.PageIds, Is.EqualTo(new[] { "Menu", "Graphic", "Monitoring", "Etc" }));
            foreach (var page in SettingsLayoutSpec.PageIds)
                Assert.That(SettingsLayoutSpec.CardsOf(page), Is.Not.Empty, page);
        }

        [Test]
        public void CharacterTab_PutsEssentialsFirstAndEmotionImagesLast()
        {
            Assert.That(Ids("Menu"), Is.EqualTo(new[] { "CharacterCard", "SizeCard", "BubbleInputCard", "ReactionCard", "EmotionImageCard" }));
            // 말풍선·입력 = 말풍선 표시 → 입력창 표시(그래픽 탭에서, 숨김 포함) → 폰트 크기. 키보드 입력 토글은 입력창 표시의 "숨김"으로 합쳤다.
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
        }

        [Test]
        public void KeyboardToggle_IsRetired_AndFoldedIntoInputBoxDropdown()
        {
            Assert.That(SettingsLayoutSpec.RetiredRows, Does.Contain("IsKeyboard"));
            foreach (var page in SettingsLayoutSpec.PageIds)
                foreach (var card in SettingsLayoutSpec.CardsOf(page))
                    if (card.Rows != null) Assert.That(card.Rows, Has.No.Member("IsKeyboard"), card.Id);
            // 드롭다운 인덱스가 저장값 — ChatInputModeModel 순서(항상·근접·숨김)와 칸 수가 맞아야 한다.
            var options = SettingsLayoutSpec.DropdownOptions["IconFade"];
            Assert.AreEqual(ChatInputModeModel.Hidden + 1, options.Length);
            StringAssert.Contains("숨김", options[ChatInputModeModel.Hidden]);
        }

        [Test]
        public void GraphicsTab_StartsWithTargetMonitorAndHasNoIconCard()
        {
            Assert.That(Ids("Graphic"), Is.EqualTo(new[] { "TargetMonitorCard", "PresetCard", "FrameRateCard", "AntiAliasingCard", "GraphicsEtcCard" }));
        }

        [Test]
        public void ServerTab_ConnectionFirst_RebootLastAlone()
        {
            Assert.That(Ids("Monitoring"), Is.EqualTo(new[] { "ConnectionCard", "StatusCard", "GpuCard", "RebootCard" }));
            Assert.That(Rows("Monitoring", "StatusCard"), Is.EqualTo(new[] { "Status" }));
            Assert.That(Rows("Monitoring", "RebootCard"), Is.EqualTo(new[] { "ForceReset" }));
        }

        [Test]
        public void EtcTab_EightCards_GroupedByTopic()
        {
            Assert.That(Ids("Etc"), Is.EqualTo(new[]
            {
                "LanguageCard", "WindowScaleCard", "StartupCard", "RealTalkCard",
                "NotificationFilterCard", "DoNotDisturbCard", "EmotionAnalysisCard", "HotkeyCard",
            }));
            Assert.That(Rows("Etc", "StartupCard"), Is.EqualTo(new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }));
            Assert.That(Rows("Etc", "RealTalkCard"), Is.EqualTo(new[]
                { "RealtimePixel", "minSendInterval", "CaptureMonitor", "SpeakLevel", "IsRealTalkLookup", "IsCaptureVisible" }));
            Assert.That(Rows("Etc", "NotificationFilterCard"), Is.EqualTo(new[]
                { "AlertNotification", "NotiAllowRow", "NotiBlockRow", "NotiIntervalRow", "NotiCollectToggle", "NotiHint" }));
        }

        [Test]
        public void MergedCards_HaveNewHeaders_AndRetiredHeadersAreListed()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf("BubbleInputCard"), Is.EqualTo("말풍선·입력"));
            Assert.That(SettingsLayoutSpec.HeaderOf("StartupCard"), Is.EqualTo("시작할 때"));
            Assert.That(SettingsLayoutSpec.HeaderOf("RealTalkCard"), Is.EqualTo("리얼톡"));
            Assert.That(SettingsLayoutSpec.HeaderOf("NotificationFilterCard"), Is.EqualTo("알림 설정"));
            Assert.That(SettingsLayoutSpec.HeaderOf("RebootCard"), Is.EqualTo("서버 재부팅"));
            Assert.That(SettingsLayoutSpec.HeaderOf("CharacterCard"), Is.Null, "머리글을 바꾸지 않는 카드는 null");
            Assert.That(SettingsLayoutSpec.RetiredHeaders, Is.SupersetOf(new[]
            {
                "아이콘 설정", "입력 설정", "폰트 사이즈 설정", "윈도우 시작", "마이크·리얼톡 복원", "하루 첫 인사",
                "알림 감지 설정", "알림 필터", "발화 적극성", "리얼톡 검색", "화면 캡처 설정",
            }));
        }

        [Test]
        public void Spec_HasNoDuplicateCardIdsOrRows()
        {
            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var ids = Ids(page);
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length), page + " 카드 아이디 중복");
                foreach (var card in SettingsLayoutSpec.CardsOf(page))
                {
                    if (card.Rows == null) continue;
                    Assert.That(card.Rows.Distinct().Count(), Is.EqualTo(card.Rows.Length), card.Id + " 행 중복");
                }
            }
            // 한 행은 한 카드에만 — 탭 사이 이동(IconFade)이 두 곳에 남지 않게
            var allRows = SettingsLayoutSpec.PageIds.SelectMany(SettingsLayoutSpec.CardsOf).Where(c => c.Rows != null).SelectMany(c => c.Rows).ToList();
            Assert.That(allRows.Distinct().Count(), Is.EqualTo(allRows.Count), "행 이름이 두 카드에 있다");
        }

        // ── 씬 ─────────────────────────────────────────────────────────────────
        // TMP 본문은 씬에 "\uXXXX"로 구워진다 — 풀어서 비교한다(2026-09-22 교훈).
        static readonly Regex TextLine = new Regex(@"^\s*m_text: (.*)$", RegexOptions.Multiline);

        static List<string> SceneTexts()
        {
            var raw = File.ReadAllText(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
            var list = new List<string>();
            foreach (Match m in TextLine.Matches(raw))
            {
                var v = m.Groups[1].Value.Trim();
                if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"')
                    v = Regex.Replace(v.Substring(1, v.Length - 2), @"\\(u[0-9A-Fa-f]{4}|x[0-9A-Fa-f]{2})",
                        mm => ((char)System.Convert.ToInt32(mm.Groups[1].Value.Substring(1), 16)).ToString());   // "\uXXXX"·"\xB7"(가운뎃점)
                else if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'')
                    v = v.Substring(1, v.Length - 2).Replace("''", "'");
                list.Add(v);
            }
            return list;
        }

        [Test]
        public void MainScene_CarriesMergedCardHeaders()
        {
            var texts = SceneTexts();
            foreach (var header in new[] { "말풍선·입력", "시작할 때", "리얼톡", "알림 설정", "서버 재부팅", SettingsLayoutSpec.CaptureVisibleLabel })
                Assert.That(texts.Count(t => t == header), Is.GreaterThanOrEqualTo(1), header + " 문구가 씬에 없다 — SettingsLayoutBaker 실행");
        }

        [Test]
        public void MainScene_HasNoRetiredCardHeaders()
        {
            var texts = SceneTexts();
            var left = SettingsLayoutSpec.RetiredHeaders.Where(h => texts.Contains(h)).ToArray();
            Assert.That(left, Is.Empty, "없어진 카드 머리글이 씬에 남아 있다(베이커 미실행 또는 옛 행 베이커 재실행): " + string.Join(", ", left));
        }
    }
}
