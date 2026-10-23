// ──────────────────────────────────────────────────────────────────────────────
// Settings/SpeakerCardButtons.cs
// 음성 탭 "내 목소리만 듣기" 카드의 버튼 활성·문구 규칙 — /asr/status 응답 하나로 등록·삭제·보정 버튼 상태를 정한다. 순수.
// GUI/SettingsUi/VoiceTabController(.Status/.Flow)가 응답을 받을 때마다 Derive를 부르고, 흐름을 시작할 때 그 버튼 이름(FlowLabel — 멈춘 뒤 상태 줄이 부른다)을 기억한다.
// EN: Pure rule deriving the enroll/delete/calibrate button states and the enroll label from one /asr/status
//     reply. Called by VoiceTabController whenever the status changes.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// "내 목소리만 듣기" 카드 버튼 규칙 — /asr/status 한 응답에서 등록·삭제·보정 버튼의 활성과 등록 버튼 문구를 정한다(스펙 §4-2).
    /// 등록됨이면 등록 버튼을 "등록 완료"로 잠근다 — 실수로 다시 눌러 문장 5개를 읽어 버리면 기존 등록이 덮어써지기 때문.
    /// 다시 등록하려면 삭제 후 등록. 서버 화자 모델이 바뀌어 재등록이 필요(stale)하면 "재등록"으로 연다.
    /// </summary>
    public static class SpeakerCardButtons
    {
        /// <summary>등록 버튼 문구 — 미등록.</summary>
        public static string LabelEnroll => Loc.T("등록");
        /// <summary>등록 버튼 문구 — 등록됨(잠금).</summary>
        public static string LabelDone => Loc.T("등록 완료");
        /// <summary>등록 버튼 문구 — 모델이 바뀌어 재등록 필요.</summary>
        public static string LabelReEnroll => Loc.T("재등록");
        /// <summary>보정 버튼 문구.</summary>
        public static string LabelCalibrate => Loc.T("보정");

        /// <summary>
        /// 흐름(등록·보정)을 시작한 버튼의 이름 — 멈춘 뒤 상태 줄이 다시 누를 버튼으로 부른다(SoundMicText.Canceled, 캐릭터 앱 C10 — C9 검토 후속). 보정이면 '보정',
        /// 등록이면 그때 등록 버튼에 보이던 문구(enrollLabel — Derive가 정한 '등록'·'재등록'). 문구를 아직 모르면(서버 응답 전) '등록'.
        /// </summary>
        public static string FlowLabel(bool calibrating, string enrollLabel)
            => calibrating ? LabelCalibrate : string.IsNullOrEmpty(enrollLabel) ? LabelEnroll : enrollLabel;

        /// <summary>/asr/status 중 이 카드가 보는 세 필드. null(응답 없음)은 Derive(null)로 넘긴다.</summary>
        public readonly struct Status
        {
            /// <summary>서버 화자 모델 준비됨 / 등록 있음 / 모델이 바뀌어 재등록 필요.</summary>
            public readonly bool Ready, Enrolled, Stale;
            /// <summary>값 묶음 생성.</summary>
            public Status(bool ready, bool enrolled, bool stale) { Ready = ready; Enrolled = enrolled; Stale = stale; }
        }

        /// <summary>도출 결과 — 세 버튼의 활성과 등록 버튼 문구.</summary>
        public readonly struct Buttons
        {
            /// <summary>등록 / 삭제 / 보정 버튼 활성.</summary>
            public readonly bool Enroll, Delete, Calibrate;
            /// <summary>등록 버튼에 보일 문구.</summary>
            public readonly string EnrollLabel;
            /// <summary>값 묶음 생성.</summary>
            public Buttons(bool enroll, string enrollLabel, bool delete, bool calibrate)
            { Enroll = enroll; EnrollLabel = enrollLabel; Delete = delete; Calibrate = calibrate; }
        }

        /// <summary>규칙: 응답 없음 → 전부 비활성. 등록됨(stale 아님) → 등록 잠금("등록 완료")·삭제·보정 활성.
        /// stale → "재등록"·삭제. 미등록 → 서버가 준비됐을 때만 등록.</summary>
        public static Buttons Derive(Status? status)
        {
            if (status == null) return new Buttons(false, LabelEnroll, false, false);
            var s = status.Value;
            bool enrolled = s.Enrolled && !s.Stale;
            string label = enrolled ? LabelDone : s.Stale ? LabelReEnroll : LabelEnroll;
            return new Buttons(
                enroll: s.Ready && !enrolled,
                enrollLabel: label,
                delete: s.Enrolled || s.Stale,
                calibrate: s.Ready && enrolled);
        }
    }
}
