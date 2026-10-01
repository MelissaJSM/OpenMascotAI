// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmDriver.cs
// VRM 캐릭터의 매 프레임 포즈·표정 파이프라인(MonoBehaviour, Vrm10Instance와 같은 GO). VrmCharacterLoader.Assemble이 AddComponent+Bind하고,
// EmotialController가 PlayMotion/SetEmotionKey/PlayTouchReaction을, 설정 UI가 SetTilt/SetYaw/SetLightIntensity를 부른다.
// 순수 계산은 BlinkTimer·BreathingLayer·ExpressionFader·HeadAim·LipSyncLevel·VrmMotionScheduler에 위임하고 여기서는 컨트롤 릭에 쓴다.
// EN: Per-frame pose/expression driver for a loaded VRM: rest pose → motion layers → breathing → head aim → expressions → Process().
//     Attached by VrmCharacterLoader; EmotialController drives motions/emotions, settings UI drives tilt/yaw/light. Main thread (LateUpdate).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using Live2D.Cubism.Framework.LookAt;
using OpenMascotAI.Characters.Vrm.Motion;
using OpenMascotAI.Settings;
using UniGLTF.Utils;
using UniVRM10;
using UnityEngine;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// VRM 캐릭터 드라이버(스펙 2026-08-17 §4). 인스턴스 루트에 붙어 매 LateUpdate에
    /// [안식 자세 → .vrma 모션 레이어 블렌딩(순차 slerp·힙 스케일 리타깃) → 호흡(곱/더함) → 머리·상체 조준(곱) → 표정/깜빡임/립싱크 → Process] 순으로 돈다.
    /// Vrm10Instance.UpdateType은 None이어야 한다(로더가 설정) — 여기서만 Process를 부른다.
    /// 컨트롤 본(Runtime.ControlRig)은 정규화 공간: localRotation identity = T포즈, 축은 모델 루트와 정렬(모델 정면 +Z).
    /// 시선은 화면 오프셋 기반(머리→마우스 화면 절반 = 최대각), 몸은 카메라 향해 빌보드 + 사용자 오프셋 — §4.4·§4.7.
    /// </summary>
    public sealed class VrmDriver : MonoBehaviour
    {
        // 안식 자세(T포즈 → 팔 내림). 왼팔은 -X로 뻗어 있으므로 +Z 회전이 아래, 오른팔은 -Z 회전이 아래.
        /// <summary>안식 자세 팔 내림 각(도): 위팔·아래팔. VrmaExporter의 안식 자세 규약과 같은 값.</summary>
        public const float RestUpperArmDeg = 62f, RestLowerArmDeg = 12f;
        /// <summary>조준 각을 머리·목·가슴에 나누는 비율.</summary>
        public const float HeadShare = 0.6f, NeckShare = 0.25f, BodyShare = 0.15f;   // 합 1.0 — Live2D ParamBodyAngleX처럼 상체도 조금 따라간다
        /// <summary>UniVRM LookAt 타깃 프록시를 머리에서 띄우는 거리(m).</summary>
        public const float LookProxyDistance = 1f;   // 눈(LookAt) 프록시: 머리에서 조준 방향으로 이 거리(m)에 둔다
        const int SampleCount = 256;   // 립싱크 RMS 창(샘플 수)

        Vrm10Instance _vrm;
        Transform _tilt;                 // Root/TiltPivot — 시야각·빌보드 요를 쓰는 피벗
        ICubismLookTarget _lookTarget;   // 씬 CubismLookTarget(마우스 월드 좌표·활성 여부)
        AudioSource _audio;              // TTS 출력 — 립싱크 RMS 원천
        Transform _lookProxy;            // UniVRM LookAt이 볼 가짜 타깃(눈동자용) — Bind가 만들고 Unbind가 파괴
        Light _light;                    // 로더가 만든 Directional Light(강도 조절만)
        Camera _cam;   // Camera.main은 태그 검색이라 첫 성공 시 캐시, null이면 재조회
        Camera Cam { get { if (_cam == null) _cam = Camera.main; return _cam; } }
        float _tiltPitch, _yaw;   // 시야각(상하)·좌우 회전(도) — 설정값(CharacterState.cameraPitch/cameraYaw), 변경 시 즉시 적용

        readonly ExpressionFader _fader = new ExpressionFader();
        BlinkTimer _blink;   // Bind에서 생성 — 기본 난수(Random.value)는 MonoBehaviour 생성자/필드 초기화에서 호출 금지(AddComponent 시 UnityException)
        readonly LipSyncLevel _lip = new LipSyncLevel();
        readonly HeadAim _aim = new HeadAim();
        readonly BreathingLayer _breath = new BreathingLayer();
        readonly float[] _samples = new float[SampleCount];
        readonly Dictionary<string, ExpressionKey> _keyCache = new Dictionary<string, ExpressionKey>(StringComparer.Ordinal);
        readonly HashSet<ExpressionKey> _touched = new HashSet<ExpressionKey>();   // 지난 프레임에 가중치를 준 키 — 이번에 빠지면 0으로 되돌린다
        readonly HashSet<ExpressionKey> _live = new HashSet<ExpressionKey>();      // 이번 프레임에 가중치를 준 키
        readonly Dictionary<ExpressionKey, float> _acc = new Dictionary<ExpressionKey, float>();   // 이번 프레임 감정 표정 가중치 합산(합성 키 성분 포함)
        readonly List<string> _diagnostics = new List<string>();
        readonly VrmMotionScheduler _motions = new VrmMotionScheduler();
        List<(HumanBodyBones bone, HumanBodyBones parent)> _pairs;   // 싱크(컨트롤 리그) 본·부모 쌍 — Bind에서 1회
        Vector3 _sinkHipsT; bool _hasHipsT;                          // 싱크 T포즈 힙 위치(안식 자세 기준·힙 스케일 리타깃 기준)
        Vector3 _motionHips; bool _hasMotionHips;                    // 이번 프레임 모션이 정한 힙 위치(ApplyBreathing이 그대로 적용 — bob 없음)
        float _motionWeight;                                         // 이번 프레임 최대 레이어 가중치 — 호흡 감쇠용(모션과 이중으로 흔들리지 않게)
        float _t;        // 바인드 후 누적 시간(초) — 호흡 위상
        bool _bound;

        /// <summary>런타임 진단(없는 표정 키 등). 매핑 창이 읽는다.</summary>
        public IReadOnlyList<string> Diagnostics => _diagnostics;
        /// <summary>지금 페이드인 중이거나 켜진 감정 표정 키("" = 없음). 터치 표정 오버라이드가 복귀 키로 저장한다.</summary>
        public string CurrentEmotionKey => _fader.Current;
        /// <summary>Bind가 끝났고 인스턴스가 살아 있는가. false면 모든 API가 no-op.</summary>
        public bool IsBound => _bound && _vrm != null;

        /// <summary>로더가 호출. tiltPivot = Root/TiltPivot(시야각 기울기), lookTarget = 씬 CubismLookTarget(마우스 월드 좌표), light = 로더가 만든 Directional Light.</summary>
        public void Bind(Vrm10Instance vrm, Transform tiltPivot, ICubismLookTarget lookTarget, AudioSource audio, Light light)
        {
            _vrm = vrm; _tilt = tiltPivot; _lookTarget = lookTarget; _audio = audio; _light = light;
            _blink = new BlinkTimer();
            _vrm.UpdateType = Vrm10Instance.UpdateTypes.None;
            _lookProxy = new GameObject("VrmLookTarget").transform;
            _lookProxy.SetParent(transform, false);
            _vrm.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            _vrm.LookAtTarget = _lookProxy;
            _keyCache.Clear();
            foreach (var k in _vrm.Runtime.Expression.ExpressionKeys) _keyCache[k.Name] = k;
            _tiltPitch = 0f; _yaw = 0f;
            var tp = (ITPoseProvider)_vrm.Runtime.ControlRig;
            _pairs = tp.EnumerateBoneParentPairs().ToList();
            var h = tp.GetWorldTransform(HumanBodyBones.Hips);
            _hasHipsT = h.HasValue;
            if (_hasHipsT) _sinkHipsT = h.Value.Translation;
            _hasMotionHips = false;
            _bound = true;
        }

        /// <summary>모션을 멈추고 LookAt 프록시를 파괴한 뒤 인스턴스 참조를 놓는다. OnDestroy가 부르며 여러 번 불러도 안전.</summary>
        public void Unbind()
        {
            _bound = false;
            _motions.StopAll(); _pairs = null; _hasMotionHips = false;
            if (_lookProxy != null) { if (Application.isPlaying) Destroy(_lookProxy.gameObject); else DestroyImmediate(_lookProxy.gameObject); }
            _lookProxy = null; _vrm = null;
        }

        // ── 모션 API ─────────────────────────────────────────────────────
        /// <summary>스케줄러 큐에 모션이 있는가(로딩 루프 되살리기 판정).</summary>
        public bool IsMotionPlaying => _motions.IsPlaying;
        /// <summary>최신 비루프 모션이 끝나 큐에서 빠질 때(스케줄러 이벤트 전달). LateUpdate 안에서 동기 호출.</summary>
        public event Action<IVrmMotionClip> MotionEnded { add => _motions.MotionEnded += value; remove => _motions.MotionEnded -= value; }
        /// <summary>Live2D EmotialController.PlayMotion과 같은 규약(기본 Force·비루프·속도 1). 바인드 전이면 false.
        /// amplitude = 모션 크기 배율(0..1, 반복감 완화), mirror = 좌우 반전 재생(오른쪽 접촉 시 왼쪽 기준 클립을 뒤집는다).</summary>
        public bool PlayMotion(IVrmMotionClip clip, VrmMotionPriority priority = VrmMotionPriority.Force, bool loop = false, float speed = 1f, float amplitude = 1f, bool mirror = false)
            => IsBound && _motions.Play(clip, priority, loop, Mathf.Max(0.01f, speed), Time.time, amplitude, mirror);
        /// <summary>모든 모션 즉시 정지(다음 프레임부터 안식 자세). MotionEnded는 발화하지 않는다.</summary>
        public void StopAllMotions() => _motions.StopAll();
        /// <summary>clip이 재생 큐에 있는가(재생·페이드아웃 중) — 증분 모션 재빌드가 뺀 클립을 아직 재생 중이면 정지하려고 쓴다(P30).</summary>
        public bool IsMotionQueued(IVrmMotionClip clip) => _motions.IsQueued(clip);
        /// <summary>순간이동(배치·복구·초기화) 뒤 머리카락/꼬리가 튕기지 않게 스프링본을 초기 자세로(UniVRM IVrm10SpringBoneRuntime.RestoreInitialTransform).</summary>
        public void ResetSpringBones() { if (IsBound) _vrm.Runtime.SpringBone.RestoreInitialTransform(); }

        // ── 외부 API ─────────────────────────────────────────────────────
        /// <summary>감정 슬롯 표정 키(매니페스트 expressions[].file). "" = 표정 없음. 없는 키는 진단 1회 + 무시.</summary>
        public void SetEmotionKey(string key)
        {
            key = key ?? "";
            if (key.Length > 0 && !_keyCache.ContainsKey(key) && !VrmSyntheticExpressions.IsUsable(key, _keyCache.ContainsKey))
            {
                var d = "표정 키 없음: " + key;
                if (!_diagnostics.Contains(d)) _diagnostics.Add(d);
                key = "";
            }
            _fader.SetTarget(key);
        }
        /// <summary>감정 표정 해제(페이드아웃).</summary>
        public void ClearEmotion() => _fader.SetTarget("");
        /// <summary>터치 폴백 반응(모션 없을 때): 머리 끄덕 0.4s.</summary>
        public void PlayTouchReaction() => _aim.TriggerNod();
        /// <summary>시야각(도, ±CharacterState.CameraPitchLimit): 루트를 바운즈 중심 기준 X축으로 기울인다(스펙 §4.7). 양수 = 위에서 보는 느낌(상체가 뒤로).
        /// 시야각(상하)·좌우 회전은 설정값(CharacterState.cameraPitch/cameraYaw) — 자동 시청자 추종(빌보드) + 사용자 오프셋(2026-08-18 재결정).</summary>
        public void SetTilt(float pitchDeg) { _tiltPitch = Mathf.Clamp(pitchDeg, -Settings.CharacterState.CameraPitchLimit, Settings.CharacterState.CameraPitchLimit); ApplyOrientation(); }
        /// <summary>좌우 회전(도, ±CharacterState.CameraYawLimit): 틸트 피벗 Y축, 빌보드 요 위 오프셋. 양수 = 모델이 화면 오른쪽(+X)을 향해 돈다.</summary>
        public void SetYaw(float yawDeg) { _yaw = Mathf.Clamp(yawDeg, -Settings.CharacterState.CameraYawLimit, Settings.CharacterState.CameraYawLimit); ApplyOrientation(); }
        /// <summary>조명 강도(0.2~2 클램프) — 캐릭터 카드 슬라이더(CharacterState.lightIntensity).</summary>
        public void SetLightIntensity(float v) { if (_light != null) _light.intensity = Mathf.Clamp(v, 0.2f, 2f); }

        /// <summary>원근 카메라에선 화면 끝의 캐릭터가 옆에서 보여 돌아선 듯 찍힌다 — 몸을 항상 시청자(카메라) 쪽으로 요 회전해 화면 어디서나 정면(2D가 늘 정면인 것과 같은 체감). 사용자 좌우 회전(cameraYaw)은 그 위 오프셋, 시야각(cameraPitch)은 X.</summary>
        void ApplyOrientation()
        {
            if (_tilt == null) return;
            var cam = Cam;
            float face = cam != null ? YawToward(_tilt.position, cam.transform.position) : 0f;
            _tilt.localRotation = Quaternion.Euler(-_tiltPitch, face + _yaw, 0f);
        }

        /// <summary>캐릭터 위치에서 눈(카메라)을 향하는 요(도). 모델은 요 0에서 -Z를 본다 → forward = (-sin, 0, -cos).</summary>
        public static float YawToward(Vector3 from, Vector3 eye)
        {
            var d = eye - from;
            if (d.x * d.x + d.z * d.z < 1e-8f) return 0f;
            return Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
        }

        // ── 파이프라인 ─────────────────────────────────────────────────
        /// <summary>매 프레임 파이프라인 실행. LateUpdate인 이유: UniVRM 스프링본·LookAt보다 먼저 컨트롤 릭을 써야 Process()가 그 값을 쓴다.</summary>
        void LateUpdate() => SimulateFrameForTest(Time.deltaTime);

        /// <summary>테스트 전용 — LateUpdate 본문을 dt로 1프레임 실행.</summary>
        public void SimulateFrameForTest(float dt)
        {
            if (!IsBound) return;
            _t += dt;
            var rig = _vrm.Runtime.ControlRig;
            if (rig == null) { _vrm.Runtime.Process(); return; }

            ApplyOrientation();
            ApplyRestPose(rig);
            ApplyMotions(rig);
            ApplyBreathing(rig);
            ApplyHeadAim(rig, dt);
            ApplyExpressions(dt);
            _vrm.Runtime.Process();
        }

        /// <summary>안식 자세: 컨트롤 본 전부 identity(T포즈) → 팔 4본 내림 + 힙 회전 identity(힙 위치는 ApplyBreathing이 정한다). 모션이 덮어쓸 기반.</summary>
        void ApplyRestPose(Vrm10RuntimeControlRig rig)
        {
            // 컨트롤 본은 Process()가 리셋하지 않는다 — 호흡·조준·상체 요는 곱셈이라 매 프레임 여기서 전부 identity로 되돌린 뒤 안식 자세를 쓴다(2026-08-18 최종 리뷰: 누적 회전 회귀).
            if (_pairs != null) foreach (var (bone, _) in _pairs) { var t = rig.GetBoneTransform(bone); if (t != null) t.localRotation = Quaternion.identity; }
            Set(rig, HumanBodyBones.LeftUpperArm, Quaternion.Euler(0f, 0f, RestUpperArmDeg));
            Set(rig, HumanBodyBones.LeftLowerArm, Quaternion.Euler(0f, 0f, RestLowerArmDeg));
            Set(rig, HumanBodyBones.RightUpperArm, Quaternion.Euler(0f, 0f, -RestUpperArmDeg));
            Set(rig, HumanBodyBones.RightLowerArm, Quaternion.Euler(0f, 0f, -RestLowerArmDeg));
            Set(rig, HumanBodyBones.Hips, Quaternion.identity);
        }

        /// <summary>스케줄러 레이어를 안식 자세 위에 순차 slerp(가중치 1이면 대입). 힙 위치는 Vrm10Retarget과 같은 T포즈 힙 높이 비율 리타깃 → _motionHips.
        /// layer.Mirror면 반대쪽 본에서 회전을 읽어 YZ 평면으로 반사하고, 힙 수평 오프셋의 X도 함께 뒤집는다(안 뒤집으면 체중 이동과 몸 기울기가 어긋난다).</summary>
        void ApplyMotions(Vrm10RuntimeControlRig rig)
        {
            var layers = _motions.Update(Time.time);
            _motionWeight = 0f;
            for (int li = 0; li < layers.Count; li++) if (layers[li].Weight > _motionWeight) _motionWeight = layers[li].Weight;
            if (layers.Count == 0 || _pairs == null) return;
            Vector3 hips = _hasHipsT ? _sinkHipsT : Vector3.zero;   // 안식 자세 기준
            for (int li = 0; li < layers.Count; li++)
            {
                var layer = layers[li];
                if (!(layer.Clip is VrmaClip clip) || clip.Pose == null) continue;
                float w = Mathf.Clamp01(layer.Weight);
                if (w <= 0f) continue;
                bool mirror = layer.Mirror;
                clip.Sample(layer.Time);
                foreach (var (bone, parent) in _pairs)
                {
                    var t = rig.GetBoneTransform(bone);
                    if (t == null) continue;
                    var src = mirror ? VrmBoneMirror.MirrorBone(bone) : bone;
                    if (!clip.TPose.GetWorldTransform(src).HasValue) continue;   // 클립에 없는 본(최소 골격 VRMA)은 안식 자세 유지
                    var q = clip.Pose.GetNormalizedLocalRotation(src, mirror ? VrmBoneMirror.MirrorBone(parent) : parent);
                    if (mirror) q = VrmBoneMirror.MirrorRotation(q);
                    t.localRotation = w >= 1f ? q : Quaternion.Slerp(t.localRotation, q, w);
                }
                if (_hasHipsT)
                {
                    var srcT = clip.TPose.GetWorldTransform(HumanBodyBones.Hips);
                    if (srcT.HasValue && srcT.Value.Translation.y > 1e-4f)
                    {
                        float scaling = _sinkHipsT.y / srcT.Value.Translation.y;
                        var offset = (clip.Pose.GetRawHipsPosition() - srcT.Value.Translation) * scaling;
                        // 수평 재센터링: 외부 저작 클립(사용자 캐릭터의 idle_loop류)은 골반이 옆으로 치우친 채
                        // 저작돼 있어 캐릭터가 통째로 밀린다(2026-08-28 제보). 클립 전 구간 평균(HipsXBias)을 빼
                        // 좌우 흔들림은 남기고 치우침만 없앤다 — 동봉 클립은 평균 상한 계약(±1cm) 덕에 ~0이라 무영향.
                        // z는 빼지 않는다: 뒷걸음(step_back·shrink_back)처럼 지속 z가 의도인 클립이 있다.
                        offset.x -= clip.HipsXBias * scaling;
                        if (mirror) offset.x = -offset.x;   // 회전만 뒤집고 루트 오프셋을 두면 체중은 왼쪽·상체는 오른쪽으로 어긋난다
                        hips = Vector3.Lerp(hips, _sinkHipsT + offset, w);
                    }
                }
            }
            _motionHips = hips; _hasMotionHips = true;   // ApplyBreathing이 SetRawHipsPosition(상하 bob 없음 — 발 고정)
        }

        /// <summary>호흡·체중 이동을 모션 결과 위에 곱한다: 가슴 피치·척추(피치+요/롤)·어깨 들썩임. 힙은 위치·회전 모두 건드리지 않는다(발 고정).
        /// 모션이 전개된 만큼(_motionWeight) 호흡을 줄인다 — 큰 모션 위에 전량으로 얹으면 흔들림이 겹쳐 보인다.</summary>
        void ApplyBreathing(Vrm10RuntimeControlRig rig)
        {
            var s = _breath.Sample(_t);
            float bs = BreathingLayer.ScaleForMotionWeight(_motionWeight);
            var chest = rig.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Mul(rig, chest, Quaternion.Euler(s.ChestPitchDeg * bs, 0f, 0f));
            // 체중 이동(요/롤)과 호흡 보조 피치는 힙이 아니라 척추에 — 힙을 돌리거나 옮기면 다리·발이 함께 움직여 공중에 떠 있는 것처럼 보인다(2026-08-22 실측).
            Mul(rig, HumanBodyBones.Spine, Quaternion.Euler(s.SpinePitchDeg * bs, s.SwayYawDeg * bs, s.SwayRollDeg * bs));
            Mul(rig, HumanBodyBones.LeftShoulder, Quaternion.Euler(0f, 0f, s.ShoulderLiftDeg * bs));
            Mul(rig, HumanBodyBones.RightShoulder, Quaternion.Euler(0f, 0f, -s.ShoulderLiftDeg * bs));
            // 힙 위치는 모션(또는 T포즈) 값 그대로 — 상하 bob 없음(발 고정).
            if (_hasHipsT || _hasMotionHips)
                ((INormalizedPoseApplicable)rig).SetRawHipsPosition(_hasMotionHips ? _motionHips : _sinkHipsT);
            _hasMotionHips = false;
        }

        /// <summary>마우스 방향을 머리 로컬로 바꿔 HeadAim에 넣고, 결과 요/피치를 가슴·목·머리에 비율대로 곱한다. UniVRM LookAt(눈동자) 프록시도 같은 방향에 둔다.
        /// 시선 추적이 꺼지면(설정·창 열림) 정면으로 돌아온다.</summary>
        void ApplyHeadAim(Vrm10RuntimeControlRig rig, float dt)
        {
            var settings = SettingsService.Current;
            bool enabled = (settings == null || settings.character.lookTarget) && _lookTarget != null && _lookTarget.IsActive();
            _aim.SetEnabled(enabled);
            var head = _vrm.Humanoid != null ? _vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 local = Vector3.zero;
            if (enabled && head != null)
            {
                var cam = Cam;
                var onPlane = _lookTarget.GetPosition();                       // 캐릭터 평면 위 마우스 점(카메라 무관하게 화면 위치로 환산해 쓴다)
                Vector3 worldDir;
                if (cam != null)
                {
                    // Live2D처럼 화면 오프셋 → 각도: 머리에서 마우스까지 화면 절반 폭/높이 이동 = 최대각(요 30·피치 20). 카메라 거리/FOV·빌보드 요와 무관.
                    var hs = cam.WorldToScreenPoint(head.position);
                    var ms = cam.WorldToScreenPoint(onPlane);
                    float sx = Mathf.Clamp((ms.x - hs.x) / (Screen.width * 0.5f), -1f, 1f);
                    float sy = Mathf.Clamp((ms.y - hs.y) / (Screen.height * 0.5f), -1f, 1f);
                    var camSpace = new Vector3(sx * Mathf.Tan(HeadAim.MaxYaw * Mathf.Deg2Rad), sy * Mathf.Tan(HeadAim.MaxPitch * Mathf.Deg2Rad), -1f);   // 카메라 공간: 캐릭터는 카메라(-z) 쪽을 본다
                    worldDir = (cam.transform.rotation * camSpace).normalized;
                }
                else worldDir = (onPlane - head.position).normalized;
                _lookProxy.position = head.position + worldDir * LookProxyDistance;
                local = _vrm.transform.InverseTransformDirection(worldDir);   // 모델 로컬(정면 +Z) — 빌보드/사용자 요가 들어간 인스턴스 축 기준
            }
            else if (head != null)
            {
                _lookProxy.position = head.position + _vrm.transform.forward * 5f;   // 정면 5m
            }
            _aim.Update(local, dt);
            float pitch = _aim.Pitch + _aim.NodPitch;
            // 상체 요: 가슴 본은 모션·호흡이 정한 회전 위에 요를 곱한다
            var chestBone = rig.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            var chestT = rig.GetBoneTransform(chestBone);
            if (chestT != null) chestT.localRotation = chestT.localRotation * Quaternion.Euler(0f, _aim.Yaw * BodyShare, 0f);
            // 컨트롤 본: X 양수 = 아래를 봄 → 위(양수 pitch)를 보려면 -pitch. 모션의 목·머리 회전 위에 조준을 곱한다.
            Mul(rig, HumanBodyBones.Neck, Quaternion.Euler(-pitch * NeckShare, _aim.Yaw * NeckShare, 0f));
            Mul(rig, HumanBodyBones.Head, Quaternion.Euler(-pitch * HeadShare, _aim.Yaw * HeadShare, 0f));
        }

        /// <summary>표정 가중치 쓰기: 감정 크로스페이드(합성 키 분해 포함) → 지난 프레임 키 중 빠진 것 0으로 → blink → 오디오 RMS 립싱크(aa).</summary>
        void ApplyExpressions(float dt)
        {
            var ex = _vrm.Runtime.Expression;
            _fader.Step(dt);
            _live.Clear(); _acc.Clear();
            AccumulateEmotion(_fader.Current, _fader.CurrentWeight);
            AccumulateEmotion(_fader.Previous, _fader.PreviousWeight);
            foreach (var kv in _acc) { ex.SetWeight(kv.Key, Mathf.Min(1f, kv.Value)); _live.Add(kv.Key); }
            foreach (var k in _touched) if (!_live.Contains(k)) ex.SetWeight(k, 0f);
            _touched.Clear(); foreach (var k in _live) _touched.Add(k);

            if (_keyCache.TryGetValue("blink", out var blink)) ex.SetWeight(blink, _blink.Step(dt));

            float rms = 0f;
            if (_audio != null && _audio.isPlaying)
            {
                _audio.GetOutputData(_samples, 0);
                double sum = 0; for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                rms = (float)Math.Sqrt(sum / _samples.Length);
            }
            _lip.Update(rms, dt);
            if (_keyCache.TryGetValue("aa", out var aa)) ex.SetWeight(aa, _lip.Value);
        }

        /// <summary>표정 키 1개의 가중치를 성분별로 모은다 — 합성 키(<see cref="VrmSyntheticExpressions"/>)는 레시피 성분에 나눠 주고,
        /// 현재/이전 표정이 같은 성분을 공유하면 합산한다(적용 시 1로 클램프).</summary>
        void AccumulateEmotion(string key, float weight)
        {
            if (string.IsNullOrEmpty(key) || weight <= 0f) return;
            if (VrmSyntheticExpressions.TryGetRecipe(key, out var recipe))
            {
                foreach (var (k, f) in recipe)
                    if (_keyCache.TryGetValue(k, out var ek)) _acc[ek] = (_acc.TryGetValue(ek, out var v) ? v : 0f) + f * weight;
                return;
            }
            if (_keyCache.TryGetValue(key, out var e)) _acc[e] = (_acc.TryGetValue(e, out var v0) ? v0 : 0f) + weight;
        }

        /// <summary>컨트롤 본의 로컬 회전을 대입(본이 없으면 무시).</summary>
        static void Set(Vrm10RuntimeControlRig rig, HumanBodyBones bone, Quaternion q)
        {
            var t = rig.GetBoneTransform(bone);
            if (t != null) t.localRotation = q;
        }

        /// <summary>컨트롤 본의 로컬 회전에 q를 곱한다(기존 모션·호흡 위에 얹기, 본이 없으면 무시).</summary>
        static void Mul(Vrm10RuntimeControlRig rig, HumanBodyBones bone, Quaternion q)
        {
            var t = rig.GetBoneTransform(bone);
            if (t != null) t.localRotation = t.localRotation * q;
        }

        /// <summary>인스턴스 파괴 시 Unbind — LookAt 프록시 회수·모션 정지.</summary>
        void OnDestroy() => Unbind();
    }
}
