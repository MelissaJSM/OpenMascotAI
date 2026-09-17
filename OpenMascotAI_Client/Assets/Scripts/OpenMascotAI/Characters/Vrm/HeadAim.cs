// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/HeadAim.cs
// VRM 머리·목 조준 각도 계산(순수). VrmDriver.ApplyHeadAim이 마우스 방향을 모델 로컬로 바꿔 매 프레임 Update에 넣고,
// Yaw/Pitch/NodPitch를 목·머리·가슴 본에 나눠 곱한다. 끄덕임(TriggerNod)은 모션이 없을 때의 터치 폴백.
// EN: Procedural head/neck aim for VRM (pure): damped yaw/pitch toward a head-local target plus a short nod.
//     Fed each frame by VrmDriver.ApplyHeadAim; the nod is the touch fallback when no motion clip exists.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 머리·목 절차적 조준(스펙 §4.4, Live2D ParamAngleX/Y 대응). 입력은 "머리 위치 기준·모델 정면 +Z" 로컬 좌표.
    /// 요 ±30°·피치 ±20°(위 = 양수), 댐핑 0.15/프레임(60fps 기준·dt 정규화). 끄덕(터치 폴백): 0.4s 동안 -12°·sin.
    /// </summary>
    public sealed class HeadAim
    {
        /// <summary>요/피치 한계(도), 프레임당 댐핑 비율(60fps 기준), 끄덕임 길이(초)·깊이(도, 음수 = 아래).</summary>
        public const float MaxYaw = 30f, MaxPitch = 20f, Damping = 0.15f, NodSeconds = 0.4f, NodDepthDeg = -12f;
        /// <summary>댐핑을 거친 현재 요(도). 양수 = 모델 오른쪽(+X).</summary>
        public float Yaw { get; private set; }
        /// <summary>댐핑을 거친 현재 피치(도). 양수 = 위.</summary>
        public float Pitch { get; private set; }
        /// <summary>끄덕임이 더하는 피치(도). 진행 중이 아니면 0.</summary>
        public float NodPitch { get; private set; }
        bool _enabled = true; float _nodT = -1f;   // _nodT: 끄덕임 경과 시간(초), -1 = 진행 중 아님

        /// <summary>조준 켜기/끄기. 꺼지면 목표가 정면(0,0)이 되어 댐핑으로 되돌아간다.</summary>
        public void SetEnabled(bool on) => _enabled = on;
        /// <summary>끄덕임을 처음부터 시작한다(진행 중이어도 재시작).</summary>
        public void TriggerNod() => _nodT = 0f;

        /// <summary>목표 방향으로 요·피치를 댐핑하고 끄덕임을 진행한다. 매 프레임 호출 전제.</summary>
        /// <param name="localTarget">머리 기준 로컬 타깃(모델이 +Z를 본다). zero면 정면.</param>
        public void Update(Vector3 localTarget, float dt)
        {
            float goalYaw = 0f, goalPitch = 0f;
            if (_enabled && localTarget.sqrMagnitude > 1e-6f)
            {
                float horiz = Mathf.Sqrt(localTarget.x * localTarget.x + localTarget.z * localTarget.z);
                goalYaw = Mathf.Clamp(Mathf.Atan2(localTarget.x, Mathf.Max(1e-4f, localTarget.z)) * Mathf.Rad2Deg, -MaxYaw, MaxYaw);
                goalPitch = Mathf.Clamp(Mathf.Atan2(localTarget.y, Mathf.Max(1e-4f, horiz)) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
            }
            // 프레임당 0.15 댐핑을 dt로 정규화 — 60fps에서 정확히 Damping, 프레임률이 달라도 같은 속도로 수렴한다.
            float k = 1f - Mathf.Pow(1f - Damping, Mathf.Max(0f, dt) * 60f);
            Yaw = Mathf.Lerp(Yaw, goalYaw, k);
            Pitch = Mathf.Lerp(Pitch, goalPitch, k);

            if (_nodT >= 0f)
            {
                _nodT += dt;
                if (_nodT >= NodSeconds) { _nodT = -1f; NodPitch = 0f; }
                else NodPitch = NodDepthDeg * Mathf.Sin(Mathf.PI * _nodT / NodSeconds);
            }
        }
    }
}
