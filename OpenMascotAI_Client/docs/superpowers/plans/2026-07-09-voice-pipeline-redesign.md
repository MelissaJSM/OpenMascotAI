# 음성 파이프라인 재설계 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Silero VAD + whisper.cpp + 화자 인식(ASV) 마이크 경로를 상태 머신 기반 단방향 파이프라인으로 재작성하여 무한 환청·VAD 오동작·화자 필터 신뢰성 문제를 구조적으로 제거한다.

**Architecture:** 순수 C# 어셈블리(`ProjectLucia.Audio`)에 테스트 가능한 파이프라인 로직(StreamingVad → SpeakerGate → VoicePipeline)을 만들고, Assembly-CSharp 쪽 어댑터/워커가 ONNX·Unity와 연결한다. 기존 MonoBehaviour(`MicrophoneRecord`, `StreamingSampleMic`)는 이름·씬 참조를 유지한 채 내부를 얇게 재작성한다. `WhisperStream` 슬라이딩 윈도우와 `useVad` 공유 플래그는 삭제한다.

**Tech Stack:** Unity 6000.3.5f2, C#, Microsoft.ML.OnnxRuntime (com.github.asus4.onnxruntime), whisper.cpp 바인딩(기존 WhisperManager), Unity Test Framework 1.6.0 (EditMode/NUnit)

**스펙:** `docs/superpowers/specs/2026-07-09-voice-pipeline-redesign-design.md`

---

## 공통 명령어

프로젝트 경로: `C:\Users\Administrator\Documents\GitHub\ProjectLucia`
Unity 실행 파일: `C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe`

**⚠️ 배치 실행 전 Unity 에디터가 이 프로젝트를 열고 있으면 안 됨 (프로젝트 잠금). 열려 있으면 사용자에게 닫아달라고 요청할 것.**

컴파일 검증 (PowerShell):
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\Administrator\Documents\GitHub\ProjectLucia" -logFile "$env:TEMP\lucia-compile.log"
$LASTEXITCODE   # 0 = 컴파일 성공. 실패 시 로그에서 "error CS" 검색
```

EditMode 테스트 실행 (PowerShell):
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\Administrator\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"
$LASTEXITCODE   # 0 = 전부 통과, 2 = 테스트 실패 (결과는 lucia-tests.xml)
```
특정 클래스만: `-testFilter "ProjectLucia.Audio.Tests.StreamingVadTests"` 추가.
배치 실행은 회당 1~3분 걸린다. 태스크당 실패 1회 + 통과 1회 실행이 기본이다.

---

### Task 1: 오디오 어셈블리 + 테스트 인프라 스캐폴딩

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/ProjectLucia.Audio.asmdef`
- Create: `Assets/Tests/EditMode/ProjectLucia.Audio.Tests.asmdef`
- Create: `Assets/Tests/EditMode/SmokeTests.cs`

- [ ] **Step 1: 프로덕션 asmdef 작성**

`Assets/Scripts/ProjectLucia/Audio/ProjectLucia.Audio.asmdef`:
```json
{
    "name": "ProjectLucia.Audio",
    "rootNamespace": "ProjectLucia.Audio",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": true
}
```
`noEngineReferences: true`이므로 이 폴더의 코드는 UnityEngine을 절대 사용할 수 없다 (Mathf, Debug 금지 — System.Math 사용). Assembly-CSharp은 asmdef 어셈블리를 자동 참조하므로 기존 코드에서 이 타입들을 쓸 수 있다.

- [ ] **Step 2: 테스트 asmdef 작성**

`Assets/Tests/EditMode/ProjectLucia.Audio.Tests.asmdef`:
```json
{
    "name": "ProjectLucia.Audio.Tests",
    "rootNamespace": "ProjectLucia.Audio.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Audio"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [
        "nunit.framework.dll"
    ],
    "autoReferenced": false,
    "defineConstraints": [
        "UNITY_INCLUDE_TESTS"
    ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 3: 스모크 테스트 작성**

`Assets/Tests/EditMode/SmokeTests.cs`:
```csharp
using NUnit.Framework;

namespace ProjectLucia.Audio.Tests
{
    public class SmokeTests
    {
        [Test]
        public void TestInfrastructure_Works()
        {
            Assert.That(1 + 1, Is.EqualTo(2));
        }
    }
}
```

- [ ] **Step 4: 테스트 실행으로 인프라 검증**

공통 명령어의 EditMode 테스트 실행. Expected: `$LASTEXITCODE` = 0, `lucia-tests.xml`에 `passed="1"`.
(Unity가 .meta 파일을 자동 생성한다 — 커밋에 포함할 것.)

- [ ] **Step 5: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: 오디오 어셈블리 및 EditMode 테스트 인프라 추가"
```

---

### Task 2: RollingBuffer (프리롤 링버퍼)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/RollingBuffer.cs`
- Test: `Assets/Tests/EditMode/RollingBufferTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/RollingBufferTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class RollingBufferTests
    {
        [Test]
        public void Append_UnderCapacity_KeepsAll()
        {
            var buf = new RollingBuffer(5);
            buf.Append(new float[] { 1, 2, 3 }, 0, 3);
            Assert.That(buf.Count, Is.EqualTo(3));
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 1, 2, 3 }));
        }

        [Test]
        public void Append_OverCapacity_KeepsNewestInOrder()
        {
            var buf = new RollingBuffer(3);
            buf.Append(new float[] { 1, 2, 3, 4, 5 }, 0, 5);
            Assert.That(buf.Count, Is.EqualTo(3));
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 3, 4, 5 }));
        }

        [Test]
        public void Append_MultipleCalls_WrapsCorrectly()
        {
            var buf = new RollingBuffer(4);
            buf.Append(new float[] { 1, 2, 3 }, 0, 3);
            buf.Append(new float[] { 4, 5 }, 0, 2);
            Assert.That(buf.ToArray(), Is.EqualTo(new float[] { 2, 3, 4, 5 }));
        }

        [Test]
        public void Clear_EmptiesBuffer()
        {
            var buf = new RollingBuffer(3);
            buf.Append(new float[] { 1, 2 }, 0, 2);
            buf.Clear();
            Assert.That(buf.Count, Is.EqualTo(0));
            Assert.That(buf.ToArray(), Is.Empty);
        }
    }
}
```

- [ ] **Step 2: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.RollingBufferTests"` 로 실행.
Expected: 컴파일 에러 (RollingBuffer 없음) → `$LASTEXITCODE` ≠ 0.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Audio/RollingBuffer.cs`:
```csharp
using System;

namespace ProjectLucia.Audio
{
    /// <summary>
    /// 고정 용량 float 링버퍼. 가득 차면 가장 오래된 샘플부터 덮어쓴다.
    /// 발화 시작 감지 지연을 보상하는 프리롤 버퍼로 사용된다.
    /// </summary>
    public sealed class RollingBuffer
    {
        private readonly float[] _buffer;
        private int _head;   // 다음 쓰기 위치
        private int _count;

        public RollingBuffer(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new float[capacity];
        }

        public int Count => _count;
        public int Capacity => _buffer.Length;

        public void Append(float[] samples, int offset, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _buffer[_head] = samples[offset + i];
                _head = (_head + 1) % _buffer.Length;
            }
            _count = Math.Min(_buffer.Length, _count + count);
        }

        /// <summary>오래된 샘플부터 순서대로 담은 복사본을 반환한다.</summary>
        public float[] ToArray()
        {
            var result = new float[_count];
            int start = (_head - _count + _buffer.Length) % _buffer.Length;
            for (int i = 0; i < _count; i++)
                result[i] = _buffer[(start + i) % _buffer.Length];
            return result;
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
        }
    }
}
```

- [ ] **Step 4: 테스트 실행 — 통과 확인**

같은 필터로 실행. Expected: `$LASTEXITCODE` = 0, 4개 테스트 통과.

- [ ] **Step 5: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: RollingBuffer(프리롤 링버퍼) 추가"
```

---

### Task 3: TranscriptFilter (환각 텍스트 필터)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/TranscriptFilter.cs`
- Test: `Assets/Tests/EditMode/TranscriptFilterTests.cs`

기존 `StreamingSampleMic.OnSegmentFinished`의 하드코딩 블랙리스트("MBC 뉴스 이덕영입니다." 등)와 O(n²) 반복 검사를 대체하는 일반 규칙 필터. 유효하지 않으면 null을 반환한다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/TranscriptFilterTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class TranscriptFilterTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Clean_EmptyInput_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [TestCase("[음악]")]
        [TestCase("(박수)")]
        [TestCase("[BLANK_AUDIO]")]
        public void Clean_BracketedTags_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [TestCase(".....")]
        [TestCase("-- --")]
        [TestCase("♪♪♪")]
        public void Clean_NoLetters_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [Test]
        public void Clean_RepetitiveHallucination_ReturnsNull()
        {
            Assert.That(TranscriptFilter.Clean("아 아 아 아 아"), Is.Null);
        }

        [Test]
        public void Clean_NormalText_ReturnsTrimmed()
        {
            Assert.That(TranscriptFilter.Clean("  안녕 루시아  "), Is.EqualTo("안녕 루시아"));
        }

        [Test]
        public void Clean_NormalTextWithSomeRepeats_Passes()
        {
            // '아'가 3회 나오지만 전체의 80% 미만이므로 통과해야 한다
            Assert.That(TranscriptFilter.Clean("아니 아니 그건 아니지"), Is.EqualTo("아니 아니 그건 아니지"));
        }

        [Test]
        public void Clean_ShortText_NotFilteredByRepetition()
        {
            // 공백 제외 5자 미만은 반복 검사 제외
            Assert.That(TranscriptFilter.Clean("네네"), Is.EqualTo("네네"));
        }
    }
}
```

- [ ] **Step 2: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.TranscriptFilterTests"`. Expected: 컴파일 에러.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Audio/TranscriptFilter.cs`:
```csharp
using System.Collections.Generic;

