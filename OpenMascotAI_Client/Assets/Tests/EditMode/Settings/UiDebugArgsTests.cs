// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/UiDebugArgsTests.cs
// 검사·촬영용 인자 읽기(UiDebugArgs, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview·-uilang·-uitextdump.
// EN: Readers for the -uiview, -uilang and -uitextdump debug flags.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class UiDebugArgsTests
    {
        static string[] Args(params string[] a) => a;

        [Test]
        public void View_SimpleAdvancedOrNothing()
        {
            Assert.That(UiDebugArgs.View(Args("OpenMascotAI.exe", "-uiview", "simple")), Is.False);
            Assert.That(UiDebugArgs.View(Args("x", "-UIVIEW", "Advanced")), Is.True);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "expert")), Is.Null);
            Assert.That(UiDebugArgs.View(Args("x", "-uiview")), Is.Null, "값 없음");
            Assert.That(UiDebugArgs.View(Args("x", "-uiview", "-uilang", "en")), Is.Null, "다음 인자는 값이 아니다");
            Assert.That(UiDebugArgs.View(Args("x")), Is.Null);
            Assert.That(UiDebugArgs.View(null), Is.Null);
        }

        [Test]
        public void Language_KoEnOrNothing()
        {
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "en")), Is.EqualTo("en"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "KO")), Is.EqualTo("ko"));
            Assert.That(UiDebugArgs.Language(Args("x", "-uilang", "ja")), Is.Null);
            Assert.That(UiDebugArgs.Language(Args("x", "-uiview", "simple")), Is.Null);
        }

        [Test]
        public void TextDumpPath_TakesTheNextArgument()
        {
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", @"C:\tmp\dump ko.json")), Is.EqualTo(@"C:\tmp\dump ko.json"));
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "  ")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump", "-logFile", "a.log")), Is.Null);
            Assert.That(UiDebugArgs.TextDumpPath(Args("x", "-uitextdump")), Is.Null);
        }

        // ── 캐릭터 앱 C3 — 관리 패널 포트 대역·시작 화면 대신 누르기 ──
        [Test]
        public void PanelPorts_StartDashEnd()
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", "47990-47993"), out int start, out int count), Is.True);
            Assert.That((start, count), Is.EqualTo((47990, 4)));
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-PANELPORTS", " 47990 - 47990 "), out start, out count), Is.True);
            Assert.That((start, count), Is.EqualTo((47990, 1)));
        }

        [TestCase("47993-47990")]   // 끝이 시작보다 작다
        [TestCase("0-10")]          // 0번 포트
        [TestCase("65530-65536")]   // 범위 밖
        [TestCase("3990-4100")]     // 50개 넘게
        [TestCase("3990")]          // 끝이 없다
        [TestCase("a-b")]
        [TestCase("")]
        public void PanelPorts_RejectsBadRanges(string value)
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", value), out int start, out int count), Is.False, value);
            Assert.That((start, count), Is.EqualTo((0, 0)));
        }

        [Test]
        public void PanelPorts_AbsentOrFollowedByAFlag()
        {
            Assert.That(UiDebugArgs.PanelPorts(Args("x"), out _, out _), Is.False);
            Assert.That(UiDebugArgs.PanelPorts(Args("x", "-panelports", "-uitextdump", "a.json"), out _, out _), Is.False);
            Assert.That(UiDebugArgs.PanelPorts(null, out _, out _), Is.False);
        }

        [Test]
        public void IntroAction_AddressCodeDetailsOrNone()
        {
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "address")), Is.EqualTo(IntroDebugAction.ChangeAddress));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "CODE")), Is.EqualTo(IntroDebugAction.EnterAccessCode));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "details")), Is.EqualTo(IntroDebugAction.ExpandDetails));
            Assert.That(UiDebugArgs.IntroAction(Args("x", "-introaction", "openpanel")), Is.EqualTo(IntroDebugAction.None), "관리 패널 열기는 대신 누르지 않는다(사용자 창·브라우저)");
            Assert.That(UiDebugArgs.IntroAction(Args("x")), Is.EqualTo(IntroDebugAction.None));
        }

        [Test]
        public void VadMissing_IsAValuelessSwitch()
        {
            // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드를 파일이 없는 화면으로(캐릭터 앱 C4b — 받기 줄의 글 쏟기·캡처용)
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-vadmissing")), Is.True);
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-VadMissing", "-uiview", "simple")), Is.True, "대소문자 무시, 뒤 인자와 상관없다");
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-uiview", "simple")), Is.False);
            Assert.That(UiDebugArgs.VadMissing(Args("x", "-uitextdump", "-vadmissing.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.VadMissing(null), Is.False);
        }

        [Test]
        public void GuideBuiltIn_IsAValuelessSwitch()
        {
            // 도움말 탭을 앱에 든 요약본으로 바로(캐릭터 앱 C4d — 네트워크와 상관없이 같은 글을 쏟고 찍는다)
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-guidebuiltin")), Is.True);
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-GuideBuiltIn", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-vadmissing")), Is.False, "다른 켜기 인자와 따로");
            Assert.That(UiDebugArgs.GuideBuiltIn(Args("x", "-uitextdump", "-guidebuiltin.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.GuideBuiltIn(null), Is.False);
        }

        [Test]
        public void HangulBreak_ReadsLegacyOrModern()
        {
            // 한글 줄바꿈 규칙을 그 실행에서만(캐릭터 앱 C7·C8 — 같은 빌드로 옛 규칙·현대 규칙 캡처를 견준다)
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "modern")), Is.True);
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-HangulBreak", "LEGACY")), Is.False, "대소문자 무시");
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "word")), Is.Null, "모르는 값은 지정 없음(에셋 값 그대로)");
            Assert.That(UiDebugArgs.ModernHangulBreak(Args("x", "-hangulbreak", "-uiview", "simple")), Is.Null, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.ModernHangulBreak(null), Is.Null);
        }

        [Test]
        public void ContextMenu_IsAValuelessSwitch()
        {
            // 캐릭터 우클릭 메뉴를 띄워 새 이름을 찍고 쏟는다(캐릭터 앱 C7·C8 — 누르지 않는다)
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-contextmenu")), Is.True);
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-ContextMenu", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.ContextMenu(Args("x", "-uitextdump", "-contextmenu.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.ContextMenu(null), Is.False);
        }

        [Test]
        public void ConfirmPreview_KeepsKnownNamesInTheGivenOrder()
        {
            // 확인 카드를 하나씩 펼쳐 무인 캡처·글 쏟기(캐릭터 앱 C5·C6) — 아는 이름만, 적힌 차례, 대소문자·앞뒤 빈칸 무시, 겹치면 한 번
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "voice,Language, nope ,voice,mapgroup")),
                Is.EqualTo(new[] { "voice", "language", "mapgroup" }));
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview")), Is.Empty, "값이 없다");
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "-uiview", "simple")), Is.Empty, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-uiview", "simple")), Is.Empty);
            Assert.That(UiDebugArgs.ConfirmPreview(null), Is.Empty);
            Assert.That(UiDebugArgs.ConfirmPreviewNames, Is.EqualTo(new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose", "close", "logdelete" }));
        }

        [Test]
        public void ConfirmPreview_TakesTheCloseAndChatDeleteCards()
        {
            // 설정 창 '저장하지 않고 닫을까요?' 카드와 대화 기록 창 [전체 삭제] 확인 카드(카드 머리·불투명 판 — 캐릭터 앱 C9)
            Assert.That(UiDebugArgs.ConfirmPreview(Args("x", "-confirmpreview", "close,LOGDELETE,language")), Is.EqualTo(new[] { "close", "logdelete", "language" }));
        }

        [Test]
        public void LogSamplePath_TakesTheNextArgument()
        {
            // 대화 기록 창을 예시 대화로(덩어리 3 M3C 그림 — log.png 무인 촬영, 서버에 묻지 않는다)
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample", @"C:\shots\log_sample_ko.json")), Is.EqualTo(@"C:\shots\log_sample_ko.json"));
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-LogSample", "  a.json ")), Is.EqualTo("a.json"), "대소문자 무시, 앞뒤 빈칸 무시");
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample", "-uilang", "en")), Is.Null, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.LogSamplePath(Args("x", "-logsample")), Is.Null, "값이 없다");
            Assert.That(UiDebugArgs.LogSamplePath(null), Is.Null);
        }

        [Test]
        public void LockAndJarvisConfirmPreview_AreValuelessSwitches()
        {
            // 잠금 화면·자비스 확인 창을 누르지 않고 보였다 닫는다(덩어리 3 M3C 그림 — lock-screen.png·jarvis-confirm.png)
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-lockpreview")), Is.True);
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-LockPreview", "-uilang", "en")), Is.True, "대소문자 무시");
            Assert.That(UiDebugArgs.LockPreview(Args("x", "-jarvisconfirmpreview")), Is.False, "다른 켜기 인자와 따로");
            Assert.That(UiDebugArgs.JarvisConfirmPreview(Args("x", "-jarvisconfirmpreview")), Is.True);
            Assert.That(UiDebugArgs.JarvisConfirmPreview(Args("x", "-uitextdump", "-jarvisconfirmpreview.json")), Is.False, "다른 인자의 값 글자는 켜기가 아니다");
            Assert.That(UiDebugArgs.LockPreview(null), Is.False);
            Assert.That(UiDebugArgs.JarvisConfirmPreview(null), Is.False);
        }

        [Test]
        public void MappingRevealCard_TakesTheNextArgument()
        {
            // 표정·모션 창을 연 뒤 그 카드가 보이게(캐릭터 앱 C13 · 덩어리 3 M3C 그림 — mapping-advanced.png의 고급 카드)
            Assert.That(UiDebugArgs.MappingRevealCard(Args("x", "-mappingwindow", "-mappingwindowreveal", "DiagCard")), Is.EqualTo("DiagCard"));
            Assert.That(UiDebugArgs.MappingRevealCard(Args("x", "-MappingWindowReveal", " GroupCard ")), Is.EqualTo("GroupCard"), "대소문자 무시, 앞뒤 빈칸 무시");
            Assert.That(UiDebugArgs.MappingRevealCard(Args("x", "-mappingwindowreveal", "-uilang", "en")), Is.Null, "바로 뒤가 다른 인자");
            Assert.That(UiDebugArgs.MappingRevealCard(Args("x", "-mappingwindow")), Is.Null, "인자가 없다");
            Assert.That(UiDebugArgs.MappingRevealCard(null), Is.Null);
        }
    }
}
