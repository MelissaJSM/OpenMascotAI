using System;
using System.Collections.Generic;
using Live2D.Cubism.Framework.MotionFade;
using UnityEngine;

namespace OpenMascotAI.Characters.Motion
{
    /// <summary>MotionPlayer가 값을 읽고 쓰는 대상. 미지 ID는 TryGet=false → 건너뜀.</summary>
    public interface IMotionTarget
    {
        bool TryGetParameter(string id, out float value);
        void SetParameter(string id, float value);
        bool TryGetPartOpacity(string id, out float value);
        void SetPartOpacity(string id, float value);
        float ModelOpacity { get; set; }
    }

    /// <summary>SDK CubismMotionPriority와 동일 값(None 0 / Idle 1 / Normal 2 / Force 3).</summary>
    public enum MotionPriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

    /// <summary>
    /// SDK CubismMotionLayer(큐·EndTime·우선순위) + CubismFadeController.UpdateFade(가중 블렌딩)를
    /// Playables 없이 재현한 순수 상태 기계(스펙 §5.2). 시각(now)은 호출자가 주입 — 단위 테스트 가능.
    /// </summary>
    public sealed class MotionPlayer
    {
        public sealed class Playing
        {
            public MotionClipData Clip;
            public float StartTime;
            public float EndTime;   // <0 = 무한(루프)
            public float Speed = 1f;
            public bool Loop;
        }

        readonly List<Playing> _queue = new List<Playing>();
        bool _finished;

        /// <summary>FadeOutAll이 예약한 "클립 끝값으로 복귀" 항목. 시작값은 첫 Update에서 대상의 현재값으로 잡는다.</summary>
        sealed class ReturnEntry { public MotionCurveKind Kind; public string Id; public float Start; public float End; }
        List<ReturnEntry> _return;
        float _returnStart, _returnDuration;
        bool _returnStartCaptured;

        public IReadOnlyList<Playing> Queue => _queue;
        public int CurrentPriority { get; private set; }
        public bool IsPlaying => _queue.Count > 0 && !_finished;
        public event Action<MotionClipData> MotionEnded;

        public bool Play(MotionClipData clip, MotionPriority priority, bool loop, float speed, float now)
        {
            if (clip == null) return false;
            int p = (int)priority;
            // SDK CubismMotionController.PlayAnimation: 현재 우선순위 이하이면 거부, Force는 항상 통과
            if (CurrentPriority >= p && priority != MotionPriority.Force) return false;
            if (speed <= 0f) speed = 1f;

            if (_queue.Count > 0)
            {
                // SDK CubismMotionLayer.PlayAnimation: 직전 항목의 종료를 페이드아웃 길이만큼으로 당긴다
                var prev = _queue[_queue.Count - 1];
                float newEnd = now + prev.Clip.FadeOutTime;
                if (prev.EndTime < 0f || newEnd < prev.EndTime) prev.EndTime = newEnd;
                if (prev.Loop && prev.Clip.Length > 0f && prev.Speed > 0f)
                {
                    // 커브 시각은 elapsed×Speed다 → 실시간 1주기는 Length/Speed. 이 보폭으로 현재 주기까지 당긴다.
                    float cycle = prev.Clip.Length / prev.Speed;
                    while (prev.StartTime + cycle < now) prev.StartTime += cycle;
                }
            }

            _queue.Add(new Playing
            {
                Clip = clip, StartTime = now, Speed = speed, Loop = loop,
                EndTime = loop ? -1f : now + clip.Length / speed,
            });
            CurrentPriority = p;
            _finished = false;
            _return = null;   // 복귀 도중 새 모션 → 새 클립의 페이드인이 현재값(복귀 중간값)에서 이어받는다
            return true;
        }

        /// <summary>
        /// SDK StopAllAnimation과 동일 — 즉시 정지, 페이드 없음, 값은 그대로 남는다.
        /// 언바인드·캐릭터 교체처럼 모델이 곧 사라지는 경우 전용. 화면에 남는 캐릭터를 멈출 땐 <see cref="FadeOutAll"/>을 쓴다 —
        /// 이걸 쓰면 그 순간의 파라미터(입 벌림·눈 감김)가 ParameterStore 기준선에 남아 다음 모션까지 굳는다(2026-09-10 설정창 실측).
        /// </summary>
        public void StopAll()
        {
            _queue.Clear();
            CurrentPriority = 0;
            _finished = false;
            _return = null;
        }

