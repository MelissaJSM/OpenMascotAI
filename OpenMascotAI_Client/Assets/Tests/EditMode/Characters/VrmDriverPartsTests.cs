using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class VrmDriverPartsTests
    {
        [Test]
        public void ExpressionFader_CrossFadesOver03s_AndClears()
        {
            var f = new ExpressionFader();
            f.SetTarget("happy");
            f.Step(0.15f);
            Assert.AreEqual("happy", f.Current); Assert.AreEqual(0.5f, f.CurrentWeight, 1e-4f);
            f.Step(0.3f);
            Assert.AreEqual(1f, f.CurrentWeight, 1e-4f);
            f.SetTarget("sad");                                   // 이전 happy는 1→0
            Assert.AreEqual("happy", f.Previous); Assert.AreEqual(1f, f.PreviousWeight, 1e-4f); Assert.AreEqual(0f, f.CurrentWeight);
            f.Step(0.15f);
            Assert.AreEqual(0.5f, f.PreviousWeight, 1e-4f); Assert.AreEqual(0.5f, f.CurrentWeight, 1e-4f);
            f.Step(0.2f);
            Assert.AreEqual("", f.Previous);                       // 다 빠지면 비운다
            f.SetTarget("");                                       // 해제
            f.Step(0.3f);
            Assert.AreEqual("", f.Current); Assert.AreEqual(0f, f.PreviousWeight, 1e-4f);
            f.SetTarget("sad"); f.SetTarget("sad");                // 같은 키 재지정은 무시(리셋 안 함)
            f.Step(0.3f); Assert.AreEqual(1f, f.CurrentWeight, 1e-4f);
        }

        [Test]
        public void BlinkTimer_ClosesThenOpens_WithDeterministicRandom()
        {
            var b = new BlinkTimer(() => 0.5f);                    // 편차 0 → 간격 = 평균 2.5s
            float w = 0f;
            for (float t = 0; t < 2.4f; t += 0.1f) w = b.Step(0.1f);
            Assert.AreEqual(0f, w, 1e-4f);
            b.Step(0.1f);                                          // 2.5s 도달 → 감기 시작
            var closing = b.Step(0.03f);
            Assert.Greater(closing, 0.3f);                         // 감기 0.06s 중 절반
            var closed = b.Step(0.03f);
            Assert.AreEqual(1f, closed, 1e-3f);
            var opening = b.Step(0.05f);                           // 뜨기 0.1s 중 절반
            Assert.AreEqual(0.5f, opening, 0.05f);
            var open = b.Step(0.06f);
            Assert.AreEqual(0f, open, 1e-3f);
        }

        [Test]
        public void LipSyncLevel_ScalesByGain_ClampsAndSmooths()
        {
            var l = new LipSyncLevel();
            Assert.AreEqual(0f, l.Value);
            l.Update(0.25f, 10f);                                  // rms 0.25 × Gain 2 = 0.5, 큰 dt → 거의 수렴
            Assert.AreEqual(0.5f, l.Value, 0.02f);
            l.Update(5f, 10f);
            Assert.AreEqual(1f, l.Value, 0.02f);                   // 클램프
            l.Update(0f, 0.01f);
            Assert.Greater(l.Value, 0.5f);                         // 짧은 dt → 천천히 내려감
        }

        [Test]
        public void HeadAim_ClampsAndDamps_NodAddsPitch()
        {
            var a = new HeadAim();
            // 정면 2m 앞, 오른쪽 5m(=68°) → 요 30° 클램프
            a.Update(new Vector3(5f, 0f, 2f), 10f);                // 큰 dt → 수렴
            Assert.AreEqual(30f, a.Yaw, 0.5f);
            Assert.AreEqual(0f, a.Pitch, 0.5f);
            a.Update(new Vector3(0f, 10f, 2f), 10f);               // 위 → 피치 +20 클램프(위를 보면 양수)
            Assert.AreEqual(20f, a.Pitch, 0.5f);
            a.Update(Vector3.zero, 10f);                            // 타깃 없음/정면 → 0
            a.SetEnabled(false); a.Update(new Vector3(5f, 0f, 2f), 10f);
            Assert.AreEqual(0f, a.Yaw, 0.5f);                      // 끄면 정면
            a.SetEnabled(true);
            a.Update(new Vector3(5f, 0f, 2f), 0.016f);
            Assert.Less(a.Yaw, 15f);                               // 한 프레임엔 절반도 못 감(댐핑)
            a.TriggerNod();
            a.Update(Vector3.zero, 0.2f);                          // 끄덕 0.4s 중 정점
            Assert.Less(a.NodPitch, -8f);
            a.Update(Vector3.zero, 0.3f);
            Assert.AreEqual(0f, a.NodPitch, 1e-3f);                // 끝나면 0
        }

        [Test]
        public void BreathingLayer_IsPeriodicAndBounded()
        {
            // 진폭·곡선 자체는 BreathingLayerTests가 본다. 여기선 주기성과 상한만 — 2026-08-19 변경:
            // 대칭 사인 ±1°에서 비대칭 곡선 ±3°로 올렸다(±1~2°는 실모델에서 거의 안 보인다는 실측 피드백).
            var b = new BreathingLayer();
            var s0 = b.Sample(0f); var s2 = b.Sample(4f);   // 0.25Hz → 4s 주기
            Assert.AreEqual(s0.ChestPitchDeg, s2.ChestPitchDeg, 1e-3f);
            Assert.AreEqual(s0.SpinePitchDeg, s2.SpinePitchDeg, 1e-3f);
            Assert.AreEqual(-BreathingLayer.ChestAmpDeg, s0.ChestPitchDeg, 1e-3f);       // 위상 0 = 날숨 끝(최저)
            var s1 = b.Sample(1f);                                                       // 위상 0.25 — 들숨 도중
            Assert.AreEqual(BreathingLayer.ChestAmpDeg * BreathingLayer.BreathCurve(0.25f), s1.ChestPitchDeg, 1e-3f);
            Assert.LessOrEqual(Mathf.Abs(s1.SpinePitchDeg), BreathingLayer.SpineAmpDeg + 1e-6f);
            Assert.LessOrEqual(Mathf.Abs(b.Sample(2.7f).SwayYawDeg), BreathingLayer.SwayYawAmp + 1e-6f);
        }

        [Test]
        public void VrmSceneLight_RestoresAmbientOnlyWhenLastUserReleases()
        {
            VrmSceneLight.RestoreAmbient();   // 다른 테스트 잔재 정리
            var prevMode = UnityEngine.RenderSettings.ambientMode; var prevColor = UnityEngine.RenderSettings.ambientLight;
            var parent = new GameObject("p");
            try
            {
                var a = VrmSceneLight.Create(parent.transform, 1f);
                var b = VrmSceneLight.Create(parent.transform, 1f);   // 교체 중: 새 캐릭터 조명이 먼저 생김
                Assert.AreEqual(2, VrmSceneLight.Users);
                Assert.AreEqual(UnityEngine.Rendering.AmbientMode.Flat, UnityEngine.RenderSettings.ambientMode);
                VrmSceneLight.Release();                                 // 옛 캐릭터 Dispose
                Assert.AreEqual(UnityEngine.Rendering.AmbientMode.Flat, UnityEngine.RenderSettings.ambientMode);   // 아직 새 캐릭터가 씀
                Assert.AreEqual(VrmSceneLight.AmbientColor, UnityEngine.RenderSettings.ambientLight);
                VrmSceneLight.Release();
                Assert.AreEqual(0, VrmSceneLight.Users);
                Assert.AreEqual(prevMode, UnityEngine.RenderSettings.ambientMode);
                Assert.AreEqual(prevColor, UnityEngine.RenderSettings.ambientLight);
                Object.DestroyImmediate(a); Object.DestroyImmediate(b);
            }
            finally { Object.DestroyImmediate(parent); VrmSceneLight.RestoreAmbient(); }
        }

        [Test]
        public void VrmDriver_YawToward_TurnsBodyTowardViewer()
        {
            var eye = new Vector3(0f, 0f, -6.5488f);
            Assert.AreEqual(0f, VrmDriver.YawToward(Vector3.zero, eye), 1e-3f);
            Assert.Less(VrmDriver.YawToward(new Vector3(-1.5f, 0f, 0f), eye), -10f);   // 왼쪽 끝 → 오른쪽(중앙)으로 돌아봄(음수)
            Assert.Greater(VrmDriver.YawToward(new Vector3(1.5f, 0f, 0f), eye), 10f);
            Assert.AreEqual(-12.9f, VrmDriver.YawToward(new Vector3(-1.5f, 0f, 0f), eye), 0.1f);   // atan(1.5/6.5488)
            Assert.AreEqual(0f, VrmDriver.YawToward(eye, eye), 1e-3f);
        }
    }
}
