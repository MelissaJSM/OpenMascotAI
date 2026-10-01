// ──────────────────────────────────────────────────────────────────────────────
// Settings/IdleIntervalModel.cs
// 대기 모션 간격의 분↔슬라이더 환산(RangeMath)과 min<max 제약 모델(IdleIntervalModel), 값 라벨("10분").
// 단위는 분이다 — Live2D/ActionManager의 타이머가 minutes * 60초로 기다린다(C4: 예전 이름·라벨이 초처럼 보였다).
// SettingsBindingInstaller가 캐릭터 탭 슬라이더 세 개에 물린다.
// EN: Minutes ↔ 0..1 slider conversion for the idle-motion interval, a model enforcing min < max between the two
//     random-interval sliders, and the value label ("10 min"). The unit is minutes (ActionManager waits minutes * 60 s).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>1~60분 범위 ↔ 0~1 슬라이더 변환 (구 SideBarManager Lerp 헬퍼 이관). 단위는 분 — ActionManager.IdleCharacterAction과 같은 환산.</summary>
    public static class RangeMath
    {
        /// <summary>간격 하한(분).</summary>
        public const float IdleMinMinutes = 1f;
        /// <summary>간격 상한(분).</summary>
        public const float IdleMaxMinutes = 60f;
        /// <summary>분 → 슬라이더 0..1.</summary>
        public static float To01(float minutes) => Mathf.InverseLerp(IdleMinMinutes, IdleMaxMinutes, minutes);
        /// <summary>슬라이더 0..1 → 분(반올림).</summary>
        public static int ToMinutes(float t) => Mathf.RoundToInt(Mathf.Lerp(IdleMinMinutes, IdleMaxMinutes, t));
    }

    /// <summary>
    /// 대기 모션 랜덤 재생의 min&lt;max 제약 모델 — 구 SideBarManager의 내부 상태와 클램프 규칙을 그대로 이관.
    /// 단위는 분(예전 이름 MinSec/MaxSec은 초처럼 읽혀 C4에서 바꿨다 — 값과 동작은 그대로).
    /// </summary>
    public sealed class IdleIntervalModel
    {
        /// <summary>현재 최소 간격(분). 항상 MinMinutes &lt; MaxMinutes.</summary>
        public int MinMinutes { get; private set; } = 5;
        /// <summary>현재 최대 간격(분).</summary>
        public int MaxMinutes { get; private set; } = 10;

        /// <summary>최소 슬라이더용 0..1 값.</summary>
        public float Min01 => RangeMath.To01(MinMinutes);
        /// <summary>최대 슬라이더용 0..1 값.</summary>
        public float Max01 => RangeMath.To01(MaxMinutes);

        /// <summary>저장된 0~1 값에서 복원. 구 Awake의 클램프 순서(min 먼저) 유지.</summary>
        public void LoadFrom01(float min01, float max01)
        {
            MinMinutes = Mathf.Clamp(RangeMath.ToMinutes(min01), (int)RangeMath.IdleMinMinutes, (int)RangeMath.IdleMaxMinutes - 1);
            MaxMinutes = Mathf.Clamp(RangeMath.ToMinutes(max01), MinMinutes + 1, (int)RangeMath.IdleMaxMinutes);
        }

        /// <summary>최대 슬라이더 조작 — MinMinutes+1 아래로 내려가지 않게 자른다.</summary>
        public void SetMaxFrom01(float t)
            => MaxMinutes = Mathf.Clamp(RangeMath.ToMinutes(t), MinMinutes + 1, (int)RangeMath.IdleMaxMinutes);

        /// <summary>최소 슬라이더 조작 — MaxMinutes-1 위로 올라가지 않게 자른다.</summary>
        public void SetMinFrom01(float t)
            => MinMinutes = Mathf.Clamp(RangeMath.ToMinutes(t), (int)RangeMath.IdleMinMinutes, MaxMinutes - 1);

        /// <summary>고정 간격 슬라이더 값 → 분(제약 없음).</summary>
        public static int FixedMinutesFrom01(float t) => RangeMath.ToMinutes(t);

        /// <summary>슬라이더 옆 값 라벨 — 단위를 붙인다("10분"). 단위 없는 숫자는 초로 읽혔다(C4).</summary>
        public static string Label(int minutes) => Loc.F("{0}분", minutes);
    }
}
