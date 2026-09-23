// ──────────────────────────────────────────────────────────────────────────────
// Characters/Motion/CubismMotionDriver.cs
// Live2D 모델에 붙는 MonoBehaviour — 순수 MotionPlayer를 Cubism 갱신 파이프라인(ICubismUpdatable, FadeController 자리)에 얹어
// 매 프레임 파라미터·파츠 불투명도·모델 불투명도에 값을 기록하고, 클립이 없을 때의 절차 터치 반응(ProceduralTouchReaction)을 같은 자리에서 더한다.
// 모션이 키한 물리 출력 파라미터는 물리 출력 Weight를 낮춰 모션이 소유하게 한다(스펙 2026-09-24).
// CharacterLoader.Wire가 AddComponent·Bind(+BindPhysics)로 만들고 EmotialController가 Player를 통해 재생을 지시한다.
// EN: MonoBehaviour that drives the pure MotionPlayer inside Cubism's update order (in place of CubismFadeController), writing
//     parameter/part/model values each frame, and layers the procedural sensitive-touch reaction on top with per-frame revert.
//     Physics outputs that the playing clip actually keys are handed to the clip by lowering their physics output weight.
//     Created and bound by CharacterLoader.Wire; playback requests come from EmotialController via Player.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Physics;
using Live2D.Cubism.Rendering;
using OpenMascotAI.Characters.AutoGen;
using UnityEngine;

namespace OpenMascotAI.Characters.Motion
{
    /// <summary>
    /// 기존 CubismFadeController 자리(실행 순서 100)에서 MotionPlayer를 구동해 파라미터·파츠·모델 불투명도에
    /// 기록한다(스펙 §5.3). 기준선 복원은 CubismModel이 매 프레임 이미 하므로 여기서는 값 기록만.
    /// 민감 부위 절차 터치 반응(StartTouchReaction — 스펙 2026-08-28 §6, 2026-09-09 §6)도 같은 파이프라인 위에 얹어
    /// 구동한다 — 정규화 오프셋을 BindTouchRoles로 받은 역할 맵으로 각 파라미터 범위에 환산해 기록한다.
    /// 물리 출력 소유권(스펙 2026-09-24): 원작자 모션이 손으로 키한 물리 출력(팔·치마·머리카락 물리 파라미터)은
    /// CubismPhysicsController(800)가 매 프레임 덮어써 화면에 나오지 않았다 → 재생 중인 클립이 <b>실제로 키한</b> 출력은
    /// 그 출력의 Weight를 모션 소유 강도만큼 낮춰 모션 값이 남게 한다(ApplyPhysicsOwnership).
    /// </summary>
    public sealed class CubismMotionDriver : MonoBehaviour, ICubismUpdatable, IMotionTarget
    {
        /// <summary>재생 상태 기계(순수). 재생·정지 지시는 전부 이 객체로 — 드라이버는 매 프레임 Update만 부른다. 메인스레드 전용.</summary>
        public MotionPlayer Player { get; } = new MotionPlayer();

        /// <summary>파라미터 ID → CubismParameter(Bind에서 채움, Unbind에서 null = 미결선 표시).</summary>
        Dictionary<string, CubismParameter> _params;
        /// <summary>파츠 ID → CubismPart(PartOpacity 커브 대상).</summary>
        Dictionary<string, CubismPart> _parts;
        /// <summary>모델 불투명도(Model/Opacity 커브)의 기록 대상 — 없으면 1로 읽고 쓰기는 무시.</summary>
        CubismRenderController _render;

        /// <summary>민감 부위 절차 반응(스펙 2026-08-28 §6, 2026-09-09 §6).</summary>
        readonly ProceduralTouchReaction _touch = new ProceduralTouchReaction();
        /// <summary>절차 반응이 쓰는 역할 → 파라미터(스펙 2026-09-09 §6) — 로더가 ResolveRoleMap 결과를 넘긴다. null이면 반응 생략.</summary>
        Dictionary<Live2DRole, Live2DParamDescriptor> _touchRoles;

        // ── 물리 출력 소유권(스펙 2026-09-24 §3-3) ──
        /// <summary>물리 출력 1개 참조 — 서브릭·출력 인덱스·원래 Weight·대상 파라미터(기본값·ID를 여기서 읽는다).</summary>
        sealed class PhysicsOutputRef { public CubismPhysicsSubRig SubRig; public int Index; public float OriginalWeight; public CubismParameter Param; }
        /// <summary>결선된 물리 출력들(대상 파라미터가 모델에 있는 것만). null = 물리 없음/미결선 → 소유권 단계 생략.</summary>
        List<PhysicsOutputRef> _physicsOutputs;
        /// <summary>프레임마다 재사용하는 소유자 목록(Player.CollectOwners 출력).</summary>
        readonly List<MotionOwner> _owners = new List<MotionOwner>();