namespace ProjectLucia.Audio
{
    /// <summary>
    /// Whisper 전사 결과의 환각/노이즈 필터 (최후 방어선).
    /// 유효한 텍스트면 트리밍해서 반환하고, 환각으로 판단되면 null을 반환한다.
    /// </summary>
    public static class TranscriptFilter
    {
        public static string Clean(string raw)
        {
            if (raw == null) return null;
            string trim = raw.Trim();
            if (trim.Length == 0) return null;

            // [..] (..) 형태의 태그성 출력 ([음악], (박수), [BLANK_AUDIO] 등)
            if ((trim.StartsWith("[") && trim.EndsWith("]")) ||
                (trim.StartsWith("(") && trim.EndsWith(")")))
                return null;

            // 글자·숫자가 하나도 없는 경우 (".....", "---" 등)
            bool hasLetterOrDigit = false;
            foreach (char c in trim)
            {
                if (char.IsLetterOrDigit(c)) { hasLetterOrDigit = true; break; }
            }
            if (!hasLetterOrDigit) return null;

            // 동일 문자 반복 환각 ("아 아 아 아 아") — 공백 제외 5자 이상에서
            // 최빈 문자가 80% 초과면 환각으로 본다. O(n)
            var freq = new Dictionary<char, int>();
            int total = 0, max = 0;
            foreach (char c in trim)
            {
                if (char.IsWhiteSpace(c)) continue;
                total++;
                freq.TryGetValue(c, out int n);
                freq[c] = ++n;
                if (n > max) max = n;
            }
            if (total >= 5 && (float)max / total > 0.8f) return null;

            return trim;
        }
    }
}
```

- [ ] **Step 4: 테스트 실행 — 통과 확인**

Expected: `$LASTEXITCODE` = 0, 12개 케이스 통과.

- [ ] **Step 5: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: TranscriptFilter(환각 텍스트 필터) 추가"
```

---

### Task 4: StreamingVad (스트리밍 VAD 게이트)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/IVadModel.cs`
- Create: `Assets/Scripts/ProjectLucia/Audio/VadSettings.cs`
- Create: `Assets/Scripts/ProjectLucia/Audio/StreamingVad.cs`
- Test: `Assets/Tests/EditMode/StreamingVadTests.cs`
- Test helper: `Assets/Tests/EditMode/FakeVadModel.cs`

핵심: 기존처럼 1.5초를 매번 재분석하지 않고, 새 512샘플 윈도우만 상태 유지 모델에 순서대로 공급한다. 히스테리시스(진입 0.5 / 이탈 0.35) + 최소발화 250ms + 최소침묵 500ms를 윈도우 단위로 카운트한다.

- [ ] **Step 1: 인터페이스/설정 작성** (테스트가 참조하므로 먼저)

`Assets/Scripts/ProjectLucia/Audio/IVadModel.cs`:
```csharp
namespace ProjectLucia.Audio
{
    /// <summary>스트리밍 VAD 모델. 내부 상태를 유지하며 윈도우 단위로 음성 확률을 낸다.</summary>
    public interface IVadModel
    {
        /// <summary>모델이 요구하는 윈도우 크기(샘플 수). Silero 16kHz는 512.</summary>
        int WindowSize { get; }

        /// <summary>window.Length == WindowSize 가정. 0~1 음성 확률을 반환한다.</summary>
        float Predict(float[] window);

        /// <summary>내부 상태(RNN state 등)를 초기화한다.</summary>
        void Reset();
    }
}
```

`Assets/Scripts/ProjectLucia/Audio/VadSettings.cs`:
```csharp
namespace ProjectLucia.Audio
{
    public sealed class VadSettings
    {
        public int SampleRate = 16000;
        /// <summary>발화 진입 임계값.</summary>
        public float Threshold = 0.5f;
        /// <summary>이탈 임계값 = Threshold - ThresholdGap (히스테리시스).</summary>
        public float ThresholdGap = 0.15f;
        public int MinSpeechMs = 250;
        public int MinSilenceMs = 500;
    }
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

`Assets/Tests/EditMode/FakeVadModel.cs`:
```csharp
using System.Collections.Generic;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    /// <summary>큐에 넣어둔 확률을 순서대로 반환하는 가짜 VAD 모델. 큐가 비면 0을 반환.</summary>
    public class FakeVadModel : IVadModel
    {
        public readonly Queue<float> Probs = new Queue<float>();
        public int ResetCount;

        public int WindowSize => 512;

        public float Predict(float[] window) => Probs.Count > 0 ? Probs.Dequeue() : 0f;

        public void Reset() => ResetCount++;

        public void EnqueueProbs(float prob, int count)
        {
            for (int i = 0; i < count; i++) Probs.Enqueue(prob);
        }
    }
}
```

`Assets/Tests/EditMode/StreamingVadTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class StreamingVadTests
    {
        // 16kHz / 512샘플 윈도우 = 32ms.
        // MinSpeechMs 250 → ceil(250/32) = 8윈도우, MinSilenceMs 500 → ceil(500/32) = 16윈도우.
        private FakeVadModel _model;
        private StreamingVad _vad;
        private int _started, _ended;

        [SetUp]
        public void SetUp()
        {
            _model = new FakeVadModel();
            _vad = new StreamingVad(_model, new VadSettings());
            _started = 0;
            _ended = 0;
            _vad.SpeechStarted += () => _started++;
            _vad.SpeechEnded += () => _ended++;
        }

        private void FeedWindows(int count)
        {
            var samples = new float[512];
            for (int i = 0; i < count; i++) _vad.Process(samples, samples.Length);
        }

        [Test]
        public void SpeechStarted_AfterMinSpeechDuration()
        {
            _model.EnqueueProbs(0.9f, 8);
            FeedWindows(7);
            Assert.That(_started, Is.EqualTo(0), "8윈도우 미만이면 시작 안 함");
            FeedWindows(1);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_vad.IsSpeaking, Is.True);
        }

        [Test]
        public void ShortBlip_DoesNotTriggerSpeech()
        {
            _model.EnqueueProbs(0.9f, 7);
            _model.EnqueueProbs(0.1f, 1);   // 7윈도우 음성 후 침묵 → 카운터 리셋
            _model.EnqueueProbs(0.9f, 7);
            FeedWindows(15);
            Assert.That(_started, Is.EqualTo(0));
        }

        [Test]
        public void SpeechEnded_AfterMinSilenceDuration()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.1f, 16);  // 침묵 16윈도우 → 종료
            FeedWindows(24);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(1));
            Assert.That(_vad.IsSpeaking, Is.False);
        }

        [Test]
        public void Hysteresis_MidProbability_KeepsSpeaking()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.4f, 30);  // 이탈 임계값(0.35) 이상 → 발화 유지
            FeedWindows(38);
            Assert.That(_started, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(0));
            Assert.That(_vad.IsSpeaking, Is.True);
        }

        [Test]
        public void SilenceRun_ResetByNewSpeech()
        {
            _model.EnqueueProbs(0.9f, 8);   // 발화 시작
            _model.EnqueueProbs(0.1f, 15);  // 침묵 15윈도우 (16 미만)
            _model.EnqueueProbs(0.9f, 1);   // 다시 음성 → 침묵 카운터 리셋
            _model.EnqueueProbs(0.1f, 15);  // 다시 침묵 15윈도우
            FeedWindows(39);
            Assert.That(_ended, Is.EqualTo(0), "연속 16윈도우 침묵이 아니면 종료 안 함");
        }

        [Test]
        public void Reset_ClearsStateAndResetsModel()
        {
            _model.EnqueueProbs(0.9f, 8);
            FeedWindows(8);
            Assert.That(_vad.IsSpeaking, Is.True);

            _vad.Reset();
            Assert.That(_vad.IsSpeaking, Is.False);
            Assert.That(_model.ResetCount, Is.EqualTo(1));
            Assert.That(_ended, Is.EqualTo(0), "Reset은 SpeechEnded를 발생시키지 않는다");
        }

        [Test]
        public void Process_PartialWindows_AccumulatesAcrossCalls()
        {
            // 256샘플씩 두 번 = 1윈도우
            _model.EnqueueProbs(0.9f, 8);
            var half = new float[256];
            for (int i = 0; i < 16; i++) _vad.Process(half, half.Length);
            Assert.That(_started, Is.EqualTo(1));
        }
    }
}
```

- [ ] **Step 3: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.StreamingVadTests"`. Expected: 컴파일 에러 (StreamingVad 없음).

- [ ] **Step 4: 구현**

`Assets/Scripts/ProjectLucia/Audio/StreamingVad.cs`:
```csharp
using System;

namespace ProjectLucia.Audio
{
    /// <summary>
    /// 스트리밍 VAD 게이트. 샘플을 순서대로 공급받아 윈도우 단위로 모델을 호출하고,
    /// 히스테리시스 + 최소지속시간 기준으로 발화 시작/종료 이벤트를 낸다.
    /// 스레드 안전하지 않음 — 단일 스레드에서 호출할 것.
    /// </summary>
    public sealed class StreamingVad
    {
        private readonly IVadModel _model;
        private readonly VadSettings _settings;
        private readonly float[] _window;
        private int _windowFill;

        private readonly int _minSpeechWindows;
        private readonly int _minSilenceWindows;
        private int _speechRun;   // 비발화 상태에서 연속 음성 윈도우 수
        private int _silenceRun;  // 발화 상태에서 연속 침묵 윈도우 수

        public bool IsSpeaking { get; private set; }

        public event Action SpeechStarted;
        public event Action SpeechEnded;

        public StreamingVad(IVadModel model, VadSettings settings)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _window = new float[model.WindowSize];

            float windowMs = 1000f * model.WindowSize / settings.SampleRate;
            _minSpeechWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSpeechMs / windowMs));
            _minSilenceWindows = Math.Max(1, (int)Math.Ceiling(settings.MinSilenceMs / windowMs));
        }

        public void Process(float[] samples, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _window[_windowFill++] = samples[i];
                if (_windowFill < _window.Length) continue;
                _windowFill = 0;
                Step(_model.Predict(_window));
            }
        }

        private void Step(float probability)
        {
            if (!IsSpeaking)
            {
                if (probability >= _settings.Threshold)
                {
                    _speechRun++;
                    if (_speechRun >= _minSpeechWindows)
                    {
                        IsSpeaking = true;
                        _speechRun = 0;
                        _silenceRun = 0;
                        SpeechStarted?.Invoke();
                    }
                }
                else
                {
                    _speechRun = 0;
                }
            }
            else
            {
                float exitThreshold = _settings.Threshold - _settings.ThresholdGap;
                if (probability < exitThreshold)
                {
                    _silenceRun++;
                    if (_silenceRun >= _minSilenceWindows)
                    {
                        IsSpeaking = false;
                        _speechRun = 0;
                        _silenceRun = 0;
                        SpeechEnded?.Invoke();
                    }
                }
                else
                {
                    _silenceRun = 0; // 히스테리시스: 이탈 임계값 이상이면 발화 유지
                }
            }
        }

        /// <summary>상태 초기화. SpeechEnded 이벤트는 발생시키지 않는다.</summary>
        public void Reset()
        {
            _model.Reset();
            _windowFill = 0;
            _speechRun = 0;
            _silenceRun = 0;
            IsSpeaking = false;
        }
    }
}
```

- [ ] **Step 5: 테스트 실행 — 통과 확인**

Expected: `$LASTEXITCODE` = 0, 7개 테스트 통과.

