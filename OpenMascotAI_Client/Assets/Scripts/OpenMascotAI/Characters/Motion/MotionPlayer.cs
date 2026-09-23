// ──────────────────────────────────────────────────────────────────────────────
// Characters/Motion/MotionPlayer.cs
// Live2D 모션 재생의 순수 상태 기계 — SDK의 CubismMotionLayer(큐·우선순위·EndTime)와 CubismFadeController(가중 블렌딩)를 Playables 없이
// 재현한다. 시각은 호출자가 주입하므로 EditMode 테스트가 가능하고, 값 읽기/쓰기는 IMotionTarget 뒤로 숨긴다.
// CubismMotionDriver가 매 프레임 Update를 부르고, EmotialController가 Play/FadeOutAll로 재생을 지시한다.
// EN: Pure motion playback state machine reproducing the SDK's motion layer (queue, priority, end times) and fade controller
//     (weighted blending) without Playables. Time is injected by the caller for testability; values go through IMotionTarget.
//     Driven per frame by CubismMotionDriver; EmotialController issues Play/FadeOutAll.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using Live2D.Cubism.Framework.MotionFade;
using UnityEngine;

namespace OpenMascotAI.Characters.Motion
{
    /// <summary>MotionPlayer가 값을 읽고 쓰는 대상. 미지 ID는 TryGet=false → 건너뜀.</summary>
    public interface IMotionTarget
    {
        /// <summary>파라미터 현재값. 미지 ID면 false.</summary>
        bool TryGetParameter(string id, out float value);
        /// <summary>파라미터 값 기록(미지 ID는 무시).</summary>
        void SetParameter(string id, float value);
        /// <summary>파츠 불투명도 현재값. 미지 ID면 false.</summary>
        bool TryGetPartOpacity(string id, out float value);
        /// <summary>파츠 불투명도 기록(미지 ID는 무시).</summary>
        void SetPartOpacity(string id, float value);
        /// <summary>모델 전체 불투명도(Model/Opacity 커브의 대상).</summary>
        float ModelOpacity { get; set; }
    }

    /// <summary>SDK CubismMotionPriority와 동일 값(None 0 / Idle 1 / Normal 2 / Force 3).</summary>
    public enum MotionPriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

    /// <summary>지금 파라미터에 값을 쓰고 있는 클립과 그 소유 강도(0..1). <see cref="MotionPlayer.CollectOwners"/>가 채우고,
    /// 물리 출력 양보(CubismMotionDriver.ApplyPhysicsOwnership, 스펙 2026-09-24 §3-2)가 읽는다.</summary>
    public readonly struct MotionOwner
    {
        /// <summary>값을 쓰고 있는 클립.</summary>
        public readonly MotionClipData Clip;
        /// <summary>소유 강도(0..1) — 페이드 가중치와 같이 움직인다.</summary>
        public readonly float Weight;
        /// <summary>클립·강도 쌍.</summary>
        public MotionOwner(MotionClipData clip, float weight) { Clip = clip; Weight = weight; }
    }

