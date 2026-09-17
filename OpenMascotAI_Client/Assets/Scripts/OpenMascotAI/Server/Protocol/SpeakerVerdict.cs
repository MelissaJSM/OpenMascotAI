// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/SpeakerVerdict.cs
// /asr 응답 similarity의 "판정 없음" 센티널(-2)과 판정 여부 헬퍼. AsrResponse.similarity의 기본값, StreamingSampleMic(내 목소리 게이트),
// VoiceTabController(최근 판정 카드)가 쓴다. RuntimeState는 Protocol을 참조하지 않아 같은 값을 리터럴로 둔다. 순수 C#.
// EN: Sentinel (-2, outside the cosine range) meaning "no speaker verdict was made" plus IsJudged; used by the mic
//     pipeline and the voice tab. RuntimeState mirrors the literal because it cannot reference this assembly.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 화자 판정 유사도의 "판정 없음" 센티널(순수). 서버는 등록이 있을 때만 similarity를 싣고,
    /// 없으면 키 자체를 보내지 않는다 — JsonUtility가 필드 초기자를 유지하므로 이 값이 그대로 남는다.
    /// 코사인 유사도의 치역은 [-1,1]이라 -2는 정상 판정과 절대 겹치지 않는다(0을 센티널로 쓰면 "정확히 0" 판정과 충돌).
    /// </summary>
    public static class SpeakerVerdict
    {
        /// <summary>판정하지 않았음을 뜻하는 값 — 코사인 치역 [-1,1] 밖.</summary>
        public const float NotJudged = -2f;

        /// <summary>실제 판정 결과인지 여부. 치역 하한(-1)과 센티널(-2) 사이를 가른다.</summary>
        public static bool IsJudged(float similarity) => similarity > -1.5f;
    }
}
