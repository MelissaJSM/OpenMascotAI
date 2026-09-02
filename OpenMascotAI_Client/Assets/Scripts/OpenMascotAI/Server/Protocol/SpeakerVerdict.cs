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
