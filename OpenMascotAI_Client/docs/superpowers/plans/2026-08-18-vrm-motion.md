# VRM 3D 아바타 2B — `.vrma` 모션 플레이어 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** VRM 캐릭터가 `.vrma`(VRM Animation) 클립을 Live2D 모션과 같은 규칙(대기 랜덤·터치 파츠 그룹·우선순위/페이드/큐)으로 재생한다. 캐릭터 폴더 `.vrma`(매니페스트) → 없으면 앱 동봉 기본 세트 → 그것도 없으면 절차적 끄덕. 절차적 레이어(안식자세·호흡·시선)는 모션 위에 얹힌다.

**Architecture:** `VrmaClip`(UniVRM `VrmAnimationImporter`로 로드한 legacy `Animation` 인스턴스를 시각 t로 샘플링 → `INormalizedPoseProvider/ITPoseProvider`) + `VrmMotionScheduler`(순수 — Live2D `MotionPlayer`의 큐·우선순위·EasingSine 페이드 의미론을 "레이어(클립·시각·가중치)" 목록으로 산출) + `VrmDriver`가 매 프레임 안식 자세 위에 레이어들을 순차 slerp 블렌딩(`Vrm10Retarget`과 같은 힙 스케일 규칙)하고 호흡·시선을 얹은 뒤 `Runtime.Process()`. `LoadedCharacter.VrmMotions`(rel→클립)와 기본 세트(`CharacterPacks/DefaultVrma/{idle,touch}`)를 로더가 채우고 `EmotialController`가 Live2D와 같은 API로 고른다. 포스트빌드 복사는 허용 목록(Lucia·DefaultVrma)만 — RadDoll 등 테스트 자산이 동봉되지 않게.

**Tech Stack:** UniVRM v0.131.2(`AutoGltfFileParser`, `VrmAnimationData`, `VrmAnimationImporter`, `Vrm10AnimationInstance`, `INormalizedPoseProvider`, `ITPoseProvider`, `EuclideanTransform`), NUnit EditMode(`ProjectLucia.Characters.Tests`)

**스펙:** `docs/superpowers/specs/2026-08-17-vrm-avatar-and-camera-meters-design.md` §4.5(터치 모션)·§4.6(모션). **편차**: 기본 세트 위치를 스펙의 exe 옆 `Motions/Vrma/`가 아니라 **`CharacterPacks/DefaultVrma/{idle,touch}/`**(포스트빌드가 이미 CharacterPacks를 복사하고 에디터에선 프로젝트 루트 CharacterPacks를 읽는 기존 규칙 재사용)로 둔다 — 스펙 문구도 이 계획의 마지막 Task에서 정정.

---

**작업 규칙(2A와 동일)** — 브랜치 `vrm-motion`(master `80f5a2ec` 기준, 이미 생성됨). 리포 루트는 홈 디렉터리: `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 **파일 단위 상대 경로로만 `git add`**, `git status`는 경로 한정, commit은 타임아웃 5분 후 `git log --oneline -1`. 새 `.cs`는 Unity가 만든 `.meta`를 함께 add. 작업 트리의 사용자 미커밋 수정 3건(`GUI/FadeControllerUser.cs`·`GUI/IconVisibilityController.cs`·`GUI/SatelliteLayoutEngine.cs`)은 **불가침**. **Unity 에디터가 열려 있으면 닫지 말고 BLOCKED 보고**. 테스트: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests" -testResults "$env:TEMP\lucia-tests-2b-N.xml" -logFile "$env:TEMP\lucia-tests-2b-N.log"`(**`-quit` 금지**, 결과 파일은 매번 새 이름·삭제 명령 금지) → `while (Get-Process Unity -ErrorAction SilentlyContinue) { Start-Sleep 5 }` → XML `<test-run` 줄. 컴파일만: `-batchmode -nographics -quit -projectPath ... -logFile ...` 후 `error CS`. 커밋 `feat(client)/fix(client)/docs(client)` + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. **기준선(2026-08-18)**: 3필터 381/381, Characters 단독 184(= 182 + CharacterUiModel 1 + VrmDriverParts 1; 실행해 실측 기록).

**UniVRM API(v0.131.2 실측)**
- 로드: `using GltfData data = new UniGLTF.AutoGltfFileParser(path).Parse(); var vrmaData = new UniVRM10.VrmAnimationData(data); using var loader = new UniVRM10.VrmAnimationImporter(vrmaData); RuntimeGltfInstance instance = await loader.LoadAsync(new UniGLTF.ImmediateCaller());` → `instance.GetComponent<Vrm10AnimationInstance>()`(`.ControlRig` = `(INormalizedPoseProvider, ITPoseProvider)`, `.ShowBoxMan(bool)`, `.BoxMan` SkinnedMeshRenderer), `instance.GetComponent<Animation>()`(legacy — 클립 1개, `AnimationClip.legacy`; 빌드에서도 재생 가능).
- 샘플링(UniVRM `ITimeControl` 구현과 동일): `foreach (AnimationState s in animation) { state = s; break; } state.speed = 0; state.enabled = true; animation.Play(); … state.time = t; animation.Sample();`
- 리타깃(`Vrm10Retarget.Retarget`): sink `((ITPoseProvider)rig).EnumerateBoneParentPairs()`의 (bone, parent)마다 `source.Pose.GetNormalizedLocalRotation(bone, parent)` → sink `SetNormalizedLocalRotation`(= 컨트롤 본 `localRotation`); 힙: `scaling = sinkTPose.Hips.Translation.y / srcTPose.Hips.Translation.y; delta = src.GetRawHipsPosition() - srcTPose.Hips.Translation; sink.SetRawHipsPosition(sinkTPose.Hips.Translation + delta * scaling)`. `EuclideanTransform`은 `UniGLTF.Utils`, `.Translation`.
- 정리: `RuntimeGltfInstance.Dispose()`(GO+리소스).

**파일 구조**

| 파일 | 역할 |
|---|---|
| Create `Characters/Vrm/Motion/VrmMotionScheduler.cs` | 순수 스케줄러(큐·우선순위·페이드 → 레이어 목록) + `IVrmMotionClip` |
| Create `Characters/Vrm/Motion/VrmaClip.cs` | .vrma 로드/샘플/폐기 래퍼(IVrmMotionClip 구현) |
| Create `Characters/Vrm/Motion/VrmMotionSet.cs` | 캐릭터별 클립 사전 + 기본 세트 로드/선택 규칙 |
| Modify `Characters/CharacterPaths.cs` | `DefaultVrmaDir(packRoot)`, `ShippedPackDirs` 허용 목록 |
| Modify `Editor/CharacterPackPostBuild.cs` | 허용 목록만 복사 |
| Modify `Characters/CharacterLoader.cs` | `LoadedCharacter.VrmMotions`, Dispose, `RebuildMotions` VRM 분기 |
| Modify `Characters/Vrm/VrmCharacterLoader.cs` | 로드 후 모션 세트 구성 |
| Modify `Characters/Vrm/VrmDriver.cs` | 모션 블렌딩 파이프라인·`PlayMotion/StopAll/IsMotionPlaying` |
| Modify `Live2D/EmotialController.cs` | VRM 터치/대기/정지 분기 |
| Modify `GUI/CharacterUi/CharacterMappingController.cs` | 모션 미리보기 VRM 분기(최소) |
| Tests `Assets/Tests/EditMode/Characters/{VrmMotionSchedulerTests,VrmMotionSetTests,VrmaClipTests}.cs` | 순수 테스트 + .vrma 조건부 |