- [ ] **Step 6: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: StreamingVad(스트리밍 VAD 게이트) 추가"
```

---

### Task 5: SpeakerGate (화자 판정 게이트)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/ISpeakerVerifier.cs`
- Create: `Assets/Scripts/ProjectLucia/Audio/SpeakerGate.cs`
- Test: `Assets/Tests/EditMode/SpeakerGateTests.cs`
- Test helper: `Assets/Tests/EditMode/FakeSpeakerVerifier.cs`

발화 완성 후 첫 구간(기본 1.5초)으로 화자 일치를 1회 판정한다. 단발 전사 구조라 조기 판정·대기열이 필요 없다.

- [ ] **Step 1: 인터페이스 작성**

`Assets/Scripts/ProjectLucia/Audio/ISpeakerVerifier.cs`:
```csharp
namespace ProjectLucia.Audio
{
    /// <summary>화자 인식(ASV) 검증기 추상화.</summary>
    public interface ISpeakerVerifier
    {
        /// <summary>false면 게이트를 건너뛴다 (참조 음성 없음 / 기능 꺼짐).</summary>
        bool IsEnabled { get; }

        /// <summary>판정에 필요한 최소 샘플 수 (16kHz 기준 8000 = 0.5초).</summary>
        int MinSamples { get; }

        bool Verify(float[] audio, out float score);
    }

    public enum SpeakerDecision { Accepted, Rejected, TooShort }
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

`Assets/Tests/EditMode/FakeSpeakerVerifier.cs`:
```csharp
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class FakeSpeakerVerifier : ISpeakerVerifier
    {
        public bool IsEnabled { get; set; } = true;
        public int MinSamples { get; set; } = 8000;
        public bool Result { get; set; } = true;
        public float Score { get; set; } = 0.9f;
        public float[] LastAudio;

        public bool Verify(float[] audio, out float score)
        {
            LastAudio = audio;
            score = Score;
            return Result;
        }
    }
}
```

`Assets/Tests/EditMode/SpeakerGateTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class SpeakerGateTests
    {
        private const int Rate = 16000;

        [Test]
        public void Decide_VerifierDisabled_Accepted()
        {
            var verifier = new FakeSpeakerVerifier { IsEnabled = false };
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            var result = gate.Decide(new float[Rate * 2], out float score);
            Assert.That(result, Is.EqualTo(SpeakerDecision.Accepted));
            Assert.That(score, Is.EqualTo(1f));
            Assert.That(verifier.LastAudio, Is.Null, "비활성이면 Verify를 호출하지 않는다");
        }

        [Test]
        public void Decide_NullVerifier_Accepted()
        {
            var gate = new SpeakerGate(null, 1.5f, Rate);
            Assert.That(gate.Decide(new float[Rate], out _), Is.EqualTo(SpeakerDecision.Accepted));
        }

        [Test]
        public void Decide_TooShort_ReturnsTooShort()
        {
            var verifier = new FakeSpeakerVerifier { MinSamples = 8000 };
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            Assert.That(gate.Decide(new float[7999], out _), Is.EqualTo(SpeakerDecision.TooShort));
        }

        [Test]
        public void Decide_VerifierAccepts_Accepted()
        {
            var verifier = new FakeSpeakerVerifier { Result = true, Score = 0.85f };
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            var result = gate.Decide(new float[Rate], out float score);
            Assert.That(result, Is.EqualTo(SpeakerDecision.Accepted));
            Assert.That(score, Is.EqualTo(0.85f));
        }

        [Test]
        public void Decide_VerifierRejects_Rejected()
        {
            var verifier = new FakeSpeakerVerifier { Result = false, Score = 0.3f };
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            Assert.That(gate.Decide(new float[Rate], out _), Is.EqualTo(SpeakerDecision.Rejected));
        }

        [Test]
        public void Decide_LongUtterance_UsesOnlyDecisionWindow()
        {
            var verifier = new FakeSpeakerVerifier();
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            gate.Decide(new float[Rate * 10], out _);   // 10초 발화
            Assert.That(verifier.LastAudio.Length, Is.EqualTo((int)(1.5f * Rate)));
        }

        [Test]
        public void Decide_ShortButValidUtterance_UsesWholeAudio()
        {
            var verifier = new FakeSpeakerVerifier();
            var gate = new SpeakerGate(verifier, 1.5f, Rate);
            gate.Decide(new float[Rate], out _);   // 1초 발화 (0.5초 이상, 1.5초 미만)
            Assert.That(verifier.LastAudio.Length, Is.EqualTo(Rate));
        }
    }
}
```

- [ ] **Step 3: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.SpeakerGateTests"`. Expected: 컴파일 에러.

- [ ] **Step 4: 구현**

`Assets/Scripts/ProjectLucia/Audio/SpeakerGate.cs`:
```csharp
using System;

namespace ProjectLucia.Audio
{
    /// <summary>발화 첫 구간(기본 1.5초)으로 화자 일치 여부를 판정하는 게이트.</summary>
    public sealed class SpeakerGate
    {
        private readonly ISpeakerVerifier _verifier;
        private readonly int _decisionSamples;

        public SpeakerGate(ISpeakerVerifier verifier, float decisionSeconds, int sampleRate)
        {
            _verifier = verifier;
            _decisionSamples = (int)(decisionSeconds * sampleRate);
        }

        public SpeakerDecision Decide(float[] utterance, out float score)
        {
            score = 1f;
            if (_verifier == null || !_verifier.IsEnabled)
                return SpeakerDecision.Accepted;

            if (utterance.Length < _verifier.MinSamples)
                return SpeakerDecision.TooShort;

            float[] head = utterance;
            if (utterance.Length > _decisionSamples)
            {
                head = new float[_decisionSamples];
                Array.Copy(utterance, head, _decisionSamples);
            }

            return _verifier.Verify(head, out score)
                ? SpeakerDecision.Accepted
                : SpeakerDecision.Rejected;
        }
    }
}
```

- [ ] **Step 5: 테스트 실행 — 통과 확인**

Expected: 7개 테스트 통과.

- [ ] **Step 6: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: SpeakerGate(화자 판정 게이트) 추가"
```

---

### Task 6: AudioResampler (참조 클립 리샘플링)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/AudioResampler.cs`
- Test: `Assets/Tests/EditMode/AudioResamplerTests.cs`

ASV 신뢰성 구멍(44.1kHz 참조 클립 vs 16kHz 마이크 입력) 해소용.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/AudioResamplerTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class AudioResamplerTests
    {
        [Test]
        public void ToMono_Stereo_AveragesChannels()
        {
            // L=1.0, R=0.0 인터리브 → 0.5
            var stereo = new float[] { 1f, 0f, 1f, 0f };
            var mono = AudioResampler.ToMono(stereo, 2);
            Assert.That(mono, Is.EqualTo(new float[] { 0.5f, 0.5f }));
        }

        [Test]
        public void ToMono_AlreadyMono_ReturnsSameArray()
        {
            var input = new float[] { 1f, 2f };
            Assert.That(AudioResampler.ToMono(input, 1), Is.SameAs(input));
        }

        [Test]
        public void Resample_SameRate_ReturnsSameArray()
        {
            var input = new float[] { 1f, 2f, 3f };
            Assert.That(AudioResampler.Resample(input, 16000, 16000), Is.SameAs(input));
        }

        [Test]
        public void Resample_48kTo16k_OneThirdLength()
        {
            var input = new float[4800];   // 0.1초 @48kHz
            var output = AudioResampler.Resample(input, 48000, 16000);
            Assert.That(output.Length, Is.EqualTo(1600));
        }

        [Test]
        public void Resample_ConstantSignal_ValuesPreserved()
        {
            var input = new float[441];
            for (int i = 0; i < input.Length; i++) input[i] = 0.7f;
            var output = AudioResampler.Resample(input, 44100, 16000);
            foreach (var v in output)
                Assert.That(v, Is.EqualTo(0.7f).Within(1e-5f));
        }

        [Test]
        public void Resample_Empty_ReturnsEmpty()
        {
            Assert.That(AudioResampler.Resample(new float[0], 44100, 16000), Is.Empty);
        }
    }
}
```

- [ ] **Step 2: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.AudioResamplerTests"`. Expected: 컴파일 에러.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Audio/AudioResampler.cs`:
```csharp
using System;

namespace ProjectLucia.Audio
{
    /// <summary>간단한 오디오 변환 유틸 (모노 믹스다운, 선형 보간 리샘플링).</summary>
    public static class AudioResampler
    {
        /// <summary>인터리브 멀티채널 → 채널 평균 모노. 이미 모노면 원본 배열 반환.</summary>
        public static float[] ToMono(float[] interleaved, int channels)
        {
            if (channels <= 1) return interleaved;
            int monoLen = interleaved.Length / channels;
            var mono = new float[monoLen];
            for (int i = 0; i < monoLen; i++)
            {
                float sum = 0f;
                int baseIdx = i * channels;
                for (int ch = 0; ch < channels; ch++) sum += interleaved[baseIdx + ch];
                mono[i] = sum / channels;
            }
            return mono;
        }

        /// <summary>선형 보간 리샘플링. 같은 레이트면 원본 배열 반환.</summary>
        public static float[] Resample(float[] mono, int fromRate, int toRate)
        {
            if (fromRate == toRate || mono.Length == 0) return mono;

            int outLen = (int)((long)mono.Length * toRate / fromRate);
            if (outLen <= 0) return Array.Empty<float>();

            var result = new float[outLen];
            double step = (double)fromRate / toRate;
            for (int i = 0; i < outLen; i++)
            {
                double srcPos = i * step;
                int i0 = (int)srcPos;
                int i1 = Math.Min(i0 + 1, mono.Length - 1);
                float t = (float)(srcPos - i0);
                result[i] = mono[i0] * (1f - t) + mono[i1] * t;
            }
            return result;
        }
    }
}
```

- [ ] **Step 4: 테스트 실행 — 통과 확인**

Expected: 6개 테스트 통과.

- [ ] **Step 5: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: AudioResampler 추가"
```

---

### Task 7: VoicePipeline (상태 머신 오케스트레이터)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Audio/VoicePipeline.cs`
- Test: `Assets/Tests/EditMode/VoicePipelineTests.cs`

계약: `Feed`는 단일 워커 스레드에서만 호출. 이벤트도 그 스레드에서 발생. `Suppress`/`Resume`은 메인 스레드에서 호출 가능 (volatile 플래그만 토글, 정리는 워커의 다음 Feed에서 수행).

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/VoicePipelineTests.cs`:
```csharp
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Audio;

