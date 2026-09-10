using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 실제 Lucia 모델로 SDK 프레임 파이프라인(Update 복원 → LateUpdate 체인 → OnModelUpdate)을 흉내 내어
    /// "표정이 끝난 뒤 눈이 감긴 채 남는가"를 검증한다(2026-09-09 실측 결함: 표정이 켜진 채 RebuildExpressions가
    /// 체인 밖에서 OnLateUpdate를 불러 표정값이 ParameterStore 기준선에 굽혔다 → 눈 감김 영구 잔류).
    /// </summary>
    public class ExpressionEyeSimTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _c;
        MethodInfo _modelUpdate, _modelOnModelUpdate;
        FieldInfo _playing, _lastIdx;
        MethodInfo _startExpr;
        CubismUpdateController _upd;
        List<ICubismUpdatable> _chain;
        CubismEyeBlinkController _blink;
        CubismParameter _eyeL, _eyeR, _p74;

        [SetUp] public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-eyesim-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(CharacterLoader.TryLoadSync(lib.Get(CharacterPaths.DefaultId), new LoaderContext { Parent = _parent.transform }, out _c, out err), err);

            const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
            _modelUpdate = typeof(CubismModel).GetMethod("Update", F);
            _modelOnModelUpdate = typeof(CubismModel).GetMethod("OnModelUpdate", F);
            _playing = typeof(CubismExpressionController).GetField("_playingExpressions", F);
            _lastIdx = typeof(CubismExpressionController).GetField("_lastExpressionIndex", F);
            _startExpr = typeof(CubismExpressionController).GetMethod("StartExpression", F);
            Assert.IsNotNull(_lastIdx); Assert.IsNotNull(_startExpr);
            Assert.IsNotNull(_modelUpdate); Assert.IsNotNull(_modelOnModelUpdate); Assert.IsNotNull(_playing);

            _upd = _c.Root.GetComponent<CubismUpdateController>();
            Assert.IsNotNull(_upd);
            // EditMode의 UpdateController.Refresh는 NeedsUpdateOnEditing=false인 컴포넌트(표정·저장소·깜빡임…)를 체인에서 뺀다 —
            // 플레이 모드와 같은 체인을 테스트가 직접 만든다(ExecutionOrder 정렬).
            _chain = _c.Root.GetComponents<ICubismUpdatable>().ToList();
            CubismUpdateExecutionOrder.SortByExecutionOrder(_chain);
            TestContext.WriteLine("chain: " + string.Join(" > ", _chain.Select(u => u.GetType().Name + "@" + u.ExecutionOrder)));
            _blink = _c.Root.GetComponent<CubismEyeBlinkController>();
            Assert.IsNotNull(_blink);
            _blink.Refresh();
            // EditMode에선 OnEnable/Start가 안 돈다 — 표정 컨트롤러의 _model을 직접 채운다(플레이 모드 OnEnable과 동일)
            typeof(CubismExpressionController).GetField("_model", F).SetValue(_c.Expression, _c.Model);
            var pose = _c.Root.GetComponent<Live2D.Cubism.Framework.Pose.CubismPoseController>();
            if (pose != null) pose.Refresh();
            // Start()가 안 돈 컴포넌트들의 HasUpdateController를 체인 기준으로 맞춘다
            foreach (var u in _c.Root.GetComponents<ICubismUpdatable>()) u.HasUpdateController = true;
            _c.Driver.HasUpdateController = true;

            _eyeL = _c.Model.Parameters.First(p => p.Id == "ParamEyeLOpen");
            _eyeR = _c.Model.Parameters.First(p => p.Id == "ParamEyeROpen");
            _p74 = _c.Model.Parameters.First(p => p.Id == "Param74");
        }

        [TearDown] public void TearDown()
        {
            _c?.Dispose(); if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        /// <summary>1프레임: Update(복원) → 표정 시간 진행 → LateUpdate 체인 → 코어 쓰기.</summary>
        void Frame(float dt, float eyeOpening = 1f)
        {
            UpdateLikePlayer();
            AdvanceExpressionTime(dt);
            _blink.EyeOpening = eyeOpening;
            RunChain();
            _modelOnModelUpdate.Invoke(_c.Model, null);
        }

        /// <summary>CubismModel.Update + 기준선 복원 — SDK 5-r.4는 에디터 비플레이에서 Update의 복원을 건너뛴다(CubismEditModeFrame).</summary>
        void UpdateLikePlayer()
        {
            _modelUpdate.Invoke(_c.Model, null);
            CubismEditModeFrame.RestoreLikePlayer(_c.Model);
        }

        void RunChain() { foreach (var u in _chain) u.OnLateUpdate(); }

        /// <summary>EditMode의 Time.deltaTime은 0 — 플레이 모드처럼 "첫 프레임에도 dt만큼 진행"되게 StartExpression을 먼저 돌리고 시간을 더한다.</summary>
        void AdvanceExpressionTime(float dt)
        {
            if (_c.Expression.CurrentExpressionIndex != (int)_lastIdx.GetValue(_c.Expression)) _startExpr.Invoke(_c.Expression, null);
            var list = (List<CubismPlayingExpression>)_playing.GetValue(_c.Expression);
            foreach (var pe in list) pe.ExpressionUserTime += dt;
        }

        string Snap() => $"eyeL={_eyeL.Value:F3} eyeR={_eyeR.Value:F3} p74={_p74.Value:F3} playing={((List<CubismPlayingExpression>)_playing.GetValue(_c.Expression)).Count}";

        [Test]
        public void Loading_On_Then_Off_EyeReturnsToBaseline()
        {
            float baseL = _eyeL.Value, baseR = _eyeR.Value;
            TestContext.WriteLine("baseline " + Snap());
            for (int i = 0; i < 30; i++) Frame(1f / 60f);
            TestContext.WriteLine("idle 0.5s " + Snap());

            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Loading];
            for (int i = 0; i < 180; i++) { Frame(1f / 60f); if (i % 30 == 0) TestContext.WriteLine($"loading f{i} " + Snap()); }
            TestContext.WriteLine("loading 3s " + Snap());
            Assert.Less(_eyeL.Value, baseL - 0.2f, "로딩 표정이 눈을 좁혀야 함");

            _c.Expression.CurrentExpressionIndex = -1;
            for (int i = 0; i < 240; i++) { Frame(1f / 60f); if (i % 30 == 0) TestContext.WriteLine($"off f{i} " + Snap()); }
            TestContext.WriteLine("off 4s " + Snap());
            Assert.AreEqual(baseL, _eyeL.Value, 1e-3f, "표정 해제 후 왼눈 기준선 복귀");
            Assert.AreEqual(baseR, _eyeR.Value, 1e-3f, "표정 해제 후 오른눈 기준선 복귀");
            Assert.AreEqual(0f, _p74.Value, 1e-3f, "Param74 복귀");
        }

        [Test]
        public void Loading_WithBlinkDuring_Then_Off_EyeReturnsToBaseline()
        {
            float baseL = _eyeL.Value;
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Loading];
            for (int i = 0; i < 120; i++) Frame(1f / 60f);
            // 깜빡임 3프레임(감김)
            for (int i = 0; i < 3; i++) Frame(1f / 60f, 0f);
            TestContext.WriteLine("during blink " + Snap());
            for (int i = 0; i < 60; i++) Frame(1f / 60f);
            TestContext.WriteLine("after blink " + Snap());
            _c.Expression.CurrentExpressionIndex = -1;
            for (int i = 0; i < 240; i++) Frame(1f / 60f);
            TestContext.WriteLine("off 4s " + Snap());
            Assert.AreEqual(baseL, _eyeL.Value, 1e-3f, "깜빡임을 겪은 뒤에도 기준선 복귀");
        }

        [Test]
        public void Loading_To_Happy_To_Off_Chain()
        {
            float baseL = _eyeL.Value;
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Loading];
            for (int i = 0; i < 120; i++) Frame(1f / 60f);
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Happy];
            for (int i = 0; i < 20; i++) Frame(1f / 60f);   // 페이드 도중에
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Sad];
            for (int i = 0; i < 120; i++) Frame(1f / 60f);
            _c.Expression.CurrentExpressionIndex = -1;
            for (int i = 0; i < 240; i++) Frame(1f / 60f);
            TestContext.WriteLine("chain off " + Snap());
            Assert.AreEqual(baseL, _eyeL.Value, 1e-3f, "연속 전환 뒤 기준선 복귀");
        }

        [Test]
        public void MotionEnded_Then_LoadingOff_EyeReturnsToBaseline()
        {
            float baseL = _eyeL.Value;
            // 대기 모션 1회 재생(비루프) → 끝난 뒤 마지막 프레임 유지 상태에서 표정 on/off
            var clip = _c.Motions["motion2.motion3.json"];
            float now = Time.time;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            for (int i = 0; i < 30; i++) Frame(1f / 60f);
            TestContext.WriteLine($"motion playing(Time.time={Time.time:F2}) " + Snap() + " queue=" + _c.Driver.Player.Queue.Count);
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Loading];
            for (int i = 0; i < 120; i++) Frame(1f / 60f);
            TestContext.WriteLine("loading " + Snap());
            _c.Expression.CurrentExpressionIndex = -1;
            for (int i = 0; i < 240; i++) Frame(1f / 60f);
            TestContext.WriteLine("off " + Snap());
            Assert.AreEqual(baseL, _eyeL.Value, 1e-2f, "모션 유지 중 표정 해제 후 복귀");
        }

        /// <summary>
        /// 모션 시각을 직접 진행시키는 프레임 — EditMode의 Time.time은 멈춰 있어 드라이버의 Player.Update(Time.time)로는 모션이 t=0에 머문다.
        /// 체인에서 드라이버 자리(100)에 Player.Update(simNow)를 대신 넣는다(나머지는 Frame과 동일).
        /// </summary>
        void FrameAt(float simNow, float dt)
        {
            UpdateLikePlayer();
            AdvanceExpressionTime(dt);
            _blink.EyeOpening = 1f;
            foreach (var u in _chain)
            {
                if (u is CubismMotionDriver drv) drv.Player.Update(simNow, drv);
                else u.OnLateUpdate();
            }
            _modelOnModelUpdate.Invoke(_c.Model, null);
        }

        /// <summary>
        /// 2026-09-10 실측 결함: 대기 모션 도중 설정창을 열면(StopMotion → StopAll) 입 벌림·눈 감김이 그 순간 값으로 굳어 다음 모션까지 남았다.
        /// 정지는 FadeOutAll로 클립 끝값(대기 모션은 중립)으로 페이드 복귀해야 한다.
        /// </summary>
        [Test]
        public void FadeOutAll_MidIdleMotion_FaceReturnsToClipEnd()
        {
            var mouthCtrl = _c.Root.GetComponent<Live2D.Cubism.Framework.MouthMovement.CubismMouthController>();
            if (mouthCtrl != null) mouthCtrl.MouthOpening = 0f;   // 테스트엔 오디오 입력이 없어 기본 1이 그대로 더해진다 — 립싱크 무음으로
            var mouth = _c.Model.Parameters.First(p => p.Id == "ParamMouthOpenY");
            var clip = _c.Motions["motion3.motion3.json"];   // 0.3~2.6s 입 벌림(1.0)·0.35~4.1s 눈 감김 — 실측 스크린샷과 같은 구간
            const float dt = 1f / 60f; float now = 100f;
            _c.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, now);
            // 1.0s 지점 = 입 벌림 1.0·눈 감김 구간(실측 스크린샷 상태)
            for (int i = 0; i < 60; i++) { now += dt; FrameAt(now, dt); }
            TestContext.WriteLine($"mid-motion 1.0s mouth={mouth.Value:F3} eyeL={_eyeL.Value:F3}");
            Assert.Greater(mouth.Value, 0.9f, "대기 모션 1.0s에 입이 벌어져 있어야 함(전제)");
            Assert.Less(_eyeL.Value, 0.1f, "대기 모션 1.0s에 눈이 감겨 있어야 함(전제)");

            _c.Driver.Player.FadeOutAll(now);                 // = 설정창 열기(EmotialController.StopMotion)
            for (int i = 0; i < 120; i++) { now += dt; FrameAt(now, dt); }   // FadeOut 1s + 여유
            TestContext.WriteLine($"after stop+2s mouth={mouth.Value:F3} eyeL={_eyeL.Value:F3} queue={_c.Driver.Player.Queue.Count}");
            Assert.AreEqual(0f, mouth.Value, 1e-2f, "정지 뒤 입은 클립 끝값(닫힘)으로 복귀");
            Assert.AreEqual(1f, _eyeL.Value, 1e-2f, "정지 뒤 눈은 클립 끝값(뜸)으로 복귀");
            Assert.AreEqual(0, _c.Driver.Player.Queue.Count);
        }

        [Test]
        public void RebuildExpressions_WhileLoadingActive_DoesNotLeakIntoBaseline()
        {
            float baseL = _eyeL.Value;
            _c.Expression.CurrentExpressionIndex = _c.SlotToIndex[EmotionSlots.Loading];
            for (int i = 0; i < 120; i++) Frame(1f / 60f);
            // 매핑 창 경로: Update 단계(복원 직후·150 저장 전)에서 재빌드 → OnLateUpdate 수동 호출.
            // 시작 캐릭터(GameManager.Awake에서 로드)는 CubismModel.Update가 EventSystem.Update보다 먼저 돌아 정확히 이 순서가 된다.
            UpdateLikePlayer();
            CharacterLoader.RebuildExpressions(_c);
            TestContext.WriteLine("right after rebuild " + Snap());
            AdvanceExpressionTime(1f / 60f);
            _blink.EyeOpening = 1f;
            RunChain();
            _modelOnModelUpdate.Invoke(_c.Model, null);
            for (int i = 0; i < 240; i++) Frame(1f / 60f);
            TestContext.WriteLine("after rebuild+4s " + Snap());
            TestContext.WriteLine($"leak = {baseL - _eyeL.Value:F3}");
            Assert.AreEqual(baseL, _eyeL.Value, 1e-3f, "재빌드 후 기준선 복귀(누출 없음)");
        }
    }
}
