// ──────────────────────────────────────────────────────────────────────────────
// Settings/SoundMicText.cs
// 설정 창 '소리·마이크' 탭 문구(순수 — 스펙 2026-10-16 character-app-ui §3-4·§5-2, 캐릭터 앱 C4b): 스피커·마이크 카드 안내 줄, '내 목소리만 듣기' 카드의
// 상태 줄·등록·보정·지우기 결과(무슨 일인지 + 할 일 — 서버가 준 실패 코드는 '▸ 자세히'로)·고급 보기의 마지막 판정 줄, 말 시작·끝 감지 파일 카드의 '있음' 줄과
// 받기 줄의 동의 링크(AgreeLink — 주소·색은 번역 키 밖, 캐릭터 앱 C9).
// 기본 보기는 엄격도를 낱말로만 말하고 숫자는 고급 보기에서 붙인다(공통 설계 §5-4). 관리 패널 화면 이름은 부르는 쪽이 넘긴다(Intro/Model/PanelScreens — 이
// 어셈블리는 Intro를 참조하지 않는다). 쓰는 곳: GUI/SettingsUi/SoundTabController·VoiceTabController(.Flow·.Status)·VadCardView, GUI/Bootstrap/
// UiRuntimeBootstrap.Voice(마이크 안내 줄), AudioBridge/UtteranceSampler(녹음기를 쓸 수 없을 때). EditMode SoundMicTextTests·PureUiTextDumpTests(글 모으기)가 본다.
// EN: Pure copy for the 'Sound & mic' settings tab — speaker/mic hints, the my-voice card status and flow results (what happened + what
//     to do; server failure codes go to Details), the advanced verdict line and the voice-detection-file 'present' line. Panel screen
//     names are passed in by the caller; strictness is a word in the simple view and gets its numbers in the advanced view.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>등록·보정이 끝난 뒤 상태 줄에 쓸 것 — 글과 '▸ 자세히'에 펼칠 원문(서버가 준 코드 — 없으면 "").</summary>
    public readonly struct SpeakerFlowNotice
    {
        /// <summary>상태 줄 글(무슨 일인지 + 할 일).</summary>
        public readonly string Text;
        /// <summary>'▸ 자세히'에 펼칠 원문 — 비면 자세히를 보이지 않는다.</summary>
        public readonly string Detail;

        /// <summary>값 묶음 생성(null은 "").</summary>
        public SpeakerFlowNotice(string text, string detail) { Text = text ?? ""; Detail = detail ?? ""; }
    }

    /// <summary>'소리·마이크' 탭 문구(번역됨 — 부를 때마다 지금 언어로).</summary>
    public static class SoundMicText
    {
        /// <summary>서버가 녹음 형식을 받지 못했다는 코드(다시 읽어도 같다 — 마이크 장치를 본다).</summary>
        public const string CodeBadFormat = "bad_format";
        /// <summary>서버에 내 목소리 인식 모델이 없다는 코드.</summary>
        public const string CodeSpeakerError = "speaker_error";
        /// <summary>보정 — 서버에 등록한 목소리가 없다는 코드(먼저 등록한다).</summary>
        public const string CodeNotEnrolled = "not_enrolled";
        /// <summary>
        /// 녹음이 너무 짧다는 코드 — 서버는 앞뒤 조용한 부분을 자르기 전 녹음 길이를 잰다(2초보다 짧으면 — 서버 speaker.MIN_SAMPLE_SECONDS). 조금 더 길게 다시 읽는다
        /// (C4cd 검토 후속 M7, 캐릭터 앱 C9 — 옛 주석은 '잘라 잰다'고 잘못 적었다).
        /// </summary>
        public const string CodeTooShort = "too_short";

        // ── 스피커·마이크 카드 안내 줄 ──
        /// <summary>스피커 카드 맨 아래 안내 — 캐릭터 목소리는 서버에서 켠다(voiceListeningTab = 관리 패널 '목소리·듣기' 탭 이름).</summary>
        public static string OutputHint(string voiceListeningTab) => Loc.F("캐릭터 목소리는 서버에서 켜요(관리 패널 '{0}').", voiceListeningTab);

        /// <summary>마이크 카드 안내 — 말로 대화하려면 켤 곳 둘(서버의 음성 인식, 트레이 메뉴 '마이크').</summary>
        public static string MicHint(string voiceListeningTab)
            => Loc.F("말로 대화하려면 서버에서 음성 인식을 켜고(관리 패널 '{0}') 트레이 메뉴 '마이크'를 켜세요.", voiceListeningTab);

        // ── 내 목소리만 듣기 — 상태 줄 ──
        /// <summary>서버에 붙지 않았다(/asr/status 응답 없음) — 문장으로(옛 "서버 연결 필요", C4b 검토 후속 — 캐릭터 앱 C9).</summary>
        public static string NotConnected => Loc.T("서버에 연결되면 등록 상태가 보여요.");
        /// <summary>등록됨.</summary>
        public static string Enrolled => Loc.T("등록됨 — 등록한 목소리에만 반응해요");
        /// <summary>등록 안 됨.</summary>
        public static string NotEnrolled => Loc.T("등록 안 됨 — 모든 목소리에 반응해요");

        /// <summary>서버에 내 목소리 인식 모델이 없다 — 받을 곳(speakerModel = 관리 패널 다운로드 탭의 줄 이름, downloadsTab = 그 탭 이름).</summary>
        public static string ModelMissing(string speakerModel, string downloadsTab)
            => Loc.F("서버에 '{0}'이 없어요. 관리 패널 '{1}' 탭에서 받아 주세요.", speakerModel, downloadsTab);

        /// <summary>서버의 내 목소리 인식 모델이 바뀌어 다시 등록해야 한다.</summary>
        public static string Stale(string speakerModel) => Loc.F("다시 등록해 주세요 — 서버의 '{0}'이 바뀌었어요.", speakerModel);

        /// <summary>
        /// /asr/status 한 응답의 상태 줄(스펙 §3-4) — 응답 없음 → 연결 필요, 모델 없음 → 받을 곳, 모델이 바뀜 → 다시 등록, 그 밖 → 등록됨·등록 안 됨.
        /// 판정 차례는 SpeakerCardButtons.Derive와 같다(모델 → 바뀜 → 등록).
        /// </summary>
        public static string Status(SpeakerCardButtons.Status? status, string speakerModel, string downloadsTab)
        {
            if (status == null) return NotConnected;
            var s = status.Value;
            if (!s.Ready) return ModelMissing(speakerModel, downloadsTab);
            if (s.Stale) return Stale(speakerModel);
            return s.Enrolled ? Enrolled : NotEnrolled;
        }

        // ── 내 목소리만 듣기 — 줄 이름·안내 ──
        /// <summary>등록 지우기 줄 이름.</summary>
        public static string DeleteRowLabel => Loc.T("등록 지우기 — 모든 목소리에 반응");
        /// <summary>등록 지우기 버튼(위험색 — 영어는 문맥으로 "Delete", 자비스 기록의 [지우기] "Clear"와 다르다).</summary>
        public static string DeleteButton => Loc.T("지우기", ctx: "내 목소리 등록");
        /// <summary>카드 맨 아래 안내.</summary>
        public static string Hint => Loc.T("등록하면 등록한 목소리에만 반응하고, 다른 목소리는 상태등만 잠깐 주황색으로 켜지고 넘어가요. 엄격도가 높을수록 다른 사람 목소리를 잘 거르지만 내 목소리도 가끔 놓칠 수 있어요. 마이크나 방이 바뀌면 [보정]을 눌러 주세요.");

        // ── 내 목소리만 듣기 — 등록·보정·지우기 ──
        /// <summary>등록 녹음을 서버에 보내는 동안.</summary>
        public static string Enrolling => Loc.T("등록하는 중이에요… 서버에 녹음을 보내고 있어요");
        /// <summary>
        /// 진행 중인 등록·보정을 멈췄다([취소]·탭 옮기기·창 닫기) — 문장으로(옛 "취소됨", C4b 검토 후속 — 캐릭터 앱 C9). 다시 누를 버튼은 그 흐름을 시작한 버튼의
        /// 지금 이름(buttonLabel — '등록'·'재등록'·'보정', SpeakerCardButtons.FlowLabel)이다 — 옛 '[등록]이나 [보정]'은 그때 화면에 없는 버튼까지 불렀다(캐릭터 앱 C10 —
        /// C9 검토 후속). '버튼을'로 이름 뒤 조사(을·를)를 피한다.
        /// </summary>
        public static string Canceled(string buttonLabel) => Loc.F("멈췄어요. 다시 하려면 [{0}] 버튼을 눌러 주세요.", buttonLabel ?? "");
        /// <summary>보정 녹음을 서버가 재는 동안.</summary>
        public static string Calibrating => Loc.T("보정하는 중이에요… 서버가 목소리를 견주고 있어요");

        /// <summary>등록했다 — 서버가 추천한 엄격도를 낱말로(기본 보기), 고급 보기면 숫자도(스펙 §5-2 — 숫자는 고급에서).</summary>
        public static string EnrollDone(float threshold, bool showNumbers)
            => Loc.F("등록했어요 — 엄격도를 '{0}'에 맞췄어요", SpeakerThresholdModel.Label(threshold))
               + (showNumbers ? Loc.F(" (엄격도 {0:0.00})", SpeakerThresholdModel.Clamp(threshold)) : "");

        /// <summary>보정했다 — 엄격도 낱말, 고급 보기면 잰 유사도와 엄격도 숫자도.</summary>
        public static string CalibrateDone(float similarity, float threshold, bool showNumbers)
            => Loc.F("보정했어요 — 엄격도를 '{0}'에 맞췄어요", SpeakerThresholdModel.Label(threshold))
               + (showNumbers ? Loc.F(" (유사도 {0:0.00} · 엄격도 {1:0.00})", similarity, SpeakerThresholdModel.Clamp(threshold)) : "");

        /// <summary>
        /// 등록 실패(서버가 코드를 줬다) — 녹음 형식(bad_format)이면 마이크 장치를 보라, 모델 없음(speaker_error)이면 받을 곳, 그 밖이면 잠시 뒤 다시.
        /// 코드는 '▸ 자세히'로(스펙 §5-2).
        /// </summary>
        public static SpeakerFlowNotice EnrollFailed(string code, string speakerModel, string downloadsTab)
        {
            string text = code == CodeBadFormat ? BadRecording
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : Loc.T("등록하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>
        /// 보정 실패(서버가 코드를 줬다 — OpenMascotAI_Server/Core/server/app.py의 /asr/speaker/calibrate) — 코드마다 할 일(C4b 검토 후속, 전에는 모두 "잠시 뒤 다시"):
        /// 녹음 형식(bad_format)이면 마이크 장치, 모델 없음(speaker_error)이면 받을 곳(다시 해도 소용없다), 등록 없음(not_enrolled)이면 먼저 등록, 너무 짧음
        /// (too_short)이면 조금 더 길게 다시, 그 밖이면 잠시 뒤 다시. 코드는 '▸ 자세히'로(스펙 §5-2).
        /// </summary>
        public static SpeakerFlowNotice CalibrateFailed(string code, string speakerModel, string downloadsTab)
        {
            string text = code == CodeBadFormat ? BadRecording
                : code == CodeSpeakerError ? ModelMissing(speakerModel, downloadsTab)
                : code == CodeNotEnrolled ? Loc.T("등록한 목소리가 없어요. 먼저 [등록]으로 내 목소리를 등록해 주세요.")
                : code == CodeTooShort ? Loc.T("녹음이 너무 짧았어요. [보정]을 다시 누르고 문장을 조금 더 길게 읽어 주세요.")
                : Loc.T("보정하지 못했어요. 잠시 뒤 다시 해 주세요.");
            return new SpeakerFlowNotice(text, DetailOf(code));
        }

        /// <summary>녹음 형식이 맞지 않았다 — 같은 탭 위 '마이크' 카드에서 장치를 본다(등록·보정 공통).</summary>
        static string BadRecording => Loc.T("녹음이 제대로 되지 않았어요. 위 '마이크' 카드에서 장치를 확인해 주세요.");

        /// <summary>등록 요청에 서버가 답하지 않았다.</summary>
        public static string EnrollNoResponse => Loc.T("등록하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.");
        /// <summary>보정 요청에 서버가 답하지 않았다.</summary>
        public static string CalibrateNoResponse => Loc.T("보정하지 못했어요 — 서버가 답하지 않았어요. 서버 연결을 확인해 주세요.");

        /// <summary>같은 문장을 다시 읽어도 서버가 받지 못했다(문장 번호는 1부터).</summary>
        public static string RetryLimit(int sentenceNumber) => Loc.F("{0}번 문장이 계속 잘 들리지 않았어요 — 조용한 곳에서 다시 등록해 주세요", sentenceNumber);

        /// <summary>등록을 지우지 못했다.</summary>
        public static string DeleteFailed => Loc.T("등록을 지우지 못했어요 — 서버 연결을 확인해 주세요");
        /// <summary>녹음기를 쓸 수 없다(없거나 이미 파괴됨).</summary>
        public static string RecorderUnavailable => Loc.T("녹음을 시작하지 못했어요 — 앱을 다시 시작해 주세요");
        /// <summary>추천 엄격도를 설정 파일에 저장하지 못했을 때 결과 글 뒤에 붙는 꼬리.</summary>
        public static string SaveFailedSuffix => Loc.T(" (설정 파일에 저장하지 못했어요)");

        /// <summary>'▸ 자세히' 원문 — 서버가 준 실패 코드 그대로(번역하지 않는다). 코드가 없으면 "".</summary>
        public static string DetailOf(string code) => string.IsNullOrWhiteSpace(code) ? "" : "code: " + code.Trim();

        // ── 고급 보기 — 마지막 판정·말 시작·끝 감지 파일 ──
        /// <summary>아직 판정이 없다.</summary>
        public static string VerdictNone => Loc.T("마지막 판정 —");

        /// <summary>마지막 판정 — 유사도와 통과 여부(고급 보기 줄).</summary>
        public static string Verdict(float similarity, bool accepted)
            => Loc.F("마지막 판정 {0:0.00} · {1}", similarity, accepted ? Loc.T("통과") : Loc.T("무시됨"));

        /// <summary>말 시작·끝 감지 파일 카드의 '있음' 줄(고급 보기 — 파일이 있으면 기본 보기에서는 카드째 숨는다).</summary>
        public static string VoiceDetectionFilePresent => Loc.T("말 시작·끝 감지 파일: 있음");

        /// <summary>말 시작·끝 감지 파일의 사용 조건 주소(Hugging Face 모델 카드) — 받기 줄의 동의 글이 이 링크로 연다(GUI/Widgets/TMPLinkManager).</summary>
        public const string VadTermsUrl = "https://huggingface.co/deepghs/silero-vad-onnx";

        /// <summary>
        /// 받기 줄의 동의 글 — 보이는 글(label — 번역된 Settings/SettingsLayoutSpec.VadAgreeLabel)을 사용 조건 주소 링크로 감싸고 colorHex(밑줄 글 색 — 부르는 쪽이
        /// 강조색 UiTheme.Accent)로 칠한다. 주소와 색은 번역 키에 넣지 않는다(캐릭터 앱 C9 — 옛 씬 글은 주소와 #0000EE가 든 링크 통째가 번역 키라 'onnx'가 문구 게이트
        /// 예외로 남았고 그 색이 어두운 카드에서 흐렸다, C4b 검토 후속).
        /// </summary>
        public static string AgreeLink(string label, string colorHex)
            => "<link=\"" + VadTermsUrl + "\"><color=#" + colorHex + "><u>" + label + "</u></color></link>";
    }
}