---

### Task 1: `VrmMotionScheduler` — 순수 스케줄러

**Files:** Create `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs`; Test `Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;

namespace ProjectLucia.Characters.Tests
{
    sealed class FakeClip : IVrmMotionClip
    {
        public string Name { get; set; } = "c";
        public float Length { get; set; } = 2f;
        public float FadeInTime { get; set; } = 0.5f;
        public float FadeOutTime { get; set; } = 0.5f;
    }

    public class VrmMotionSchedulerTests
    {
        static readonly float Eps = 1e-4f;

        [Test]
        public void Play_RefusesLowerOrEqualPriority_ForceAlwaysWins()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a" }; var b = new FakeClip { Name = "b" };
            Assert.IsTrue(s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f));
            Assert.IsFalse(s.Play(b, VrmMotionPriority.Idle, false, 1f, 0.1f));    // 같은 우선순위 거부
            Assert.IsTrue(s.Play(b, VrmMotionPriority.Normal, false, 1f, 0.1f));
            Assert.IsFalse(s.Play(a, VrmMotionPriority.Idle, false, 1f, 0.2f));
            Assert.IsTrue(s.Play(a, VrmMotionPriority.Force, false, 1f, 0.2f));    // Force는 항상
            Assert.AreEqual(3, s.Queue.Count);
        }

        [Test]
        public void SingleMotion_LayerWeightOne_TimeAdvances_NoFadeInBlend()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 2f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 10f);
            var layers = s.Update(10.25f);                 // 페이드인 구간이어도 단일 모션은 가중치 1(원값) — Live2D MotionPlayer 규약
            Assert.AreEqual(1, layers.Count);
            Assert.AreSame(a, layers[0].Clip); Assert.AreEqual(0.25f, layers[0].Time, Eps); Assert.AreEqual(1f, layers[0].Weight, Eps);
        }

        [Test]
        public void NonLoop_HoldsLastFrame_FiresEndedOnce_ResetsPriority()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 1f };
            int ended = 0; s.MotionEnded += _ => ended++;
            s.Play(a, VrmMotionPriority.Normal, false, 1f, 0f);
            var l = s.Update(1.5f);
            Assert.AreEqual(1f, l[0].Time, Eps);           // 끝값 유지(클램프)
            Assert.AreEqual(1, ended); Assert.AreEqual(0, s.CurrentPriority);
            s.Update(2f); Assert.AreEqual(1, ended);       // 1회만
            Assert.IsFalse(s.IsPlaying);
        }

        [Test]
        public void Loop_WrapsTime_AndSpeedScales()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 2f };
            s.Play(a, VrmMotionPriority.Idle, true, 2f, 0f);
            Assert.AreEqual(1f, s.Update(2.5f)[0].Time, Eps);   // 2.5s × 2 = 5 → mod 2 = 1
            Assert.IsTrue(s.IsPlaying);
        }

        [Test]
        public void Interrupt_BlendsPreviousOutAndNewIn_WithEasingSine_ThenPreviousRemoved()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Name = "a", Length = 5f, FadeOutTime = 1f };
            var b = new FakeClip { Name = "b", Length = 5f, FadeInTime = 1f };
            s.Play(a, VrmMotionPriority.Idle, false, 1f, 0f);
            s.Play(b, VrmMotionPriority.Normal, false, 1f, 2f);      // a는 2+1=3s에 끝나도록 당겨짐
            var l = s.Update(2.5f);                                   // b 페이드인 절반
            Assert.AreEqual(2, l.Count);
            Assert.AreSame(a, l[0].Clip); Assert.AreEqual(0.5f, l[0].Weight, 1e-3f);   // a: fadeIn 1(오래됨) × fadeOut sine((3-2.5)/1)=0.5
            Assert.AreSame(b, l[1].Clip); Assert.AreEqual(0.5f, l[1].Weight, 1e-3f);   // b: sine(0.5/1)=0.5
            Assert.AreEqual(2.5f, l[0].Time, Eps); Assert.AreEqual(0.5f, l[1].Time, Eps);
            var after = s.Update(3.5f);                               // 페이드인 끝 → 이전 제거, b만 가중치 1
            Assert.AreEqual(1, after.Count); Assert.AreSame(b, after[0].Clip); Assert.AreEqual(1f, after[0].Weight, Eps);
        }

        [Test]
        public void Interrupt_LoopingPrevious_ShortensEndTime_AndWrapsStart()
        {
            var s = new VrmMotionScheduler();
            var a = new FakeClip { Length = 1f, FadeOutTime = 0.5f };
            var b = new FakeClip { FadeInTime = 0.5f };
            s.Play(a, VrmMotionPriority.Idle, true, 1f, 0f);
            s.Play(b, VrmMotionPriority.Normal, false, 1f, 3.3f);
            var q = s.Queue;
            Assert.AreEqual(3.8f, q[0].EndTime, Eps);
            Assert.AreEqual(3f, q[0].StartTime, Eps);      // 현재 주기까지 당김
        }

        [Test]
        public void StopAll_ClearsQueue_AndPriority()
        {
            var s = new VrmMotionScheduler();
            s.Play(new FakeClip(), VrmMotionPriority.Force, true, 1f, 0f);
            s.StopAll();
            Assert.AreEqual(0, s.Queue.Count); Assert.AreEqual(0, s.CurrentPriority); Assert.IsFalse(s.IsPlaying);
            Assert.AreEqual(0, s.Update(1f).Count);
        }

        [Test]
        public void EasingSine_MatchesCubism()
        {
            Assert.AreEqual(0f, VrmMotionScheduler.EasingSine(-1f), Eps);
            Assert.AreEqual(0.5f, VrmMotionScheduler.EasingSine(0.5f), Eps);
            Assert.AreEqual(1f, VrmMotionScheduler.EasingSine(2f), Eps);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmMotionSchedulerTests` → 컴파일 오류.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs`:
```csharp
using System;
using System.Collections.Generic;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>스케줄러가 아는 클립 최소 정보. VrmaClip이 구현.</summary>
    public interface IVrmMotionClip
    {
        string Name { get; }
        float Length { get; }
        float FadeInTime { get; }
        float FadeOutTime { get; }
    }

    /// <summary>Live2D MotionPriority와 동일 값(None 0 / Idle 1 / Normal 2 / Force 3).</summary>
    public enum VrmMotionPriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

    /// <summary>한 프레임에 적용할 레이어: 클립을 Time에서 샘플링해 Weight로 순차 블렌딩(현재 + (샘플-현재)×Weight).</summary>
    public readonly struct VrmMotionLayer
    {
        public readonly IVrmMotionClip Clip; public readonly float Time; public readonly float Weight;
        public VrmMotionLayer(IVrmMotionClip clip, float time, float weight) { Clip = clip; Time = time; Weight = weight; }
    }

    /// <summary>
    /// Live2D MotionPlayer(스펙 2026-08-15 §5.2)의 큐·우선순위·페이드 의미론을 VRM용으로 재현한 순수 상태 기계(스펙 2026-08-17 §4.6).
    /// 값 쓰기 대신 "레이어 목록"을 돌려주고 포즈 블렌딩은 VrmDriver가 한다. 시각(now)은 호출자 주입.
    /// 규약: 단일 모션은 가중치 1(원값), 최신 모션이 페이드인 중이고 큐가 2개 이상일 때만 가중 블렌딩(fadeIn×fadeOut, EasingSine).
    /// </summary>
    public sealed class VrmMotionScheduler
    {
        public sealed class Playing
        {
            public IVrmMotionClip Clip;
            public float StartTime;
            public float EndTime;   // <0 = 무한(루프)
            public float Speed = 1f;
            public bool Loop;
        }

        readonly List<Playing> _queue = new List<Playing>();
        readonly List<VrmMotionLayer> _layers = new List<VrmMotionLayer>();
        bool _finished;

        public IReadOnlyList<Playing> Queue => _queue;
        public int CurrentPriority { get; private set; }
        public bool IsPlaying => _queue.Count > 0 && !_finished;
        public event Action<IVrmMotionClip> MotionEnded;

        public bool Play(IVrmMotionClip clip, VrmMotionPriority priority, bool loop, float speed, float now)
        {
            if (clip == null) return false;
            int p = (int)priority;
            if (CurrentPriority >= p && priority != VrmMotionPriority.Force) return false;
            if (speed <= 0f) speed = 1f;
            if (_queue.Count > 0)
            {
                var prev = _queue[_queue.Count - 1];
                float newEnd = now + prev.Clip.FadeOutTime;
                if (prev.EndTime < 0f || newEnd < prev.EndTime) prev.EndTime = newEnd;
                if (prev.Loop && prev.Clip.Length > 0f && prev.Speed > 0f)
                {
                    float cycle = prev.Clip.Length / prev.Speed;
                    while (prev.StartTime + cycle < now) prev.StartTime += cycle;
                }
            }
            _queue.Add(new Playing { Clip = clip, StartTime = now, Speed = speed, Loop = loop, EndTime = loop ? -1f : now + clip.Length / speed });
            CurrentPriority = p;
            _finished = false;
            return true;
        }

        public void StopAll() { _queue.Clear(); CurrentPriority = 0; _finished = false; }

        /// <summary>이번 프레임 레이어(재사용 리스트 — 호출자는 복사하지 말고 즉시 소비).</summary>
        public IReadOnlyList<VrmMotionLayer> Update(float now)
        {
            _layers.Clear();
            if (_queue.Count == 0) return _layers;
            var latest = _queue[_queue.Count - 1];
            float latestElapsed = now - latest.StartTime;
            bool fading = _queue.Count > 1 && latestElapsed <= latest.Clip.FadeInTime;
            if (!fading)
            {
                for (int j = _queue.Count - 2; j >= 0; j--) if (now > _queue[j].EndTime) _queue.RemoveAt(j);
                _layers.Add(new VrmMotionLayer(latest.Clip, ClipTime(latest, latestElapsed), 1f));
                if (!latest.Loop && !_finished && now > latest.EndTime)
                {
                    _finished = true; CurrentPriority = 0;
                    MotionEnded?.Invoke(latest.Clip);
                }
                return _layers;
            }
            for (int i = 0; i < _queue.Count; i++)
            {
                var e = _queue[i];
                float elapsed = now - e.StartTime;
                float fadeIn = e.Clip.FadeInTime <= 0f ? 1f : EasingSine(elapsed / e.Clip.FadeInTime);
                float fadeOut = (e.EndTime < 0f || e.Clip.FadeOutTime <= 0f) ? 1f : EasingSine((e.EndTime - now) / e.Clip.FadeOutTime);
                _layers.Add(new VrmMotionLayer(e.Clip, ClipTime(e, elapsed), fadeIn * fadeOut));
            }
            return _layers;
        }

        static float ClipTime(Playing e, float elapsed)
        {
            float t = elapsed * e.Speed;
            if (e.Loop && e.Clip.Length > 0f) t %= e.Clip.Length;
            else if (t > e.Clip.Length) t = e.Clip.Length;   // 비루프: 끝값 유지
            return t < 0f ? 0f : t;
        }

        /// <summary>Cubism CubismFadeMath.GetEasingSine과 동일.</summary>
        public static float EasingSine(float v) => v < 0f ? 0f : v > 1f ? 1f : (float)(0.5 - 0.5 * Math.Cos(v * Math.PI));
    }
}
```

- [ ] **Step 4: 통과 확인** — 필터 `…VrmMotionSchedulerTests` 8건 passed. 기대치가 어긋나면 수식(EasingSine·EndTime 당김)이 Live2D `MotionPlayer`와 같은지 대조 후 판단(기대치는 MotionPlayerTests에서 유도).

- [ ] **Step 5: 커밋** — `git add Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/Motion.meta Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs.meta` → `feat(client): VrmMotionScheduler — .vrma용 큐·우선순위·EasingSine 페이드 스케줄러(Live2D MotionPlayer 의미론)`

---

### Task 2: `VrmaClip` 로더 + `VrmMotionSet` + 기본 세트 경로 + 포스트빌드 허용 목록

**Files:** Create `Characters/Vrm/Motion/VrmaClip.cs`, `Characters/Vrm/Motion/VrmMotionSet.cs`; Modify `Characters/CharacterPaths.cs`, `Editor/CharacterPackPostBuild.cs`; Tests `VrmMotionSetTests.cs`, `VrmaClipTests.cs`

- [ ] **Step 1: 실패 테스트(순수 부분)**

`Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`:
```csharp
using System.IO;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;

