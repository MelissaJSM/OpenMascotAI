// ──────────────────────────────────────────────────────────────────────────────
// Characters/ProceduralTouchReaction.cs
// 민감 부위 터치에 매핑된 클립이 없을 때 쓰는 절차 반응 — 단계(0 창피/1 가림/2 화냄)별 몸·머리 비틀림 감쇠 진동, 도리도리, 눈썹·입꼬리, 홍조를
// 정규화 단위로 샘플링하는 순수 함수. CubismMotionDriver가 Start/Sample로 돌리고 역할 맵으로 실제 파라미터에 환산한다.
// EN: Procedural touch reaction used when no mapped clip exists — per stage (embarrassed / cover / angry) samples
//     damped body/head twist, head shake, brow/mouth and blush envelopes in normalized units. Driven by
//     CubismMotionDriver, which maps the offsets onto real parameters via the role map. Pure, time injected.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// Live2D 절차 터치 반응(스펙 2026-08-28 §6, 2026-09-09 §6 강화): 매핑된 그룹 클립이 없을 때의 폴백.
    /// 정규화 단위(−1..+1, 홍조 0..1)로 채널을 샘플링하는 순수 함수 — 실제 파라미터 범위 환산은 소비자(CubismMotionDriver)가
    /// 역할 맵으로 한다. 몸/머리 비틀림 감쇠 진동 + 도리도리(머리 X) + 눈썹·입꼬리 + 홍조 엔벨로프.
    /// </summary>
    public sealed class ProceduralTouchReaction
    {
        public const float Duration = 1.8f;      // 초 — 채널 공통 수명
        const float TwistFreq = 3.2f;            // Hz — 움찔거림 주기
        const float BodyXWeight = 0.35f, BodyZWeight = 0.2f, HeadZWeight = 0.25f;   // 비틀림 진동의 채널별 정규화 배분
        const float HeadXTwistCoupling = 0.1f;   // 머리 X는 도리도리가 주역 — 2단계 최대 0.9 + 0.08 < 정규화 상한 1
        const float ShakeStart = 0.15f;          // 초 — 도리도리 시작
        const float CheekRise = 0.15f;           // 초 — 홍조 도달
        const float CheekFall = 0.4f;            // 초 — 끝나기 전 소거 구간
        const float FaceRise = 0.2f, FaceFall = 0.4f;

        /// <summary>한 시점의 채널 샘플 — 소비자가 역할 맵으로 실제 파라미터 범위에 환산한다. 비활성이면 default(전부 0, CheekActive=false).</summary>
        public readonly struct Offsets
        {
            /// <summary>몸 X/Z·머리 X/Z: 덧셈용 정규화 오프셋(−1..+1). Brow(눈썹 모양·각도)·Mouth(입꼬리)도 덧셈. Cheek은 덮어쓰기(0..1), CheekActive=false면 쓰지 않는다.</summary>
            public readonly float BodyX, BodyZ, HeadX, HeadZ, Brow, Mouth, Cheek;
            /// <summary>홍조 채널을 이번 샘플에 적용해야 하는가(0·1단계만 true). false면 Cheek 값을 무시하고 홍조 파라미터를 건드리지 않는다.</summary>
            public readonly bool CheekActive;
            /// <summary>샘플 값 묶음 생성.</summary>
            public Offsets(float bodyX, float bodyZ, float headX, float headZ, float brow, float mouth, float cheek, bool cheekActive)
            { BodyX = bodyX; BodyZ = bodyZ; HeadX = headX; HeadZ = headZ; Brow = brow; Mouth = mouth; Cheek = cheek; CheekActive = cheekActive; }
        }

        /// <summary>반응 시작 시각(호출자 시계). NegativeInfinity = 정지 상태.</summary>
        float _start = float.NegativeInfinity;
        /// <summary>현재 반응 단계 0..2(TouchEscalation이 정한 값).</summary>
        int _stage;

        /// <summary>단계(0..2로 클램프)와 시작 시각을 잡고 반응을 시작한다. 진행 중이면 처음부터 다시.</summary>
        public void Start(int stage, float now) { _stage = stage < 0 ? 0 : stage > 2 ? 2 : stage; _start = now; }
        /// <summary>즉시 정지 — 이후 Sample은 default를 돌려준다.</summary>
        public void Stop() => _start = float.NegativeInfinity;
        /// <summary>now가 시작 후 Duration 안인가.</summary>
        public bool IsActive(float now) => now - _start >= 0f && now - _start <= Duration;

        /// <summary>now 시점의 채널 값을 계산한다(순수, 상태 변경 없음). 수명 밖이면 default.</summary>
        public Offsets Sample(float now)
        {
            float t = now - _start;
            if (t < 0f || t > Duration) return default;

            // 비틀림: 감쇠 진동(정규화 진폭 — 몸 0.35/머리 Z 0.25 기준, 단계별 배율)
            float amp = _stage == 0 ? 0.8f : _stage == 1 ? 1.0f : 1.4f;
            float osc = amp * (float)(Math.Exp(-3.0 * t / Duration) * Math.Sin(2.0 * Math.PI * TwistFreq * t));
            if (_stage == 2) osc = -osc;   // 화난 몸짓은 반대 방향으로 홱(2026-08-28 결정 유지)

            // 도리도리: ShakeStart부터 cycles회 순수 사인(부호 변화 = 2×cycles−1), 그 뒤 0
            int cycles = _stage == 0 ? 2 : _stage == 1 ? 3 : 4;
            float freq = _stage == 2 ? 4.5f : 3.5f;
            float shakeAmp = _stage == 0 ? 0.4f : _stage == 1 ? 0.6f : 0.9f;
            float ts = t - ShakeStart;
            float shake = ts >= 0f && ts <= cycles / freq ? shakeAmp * (float)Math.Sin(2.0 * Math.PI * freq * ts) : 0f;

            // 얼굴: 눈썹(0·1단계 곤란 +, 2단계 화남 −)·입꼬리(−), 부드러운 엔벨로프
            float faceEnv = (t < FaceRise ? t / FaceRise : 1f) * (t > Duration - FaceFall ? (Duration - t) / FaceFall : 1f);
            float brow = (_stage == 2 ? -0.8f : 0.4f) * faceEnv;
            float mouth = (_stage == 0 ? -0.3f : _stage == 1 ? -0.5f : -0.9f) * faceEnv;

            // 홍조: 0·1단계만
            bool cheekActive = _stage < 2;
            float rise = t < CheekRise ? t / CheekRise : 1f;
            float fall = t > Duration - CheekFall ? (Duration - t) / CheekFall : 1f;
            float cheek = cheekActive ? rise * fall : 0f;

            return new Offsets(BodyXWeight * osc, BodyZWeight * osc, shake + HeadXTwistCoupling * osc, HeadZWeight * osc,
                               brow, mouth, cheek, cheekActive);
        }
    }
}
