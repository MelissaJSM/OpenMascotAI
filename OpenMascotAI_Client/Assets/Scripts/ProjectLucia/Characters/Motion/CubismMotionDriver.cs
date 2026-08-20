using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Rendering;
using UnityEngine;

namespace ProjectLucia.Characters.Motion
{
    /// <summary>
    /// 기존 CubismFadeController 자리(실행 순서 100)에서 MotionPlayer를 구동해 파라미터·파츠·모델 불투명도에
    /// 기록한다(스펙 §5.3). 기준선 복원은 CubismModel이 매 프레임 이미 하므로 여기서는 값 기록만.
    /// </summary>
    public sealed class CubismMotionDriver : MonoBehaviour, ICubismUpdatable, IMotionTarget
    {
        public MotionPlayer Player { get; } = new MotionPlayer();

        Dictionary<string, CubismParameter> _params;
        Dictionary<string, CubismPart> _parts;
        CubismRenderController _render;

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
            _params = null;
            _parts = null;
            _render = null;
        }

        public void OnLateUpdate()
        {
            if (_params == null) return;
            Player.Update(Time.time, this);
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