namespace ProjectLucia.Characters.Tests
{
    public class VrmMotionSetTests
    {
        [Test]
        public void ShippedPackDirs_AllowsOnlyDefaultCharacterAndDefaultVrma()
        {
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("Lucia"));
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("DefaultVrma"));
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("RadDoll"));       // 테스트 자산 — 동봉 금지
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir(""));
        }

        [Test]
        public void DefaultVrmaDirs_UnderPackRoot()
        {
            var root = Path.Combine("X", "CharacterPacks");
            Assert.AreEqual(Path.Combine(root, "DefaultVrma", "idle"), CharacterPaths.DefaultVrmaIdleDir(root));
            Assert.AreEqual(Path.Combine(root, "DefaultVrma", "touch"), CharacterPaths.DefaultVrmaTouchDir(root));
        }

        [Test]
        public void Pick_PrefersCharacterList_ThenDefaults_ThenNull()
        {
            var a = new FakeClip { Name = "a" }; var d = new FakeClip { Name = "d" };
            var set = new VrmMotionSet();
            set.Clips["a.vrma"] = a;
            set.DefaultIdle.Add(d);
            Assert.AreSame(a, set.Pick(new[] { "a.vrma", "missing.vrma" }, set.DefaultIdle, () => 0));
            Assert.AreSame(d, set.Pick(new[] { "missing.vrma" }, set.DefaultIdle, () => 0));   // 목록엔 있으나 로드 안 됨 → 기본 세트
            Assert.AreSame(d, set.Pick(new string[0], set.DefaultIdle, () => 0));
            Assert.IsNull(set.Pick(new string[0], set.DefaultTouch, () => 0));
        }

        [Test]
        public void Pick_UsesRandomIndex_OverLoadedCandidatesOnly()
        {
            var a = new FakeClip { Name = "a" }; var b = new FakeClip { Name = "b" };
            var set = new VrmMotionSet(); set.Clips["a.vrma"] = a; set.Clips["b.vrma"] = b;
            Assert.AreSame(b, set.Pick(new[] { "a.vrma", "x.vrma", "b.vrma" }, null, () => 1));   // 후보 [a,b] 중 1
        }
    }
}
```
(`FakeClip`은 Task 1 테스트 파일에 있는 같은 asm의 클래스.)

- [ ] **Step 2: 조건부 로드 테스트** — `Assets/Tests/EditMode/Characters/VrmaClipTests.cs`:
```csharp
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    /// <summary>실제 .vrma가 CharacterPacks/DefaultVrma/{idle,touch}에 있을 때만 도는 통합 테스트(없으면 Ignore — 사용자가 나중에 넣는다).</summary>
    public class VrmaClipTests
    {
        static string FirstVrma()
        {
            foreach (var dir in new[] { CharacterPaths.DefaultVrmaIdleDir(LuciaPack.PackRoot), CharacterPaths.DefaultVrmaTouchDir(LuciaPack.PackRoot) })
                if (Directory.Exists(dir)) { var f = Directory.GetFiles(dir, "*.vrma").FirstOrDefault(); if (f != null) return f; }
            return null;
        }

        [Test]
        public void LoadsSamplesAndDisposes_IfAnyVrmaPresent()
        {
            var path = FirstVrma();
            if (path == null) Assert.Ignore("CharacterPacks/DefaultVrma/{idle,touch}에 .vrma 없음 — 건너뜀");
            var holder = new GameObject("holder");
            try
            {
                var clip = VrmaClip.LoadSync(path, holder.transform, out var err);
                Assert.IsNotNull(clip, err);
                Assert.Greater(clip.Length, 0f);
                Assert.IsNotNull(clip.Pose); Assert.IsNotNull(clip.TPose);
                clip.Sample(Mathf.Min(0.1f, clip.Length));
                var q = clip.Pose.GetNormalizedLocalRotation(HumanBodyBones.Hips, HumanBodyBones.LastBone);
                Assert.IsFalse(float.IsNaN(q.x));
                Assert.IsTrue(clip.TPose.GetWorldTransform(HumanBodyBones.Hips).HasValue);
                clip.Dispose();
                Assert.AreEqual(0, holder.transform.childCount);
            }
            finally { Object.DestroyImmediate(holder); }
        }
    }
}
```

- [ ] **Step 3: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmMotionSetTests|ProjectLucia.Characters.Tests.VrmaClipTests` → 컴파일 오류.