        /// <summary>
        /// 부드러운 정지 — 큐를 비우고, 재생 중이던 클립들의 커브를 "현재값 → 클립 끝값"으로 최신 클립의 FadeOutTime 동안 EasingSine 복귀시킨다.
        /// 끝값을 목표로 삼는 이유: 모션이 정상 종료됐을 때 유지되는 프레임이 바로 끝값이라(비루프 = 마지막 프레임 유지) 결과가 "끝까지 재생한 뒤"와 같다.
        /// 같은 ID는 나중 클립(최신)이 이긴다. 우선순위는 0으로 내려 이후 Idle 재생도 받는다. 시작값은 다음 Update에서 대상의 현재값으로 잡는다.
        /// </summary>
        public void FadeOutAll(float now)
        {
            if (_queue.Count == 0) { _return = null; CurrentPriority = 0; _finished = false; return; }
            var byId = new Dictionary<(MotionCurveKind, string), ReturnEntry>();
            var order = new List<ReturnEntry>();
            foreach (var e in _queue)
            {
                var c = e.Clip;
                for (int i = 0; i < c.CurveCount; i++)
                {
                    if (c.Kinds[i] == MotionCurveKind.Ignored) continue;
                    float end = c.Curves[i].Evaluate(c.Length);
                    var key = (c.Kinds[i], c.Ids[i]);
                    if (byId.TryGetValue(key, out var existing)) existing.End = end;
                    else { var r = new ReturnEntry { Kind = c.Kinds[i], Id = c.Ids[i], End = end }; byId[key] = r; order.Add(r); }
                }
            }
            _returnDuration = _queue[_queue.Count - 1].Clip.FadeOutTime;
            _returnStart = now;
            _returnStartCaptured = false;
            _return = order;
            _queue.Clear();
            CurrentPriority = 0;
            _finished = false;
        }

        /// <summary>FadeOutAll 복귀 1프레임. 복귀가 끝나면 끝값을 쓰고 상태를 비운다.</summary>
        void UpdateReturn(float now, IMotionTarget target)
        {
            if (!_returnStartCaptured)
            {
                foreach (var r in _return) r.Start = Read(target, r.Kind, r.Id, out var cur) ? cur : r.End;
                _returnStartCaptured = true;
            }
            float w = _returnDuration <= 0f ? 1f : CubismFadeMath.GetEasingSine((now - _returnStart) / _returnDuration);
            bool done = w >= 1f;
            foreach (var r in _return) Write(target, r.Kind, r.Id, done ? r.End : r.Start + (r.End - r.Start) * w);
            if (done) _return = null;
        }

        /// <summary>
        /// 매 프레임 호출. target이 null이면 아무것도 하지 않고 즉시 반환한다(종료 판정·우선순위 리셋도 하지 않음) —
        /// 그러므로 드라이버는 언바인드/캐릭터 교체 시 반드시 <see cref="StopAll"/>을 호출해야 한다(스펙 §6.3).
        /// </summary>
        public void Update(float now, IMotionTarget target)
        {
            if (target == null) return;
            if (_return != null) { UpdateReturn(now, target); return; }   // FadeOutAll 복귀 중(큐는 비어 있다 — Play가 복귀를 취소한다)
            if (_queue.Count == 0) return;
            var latest = _queue[_queue.Count - 1];
            float latestElapsed = now - latest.StartTime;
            bool fading = _queue.Count > 1 && IsFadingIn(latest, latestElapsed);

            if (!fading)
            {
                // SDK CubismFadeController: 비페이드 시 종료된 이전 항목 제거 → Animator(여기선 원값 기록)가 최신만 구동
                for (int j = _queue.Count - 2; j >= 0; j--)
                    if (now > _queue[j].EndTime) _queue.RemoveAt(j);
                WriteRaw(latest, latestElapsed, target);
                if (!latest.Loop && !_finished && now > latest.EndTime)
                {
                    _finished = true;
                    CurrentPriority = 0;                 // SDK OnAnimationEnd: 우선순위 리셋
                    MotionEnded?.Invoke(latest.Clip);
                }
                return;
            }

            // 페이드: 큐 순서대로 가중 블렌딩(SDK UpdateFade와 동일 수식)
            for (int i = 0; i < _queue.Count; i++)
            {
                var e = _queue[i];
                float elapsed = now - e.StartTime;
                float fadeIn = e.Clip.FadeInTime <= 0f ? 1f : CubismFadeMath.GetEasingSine(elapsed / e.Clip.FadeInTime);
                float fadeOut = (e.EndTime < 0f || e.Clip.FadeOutTime <= 0f) ? 1f
                    : CubismFadeMath.GetEasingSine((e.EndTime - now) / e.Clip.FadeOutTime);
                // SDK가 커브별 페이드아웃에 넘기는 값. 루프 항목(EndTime<0)은 SDK가 매 프레임 EndTime을 다시 찍어
                // 사실상 가중치 1을 받는다 — 여기서 음수를 넘기면 EasingSine이 0이 되어 페이드인 중 기여가 사라진다.
                float endTime = e.EndTime < 0f ? float.MaxValue : e.EndTime - elapsed;
                WriteBlended(e, elapsed, endTime, fadeIn, fadeOut, fadeIn * fadeOut, target);
            }
        }

