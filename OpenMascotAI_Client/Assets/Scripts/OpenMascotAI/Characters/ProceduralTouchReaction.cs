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
        const float BodyXAmp = 8f, BodyZAmp = 4f, AngleXAmp = 10f, AngleZAmp = 6f;   // 도 — 채널별 진동 배율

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
            float bias = 0f;
            if (_stage == 2)
            {
                // 화난 몸짓: 반대 방향으로 홱 — 진동 위상을 뒤집고 그 위에 고정 바이어스(빠르게 소멸)를 얹는다.
                // 위상 반전으로 진동과 바이어스가 같은(음수) 방향에서 시작해 상쇄되지 않는다(계획 원안의 상쇄 버그 수정).
                osc = -osc;
                bias = -15f * (float)Math.Exp(-4.0 * t / Duration);
            }
            float cheekLevel = _stage == 2 ? 0.3f : 1f;   // 화날 땐 홍조보단 몸짓
            float rise = t < CheekRise ? t / CheekRise : 1f;
            float fall = t > Duration - CheekFall ? (Duration - t) / CheekFall : 1f;
            return new Offsets(BodyXAmp * osc, BodyZAmp * osc, AngleXAmp * osc + bias, AngleZAmp * osc, cheekLevel * rise * fall);
        }
    }
}