namespace ProjectLucia.Audio.Tests
{
    public class VoicePipelineTests
    {
        // 512샘플 = 32ms 윈도우. 발화 시작 = 음성 8윈도우, 종료 = 침묵 16윈도우.
        private FakeVadModel _model;
        private FakeSpeakerVerifier _verifier;
        private VoicePipeline _pipeline;
        private readonly List<float[]> _ready = new List<float[]>();
        private readonly List<float> _rejected = new List<float>();
        private readonly List<bool> _activity = new List<bool>();

        [SetUp]
        public void SetUp()
        {
            _model = new FakeVadModel();
            _verifier = new FakeSpeakerVerifier { IsEnabled = false };
            _ready.Clear(); _rejected.Clear(); _activity.Clear();
            Build(new VoicePipelineSettings());
        }

        private void Build(VoicePipelineSettings settings)
        {
            var vad = new StreamingVad(_model, new VadSettings());
            var gate = new SpeakerGate(_verifier, 1.5f, 16000);
            _pipeline = new VoicePipeline(vad, gate, settings);
            _pipeline.UtteranceReady += a => _ready.Add(a);
            _pipeline.UtteranceRejected += s => _rejected.Add(s);
            _pipeline.SpeechActivityChanged += b => _activity.Add(b);
        }

        /// <summary>일정한 값으로 채운 512샘플 윈도우 count개를 확률 prob로 공급.</summary>
        private void FeedWindows(float prob, int count, float sampleValue = 0f)
        {
            var samples = new float[512];
            for (int i = 0; i < samples.Length; i++) samples[i] = sampleValue;
            for (int w = 0; w < count; w++)
            {
                _model.Probs.Enqueue(prob);
                _pipeline.Feed(samples, samples.Length);
            }
        }

        [Test]
        public void FullUtterance_EmitsUtteranceReady()
        {
            FeedWindows(0.1f, 5);            // 침묵
            FeedWindows(0.9f, 20);           // 음성 (8윈도우째에 발화 시작)
            FeedWindows(0.1f, 16);           // 침묵 → 발화 종료
            Assert.That(_ready.Count, Is.EqualTo(1));
            Assert.That(_rejected, Is.Empty);
            // 발화 시작 감지 지연(8윈도우) + 프리롤 포함이므로 음성 20윈도우보다 길어야 한다
            Assert.That(_ready[0].Length, Is.GreaterThanOrEqualTo(20 * 512));
        }

        [Test]
        public void Utterance_IncludesPreRollAudio()
        {
            // 프리롤 구간은 0.7f, 발화 구간은 0.5f 값으로 채워 구분한다
            FeedWindows(0.1f, 10, sampleValue: 0.7f);   // 발화 직전 오디오
            FeedWindows(0.9f, 20, sampleValue: 0.5f);
            FeedWindows(0.1f, 16, sampleValue: 0f);
            Assert.That(_ready.Count, Is.EqualTo(1));
            Assert.That(_ready[0][0], Is.EqualTo(0.7f), "발화 앞에 프리롤 오디오가 포함되어야 한다");
        }

        [Test]
        public void SpeechActivity_TrueThenFalse()
        {
            FeedWindows(0.9f, 8);
            FeedWindows(0.1f, 16);
            Assert.That(_activity, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void RejectedSpeaker_EmitsUtteranceRejected()
        {
            _verifier.IsEnabled = true;
            _verifier.Result = false;
            _verifier.Score = 0.2f;
            FeedWindows(0.9f, 40);           // 40윈도우 ≈ 1.28초 발화 (MinSamples 8000=0.5초 이상)
            FeedWindows(0.1f, 16);
            Assert.That(_ready, Is.Empty);
            Assert.That(_rejected, Is.EqualTo(new[] { 0.2f }));
        }

        [Test]
        public void TooShortUtterance_Discarded()
        {
            _verifier.IsEnabled = true;
            _verifier.MinSamples = 16000 * 60;   // 어떤 발화도 부족하게
            FeedWindows(0.9f, 20);
            FeedWindows(0.1f, 16);
            Assert.That(_ready, Is.Empty);
            Assert.That(_rejected, Is.Empty);
        }

        [Test]
        public void Suppressed_DropsAllAudio()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 40);
            FeedWindows(0.1f, 16);
            Assert.That(_ready, Is.Empty);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Suppressed));
        }

        [Test]
        public void SuppressDuringCapture_DiscardsUtteranceAndSignalsInactive()
        {
            FeedWindows(0.9f, 10);           // 발화 중
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
            _pipeline.Suppress();
            FeedWindows(0.9f, 5);            // 억제 중 Feed → 정리 수행
            Assert.That(_ready, Is.Empty);
            Assert.That(_activity[_activity.Count - 1], Is.False);
        }

        [Test]
        public void Resume_AllowsNewUtterance()
        {
            _pipeline.Suppress();
            FeedWindows(0.9f, 5);            // 억제 중 (정리 수행)
            _pipeline.Resume();
            FeedWindows(0.9f, 20);
            FeedWindows(0.1f, 16);
            Assert.That(_ready.Count, Is.EqualTo(1));
        }

        [Test]
        public void MaxUtterance_ForcesEmissionAndKeepsRunning()
        {
            Build(new VoicePipelineSettings { MaxUtteranceSeconds = 1f });   // 상한 1초
            FeedWindows(0.9f, 60);           // 60윈도우 ≈ 1.9초 연속 음성
            Assert.That(_ready.Count, Is.EqualTo(1), "상한 도달 시 즉시 방출");
            Assert.That(_model.ResetCount, Is.GreaterThanOrEqualTo(1), "VAD 상태도 리셋");
        }

        [Test]
        public void State_TransitionsCorrectly()
        {
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Listening));
            FeedWindows(0.9f, 8);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Capturing));
            FeedWindows(0.1f, 16);
            Assert.That(_pipeline.State, Is.EqualTo(PipelineState.Listening));
        }
    }
}
```

- [ ] **Step 2: 테스트 실행 — 실패 확인**

`-testFilter "ProjectLucia.Audio.Tests.VoicePipelineTests"`. Expected: 컴파일 에러.

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Audio/VoicePipeline.cs`:
```csharp
using System;
using System.Collections.Generic;

namespace ProjectLucia.Audio
{
    public enum PipelineState { Listening, Capturing, Suppressed }

    public sealed class VoicePipelineSettings
    {
        public int SampleRate = 16000;
        /// <summary>발화 시작 감지 지연(MinSpeechMs) 보상 + 패딩용 프리롤.</summary>
        public float PreRollSeconds = 0.6f;
        /// <summary>발화 길이 상한. 도달하면 그 지점까지 잘라서 방출한다.</summary>
        public float MaxUtteranceSeconds = 30f;
    }

    /// <summary>
    /// 마이크 오디오 → VAD → 화자 게이트 → 발화 단위 방출을 담당하는 상태 머신.
    /// Feed와 이벤트는 단일 워커 스레드에서 실행된다.
    /// Suppress/Resume은 다른 스레드에서 호출 가능 (volatile 플래그만 토글).
    /// </summary>
    public sealed class VoicePipeline
    {
        private readonly StreamingVad _vad;
        private readonly SpeakerGate _gate;
        private readonly RollingBuffer _preRoll;
        private readonly List<float> _utterance = new List<float>();
        private readonly int _maxUtteranceSamples;

        private volatile bool _suppressed;
        private bool _suppressCleanupDone;   // 워커 스레드 전용
        private bool _capturing;             // 워커 스레드 전용

        public PipelineState State =>
            _suppressed ? PipelineState.Suppressed :
            _capturing ? PipelineState.Capturing : PipelineState.Listening;

        /// <summary>VAD 발화 감지 상태 변화 (UI 인디케이터용). 워커 스레드에서 발생.</summary>
        public event Action<bool> SpeechActivityChanged;
        /// <summary>화자 게이트를 통과(또는 스킵)한 발화 오디오. 워커 스레드에서 발생.</summary>
        public event Action<float[]> UtteranceReady;
        /// <summary>화자 게이트에서 차단된 발화의 점수. 워커 스레드에서 발생.</summary>
        public event Action<float> UtteranceRejected;
        /// <summary>화자 판정 점수 로그 (score, accepted). 워커 스레드에서 발생.</summary>
        public event Action<float, bool> SpeakerScored;

        public VoicePipeline(StreamingVad vad, SpeakerGate gate, VoicePipelineSettings settings)
        {
            _vad = vad ?? throw new ArgumentNullException(nameof(vad));
            _gate = gate ?? throw new ArgumentNullException(nameof(gate));
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            _preRoll = new RollingBuffer((int)(settings.PreRollSeconds * settings.SampleRate));
            _maxUtteranceSamples = (int)(settings.MaxUtteranceSeconds * settings.SampleRate);

            _vad.SpeechStarted += OnSpeechStarted;
            _vad.SpeechEnded += OnSpeechEnded;
        }

        public void Feed(float[] samples, int count)
        {
            if (_suppressed)
            {
                if (!_suppressCleanupDone)
                {
                    bool wasCapturing = _capturing;
                    Reset();
                    _suppressCleanupDone = true;
                    if (wasCapturing) SpeechActivityChanged?.Invoke(false);
                }
                return;
            }
            _suppressCleanupDone = false;

            // 여기서 OnSpeechStarted/OnSpeechEnded가 인라인 호출될 수 있다.
            // 프리롤은 Feed 마지막에 추가되므로 OnSpeechStarted 시점의 프리롤에는
            // 현재 청크가 없다 → 현재 청크는 아래에서 한 번만 추가된다 (중복 없음).
            _vad.Process(samples, count);

            if (_capturing)
            {
                for (int i = 0; i < count; i++) _utterance.Add(samples[i]);

                if (_utterance.Count >= _maxUtteranceSamples)
                {
                    FinalizeUtterance();
                    _vad.Reset();
                    SpeechActivityChanged?.Invoke(false);
                }
            }

            _preRoll.Append(samples, 0, count);
        }

        /// <summary>응답 대기/재생 중 오디오 완전 무시. 어느 스레드에서든 호출 가능.</summary>
        public void Suppress() => _suppressed = true;

        /// <summary>다시 듣기 시작. 어느 스레드에서든 호출 가능.</summary>
        public void Resume() => _suppressed = false;

        /// <summary>내부 상태 초기화 (녹음 중지 시). 워커 스레드에서 호출할 것.</summary>
        public void Reset()
        {
            _capturing = false;
            _utterance.Clear();
            _preRoll.Clear();
            _vad.Reset();
        }

        private void OnSpeechStarted()
        {
            _capturing = true;
            _utterance.Clear();
            // 프리롤 포함: 발화 시작 감지가 MinSpeechMs만큼 늦으므로 그 앞 오디오를 보상
            float[] preRoll = _preRoll.ToArray();
            for (int i = 0; i < preRoll.Length; i++) _utterance.Add(preRoll[i]);
            SpeechActivityChanged?.Invoke(true);
        }

        private void OnSpeechEnded()
        {
            if (!_capturing) return;
            FinalizeUtterance();
            SpeechActivityChanged?.Invoke(false);
        }

        private void FinalizeUtterance()
        {
            _capturing = false;
            float[] audio = _utterance.ToArray();
            _utterance.Clear();

            var decision = _gate.Decide(audio, out float score);
            switch (decision)
            {
                case SpeakerDecision.Accepted:
                    SpeakerScored?.Invoke(score, true);
                    UtteranceReady?.Invoke(audio);
                    break;
                case SpeakerDecision.Rejected:
                    SpeakerScored?.Invoke(score, false);
                    UtteranceRejected?.Invoke(score);
                    break;
                case SpeakerDecision.TooShort:
                    break;   // 판정 불가능한 짧은 발화는 폐기
            }
        }
    }
}
```