- [ ] **Step 4: 구현 — CharacterPaths**

`Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs`에 추가:
```csharp
        public const string DefaultVrmaDirName = "DefaultVrma";
        /// <summary>빌드에 동봉하는 CharacterPacks 하위 폴더 허용 목록 — 그 외(RadDoll 등 테스트 자산)는 포스트빌드가 복사하지 않는다.</summary>
        public static readonly string[] ShippedPackDirs = { DefaultId, DefaultVrmaDirName };
        public static bool ShouldShipPackDir(string dirName)
        {
            if (string.IsNullOrEmpty(dirName)) return false;
            foreach (var d in ShippedPackDirs) if (string.Equals(d, dirName, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        /// <summary>앱 동봉 기본 .vrma 세트(스펙 §4.6, 편차: exe 옆 Motions/Vrma 대신 CharacterPacks/DefaultVrma).</summary>
        public static string DefaultVrmaIdleDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "idle");
        public static string DefaultVrmaTouchDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "touch");
```
(`using System;` 확인.)

- [ ] **Step 5: 구현 — 포스트빌드 허용 목록**

`Assets/Scripts/ProjectLucia/Editor/CharacterPackPostBuild.cs`의 `CharacterLibrary.CopyDirectory(src, dst);` 줄을
```csharp
            Directory.CreateDirectory(dst);
            var skipped = new System.Collections.Generic.List<string>();
            foreach (var dir in Directory.GetDirectories(src))
            {
                var name = Path.GetFileName(dir);
                if (!CharacterPaths.ShouldShipPackDir(name)) { skipped.Add(name); continue; }   // RadDoll 등 테스트/미허가 자산은 동봉 금지(스펙 §7)
                CharacterLibrary.CopyDirectory(dir, Path.Combine(dst, name));
            }
            if (skipped.Count > 0) Debug.LogWarning("[CharacterPackPostBuild] 동봉 제외(허용 목록 밖): " + string.Join(", ", skipped));
```
로. XML 요약에 "허용 목록(Lucia·DefaultVrma)만" 명시.

