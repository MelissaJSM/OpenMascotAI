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
            // 캐릭터 앱 C4a — 3D 보기 카드(조명·각도)를 캐릭터 카드 바로 아래로 떼어 냈다(스펙 2026-10-16 §2-5 카드 나누기)
            Assert.That(Ids("Menu"), Is.EqualTo(new[] { "CharacterCard", SettingsLayoutSpec.CharacterViewCardId, "SizeCard", "BubbleInputCard", "ReactionCard", "EmotionImageCard" }));
            Assert.That(Rows("Menu", SettingsLayoutSpec.CharacterViewCardId), Is.EqualTo(new[] { "LightIntensity", "CameraPitch", "CameraYaw" }));
            // 말풍선·입력 = 말풍선 표시 → 입력창 표시(그래픽 탭에서, 숨김 포함) → 폰트 크기. 키보드 입력 토글은 입력창 표시의 "숨김"으로 합쳤다.
            Assert.That(Rows("Menu", "BubbleInputCard"), Is.EqualTo(new[] { "BubbleText", "IconFade", "FontSize" }));
            // 기본 카드 안의 고급 줄은 맨 아래(스펙 2026-10-16 §2-5) — [캐릭터 폴더 열기] 줄·그림 품질, 대기 모션 간격 넷
            Assert.That(Rows("Menu", "CharacterCard"), Is.EqualTo(new[]
                { "CharacterSelect", "CharacterButtons", "CharacterConfirm", "CharacterStatus", "CharacterButtons2", "TextureQuality" }));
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
            var badges = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.EndsWith("/CardHeader/ImmediateBadge/Label")).ToList();
            Assert.That(badges.Count, Is.EqualTo(5));
            foreach (var (path, oldText, newText) in badges)
            {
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

        // ── 캐릭터·그래픽 탭 글자(캐릭터 앱 C4a — 스펙 2026-10-16 §3-1·§3-2·§5) ──────────────────
        const string MenuContent = "SettingPanel/ContentArea/Menu/Viewport/Content/", GraphicContent = "SettingPanel/ContentArea/Graphic/Viewport/Content/";
        const string VoiceContent = "SettingPanel/ContentArea/Voice/Viewport/Content/", JarvisContent = "SettingPanel/ContentArea/Jarvis/Viewport/Content/";
        static bool IsBadge((string Path, string From, string To) t) => t.Path.EndsWith("/CardHeader/ImmediateBadge/Label");

        [Test]
        public void SceneTexts_CharacterAndGraphicsTabs_ChangeOnlyTheirOwnPages()
        {
            var c4a = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && (t.Path.StartsWith(MenuContent) || t.Path.StartsWith(GraphicContent))).ToList();
            Assert.That(c4a.Count, Is.EqualTo(30), "캐릭터 탭 22곳(버튼 3·확인 줄 자리 글 1·그림 품질 1·3D 보기 6·크기 1·말풍선·입력 3·반응 5·감정 이미지 2) + 그래픽 탭 8곳");
            foreach (var (path, oldText, newText) in c4a)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            Assert.That(c4a.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4a.Count), "한 자리를 두 번 바꾸지 않는다");
            // 옮긴 뒤 자리를 쓴다 — [표정·모션 설정]은 [캐릭터 가져오기] 줄, 3D 행은 3D 보기 카드
            Assert.That(c4a.Single(t => t.From == "매핑 편집").Path, Does.EndWith("CharacterCard/CharacterButtons/MappingButton/Label"));
            Assert.That(c4a.Single(t => t.From == "매핑 편집").To, Is.EqualTo(SettingsLayoutSpec.MappingWindowTitle), "창 이름과 같은 말");
            Assert.That(c4a.Count(t => t.Path.Contains("/" + SettingsLayoutSpec.CharacterViewCardId + "/")), Is.EqualTo(6));
            Assert.That(c4a.Single(t => t.Path.EndsWith("CharacterConfirm/ConfirmText")).To, Is.Empty, "런타임이 덮어쓰는 자리 글은 비운다");
            Assert.That(c4a.Single(t => t.From == "VSync").To, Is.EqualTo("수직 동기화(VSync)"), "고급 화면 — 쉬운 말(기술 이름)");
        }

        // ── 소리·마이크·자비스 탭 글자(캐릭터 앱 C4b — 스펙 2026-10-16 §3-3·§3-4·§5) ──────────────────
        [Test]
        public void SceneTexts_SoundMicAndJarvisTabs_ChangeOnlyTheirOwnPages()
        {
            var c4b = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith(VoiceContent) || t.Path.StartsWith(JarvisContent)).ToList();
            Assert.That(c4b.Count, Is.EqualTo(8), "소리·마이크 탭 7곳(칸 이름 2·말 시작·끝 감지 파일 3·템플릿 자리 글 2) + 자비스 탭 템플릿 자리 글 1");
            Assert.That(SettingsLayoutSpec.SceneTexts.Count, Is.EqualTo(5 + 30 + 8 + 32 + 17 + 3 + 10 + 3),
                "배지 5 + 캐릭터·그래픽 30 + 소리·마이크·자비스 8 + 서버 연결·일반·잠금과 옛 팝업 둘 32(C4c) + 업데이트·정보·개발자 도구 17(C4d)"
                + " + 방해 금지 안내·대화 기록 지우기 확인·옛 새 대화 카드 3(C7) + 표정·모션 창 10(C8) + 쓰지 않는 옛 안내 팝업 머리 2·설정 창 닫기 확인 카드 머리 1(C9)");
            Assert.That(c4b.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4b.Count), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c4b)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            Assert.That(c4b.Single(t => t.From == "출력 장치").To, Is.EqualTo("소리 나올 장치"));
            Assert.That(c4b.Single(t => t.From == "호출 활성화").To, Is.EqualTo("이름을 부를 때만 대답하기"), "이름은 바로 아래 안내 줄이 보인다(스펙 §14-13)");
            Assert.That(c4b.Single(t => t.Path.EndsWith("DownLoadAnnounce")).To, Is.EqualTo("말 시작·끝 감지 파일이 없어요 — 음성 인식에 필요해요."));
            Assert.That(c4b.Single(t => t.Path.EndsWith("DownLoadSubjectText")).To, Is.EqualTo(SettingsLayoutSpec.VadHeader), "꺼진 제목 자리도 머리와 같은 말");
            // 동의 줄은 보이는 글만 씬에 둔다 — 링크(주소·강조색 밑줄)는 런타임(VadCardView — SoundMicText.AgreeLink)이 감싼다(캐릭터 앱 C9: 옛 글은 주소와 #0000EE가 든
            // 링크 통째가 번역 키라 'onnx'가 문구 게이트 예외로 남았다). 옛 글은 C4b가 구운 링크 글
            var agree = c4b.Single(t => t.Path.EndsWith("DownLoadAgreeText"));
            Assert.That(agree.To, Is.EqualTo(SettingsLayoutSpec.VadAgreeLabel).And.EqualTo("사용 조건에 동의해요"));
            Assert.That(agree.From, Does.StartWith("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\">").And.Contains("사용 조건에 동의해요"), "옛 글 = C4b가 구운 링크 글");
            // 행 템플릿의 자리 글(옛 초기화 탭 줄을 복제한 흔적)은 런타임이 늘 덮어써 비운다 — 소리·마이크 둘·자비스 하나
            var templates = c4b.Where(t => t.Path.EndsWith("/RowTemplate/Label")).ToList();
            Assert.That(templates.Count, Is.EqualTo(3));
            Assert.That(templates.All(t => t.From == "설정을 처음 상태로 되돌립니다" && t.To.Length == 0), Is.True);
        }

        [Test]
        public void SoundMicHeaders_FollowTheSpec_AndTheDownloadPrefabSaysGet()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf("CallCard"), Is.EqualTo("이름 부르면 대답"));
            Assert.That(SettingsLayoutSpec.HeaderOf("VadCard"), Is.EqualTo("말 시작·끝 감지 파일"));
            Assert.That(SettingsLayoutSpec.HeaderOf("OutputCard"), Is.Null, "'스피커'는 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("MicCard"), Is.Null, "'마이크'는 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("SpeakerCard"), Is.Null, "'내 목소리만 듣기'는 그대로");
            // 받기 프리팹(말 시작·끝 감지 파일 카드) — [받기](관리 패널 다운로드 탭과 같은 말)·동의 줄 기본 글
            var download = SettingsLayoutSpec.PrefabTexts.Where(p => p.Prefab == "Assets/Prefabs/DownLoad.prefab").ToList();
            Assert.That(download.Select(p => (p.Path, p.To)), Is.EqualTo(new[]
            {
                ("DownLoadAgree/DownLoadAgreeText", "사용 조건에 동의해요"),
                ("DownLoadButton/DownLoadButtonText", "받기"),
            }));
        }

        [Test]
        public void DropdownOptions_ChangeOnlyTheWords_NotTheStoredIndexes()
        {
            // 인덱스가 곧 저장값 — 개수와 자리의 뜻이 그대로여야 한다
            Assert.That(SettingsLayoutSpec.DropdownOptions["Preset"], Is.EqualTo(new[] { "최저", "낮음", "보통", "높음", "매우 높음", "최고", "직접 설정" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Preset"][GraphicsSettings.CustomPresetId], Is.EqualTo("직접 설정"));
            Assert.That(SettingsLayoutSpec.DropdownOptions["BubbleText"], Is.EqualTo(new[] { "끔", "알림만", "모두" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["IconFade"], Is.EqualTo(new[] { "항상", "캐릭터 가까이 가면", "숨김 (목소리로만)" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["TextureQuality"], Is.EqualTo(new[] { "원본", "메모리 절약(BC3)", "줄이기(4096)", "더 줄이기(2048)" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Vsync"], Is.EqualTo(new[] { "끔", "켬", "절반" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Anti"], Is.EqualTo(new[] { "끔", "FXAA", "SMAA", "TAA", "MSAA" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["Anti"][GraphicsRules.AntiModeMsaa], Is.EqualTo("MSAA"));
            Assert.That(SettingsLayoutSpec.DropdownOptions["SMAA"], Is.EqualTo(new[] { "낮음", "보통", "높음" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["AnisotropicFiltering"], Is.EqualTo(new[] { "끔", "일부만", "켬" }));
        }

        [Test]
        public void ButtonMoves_PutTheMappingButtonOnTheMainButtonRow()
        {
            Assert.That(SettingsLayoutSpec.ButtonMoves, Is.EqualTo(new[] { ("Menu", "CharacterCard/CharacterButtons2", "MappingButton", "CharacterCard/CharacterButtons") }));
            foreach (var (page, fromRow, _, toRow) in SettingsLayoutSpec.ButtonMoves)
                foreach (var row in new[] { fromRow, toRow })
                {
                    var parts = row.Split('/');
                    Assert.That(Rows(page, parts[0]), Has.Member(parts[1]), row + " — 스펙 행 순서에 있는 행이어야 한다");
                }
        }

        [Test]
        public void CharacterAndGraphicsHeaders_FollowTheSpec()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf(SettingsLayoutSpec.CharacterViewCardId), Is.EqualTo("3D 캐릭터 보기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("SizeCard"), Is.EqualTo("크기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("ReactionCard"), Is.EqualTo("반응"));
            Assert.That(SettingsLayoutSpec.HeaderOf("PresetCard"), Is.EqualTo("화면 품질"));
            Assert.That(SettingsLayoutSpec.HeaderOf("FrameRateCard"), Is.EqualTo("프레임"));
            Assert.That(SettingsLayoutSpec.HeaderOf("AntiAliasingCard"), Is.EqualTo("계단 현상 줄이기(안티앨리어싱)"));
            Assert.That(SettingsLayoutSpec.HeaderOf("GraphicsEtcCard"), Is.EqualTo("세부"));
            Assert.That(SettingsLayoutSpec.HeaderOf("TargetMonitorCard"), Is.Null, "'표시 모니터'는 그대로");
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
            Assert.That(SettingsLayoutSpec.HeaderOf("NotificationFilterCard"), Is.EqualTo("알림 읽어 주기"), "옛 '알림 설정'(캐릭터 앱 C4c)");
            Assert.That(SettingsLayoutSpec.HeaderOf("RebootCard"), Is.EqualTo("서버 다시 시작"), "옛 '서버 재부팅' — 용어 사전 '다시 시작'(캐릭터 앱 C4c)");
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
            // 알림·서버 다시 시작 머리와 캡처 줄 이름은 캐릭터 앱 C4c가 바꿨다(옛 '알림 설정'·'서버 재부팅'·'캡처에 캐릭터·UI 포함')
            foreach (var header in new[] { "말풍선·입력", "시작할 때", "리얼톡", SettingsLayoutSpec.NotificationHeader, SettingsLayoutSpec.RebootHeader, SettingsLayoutSpec.CaptureVisibleLabel })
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
            // 옛 탭 이름·배지·창 제목 — 씬에서 그 글자만 쓰던 곳(나브 라벨·배지·제목)이 모두 바뀌었다(정확히 같은 글만 본다 — '로그'는 다른 곳(개발자 도구
            // 카드)에도 있어 여기서 보지 않는다. 옛 팝업 머리에 남았던 '가이드'·'About me'는 캐릭터 앱 C9가 바꿨다 — Scenes_CarryTheC9Texts_AndNoOldOnes가 본다)
            var texts = SceneTexts();
            var left = new[] { "음성", "사운드", "서버", "기타", "비밀번호", "디버그", "즉시 적용", "캐릭터 매핑" }.Where(t => texts.Contains(t)).ToArray();
            Assert.That(left, Is.Empty, "옛 탭 이름·배지가 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 캐릭터·그래픽 탭 씬 글자(캐릭터 앱 C4a) — 덮어쓰기 값·드롭다운 선택지까지 본다 ──────────────
        static readonly Regex AnyTextLine = new Regex(@"^\s*(?:- )?m_[tT]ext: ?(.*)$");
        static readonly Regex OverridePath = new Regex(@"^\s*propertyPath: (?:m_text|m_Options\.m_Options\.Array\.data\[\d+\]\.m_Text)\s*$");
        static readonly Regex OverrideValue = new Regex(@"^\s*value: ?(.*)$");

        /// <summary>
        /// MainScene의 글 전부 — TMP 본문(m_text)·씬에 직접 있는 드롭다운 선택지(- m_Text)·프리팹 인스턴스 덮어쓰기 값(m_text·선택지). 캐릭터·그래픽 탭의 행은 대부분 프리팹
        /// 인스턴스라 글이 덮어쓰기 값에 있다(SceneTexts()는 m_text 줄만 본다). Unity가 긴 큰따옴표 글을 여러 줄로 접어 쓰면 닫는 따옴표까지 이어 붙인다(줄바꿈 = 띄어쓰기).
        /// </summary>
        static List<string> AllSceneStrings()
        {
            var lines = File.ReadAllLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
            var list = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = null;
                var m = AnyTextLine.Match(lines[i]);
                if (m.Success) raw = m.Groups[1].Value;
                else if (OverridePath.IsMatch(lines[i]) && i + 1 < lines.Length)
                {
                    var v = OverrideValue.Match(lines[i + 1]);
                    if (v.Success) { raw = v.Groups[1].Value; i++; }
                }
                if (raw == null) continue;
                var value = raw.Trim();
                while (value.StartsWith("\"") && !ClosedQuote(value) && i + 1 < lines.Length) value += " " + lines[++i].Trim();
                list.Add(Unquote(value));
            }
            return list;
        }

        /// <summary>큰따옴표 글이 닫혔는가(역슬래시로 이스케이프한 따옴표는 닫는 따옴표가 아니다).</summary>
        static bool ClosedQuote(string v)
        {
            for (int k = 1; k < v.Length; k++)
            {
                if (v[k] == '\\') { k++; continue; }
                if (v[k] == '"') return true;
            }
            return false;
        }

        /// <summary>YAML 글 하나를 푼다 — 큰따옴표면 역슬래시 이스케이프(유니코드 네 자리·바이트 두 자리·따옴표·역슬래시), 작은따옴표면 겹친 작은따옴표.</summary>
        static string Unquote(string v)
        {
            if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"')
                return Regex.Replace(v.Substring(1, v.Length - 2), @"\\(u[0-9A-Fa-f]{4}|x[0-9A-Fa-f]{2}|.)", mm =>
                {
                    var g = mm.Groups[1].Value;
                    if (g.Length > 1) return ((char)System.Convert.ToInt32(g.Substring(1), 16)).ToString();
                    return g == "n" ? "\n" : g;
                });
            if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'') return v.Substring(1, v.Length - 2).Replace("''", "'");
            return v;
        }

        [Test]
        public void MainScene_CarriesCharacterAndGraphicsTexts()
        {
            // SettingsLayoutBaker(캐릭터 앱 C4a)가 굽는다 — 행 라벨·버튼·안내 글·카드 머리·드롭다운 선택지
            var texts = AllSceneStrings();
            var wanted = SettingsLayoutSpec.SceneTexts.Select(t => t.To).Where(t => t.Length > 0)
                .Concat(new[] { SettingsLayoutSpec.CharacterViewHeader, SettingsLayoutSpec.SizeHeader, SettingsLayoutSpec.ReactionHeader, SettingsLayoutSpec.QualityHeader,
                                SettingsLayoutSpec.FrameHeader, SettingsLayoutSpec.AntiAliasingHeader, SettingsLayoutSpec.GraphicsDetailHeader,
                                SettingsLayoutSpec.CallHeader, SettingsLayoutSpec.VadHeader,   // 소리·마이크 탭 머리 둘(캐릭터 앱 C4b)
                                SettingsLayoutSpec.RebootHeader, SettingsLayoutSpec.WindowScaleHeader, SettingsLayoutSpec.NotificationHeader,
                                SettingsLayoutSpec.EmotionHeader, SettingsLayoutSpec.PasswordHeader })   // 서버 연결·일반·잠금 탭 머리 다섯(캐릭터 앱 C4c)
                .Concat(SettingsLayoutSpec.DropdownOptions.Values.SelectMany(o => o))
                .Distinct().ToList();
            var missing = wanted.Where(t => !texts.Contains(t)).ToArray();
            Assert.That(missing, Is.Empty, "씬에 없는 글 — SettingsLayoutBaker → SettingTabOrderBaker 실행: " + string.Join(", ", missing));
        }

        [Test]
        public void MainScene_HasNoOldCharacterAndGraphicsTexts()
        {
            // 베이크 뒤 씬 어디에도 남지 않는 옛 글(같은 글이 다른 곳에 남는 것 — '초기화'·'기타 설정' 등의 옛 제목 잔재 — 은 뺐다). 'VeryLow'·'Custom'은 화면 품질 영어 선택지
            var texts = AllSceneStrings();
            var old = new[]
            {
                "매핑 편집", "가져오기", "폴더 열기", "정말 삭제할까요? 폴더가 통째로 지워집니다.", "텍스처 품질", "조명 밝기 (3D)", "상하 회전 (3D)", "좌우 회전 (3D)",
                "사이즈", "말풍선 표시", "입력창 표시", "폰트 크기", "마우스 추적", "랜덤 속도", "최대 시간", "최소 시간", "재생 간격", "생각중",
                "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.",
                "모니터 선택", "프리셋", "VSync", "프레임 제한", "안티앨리어싱", "이방성텍스쳐", "렌더링 품질",
                "비스듬한 면 선명하게(이방성 필터링)",   // 괄호 앞이 붙은 C4a 글 — 한글 줄바꿈 현대 규칙에서 세 줄로 넘쳐 띄어 썼다(캐릭터 앱 C7·C8 Task 1)
                "VeryLow", "VeryHigh", "Custom", "None", "제거", "전부", "끄기", "켜기", "중간", "압축(BC3)", "축소 4096", "축소 2048",
                "입력창 항상 표시", "입력창 근접 시 표시", "입력창 숨김 (목소리로만)",
            };
            var left = old.Where(t => texts.Contains(t)).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 행 베이커 재실행): " + string.Join(", ", left));
        }

        [Test]
        public void MainScene_HasNoOldSoundMicTexts()
        {
            // 소리·마이크 탭(캐릭터 앱 C4b) — 베이크 뒤 씬 어디에도 남지 않는 옛 글. 옛 머리 '호출 명령어 설정'은 지운 옛 제목 오브젝트(CallTitle)의 덮어쓰기 값에도 남아 있어,
            // '설정을 처음 상태로 되돌립니다'는 일반 탭 '설정 초기화' 줄(C4c 몫)에 남아 있어 보지 않는다. 동의 줄의 옛 글은 링크 태그·끝 줄바꿈과 함께 있어 낱말로 찾는다.
            var texts = AllSceneStrings();
            var old = new[] { "출력 장치", "호출 활성화", "VAD 안내", "VAD 모델이 존재하지 않습니다.\n다운로드를 진행 할 수 있습니다." };
            var left = old.Where(t => texts.Contains(t)).Concat(texts.Where(t => t.Contains("모델의 사용 조항에 동의합니다."))).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
            Assert.That(texts.Count(t => t == "설정을 처음 상태로 되돌립니다"), Is.EqualTo(0), "행 템플릿 자리 글 셋(C4b)과 '설정 초기화' 줄(C4c — 해요체)을 모두 바꿨다");
        }

        // ── 서버 연결·일반·잠금 탭(캐릭터 앱 C4c — 스펙 2026-10-16 §3-5·§3-6·§3-7·§5) ──────────────────────────
        const string MonitoringContent = "SettingPanel/ContentArea/Monitoring/Viewport/Content/", EtcContent = "SettingPanel/ContentArea/Etc/Viewport/Content/",
                     LockContent = "SettingPanel/ContentArea/Lock/Viewport/Content/";
        const string UpdateContent = "SettingPanel/ContentArea/Update/Viewport/Content/", AboutContent = "SettingPanel/ContentArea/About/Viewport/Content/",
                     DebugContent = "SettingPanel/ContentArea/Debug/Viewport/Content/";

        static string ToOf(string from) => SettingsLayoutSpec.SceneTexts.Single(t => t.From == from).To;

        [Test]
        public void SceneTexts_ServerGeneralLockTabs_ChangeOnlyTheirOwnPages()
        {
            // 일반 탭의 방해 금지 안내(C7 — 트레이 새 이름)와 옛 새 대화 카드(C7 — Dimmers/NewConversationAlert)는 아래 C7·C8 테스트가 본다
            var c4c = SettingsLayoutSpec.SceneTexts.Where(t => !IsBadge(t) && !t.Path.EndsWith("/DndHint")
                                                               && (t.Path.StartsWith(MonitoringContent) || t.Path.StartsWith(EtcContent)
                                                                   || t.Path.StartsWith(LockContent) || t.Path.StartsWith("Dimmers/AlartDimmer"))).ToList();
            Assert.That(c4c.Count, Is.EqualTo(32), "서버 연결 9 + 일반 10 + 잠금 11 + 쓰지 않는 옛 팝업 본문 2");
            Assert.That(c4c.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4c.Count), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c4c)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            // 스펙 §3-5·§5-3 — 관리 패널이 가리키는 칸 이름(client_screens.js serverIp·autostart와 같은 말)
            Assert.That(ToOf("서버 IP"), Is.EqualTo("서버 주소"));
            Assert.That(ToOf("시작 시 자동 실행"), Is.EqualTo("Windows를 켜면 함께 켜기"));
            Assert.That(ToOf("고유 IP 입력"), Is.EqualTo("비워 두면 이 컴퓨터"));
            Assert.That(ToOf("포트 번호 입력"), Is.EqualTo("비워 두면 3545"));
            Assert.That(ToOf("서버 포트 번호"), Is.EqualTo(SettingLevels.NoticePort), "숨긴 값 알림 이름과 같은 말");
            Assert.That(ToOf("접속 토큰"), Is.EqualTo("접속 코드"));
            Assert.That(ToOf("서버 재부팅"), Is.EqualTo(SettingsLayoutSpec.RebootHeader), "버튼 글 = 카드 머리");
            Assert.That(ToOf("사용자 감정 분석"), Is.EqualTo(SettingLevels.NoticeEmotion), "숨긴 값 알림 이름과 같은 말");
            Assert.That(ToOf("잠금 활성화"), Is.EqualTo("잠그기"));
            Assert.That(ToOf("잠금"), Is.EqualTo("잠그기"), "확인 카드 버튼도 동사");
            // 점검 2026-11-17 CU-04 — '화면 잠그기'는 Windows 잠금으로 읽혔다: 잠그는 것은 캐릭터 앱이다
            Assert.That(ToOf("화면 잠그기"), Is.EqualTo("앱 잠그기"));
            Assert.That(ToOf("화면을 잠글까요? 풀려면 비밀번호가 필요해요."), Is.EqualTo("캐릭터 앱을 잠글까요? 풀려면 비밀번호가 필요해요."));
            Assert.That(ToOf("변경"), Is.EqualTo("바꾸기"));
            var reset = c4c.Single(t => t.Path.EndsWith(SettingsLayoutSpec.ResetConfirmCardId + "/Notice")).To;
            Assert.That(reset, Does.StartWith("설정을 처음 상태로 되돌릴까요? 되돌린 뒤 앱이 다시 시작돼요.").And.Contains("캐릭터 앱 설정").And.Not.Contains("클라이언트"));
            // 쓰지 않는 옛 팝업 둘(지금은 탭 안 확인 카드)의 본문은 비운다 — 번역 표·문구 게이트에 옛 합니다체가 남지 않게
            Assert.That(c4c.Where(t => t.Path.StartsWith("Dimmers/")).Select(t => t.To), Is.EqualTo(new[] { "", "" }));
            foreach (var (path, _, newText) in c4c)
            {
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
                StringAssert.DoesNotContain("토큰", newText, path);
            }
        }

        [Test]
        public void SceneTexts_UpdateAboutDeveloperTabs_ChangeOnlyTheirOwnPages()
        {
            var c4d = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith(UpdateContent) || t.Path.StartsWith(AboutContent)
                                                               || t.Path.StartsWith(DebugContent)).ToList();
            Assert.That(c4d.Count, Is.EqualTo(17), "업데이트 7 + 정보 2 + 개발자 도구 8");
            Assert.That(c4d.Select(t => t.Path).Distinct().Count(), Is.EqualTo(c4d.Count));
            foreach (var (path, oldText, newText) in c4d)
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
            Assert.That(ToOf("최신 버전 확인"), Is.EqualTo("새 버전 확인"), "관리 패널 업데이트 탭과 같은 이름");
            Assert.That(ToOf("변경 내용 보기"), Is.EqualTo("바뀐 점 보기 ↗"));
            Assert.That(ToOf("시작할 때 업데이트 확인"), Is.EqualTo("앱을 켤 때 새 버전 확인"));
            Assert.That(ToOf("- 닉네임 : 멜리사J"), Is.EqualTo("개발: 멜리사J (MelissaJSM)"), "관리 패널 정보 탭과 같은 개발자 표기");
            Assert.That(ToOf("로그"), Is.EqualTo("앱 기록"), "대화 기록 창이 아니라 앱 기록(스펙 §6)");
            Assert.That(c4d.Where(t => t.Path.Contains("/FilterRow/")).Select(t => t.To), Is.EqualTo(new[] { "자세히", "일반", "경고", "오류" }));
            Assert.That(ToOf("화면 바운즈"), Is.EqualTo("화면 영역"));
            Assert.That(ToOf("히트 파츠"), Is.EqualTo("마우스 아래 부위"));
            foreach (var (path, _, newText) in c4d)
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
            // 점검 2026-11-17 CU-20 — 줄 이름이 문장이라 버튼과 같은 말이 두 번이었다. 줄 이름은 버튼이 말하지 않는 것만(버튼 글의 낱말을 되풀이하지 않는다)
            foreach (var (row, button) in new[] { ("CheckRow", "CheckButton"), ("ReleaseNotesRow", "ReleaseNotesButton") })
            {
                var label = c4d.Single(t => t.Path == UpdateContent + "Card/" + row + "/Label").To;
                var buttonText = c4d.Single(t => t.Path == UpdateContent + "Card/" + row + "/" + button + "/Text (TMP)").To;
                foreach (var word in buttonText.Split(' ').Where(w => w.Length >= 2))
                    StringAssert.DoesNotContain(word, label, row + " — 버튼과 같은 말");
            }
            Assert.That(ToOf("새 버전이 있는지 확인해요"), Is.EqualTo(SettingsLayoutSpec.CheckRowLabel));
            Assert.That(ToOf("받아서 적용하고 앱을 다시 시작해요"), Is.EqualTo(SettingsLayoutSpec.UpdateNowRowLabel));
        }

        [Test]
        public void ServerGeneralLockHeadersAndOptions_FollowTheSpec()
        {
            Assert.That(SettingsLayoutSpec.HeaderOf("WindowScaleCard"), Is.EqualTo("창 크기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("EmotionAnalysisCard"), Is.EqualTo("내 감정"));
            Assert.That(SettingsLayoutSpec.HeaderOf(SettingsLayoutSpec.PasswordCardId), Is.EqualTo("비밀번호 바꾸기"));
            Assert.That(SettingsLayoutSpec.HeaderOf("ConnectionCard"), Is.Null, "'서버 연결 설정'은 그대로");
            Assert.That(SettingsLayoutSpec.HeaderOf("LanguageCard"), Is.Null, "'언어 (Language)'는 그대로");
            // 선택지는 글만 바뀐다 — 저장값은 자리(알림)와 옛 영어 이름(해상도 — Settings/GeneralTabModel.PixelValues)
            Assert.That(SettingsLayoutSpec.DropdownOptions["RealtimePixel"], Is.EqualTo(new[] { "낮음", "보통", "높음", "최고" }));
            Assert.That(SettingsLayoutSpec.DropdownOptions["RealtimePixel"].Length, Is.EqualTo(GeneralTabModel.PixelValues.Length));
            Assert.That(SettingsLayoutSpec.DropdownOptions["AlertNotification"], Is.EqualTo(new[] { "끔", "Windows 알림", "카카오톡 + Windows 알림" }));
            Assert.That(SettingsLayoutSpec.RowLabels["IsCaptureVisible"].To, Is.EqualTo("캡처에 캐릭터·창 포함"));
        }

        [Test]
        public void LabelWidths_WidenOnlyTheRestoreRowLabelToTheGreetingRow()
        {
            // 실빌드 확인(캐릭터 앱 C4c): 새 이름 '마이크·리얼톡을 지난번 상태로 켜기'가 옛 칸(290px)에서 '…켜' / '기'로 갈라졌다 — 그 글 칸만, 이름을 바꾸는
            // 바로 그 자리(SceneTexts의 경로)를 같은 카드 인사 행의 칸(520px)만큼 넓힌다
            var restore = SettingsLayoutSpec.SceneTexts.Single(t => t.To == SettingsLayoutSpec.RestoreLastStateLabel).Path;
            Assert.That(SettingsLayoutSpec.LabelWidths, Is.EqualTo(new[] { (restore, 520f) }));
        }

        [Test]
        public void MainScene_HasNoOldServerGeneralLockUpdateAboutDeveloperTexts()
        {
            // 캐릭터 앱 C4c·C4d — 베이크 뒤 씬 어디에도 남지 않는 옛 글. 옛 머리 '사용자 감정인식 설정'·'서버 그래픽카드 상태 확인'·'서버 상태 확인' 등은 지운 옛 제목
            // 오브젝트(*Title — 비활성)의 덮어쓰기 값에 남아 보지 않는다. 같은 낱말이 다른 곳의 자리 글인 '잠금'·'로그'·'변경'도 뺐다.
            var texts = AllSceneStrings();
            var old = new[]
            {
                "서버 IP", "고유 IP 입력", "접속 토큰", "다른 컴퓨터의 서버에 접속할 때만 넣어요. 관리 패널에서 만든 토큰을 붙여 넣으세요.", "서버 포트 번호", "포트 번호 입력",
                "확인중..", "서버 연결 후 표시됩니다", "서버 재부팅", "창 배율", "설정·로그·매핑 창과 우클릭 메뉴", "시작 시 자동 실행", "시작할 때 마지막 상태로 켜기",
                "분석 해상도", "전송 간격", "캡처 디스플레이", "캡처에 캐릭터·UI 포함", "알림 설정", "알림 감지", "사용자 감정 분석", "Low", "Medium", "Ultra",
                "윈도우", "카톡+윈도우", "잠금을 활성화합니다. 해제하려면 비밀번호가 필요합니다.", "잠금 활성화", "부팅 시 잠금", "화면 잠금", "현재 비밀번호",
                "초기 비밀번호는 3545 입니다.", "신규 비밀번호를 입력하세요.", "새 비밀번호 확인", "다시한번 입력해주세요.", "잠금을 활성화 합니다.",
                "리셋 하시겠습니까?\n리셋 완료 후 자동 재시작\n됩니다.", "GitHub에서 최신 릴리스를 조회합니다", "최신 버전 확인", "이번 릴리스에서 바뀐 점을 봅니다",
                "변경 내용 보기", "시작할 때 업데이트 확인", "내려받아 적용하고 다시 시작합니다", "현재 버전",
                "해당 프로젝트는 MIT 라이선스의 영향을 받으며 일부 라이브러리는 다른 라이선스의 영향을 받습니다.", "- 닉네임 : 멜리사J",
                "Verbose", "Warn", "화면 바운즈", "히트 파츠", "(로그 없음)",
                // 점검 2026-11-17 CU-04·CU-20 — 캐릭터 앱 C4c·C4d가 구웠던 글(지금은 '앱 잠그기'·'캐릭터 앱을 잠글까요? …'·짧은 업데이트 줄 이름)
                "화면 잠그기", "화면을 잠글까요? 풀려면 비밀번호가 필요해요.", "새 버전이 있는지 확인해요", "이번 버전에서 바뀐 점을 봐요", "받아서 적용하고 앱을 다시 시작해요",
            };
            var left = old.Where(t => texts.Contains(t)).Concat(texts.Where(t => t.StartsWith("설정을 처음 상태로 되돌립니다. 되돌린 뒤"))).ToArray();
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 탭 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 트레이 새 이름·대화 기록·표정·모션 창(캐릭터 앱 C7·C8 — 스펙 2026-10-16 §6·§7·§9-4·§5) ──────────────────────────
        [Test]
        public void SceneTexts_TrayNamesChatHistoryAndMappingWindow_ChangeOnlyTheirOwnTexts()
        {
            var c7 = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.EndsWith("/DndHint") || t.Path.StartsWith("LogPanel/")
                                                              || t.Path.StartsWith("Dimmers/NewConversationAlert/")).ToList();
            var c8 = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith("CharacterMappingPanel/")).ToList();
            Assert.That(c7.Count, Is.EqualTo(3), "방해 금지 안내·대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드 본문");
            Assert.That(c8.Count, Is.EqualTo(10), "버튼 1·버튼 위 안내 자리 글 1·다시 배정 확인 1·카드 머리 3·감정 칸 이름 1·버튼 2·안내 1");
            Assert.That(c7.Concat(c8).Select(t => t.Path).Distinct().Count(), Is.EqualTo(13), "한 자리를 두 번 바꾸지 않는다");
            foreach (var (path, oldText, newText) in c7.Concat(c8))
            {
                Assert.That(newText, Is.Not.EqualTo(oldText), path);
                StringAssert.DoesNotContain("니다", newText, path + " — 해요체");
                foreach (var old in new[] { "조용히", "로그 창", "매핑", "슬롯", "파츠", "[내장]", "자동 배정" })
                    StringAssert.DoesNotContain(old, newText, path + " — 옛 이름");
            }
            StringAssert.Contains("'먼저 말 걸기 30분·1시간 쉬기'", SettingsLayoutSpec.DndHintText, "트레이 새 이름(스펙 §6)");
            Assert.That(ToOf("표정 슬롯"), Is.EqualTo("감정별 표정"));
            Assert.That(ToOf("로딩"), Is.EqualTo(SettingsLayoutSpec.ThinkingSlotLabel), "감정 이미지 칸과 같은 이름 '생각 중'(스펙 §7)");
            Assert.That(ToOf("파츠 그룹"), Is.EqualTo("부위별 터치 반응"));
            Assert.That(ToOf("폴더 파일로 자동 배정"), Is.EqualTo(SettingsLayoutSpec.MappingAutoMapLabel));
            Assert.That(c8.Single(t => t.Path == "CharacterMappingPanel/ActionsHint").To, Is.Empty, "런타임이 늘 덮어쓰는 자리 글이라 비운다");
            Assert.That(SettingsLayoutSpec.PrefabTexts.Single(p => p.Prefab.EndsWith("/PartGroupRow.prefab")).To, Is.EqualTo(SettingsLayoutSpec.MappingPartNamePlaceholder));
        }

        [Test]
        public void MainScene_HasNoOldTrayChatHistoryAndMappingTexts()
        {
            // 캐릭터 앱 C7·C8 — 베이크 뒤 씬 어디에도 남지 않는 옛 글('로딩'은 다른 자리 글에도 있어 뺐다)
            var texts = AllSceneStrings();
            var old = new[]
            {
                "리얼톡 화면 보기와 알림 말하기를 쉬어요(직접 보낸 대화와 하루 첫 인사는 그대로). 프로그램은 쉼표로 적어요. 트레이의 '30분 조용히'·'1시간 조용히'로 잠깐 쉴 수도 있어요.",
                "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)",
                "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.",
                "폴더 파일로 자동 배정", "표정 슬롯", "파츠 그룹", "그룹 추가", "모션 일괄 선택", "캐릭터 모션 우선",
                "폴더의 표정·모션 파일을 이름 기준으로 다시 배정할까요? 지금 지정한 연결은 모두 초기화됩니다.",
            };
            var left = old.Where(t => texts.Contains(t))
                .Concat(texts.Where(t => t.StartsWith("체크된 모션만 재생됩니다.") || t.StartsWith("표정·모션 만들기: 이 모델의 파라미터로")
                                         || t.StartsWith("켜진 모션만 나와요. '캐릭터'는"))).ToArray();   // 마지막은 캐릭터 앱 C8이 구웠던 세 줄 안내(점검 2026-11-17 CU-07 — 짧게)
            Assert.That(left, Is.Empty, "옛 글이 씬에 남아 있다(베이커 미실행 또는 옛 베이커 재실행): " + string.Join(", ", left));
        }

        // ── 옛 안내 팝업 머리·받기 동의 줄·시작 화면 씬(캐릭터 앱 C9 — 스펙 2026-10-16 §5-2·§11의 9) ──────────────────────────
        [Test]
        public void SceneTexts_OldGuidePopupHeads_TakeTheTabNames()
        {
            // 쓰지 않는 옛 안내 팝업 둘(트레이·설정 창의 '도움말'·'정보'는 설정 창 탭을 연다) — 머리만 지금 탭 이름으로('가이드'는 문구 게이트의 옛 이름이었다)
            var heads = SettingsLayoutSpec.SceneTexts.Where(t => t.Path.StartsWith("Dimmers/Instruction")).ToList();
            Assert.That(heads.Select(t => (t.Path, t.From, t.To)), Is.EqualTo(new[]
            {
                ("Dimmers/InstructionDimmer/Alert/Head/Text (TMP)", "가이드", SettingsLayoutSpec.TabHelp),
                ("Dimmers/InstructionAboutMe/Alert/Head/Text (TMP)", "About me", SettingsLayoutSpec.TabAbout),
            }));
        }

        [Test]
        public void SceneTexts_CloseCardHead_SaysWhatYouWereDoing()
        {
            // 설정 창 '저장하지 않고 닫을까요?' 카드 머리 — 옛 '알림' 대신 하려던 일(그 카드를 복제한 '언어 바꾸기' 카드와 같은 꼴, 캐릭터 앱 C9)
            var head = SettingsLayoutSpec.SceneTexts.Single(t => t.Path == "SettingPanel/UnsavedCloseAlert/Alert/Head/Text (TMP)");
            Assert.That((head.From, head.To), Is.EqualTo(("알림", "설정 창 닫기")));
            Assert.That(head.To, Is.EqualTo(SettingsLayoutSpec.CloseCardTitle));
        }

        [Test]
        public void IntroTexts_UseTheRuntimeWords_AndNoOldNames()
        {
            // 시작 화면 씬의 자리 글 셋 — 런타임이 쓰는 글과 같게(UiText/SceneTextSourcesTests가 맞춘다), 옛 이름·약어 없이(스펙 §5-2)
            var intro = SettingsLayoutSpec.IntroTexts;
            Assert.That(intro.Select(t => t.Path), Is.EqualTo(new[]
                { "IntroRoot/DownloadLabel", "IntroRoot/ButtonRow/RetryButton/Label", "IntroRoot/ButtonRow/ContinueButton/Label" }));
            Assert.That(intro.Select(t => t.From), Is.EqualTo(new[] { "VAD 모델 내려받는 중", "재시도", "그래도 시작" }));
            foreach (var (path, _, to) in intro)
                foreach (var old in new[] { "VAD", "모델", "내려받", "재시도", "그래도" })
                    StringAssert.DoesNotContain(old, to, path);
        }

        [Test]
        public void Scenes_CarryTheC9Texts_AndNoOldOnes()
        {
            // SettingsLayoutBaker가 굽는다 — 메인 씬의 옛 안내 팝업 머리 둘·설정 창 닫기 확인 카드 머리·동의 줄(보이는 글만)·표정·모션 창 다시 배정 확인 글
            // ('되돌릴 수 없어요' — 스펙 §5-4, C7·C8 검토 후속 M-12), 시작 화면 씬의 자리 글 셋
            StringAssert.EndsWith("되돌릴 수 없어요.", SettingsLayoutSpec.MappingRemapConfirm);
            var main = AllSceneStrings();
            foreach (var t in new[] { SettingsLayoutSpec.TabHelp, SettingsLayoutSpec.TabAbout, SettingsLayoutSpec.CloseCardTitle, SettingsLayoutSpec.VadAgreeLabel, SettingsLayoutSpec.MappingRemapConfirm })
                Assert.That(main, Has.Member(t), "메인 씬에 없는 글 — SettingsLayoutBaker → SettingTabOrderBaker 실행: " + t);
            var leftMain = main.Where(t => t == "가이드" || t == "About me" || t.Contains("silero-vad-onnx")
                                           || t == "폴더의 표정·모션 파일을 이름에 맞춰 다시 배정할까요? 지금 직접 고른 연결은 모두 처음으로 돌아가요.").ToArray();
            Assert.That(leftMain, Is.Empty, "옛 글이 메인 씬에 남아 있다: " + string.Join(", ", leftMain));
            var intro = AssetTexts(Path.Combine("Scenes", "IntroScene.unity"));
            foreach (var (path, from, to) in SettingsLayoutSpec.IntroTexts)
            {
                Assert.That(intro, Has.Member(to), "시작 화면 씬에 없는 글 — SettingsLayoutBaker 실행: " + path);
                Assert.That(intro, Has.No.Member(from), "옛 글이 시작 화면 씬에 남아 있다: " + path);
            }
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