        /// <summary>절차 터치 반응이 쓸 역할 맵을 받는다(로더가 ResolveRoleMap 뒤 호출). null이면 반응은 아무 파라미터도 움직이지 않는다.</summary>
        public void BindTouchRoles(Live2DRoleMap map) { _touchRoles = map?.Roles; }

        /// <summary>클립이 없을 때의 절차 반응 시작(비틀림·도리도리·얼굴·홍조 전부 — 클립이 있으면 호출하지 않는다).</summary>
        public void StartTouchReaction(int stage) { _touch.Start(stage, Time.time); }

        /// <summary>진행 중인 절차 반응을 끝낸다 — 민감 단계 클립이 재생될 때 호출(절차 오프셋이 클립 위에 겹치지 않게). 되돌리기·홍조 초기화는 다음 프레임 OnLateUpdate가 한다.</summary>
        public void StopTouchReaction() => _touch.Stop();

        /// <summary>직전 프레임에 AddRole로 더한 실제 델타 — 드라이버(순서 100)는 파라미터 저장소(150)보다 앞이라 덧셈이 스냅샷에 실려
        /// 다음 프레임에 누적된다. 매 프레임 먼저 되돌리고 다시 더해 멱등하게 만든다(스펙 2026-09-09 §6, 리뷰 반영).</summary>
        readonly Dictionary<CubismParameter, float> _appliedTouch = new Dictionary<CubismParameter, float>();
        /// <summary>SetRole(Cheek)로 덮어쓴 값이 스냅샷에 남아 있는가 — 되돌리기 대상이 아니라 명시적으로 0을 써서 지운다.</summary>
        bool _cheekWritten;

        /// <summary>직전 프레임에 AddRole로 더한 델타를 그대로 빼서 기준선을 되돌린다 — 매 프레임 OnLateUpdate 첫머리에서 호출.</summary>
        void RevertAppliedTouch()
        {
            foreach (var kv in _appliedTouch) if (kv.Key != null) kv.Key.Value -= kv.Value;
            _appliedTouch.Clear();
        }

        // 100 = 기존 CubismFadeController 자리. CubismParameterStore(150)가 이 뒤에서 값을 저장하고 다음 프레임
        // CubismModel.OnModelUpdate가 그 스냅샷을 복원하므로, 여기서 한 덧셈은 되돌리지 않으면 프레임마다 쌓인다
        // (한쪽 방향인 눈썹·입꼬리는 클립도 덮어쓰지 않아 몇 프레임 만에 포화) — RevertAppliedTouch가 그 짝이다.
        /// <summary>Cubism 갱신 순서 — FadeController 자리(100). 위 주석의 "되돌리기" 계약이 이 순서에 기대고 있다.</summary>
        public int ExecutionOrder => CubismUpdateExecutionOrder.CubismFadeController;
        /// <summary>에디터 편집 모드에서는 구동하지 않는다(ICubismUpdatable 규약).</summary>
        public bool NeedsUpdateOnEditing => false;
        /// <summary>같은 오브젝트에 CubismUpdateController가 있는가 — 있으면 그쪽이 OnLateUpdate를 부르고, 없으면 자체 LateUpdate로 구동(ICubismUpdatable 규약).</summary>
        public bool HasUpdateController { get; set; }
        /// <summary>Bind가 끝나 파라미터 결선이 살아 있는가(Unbind 뒤 false).</summary>
        public bool IsBound => _params != null;

        /// <summary>모델의 파라미터·파츠·렌더 컨트롤러를 ID 사전으로 결선한다(로더가 모델 생성 직후 호출). model이 null이면 빈 결선 — 재생은 아무것도 쓰지 않는다.
        /// 물리 결선은 따로 <see cref="BindPhysics"/>(Bind 뒤에).</summary>
        public void Bind(CubismModel model)
        {
            RestorePhysicsWeights();
            _physicsOutputs = null;
            _params = new Dictionary<string, CubismParameter>();
            _parts = new Dictionary<string, CubismPart>();
            if (model != null)
            {
                foreach (var p in model.Parameters) if (p != null && !_params.ContainsKey(p.Id)) _params.Add(p.Id, p);
                foreach (var p in model.Parts) if (p != null && !_parts.ContainsKey(p.Id)) _parts.Add(p.Id, p);
                _render = model.GetComponent<CubismRenderController>();
            }
            HasUpdateController = GetComponent<CubismUpdateController>() != null;
        }