- [ ] **Step 6: 구현 — VrmaClip**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmaClip.cs`:
```csharp
using System;
using System.IO;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>
    /// .vrma 1개 = UniVRM VrmAnimationImporter로 만든 숨은 Humanoid 인스턴스(legacy Animation) — 시각 t로 샘플링하면
    /// Pose(INormalizedPoseProvider)/TPose(ITPoseProvider)가 그 프레임의 정규화 포즈를 돌려준다(UniVRM ITimeControl 방식).
    /// 페이드는 VRMA에 메타가 없어 기본 0.5s.
    /// </summary>
    public sealed class VrmaClip : IVrmMotionClip, IDisposable
    {
        public const float DefaultFadeSeconds = 0.5f;
        public string Name { get; private set; } = "";
        public float Length { get; private set; }
        public float FadeInTime => DefaultFadeSeconds;
        public float FadeOutTime => DefaultFadeSeconds;
        public INormalizedPoseProvider Pose { get; private set; }
        public ITPoseProvider TPose { get; private set; }

        RuntimeGltfInstance _instance;
        Animation _animation;
        AnimationState _state;

        /// <summary>동기 로드(ImmediateCaller). 인스턴스는 holder 아래 비활성 표시(BoxMan 숨김)로 둔다. 실패 시 null + error.</summary>
        public static VrmaClip LoadSync(string path, Transform holder, out string error)
        {
            error = "";
            try
            {
                using var data = new AutoGltfFileParser(path).Parse();
                var vrmaData = new VrmAnimationData(data);
                using var loader = new VrmAnimationImporter(vrmaData);
                var task = loader.LoadAsync(new ImmediateCaller());
                if (!task.IsCompleted) { error = "VRMA 로드가 동기 완료되지 않음: " + Path.GetFileName(path); return null; }
                var instance = task.Result;
                var anim = instance.GetComponent<Vrm10AnimationInstance>();
                var animation = instance.GetComponent<Animation>();
                if (anim == null || animation == null || anim.ControlRig.Item1 == null) { instance.Dispose(); error = "VRMA에 Humanoid/Animation 없음: " + Path.GetFileName(path); return null; }
                AnimationState state = null;
                foreach (AnimationState s in animation) { state = s; break; }
                if (state == null || state.clip == null) { instance.Dispose(); error = "VRMA에 클립 없음: " + Path.GetFileName(path); return null; }
                anim.ShowBoxMan(false);
                if (holder != null) instance.transform.SetParent(holder, false);
                instance.transform.localPosition = Vector3.zero; instance.transform.localRotation = Quaternion.identity;
                state.speed = 0f; state.enabled = true; state.wrapMode = WrapMode.ClampForever;
                animation.Play(state.name);
                var clip = new VrmaClip
                {
                    Name = Path.GetFileName(path), Length = state.length,
                    Pose = anim.ControlRig.Item1, TPose = anim.ControlRig.Item2,
                    _instance = instance, _animation = animation, _state = state,
                };
                clip.Sample(0f);
                return clip;
            }
            catch (Exception e) { error = "VRMA 로드 실패(" + Path.GetFileName(path) + "): " + e.Message; return null; }
        }

        /// <summary>클립 시각 t(초)의 포즈를 인스턴스에 적용(이후 Pose/TPose가 그 프레임 값을 돌려준다).</summary>
        public void Sample(float t)
        {
            if (_state == null) return;
            _state.time = Mathf.Clamp(t, 0f, Length);
            _animation.Sample();
        }

        public void Dispose()
        {
            if (_instance != null) { _instance.Dispose(); _instance = null; }
            _animation = null; _state = null; Pose = null; TPose = null;
        }
    }
}
```
UniVRM API 이름이 컴파일 오류를 내면 `Library/PackageCache/com.vrmc.vrm@*/Runtime/IO/VrmAnimationImporter.cs`·`VrmAnimationData.cs`, `Components/VrmAnimationInstance/Vrm10AnimationInstance.cs`, `com.vrmc.gltf@*/Runtime/UniGLTF/IO/AutoGltfFileParser.cs`에서 실제 이름을 확인해 맞추고 보고.

- [ ] **Step 7: 구현 — VrmMotionSet**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionSet.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>캐릭터 1개의 모션 세트: 매니페스트가 가리키는 폴더 .vrma(rel → 클립) + 앱 동봉 기본 세트(idle/touch). 소유·폐기 책임 포함.</summary>
    public sealed class VrmMotionSet : IDisposable
    {
        public readonly Dictionary<string, IVrmMotionClip> Clips = new Dictionary<string, IVrmMotionClip>(StringComparer.Ordinal);
        public readonly List<IVrmMotionClip> DefaultIdle = new List<IVrmMotionClip>();
        public readonly List<IVrmMotionClip> DefaultTouch = new List<IVrmMotionClip>();
        readonly List<VrmaClip> _owned = new List<VrmaClip>();

        /// <summary>선택 규칙(스펙 §4.6): 목록 중 로드된 것 → 없으면 기본 세트 → 없으면 null. rand(count) = 0..count-1.</summary>
        public IVrmMotionClip Pick(string[] files, List<IVrmMotionClip> defaults, Func<int> randIndex)
        {
            var candidates = new List<IVrmMotionClip>();
            if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) candidates.Add(c);
            if (candidates.Count == 0 && defaults != null) candidates.AddRange(defaults);
            if (candidates.Count == 0) return null;
            int i = randIndex != null ? randIndex() : 0;
            if (i < 0 || i >= candidates.Count) i = ((i % candidates.Count) + candidates.Count) % candidates.Count;
            return candidates[i];
        }

        /// <summary>폴더 .vrma(매니페스트 idle/touch/그룹 목록의 합집합)와 기본 세트를 동기 로드. 실패는 diagnostics에.</summary>
        public void Load(string characterDir, IEnumerable<string> relFiles, string packRoot, Transform holder, List<string> diagnostics)
        {
            foreach (var rel in relFiles)
            {
                if (string.IsNullOrEmpty(rel) || Clips.ContainsKey(rel)) continue;
                var path = Path.Combine(characterDir, rel);
                if (!File.Exists(path)) { diagnostics?.Add("모션 파일 없음: " + rel); continue; }
                var clip = VrmaClip.LoadSync(path, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                Clips[rel] = clip; _owned.Add(clip);
            }
            LoadDefaults(CharacterPaths.DefaultVrmaIdleDir(packRoot), DefaultIdle, holder, diagnostics);
            LoadDefaults(CharacterPaths.DefaultVrmaTouchDir(packRoot), DefaultTouch, holder, diagnostics);
            diagnostics?.Add($"VRMA 폴더 {Clips.Count}·기본 idle {DefaultIdle.Count}·기본 touch {DefaultTouch.Count}");
        }

        void LoadDefaults(string dir, List<IVrmMotionClip> into, Transform holder, List<string> diagnostics)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.vrma"))
            {
                var clip = VrmaClip.LoadSync(f, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                into.Add(clip); _owned.Add(clip);
            }
        }

        public void Dispose()
        {
            foreach (var c in _owned) c.Dispose();
            _owned.Clear(); Clips.Clear(); DefaultIdle.Clear(); DefaultTouch.Clear();
        }
    }
}
```

- [ ] **Step 8: 통과 확인** — 필터 `ProjectLucia.Characters.Tests` → failed=0(`VrmaClipTests`는 .vrma 없으면 Ignored 1 — 그 사실을 보고). 컴파일 확인 포함.

- [ ] **Step 9: 커밋** — 위 5개 소스/테스트 파일(+meta) → `feat(client): VrmaClip/VrmMotionSet — .vrma 로드·샘플·기본 세트(CharacterPacks/DefaultVrma) + 포스트빌드 허용 목록(RadDoll 동봉 차단)`

---

### Task 3: 로더·LoadedCharacter — 모션 세트 구성·폐기·재빌드

**Files:** Modify `Characters/CharacterLoader.cs`, `Characters/Vrm/VrmCharacterLoader.cs`; Test `VrmLoaderTests.cs`(단언 추가)

- [ ] **Step 1: 테스트 단언 추가** — `VrmLoaderTests`의 로드 테스트에 `Assert.IsNotNull(c.VrmMotions);`, `Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("VRMA")));`, Dispose 뒤 `Assert.IsNull(c.VrmMotions);` 추가 → 컴파일 실패 확인.