    /// <summary>
    /// SDK CubismMotionLayer(큐·EndTime·우선순위) + CubismFadeController.UpdateFade(가중 블렌딩)를
    /// Playables 없이 재현한 순수 상태 기계(스펙 §5.2). 시각(now)은 호출자가 주입 — 단위 테스트 가능.
    /// </summary>
    public sealed class MotionPlayer
    {
        /// <summary>큐 항목 하나 — 재생 중(또는 페이드아웃 중)인 클립과 그 시간 축.</summary>
        public sealed class Playing
        {
            /// <summary>재생 중인 클립.</summary>
            public MotionClipData Clip;
            /// <summary>재생 시작 시각(호출자 시계 기준). 루프 항목은 Play가 뒤 항목을 넣을 때 현재 주기로 당겨진다.</summary>
            public float StartTime;
            public float EndTime;   // <0 = 무한(루프)
            /// <summary>재생 속도 배율(커브 시각 = elapsed×Speed). 0 이하는 Play가 1로 고친다.</summary>
            public float Speed = 1f;
            /// <summary>루프 재생인가 — 커브 시각을 Length로 나눈 나머지로 돈다.</summary>
            public bool Loop;
            /// <summary>이 항목이 지금 커브 값으로 파라미터를 "얼마나 소유하는가"(0..1) — Update가 매 프레임 갱신, 값 기록 규칙에는 영향 없음.
            /// 비페이드 최신 항목 1 · 페이드 중 fadeIn×fadeOut · 비루프 종료 뒤 FadeOutTime 동안 1→0(끝값을 유지하는 동안 물리가 서서히 돌아온다) ·
            /// 값을 쓰지 않는 이전 항목 0. 물리 출력 양보(스펙 2026-09-24 §3-2)가 CollectOwners로 읽는다.</summary>
            public float Ownership;
            /// <summary>새 Play가 왔을 때 이미 끝나 끝값을 유지 중이던 항목(자연 종료). 페이드아웃이 아니라 종료 감쇠(HoldOwnership)를 그대로 이어 가고,
            /// 감쇠가 끝날 때까지 큐에 남는다 — 소유 강도가 한 프레임에 0으로 떨어져 물리가 튀지 않게(리뷰 2026-09-24 I-2).</summary>
            public bool Held;
        }

        /// <summary>재생 큐 — 마지막 항목이 "최신"(현재 구동 클립), 앞 항목들은 페이드아웃 중.</summary>
        readonly List<Playing> _queue = new List<Playing>();
        /// <summary>최신 비루프 클립이 EndTime을 지나 MotionEnded를 이미 발화했는가(한 번만 발화). 끝난 클립은 마지막 프레임을 유지하며 큐에 남는다.</summary>
        bool _finished;

        /// <summary>FadeOutAll이 예약한 "클립 끝값으로 복귀" 항목. 시작값은 첫 Update에서 대상의 현재값으로 잡는다.</summary>
        sealed class ReturnEntry { public MotionCurveKind Kind; public string Id; public float Start; public float End; }
        /// <summary>복귀 중인 항목들 — null이면 복귀 없음. Play·StopAll이 취소한다.</summary>
        List<ReturnEntry> _return;
        /// <summary>복귀 시작 시각과 길이(최신 클립의 FadeOutTime).</summary>
        float _returnStart, _returnDuration;
        /// <summary>복귀 시작값을 대상에서 읽어 뒀는가 — FadeOutAll 시점엔 target이 없어 첫 Update로 미룬다.</summary>
        bool _returnStartCaptured;
        /// <summary>FadeOutAll 시점에 큐에 있던 클립들과 <b>그 순간의</b> 소유 강도(같은 클립이 여럿이면 최대) — 복귀 중 소유 강도는 여기서 (1 − 복귀 진행)만큼 줄어든다.
        /// 이미 끝나 감쇠가 0이던 클립은 0에서 시작해 정지 순간 물리가 튀지 않는다(리뷰 2026-09-24 C-1).</summary>
        List<MotionOwner> _returnOwners;
        /// <summary>복귀 소유 감쇠의 시작 시각·길이 — 값 복귀(_returnDuration = 최신 클립 FadeOutTime)와 따로 잡는다: 최신 클립의 FadeOutTime이 0이어도
        /// Held 클립의 감쇠(자기 FadeOutTime)가 한 프레임에 0으로 떨어지지 않게 큐 클립들의 FadeOutTime 최대값을 쓴다(리뷰 2026-09-24 2차 I-2).</summary>
        float _returnOwnStart, _returnOwnDuration;
        /// <summary>마지막 Update 시각 — CollectOwners가 복귀 소유 감쇠 진행을 계산할 때 쓴다(값 복귀가 먼저 끝나도 소유 감쇠는 이어진다).</summary>
        float _lastNow;

