using System;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using ProjectLucia.Vrma;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class VrmaPoseTests
    {
        [Test]
        public void Rest_MatchesRuntimeRestPose()
        {
            var p = VrmaPose.Rest();
            Assert.AreEqual(new Vector3(0f, 0f, VrmDriver.RestUpperArmDeg), p.Get(HumanBodyBones.LeftUpperArm));
            Assert.AreEqual(new Vector3(0f, 0f, VrmDriver.RestLowerArmDeg), p.Get(HumanBodyBones.LeftLowerArm));
            Assert.AreEqual(new Vector3(0f, 0f, -VrmDriver.RestUpperArmDeg), p.Get(HumanBodyBones.RightUpperArm));
            Assert.AreEqual(new Vector3(0f, 0f, -VrmDriver.RestLowerArmDeg), p.Get(HumanBodyBones.RightLowerArm));
            Assert.AreEqual(Vector3.zero, p.Get(HumanBodyBones.Head));
            Assert.AreEqual(Vector3.zero, p.HipsOffset);
            Assert.AreEqual(4, p.Rotations.Count(), "Rest()는 팔 4본만 채워야 한다");
        }

        [Test]
        public void Set_OverwritesAndIsChainable()
        {
            var p = VrmaPose.Rest()
                .Set(HumanBodyBones.Head, pitch: -3f, yaw: 12f)
                .Set(HumanBodyBones.LeftUpperArm, roll: -70f);
            Assert.AreEqual(new Vector3(-3f, 12f, 0f), p.Get(HumanBodyBones.Head));
            Assert.AreEqual(-70f, p.Get(HumanBodyBones.LeftUpperArm).z, 1e-4f);
        }

        [Test]
        public void Set_UnsuppliedAxis_PreservesExistingRoll()
        {
            // Rest()가 심어 놓은 roll(62°)이 pitch만 지정한 Set 호출로 사라지면 안 된다.
            var p = VrmaPose.Rest().Set(HumanBodyBones.LeftUpperArm, pitch: 8f);
            var v = p.Get(HumanBodyBones.LeftUpperArm);
            Assert.AreEqual(8f, v.x, 1e-4f, "지정한 pitch는 반영");
            Assert.AreEqual(VrmDriver.RestUpperArmDeg, v.z, 1e-4f, "지정하지 않은 roll은 유지");
        }

        [Test]
        public void Set_UnsuppliedAxis_PreservesExistingPitch()
        {
            var p = new VrmaPose()
                .Set(HumanBodyBones.Head, pitch: 5f)
                .Set(HumanBodyBones.Head, roll: -20f);
            var v = p.Get(HumanBodyBones.Head);
            Assert.AreEqual(5f, v.x, 1e-4f, "이전에 지정한 pitch는 유지");
            Assert.AreEqual(-20f, v.z, 1e-4f, "새로 지정한 roll은 반영");
        }

        [Test]
        public void Set_PositionalThreeAxisArgs_ReplacesAllThree()
        {
            // Task 3의 SampleAt이 의존하는 형태: Set(bone, v.x, v.y, v.z) 위치 인자 호출은
            // 세 축 전부를 교체한다(병합 아님) — nullable 전환 후에도 그대로 유지되어야 한다.
            var seed = new Vector3(11f, 22f, 33f);
            var p = VrmaPose.Rest().Set(HumanBodyBones.LeftUpperArm, seed.x, seed.y, seed.z);
            Assert.AreEqual(seed, p.Get(HumanBodyBones.LeftUpperArm));
        }

        [Test]
        public void Fingers_CurlsAllThreeJointsOfFiveDigits()
        {
            var p = VrmaPose.Rest().Fingers(right: false, curlDeg: 30f);
            int first = (int)HumanBodyBones.LeftThumbProximal;
            for (int i = 0; i < 15; i++)
            {
                var bone = (HumanBodyBones)(first + i);
                Assert.AreEqual(30f, p.Get(bone).z, 1e-4f, $"{bone}의 roll이 curlDeg여야 한다");
            }
            Assert.AreEqual(Vector3.zero, p.Get(HumanBodyBones.RightIndexProximal), "반대손은 그대로");
        }

        [Test]
        public void Clone_IsIndependent()
        {
            var a = VrmaPose.Rest().Set(HumanBodyBones.Head, yaw: 10f);
            var b = a.Clone().Set(HumanBodyBones.Head, yaw: -10f);
            Assert.AreEqual(10f, a.Get(HumanBodyBones.Head).y, 1e-4f);
            Assert.AreEqual(-10f, b.Get(HumanBodyBones.Head).y, 1e-4f);
        }
    }

    public class VrmaBuilderTests
    {
        static VrmaBuilder Simple(float length = 2f)
            => new VrmaBuilder("test", length)
                .Key(0f, p => { })
                .Key(length * 0.5f, p => p.Set(HumanBodyBones.Head, yaw: 20f))
                .Key(length, p => { });

        [Test]
        public void StartsAndEndsAtRestPose()
        {
            var b = Simple();
            var rest = VrmaPose.Rest();
            foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.Hips })
            {
                Assert.AreEqual(rest.Get(bone), b.SampleAt(0f).Get(bone), "시작 " + bone);
                AssertVectorClose(rest.Get(bone), b.SampleAt(b.Length).Get(bone), 1e-3f, "끝 " + bone);
            }
        }

        [Test]
        public void Length_IncludesMaxLag()
        {
            var b = Simple(2f).Lag(HumanBodyBones.Head, 0.15f).Lag(HumanBodyBones.Chest, 0.08f);
            Assert.AreEqual(2.15f, b.Length, 1e-4f);
        }

        [Test]
        public void Lag_DelaysBoneByItsLagSeconds()
        {
            var noLag = Simple(2f);
            var lagged = Simple(2f).Lag(HumanBodyBones.Head, 0.3f);
            // 지연된 본은 0.3초 앞선 시각의 값과 같아야 한다.
            Assert.AreEqual(noLag.SampleAt(0.7f).Get(HumanBodyBones.Head).y,
                            lagged.SampleAt(1.0f).Get(HumanBodyBones.Head).y, 1e-3f);
        }

        [Test]
        public void Lag_DoesNotAffectUnlaggedBones()
        {
            var lagged = Simple(2f).Lag(HumanBodyBones.Head, 0.3f);
            var plain = Simple(2f);
            Assert.AreEqual(plain.SampleAt(0.8f).Get(HumanBodyBones.LeftUpperArm).z,
                            lagged.SampleAt(0.8f).Get(HumanBodyBones.LeftUpperArm).z, 1e-4f);
        }

        [Test]
        public void Noise_IsDeterministic_AndVanishesAtBothEnds()
        {
            var b = Simple(2f).Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            Assert.AreEqual(b.SampleAt(0.9f).Get(HumanBodyBones.Head).y,
                            b.SampleAt(0.9f).Get(HumanBodyBones.Head).y, 0f);
            var rest = VrmaPose.Rest();
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(0f).Get(HumanBodyBones.Head), 1e-3f, "시작");
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(b.Length).Get(HumanBodyBones.Head), 1e-3f, "끝");
        }

        [Test]
        public void Noise_ActuallyChangesMidClipValues()
        {
            var plain = Simple(2f);
            var noisy = Simple(2f).Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            Assert.AreNotEqual(plain.SampleAt(1.1f).Get(HumanBodyBones.Head).y,
                               noisy.SampleAt(1.1f).Get(HumanBodyBones.Head).y);
        }

        [Test]
        public void FrameCount_Is60FpsOverFullLength()
        {
            var b = Simple(2f);
            Assert.AreEqual(60, b.Fps);
            Assert.AreEqual(121, b.FrameCount);   // 0..120 프레임 = 2.0초
        }

        /// <summary>한계를 일부러 넘기는 클립: 0.15초 만에 머리를 70° 돌렸다 되돌린다.</summary>
        static VrmaBuilder Snap()
            => new VrmaBuilder("snap", 0.3f)
                .Key(0f, p => { })
                .Key(0.15f, p => p.Set(HumanBodyBones.Head, yaw: 70f))
                .Key(0.3f, p => { });

        [Test]
        public void LastFrame_IsNeverBeforeLength()
        {
            // 鲍림이면 마지막 프레임이 최대 0.5/Fps만큼 Length에 못 미쳐, 베이크된 끝 프레임에
            // 잔여 각도(끝 기울기 × 0.5/Fps)가 남는다 — 루프 클립에서 이음새로 보인다.
            // 1.5 + 0.12 = 1.62초는 반올림이면 98프레임(t_last=1.6167, 3.33ms 부족)가 된다.
            var b = new VrmaBuilder("tail", 1.5f)
                .Key(0f, p => { })
                .Key(0.75f, p => p.Set(HumanBodyBones.Head, yaw: 20f))
                .Key(1.5f, p => { })
                .Lag(HumanBodyBones.Head, 0.12f);
            float last = (b.FrameCount - 1) / (float)b.Fps;
            Assert.GreaterOrEqual(last, b.Length, "마지막 프레임은 Length 이상이어야 한다");
            Assert.Less(last - b.Length, 1f / b.Fps, "하지만 한 프레임을 넘게 넘기지는 않는다");
            // 그 마지막 베이크 프레임이 실제로 안식 자세여야 한다.
            AssertVectorClose(VrmaPose.Rest().Get(HumanBodyBones.Head), b.SampleAt(last).Get(HumanBodyBones.Head), 1e-3f, "마지막 프레임");
        }

        [Test]
        public void MaxAngularSpeed_StaysUnderSpringBoneSafeLimit()
        {
            // 급격한 회전은 스프링본(머리카락·꼬리)을 튀게 한다 — 스펙 §9.
            var b = Simple(2f);
            Assert.Less(b.MaxAngularSpeedDegPerSec(), VrmaBuilder.SpringBoneSafeDegPerSec);
        }

        [Test]
        public void MaxAngularSpeed_DetectsAClipThatExceedsTheLimit()
        {
            // 순한 클립이 한계보다 낮다는 것만 보면 0f를 무조건 돌려주는 구현도 통과한다.
            // 게이트가 실제로 잡아낸다는 걸 위반 픽스처로 고정한다 — 카탈로그 47편의 유일한 자동 방어선이다.
            Assert.Greater(Snap().MaxAngularSpeedDegPerSec(), VrmaBuilder.SpringBoneSafeDegPerSec);
        }

        [Test]
        public void MaxAngularSpeed_HasTheExpectedMagnitude()
        {
            // 부호만 보는 비교는 `/ step` 누락·프레임 건너뜀을 못 잡는다. 크기를 고정한다.
            Assert.AreEqual(GentleClipDegPerSec, Simple(2f).MaxAngularSpeedDegPerSec(), 0.5f);
            Assert.AreEqual(SnapClipDegPerSec, Snap().MaxAngularSpeedDegPerSec(), 0.5f);
        }

        // 실측값(참 각속도 지표, 60fps). 보간·샘플링이 바뀌면 이 숫자가 먼저 깨진다.
        const float GentleClipDegPerSec = 26.647f;
        const float SnapClipDegPerSec = 616.461f;

        // --- 계획서에 없던 보강 테스트 ---

        [Test]
        public void Noise_VanishesAtBothEnds_ForLaggedBone()
        {
            // 계획서의 Noise 테스트는 Lag 없는 빌더만 쓴다. 지연 + 노이즈 조합에서
            // t=Length의 안식 자세 계약이 실제로 성립하는지가 진짜 위험 지점이다:
            // 지연된 본은 bt < Length에서 노이즈를 뽑으므로 원노이즈는 0이 아니고,
            // 오직 엔벨로프(비지연 t 기준)만이 0으로 눌러 준다.
            var b = Simple(2f)
                .Lag(HumanBodyBones.Head, 0.3f)
                .Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            var rest = VrmaPose.Rest();
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(0f).Get(HumanBodyBones.Head), 1e-3f, "지연본 시작");
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(b.Length).Get(HumanBodyBones.Head), 1e-3f, "지연본 끝");
            AssertVectorClose(rest.Get(HumanBodyBones.LeftUpperArm), b.SampleAt(b.Length).Get(HumanBodyBones.LeftUpperArm),
                              1e-3f, "비지연본 끝");
        }

        [Test]
        public void LaggedBone_ReachesRestPose_AtEndEvenWithSubMaxLag()
        {
            // 최대 지연보다 작은 지연을 가진 본은 bt > AuthoredLength를 보게 되고,
            // VrmaCurve가 끝값으로 클램프하므로 역시 안식 자세여야 한다.
            var b = Simple(2f)
                .Lag(HumanBodyBones.Head, 0.1f)
                .Lag(HumanBodyBones.LeftUpperArm, 0.4f);
            var rest = VrmaPose.Rest();
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(b.Length).Get(HumanBodyBones.Head), 1e-3f, "작은 지연");
            AssertVectorClose(rest.Get(HumanBodyBones.LeftUpperArm), b.SampleAt(b.Length).Get(HumanBodyBones.LeftUpperArm),
                              1e-3f, "최대 지연");
        }

        [Test]
        public void SampleAt_BeyondLength_ClampsToRestPose()
        {
            // 엔벨로프는 Clamp01이라 t>Length에서 sin(π)=0 → 노이즈가 살아나지 않는다.
            var b = Simple(2f).Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            var rest = VrmaPose.Rest();
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(b.Length + 5f).Get(HumanBodyBones.Head), 1e-3f, "범위 밖");
        }

        [Test]
        public void Key_RejectsOutOfOrderTimes()
        {
            // VrmaCurve.Sample은 시간 오름차순을 전제한다. 저작자가 순서를 어기면
            // 조용히 틀린 클립이 나오느니 즉시 실패하는 편이 낫다.
            var b = new VrmaBuilder("t", 2f).Key(0f, p => { }).Key(1f, p => { });
            Assert.Throws<ArgumentException>(() => b.Key(0.5f, p => { }));
        }

        [Test]
        public void Key_RejectsTimesBeyondAuthoredLength()
        {
            // 저작 길이 뒤의 키는 아무도 보지 못한 채 잘리고, 잘린 지점이 안식 자세가 아니면
            // 클립 끝에서 자세가 튄다. 마지막 키가 정확히 저작 길이인 것은 정상.
            var b = new VrmaBuilder("t", 2f);
            Assert.DoesNotThrow(() => b.Key(2f, p => { }));
            Assert.Throws<ArgumentException>(() => b.Key(2.5f, p => { }));
        }

        [Test]
        public void Key_AllowsDuplicateTimes()
        {
            // 동일 시각 키(스텝 홀드)는 VrmaCurve가 흡수하므로 막지 않는다.
            Assert.DoesNotThrow(() => new VrmaBuilder("t", 2f).Key(1f, p => { }).Key(1f, p => { }));
        }

        [Test]
        public void HipsOffset_IsInterpolatedAcrossKeys()
        {
            var b = new VrmaBuilder("hips", 2f)
                .Key(0f, p => { })
                .Key(1f, p => p.Hips(0.1f, -0.05f))
                .Key(2f, p => { });
            var mid = b.SampleAt(1f).HipsOffset;
            Assert.AreEqual(0.1f, mid.x, 1e-4f);
            Assert.AreEqual(0f, mid.y, 1e-6f, "상하 bob은 런타임 담당이라 항상 0");
            Assert.AreEqual(-0.05f, mid.z, 1e-4f);
            Assert.AreEqual(0f, b.SampleAt(0f).HipsOffset.x, 1e-6f);
        }

        [Test]
        public void SampleAt_IsRepeatable_AfterManyCalls()
        {
            // 내부 캐시/스크래치 재사용이 상태를 오염시키지 않는지 확인한다.
            var b = Simple(2f).Lag(HumanBodyBones.Head, 0.2f).Noise(ampDeg: 2f, freq: 3f, seed: 11);
            var first = b.SampleAt(1.3f).Get(HumanBodyBones.Head);
            for (int i = 0; i < 50; i++) b.SampleAt(i * 0.037f);
            var again = b.SampleAt(1.3f).Get(HumanBodyBones.Head);
            Assert.AreEqual(first, again);
        }

        [Test]
        public void Noise_DiffersPerBoneAndAxis()
        {
            // 전 본에 같은 노이즈를 쓰면 온몸이 같은 방향으로 떨려 부자연스럽다.
            var b = new VrmaBuilder("n", 2f)
                .Key(0f, p => { })
                .Key(1f, p => p.Set(HumanBodyBones.Head, yaw: 10f).Set(HumanBodyBones.Chest, yaw: 10f))
                .Key(2f, p => { })
                .Noise(ampDeg: 3f, freq: 3f, seed: 7);
            var plain = new VrmaBuilder("n", 2f)
                .Key(0f, p => { })
                .Key(1f, p => p.Set(HumanBodyBones.Head, yaw: 10f).Set(HumanBodyBones.Chest, yaw: 10f))
                .Key(2f, p => { });
            var pose = b.SampleAt(1.1f);
            var basePose = plain.SampleAt(1.1f);
            var head = pose.Get(HumanBodyBones.Head) - basePose.Get(HumanBodyBones.Head);
            var chest = pose.Get(HumanBodyBones.Chest) - basePose.Get(HumanBodyBones.Chest);
            Assert.AreNotEqual(head.y, chest.y, "본마다 다른 궤적");
            Assert.AreNotEqual(head.x, head.y, "축마다 다른 궤적");
        }

        [Test]
        public void Lag_RejectsNegativeSeconds()
        {
            // 음수 지연은 t=0에서 미래 포즈를 샘플하게 만들고, _maxLag가 보상해 주지 않아
            // 클립 시작이 안식 자세가 아니게 된다(루프 클립이라면 매 감김마다 점프).
            Assert.Throws<ArgumentException>(() => Simple(2f).Lag(HumanBodyBones.Head, -0.2f));
            Assert.DoesNotThrow(() => Simple(2f).Lag(HumanBodyBones.Head, 0f));
        }

        [Test]
        public void Lag_CalledTwice_UsesLatestValueForLength()
        {
            // 단조 증가 러닝맥스였다면 0.4가 남아 0.3초(18프레임)짜리 죽은 꿀림 구간이 붙는다.
            var b = Simple(2f).Lag(HumanBodyBones.Head, 0.4f).Lag(HumanBodyBones.Head, 0.1f);
            Assert.AreEqual(2.1f, b.Length, 1e-4f);
        }

        [Test]
        public void Constructor_RejectsNonPositiveFpsAndNegativeLength()
        {
            // fps <= 0이면 FrameCount가 1이라 각속도 루프가 한 번도 안 돌고 0f를 돌려준다
            // — 안전 게이트가 조용히 꺼진 채 통과한다.
            Assert.Throws<ArgumentOutOfRangeException>(() => new VrmaBuilder("t", 2f, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new VrmaBuilder("t", 2f, -60));
            Assert.Throws<ArgumentOutOfRangeException>(() => new VrmaBuilder("t", -1f));
        }

        [Test]
        public void UnkeyedBone_HoldsRestValue_MidClip()
        {
            // EnsureCache는 해당 본이 없는 키를 0으로 채운다. 매 Key가 신선한 Rest() 사본을
            // 받지 않으면 팔이 클립 중간에서 0쪽으로 끈려내려간다 — 양 끝만 보는 테스트는 못 잡는다.
            var mid = Simple(2f).SampleAt(1.0f);
            Assert.AreEqual(VrmDriver.RestUpperArmDeg, mid.Get(HumanBodyBones.LeftUpperArm).z, 1e-3f);
            Assert.AreEqual(-VrmDriver.RestUpperArmDeg, mid.Get(HumanBodyBones.RightUpperArm).z, 1e-3f);
            Assert.AreEqual(VrmDriver.RestLowerArmDeg, mid.Get(HumanBodyBones.LeftLowerArm).z, 1e-3f);
        }

        [Test]
        public void Key_AfterSampleAt_RebuildsCache()
        {
            var b = new VrmaBuilder("late", 2f).Key(0f, p => { }).Key(1f, p => p.Set(HumanBodyBones.Head, yaw: 20f));
            Assert.AreEqual(20f, b.SampleAt(1f).Get(HumanBodyBones.Head).y, 1e-3f, "캐시 구축 전");
            b.Key(2f, p => { });   // 키 개수가 바뀜으니 채널 배열도 길어져야 한다
            Assert.AreEqual(20f, b.SampleAt(1f).Get(HumanBodyBones.Head).y, 1e-3f, "재구축 후 중간키");
            AssertVectorClose(VrmaPose.Rest().Get(HumanBodyBones.Head), b.SampleAt(2f).Get(HumanBodyBones.Head), 1e-3f, "새 끝키");
        }

        [Test]
        public void LoopSeam_StartAndEndPosesMatch()
        {
            // 루프하는 유휴 클립이 의지하는 불변식: t=Length에서 t=0으로 감길 때 튀지 않는다.
            var b = Simple(2f).Lag(HumanBodyBones.Head, 0.15f).Noise(ampDeg: 3f, freq: 3f, seed: 5);
            var start = b.SampleAt(0f);
            var end = b.SampleAt(b.Length);
            foreach (var kv in start.Rotations)
                AssertVectorClose(kv.Value, end.Get(kv.Key), 1e-3f, "이음새 " + kv.Key);
        }

        static void AssertVectorClose(Vector3 expected, Vector3 actual, float tol, string label)
        {
            Assert.AreEqual(expected.x, actual.x, tol, label + " x");
            Assert.AreEqual(expected.y, actual.y, tol, label + " y");
            Assert.AreEqual(expected.z, actual.z, tol, label + " z");
        }
    }
}
