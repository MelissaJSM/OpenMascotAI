// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SoundMicTextTests.cs
// '소리·마이크' 탭 문구(Settings/SoundMicText — 캐릭터 앱 C4b, 스펙 2026-10-16 character-app-ui §3-4·§5-2): 상태 줄이 서버 응답을 따르고, 실패는 할 일 + 코드('▸ 자세히'),
// 엄격도는 기본 보기에서 낱말만·고급 보기에서 숫자도, 안내 줄이 관리 패널 화면 이름을 넣고, 옛 이름·기술 낱말·합니다체가 없는지 본다(한국어 — 번역은 문구 게이트).
// 보정 실패는 서버 코드마다 할 일이 다르다(C4b 검토 후속 — 한국어·영어 둘 다 본다; 영어는 이 파일의 작은 번역 표로 — 번역 표 채움과 같은 글).
// EN: Copy for the 'Sound & mic' tab — status follows the server reply, failures say what to do and keep the code for Details,
//     strictness is a word in the simple view and gets numbers in the advanced view, hints name the control-panel screen.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class SoundMicTextTests
    {
        const string Model = "내 목소리 인식 모델", Downloads = "다운로드", VoiceTab = "목소리·듣기";

        [TearDown]
        public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void Status_FollowsTheServerReply()
        {
            Assert.That(SoundMicText.Status(null, Model, Downloads), Is.EqualTo("서버에 연결되면 등록 상태가 보여요."), "낱말이 아니라 문장(옛 '서버 연결 필요' — 캐릭터 앱 C9)");
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: false, enrolled: true, stale: false), Model, Downloads),
                Is.EqualTo("서버에 '내 목소리 인식 모델'이 없어요. 관리 패널 '다운로드' 탭에서 받아 주세요."), "모델이 없으면 등록 흔적이 있어도 받을 곳부터");
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: true, stale: true), Model, Downloads),
                Is.EqualTo("다시 등록해 주세요 — 서버의 '내 목소리 인식 모델'이 바뀌었어요."));
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: true, stale: false), Model, Downloads),
                Is.EqualTo("등록됨 — 등록한 목소리에만 반응해요"));
            Assert.That(SoundMicText.Status(new SpeakerCardButtons.Status(ready: true, enrolled: false, stale: false), Model, Downloads),
                Is.EqualTo("등록 안 됨 — 모든 목소리에 반응해요"));
        }

        [Test]
        public void EnrollFailed_SaysWhatToDo_AndKeepsTheCodeForDetails()
        {
            var badFormat = SoundMicText.EnrollFailed("bad_format", Model, Downloads);
            Assert.That(badFormat.Text, Is.EqualTo("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요."), "옛 '사운드 탭'이 아니라 같은 탭의 '마이크' 카드");
            Assert.That(badFormat.Detail, Is.EqualTo("code: bad_format"));
            var noModel = SoundMicText.EnrollFailed("speaker_error", Model, Downloads);
            Assert.That(noModel.Text, Is.EqualTo(SoundMicText.ModelMissing(Model, Downloads)), "상태 줄과 같은 말");
            Assert.That(noModel.Detail, Is.EqualTo("code: speaker_error"));
            var other = SoundMicText.EnrollFailed("timeout", Model, Downloads);
            Assert.That(other.Text, Is.EqualTo("등록하지 못했어요. 잠시 뒤 다시 해 주세요."));
            Assert.That(other.Detail, Is.EqualTo("code: timeout"));
            Assert.That(SoundMicText.CalibrateFailed("busy", Model, Downloads).Detail, Is.EqualTo("code: busy"));
            Assert.That(SoundMicText.EnrollFailed(null, Model, Downloads).Detail, Is.Empty, "코드가 없으면 '▸ 자세히'를 보이지 않는다");
            Assert.That(SoundMicText.DetailOf("  "), Is.Empty);
        }

        [Test]
        public void CalibrateFailed_SaysWhatToDoPerServerCode()
        {
            // 서버 /asr/speaker/calibrate의 실패 코드(OpenMascotAI_Server/Core/server/app.py) — 다시 해도 소용없는 것(모델 없음)은 받을 곳을, 고칠 수 있는 것은 할 일을
            var badFormat = SoundMicText.CalibrateFailed("bad_format", Model, Downloads);
            Assert.That(badFormat.Text, Is.EqualTo(SoundMicText.EnrollFailed("bad_format", Model, Downloads).Text), "등록과 같은 말 — 마이크 장치");
            Assert.That(SoundMicText.CalibrateFailed("speaker_error", Model, Downloads).Text, Is.EqualTo(SoundMicText.ModelMissing(Model, Downloads)),
                "다시 해도 소용없다 — 받을 곳(상태 줄과 같은 말)");
            Assert.That(SoundMicText.CalibrateFailed("not_enrolled", Model, Downloads).Text, Is.EqualTo("등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", Model, Downloads).Text, Is.EqualTo("녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요."));
            Assert.That(SoundMicText.CalibrateFailed("busy", Model, Downloads).Text, Is.EqualTo("보정하지 못했어요. 잠시 뒤 다시 해 주세요."), "그 밖 — 잠시 뒤 다시");
            foreach (var code in new[] { "bad_format", "speaker_error", "not_enrolled", "too_short", "busy" })
                Assert.That(SoundMicText.CalibrateFailed(code, Model, Downloads).Detail, Is.EqualTo("code: " + code), "코드는 '▸ 자세히'에");
        }

        [Test]
        public void CalibrateFailed_English_SaysWhatToDoPerServerCode()
        {
            // 영어 화면에서도 코드마다 할 일이 갈린다 — 작은 번역 표(번역 표 채움과 같은 영어, 관리 패널 화면 이름은 관리 패널 번역 표의 영어)
            const string table = "{\"entries\":["
                + "{\"ko\":\"녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.\",\"en\":\"The recording didn't come through properly. Check the device on the 'Microphone' card above.\",\"ctx\":\"\"},"
                + "{\"ko\":\"서버에 '{0}'이 없어요. 관리 패널 '{1}' 탭에서 받아 주세요.\",\"en\":\"The server doesn't have the '{0}'. Download it from the '{1}' tab in the control panel.\",\"ctx\":\"\"},"
                + "{\"ko\":\"등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요.\",\"en\":\"No voice is enrolled yet. Enroll your voice with [Enroll] first.\",\"ctx\":\"\"},"
                + "{\"ko\":\"녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요.\",\"en\":\"The recording was too short. Press [Calibrate] again and read the sentence a little longer.\",\"ctx\":\"\"},"
                + "{\"ko\":\"보정하지 못했어요. 잠시 뒤 다시 해 주세요.\",\"en\":\"Couldn't calibrate. Please try again in a moment.\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            const string model = "My-voice recognition model", downloads = "Downloads";
            Assert.That(SoundMicText.CalibrateFailed("bad_format", model, downloads).Text,
                Is.EqualTo("The recording didn't come through properly. Check the device on the 'Microphone' card above."));
            Assert.That(SoundMicText.CalibrateFailed("speaker_error", model, downloads).Text,
                Is.EqualTo("The server doesn't have the 'My-voice recognition model'. Download it from the 'Downloads' tab in the control panel."));
            Assert.That(SoundMicText.CalibrateFailed("not_enrolled", model, downloads).Text, Is.EqualTo("No voice is enrolled yet. Enroll your voice with [Enroll] first."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", model, downloads).Text,
                Is.EqualTo("The recording was too short. Press [Calibrate] again and read the sentence a little longer."));
            Assert.That(SoundMicText.CalibrateFailed("busy", model, downloads).Text, Is.EqualTo("Couldn't calibrate. Please try again in a moment."));
            Assert.That(SoundMicText.CalibrateFailed("too_short", model, downloads).Detail, Is.EqualTo("code: too_short"), "코드는 번역하지 않는다");
        }

        [Test]
        public void Done_SaysTheStrictnessWord_AndNumbersOnlyInTheAdvancedView()
        {
            Assert.That(SoundMicText.EnrollDone(0.45f, showNumbers: false), Is.EqualTo("등록했어요 — 엄격도를 '보통'에 맞췄어요"));
            Assert.That(SoundMicText.EnrollDone(0.45f, showNumbers: true), Is.EqualTo("등록했어요 — 엄격도를 '보통'에 맞췄어요 (엄격도 0.45)"));
            Assert.That(SoundMicText.CalibrateDone(0.712f, 0.66f, showNumbers: false), Is.EqualTo("보정했어요 — 엄격도를 '높음'에 맞췄어요"));
            Assert.That(SoundMicText.CalibrateDone(0.712f, 0.66f, showNumbers: true), Is.EqualTo("보정했어요 — 엄격도를 '높음'에 맞췄어요 (유사도 0.71 · 엄격도 0.66)"));
            Assert.That(SoundMicText.EnrollDone(2f, showNumbers: true), Does.EndWith("(엄격도 0.80)"), "범위 밖 값은 잘라서 보인다");
        }

        [Test]
        public void Verdict_IsTheAdvancedNumberLine()
        {
            Assert.That(SoundMicText.VerdictNone, Is.EqualTo("마지막 판정 —"));
            Assert.That(SoundMicText.Verdict(0.7149f, accepted: true), Is.EqualTo("마지막 판정 0.71 · 통과"));
            Assert.That(SoundMicText.Verdict(0.2f, accepted: false), Is.EqualTo("마지막 판정 0.20 · 무시됨"));
        }

        [Test]
        public void Canceled_NamesTheButtonThatStartedTheFlow()
        {
            // 진행 중인 등록·보정을 멈춘 뒤의 상태 줄(옛 "취소됨" — 낱말이었다, C4b 검토 후속 — 캐릭터 앱 C9). 다시 누를 버튼은 그 흐름을 시작한 버튼 하나다 —
            // 옛 '[등록]이나 [보정]'은 그때 화면에 없는 버튼까지 불렀다(캐릭터 앱 C10 — C9 검토 후속). '버튼을'이라 이름 뒤 조사가 늘 맞는다.
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelEnroll), Is.EqualTo("멈췄어요. 다시 하려면 [등록] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelReEnroll), Is.EqualTo("멈췄어요. 다시 하려면 [재등록] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.LabelCalibrate), Is.EqualTo("멈췄어요. 다시 하려면 [보정] 버튼을 눌러 주세요."));
            Assert.That(SoundMicText.Canceled(SpeakerCardButtons.FlowLabel(calibrating: true, SpeakerCardButtons.LabelEnroll)), Does.Contain("[보정]").And.Not.Contain("[등록]"));
        }

        [Test]
        public void AgreeLink_WrapsTheVisibleLabel_AddressAndColorStayOutOfTheKey()
        {
            // 받기 줄의 동의 글(캐릭터 앱 C9) — 번역 키는 보이는 글뿐(SettingsLayoutSpec.VadAgreeLabel), 주소·색은 런타임이 감싼다(TMPLinkManager가 그 주소를 연다)
            var link = SoundMicText.AgreeLink(SettingsLayoutSpec.VadAgreeLabel, "7C5CFF");
            Assert.That(link, Is.EqualTo("<link=\"https://huggingface.co/deepghs/silero-vad-onnx\"><color=#7C5CFF><u>사용 조건에 동의해요</u></color></link>"));
            Assert.That(SettingsLayoutSpec.VadAgreeLabel, Does.Not.Contain("<").And.Not.Contain("onnx"), "번역 키에 태그·주소가 없다(옛 키는 'onnx'로 문구 게이트 예외였다)");
            StringAssert.Contains(SoundMicText.VadTermsUrl, link);
            StringAssert.DoesNotContain("0000EE", link, "어두운 카드에서 흐리던 옛 파랑");
        }

        [Test]
        public void Hints_NameTheControlPanelScreen()
        {
            Assert.That(SoundMicText.OutputHint(VoiceTab), Is.EqualTo("캐릭터 목소리는 서버에서 켜요(관리 패널 '목소리·듣기')."));
            Assert.That(SoundMicText.MicHint(VoiceTab), Is.EqualTo("말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '목소리·듣기') 트레이 메뉴 '마이크'를 켜세요."));
            Assert.That(SoundMicText.RetryLimit(3), Is.EqualTo("3번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요"));
        }

        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
        {
            var texts = new[]
            {
                SoundMicText.OutputHint(VoiceTab), SoundMicText.MicHint(VoiceTab), SoundMicText.NotConnected, SoundMicText.Enrolled, SoundMicText.NotEnrolled,
                SoundMicText.ModelMissing(Model, Downloads), SoundMicText.Stale(Model), SoundMicText.DeleteRowLabel, SoundMicText.DeleteButton, SoundMicText.Hint,
                SoundMicText.Enrolling, SoundMicText.Canceled(SpeakerCardButtons.LabelEnroll), SoundMicText.Calibrating, SoundMicText.EnrollDone(0.5f, false), SoundMicText.CalibrateDone(0.5f, 0.5f, false),
                SoundMicText.EnrollFailed("bad_format", Model, Downloads).Text, SoundMicText.EnrollFailed("x", Model, Downloads).Text,
                SoundMicText.CalibrateFailed("x", Model, Downloads).Text, SoundMicText.CalibrateFailed("not_enrolled", Model, Downloads).Text,
                SoundMicText.CalibrateFailed("too_short", Model, Downloads).Text, SoundMicText.EnrollNoResponse, SoundMicText.CalibrateNoResponse, SoundMicText.RetryLimit(1),
                SoundMicText.DeleteFailed, SoundMicText.RecorderUnavailable, SoundMicText.SaveFailedSuffix, SoundMicText.VerdictNone,
                SoundMicText.Verdict(0.5f, true), SoundMicText.VoiceDetectionFilePresent,
            };
            foreach (var t in texts)
            {
                Assert.That(t, Is.Not.Empty);
                foreach (var old in new[] { "VAD", "화자", "라이브러리", "사운드 탭", "서버 관리", "니다", "실패 (" })
                    Assert.That(t, Does.Not.Contain(old), t);
            }
            Assert.That(texts.Distinct().Count(), Is.EqualTo(texts.Length), "같은 글이 두 자리에 쓰이지 않는다");
        }
    }
}