        /// <summary>현재 큐(읽기 전용) — 테스트·진단용.</summary>
        public IReadOnlyList<Playing> Queue => _queue;
        /// <summary>현재 우선순위(MotionPriority 값). 클립이 끝나거나 정지하면 0으로 내려가 Idle도 다시 받는다.</summary>
        public int CurrentPriority { get; private set; }
        /// <summary>큐에 클립이 있고 최신 클립이 아직 끝나지 않았는가.</summary>
        public bool IsPlaying => _queue.Count > 0 && !_finished;
        /// <summary>최신 비루프 클립이 EndTime을 지난 첫 Update에서 한 번 발화(Update를 부른 스레드 = 메인스레드).</summary>
        public event Action<MotionClipData> MotionEnded;

        /// <summary>
        /// 클립을 큐에 넣는다. 현재 우선순위 이하면 거부(false) — Force는 항상 통과. 직전 항목은 FadeOutTime만큼만 남기고 종료를 당긴다.
        /// speed 0 이하는 1로. now: 호출자 시계(Time.time 등) — Update에도 같은 시계를 줘야 한다.
        /// </summary>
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
                if (!prev.Loop && prev.EndTime >= 0f && now > prev.EndTime) prev.Held = true;   // 이미 끝나 끝값 유지 중 → 종료 감쇠를 이어 간다(EndTime은 그대로)
                else if (prev.EndTime < 0f || newEnd < prev.EndTime) prev.EndTime = newEnd;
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
            _return = null; _returnOwners = null;   // 복귀 도중 새 모션 → 새 클립의 페이드인이 현재값(복귀 중간값)에서 이어받는다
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
            _return = null; _returnOwners = null;
        }

