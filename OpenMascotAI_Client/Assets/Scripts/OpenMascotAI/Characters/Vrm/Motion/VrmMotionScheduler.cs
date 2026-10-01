// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/Motion/VrmMotionScheduler.cs
// VRM 모션 큐·우선순위·페이드 상태 기계(순수, UnityEngine 무의존). IVrmMotionClip·VrmMotionPriority·VrmMotionLayer 계약도 여기.
// VrmDriver가 소유해 PlayMotion→Play, 매 LateUpdate→Update(now)로 레이어 목록을 받아 포즈를 블렌딩한다. EditMode 테스트 대상.
// EN: Pure motion queue/priority/fade state machine for VRM (mirrors the Live2D MotionPlayer semantics) plus the clip/layer contracts.
//     Owned by VrmDriver: Play enqueues, Update(now) returns the layers to blend this frame. No UnityEngine dependency.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Characters.Vrm.Motion
{
    /// <summary>스케줄러가 아는 클립 최소 정보. VrmaClip이 구현.</summary>
    public interface IVrmMotionClip
    {
        /// <summary>파일명(진단·단계 토큰 파싱용).</summary>
        string Name { get; }
        /// <summary>길이(초).</summary>
        float Length { get; }
        /// <summary>페이드인 길이(초).</summary>
        float FadeInTime { get; }
        /// <summary>페이드아웃 길이(초).</summary>
        float FadeOutTime { get; }
    }

    /// <summary>Live2D MotionPriority와 동일 값(None 0 / Idle 1 / Normal 2 / Force 3).</summary>
    public enum VrmMotionPriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

    /// <summary>한 프레임에 적용할 레이어: 클립을 Time에서 샘플링해 Weight로 순차 블렌딩(현재 + (샘플-현재)×Weight).
    /// Mirror = 좌우 반전 재생(왼쪽 기준으로 저작된 터치 클립을 오른쪽 접촉에 쓸 때 — VrmBoneMirror).</summary>
    public readonly struct VrmMotionLayer
    {
        /// <summary>클립, 샘플링 시각(클립 시간, 초), 블렌드 가중치(0..1), 좌우 반전 여부.</summary>
        public readonly IVrmMotionClip Clip; public readonly float Time; public readonly float Weight; public readonly bool Mirror;
        /// <summary>네 값을 그대로 담는 생성자.</summary>
        public VrmMotionLayer(IVrmMotionClip clip, float time, float weight, bool mirror = false) { Clip = clip; Time = time; Weight = weight; Mirror = mirror; }
    }

    /// <summary>
    /// Live2D MotionPlayer(스펙 2026-08-15 §5.2)의 큐·우선순위·페이드 의미론을 VRM용으로 재현한 순수 상태 기계(스펙 2026-08-17 §4.6).
    /// 값 쓰기 대신 "레이어 목록"을 돌려주고 포즈 블렌딩은 VrmDriver가 한다. 시각(now)은 호출자 주입.
    /// 규약: 단일 모션은 가중치 1(원값), 최신 모션이 페이드인 중이고 큐가 2개 이상일 때만 가중 블렌딩(fadeIn×fadeOut, EasingSine).
    /// 비루프 모션은 마지막 FadeOutTime 동안 EasingSine((EndTime-now)/FadeOutTime)으로 안식 자세에 페이드아웃하고 EndTime을 지나면 큐에서 빠진다(단일 모션도) —
    /// Live2D와 달리 VRM은 매 프레임 안식 자세를 다시 쓰고 레이어를 얹으므로 "끝값 유지"가 아니라 "안식 자세 복귀"가 맞다(2026-08-18). 루프 모션은 페이드 없음.
    /// </summary>
    public sealed class VrmMotionScheduler
    {
        /// <summary>큐 항목 1개 — 재생 중인 모션의 시각·속도·루프·크기·반전 상태.</summary>
        public sealed class Playing
        {
            /// <summary>재생 중인 클립.</summary>
            public IVrmMotionClip Clip;
            /// <summary>재생 시작 시각(호출자 시계, 초). 루프는 주기마다 앞으로 당겨진다.</summary>
            public float StartTime;
            /// <summary>큐에서 빠지는 시각. 뒤에 모션이 들어오면 now+FadeOut으로 당겨진다.</summary>
            public float EndTime;   // <0 = 무한(루프)
            /// <summary>재생 속도 배율(>0).</summary>
            public float Speed = 1f;
            /// <summary>루프 여부. 루프는 페이드아웃 없이 다음 모션이 밀어낼 때까지 돈다.</summary>
            public bool Loop;
            /// <summary>0..1. 레이어 가중치에 곱해 "같은 모션을 조금 작게" 재생한다(반복감 완화 — 스펙 §6).</summary>
            public float Amplitude = 1f;
            /// <summary>좌우 반전 재생 여부(VrmDriver가 본·회전을 미러링한다).</summary>
            public bool Mirror;
        }

        readonly List<Playing> _queue = new List<Playing>();
        readonly List<VrmMotionLayer> _layers = new List<VrmMotionLayer>();
        bool _finished;   // 최신 비루프 모션의 EndTime 통과 이벤트(MotionEnded·CurrentPriority=0) 1회 보장용

        /// <summary>현재 큐(오래된 것부터, 마지막이 최신). 테스트·진단용 읽기 전용 뷰.</summary>
        public IReadOnlyList<Playing> Queue => _queue;
        /// <summary>최신 모션의 우선순위(VrmMotionPriority 정수값). 같거나 낮은 우선순위의 Play는 Force가 아니면 거절된다. 비루프가 끝나면 0.</summary>
        public int CurrentPriority { get; private set; }
        /// <summary>무언가 재생 중인가.</summary>
        public bool IsPlaying => _queue.Count > 0;   // 끝난 항목은 큐에 남지 않으므로 큐 유무 = 재생 여부
        /// <summary>최신 비루프 모션이 EndTime을 지나 큐에서 빠질 때 1회. 밀려난(뒤에 모션이 들어온) 모션은 알리지 않는다. Update 안에서 동기 호출.</summary>
        public event Action<IVrmMotionClip> MotionEnded;

        /// <summary>모션을 큐 끝에 넣는다. 우선순위가 CurrentPriority 이하이고 Force가 아니면 거절(false).
        /// 직전 모션은 EndTime을 now+FadeOut으로 당겨 크로스페이드로 빠진다.</summary>
        /// <param name="now">호출자 시계(초). VrmDriver는 Time.time.</param>
        /// <param name="amplitude">0..1 — 레이어 가중치 배율(반복감 완화). 범위 밖은 잘라낸다.</param>
        /// <param name="mirror">좌우 반전 재생(오른쪽을 만졌을 때 왼쪽 기준 클립을 뒤집어 쓴다).</param>
        public bool Play(IVrmMotionClip clip, VrmMotionPriority priority, bool loop, float speed, float now, float amplitude = 1f, bool mirror = false)
        {
            if (clip == null) return false;
            int p = (int)priority;
            // UnityEngine 의존 없는 순수 상태 기계라 Mathf.Clamp01을 쓰지 않는다.
            amplitude = amplitude < 0f ? 0f : amplitude > 1f ? 1f : amplitude;
            if (CurrentPriority >= p && priority != VrmMotionPriority.Force) return false;
            if (speed <= 0f) speed = 1f;
            if (_queue.Count > 0)
            {
                var prev = _queue[_queue.Count - 1];
                float newEnd = now + prev.Clip.FadeOutTime;
                if (prev.EndTime < 0f || newEnd < prev.EndTime) prev.EndTime = newEnd;   // 루프거나 남은 시간이 fadeOut보다 길면 fadeOut 길이만큼만 남겨 당김(끝난 항목은 큐에 없으므로 되살릴 일 없음)
                if (prev.Loop && prev.Clip.Length > 0f && prev.Speed > 0f)
                {
                    // 루프의 StartTime을 현재 주기의 시작으로 당긴다 — 페이드 중 ClipTime이 큰 elapsed의 나머지를 구하지 않게.
                    float cycle = prev.Clip.Length / prev.Speed;
                    while (prev.StartTime + cycle < now) prev.StartTime += cycle;
                }
            }
            _queue.Add(new Playing { Clip = clip, StartTime = now, Speed = speed, Loop = loop, EndTime = loop ? -1f : now + clip.Length / speed, Amplitude = amplitude, Mirror = mirror });
            CurrentPriority = p;
            _finished = false;
            return true;
        }

        /// <summary>clip이 큐에 있는가(재생 중이거나 밀려나 페이드아웃 중) — 증분 모션 재빌드가 클립을 폐기하기 전에 정지 여부를 판정한다(P30).</summary>
        public bool IsQueued(IVrmMotionClip clip)
        {
            if (clip == null) return false;
            for (int i = 0; i < _queue.Count; i++)
                if (ReferenceEquals(_queue[i].Clip, clip)) return true;
            return false;
        }

        /// <summary>큐를 비우고 우선순위를 0으로. MotionEnded는 발화하지 않는다(즉시 안식 자세).</summary>
        public void StopAll() { _queue.Clear(); CurrentPriority = 0; _finished = false; }

        /// <summary>이번 프레임 레이어(재사용 리스트 — 호출자는 복사하지 말고 즉시 소비).</summary>
        public IReadOnlyList<VrmMotionLayer> Update(float now)
        {
            _layers.Clear();
            if (_queue.Count == 0) return _layers;
            var latest = _queue[_queue.Count - 1];
            float latestElapsed = now - latest.StartTime;
            // 두 갈래: 최신 모션이 페이드인 중이고 뒤에 밀려나는 모션이 있으면 전부 가중 블렌딩,
            // 아니면 최신 하나만(밀려난 것은 EndTime이 지났으니 정리) — Live2D MotionPlayer와 같은 규약.
            bool fading = _queue.Count > 1 && latestElapsed <= latest.Clip.FadeInTime;
            if (!fading)
            {
                for (int j = _queue.Count - 2; j >= 0; j--) if (now > _queue[j].EndTime) _queue.RemoveAt(j);
                if (!latest.Loop && now > latest.EndTime)
                {
                    // VRM: 끝난 비루프 모션은 유지하지 않고 큐에서 뺀다 → 레이어 0개 → 안식 자세(Live2D는 파라미터가 프레임 간 유지되지만 VRM은 매 프레임 안식 자세를 다시 쓴다).
                    if (!_finished) { _finished = true; CurrentPriority = 0; MotionEnded?.Invoke(latest.Clip); }
                    _queue.Remove(latest);
                    if (_queue.Count == 0) _finished = false;   // 빈 큐 = 재생 없음(IsPlaying false)
                    return _layers;
                }
                float w = 1f;
                if (!latest.Loop && latest.Clip.FadeOutTime > 0f)
                    w = EasingSine((latest.EndTime - now) / latest.Clip.FadeOutTime);   // 마지막 FadeOut 동안 안식 자세로 페이드아웃(단일 모션도)
                _layers.Add(new VrmMotionLayer(latest.Clip, ClipTime(latest, latestElapsed), w * latest.Amplitude, latest.Mirror));
                return _layers;
            }
            for (int i = 0; i < _queue.Count; i++)
            {
                var e = _queue[i];
                float elapsed = now - e.StartTime;
                float fadeIn = e.Clip.FadeInTime <= 0f ? 1f : EasingSine(elapsed / e.Clip.FadeInTime);
                float fadeOut = (e.EndTime < 0f || e.Clip.FadeOutTime <= 0f) ? 1f : EasingSine((e.EndTime - now) / e.Clip.FadeOutTime);
                _layers.Add(new VrmMotionLayer(e.Clip, ClipTime(e, elapsed), fadeIn * fadeOut * e.Amplitude, e.Mirror));
            }
            return _layers;
        }

        /// <summary>경과 시간 → 클립 시간(초): 속도 반영, 루프는 나머지, 비루프는 끝에서 클램프.</summary>
        static float ClipTime(Playing e, float elapsed)
        {
            float t = elapsed * e.Speed;
            if (e.Loop && e.Clip.Length > 0f) t %= e.Clip.Length;
            else if (t > e.Clip.Length) t = e.Clip.Length;   // 비루프: 끝 프레임에서 클램프(경계 오차 방지)
            return t < 0f ? 0f : t;
        }

        /// <summary>Cubism CubismFadeMath.GetEasingSine과 동일.</summary>
        public static float EasingSine(float v) => v < 0f ? 0f : v > 1f ? 1f : (float)(0.5 - 0.5 * Math.Cos(v * Math.PI));
    }
}