        /// <summary>
        /// 물리 릭을 결선한다(로더가 Bind 뒤 호출, 스펙 2026-09-24 §3-4). 대상 파라미터가 모델에 있는 출력만 기억하고 원래 Weight를 보관한다 —
        /// 매 프레임 <see cref="ApplyPhysicsOwnership"/>이 "재생 중인 클립이 키한 출력"의 Weight를 낮춘다. null·빈 릭·Bind 전이면 결선 없음(종전 동작).
        /// </summary>
        public void BindPhysics(CubismPhysicsRig rig)
        {
            RestorePhysicsWeights();
            _physicsOutputs = null;
            if (rig == null || rig.SubRigs == null || _params == null) return;
            var list = new List<PhysicsOutputRef>();
            foreach (var sub in rig.SubRigs)
            {
                if (sub?.Output == null) continue;
                for (int j = 0; j < sub.Output.Length; j++)
                {
                    var id = sub.Output[j].DestinationId;
                    if (string.IsNullOrEmpty(id) || !_params.TryGetValue(id, out var p)) continue;
                    list.Add(new PhysicsOutputRef { SubRig = sub, Index = j, OriginalWeight = sub.Output[j].Weight, Param = p });
                }
            }
            _physicsOutputs = list.Count > 0 ? list : null;
        }

        /// <summary>파라미터 id를 대상으로 하는 (첫) 물리 출력의 현재 Weight(0..100). 물리 미결선·해당 출력 없음이면 -1. 테스트·진단용 —
        /// 같은 파라미터를 서브릭 여럿이 겨누면(루시아 Param/Param2) 첫 것만 돌려주지만 ApplyPhysicsOwnership은 전부 조정한다.</summary>
        public float PhysicsOutputWeight(string paramId)
        {
            if (_physicsOutputs == null || string.IsNullOrEmpty(paramId)) return -1f;
            for (int i = 0; i < _physicsOutputs.Count; i++)
                if (_physicsOutputs[i].Param.Id == paramId) return _physicsOutputs[i].SubRig.Output[_physicsOutputs[i].Index].Weight;
            return -1f;
        }

        /// <summary>결선된 물리 출력 Weight를 원래 값으로 되돌린다(Unbind·재결선 시).</summary>
        void RestorePhysicsWeights()
        {
            if (_physicsOutputs == null) return;
            foreach (var o in _physicsOutputs) o.SubRig.Output[o.Index].Weight = o.OriginalWeight;
        }

        /// <summary>캐릭터 언바인드/교체 시 호출 — 모션을 즉시 정지하고 결선(물리 Weight 복원 포함)을 해제한다(스펙 §6.3).</summary>
        public void Unbind()
        {
            Player.StopAll();
            _touch.Stop();
            _appliedTouch.Clear();
            _cheekWritten = false;
            _touchRoles = null;
            RestorePhysicsWeights();
            _physicsOutputs = null;
            _params = null;
            _parts = null;
            _render = null;
        }

        /// <summary>프레임당 1회(Cubism 갱신 순서 100) — <see cref="Tick"/>(Time.time).</summary>
        public void OnLateUpdate() => Tick(Time.time);

        /// <summary>1프레임 구동(시각 주입 — EditMode 테스트는 Time.time이 멈춰 있어 직접 준다): 직전 터치 델타 되돌리기 → 모션 기록 →
        /// 물리 출력 소유권 반영 → 절차 터치 반응 델타 덧셈·홍조 덮어쓰기. 미결선이면 아무것도 하지 않는다.</summary>
        public void Tick(float now)
        {
            if (_params == null) return;
            RevertAppliedTouch();     // 직전 프레임 오프셋을 먼저 지운다 — 뒤따르는 클립 기록이 깨끗한 기준 위에 얹힌다
            Player.Update(now, this);
            ApplyPhysicsOwnership();

            bool touchActive = _touch.IsActive(now) && _touchRoles != null;
            if (touchActive)
            {
                var o = _touch.Sample(now);
                AddRole(Live2DRole.BodyX, o.BodyX); AddRole(Live2DRole.BodyZ, o.BodyZ);
                AddRole(Live2DRole.HeadX, o.HeadX); AddRole(Live2DRole.HeadZ, o.HeadZ);
                AddRole(Live2DRole.BrowLForm, o.Brow); AddRole(Live2DRole.BrowRForm, o.Brow);
                AddRole(Live2DRole.BrowLAngle, o.Brow); AddRole(Live2DRole.BrowRAngle, o.Brow);
                AddRole(Live2DRole.MouthForm, o.Mouth);
                // 홍조는 덮어쓰기(모션과 합산하면 1을 넘는다) — 2단계는 쓰지 않는다
                if (o.CheekActive) { SetRole(Live2DRole.Cheek, o.Cheek); _cheekWritten = true; }
                else if (_cheekWritten) { SetRole(Live2DRole.Cheek, 0f); _cheekWritten = false; }   // 2단계로 재시작: 직전 단계 홍조 제거
            }
            else if (_cheekWritten)
            {
                // 덮어쓴 홍조는 되돌리기 대상이 아니라 스냅샷에 그대로 남는다 — 반응이 끝난 첫 프레임에 한 번만 기본값으로
                SetRole(Live2DRole.Cheek, 0f);
                _cheekWritten = false;
            }
        }