- [ ] **Step 4: 테스트 실행 — 통과 확인**

Expected: 10개 테스트 통과.

- [ ] **Step 5: 전체 테스트 실행 (회귀 확인)**

필터 없이 전체 EditMode 실행. Expected: `$LASTEXITCODE` = 0.

- [ ] **Step 6: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/Audio Assets/Tests
git commit -m "음성 파이프라인: VoicePipeline(상태 머신 오케스트레이터) 추가"
```

---

### Task 8: Unity 어댑터 (Silero/ASV) + SpeakerVerifierORT 수정

**Files:**
- Create: `Assets/Scripts/ProjectLucia/AudioBridge/SileroVadModelAdapter.cs`
- Create: `Assets/Scripts/ProjectLucia/AudioBridge/SpeakerVerifierAdapter.cs`
- Modify: `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/SpeakerVerifierORT.cs`

`AudioBridge` 폴더는 asmdef 없이 Assembly-CSharp 소속 (ONNX·Unity·기존 코드 참조 가능). ONNX가 필요해 EditMode 테스트 없음 — 컴파일 검증으로 대체.

- [ ] **Step 1: SileroVadModelAdapter 작성**

`Assets/Scripts/ProjectLucia/AudioBridge/SileroVadModelAdapter.cs`:
```csharp
using System;
using ProjectLucia.Audio;
using ProjectLucia.ThirdParty.VAD;

namespace ProjectLucia.AudioBridge
{
    /// <summary>SileroVadOnnxModel을 스트리밍 IVadModel로 감싸는 어댑터.</summary>
    public sealed class SileroVadModelAdapter : IVadModel, IDisposable
    {
        private readonly SileroVadOnnxModel _model;
        private readonly float[][] _batch = new float[1][];

        public SileroVadModelAdapter(string modelPath)
        {
            _model = new SileroVadOnnxModel(modelPath);
        }

        public int WindowSize => 512;   // 16kHz 고정

        public float Predict(float[] window)
        {
            _batch[0] = window;
            return _model.Call(_batch, 16000)[0];
        }

        public void Reset() => _model.ResetStates();

        public void Dispose() => _model.Dispose();
    }
}
```

- [ ] **Step 2: SpeakerVerifierORT에 HasReferences 추가 및 리샘플링/백그라운드 로드 수정**

`Assets/Scripts/ProjectLucia/ThirdParty/Whisper/SpeakerVerifierORT.cs` 수정 3건:

(a) `IsReady` 프로퍼티 아래에 추가:
```csharp
        /// <summary>
        /// 등록된 주인님 목소리(Positive 임베딩)가 하나 이상 있는지 여부
        /// </summary>
        public bool HasReferences
        {
            get { lock (_lock) return _masterEmbeddings.Count > 0; }
        }
```

(b) `ExtractEmbeddingFromClip`를 16kHz 리샘플링 + 백그라운드 추론으로 교체. 기존 메서드:
```csharp
        private float[] ExtractEmbeddingFromClip(AudioClip clip)
        {
            float[] samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            if (clip.channels > 1) samples = ConvertToMono(samples, clip.channels);
            return ExtractEmbedding(samples);
        }
```
를 다음으로 교체 (`using ProjectLucia.Audio;` 파일 상단에 추가, 기존 `ConvertToMono` 메서드는 삭제):
```csharp
        private const int TargetSampleRate = 16000;

        private float[] ExtractEmbeddingFromClip(AudioClip clip)
        {
            // 메인 스레드: 클립 데이터 읽기 (Unity API)
            float[] samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);

            // 마이크 입력(16kHz)과 같은 조건으로 정규화 — 모노 변환 + 리샘플링
            samples = AudioResampler.ToMono(samples, clip.channels);
            samples = AudioResampler.Resample(samples, clip.frequency, TargetSampleRate);

            return ExtractEmbedding(samples);
        }
```

(c) `LoadClipsFromFolderAsync`의 임베딩 추출을 백그라운드로 이동. 기존:
```csharp
                    float[] emb = null;
                    lock (_lock)
                    {
                        if (_session != null)
                            emb = ExtractEmbeddingFromClip(clip);
                    }
```
를 다음으로 교체 (클립 데이터 읽기는 메인 스레드, 추론만 백그라운드):
```csharp
                    // 클립 데이터 읽기/리샘플링은 메인 스레드, ONNX 추론은 백그라운드
                    float[] samples = new float[clip.samples * clip.channels];
                    clip.GetData(samples, 0);
                    samples = AudioResampler.ToMono(samples, clip.channels);
                    samples = AudioResampler.Resample(samples, clip.frequency, TargetSampleRate);

                    float[] emb = await Task.Run(() =>
                    {
                        lock (_lock)
                        {
                            return _session != null ? ExtractEmbedding(samples) : null;
                        }
                    });
```
이 교체로 `ExtractEmbeddingFromClip` 메서드는 사용처가 없어지므로 삭제한다 ((b)에서 만든 버전 포함 — 로직이 (c) 안으로 흡수됨). `TargetSampleRate` 상수는 유지.

- [ ] **Step 3: SpeakerVerifierAdapter 작성**

`Assets/Scripts/ProjectLucia/AudioBridge/SpeakerVerifierAdapter.cs`:
```csharp
using ProjectLucia.Audio;
using ProjectLucia.ThirdParty.Whisper;

namespace ProjectLucia.AudioBridge
{
    /// <summary>SpeakerVerifierORT를 ISpeakerVerifier로 감싸는 어댑터.</summary>
    public sealed class SpeakerVerifierAdapter : ISpeakerVerifier
    {
        private readonly SpeakerVerifierORT _verifier;
        private readonly bool _useVerification;

        public SpeakerVerifierAdapter(SpeakerVerifierORT verifier, bool useVerification)
        {
            _verifier = verifier;
            _useVerification = useVerification;
        }

        public bool IsEnabled =>
            _useVerification && _verifier != null && _verifier.IsReady && _verifier.HasReferences;

        /// <summary>VerifyUser의 최소 요구(0.5초 @16kHz)와 동일.</summary>
        public int MinSamples => 8000;

        public bool Verify(float[] audio, out float score) => _verifier.VerifyUser(audio, out score);
    }
}
```

- [ ] **Step 4: 컴파일 검증**

공통 명령어의 컴파일 검증 실행. Expected: `$LASTEXITCODE` = 0. 실패 시 로그에서 `error CS` 검색해 수정.

- [ ] **Step 5: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/AudioBridge Assets/Scripts/ProjectLucia/ThirdParty/Whisper/SpeakerVerifierORT.cs
git commit -m "음성 파이프라인: Silero/ASV 어댑터 추가, 참조 클립 16kHz 리샘플링 및 백그라운드 임베딩 추출"
```

---

### Task 9: VoicePipelineWorker (백그라운드 처리 스레드)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/AudioBridge/VoicePipelineWorker.cs`

메인 스레드에서 받은 청크를 전용 스레드에서 순서대로 `VoicePipeline.Feed`에 공급한다. ONNX 추론이 메인 스레드를 막지 않게 하는 것이 목적. 스펙 3.7: 청크 처리 예외는 로그 후 계속.

- [ ] **Step 1: 구현**

`Assets/Scripts/ProjectLucia/AudioBridge/VoicePipelineWorker.cs`:
```csharp
using System;
using System.Collections.Concurrent;
using System.Threading;
using ProjectLucia.Audio;
using ProjectLucia.Status;
using UnityEngine;

namespace ProjectLucia.AudioBridge
{
    /// <summary>
    /// 메인 스레드의 오디오 청크를 전용 워커 스레드에서 VoicePipeline에 순서대로 공급한다.
    /// VAD/ASV ONNX 추론이 메인 스레드를 막지 않게 한다.
    /// </summary>
    public sealed class VoicePipelineWorker : IDisposable
    {
        private readonly VoicePipeline _pipeline;
        private readonly BlockingCollection<float[]> _queue =
            new BlockingCollection<float[]>(boundedCapacity: 256);
        private readonly Thread _thread;
        private volatile bool _disposed;

        public VoicePipelineWorker(VoicePipeline pipeline)
        {
            _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            _thread = new Thread(Loop) { IsBackground = true, Name = "VoicePipelineWorker" };
            _thread.Start();
        }

        /// <summary>메인 스레드에서 호출. 큐가 가득 차면 청크를 버린다 (추론 병목 백프레셔).</summary>
        public void Enqueue(float[] samples)
        {
            if (_disposed || samples == null || samples.Length == 0) return;
            _queue.TryAdd(samples);
        }

        private void Loop()
        {
            try
            {
                foreach (var samples in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        _pipeline.Feed(samples, samples.Length);
                    }
                    catch (Exception e)
                    {
                        // 청크 하나의 실패로 파이프라인 전체를 멈추지 않는다
                        if (SettingData.IsDebug) Debug.LogException(e);
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // Dispose 경합 — 종료 중이므로 무시
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _queue.CompleteAdding();
            _thread.Join(2000);   // 백그라운드 스레드라 미종료 시에도 프로세스 종료에 지장 없음
            _queue.Dispose();
        }
    }
}
```

- [ ] **Step 2: 컴파일 검증**

Expected: `$LASTEXITCODE` = 0.

- [ ] **Step 3: Commit**

```powershell
git add Assets/Scripts/ProjectLucia/AudioBridge
git commit -m "음성 파이프라인: VoicePipelineWorker(백그라운드 처리 스레드) 추가"
```

---

### Task 10: MicrophoneRecord 재작성 (얇은 캡처 컴포넌트)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/Utils/MicrophoneRecord.cs` (전체 교체)

클래스명·주요 인스펙터 필드를 유지해 씬 참조를 보존하면서, 역할을 "마이크 캡처 + UI 필드 보관"으로 축소한다.

