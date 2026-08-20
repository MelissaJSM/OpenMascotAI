using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 머리·목 절차적 조준(스펙 §4.4, Live2D ParamAngleX/Y 대응). 입력은 "머리 위치 기준·모델 정면 +Z" 로컬 좌표.
    /// 요 ±30°·피치 ±20°(위 = 양수), 댐핑 0.15/프레임(60fps 기준·dt 정규화). 끄덕(터치 폴백): 0.4s 동안 -12°·sin.
    /// </summary>
    public sealed class HeadAim
    {
        public const float MaxYaw = 30f, MaxPitch = 20f, Damping = 0.15f, NodSeconds = 0.4f, NodDepthDeg = -12f;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float NodPitch { get; private set; }
        bool _enabled = true; float _nodT = -1f;

        public void SetEnabled(bool on) => _enabled = on;
        public void TriggerNod() => _nodT = 0f;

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