        /// <summary>
        /// 물리 출력마다 "그 파라미터를 실제로 키한 클립들의 소유 강도"를 합쳐(own = 1 − Π(1 − w_k): 플레이어의 순차 블렌드에서 커브가 정한 비율과
        /// 같은 식 — 같은 출력을 키한 두 클립의 교차 페이드 중간에 물리가 끼어들지 않는다) Weight = 원래 Weight × (1 − own)으로 쓴다.
        /// SDK CubismPhysicsSubRig.UpdateOutputParameterValue의 <c>value = param×(1−w) + physics×w</c>가 곧 모션 값과 물리 값의 선형 블렌드가
        /// 된다 — 페이드인·교차 페이드·종료 감쇠·FadeOutAll 복귀에서 값이 튀지 않는다. 물리 시뮬레이션 자체는 계속 돌아 소유가 풀리는 순간
        /// 자연스러운 상태에서 이어받는다. 키하지 않은 출력(생성 세트·물리 출력을 안 건드린 원작 모션)은 own=0 → 종전대로 물리가 움직인다.
        /// </summary>
        void ApplyPhysicsOwnership()
        {
            if (_physicsOutputs == null) return;
            Player.CollectOwners(_owners);
            for (int i = 0; i < _physicsOutputs.Count; i++)
            {
                var o = _physicsOutputs[i];
                float free = 1f;   // 아무 클립도 정하지 않은 비율 = Π(1 − w_k)
                for (int k = 0; k < _owners.Count && free > 0f; k++)
                {
                    var owner = _owners[k];
                    int ci = owner.Clip.IndexOfParameter(o.Param.Id);
                    if (ci >= 0 && owner.Clip.IsKeyed(ci, o.Param.DefaultValue)) free *= 1f - Mathf.Clamp01(owner.Weight);
                }
                o.SubRig.Output[o.Index].Weight = o.OriginalWeight * free;
            }
        }

        /// <summary>정규화 오프셋(−1..+1)을 파라미터 범위(기본값 기준 반폭)로 환산해 더한다. 역할·파라미터가 없으면 조용히 생략.</summary>
        void AddRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            float delta = f >= 0f ? f * (d.Max - d.Default) : f * (d.Default - d.Min);
            p.Value += delta;
            // 같은 파라미터에 두 역할이 걸릴 수도 있으니 프레임 안에서 누적해 둔다(되돌릴 총량)
            _appliedTouch[p] = _appliedTouch.TryGetValue(p, out var prev) ? prev + delta : delta;
        }

        /// <summary>정규화 값(−1..+1)을 파라미터 범위로 환산해 <b>덮어쓴다</b>(홍조 전용 — 되돌리기 대상이 아니라 호출자가 0을 써서 지운다). 역할·파라미터가 없으면 생략.</summary>
        void SetRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            p.Value = Live2DCurveWriter.Level(d, f);
        }

        // SDK 컨트롤러와 같은 규약: UpdateController가 없을 때만 자체 LateUpdate로 구동
        void LateUpdate() { if (!HasUpdateController) OnLateUpdate(); }

        // ── IMotionTarget ──
        /// <summary>파라미터 현재값. 미지 ID·미결선이면 false(플레이어는 그 커브를 건너뛴다).</summary>
        public bool TryGetParameter(string id, out float value)
        {
            if (_params != null && _params.TryGetValue(id, out var p)) { value = p.Value; return true; }
            value = 0f; return false;
        }
        /// <summary>파라미터 값 기록 — 미지 ID·미결선이면 무시.</summary>
        public void SetParameter(string id, float value) { if (_params != null && _params.TryGetValue(id, out var p)) p.Value = value; }
        /// <summary>파츠 불투명도 현재값. 미지 ID·미결선이면 false.</summary>
        public bool TryGetPartOpacity(string id, out float value)
        {
            if (_parts != null && _parts.TryGetValue(id, out var p)) { value = p.Opacity; return true; }
            value = 0f; return false;
        }
        /// <summary>파츠 불투명도 기록 — 미지 ID·미결선이면 무시.</summary>
        public void SetPartOpacity(string id, float value) { if (_parts != null && _parts.TryGetValue(id, out var p)) p.Opacity = value; }
        /// <summary>모델 전체 불투명도(CubismRenderController.Opacity). 렌더 컨트롤러가 없으면 1로 읽히고 쓰기는 무시.</summary>
        public float ModelOpacity
        {
            get => _render != null ? _render.Opacity : 1f;
            set { if (_render != null) _render.Opacity = value; }
        }
    }
}