**보존해야 하는 외부 사용처 (시그니처 유지 필수):**
- `IntroController.cs:154` → `IsExistedVadFind()`
- `GameManager.cs:218`, `AudioModelDownloader.cs:308` → `CheckVadModel()`
- `SettingController.cs:391,525` → `isRecording`
- `StreamingSampleMic` (Task 11에서 재작성) → `StartRecordAsync()`, `StopRecord()`, `vadButton`, `vadIndicatorImage`, `VadImages`, `VadFocusImages`, `VadClickImages`, `Frequency`, 신규 `OnAudioChunk`

**삭제되는 것:** `AudioChunk` 구조체, `OnVadChangedDelegate`/`OnChunkReadyDelegate`/`OnRecordStopDelegate`/`OnSpeakerVerifiedDelegate` 및 이벤트, ASV 검문소 로직 전체(`ProcessChunkWithAsv`, `CheckSpeakerIdentityAsync`, `ResetAsvState`, `_pendingChunks`, `_asvAudioBuffer`), `SileroVadDetector` 필드/생성, `UpdateVad`/`UpdateChunks`, echo 재생(전체 녹음을 재생하는 디버그 기능 — 사용자 가치 없음, 스펙 승인 범위), `GetMicBuffer`/`GetMicBufferLast`/`GetMicBufferLength`, `whisperManager` 필드.

**동작 변경 주의:** `_lastVadPos` 버그와 `_clip` null 검사 echo 버그는 이 재작성으로 자연 소멸.

- [ ] **Step 1: 파일 전체 교체**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using ProjectLucia.Status;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace ProjectLucia.ThirdParty.Whisper.Runtime.Utils
{
    /// <summary>
    /// 마이크 캡처 전용 컴포넌트. 16kHz 모노 오디오를 링버퍼에서 읽어
    /// OnAudioChunk 이벤트로 내보낸다. VAD/ASV/전사는 VoicePipeline이 담당한다.
    /// </summary>
    public class MicrophoneRecord : MonoBehaviour
    {
        #region Inspector Settings

        [Header("Speaker Verification (ASV)")]
        [Tooltip("화자 인식 기능 사용 여부")]
        public bool useSpeakerVerification = true;

        [Tooltip("화자 판정에 사용할 발화 첫 구간 길이 (초)")]
        public float asvDecisionSeconds = 1.5f;

        [Header("Recording Settings")]
        [Tooltip("마이크 링버퍼 길이 (초)")]
        public int maxLengthSec = 60;

        [Header("Voice Activity Detection (VAD)")]
        public string sileroModelFileName = "silero_vad.onnx";
        public string voxcelebFileName = "voxceleb.onnx";

        [Tooltip("VAD 발화 진입 임계값")]
        public float vadThresold = 0.5f;

        [Tooltip("최소 발화 지속 시간 (ms)")]
        public int minSpeechDurationMs = 250;

        [Tooltip("발화 종료로 판단하는 최소 침묵 시간 (ms)")]
        public int minSilenceDurationMs = 500;

        [Header("UI References")]
        [Tooltip("발화 감지 상태 인디케이터")] [CanBeNull]
        public Image vadIndicatorImage;

        public Button vadButton;

        [Header("Microphone selection (optional)")]
        [CanBeNull] public TMP_Dropdown microphoneDropdown;
        public string microphoneDefaultLabel = "Default microphone";

        [SerializeField] private List<Sprite> vadImages;
        [SerializeField] private List<Sprite> vadFocusImages;
        [SerializeField] private List<Sprite> vadClickImages;

        #endregion

        #region Fields & Properties

        // Whisper/Silero는 16kHz를 요구한다
        public int Frequency => 16000;

        private AudioClip _clip;
        private int _lastMicPos;
        private bool _dropdownInitialized;
        private string _selectedMicDevice;

        public List<Sprite> VadImages
        {
            get => vadImages;
            set => vadImages = value;
        }

        public List<Sprite> VadFocusImages
        {
            get => vadFocusImages;
            set => vadFocusImages = value;
        }

        public List<Sprite> VadClickImages
        {
            get => vadClickImages;
            set => vadClickImages = value;
        }

        public string SelectedMicDevice
        {
            get => _selectedMicDevice;
            set
            {
                if (value != null && !AvailableMicDevices.Contains(value))
                    throw new ArgumentException("Microphone device not found");
                _selectedMicDevice = value;
            }
        }

        public string RecordStartMicDevice { get; private set; }
        public bool isRecording;
        public IEnumerable<string> AvailableMicDevices => Microphone.devices;

        private int ClipSamples => _clip.samples * _clip.channels;

        #endregion

        #region Events

        /// <summary>새 마이크 오디오 청크 (16kHz 모노). 메인 스레드에서 발생.</summary>
        public event Action<float[]> OnAudioChunk;

        #endregion

        #region Unity Lifecycle

        private void Update()
        {
            if (!isRecording || _clip == null) return;

            int micPos = Microphone.GetPosition(RecordStartMicDevice);
            if (micPos < 0) return;

            int newSamples = GetMicPosDist(_lastMicPos, micPos);
            if (newSamples <= 0) return;

            // 링버퍼 랩어라운드를 고려해 최대 2회로 나눠 읽는다
            var chunk = new float[newSamples];
            int firstLen = Math.Min(newSamples, ClipSamples - _lastMicPos);
            ReadClip(chunk, 0, _lastMicPos, firstLen);
            if (firstLen < newSamples)
                ReadClip(chunk, firstLen, 0, newSamples - firstLen);

            _lastMicPos = micPos;
            OnAudioChunk?.Invoke(chunk);
        }

        private void OnDestroy()
        {
            if (isRecording) StopRecord();
        }

        #endregion

        #region VAD Model Check (모델 존재 확인)

        public void CheckVadModel()
        {
            if (!SettingData.IsStartMode)
            {
                SettingData.IsExistedVad = IsExistedVadFind();
                if (SettingData.IsDebug) Debug.Log("Checking VAD model existence...");
            }

            if (!SettingData.IsExistedVad) return;

            if (microphoneDropdown != null && !_dropdownInitialized)
            {
                _dropdownInitialized = true;
                microphoneDropdown.options = AvailableMicDevices
                    .Prepend(microphoneDefaultLabel)
                    .Select(text => new TMP_Dropdown.OptionData(text))
                    .ToList();

                microphoneDropdown.value = microphoneDropdown.options
                    .FindIndex(op => op.text == microphoneDefaultLabel);

                microphoneDropdown.onValueChanged.AddListener(OnMicrophoneChanged);
            }
        }

        public bool IsExistedVadFind()
        {
            string vadFolderPath = Path.Combine(Application.streamingAssetsPath, "Vad");
            SettingData.VadModelPath = Path.Combine(vadFolderPath, sileroModelFileName);
            string voxcelebPath = Path.Combine(vadFolderPath, voxcelebFileName);

            if (!File.Exists(SettingData.VadModelPath))
            {
                if (SettingData.IsDebug) Debug.LogError($"[VAD Error] Model not found: {SettingData.VadModelPath}");
                return false;
            }

            if (!File.Exists(voxcelebPath))
            {
                if (SettingData.IsDebug) Debug.LogError($"[VAD Error] Model not found: {voxcelebPath}");
                return false;
            }

            return true;
        }

        #endregion

        #region Recording

        public Task StartRecordAsync()
        {
            if (isRecording) return Task.CompletedTask;

            RecordStartMicDevice = SelectedMicDevice;
            _clip = Microphone.Start(RecordStartMicDevice, true, maxLengthSec, Frequency);
            if (_clip == null)
                throw new InvalidOperationException("마이크를 시작할 수 없습니다.");

            _lastMicPos = 0;
            isRecording = true;
            return Task.CompletedTask;
        }

        public void StopRecord()
        {
            if (!isRecording) return;
            isRecording = false;

            Microphone.End(RecordStartMicDevice);
            if (_clip != null)
            {
                Destroy(_clip);
                _clip = null;
            }
            _lastMicPos = 0;
        }

        private void OnMicrophoneChanged(int ind)
        {
            if (microphoneDropdown == null) return;
            var opt = microphoneDropdown.options[ind];
            SelectedMicDevice = opt.text == microphoneDefaultLabel ? null : opt.text;
        }

        #endregion

        #region Helpers

        private void ReadClip(float[] dst, int dstOffset, int clipOffset, int length)
        {
            if (length <= 0) return;
            var tmp = new float[length];
            _clip.GetData(tmp, clipOffset);
            Array.Copy(tmp, 0, dst, dstOffset, length);
        }

        private int GetMicPosDist(int prevPos, int newPos)
        {
            if (newPos >= prevPos) return newPos - prevPos;
            return ClipSamples - prevPos + newPos;   // 랩어라운드
        }

        #endregion
    }
}
```

- [ ] **Step 2: 컴파일 검증**

Expected: **실패** — `StreamingSampleMic`, `WhisperStream`이 삭제된 `AudioChunk`/`OnChunkReady` 등을 아직 참조한다. 로그의 error CS 목록이 Task 11~12에서 고칠 파일들(StreamingSampleMic.cs, WhisperStream.cs, WhisperManager.cs)만 가리키는지 확인. 다른 파일이 나오면 그 참조도 Task 11~12 범위에 포함시킨다.
(컴파일이 깨진 상태이므로 이 태스크는 Task 11, 12와 **하나의 연속 작업 단위**다 — 중간에 세션을 끝내지 말 것.)

- [ ] **Step 3: 커밋은 Task 12 완료 후 일괄 수행** (컴파일 깨진 중간 상태 커밋 금지)

---

### Task 11: StreamingSampleMic 재작성 (파이프라인 오케스트레이터)

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs` (전체 교체)

**보존해야 하는 외부 사용처:** `SettingController.cs:393` → `OnRestart()`, `SettingController.cs:528,539` / `ServerClient.cs:726` → `OnButtonPressed()`, `ServerClient.cs:724` → `IsRunning`
**신규 공개 API:** `SuppressListening()`, `ResumeListening()` (Task 12에서 InputHandler/PanelManager가 호출)

