// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/PureUiTextDumpTests.cs
// 순수 모델 글 내보내기(스펙 2026-10-16 character-app-ui §10-1 가) — 빌드 없이, 엔진을 쓰지 않는 모델이 화면에 내는 문구를 한국어·영어(Loc.Init("en", 번역표))로
// 모아 금지어 검사기 입력 파일(pure.json)로 쓴다: 트레이·우클릭 메뉴, 시작 화면(단계·실패·버튼), 업데이트 창·탭, 하단 줄, 상태등·트레이 풍선, 버전 꼬리,
// 접속 코드 안내, 대화 실패·새 대화·대화 기록 창 이름 폴백·캡처·단축키 안내, 설정 창 폴백 안내·숨긴 값 알림 이름·캐릭터 탭 안내 줄·소리·마이크 탭 문구(C4b)·
// 일반 탭 안내 줄·잠금 탭과 잠금 화면·서버 그래픽카드 카드(C4c)·업데이트 탭 실패 둘과 맨 끝 안내·정보 탭 글(C4d)·확인 창 글(C5·C6). 이 테스트는 모으기만 한다(검사는 파이썬 검사기 —
// 이 단계는 기준치를 잰다). 쓰는 곳: 환경 변수 OMA_UITEXT_DIR(없으면 시스템 임시 폴더의 OpenMascotAI_UiText). 쏟은 파일은 커밋하지 않는다.
//   python scripts/ui/check_simple_view.py <폴더>/pure.json
// 새 화면 문구 모델을 만들면 여기에도 더한다(모델의 문구가 바뀌면 이 파일은 그대로 새 문구를 모은다).
// EN: Pure-model text export for the simple-view checker (ko + en) — tray, intro, update, footer, status lights, version tail,
//     access-code hints, chat/new-conversation/capture/hotkey notices and settings notices; collection only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.UiText.Tests
{
    public class PureUiTextDumpTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        /// <summary>쏟을 폴더 — OMA_UITEXT_DIR, 없으면 시스템 임시 폴더 아래 OpenMascotAI_UiText.</summary>
        static string OutDir()
        {
            var dir = Environment.GetEnvironmentVariable("OMA_UITEXT_DIR");
            return string.IsNullOrEmpty(dir) ? Path.Combine(Path.GetTempPath(), "OpenMascotAI_UiText") : dir;
        }

        [Test]
        public void DumpPureModelTexts_KoreanAndEnglish()
        {
            var model = new UiTextDumpModel();
            Loc.ResetForTests();
            Collect(model, Loc.Korean);
            int korean = model.Count;
            var table = File.ReadAllText(Path.Combine(Application.dataPath, "Resources", "Localization", "en.json"));
            Assert.That(Loc.Init(Loc.English, table), Is.True, "영어 번역표(Resources/Localization/en.json)를 읽지 못했다");
            Collect(model, Loc.English);

            Directory.CreateDirectory(OutDir());
            var path = Path.Combine(OutDir(), "pure.json");
            File.WriteAllText(path, model.ToJson(), new System.Text.UTF8Encoding(false));
            Debug.Log("[UiTextDump] pure " + model.Count + " → " + path);   // 배치 실행의 -logFile에 남는다(TestContext.Progress는 남지 않는다)

            Assert.That(korean, Is.GreaterThan(120), "한국어 문구를 거의 못 모았다 — 모으는 목록 확인");
            Assert.That(model.Count - korean, Is.GreaterThan(120), "영어 문구를 거의 못 모았다");
            var wheres = model.Items.Select(i => i.Where).Distinct().ToList();
            Assert.That(wheres, Is.SupersetOf(new[] { "tray", "intro", "update", "footer", "status", "version", "access", "chat", "hotkey", "settings", "confirm" }));
        }

        /// <summary>지금 언어(Loc)로 모델 문구를 모은다.</summary>
        static void Collect(UiTextDumpModel m, string lang)
        {
            void Add(string where, string text) => m.Add(lang, where, text);

            // ── 트레이·우클릭 메뉴(같은 표) — 남은 시간이 붙은 문구와 켜고 끈 뒤의 안내 포함 ──
            foreach (var item in TrayMenuModel.Build(DummyTrayActions()))
                if (item.Kind != TrayItemKind.Separator) Add("tray", item.Label);
            foreach (var minutes in TrayMenuModel.SnoozeOptions)
            {
                Add("tray", TrayMenuModel.SnoozeLabel(minutes, 12));
                Add("tray", TrayMenuModel.SnoozeNotice(minutes, true));
                Add("tray", TrayMenuModel.SnoozeNotice(minutes, false));
            }

            // ── 시작 화면 — 단계 문구·실패(사유별)·버튼·대기 ──
            foreach (IntroStep step in Enum.GetValues(typeof(IntroStep))) Add("intro", IntroFlowModel.StatusText(step));
            foreach (IntroFailure failure in Enum.GetValues(typeof(IntroFailure)))
            {
                if (failure == IntroFailure.None) continue;
                Add("intro", IntroFlowModel.FailureText(failure));
                Add("intro", IntroFlowModel.ContinueLabel(failure));
                Add("intro", IntroFlowModel.CountdownLabel(IntroFlowModel.ContinueLabel(failure), 27));
                foreach (DownloadFailureKind kind in Enum.GetValues(typeof(DownloadFailureKind)))
                    Add("intro", IntroFlowModel.FailureText(failure, kind));
            }
            Add("intro", IntroFlowModel.WarmingUpText(27));
            Add("intro", IntroFlowModel.WarmingUpSkipLabel);
            Add("intro", IntroFlowModel.AppFolderNotWritableNotice);
            Add("intro", IntroFlowModel.RetryLabel);
            Add("intro", IntroFlowModel.VadDownloadLabel);
            Add("intro", IntroFlowModel.VadDownloadStatus);

            // ── 시작 화면 원인별 화면(스펙 §8-2 — 11칸, 이 컴퓨터·다른 PC의 버튼) ──
            foreach (ServerCause cause in Enum.GetValues(typeof(ServerCause)))
            {
                if (cause == ServerCause.None) continue;
                Add("intro", ServerCauseModel.Title(cause, "192.0.2.10", 27));
                Add("intro", ServerCauseModel.Body(cause));
                Add("intro", ServerCauseModel.Body(cause, false, "192.0.2.10"));   // 다른 PC일 때의 본문(준비 대기 넘김이 서버 PC를 말한다 — C3 검토 후속 M8)
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, true)));
                Add("intro", ServerCauseModel.ActionLabel(ServerCauseModel.ActionOf(cause, false)));
                Add("intro", ServerCauseModel.LinkLabel(ServerCauseModel.LinkOf(cause)));
                Add("settings", ServerCauseModel.DisconnectedLine(cause, "192.0.2.10"));   // 서버 연결 탭 상태 줄(스펙 §8-6)
            }
            Add("intro", ServerCauseModel.Footnote);
            Add("intro", ServerCauseModel.PanelNotRunning);
            // ── 서버 연결 탭 상태 줄·관리 패널 줄(스펙 §3-5·§8-4) ──
            Add("settings", ServerCauseModel.CheckingLine);
            Add("settings", ServerCauseModel.ConnectedLine);
            Add("settings", ServerCauseModel.RestartingLine);
            Add("settings", ServerCauseModel.RestartFailedLine);
            Add("settings", ServerCauseModel.DisconnectedLine(ServerCause.None, ""));
            Add("settings", ServerCauseModel.LocalPanelHint);
            Add("settings", ServerCauseModel.RemotePanelHint("192.0.2.10"));
            // ── 캐릭터 탭 맨 위 안내 줄(스펙 §3-1, 캐릭터 앱 C4a) ──
            Add("settings", ServerCauseModel.CharacterTabHint);
            Add("settings", ServerCauseModel.CharacterTabRemoteHint("192.0.2.10"));
            // ── 소리·마이크 탭(스펙 §3-4, 캐릭터 앱 C4b) — 안내 줄 둘·내 목소리 카드(상태·줄 이름·결과·실패)·엄격도 값·고급 판정 줄·말 감지 파일 '있음' 줄 ──
            Add("settings", SoundMicText.OutputHint(PanelScreens.VoiceListening));
            Add("settings", SoundMicText.MicHint(PanelScreens.VoiceListening));
            Add("settings", SoundMicText.Status(null, PanelScreens.SpeakerModel, PanelScreens.Downloads));
            foreach (var (ready, enrolled, stale) in new[] { (false, false, false), (true, true, true), (true, true, false), (true, false, false) })
                Add("settings", SoundMicText.Status(new SpeakerCardButtons.Status(ready, enrolled, stale), PanelScreens.SpeakerModel, PanelScreens.Downloads));
            Add("settings", SoundMicText.DeleteRowLabel);
            Add("settings", SoundMicText.DeleteButton);
            Add("settings", SoundMicText.Hint);
            Add("settings", SoundMicText.Enrolling);
            foreach (var label in new[] { SpeakerCardButtons.LabelEnroll, SpeakerCardButtons.LabelReEnroll, SpeakerCardButtons.LabelCalibrate })
                Add("settings", SoundMicText.Canceled(label));   // 등록·보정을 멈춘 뒤 — 그 흐름을 시작한 버튼 이름(옛 "취소됨" — 캐릭터 앱 C9·C10)
            Add("settings", SoundMicText.Calibrating);
            Add("settings", SoundMicText.EnrollDone(0.45f, false));
            Add("settings", SoundMicText.CalibrateDone(0.71f, 0.45f, false));
            foreach (var code in new[] { SoundMicText.CodeBadFormat, SoundMicText.CodeSpeakerError, "timeout" })
                Add("settings", SoundMicText.EnrollFailed(code, PanelScreens.SpeakerModel, PanelScreens.Downloads).Text);
            foreach (var code in new[] { SoundMicText.CodeNotEnrolled, SoundMicText.CodeTooShort, "timeout" })   // 보정 실패 — 코드마다 할 일(C4b 검토 후속)
                Add("settings", SoundMicText.CalibrateFailed(code, PanelScreens.SpeakerModel, PanelScreens.Downloads).Text);
            Add("settings", SoundMicText.EnrollNoResponse);
            Add("settings", SoundMicText.CalibrateNoResponse);
            Add("settings", SoundMicText.RetryLimit(2));
            Add("settings", SoundMicText.DeleteFailed);
            Add("settings", SoundMicText.RecorderUnavailable);
            Add("settings", SoundMicText.EnrollDone(0.45f, false) + SoundMicText.SaveFailedSuffix);
            Add("settings", SpeakerThresholdModel.Display(0.45f, false));
            // 고급 보기 글(숫자) — 기본 화면 금지어 검사의 대상은 아니지만 함께 모아 둔다
            Add("settings", SoundMicText.EnrollDone(0.45f, true));
            Add("settings", SoundMicText.CalibrateDone(0.71f, 0.45f, true));
            Add("settings", SpeakerThresholdModel.Display(0.45f, true));
            Add("settings", SoundMicText.VerdictNone);
            Add("settings", SoundMicText.Verdict(0.71f, true));
            Add("settings", SoundMicText.Verdict(0.2f, false));
            Add("settings", SoundMicText.VoiceDetectionFilePresent);
            // ── 일반 탭 안내 줄·잠금 탭·잠금 화면(스펙 §3-6·§3-7, 캐릭터 앱 C4c) ──
            Add("settings", Loc.T(GeneralTabModel.RealTalkIntro));
            Add("settings", Loc.T(GeneralTabModel.EmotionHint));
            Add("settings", GeneralTabModel.IntervalLabel(10f));
            Add("settings", LockText.Locked);
            Add("settings", LockText.LockedAfterRestart);
            Add("settings", LockText.EmptyField);
            Add("settings", LockText.WrongPassword);
            Add("settings", LockText.Mismatch);
            Add("settings", LockText.Changed);
            Add("settings", LockText.RecoveryNotice);
            Add("settings", LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword));
            // 서버 그래픽카드 카드(고급 — 기본 화면 금지어 검사의 대상은 아니지만 함께 모아 둔다)
            Add("settings", GpuCardFormat.Title(0, ""));
            Add("settings", GpuCardFormat.Usage(45830, 48565, 37));
            Add("settings", GpuCardFormat.Roles(new[] { "LLM", "TTS", "감정분석", "ASR" }));
            Add("settings", GpuCardFormat.AutoNote(new[] { "TTS" }));
            Add("settings", Loc.T(GpuCardFormat.WaitingForServer));

            // ── 업데이트 창(시작 화면)·업데이트 탭 ──
            Add("update", UpdateFlowModel.PromptText("1.2.3", "v1.3.0"));
            Add("update", UpdateFlowModel.UnverifiedPromptText);
            Add("update", UpdateFlowModel.InstallAnywayLabel);
            Add("update", UpdateFlowModel.NotesLabel);
            Add("update", UpdateFlowModel.UpdateNowLabel);
            Add("update", UpdateFlowModel.LaterLabel);
            Add("update", UpdateFlowModel.DownloadLabel);
            Add("update", UpdateFlowModel.DownloadingStatus("v1.3.0"));
            Add("update", UpdateFlowModel.VerifyingStatus);
            Add("update", UpdateFlowModel.ExtractingStatus);
            Add("update", UpdateFlowModel.RestartingStatus);
            Add("update", UpdateTabModel.CheckingText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", "v1.3.0", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.3.0", "v1.3.0", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", "v-weird", null).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, null).LatestText);
            // 업데이트 확인기(Intro/UpdateChecker)가 넘기는 실패 사유의 꼴 그대로 — 원문(응답 코드)은 '▸ 자세히'(Detail)로 가고 보이는 글은 둘 중 하나(캐릭터 앱 C4d)
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 404, "HTTP/1.1 404 Not Found"), noRelease: true).LatestText);
            Add("update", UpdateTabModel.Evaluate("1.2.3", null, Loc.F("API 실패: {0} {1}", 0, "Cannot connect to destination host")).LatestText);
            Add("update", UpdateTabModel.ServerNote);
            // ── 정보 탭(스펙 §3-8 — 이름과 버전·소개·링크 넷·접히는 줄 머리, 캐릭터 앱 C4d) — 링크 줄은 태그째(검사기가 보이는 글만 본다 — 실빌드 글 쏟기와 같게 걷는다) ──
            Add("settings", AboutText.Title("v1.2.3"));
            Add("settings", Loc.T(AboutText.Intro));
            Add("settings", System.Text.RegularExpressions.Regex.Replace(AboutText.LinksLine(lang), "<[^>]+>", ""));
            Add("settings", DetailToggleModel.FoldHeader(false, false, Loc.T(AboutText.LibrariesLabel)));

            // ── 설정 창 하단 줄 ──
            foreach (SettingsFooterStatus status in Enum.GetValues(typeof(SettingsFooterStatus))) Add("footer", SettingsFooterModel.StatusText(status));

            // ── 확인 창(스펙 §9-2 — 제목·본문·버튼, 캐릭터 앱 C5·C6) ──
            Add("confirm", ConfirmText.LanguageTitle);
            Add("confirm", ConfirmText.Language);
            Add("confirm", ConfirmText.LanguageOk);
            Add("confirm", ConfirmText.Cancel);
            Add("confirm", ConfirmText.SpeakerDelete);
            Add("confirm", ConfirmText.SpeakerDeleteOk);
            Add("confirm", ConfirmText.AllowClear(3));
            Add("confirm", ConfirmText.AllowClearOk);
            Add("confirm", ConfirmText.GeneratedDelete(33));
            Add("confirm", ConfirmText.GeneratedDeleteOk);
            Add("confirm", ConfirmText.GroupDelete(Loc.F("그룹 {0}", 1)));   // 부위 이름은 사용자 데이터 — [그룹 추가]가 붙이는 기본 이름 꼴
            Add("confirm", ConfirmText.GroupDeleteOk);
            Add("chat", LogDeletePrompt.AllFailedLine(PanelScreens.Data));   // 대화 기록 창 [전체 삭제] 실패 줄(스펙 §9-4)

            // ── 상태등 풍선·트레이 아이콘 풍선 ──
            foreach (var on in new[] { true, false })
            {
                Add("status", StatusLightLabels.RealTalk(on));
                Add("status", StatusLightLabels.Think(on));
                Add("status", StatusLightLabels.Jarvis(on));
            }
            foreach (ServerLink link in Enum.GetValues(typeof(ServerLink)))
            {
                Add("status", StatusLightLabels.Server(link));
                Add("status", StatusLightLabels.TrayTooltip(AppInfo.DisplayName, link));
            }
            foreach (VadLightReason reason in Enum.GetValues(typeof(VadLightReason))) Add("status", StatusLightLabels.Vad(reason));
            foreach (ServerCause cause in Enum.GetValues(typeof(ServerCause)))   // 끊겼을 때 서버 등 풍선의 원인 한 줄(스펙 §8-6, 캐릭터 앱 C3)
                Add("status", StatusLightLabels.Disconnected(ServerCauseModel.ShortLine(cause, "192.0.2.10")));
            Add("status", StatusLightLabels.Throttled(30));
            Add("status", StatusLightLabels.QuietLine);
            Add("status", StatusLightLabels.DndLine(true, 12, false, false));
            Add("status", StatusLightLabels.DndLine(false, 0, true, false));
            Add("status", StatusLightLabels.DndLine(false, 0, false, true));
            Add("status", StatusLightLabels.HotkeyFailLine(2));
            var outbound = OutboundStatus.Parse("{\"llm_mode\":\"api\",\"api_preset\":\"openai\",\"web_tools\":true}");
            Add("status", outbound.LightLine());
            Add("status", OutboundStatus.Parse("{\"llm_mode\":\"local\",\"web_tools\":false}").LightLine());
            Add("status", OutboundStatus.BadgeText);
            Add("status", outbound.StatusTail());

            // ── 서버 연결 상태 줄 버전 꼬리·불일치 말풍선 ──
            foreach (VersionCompatLevel level in Enum.GetValues(typeof(VersionCompatLevel)))
            {
                Add("version", VersionCompat.StatusSuffix(level, "1.2.0", "1.3.0"));
                Add("version", VersionCompat.StatusSuffix(level, "1.3.0", "1.2.0"));
            }
            Add("version", VersionCompat.MismatchNotice("1.2.0", "1.3.0"));
            Add("version", VersionCompat.MismatchNotice("1.3.0", "1.2.0"));

            // ── 접속 코드 안내·상태 ──
            Add("access", AccessTokenRules.DefaultHint);
            Add("access", AccessTokenRules.FormatHint);
            foreach (AccessVerdict verdict in Enum.GetValues(typeof(AccessVerdict))) Add("access", AccessProbe.StatusText(verdict));
            Add("access", AccessProbe.Notice);

            // ── 대화 실패·새 대화 ──
            Add("chat", ChatTurnNotices.Thinking);
            Add("chat", ChatTurnNotices.ServerError("", PanelScreens.Home));   // 어디를 보면 되는지 — 관리 패널 홈의 서버 상태(캐릭터 앱 C9)
            Add("chat", ChatTurnNotices.ServerError("model not loaded", PanelScreens.Home));
            foreach (NewConversationOutcome outcome in Enum.GetValues(typeof(NewConversationOutcome))) Add("chat", NewConversationRequest.Notice(outcome));
            Add("chat", NewConversationRequest.AlreadyPendingNotice);
            Add("chat", Loc.T(NewConversationRequest.ConfirmTitle));
            Add("chat", Loc.T(NewConversationRequest.ConfirmBody));
            Add("chat", Loc.T(NewConversationRequest.ConfirmOk));
            Add("chat", Loc.T(NewConversationRequest.ConfirmCancel));
            Add("chat", ChatSpeakerName.Assistant(""));   // 대화 기록 창 말한 사람 이름 폴백(스펙 §5-5 — 영어 화면 "Lucia Valentine", 캐릭터 앱 C4a)

            // ── 캡처·단축키 안내 ──
            foreach (CaptureHotkeyVerdict verdict in Enum.GetValues(typeof(CaptureHotkeyVerdict))) Add("hotkey", CaptureHotkeyRules.NoticeText(verdict));
            Add("hotkey", CaptureHotkeyRules.RegisterFailedText(new List<(string, int)> { ("Shift+Pause", CaptureHotkeyRules.ErrorHotkeyAlreadyRegistered) }));
            Add("hotkey", CaptureHotkeyRules.RegisterFailedText(new List<(string, int)> { ("Ctrl+Alt+M", 5) }));

            // ── 설정 창 — 폴백 안내·숨긴 값 알림 이름(SettingLevels) ──
            Add("settings", Loc.T(SettingsService.FallbackSessionNotice));
            foreach (var e in SettingLevels.All)
                if (e.NoticeName != null) Add("settings", Loc.T(e.NoticeName));
        }

        /// <summary>트레이 표를 만들 빈 동작 — 모든 칸을 채워야 Build가 받는다(Layout TrayMenuModelTests.DummyActions와 같다). GuideSummaryTextTests도 쓴다.</summary>
        internal static TrayMenuActions DummyTrayActions() => new TrayMenuActions
        {
            OpenSettings = () => { }, OpenLogs = () => { }, ToggleMascot = () => { }, CenterMascot = () => { },
            ResetPlacement = () => { },
            StartNewConversation = () => { },
            ToggleQuiet = () => { }, QuietOn = () => false,
            CaptureScreen = () => { },
            ToggleSnooze = _ => { }, SnoozeRemaining = _ => 0,
            ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
            ToggleJarvis = () => { },
            ToggleDockLeft = () => { },
            OpenLock = () => { },
            OpenGuide = () => { }, OpenAbout = () => { },
            ResetSettings = () => { }, OpenUpdate = () => { },
            Restart = () => { }, Quit = () => { },
            MicOn = () => true, RealTalkOn = () => false, ThinkOn = () => false,
            MascotVisible = () => true,
            JarvisOn = () => false,
            DockLeft = () => false,
        };
    }
}
