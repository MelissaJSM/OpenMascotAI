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
        public static string LabelEnroll => Loc.T("등록");
        public static string LabelDone => Loc.T("등록 완료");
        public static string LabelReEnroll => Loc.T("재등록");

        /// <summary>/asr/status 중 이 카드가 보는 세 필드. null(응답 없음)은 Derive(null)로 넘긴다.</summary>
        public readonly struct Status
        {
            public readonly bool Ready, Enrolled, Stale;
            public Status(bool ready, bool enrolled, bool stale) { Ready = ready; Enrolled = enrolled; Stale = stale; }
        }

        public readonly struct Buttons
        {
            public readonly bool Enroll, Delete, Calibrate;
            public readonly string EnrollLabel;
            public Buttons(bool enroll, string enrollLabel, bool delete, bool calibrate)
            { Enroll = enroll; EnrollLabel = enrollLabel; Delete = delete; Calibrate = calibrate; }
        }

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
