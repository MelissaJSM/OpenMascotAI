using System;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// Live2D 절차 터치 반응(스펙 2026-08-28 §6): 매핑된 그룹 모션이 없을 때의 폴백.
    /// 몸/머리 비틀기 감쇠 진동 + 홍조(ParamCheek) 엔벨로프를 시각 함수로 샘플링한다 — 순수·테스트 가능.
    /// 소비자(CubismMotionDriver)가 매 프레임 Sample을 현재 파라미터 값에 더한다.
    /// </summary>
    public sealed class ProceduralTouchReaction
    {
        public const float Duration = 1.4f;      // 초 — 진동·홍조 공통 수명
        const float Freq = 3.2f;                 // Hz — 움찔거림 주기
        const float CheekRise = 0.15f;           // 초 — 홍조 도달
        const float CheekFall = 0.4f;            // 초 — 끝나기 전 소거 구간

        public readonly struct Offsets
        {
            public readonly float BodyX, BodyZ, AngleX, AngleZ, Cheek;
            public Offsets(float bodyX, float bodyZ, float angleX, float angleZ, float cheek)
            { BodyX = bodyX; BodyZ = bodyZ; AngleX = angleX; AngleZ = angleZ; Cheek = cheek; }
        }

        float _start = float.NegativeInfinity;
        int _stage;

        public void Start(int stage, float now) { _stage = stage < 0 ? 0 : stage > 2 ? 2 : stage; _start = now; }
        public void Stop() => _start = float.NegativeInfinity;
        public bool IsActive(float now) => now - _start >= 0f && now - _start <= Duration;

        public Offsets Sample(float now)
        {
            float t = now - _start;
            if (t < 0f || t > Duration) return default;
            float amp = _stage == 0 ? 0.8f : _stage == 1 ? 1.0f : 1.5f;
            float osc = amp * (float)(Math.Exp(-3.0 * t / Duration) * Math.Sin(2.0 * Math.PI * Freq * t));
            // 2단계: 홱 돌아서는 바이어스(빠르게 소멸) — 화난 몸짓. 진동과 반대 부호로 두면 상쇄돼 진폭이 죽어버리므로
            // 진동과 같은 부호로 보태 첫 움찔을 더 크게 만든다(2단계 = 더 격렬한 반응이라는 의도 그대로 보장).
            float bias = _stage == 2 ? 15f * Math.Sign(osc) * (float)Math.Exp(-4.0 * t / Duration) : 0f;
            float cheekLevel = _stage == 2 ? 0.3f : 1f;   // 화날 땐 홍조보단 몸짓
            float rise = t < CheekRise ? t / CheekRise : 1f;
            float fall = t > Duration - CheekFall ? (Duration - t) / CheekFall : 1f;
            return new Offsets(8f * osc, 4f * osc, 10f * osc + bias, 6f * osc, cheekLevel * rise * (fall < 0f ? 0f : fall));
        }
    }
}