        static bool IsFadingIn(Playing latest, float elapsed)
        {
            if (elapsed <= latest.Clip.FadeInTime) return true;
            var f = latest.Clip.FadeIns;
            for (int i = 0; i < f.Length; i++) if (f[i] >= 0f && elapsed <= f[i]) return true;
            return false;
        }

        static float CurveTime(Playing e, float elapsed)
        {
            float t = elapsed * e.Speed;
            if (e.Loop && e.Clip.Length > 0f) t %= e.Clip.Length;
            return t;   // 비루프는 AnimationCurve가 끝값을 clamp — 마지막 프레임 유지
        }

        static void WriteRaw(Playing e, float elapsed, IMotionTarget target)
        {
            float t = CurveTime(e, elapsed);
            var c = e.Clip;
            for (int i = 0; i < c.CurveCount; i++)
            {
                if (c.Kinds[i] == MotionCurveKind.Ignored) continue;
                float v = c.Curves[i].Evaluate(t);
                Write(target, c.Kinds[i], c.Ids[i], v);
            }
        }

        static void WriteBlended(Playing e, float elapsed, float endTime, float fadeIn, float fadeOut, float motionWeight, IMotionTarget target)
        {
            float t = CurveTime(e, elapsed);
            var c = e.Clip;
            for (int i = 0; i < c.CurveCount; i++)
            {
                if (c.Kinds[i] == MotionCurveKind.Ignored) continue;
                if (!Read(target, c.Kinds[i], c.Ids[i], out float current)) continue;
                float value = Evaluate(c.Curves[i], t, elapsed, endTime, fadeIn, fadeOut, c.FadeIns[i], c.FadeOuts[i], motionWeight, current);
                Write(target, c.Kinds[i], c.Ids[i], value);
            }
        }

        /// <summary>SDK CubismFadeController.Evaluate 이식(커브 시각만 t로 분리).</summary>
        static float Evaluate(AnimationCurve curve, float t, float elapsedTime, float endTime,
            float fadeInWeight, float fadeOutWeight, float parameterFadeInTime, float parameterFadeOutTime,
            float motionWeight, float currentValue)
        {
            if (curve.length <= 0) return currentValue;
            if (parameterFadeInTime < 0f && parameterFadeOutTime < 0f)
                return currentValue + (curve.Evaluate(t) - currentValue) * motionWeight;
            float fin = parameterFadeInTime < 0f ? fadeInWeight
                : (parameterFadeInTime < float.Epsilon ? 1f : CubismFadeMath.GetEasingSine(elapsedTime / parameterFadeInTime));
            float fout = parameterFadeOutTime < 0f ? fadeOutWeight
                : (parameterFadeOutTime < float.Epsilon ? 1f : CubismFadeMath.GetEasingSine(endTime / parameterFadeOutTime));
            return currentValue + (curve.Evaluate(t) - currentValue) * (fin * fout);
        }

        static bool Read(IMotionTarget target, MotionCurveKind kind, string id, out float value)
        {
            switch (kind)
            {
                case MotionCurveKind.Parameter: return target.TryGetParameter(id, out value);
                case MotionCurveKind.PartOpacity: return target.TryGetPartOpacity(id, out value);
                case MotionCurveKind.ModelOpacity: value = target.ModelOpacity; return true;
                default: value = 0f; return false;
            }
        }

        static void Write(IMotionTarget target, MotionCurveKind kind, string id, float value)
        {
            switch (kind)
            {
                case MotionCurveKind.Parameter: if (target.TryGetParameter(id, out _)) target.SetParameter(id, value); break;
                case MotionCurveKind.PartOpacity: if (target.TryGetPartOpacity(id, out _)) target.SetPartOpacity(id, value); break;
                case MotionCurveKind.ModelOpacity: target.ModelOpacity = value; break;
            }
        }
    }
}