- [ ] **Step 2: LoadedCharacter** — 필드 `public ProjectLucia.Characters.Vrm.Motion.VrmMotionSet VrmMotions;`(VRM 전용) 추가. `Dispose`에서 `VrmDriver.Unbind()` 다음에 `if (VrmMotions != null) { VrmMotions.Dispose(); VrmMotions = null; }`(Root 파괴 전 — 클립 인스턴스는 Root 아래 홀더에 있어 어차피 함께 파괴되지만 명시 폐기). `RebuildMotions`에 VRM 분기(맨 앞):
```csharp
            if (c.Kind == CharacterKind.Vrm)
            {
                if (clearDiagnostics) c.RebuildDiagnostics.Clear();
                c.VrmDriver?.StopAllMotions();
                ProjectLucia.Characters.Vrm.VrmCharacterLoader.RebuildMotionSet(c, c.RebuildDiagnostics);
                return;
            }
```

- [ ] **Step 3: VrmCharacterLoader** — `Assemble` 끝(진단 앞)에서 `BuildMotionSet(c, vrm.transform.parent /* TiltPivot */ …)` 호출. 메서드:
```csharp
        /// <summary>매니페스트 목록(idle·touch·그룹) 합집합 + 기본 세트를 로드해 c.VrmMotions에 둔다. 홀더 GO는 Root/VrmaClips.</summary>
        public static void RebuildMotionSet(LoadedCharacter c, System.Collections.Generic.List<string> diag)
        {
            if (c == null || c.Root == null || c.Manifest == null) return;
            c.VrmMotions?.Dispose();
            var holderT = c.Root.transform.Find("VrmaClips");
            if (holderT == null) { var h = new GameObject("VrmaClips"); h.transform.SetParent(c.Root.transform, false); holderT = h.transform; }
            var set = new ProjectLucia.Characters.Vrm.Motion.VrmMotionSet();
            set.Load(c.Entry.Dir, c.Manifest.AllMotionFiles(), CharacterPaths.PackRootDefault(), holderT, diag);
            c.VrmMotions = set;
        }
```
(`CharacterManifest.AllMotionFiles()` 존재 확인 — idle+touch+그룹 합집합. `Assemble`에서는 `RebuildMotionSet(c, c.Diagnostics)`(로드 시 진단), `CharacterLoader.RebuildMotions`의 VRM 분기에서는 `RebuildMotionSet(c, c.RebuildDiagnostics)`. 클립 인스턴스가 Root 아래에 생기므로 `VrmHitColliders`/바운즈(BoxMan 렌더러 disabled → 제외) 영향 없음을 주석으로.)

- [ ] **Step 4: 통과·커밋** — Characters 필터 failed=0 → `feat(client): VRM 로더 — 매니페스트/기본 세트 .vrma 로드(LoadedCharacter.VrmMotions)·폐기·재빌드`

---

### Task 4: `VrmDriver` — 모션 블렌딩 파이프라인

**Files:** Modify `Characters/Vrm/VrmDriver.cs`

- [ ] **Step 1: 구현**
  - 필드: `readonly VrmMotionScheduler _motions = new VrmMotionScheduler(); List<(HumanBodyBones bone, HumanBodyBones parent)> _pairs; Vector3 _sinkHipsT; bool _hasHipsT;` — `Bind`에서 `var tp = (ITPoseProvider)_vrm.Runtime.ControlRig; _pairs = tp.EnumerateBoneParentPairs().ToList(); var h = tp.GetWorldTransform(HumanBodyBones.Hips); _hasHipsT = h.HasValue; if (_hasHipsT) _sinkHipsT = h.Value.Translation;`.
  - 공개 API:
```csharp
        public bool IsMotionPlaying => _motions.IsPlaying;
        public event System.Action<IVrmMotionClip> MotionEnded { add => _motions.MotionEnded += value; remove => _motions.MotionEnded -= value; }
        /// <summary>Live2D EmotialController.PlayMotion과 같은 규약(기본 Force·비루프·속도 1).</summary>
        public bool PlayMotion(IVrmMotionClip clip, VrmMotionPriority priority = VrmMotionPriority.Force, bool loop = false, float speed = 1f)
            => IsBound && _motions.Play(clip, priority, loop, Mathf.Max(0.01f, speed), Time.time);
        public void StopAllMotions() => _motions.StopAll();
```
  - `LateUpdate` 파이프라인: `ApplyOrientation(); ApplyRestPose(rig); ApplyMotions(rig); ApplyBreathing(rig); ApplyHeadAim(rig, dt); ApplyExpressions(dt); Process()`. 기존 `ApplyRestAndBreathing`을 둘로 나눈다: `ApplyRestPose`(팔 4본 회전 + 힙 회전 identity·힙 위치 = `_sinkHipsT`), `ApplyBreathing`(가슴 `localRotation *= Euler(chestPitch,0,0)`, 힙 `localRotation *= Euler(0,yaw,roll)`, 힙 위치 += bob — **모션 결과 위에 곱/더함**).
  - `ApplyMotions(rig)`:
```csharp
        void ApplyMotions(Vrm10RuntimeControlRig rig)
        {
            var layers = _motions.Update(Time.time);
            if (layers.Count == 0 || _pairs == null) return;
            var applicable = (INormalizedPoseApplicable)rig;
            Vector3 hips = _hasHipsT ? _sinkHipsT : Vector3.zero;   // 안식 자세 기준
            for (int li = 0; li < layers.Count; li++)
            {
                var layer = layers[li];
                if (!(layer.Clip is VrmaClip clip) || clip.Pose == null) continue;
                float w = Mathf.Clamp01(layer.Weight);
                if (w <= 0f) continue;
                clip.Sample(layer.Time);
                foreach (var (bone, parent) in _pairs)
                {
                    var t = rig.GetBoneTransform(bone);
                    if (t == null) continue;
                    var q = clip.Pose.GetNormalizedLocalRotation(bone, parent);
                    t.localRotation = w >= 1f ? q : Quaternion.Slerp(t.localRotation, q, w);
                }
                if (_hasHipsT)
                {
                    var srcT = clip.TPose.GetWorldTransform(HumanBodyBones.Hips);
                    if (srcT.HasValue && srcT.Value.Translation.y > 1e-4f)
                    {
                        float scaling = _sinkHipsT.y / srcT.Value.Translation.y;
                        var target = _sinkHipsT + (clip.Pose.GetRawHipsPosition() - srcT.Value.Translation) * scaling;
                        hips = Vector3.Lerp(hips, target, w);
                    }
                }
            }
            _motionHips = hips; _hasMotionHips = true;   // ApplyBreathing이 bob을 더해 SetRawHipsPosition
        }
```
   (`_motionHips/_hasMotionHips` 필드; `ApplyBreathing`에서 `var basePos = _hasMotionHips ? _motionHips : _sinkHipsT; applicable.SetRawHipsPosition(basePos + (0, bob, 0)); _hasMotionHips = false;`. `ApplyRestPose`는 힙 위치를 건드리지 않는다.)
  - `ApplyHeadAim`: `Set(rig, Neck/Head, Euler…)` → `Mul(rig, bone, q)`(현재 localRotation × q — 모션의 머리 회전 위에 조준을 곱한다). 헬퍼 `static void Mul(rig, bone, q) { var t = rig.GetBoneTransform(bone); if (t != null) t.localRotation = t.localRotation * q; }`. 가슴 요 곱하기는 이미 곱셈.
  - `Unbind`에서 `_motions.StopAll(); _pairs = null;`.
  - `using System.Linq;`, `using ProjectLucia.Characters.Vrm.Motion;` 추가.

