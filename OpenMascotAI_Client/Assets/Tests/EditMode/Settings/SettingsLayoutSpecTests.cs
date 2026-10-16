// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsLayoutSpecTests.cs
// 설정 탭 카드 순서의 단일 진실(SettingsLayoutSpec)이 스펙 2026-10-07 §2·2026-10-16 character-app-ui §2(탭 재구성)와 같고 자기모순이 없는지,
// 그리고 MainScene에 새 카드 머리글·탭 이름·'바로 저장' 배지·창 제목이 구워져 있고 없어진 머리글·옛 탭 이름·옛 배지가 남아 있지 않은지(베이커 실행 여부) 검사한다.
// EN: Guards the settings-card order spec (single source of truth, incl. the 2026-10 tab merge) against the design docs and checks
//     MainScene carries the merged-card headers, new tab labels, badges and window titles while the retired ones are gone.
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
        public void Pages_AreTheSixSceneBakedTabs()
        {
            // 자비스는 코드가 행을 만들어 스펙 밖(JarvisTabController.BuildRows 순서)이다. 소리·마이크·잠금은 2026-10 탭 재구성으로 카드 순서를 이 표가 갖는다.
            Assert.That(SettingsLayoutSpec.PageIds, Is.EqualTo(new[] { "Menu", "Graphic", "Voice", "Monitoring", "Etc", "Lock" }));
            foreach (var page in SettingsLayoutSpec.PageIds)
                Assert.That(SettingsLayoutSpec.CardsOf(page), Is.Not.Empty, page);
        }

        [Test]
        public void CharacterTab_PutsEssentialsFirstAndEmotionImagesLast()
        {
            Assert.That(Ids("Menu"), Is.EqualTo(new[] { "CharacterCard", "SizeCard", "BubbleInputCard", "ReactionCard", "EmotionImageCard" }));
            // 말풍선·입력 = 말풍선 표시 → 입력창 표시(그래픽 탭에서, 숨김 포함) → 폰트 크기. 키보드 입력 토글은 입력창 표시의 "숨김"으로 합쳤다.
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
            // 기본 카드 안의 고급 줄은 맨 아래(스펙 2026-10-16 §2-5) — 그림 품질, 대기 모션 간격 넷
            Assert.That(Rows("Menu", "CharacterCard").Last(), Is.EqualTo("TextureQuality"));
            Assert.That(Rows("Menu", "ReactionCard"), Is.EqualTo(new[]
            {
                "IsMouseChaser", "IsIdleMotion", "IsTouchMotion", "IsThinkBalloon",
                "IdleMotionRandom", "IdleMotionRandomMax", "IdleMotionRandomMin", "IdleMotionFixed",
            }));
        }

        [Test]
        public void SoundAndMicTab_SpeakerMicCallNameMyVoiceThenVoiceDetectionFile()
        {
            // 스펙 2026-10-16 §2-2: 스피커 → 마이크 → 이름 부르면 대답 → 내 목소리만 듣기 → 말 시작·끝 감지 파일(이름이 같던 두 "Card"는 CallCard·VadCard)
            Assert.That(Ids("Voice"), Is.EqualTo(new[] { "OutputCard", "MicCard", "CallCard", "SpeakerCard", "VadCard" }));
        }

        [Test]
        public void LockTab_LockThenItsConfirmThenPassword()
        {
            Assert.That(Ids("Lock"), Is.EqualTo(new[] { "Card", "ConfirmCard", SettingsLayoutSpec.PasswordCardId }));
        }

        [Test]
        public void TabMerge_MovesFiveCards_AndRetiresThreePages()
        {
            Assert.That(SettingsLayoutSpec.CardMoves, Is.EqualTo(new[]
            {
                ("Sound", "OutputCard", "Voice", "OutputCard"),
                ("Sound", "MicCard", "Voice", "MicCard"),
                ("Password", "Card", "Lock", "PasswordCard"),
                ("Reset", "Card", "Etc", "ResetCard"),
                ("Reset", "ConfirmCard", "Etc", "ResetConfirmCard"),
            }));
            Assert.That(SettingsLayoutSpec.RetiredPages, Is.EqualTo(new[] { "Sound", "Password", "Reset" }));
            foreach (var (fromPage, _, toPage, id) in SettingsLayoutSpec.CardMoves)
            {
                Assert.That(SettingsLayoutSpec.PageIds, Has.No.Member(fromPage), fromPage + " — 옛 페이지는 굽는 페이지가 아니다");
                Assert.That(Ids(toPage), Has.Member(id), toPage + "에 옮긴 카드 " + id + "의 자리가 없다");
            }
            Assert.That(SettingsLayoutSpec.ConfirmCardSourcePath, Is.EqualTo("ContentArea/Etc/Viewport/Content/ResetConfirmCard"));
        }

        [Test]
        public void TabLabels_FollowTheSpecNames()
        {
            // 스펙 2026-10-16 §2-1·결정 2 — 나브 라벨(SettingTabOrderBaker가 굽는다). 영어는 번역 표(스펙 §5-3)
            Assert.That(new[]
            {
                SettingsLayoutSpec.TabCharacter, SettingsLayoutSpec.TabGraphic, SettingsLayoutSpec.TabJarvis, SettingsLayoutSpec.TabSoundMic,
                SettingsLayoutSpec.TabServer, SettingsLayoutSpec.TabGeneral, SettingsLayoutSpec.TabLock, SettingsLayoutSpec.TabUpdate,
                SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.TabDeveloper,
            }, Is.EqualTo(new[] { "캐릭터", "그래픽", "자비스", "소리·마이크", "서버 연결", "일반", "잠금", "업데이트", "도움말", "정보", "개발자 도구" }));
        }

        [Test]
        public void SceneTexts_RenameTheFiveBadges_AndTwoWindowTitles()
        {
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5));
            foreach (var (path, oldText, newText) in SettingsLayoutSpec.SceneTexts)
            {
                Assert.That(path, Does.EndWith("/CardHeader/ImmediateBadge/Label"), path);
                Assert.That(oldText, Is.EqualTo("즉시 적용"), path);
                Assert.That(newText, Is.EqualTo(SettingsLayoutSpec.SaveInstantlyBadge), path);
            }
            Assert.That(SettingsLayoutSpec.SaveInstantlyBadge, Is.EqualTo("바로 저장"));
            Assert.That(SettingsLayoutSpec.WindowTitles, Is.EqualTo(new[]
            {
                ("LogPanel", "로그", "대화 기록"),
                ("CharacterMappingPanel", "캐릭터 매핑", "표정·모션 설정"),
            }));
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
            // 포트(고급)는 [서버 설정 적용] 바로 위 — C5에서 그 버튼이 숨김이 되면 고급 줄이 맨 아래
            Assert.That(Rows("Monitoring", "ConnectionCard"), Is.EqualTo(new[] { "IP", "AccessToken", "AccessTokenHint", "ServerPort", "ServerApply" }));
            Assert.That(Rows("Monitoring", "StatusCard"), Is.EqualTo(new[] { "Status" }));
            Assert.That(Rows("Monitoring", "RebootCard"), Is.EqualTo(new[] { "ForceReset" }));
        }

        [Test]
        public void GeneralTab_TenCards_GroupedByTopic_ResetLastAndRed()
        {
            Assert.That(Ids("Etc"), Is.EqualTo(new[]
            {
                "LanguageCard", "WindowScaleCard", "StartupCard", "RealTalkCard",
                "NotificationFilterCard", "DoNotDisturbCard", "EmotionAnalysisCard", "HotkeyCard",
                "ResetCard", "ResetConfirmCard",
            }));
            Assert.That(SettingsLayoutSpec.ResetPage, Is.EqualTo("Etc"));
            Assert.That(SettingsLayoutSpec.ResetGapHeight, Is.GreaterThan(0f));
            Assert.That(Rows("Etc", "StartupCard"), Is.EqualTo(new[] { "IsLaunchOnStartup", "IsRestoreLastState", "IsDailyGreeting" }));
            // 말 거는 정도(기본) 다음에 리얼톡 세부(고급) 다섯
            Assert.That(Rows("Etc", "RealTalkCard"), Is.EqualTo(new[]
                { "SpeakLevel", "RealtimePixel", "minSendInterval", "CaptureMonitor", "IsRealTalkLookup", "IsCaptureVisible" }));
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

        static List<string> SceneTexts() => AssetTexts(Path.Combine("Scenes", "MainScene.unity"));

        /// <summary>Assets 아래 씬·프리팹 파일(relativePath — Assets 기준)의 TMP 본문 글 모두(이스케이프를 푼 것).</summary>
        static List<string> AssetTexts(string relativePath)
        {
            var raw = File.ReadAllText(Path.Combine(Application.dataPath, relativePath));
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

        [Test]
        public void MainScene_CarriesNewTabNamesBadgesAndTitles()
        {
            // 2026-10 탭 재구성 — SettingTabOrderBaker(탭 이름)와 SettingsLayoutBaker(배지·창 제목)가 굽는다
            var texts = SceneTexts();
            var wanted = new[]
            {
                SettingsLayoutSpec.TabCharacter, SettingsLayoutSpec.TabGraphic, SettingsLayoutSpec.TabJarvis, SettingsLayoutSpec.TabSoundMic,
                SettingsLayoutSpec.TabServer, SettingsLayoutSpec.TabGeneral, SettingsLayoutSpec.TabLock, SettingsLayoutSpec.TabUpdate,
                SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.TabDeveloper,
                SettingsLayoutSpec.ChatHistoryTitle, SettingsLayoutSpec.MappingWindowTitle,
            };
            foreach (var t in wanted)
                Assert.That(texts, Has.Member(t), t + " 문구가 씬에 없다 — SettingsLayoutBaker → SettingTabOrderBaker 실행");
            Assert.That(texts.Count(t => t == SettingsLayoutSpec.SaveInstantlyBadge), Is.EqualTo(5), "'바로 저장' 배지 5개");
        }

        [Test]
        public void MainScene_HasNoRetiredTabNamesOrBadges()
        {
            // 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨·배지·제목)이 모두 바뀌었다(정확히 같은 글만 본다 — '가이드'·'About me'·'로그'는
            // 다른 곳(옛 팝업 머리·개발자 도구 카드)에도 있어 여기서 보지 않는다)
            var texts = SceneTexts();
            var left = new[] { "음성", "사운드", "서버", "기타", "비밀번호", "디버그", "즉시 적용", "캐릭터 매핑" }.Where(t => texts.Contains(t)).ToArray();
            Assert.That(left, Is.Empty, "옛 탭 이름·배지가 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 프리팹 글자(캐릭터 앱 C3 — C1 검토 후속 I1) ──────────────────────────
        [Test]
        public void PrefabTexts_PointAtPrefabAssets_AndChangeTheText()
        {
            Assert.That(SettingsLayoutSpec.PrefabTexts, Is.Not.Empty);
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                Assert.That(prefab, Does.StartWith("Assets/Prefabs/").And.EndWith(".prefab"), prefab);
                Assert.That(path, Is.Not.Empty, prefab);
                Assert.That(to, Is.Not.Empty.And.Not.EqualTo(from), prefab + " " + path);
            }
            Assert.That(SettingsLayoutSpec.AlertDefaultBody, Is.EqualTo("종료할까요?"), "해요체(합니다체 물음 '…하시겠습니까?'는 문구 게이트 ③이 막는다)");
        }

        [Test]
        public void Prefabs_CarryTheNewTexts()
        {
            // SettingsLayoutBaker(Bake·BakePrefabTexts)가 굽는다 — 프리팹 TMP 본문도 씬처럼 유니코드 이스케이프로 저장된다(AssetTexts가 푼다)
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var texts = AssetTexts(prefab.Substring("Assets/".Length));
                Assert.That(texts, Has.Member(to), prefab + " " + path + " — SettingsLayoutBaker.BakePrefabTexts 실행");
                Assert.That(texts, Has.No.Member(from), prefab + " — 옛 글자가 남아 있다");
            }
        }
    }
}
