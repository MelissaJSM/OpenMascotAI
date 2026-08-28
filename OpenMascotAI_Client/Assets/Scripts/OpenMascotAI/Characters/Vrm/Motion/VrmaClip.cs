using System;
using System.IO;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm.Motion
{
    /// <summary>
    /// .vrma 1개 = UniVRM VrmAnimationImporter로 만든 숨은 Humanoid 인스턴스(legacy Animation) — 시각 t로 샘플링하면
    /// Pose(INormalizedPoseProvider)/TPose(ITPoseProvider)가 그 프레임의 정규화 포즈를 돌려준다(UniVRM ITimeControl 방식).
    /// 페이드는 VRMA에 메타가 없어 기본 0.5s.
    /// </summary>
    public sealed class VrmaClip : IVrmMotionClip, IDisposable
    {
        public const float DefaultFadeSeconds = 0.5f;
        public string Name { get; private set; } = "";
        public float Length { get; private set; }
        public float FadeInTime => DefaultFadeSeconds;
        public float FadeOutTime => DefaultFadeSeconds;
        public INormalizedPoseProvider Pose { get; private set; }
        public ITPoseProvider TPose { get; private set; }
        /// <summary>클립 전 구간의 골반 X 오프셋 평균(클립 좌표, m). 외부 저작 클립이 옆으로 치우쳐
        /// 있으면(사용자 캐릭터의 idle_loop류 — 2026-08-28 제보) 캐릭터가 통째로 밀리므로,
        /// 드라이버가 이 값을 빼서 수평 재센터링한다. 앱 동봉 클립은 평균 상한 계약(±1cm) 덕에 ~0.</summary>
        public float HipsXBias { get; private set; }

        RuntimeGltfInstance _instance;
        Animation _animation;
        AnimationState _state;

        /// <summary>동기 로드(ImmediateCaller). 인스턴스는 holder 아래 비활성 표시(BoxMan 숨김)로 둔다. 실패 시 null + error.</summary>
        public static VrmaClip LoadSync(string path, Transform holder, out string error)
        {
            error = "";
            try
            {
                using var data = new AutoGltfFileParser(path).Parse();
                var vrmaData = new VrmAnimationData(data);
                using var loader = new VrmAnimationImporter(vrmaData);
                var task = loader.LoadAsync(new ImmediateCaller());
                if (!task.IsCompleted) { error = "VRMA 로드가 동기 완료되지 않음: " + Path.GetFileName(path); return null; }
                if (task.IsFaulted) { error = "VRMA 로드 실패(" + Path.GetFileName(path) + "): " + (task.Exception != null ? task.Exception.GetBaseException().Message : "알 수 없는 오류"); return null; }
                var instance = task.Result;
                var anim = instance.GetComponent<Vrm10AnimationInstance>();
                var animation = instance.GetComponent<Animation>();
                if (anim == null || animation == null || anim.ControlRig.Item1 == null) { instance.Dispose(); error = "VRMA에 Humanoid/Animation 없음: " + Path.GetFileName(path); return null; }
                AnimationState state = null;
                foreach (AnimationState s in animation) { state = s; break; }
                if (state == null || state.clip == null) { instance.Dispose(); error = "VRMA에 클립 없음: " + Path.GetFileName(path); return null; }
                anim.ShowBoxMan(false);
                if (holder != null) instance.transform.SetParent(holder, false);
                instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity;
                state.speed = 0f; state.enabled = true; state.wrapMode = WrapMode.ClampForever;
                animation.Play(state.name);
                var clip = new VrmaClip
                {
                    Name = Path.GetFileName(path), Length = state.length,
                    Pose = anim.ControlRig.Item1, TPose = anim.ControlRig.Item2,
                    _instance = instance, _animation = animation, _state = state,
                };
                clip.MeasureHipsXBias();
                clip.Sample(0f);
                return clip;
            }
            catch (Exception e) { error = "VRMA 로드 실패(" + Path.GetFileName(path) + "): " + e.Message; return null; }
        }

        /// <summary>클립 전 구간을 샘플링해 골반 X 오프셋 평균(HipsXBias)을 잰다 — LoadSync에서 1회.</summary>
        void MeasureHipsXBias()
        {
            var tpose = TPose.GetWorldTransform(HumanBodyBones.Hips);
            if (!tpose.HasValue || Length <= 0f) { HipsXBias = 0f; return; }
            const int samples = 30;
            float sum = 0f;
            for (int i = 0; i <= samples; i++)
            {
                Sample(Length * i / samples);
                sum += Pose.GetRawHipsPosition().x - tpose.Value.Translation.x;
            }
            HipsXBias = sum / (samples + 1);
        }

        /// <summary>클립 시각 t(초)의 포즈를 인스턴스에 적용(이후 Pose/TPose가 그 프레임 값을 돌려준다).</summary>
        public void Sample(float t)
        {
            if (_state == null) return;
            _state.time = Mathf.Clamp(t, 0f, Length);
            _animation.Sample();
        }

        public void Dispose()
        {
            if (_instance != null) { _instance.Dispose(); _instance = null; }
            _animation = null; _state = null; Pose = null; TPose = null;
        }
    }
}