        /// <summary>
        /// 부드러운 정지 — 큐를 비우고, 재생 중이던 클립들의 커브를 "현재값 → 클립 끝값"으로 최신 클립의 FadeOutTime 동안 EasingSine 복귀시킨다.
        /// 끝값을 목표로 삼는 이유: 모션이 정상 종료됐을 때 유지되는 프레임이 바로 끝값이라(비루프 = 마지막 프레임 유지) 결과가 "끝까지 재생한 뒤"와 같다.
        /// 같은 ID는 나중 클립(최신)이 이긴다. 우선순위는 0으로 내려 이후 Idle 재생도 받는다. 시작값은 다음 Update에서 대상의 현재값으로 잡는다.
        /// </summary>
        public void FadeOutAll(float now)
        {
            if (_queue.Count == 0) { _return = null; _returnOwners = null; CurrentPriority = 0; _finished = false; return; }
            var byId = new Dictionary<(MotionCurveKind, string), ReturnEntry>();
            var order = new List<ReturnEntry>();
            // 정지 순간의 소유 강도를 클립별 최대로 스냅샷 — 복귀 중엔 여기서 (1 − 진행)만큼만 줄어든다(이미 0이면 물리가 계속 이긴다).
            _returnOwners = new List<MotionOwner>(_queue.Count);
            _returnOwnStart = now; _returnOwnDuration = 0f;
            foreach (var e in _queue)
            {
                var c = e.Clip;
                if (c.FadeOutTime > _returnOwnDuration) _returnOwnDuration = c.FadeOutTime;
                int k = -1;
                for (int i = 0; i < _returnOwners.Count; i++) if (ReferenceEquals(_returnOwners[i].Clip, c)) { k = i; break; }
                if (k < 0) _returnOwners.Add(new MotionOwner(c, e.Ownership));
                else if (e.Ownership > _returnOwners[k].Weight) _returnOwners[k] = new MotionOwner(c, e.Ownership);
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
            if (done) _return = null;   // 소유 감쇠(_returnOwners)는 자기 길이로 CollectOwners에서 끝난다
        }

        /// <summary>
        /// 지금 파라미터에 값을 쓰고 있는 클립과 소유 강도(0..1)를 into에 채운다(기존 내용은 비운다) — 큐 항목(Ownership&gt;0) +
        /// FadeOutAll 복귀 중인 클립(정지 순간 소유 강도 × (1 − 복귀 진행)). 물리 출력 양보(CubismMotionDriver.ApplyPhysicsOwnership)가 Update 직후 매 프레임 부른다.
        /// 할당 없음. Update가 아직 안 돌았으면 비어 있다.
        /// </summary>
        public void CollectOwners(List<MotionOwner> into)
        {
            into.Clear();
            for (int i = 0; i < _queue.Count; i++)
                if (_queue[i].Ownership > 0f) into.Add(new MotionOwner(_queue[i].Clip, _queue[i].Ownership));
            if (_returnOwners == null) return;
            float progress = _returnOwnDuration <= 0f ? 1f : CubismFadeMath.GetEasingSine((_lastNow - _returnOwnStart) / _returnOwnDuration);
            if (progress >= 1f) { _returnOwners = null; return; }
            for (int i = 0; i < _returnOwners.Count; i++)
            {
                float w = _returnOwners[i].Weight * (1f - progress);
                if (w > 0f) into.Add(new MotionOwner(_returnOwners[i].Clip, w));
            }
        }

        /// <summary>끝값을 유지 중인 항목의 소유 강도 — 루프·재생 중이면 1, 비루프가 끝나 끝값을 유지 중이면 FadeOutTime 동안 1→0(FadeOutTime 0이면 즉시 0).
        /// 최신 항목과 Held(새 재생에 밀렸지만 이미 끝나 있던) 항목이 쓴다.</summary>
        static float HoldOwnership(Playing e, float now)
        {
            if (e.Loop || now <= e.EndTime) return 1f;
            if (e.Clip.FadeOutTime <= 0f) return 0f;
            return 1f - CubismFadeMath.GetEasingSine((now - e.EndTime) / e.Clip.FadeOutTime);
        }

        /// <summary>
        /// 매 프레임 호출. target이 null이면 아무것도 하지 않고 즉시 반환한다(종료 판정·우선순위 리셋도 하지 않음) —
        /// 그러므로 드라이버는 언바인드/캐릭터 교체 시 반드시 <see cref="StopAll"/>을 호출해야 한다(스펙 §6.3).
        /// </summary>
        public void Update(float now, IMotionTarget target)
        {
            if (target == null) return;
            _lastNow = now;
            if (_return != null) { UpdateReturn(now, target); return; }   // FadeOutAll 복귀 중(큐는 비어 있다 — Play가 복귀를 취소한다)
            if (_queue.Count == 0) return;
            var latest = _queue[_queue.Count - 1];
            float latestElapsed = now - latest.StartTime;
            bool fading = _queue.Count > 1 && IsFadingIn(latest, latestElapsed);

            if (!fading)
            {
                // SDK CubismFadeController: 비페이드 시 종료된 이전 항목 제거 → Animator(여기선 원값 기록)가 최신만 구동
                // Held(자연 종료 뒤 밀린) 항목은 값을 쓰지 않지만 종료 감쇠가 끝날 때까지 남긴다 — 소유 강도가 한 프레임에 0이 되면 물리가 튄다.
                for (int j = _queue.Count - 2; j >= 0; j--)
                    if (now > _queue[j].EndTime && !(_queue[j].Held && HoldOwnership(_queue[j], now) > 0f)) _queue.RemoveAt(j);
                for (int j = 0; j < _queue.Count - 1; j++) _queue[j].Ownership = _queue[j].Held ? HoldOwnership(_queue[j], now) : 0f;   // 그 밖의 이전 항목은 값을 쓰지 않으니 소유도 없다
                float own = HoldOwnership(latest, now);
                // 빈 큐에서의 첫 재생: 값은 SDK대로 원값이지만 소유는 FadeInTime 동안 램프 — 물리가 이기던 화면값(예: 프릴 0)에서 클립 0프레임 값(motion7 프릴 23)으로
                // 한 프레임에 뛰지 않고 블렌드로 넘어간다(리뷰 2026-09-24 2차 C-1). 페이드인이 끝난 뒤 이전 항목이 지워져 Count==1이 된 경우엔 램프가 이미 1이다.
                if (_queue.Count == 1 && latest.Clip.FadeInTime > 0f) own = Mathf.Min(own, CubismFadeMath.GetEasingSine(latestElapsed / latest.Clip.FadeInTime));
                latest.Ownership = own;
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
                // Held(자연 종료 뒤 밀린) 항목은 값을 쓰지 않고 소유 강도만 종료 감쇠를 이어 간다(리뷰 2026-09-24 I-2) — 커브별 페이드가 있는 클립에서
                // 절대 시각 기준 endTime이 양수가 되어 끝값을 다시 쓰는 SDK 이식 경로(WriteBlended)를 타지 않게 아예 건너뛴다.
                if (e.Held) { e.Ownership = HoldOwnership(e, now); continue; }
                float elapsed = now - e.StartTime;
                float fadeIn = e.Clip.FadeInTime <= 0f ? 1f : CubismFadeMath.GetEasingSine(elapsed / e.Clip.FadeInTime);
                float fadeOut = (e.EndTime < 0f || e.Clip.FadeOutTime <= 0f) ? 1f
                    : CubismFadeMath.GetEasingSine((e.EndTime - now) / e.Clip.FadeOutTime);
                // SDK가 커브별 페이드아웃에 넘기는 값. 루프 항목(EndTime<0)은 SDK가 매 프레임 EndTime을 다시 찍어
                // 사실상 가중치 1을 받는다 — 여기서 음수를 넘기면 EasingSine이 0이 되어 페이드인 중 기여가 사라진다.
                float endTime = e.EndTime < 0f ? float.MaxValue : e.EndTime - elapsed;
                e.Ownership = Mathf.Clamp01(fadeIn * fadeOut);
                WriteBlended(e, elapsed, endTime, fadeIn, fadeOut, fadeIn * fadeOut, target);
            }
        }

        /// <summary>최신 클립이 아직 페이드인 구간인가 — 클립 FadeInTime 또는 커브별 FadeIn(지정된 것) 중 하나라도 진행 중이면 true(SDK와 같은 판정).</summary>
        static bool IsFadingIn(Playing latest, float elapsed)
        {
            if (elapsed <= latest.Clip.FadeInTime) return true;
            var f = latest.Clip.FadeIns;
            for (int i = 0; i < f.Length; i++) if (f[i] >= 0f && elapsed <= f[i]) return true;
            return false;
        }

        /// <summary>경과 시간 → 커브 평가 시각(속도 배율 적용, 루프는 Length 나머지).</summary>
        static float CurveTime(Playing e, float elapsed)
        {
            float t = elapsed * e.Speed;
            if (e.Loop && e.Clip.Length > 0f) t %= e.Clip.Length;
            return t;   // 비루프는 AnimationCurve가 끝값을 clamp — 마지막 프레임 유지
        }

        /// <summary>비페이드 구간 — 최신 클립의 커브 값을 가중치 없이 그대로 기록한다(Ignored 커브 제외).</summary>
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

        /// <summary>페이드 구간 — 항목 하나의 커브를 대상 현재값과 가중 블렌딩해 기록한다. 큐 순서대로 부르면 앞 항목 결과 위에 뒤 항목이 얹힌다.</summary>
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

        /// <summary>커브 종류별로 대상의 현재값을 읽는다. Ignored·미지 ID는 false.</summary>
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

        /// <summary>커브 종류별로 대상에 값을 기록한다. 미지 ID(TryGet 실패)는 건너뛴다.</summary>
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