- [ ] **Step 2: 컴파일 → 기존 테스트 통과(VrmLoaderTests가 Bind까지 돌린다) → 커밋** — `feat(client): VrmDriver 모션 블렌딩 — 스케줄러 레이어를 안식 자세 위에 순차 slerp(힙 스케일 리타깃)·호흡/시선은 곱셈으로`

---

### Task 5: `EmotialController`·매핑 창 — VRM 터치/대기/정지 배선

**Files:** Modify `Live2D/EmotialController.cs`, `GUI/CharacterUi/CharacterMappingController.cs`

- [ ] **Step 1: EmotialController**
  - `PlayTouch(string partId)`의 VRM 조기 반환을
```csharp
            if (_character.Kind == CharacterKind.Vrm)
            {
                var set = _character.VrmMotions; var m = _character.Manifest;
                var group = FindPartGroup(partId);
                IVrmMotionClip clip = null;
                if (set != null)
                {
                    if (group != null) clip = set.Pick(group.motions, null, Rand);
                    if (clip == null) clip = set.Pick(m.touchMotions, set.DefaultTouch, Rand);
                }
                if (clip != null) _character.VrmDriver.PlayMotion(clip);
                else _character.VrmDriver.PlayTouchReaction();   // 모션 전무 → 끄덕
                return;
            }
```
   (`static int Rand() => Random.Range(0, 1 << 20);` — `Pick`이 후보 수로 나머지 연산해 고르므로 큰 난수를 넘긴다.)
  - `RandomIdleMotion()`의 VRM 가드를 `if (Kind==Vrm) { var clip = set?.Pick(m.idleMotions, set.DefaultIdle, Rand); if (clip != null) _character.VrmDriver.PlayMotion(clip, VrmMotionPriority.Idle); else if (debug) Log("VRM 대기 모션 없음"); return; }`.
  - `StopMotion()`의 VRM 가드 → `_character.VrmDriver.StopAllMotions(); return;`.
  - `using ProjectLucia.Characters.Vrm.Motion;`.
- [ ] **Step 2: 매핑 창 미리보기** — `CharacterMappingController` L~208 `var clip = CharacterLoader.LoadMotionForPreview(C, file); … _emotial?.PlayMotion(clip);` 앞에 VRM 분기: `if (C.Kind == CharacterKind.Vrm) { if (C.VrmMotions != null && C.VrmMotions.Clips.TryGetValue(file, out var vc)) C.VrmDriver?.PlayMotion(vc); else CharacterAlert.Show("미리보기", "로드되지 않은 모션입니다: " + file); return; }`. 또한 `MotionFiles(_files)`(.motion3.json 필터)로 채우는 목록은 VRM이면 `.vrma` 필터가 필요 — `CharacterUiModel`에 `public static List<string> VrmaFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".vrma");` 추가하고 `Populate`에서 `var motionFiles = M.Kind == CharacterKind.Vrm ? CharacterUiModel.VrmaFiles(_files) : CharacterUiModel.MotionFiles(_files);`로 3곳(대기·터치·그룹) 사용(라벨 등 나머지 UI는 2C).
- [ ] **Step 3: 컴파일 → 3필터 테스트 → 커밋** — `feat(client): EmotialController VRM 모션 — 터치 그룹→터치→기본→끄덕, 대기 랜덤, 정지 + 매핑 창 .vrma 목록/미리보기`

---

### Task 6: 절차적 테스트 VRMA 생성 도구(`.vrma` 없이도 파이프라인 실측)

**Files:** Create `Assets/Scripts/ProjectLucia/Editor/VrmaTestGenerator.cs`; 산출물 `<프로젝트>/CharacterPacks/DefaultVrma/idle/sway.vrma`, `touch/wave.vrma`, `touch/bow.vrma`(비추적 폴더 — 커밋 금지; 사용자가 진짜 모션을 넣을 때까지 기본 세트 역할)

배경: 사용자 `.vrma`가 아직 없어 `VrmaClip.LoadSync`·블렌딩 경로가 미검증. UniVRM `VrmAnimationExporter`(v0.131.2 실측: `new VrmAnimationExporter(ExportingGltfData, GltfExportSettings)` — 생성자가 `InverseAxis = X`로 설정; `Prepare(GameObject root)`(복사본 생성·축 반전, 루트에 Renderer 없어야 함); `Export(Action<VrmAnimationExporter> addFrames)` 안에서 `SetPositionBoneAndParent(hipsTransform, rootTransform)`, `AddRotationBoneAndParent(HumanBodyBones, boneTransform, parentBoneTransform)`(VRM 부모 본 없으면 루트), 프레임마다 포즈를 바꾼 뒤 `AddFrame(TimeSpan)`; 끝나면 `data.ToGlbBytes()`; VRMC_vrm_animation 휴머노이드 맵은 `AddRotationBoneAndParent`에 등록한 본으로 자동 생성(`VrmAnimationUtil.Create`) — Animator 불필요. 회전은 `Inverse(parent.rotation) * node.rotation`으로 기록되므로 **T포즈 골격을 회전 identity·위치만**으로 만들면 우리가 넣는 localRotation이 곧 정규화 회전이다.)

