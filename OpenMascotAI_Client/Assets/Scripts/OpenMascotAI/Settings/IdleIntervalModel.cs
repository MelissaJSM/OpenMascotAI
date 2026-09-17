// ──────────────────────────────────────────────────────────────────────────────
// Settings/IdleIntervalModel.cs
// 대기 모션 랜덤 간격의 초↔슬라이더 환산(RangeMath)과 min<max 제약 모델(IdleIntervalModel).
// SettingsBindingInstaller가 캐릭터 탭 슬라이더 두 개에 물리고, SideBarManager가 RangeMath로 표시값을 만든다.
// EN: Seconds ↔ 0..1 slider conversion for the idle-motion interval and a model enforcing min < max
//     between the two sliders. Bound in SettingsBindingInstaller.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>1~60초 범위 ↔ 0~1 슬라이더 변환 (구 SideBarManager Lerp 헬퍼 이관).</summary>
    public static class RangeMath
    {
        /// <summary>간격 하한(초).</summary>
        public const float IdleMinSec = 1f;
        /// <summary>간격 상한(초).</summary>
        public const float IdleMaxSec = 60f;
        /// <summary>초 → 슬라이더 0..1.</summary>
        public static float To01(float sec) => Mathf.InverseLerp(IdleMinSec, IdleMaxSec, sec);
        /// <summary>슬라이더 0..1 → 초(반올림).</summary>
        public static int ToSec(float t) => Mathf.RoundToInt(Mathf.Lerp(IdleMinSec, IdleMaxSec, t));
    }

    /// <summary>
    /// 대기 모션 랜덤 재생의 min&lt;max 제약 모델 — 구 SideBarManager의
    /// _idleMinSec/_idleMaxSec 내부 상태와 클램프 규칙을 그대로 이관.
    /// </summary>
    public sealed class IdleIntervalModel
    {
        /// <summary>현재 최소 간격(초). 항상 MinSec &lt; MaxSec.</summary>
        public int MinSec { get; private set; } = 5;
        /// <summary>현재 최대 간격(초).</summary>
        public int MaxSec { get; private set; } = 10;

        /// <summary>최소 슬라이더용 0..1 값.</summary>
        public float Min01 => RangeMath.To01(MinSec);
        /// <summary>최대 슬라이더용 0..1 값.</summary>
        public float Max01 => RangeMath.To01(MaxSec);

        /// <summary>저장된 0~1 값에서 복원. 구 Awake의 클램프 순서(min 먼저) 유지.</summary>
        public void LoadFrom01(float min01, float max01)
        {
            MinSec = Mathf.Clamp(RangeMath.ToSec(min01), (int)RangeMath.IdleMinSec, (int)RangeMath.IdleMaxSec - 1);
            MaxSec = Mathf.Clamp(RangeMath.ToSec(max01), MinSec + 1, (int)RangeMath.IdleMaxSec);
        }

        /// <summary>최대 슬라이더 조작 — MinSec+1 아래로 내려가지 않게 자른다.</summary>
        public void SetMaxFrom01(float t)
            => MaxSec = Mathf.Clamp(RangeMath.ToSec(t), MinSec + 1, (int)RangeMath.IdleMaxSec);

        /// <summary>최소 슬라이더 조작 — MaxSec-1 위로 올라가지 않게 자른다.</summary>
        public void SetMinFrom01(float t)
            => MinSec = Mathf.Clamp(RangeMath.ToSec(t), (int)RangeMath.IdleMinSec, MaxSec - 1);

        /// <summary>고정 간격 슬라이더 값 → 초(제약 없음).</summary>
        public static int FixedSecFrom01(float t) => RangeMath.ToSec(t);
    }
}
