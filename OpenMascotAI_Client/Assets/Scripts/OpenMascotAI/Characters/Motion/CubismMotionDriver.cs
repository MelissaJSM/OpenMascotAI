using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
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
    /// </summary>
    public sealed class CubismMotionDriver : MonoBehaviour, ICubismUpdatable, IMotionTarget
    {
        public MotionPlayer Player { get; } = new MotionPlayer();

        Dictionary<string, CubismParameter> _params;
        Dictionary<string, CubismPart> _parts;
        CubismRenderController _render;

        /// <summary>민감 부위 절차 반응(스펙 2026-08-28 §6, 2026-09-09 §6).</summary>
        readonly ProceduralTouchReaction _touch = new ProceduralTouchReaction();
        /// <summary>절차 반응이 쓰는 역할 → 파라미터(스펙 2026-09-09 §6) — 로더가 ResolveRoleMap 결과를 넘긴다. null이면 반응 생략.</summary>
        Dictionary<Live2DRole, Live2DParamDescriptor> _touchRoles;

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

        void RevertAppliedTouch()
        {
            foreach (var kv in _appliedTouch) if (kv.Key != null) kv.Key.Value -= kv.Value;
            _appliedTouch.Clear();
        }

        // 100 = 기존 CubismFadeController 자리. CubismParameterStore(150)가 이 뒤에서 값을 저장하고 다음 프레임
        // CubismModel.OnModelUpdate가 그 스냅샷을 복원하므로, 여기서 한 덧셈은 되돌리지 않으면 프레임마다 쌓인다
        // (한쪽 방향인 눈썹·입꼬리는 클립도 덮어쓰지 않아 몇 프레임 만에 포화) — RevertAppliedTouch가 그 짝이다.
        public int ExecutionOrder => CubismUpdateExecutionOrder.CubismFadeController;
        public bool NeedsUpdateOnEditing => false;
        public bool HasUpdateController { get; set; }
        public bool IsBound => _params != null;

        public void Bind(CubismModel model)
        {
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

        /// <summary>캐릭터 언바인드/교체 시 호출 — 모션을 즉시 정지하고 결선을 해제한다(스펙 §6.3).</summary>
        public void Unbind()
        {
            Player.StopAll();
            _touch.Stop();
            _appliedTouch.Clear();
            _cheekWritten = false;
            _touchRoles = null;
            _params = null;
            _parts = null;
            _render = null;
        }

        public void OnLateUpdate()
        {
            if (_params == null) return;
            RevertAppliedTouch();     // 직전 프레임 오프셋을 먼저 지운다 — 뒤따르는 클립 기록이 깨끗한 기준 위에 얹힌다
            Player.Update(Time.time, this);

            bool touchActive = _touch.IsActive(Time.time) && _touchRoles != null;
            if (touchActive)
            {
                var o = _touch.Sample(Time.time);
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

        /// <summary>정규화 오프셋(−1..+1)을 파라미터 범위(기본값 기준 반폭)로 환산해 더한다. 역할·파라미터가 없으면 조용히 생략.</summary>
        void AddRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            float delta = f >= 0f ? f * (d.Max - d.Default) : f * (d.Default - d.Min);
            p.Value += delta;
            // 같은 파라미터에 두 역할이 걸릴 수도 있으니 프레임 안에서 누적해 둔다(되돌릴 총량)
            _appliedTouch[p] = _appliedTouch.TryGetValue(p, out var prev) ? prev + delta : delta;
        }

        void SetRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            p.Value = Live2DCurveWriter.Level(d, f);
        }

        // SDK 컨트롤러와 같은 규약: UpdateController가 없을 때만 자체 LateUpdate로 구동
        void LateUpdate() { if (!HasUpdateController) OnLateUpdate(); }

        // ── IMotionTarget ──
        public bool TryGetParameter(string id, out float value)
        {
            if (_params != null && _params.TryGetValue(id, out var p)) { value = p.Value; return true; }
            value = 0f; return false;
        }
        public void SetParameter(string id, float value) { if (_params != null && _params.TryGetValue(id, out var p)) p.Value = value; }
        public bool TryGetPartOpacity(string id, out float value)
        {
            if (_parts != null && _parts.TryGetValue(id, out var p)) { value = p.Opacity; return true; }
            value = 0f; return false;
        }
        public void SetPartOpacity(string id, float value) { if (_parts != null && _parts.TryGetValue(id, out var p)) p.Opacity = value; }
        public float ModelOpacity
        {
            get => _render != null ? _render.Opacity : 1f;
            set { if (_render != null) _render.Opacity = value; }
        }
    }
}