- [ ] **Step 1: 도구 작성** — `VrmaTestGenerator.cs`(`ProjectLucia.EditorTools`, `[MenuItem("Tools/Lucia/Dev/Generate Test VRMA (DefaultVrma)")]`, 헤드리스 `-executeMethod ProjectLucia.EditorTools.VrmaTestGenerator.Generate`):
  - 골격(1.6m 표준 비율, 정면 +Z, 왼쪽 = -X): Hips(0,0.95,0)·Spine(0,1.05,0)·Chest(0,1.2,0)·Neck(0,1.42,0)·Head(0,1.5,0)·LeftShoulder(-0.06,1.4,0)·LeftUpperArm(-0.16,1.4,0)·LeftLowerArm(-0.42,1.4,0)·LeftHand(-0.66,1.4,0)·Right* = x 부호 반전·LeftUpperLeg(-0.09,0.9,0)·LeftLowerLeg(-0.09,0.5,0)·LeftFoot(-0.09,0.08,0.02)·Right* 반전. GO 이름 = `HumanBodyBones` 이름, 부모 = VRM 규격 부모(`Vrm10HumanoidBoneSpecification.GetDefine(ConvertFromUnityBone(bone)).ParentBone` → `ConvertToUnityBone` → 골격에 있는 가장 가까운 조상, Hips는 루트), 월드 위치 지정·회전 identity.
  - 포즈 헬퍼: `Rest(dict)`(팔: LeftUpperArm `Euler(0,0,62)`·LeftLowerArm `Euler(0,0,12)`·Right는 -; 나머지 identity), 그 위에 모션별 오버라이드.
  - 클립 3개(30fps):
    - `idle/sway.vrma` 4.0s: Rest + Hips `Euler(0, 2·sin(2π·0.25t), 0)` + Spine `Euler(1.5·sin(2π·0.25t), 0, 0)` + Head `Euler(0, 4·sin(2π·0.125t), 0)`.
    - `touch/wave.vrma` 1.6s: Rest + RightUpperArm Z: -62 → -150(0~0.3s 보간) → 유지(0.3~1.3) → -62(1.3~1.6); RightLowerArm Z: -12 → -20 + 25·sin(2π·4·(t-0.3))(0.3~1.3s) → -12; Head `Euler(0, -8, 0)`(0.3~1.3s, 오른쪽 손 쪽으로).
    - `touch/bow.vrma` 1.4s: Rest + Spine `Euler(p,0,0)`, Chest `Euler(p·0.5,0,0)`, Head `Euler(p·0.3,0,0)`, p = 30·sin(π·t/1.4)(0→30→0).
  - 각 클립: 골격 GO 생성 → `ExportingGltfData data = new(); using var ex = new VrmAnimationExporter(data, new GltfExportSettings()); ex.Prepare(root); ex.Export(v => { v.SetPositionBoneAndParent(bones[Hips], root.transform); foreach bone: v.AddRotationBoneAndParent(bone, t, parentBoneOrRoot); for (int f = 0; f <= frames; f++) { float t = f / 30f; Pose(t); v.AddFrame(TimeSpan.FromSeconds(t)); } }); File.WriteAllBytes(path, data.ToGlbBytes());` → 골격 GO `DestroyImmediate`. 출력 폴더 없으면 생성. 로그에 파일별 크기.
  - `Prepare`가 만든 복사본은 `Dispose()`가 정리(using).
- [ ] **Step 2: 실행** — 헤드리스 실행 → `CharacterPacks/DefaultVrma/idle/sway.vrma`·`touch/wave.vrma`·`touch/bow.vrma` 생성 확인(각 수십 KB). `.gitignore`/미추적 상태 확인(CharacterPacks는 미추적 — 커밋 금지).
- [ ] **Step 3: 활성화된 테스트** — Characters 필터 → `VrmaClipTests.LoadsSamplesAndDisposes_IfAnyVrmaPresent`가 **실행되어 통과**(Ignored 0), `VrmLoaderTests` 진단에 `기본 idle 1·기본 touch 2`. 실패하면 API 오해(샘플링·ControlRig 튜플·Dispose)를 여기서 잡아 `VrmaClip`을 고친다(원인·수정 보고).
- [ ] **Step 4: 커밋** — `VrmaTestGenerator.cs`(+meta)만: `feat(client): 절차적 테스트 VRMA 생성 도구(idle sway·touch wave/bow) — 기본 세트 자리 채움·로더 실측`

### Task 7: 문서·검증 기록

- [ ] 스펙 §4.6 "기본 세트 위치" 문구를 `CharacterPacks/DefaultVrma/{idle,touch}/`로 정정(포스트빌드 허용 목록 언급), §7 리스크에 "포스트빌드는 허용 목록만 복사(RadDoll 동봉 차단)".
- [ ] 이 계획 하단 "검증 기록"에 커밋 SHA·테스트 총계(3필터)·`.vrma` 유무(Ignored 여부)·미결 스모크.
- [ ] 커밋 `docs(client): VRM 2B 모션 계획 검증 기록·스펙 기본 세트 경로 정정`.
- [ ] 스모크 목록에 "테스트 VRMA(sway/wave/bow)로 대기·터치 재생 확인" 추가.

## 수동 스모크(사람) — `.vrma`가 있어야 의미 있음
1. `CharacterPacks/DefaultVrma/idle/*.vrma`, `touch/*.vrma`에 파일 몇 개(Mixamo→VRMA 변환 등) 넣고 기동 → RadDoll에서 대기 타이머(설정 대기 모션 간격)마다 idle 모션 재생, 터치 시 touch 모션(없으면 끄덕), 재생 중 시선·호흡·표정 유지, 모션 끝나면 안식 자세로 부드럽게(0.5s 페이드).
2. 캐릭터 폴더에 `.vrma`를 넣고 매핑 창에서 대기/터치/그룹에 체크 → 우선 사용, 미리보기 ▶ 동작.
3. 모션 중 터치(Force 선점) → 크로스페이드, 2D↔3D 교체 시 정지·누수 없음.
4. 빌드 폴더 `CharacterPacks/`에 `Lucia`·`DefaultVrma`만 복사되고 `RadDoll` 없음.

## 검증 기록

- 2026-08-18 실행(subagent-driven). 브랜치 `vrm-motion`(master `80f5a2ec` 기준). 기준선 Characters 184/184(3필터 381).
- 커밋: Task 1 `5099803b`(VrmMotionScheduler, 계획 그대로 8/8) · Task 2 `2f56d596`(VrmaClip/VrmMotionSet/기본 세트 경로/포스트빌드 허용 목록 — API 대체 없음) · Task 3 `e98d85a9`(로더 모션 세트) · Task 4 `ffe04674`(VrmDriver 블렌딩·조준 곱셈) · Task 5 `de30d9be`(EmotialController VRM 터치/대기/정지·매핑 창 .vrma 목록/미리보기) · Task 6 `1a1d381c`(절차적 테스트 VRMA 생성 도구 — sway 46KB·wave 23KB·bow 21KB를 `CharacterPacks/DefaultVrma`에 생성, 미추적) · Task 7 `10d0558a`(문서) · 최종 리뷰 반영 `46267197`(Critical: 모션 없는 프레임에 호흡/조준 곱셈 회전 누적 → 컨트롤 본 매 프레임 identity 리셋, 회귀 테스트 300프레임 가슴 38.7°→1.0°; Important: 종료 모션 위 페이드 팝 → 스케줄러가 finished prev EndTime 되살림; Minor: 클립에 없는 본 유지·VRMA 로드 오류 메시지).
- 테스트: Characters 198/198(Ignored 0 — 생성된 .vrma로 `VrmaClipTests` 실행·통과), 3필터 최종 **396/396**(failed 0·Ignored 0). `VrmLoaderTests` 진단 `VRMA 폴더 0·기본 idle 1·기본 touch 2`. 라운드트립 실측: 생성기 localRotation == `VrmaClip.Pose.GetNormalizedLocalRotation`(X 반전 export/import 항등).
- 편차: wave 회전 부호를 Unity 좌표계에 맞게 정정(RightUpperArm +40·RightLowerArm +55±25·Head +8) — 시각 확인 필요. `VrmDriver.StopAllMotions` 스텁은 Task 4에서 채움.
- 2026-08-18 사용자 빌드 스모크 통과(대기 sway/stretch·터치 wave/bow 재생, 무동작 시 안정). sway 진폭 강화·stretch 추가 `b0eb9838`. → master 병합 → 2C.
