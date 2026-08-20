using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>1~60초 범위 ↔ 0~1 슬라이더 변환 (구 SideBarManager Lerp 헬퍼 이관).</summary>
    public static class RangeMath
    {
        public const float IdleMinSec = 1f;
        public const float IdleMaxSec = 60f;
        public static float To01(float sec) => Mathf.InverseLerp(IdleMinSec, IdleMaxSec, sec);
        public static int ToSec(float t) => Mathf.RoundToInt(Mathf.Lerp(IdleMinSec, IdleMaxSec, t));
    }

    /// <summary>
    /// 대기 모션 랜덤 재생의 min&lt;max 제약 모델 — 구 SideBarManager의
    /// _idleMinSec/_idleMaxSec 내부 상태와 클램프 규칙을 그대로 이관.
    /// </summary>
    public sealed class IdleIntervalModel
    {
        public int MinSec { get; private set; } = 5;
        public int MaxSec { get; private set; } = 10;

        public float Min01 => RangeMath.To01(MinSec);
        public float Max01 => RangeMath.To01(MaxSec);

        /// <summary>저장된 0~1 값에서 복원. 구 Awake의 클램프 순서(min 먼저) 유지.</summary>
        public void LoadFrom01(float min01, float max01)
        {
            MinSec = Mathf.Clamp(RangeMath.ToSec(min01), (int)RangeMath.IdleMinSec, (int)RangeMath.IdleMaxSec - 1);
            MaxSec = Mathf.Clamp(RangeMath.ToSec(max01), MinSec + 1, (int)RangeMath.IdleMaxSec);
        }

        public void SetMaxFrom01(float t)
            => MaxSec = Mathf.Clamp(RangeMath.ToSec(t), MinSec + 1, (int)RangeMath.IdleMaxSec);

        public void SetMinFrom01(float t)
            => MinSec = Mathf.Clamp(RangeMath.ToSec(t), (int)RangeMath.IdleMinSec, MaxSec - 1);

        public static int FixedSecFrom01(float t) => RangeMath.ToSec(t);
    }
}