- [ ] **Step 1: 파일 전체 교체**

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using ProjectLucia.Audio;
using ProjectLucia.AudioBridge;
using ProjectLucia.GUI;
using ProjectLucia.Status;
using ProjectLucia.ThirdParty.Whisper.Runtime;
using ProjectLucia.ThirdParty.Whisper.Runtime.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.ThirdParty.Whisper
{
    /// <summary>
    /// 음성 입력 오케스트레이터. 마이크 → VoicePipeline(VAD/ASV) → 발화 단위 Whisper 전사
    /// → 웨이크워드/필터 → InputHandler 전달까지의 생명주기와 UI를 관리한다.
    /// </summary>
    public class StreamingSampleMic : MonoBehaviour
    {
        #region Inspector Fields

        [Header("References (참조)")]
        [Tooltip("Whisper 모델 관리자")]
        public WhisperManager whisper;

        [Tooltip("마이크 캡처")]
        public MicrophoneRecord microphoneRecord;

        [Tooltip("화자 인식(Speaker Verification) 모듈")]
        public SpeakerVerifierORT speakerVerifier;

        [Header("UI (Optional)")]
        [Tooltip("인식된 텍스트를 표시할 UI (선택 사항)")]
        public TMP_InputField text;

        #endregion

        #region Private Fields

        private VoicePipeline _pipeline;
        private VoicePipelineWorker _worker;
        private SileroVadModelAdapter _vadModel;
        private readonly MainThreadDispatcher _dispatcher = new MainThreadDispatcher();
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        private volatile bool _isRunning;
        private bool _isStarting;
        private bool _isStopping;
        private bool _isDestroyed;
        private bool _isAppQuitting;

        private ActionManager _actionManager;
        private WhisperManager _whisperManager;
        private InputHandler _inputHandler;

        public bool IsRunning
        {
            get => _isRunning;
            set => _isRunning = value;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _actionManager  = GameManager.Instance.ActionManager;
            _whisperManager = GameManager.Instance.WhisperManager;
            _inputHandler   = GameManager.Instance.InputHandler;

            if (speakerVerifier == null)
                speakerVerifier = FindFirstObjectByType<SpeakerVerifierORT>();
        }

        private void Update()
        {
            _dispatcher.Update();
        }

        private void OnApplicationQuit()
        {
            _isAppQuitting = true;

            if (microphoneRecord != null)
            {
                try { microphoneRecord.StopRecord(); }
                catch { /* ignored */ }
            }

            DisposePipeline();
        }

        private void OnDestroy()
        {
            _isDestroyed = true;
            if (_isAppQuitting) return;
            _ = CleanupAsync();
        }

        #endregion

        #region Public Methods

        /// <summary>마이크 버튼 클릭 시 호출. 스트리밍을 시작하거나 중지한다.</summary>
        public async void OnButtonPressed()
        {
            try
            {
                // 환경 검증 (GPU 매칭/모델 설치 여부)
                if (!SettingData.IsMatchedGPU || string.IsNullOrEmpty(SettingData.ResultGPUName))
                {
                    _actionManager.ErrorCharacterAction(
                        string.IsNullOrEmpty(SettingData.ResultGPUName) ? 2100 : 2101, false);
                    return;
                }
                if (!SettingData.IsExistedWhisper || !SettingData.IsExistedVad)
                {
                    _actionManager.ErrorCharacterAction(
                        !SettingData.IsExistedWhisper && !SettingData.IsExistedVad ? 2000 :
                        (!SettingData.IsExistedWhisper ? 2001 : 2002), false);
                    return;
                }

                await _gate.WaitAsync();
                if (!_isRunning)
                    await SafeStartAsync();
                else
                    await SafeStopAsync();
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogError("마이크 스트림 토글 중 예외");
                if (SettingData.IsDebug) Debug.LogException(e);

                var msg = e.ToString();
                if (msg.IndexOf("onnx", StringComparison.OrdinalIgnoreCase) >= 0)
                    _actionManager.ErrorCharacterAction(2002, false);
                else if (msg.IndexOf("null", StringComparison.OrdinalIgnoreCase) >= 0)
                    _actionManager.ErrorCharacterAction(2001, false);
                else
                {
                    _actionManager.ErrorCharacterAction(2005, false);
                    SettingData.IsExistedVad = false;
                    SettingData.IsExistedWhisper = false;
                }
            }
            finally
            {
                if (_gate.CurrentCount == 0) _gate.Release();
            }
        }

        /// <summary>설정 변경 등으로 스트리밍을 재시작할 때 호출.</summary>
        public async void OnRestart()
        {
            try
            {
                await _gate.WaitAsync();
                await SafeStopAsync();
                await SafeStartAsync();
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogError("OnRestart 중 예외");
                if (SettingData.IsDebug) Debug.LogException(e);
                _actionManager.ErrorCharacterAction(2005, false);
                SettingData.IsExistedVad = false;
                SettingData.IsExistedWhisper = false;
            }
            finally
            {
                if (_gate.CurrentCount == 0) _gate.Release();
            }
        }

        /// <summary>응답 대기/TTS 재생 동안 마이크 입력을 완전히 무시한다.</summary>
        public void SuppressListening() => _pipeline?.Suppress();

        /// <summary>응답이 끝나 다시 듣기 시작한다.</summary>
        public void ResumeListening() => _pipeline?.Resume();

        #endregion

        #region Start / Stop

        private async Task SafeStartAsync()
        {
            if (_isStarting || _isRunning || _isDestroyed || _isAppQuitting) return;
            _isStarting = true;

            try
            {
                // 1) 모델 로드 (Whisper + 화자 인식 병렬)
                var whisperTask = whisper.InitModel();
                var verifierTask = speakerVerifier != null ? speakerVerifier.InitModel() : Task.CompletedTask;
                await Task.WhenAll(whisperTask, verifierTask);

                // 2) 파이프라인 구성 (VAD ONNX 로드는 백그라운드)
                _vadModel = await Task.Run(() => new SileroVadModelAdapter(SettingData.VadModelPath));

                var vad = new StreamingVad(_vadModel, new VadSettings
                {
                    SampleRate   = microphoneRecord.Frequency,
                    Threshold    = microphoneRecord.vadThresold,
                    MinSpeechMs  = microphoneRecord.minSpeechDurationMs,
                    MinSilenceMs = microphoneRecord.minSilenceDurationMs,
                });
                var verifierAdapter = new SpeakerVerifierAdapter(
                    speakerVerifier, microphoneRecord.useSpeakerVerification);
                var speakerGate = new SpeakerGate(
                    verifierAdapter, microphoneRecord.asvDecisionSeconds, microphoneRecord.Frequency);

                _pipeline = new VoicePipeline(vad, speakerGate, new VoicePipelineSettings
                {
                    SampleRate = microphoneRecord.Frequency,
                });

                _pipeline.SpeechActivityChanged += OnSpeechActivityChanged;
                _pipeline.UtteranceReady        += OnUtteranceReady;
                _pipeline.UtteranceRejected     += OnUtteranceRejected;

                _worker = new VoicePipelineWorker(_pipeline);
                microphoneRecord.OnAudioChunk += OnAudioChunk;

                // 3) 마이크 시작
                await microphoneRecord.StartRecordAsync();

                _whisperManager.isRecording = true;
                _isRunning = true;
                if (SettingData.IsDebug) Debug.Log("🎤 스트림 시작 완료");

                SetMicButtonUI(recording: true);
            }
            catch
            {
                // 부분 초기화 정리 후 재던짐 (OnButtonPressed에서 에러 코드 처리)
                DisposePipeline();
                throw;
            }
            finally
            {
                _isStarting = false;
            }
        }

        private async Task SafeStopAsync()
        {
            if (_isAppQuitting) return;
            if (_isStopping || !_isRunning) return;
            _isStopping = true;

            try
            {
                _isRunning = false;

                if (microphoneRecord != null)
                {
                    microphoneRecord.OnAudioChunk -= OnAudioChunk;
                    try
                    {
                        if (microphoneRecord.isRecording)
                            microphoneRecord.StopRecord();
                    }
                    catch (Exception e) { if (SettingData.IsDebug) Debug.LogException(e); }
                }

                DisposePipeline();

                if (_whisperManager != null) _whisperManager.isRecording = false;
                if (SettingData.IsDebug) Debug.Log("🛑 스트림 중지 완료");

                SetMicButtonUI(recording: false);
                whisper?.ResetVadDetectUI();

                // 모델 언로드 (VRAM 해제)
                if (whisper != null)
                {
                    if (SettingData.IsDebug) Debug.Log("Whisper 모델 언로드 시작");
                    await whisper.UnloadModel();
                }
                if (speakerVerifier != null)
                {
                    if (SettingData.IsDebug) Debug.Log("SpeakerVerifier 모델 언로드 시작");
                    speakerVerifier.UnloadModel();
                }
            }
            finally
            {
                _isStopping = false;
            }
        }

        private async Task CleanupAsync()
        {
            try
            {
                await _gate.WaitAsync();
                await SafeStopAsync();
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogException(e);
            }
            finally
            {
                if (_gate.CurrentCount == 0) _gate.Release();
            }
        }

        private void DisposePipeline()
        {
            if (_pipeline != null)
            {
                _pipeline.SpeechActivityChanged -= OnSpeechActivityChanged;
                _pipeline.UtteranceReady        -= OnUtteranceReady;
                _pipeline.UtteranceRejected     -= OnUtteranceRejected;
                _pipeline = null;
            }

            _worker?.Dispose();
            _worker = null;
            _vadModel?.Dispose();
            _vadModel = null;
        }

        #endregion

        #region Pipeline Event Handlers

        // 메인 스레드 (MicrophoneRecord.Update)
        private void OnAudioChunk(float[] chunk) => _worker?.Enqueue(chunk);

        // 워커 스레드 → 메인 스레드 디스패치
        private void OnSpeechActivityChanged(bool active)
        {
            _dispatcher.Execute(() =>
            {
                if (_isDestroyed || microphoneRecord == null) return;
                if (microphoneRecord.vadIndicatorImage != null && microphoneRecord.VadImages.Count >= 2)
                    microphoneRecord.vadIndicatorImage.sprite =
                        active ? microphoneRecord.VadImages[1] : microphoneRecord.VadImages[0];
            });
        }

        // 워커 스레드
        private void OnUtteranceRejected(float score)
        {
            if (SettingData.IsDebug)
                _dispatcher.Execute(() => Debug.Log($"<color=gray>⛔ [ASV] 타인 차단 (score={score:F3})</color>"));
        }

        // 워커 스레드 → 메인 스레드에서 전사 시작
        private void OnUtteranceReady(float[] audio)
        {
            _dispatcher.Execute(() => { _ = TranscribeAsync(audio); });
        }

        private async Task TranscribeAsync(float[] audio)
        {
            if (_isDestroyed || _isAppQuitting || !_isRunning) return;

            try
            {
                var res = await whisper.GetTextAsync(audio, microphoneRecord.Frequency, 1);
                if (res == null || _isDestroyed || !_isRunning) return;

                if (SettingData.IsDebug) Debug.Log($"[Whisper] 발화 전사: {res.Result}");

                string clean = TranscriptFilter.Clean(res.Result);
                if (clean == null)
                {
                    if (SettingData.IsDebug) Debug.LogWarning($"[Whisper] 필터로 걸러짐: {res.Result}");
                    return;
                }

                // 앞선 발화가 이미 응답을 시작했다면 이 발화는 버린다
                if (_pipeline == null || _pipeline.State == PipelineState.Suppressed) return;

                string textToSend = clean;

                // 호출 웨이크업 기능 (IsCallNow)
                if (SettingData.IsCallNow)
                {
                    string callName = string.IsNullOrEmpty(SettingData.CallName) ? "루시아" : SettingData.CallName;
                    if (!clean.Contains(callName))
                    {
                        if (SettingData.IsDebug) Debug.Log($"[WakeUp] 호출명 '{callName}' 미포함, 무시: {clean}");
                        return;
                    }
                    if (SettingData.IsDebug) Debug.Log($"[WakeUp] 호출명 '{callName}' 감지됨!");

                    textToSend = clean.Replace(callName, "").Trim();
                    if (textToSend.Length == 0) return;
                }

                // 응답 대기/재생 동안 완전 무시 — 전송 직전에 억제
                SuppressListening();
                _inputHandler?.ProcessInput(textToSend);
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogException(e);
            }
        }

        #endregion

        #region UI

        private void SetMicButtonUI(bool recording)
        {
            if (_isDestroyed || microphoneRecord == null || microphoneRecord.vadButton == null) return;

            try
            {
                int idx = recording ? 1 : 0;
                microphoneRecord.vadButton.image.sprite = microphoneRecord.VadImages[idx];

                SpriteState spriteState = microphoneRecord.vadButton.spriteState;
                spriteState.highlightedSprite = microphoneRecord.VadFocusImages[idx];
                spriteState.pressedSprite = microphoneRecord.VadClickImages[idx];
                microphoneRecord.vadButton.spriteState = spriteState;

                if (!recording && microphoneRecord.vadIndicatorImage != null &&
                    microphoneRecord.VadImages.Count >= 3)
                    microphoneRecord.vadIndicatorImage.sprite = microphoneRecord.VadImages[2];
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogWarning($"마이크 버튼 UI 갱신 실패: {e.Message}");
            }
        }

        #endregion
    }
}
```

- [ ] **Step 2: 컴파일 검증**

Expected: 여전히 실패 가능 — `WhisperStream.cs`/`WhisperManager.cs`의 `AudioChunk`/`OnChunkReady` 참조가 남아 있다. Task 12에서 해소.

---

### Task 12: 호출부 교체 + 데드코드 삭제

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/InputHandler.cs:151,231`
- Modify: `Assets/Scripts/ProjectLucia/GUI/PanelManager.cs:145-146`
- Modify: `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperManager.cs` (useVad/stepSec/keepSec/lengthSec/updatePrompt/dropOldBuffer 필드, CreateStream 2개 삭제)
- Delete: `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperStream.cs` (+ .meta)
- Delete: `Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroVadDetector.cs` (+ .meta)
- Delete: `Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroSpeechSegment.cs` (+ .meta)

사전 확인 완료: 삭제 대상 3파일의 외부 참조는 MicrophoneRecord(Task 10에서 제거됨), StreamingSampleMic(Task 11에서 제거됨), WhisperManager(이 태스크에서 제거)뿐이다.

- [ ] **Step 1: InputHandler 수정 (2곳)**

`Assets/Scripts/ProjectLucia/GUI/InputHandler.cs:151`:
```csharp
// 변경 전
                    _whisperManager.useVad = false;
                    ProcessInput(chatInput.text);
// 변경 후
                    GameManager.Instance.StreamingSampleMic?.SuppressListening();
                    ProcessInput(chatInput.text);
```

`Assets/Scripts/ProjectLucia/GUI/InputHandler.cs:231`:
```csharp
// 변경 전
                    _whisperManager.useVad = false; // 음성 인식 일시 중지
                    ProcessInput(inputValue);       // 채팅 메시지 전송
// 변경 후
                    GameManager.Instance.StreamingSampleMic?.SuppressListening(); // 음성 인식 일시 중지
                    ProcessInput(inputValue);       // 채팅 메시지 전송
```
파일 상단에 `using ProjectLucia.ThirdParty.Whisper;`가 없다면 추가 (GameManager.StreamingSampleMic 타입 접근에 필요할 수 있음 — 이미 GameManager를 쓰고 있으므로 대부분 불필요).
`_whisperManager` 필드가 InputHandler에서 이 두 곳 외에 안 쓰이면 필드와 대입도 삭제한다 (grep으로 확인).

- [ ] **Step 2: PanelManager 수정**

`Assets/Scripts/ProjectLucia/GUI/PanelManager.cs:145-146`:
```csharp
// 변경 전
            if (isTalk && _whisperManager != null)
                _whisperManager.useVad = true;
// 변경 후
            if (isTalk)
                GameManager.Instance.StreamingSampleMic?.ResumeListening();
```
`_whisperManager` 필드가 PanelManager에서 다른 곳에 안 쓰이면 필드와 대입도 삭제 (grep으로 확인).

- [ ] **Step 3: WhisperManager에서 스트림 관련 코드 삭제**

`Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperManager.cs`에서 삭제:
- 필드: `stepSec`(73행 부근), `keepSec`(76), `lengthSec`(79), `updatePrompt`(82), `dropOldBuffer`(85), `useVad`(113-114)와 각 필드의 `[Tooltip]`/`[Header("Streaming settings")]` 어트리뷰트
- 메서드: `CreateStream(int frequency, int channels)` (386-400행), `CreateStream(MicrophoneRecord microphone)` (402-423행)

- [ ] **Step 4: 데드 파일 삭제**

```powershell
git rm "Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperStream.cs" "Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperStream.cs.meta"
git rm "Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroVadDetector.cs" "Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroVadDetector.cs.meta"
git rm "Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroSpeechSegment.cs" "Assets/Scripts/ProjectLucia/ThirdParty/VAD/SileroSpeechSegment.cs.meta"
```

- [ ] **Step 5: 잔여 참조 확인**

```powershell
# 결과가 없어야 한다 (문서/주석 제외)
Select-String -Path "Assets\Scripts\**\*.cs" -Pattern "useVad|WhisperStream|SileroVadDetector|SileroSpeechSegment|AudioChunk|OnChunkReady|OnRecordStop|OnVadChanged"
```
Expected: 매치 없음 (또는 주석뿐). 매치가 나오면 해당 참조를 제거.

- [ ] **Step 6: 컴파일 검증**

공통 명령어의 컴파일 검증. Expected: `$LASTEXITCODE` = 0. 실패 시 로그의 error CS를 모두 해결할 것.

- [ ] **Step 7: 전체 EditMode 테스트 실행**

Expected: `$LASTEXITCODE` = 0, 전체 통과 (스모크 1 + RollingBuffer 4 + TranscriptFilter 12케이스 + StreamingVad 7 + SpeakerGate 7 + AudioResampler 6 + VoicePipeline 10).

- [ ] **Step 8: Task 10~12 일괄 커밋**

```powershell
git add Assets/Scripts
git commit -m "음성 파이프라인: MicrophoneRecord/StreamingSampleMic 재작성, useVad 플래그 및 WhisperStream 제거"
```

---

### Task 13: 최종 검증

- [ ] **Step 1: 전체 컴파일 + 전체 테스트 재실행**

공통 명령어 둘 다 실행. Expected: 둘 다 `$LASTEXITCODE` = 0.

- [ ] **Step 2: 스펙 대비 커버리지 확인**

스펙(`docs/superpowers/specs/2026-07-09-voice-pipeline-redesign-design.md`)의 §3 각 항목이 구현되었는지 코드에서 확인:
- 상태 머신 + Suppress/Resume (§3.1) → `VoicePipeline`, `StreamingSampleMic.SuppressListening/ResumeListening`
- 스트리밍 VAD + 프리롤 + 백그라운드 추론 (§3.2) → `StreamingVad`, `VoicePipelineWorker`
- ASV 리샘플링 + 1.5초 판정 + 점수 로그 (§3.3) → `SpeakerVerifierORT`, `SpeakerGate`, `SpeakerScored`/`UtteranceRejected` 로그
- 단발 전사 + 30초 상한 + 고정 프롬프트 + 텍스트 필터 (§3.4) → `TranscribeAsync`, `MaxUtteranceSeconds`, `TranscriptFilter`
- 씬 무수정 (§3.5) → `git status`에 .unity 변경이 이 작업으로 추가되지 않았는지 확인 (작업 시작 전부터 있던 씬 변경은 무관)

- [ ] **Step 3: 실기 체크리스트를 사용자에게 안내**

자동화 불가능한 검증 — 사용자가 Unity 에디터/빌드에서 직접 확인해야 한다:
1. 마이크 버튼 시작 → 일반 발화 → 인식 → 서버 전송 → 루시아 응답
2. 응답 대기 + TTS 재생 중 말해도 완전 무시되는지 (환청 재발 없음)
3. 타인 목소리(또는 다른 톤) 차단, 디버그 로그에 ASV 점수 출력
4. 참조 음성(Positive) 없는 상태에서 ASV 스킵 동작
5. 60초 이상 연속 사용 (마이크 링버퍼 랩어라운드)
6. 마이크 시작/중지/재시작 반복, 설정 변경 시 OnRestart
7. 앱 종료 시 정상 종료 (스레드/모델 정리)

- [ ] **Step 4: 이상 없으면 완료 보고**

superpowers:verification-before-completion 스킬 기준으로 증거(테스트 결과, 컴파일 로그)와 함께 보고.

---

## 셀프 리뷰 결과 (작성 시 수행)

- **스펙 커버리지:** §3.1→Task 7/11/12, §3.2→Task 4/9, §3.3→Task 5/8, §3.4→Task 3/7/11, §3.5→Task 10/11 (씬 무수정, 클래스명 유지), §3.6→Task 9, §3.7→Task 9(청크 예외)/11(에러 코드), §4→Task 1~7(테스트)/13(실기) — 누락 없음.
- **타입 일관성:** `IVadModel.WindowSize/Predict/Reset`, `ISpeakerVerifier.IsEnabled/MinSamples/Verify`, `SpeakerDecision`, `VoicePipeline` 이벤트 4종, `MicrophoneRecord.OnAudioChunk`/`asvDecisionSeconds`/`useSpeakerVerification`, `StreamingSampleMic.SuppressListening/ResumeListening` — 태스크 간 시그니처 일치 확인.
- **알려진 동작 변경 (사용자 고지 필요):** ① echo(녹음 전체 재생) 기능 제거 ② 실시간 중간 자막 이벤트 제거(기존에도 미사용) ③ `minAsvDuration`(1초) → `asvDecisionSeconds`(1.5초)로 대체 ④ 씬에 직렬화된 구필드 값(vadUpdateRateSec 등)은 무시됨.
