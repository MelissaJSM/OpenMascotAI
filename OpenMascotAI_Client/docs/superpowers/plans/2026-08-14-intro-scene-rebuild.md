# 인트로 씬 전면 재구축 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) 구문으로 추적한다.

**Goal:** 영상 기반 인트로를 UiTheme 다크 토큰 기반 미니멀 UI(A안)로 교체하고, 체크 시스템을 역할 분리(IntroFlowController/IntroView/IntroFlowModel/FileDownloadService)로 재작성한다. 정상 경로 1~2초 내 MainScene 진입, 서버 실패 시 멈춤+재시도/계속, VAD 없음/손상 시 자동 다운로드.

**Architecture:** ① 순수 로직(단계 전이·문구·다운로드 수학)을 asmdef로 분리해 TDD → ② 다운로드 코어를 `AudioModelDownloader`에서 추출해 공용화 → ③ 새 MonoBehaviour 2종(오케스트레이터/뷰) 작성 → ④ 에디터 1회 베이크로 IntroScene 재구축("에디터 씬 = 실제 앱") → ⑤ 구식 삭제(영상·구 컨트롤러·중복 헬스체크). 버튼 onClick 배선은 코드(IntroFlowController.Awake) — 퍼시스턴트 리스너 베이크 금지(5차 공사 원칙).

**Tech Stack:** Unity 6000.3.5f2 (배치 모드), C#, TMP, PowerShell. 스펙: `docs/superpowers/specs/2026-08-14-intro-scene-rebuild-design.md`

---

## 공통 사항 (모든 태스크 적용)

- **git**: 홈 디렉터리가 리포 루트다. `git add`는 반드시 cwd(`C:\Users\USERNAME\Documents\GitHub\ProjectLucia`) 기준 **상대 경로**만. `git add .`/`-A`/`commit -a` 절대 금지. `git commit`은 타임아웃 300초 이상, 타임아웃 나면 `git log -1`로 성공 여부 먼저 확인. 커밋 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- **Unity 배치 실행** (PowerShell): Unity.exe는 비대기이므로 반드시 `Start-Process -Wait`. 실행 전 Unity 에디터가 열려 있으면 안 된다(프로젝트 잠금).
  ```powershell
  $unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
  $proj  = "C:\Users\USERNAME\Documents\GitHub\ProjectLucia"
  Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-executeMethod','<메서드>','-logFile','<로그경로>') -Wait -NoNewWindow
  ```
- **EditMode 테스트 배치**: 낡은 결과 XML을 먼저 삭제하고 실행, XML 타임스탬프 확인 후 신뢰.
  ```powershell
  $out = "$env:TEMP\lucia_editmode_results.xml"
  if (Test-Path $out) { Remove-Item $out }
  Start-Process -FilePath $unity -ArgumentList @('-batchmode','-projectPath',$proj,'-runTests','-testPlatform','EditMode','-testResults',$out,'-logFile',"$env:TEMP\lucia_test.log") -Wait -NoNewWindow
  ```
  **기준선: 클라 EditMode 173건 통과** (2026-08-13 ASR 전환 시점 — Task 1 Step 0에서 실측 재확인). 서드파티 `OrtUnityEnvTest` 1건 실패는 기존 이슈로 무시.
- **컴파일만 확인**할 때: `-batchmode -quit -logFile` 실행 후 로그에서 `error CS` 검색 — 0건이어야 한다.
- 문구·색·치수는 승인된 목업( A안 + 상태 4종)이 단일 출처다. 문구를 임의로 바꾸지 말 것.

## 파일 구조

```
Assets/Scripts/ProjectLucia/Intro/            ← 신설 (Assembly-CSharp 소속)
  IntroFlowController.cs                       오케스트레이터 MonoBehaviour
  IntroView.cs                                 UI 표현 MonoBehaviour
  Model/                                       ← 하위 폴더만 asmdef로 순수 분리
    ProjectLucia.Intro.asmdef
    IntroFlowModel.cs                          단계·전이·문구·버튼 구성 (순수)
    DownloadMath.cs                            URL 폴백·백오프·남은시간·메타 문자열 (순수)
Assets/Scripts/ProjectLucia/Server/
  FileDownloadService.cs                       ← 신설: 다운로드 코어 (AudioModelDownloader에서 추출)
  AudioModelDownloader.cs                      ← 수정: 코어 호출 얇은 UI 래퍼로
  MySQLManager.cs                              ← 수정: CheckServerHealth 삭제
Assets/Scripts/ProjectLucia/Status/
  SettingData.cs                               ← 수정: IsIntroSql 삭제
Assets/Scripts/ProjectLucia/Editor/
  IntroSceneBaker.cs                           ← 신설: 에디터 1회 베이크 (self-check 포함)
Assets/Tests/EditMode/Intro/
  ProjectLucia.Intro.Tests.asmdef
  IntroFlowModelTests.cs
  DownloadMathTests.cs
삭제: Assets/Scripts/Intro/ (구 IntroController), Assets/Videos/intro_*.webm (3개)
```

---

### Task 1: 순수 로직 어셈블리 + IntroFlowModel (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Intro/Model/ProjectLucia.Intro.asmdef`
- Create: `Assets/Scripts/ProjectLucia/Intro/Model/IntroFlowModel.cs`
- Create: `Assets/Tests/EditMode/Intro/ProjectLucia.Intro.Tests.asmdef`
- Create: `Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs`

- [x] **Step 0: 기준선 실측** — 위의 EditMode 배치 명령으로 전체 테스트 실행, XML에서 `total`/`passed` 값을 기록한다 (기대: 173 통과). 이 숫자가 이후 회귀 판단 기준.

- [x] **Step 1: asmdef 2개 생성**

`Assets/Scripts/ProjectLucia/Intro/Model/ProjectLucia.Intro.asmdef`:
```json
{
    "name": "ProjectLucia.Intro",
    "rootNamespace": "ProjectLucia.Intro",
    "references": [],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

`Assets/Tests/EditMode/Intro/ProjectLucia.Intro.Tests.asmdef`:
```json
{
    "name": "ProjectLucia.Intro.Tests",
    "rootNamespace": "ProjectLucia.Intro.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Intro"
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

- [x] **Step 2: 실패하는 테스트 작성** — `Assets/Tests/EditMode/Intro/IntroFlowModelTests.cs`

```csharp
using NUnit.Framework;
using ProjectLucia.Intro;

namespace ProjectLucia.Intro.Tests
{
    public class IntroFlowModelTests
    {
        // ── 단계 전이 ──
        [Test] public void Next_설정로드_다음은_서버헬스()
            => Assert.AreEqual(IntroStep.ServerHealth, IntroFlowModel.Next(IntroStep.LoadSettings));

        [Test] public void Next_서버헬스_다음은_VAD확보()
            => Assert.AreEqual(IntroStep.VadEnsure, IntroFlowModel.Next(IntroStep.ServerHealth));

        [Test] public void Next_VAD확보_다음은_완료()
            => Assert.AreEqual(IntroStep.Done, IntroFlowModel.Next(IntroStep.VadEnsure));

        // ── 상태 문구 (승인 목업 단일 출처) ──
        [Test] public void StatusText_설정로드()
            => Assert.AreEqual("사용자 설정을 불러오고 있습니다…", IntroFlowModel.StatusText(IntroStep.LoadSettings));

        [Test] public void StatusText_서버헬스()
            => Assert.AreEqual("서버 상태를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.ServerHealth));

        [Test] public void StatusText_VAD확보()
            => Assert.AreEqual("음성 인식에 필요한 파일을 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.VadEnsure));

        [Test] public void StatusText_완료()
            => Assert.AreEqual("시작합니다…", IntroFlowModel.StatusText(IntroStep.Done));

        // ── 실패 종류 매핑 ──
        [Test] public void FailureFor_서버헬스_실패는_Server()
            => Assert.AreEqual(IntroFailure.Server, IntroFlowModel.FailureFor(IntroStep.ServerHealth));

        [Test] public void FailureFor_VAD확보_실패는_Download()
            => Assert.AreEqual(IntroFailure.Download, IntroFlowModel.FailureFor(IntroStep.VadEnsure));

        // ── 실패 문구·버튼 (승인 목업 단일 출처) ──
        [Test] public void FailureText_서버()
            => Assert.AreEqual("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Server));

        [Test] public void FailureText_다운로드()
            => Assert.AreEqual("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Download));

        [Test] public void ContinueLabel_서버는_그래도시작()
            => Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.Server));

        [Test] public void ContinueLabel_다운로드는_음성꺼짐_경고포함()
            => Assert.AreEqual("그래도 시작 (음성 인식 꺼짐)", IntroFlowModel.ContinueLabel(IntroFailure.Download));

        // ── 헬스 URL 조립 (구 IntroHealthCheck·CheckServerHealth와 동일 규칙) ──
        [Test] public void HealthUrl_IP와_포트로_조립()
            => Assert.AreEqual("http://127.0.0.1:8000/health", IntroFlowModel.HealthUrl("127.0.0.1", "8000"));

        // ── VAD 경로 조립 (구 MicrophoneRecord.IsExistedVadFind와 동일 규칙) ──
        [Test] public void VadModelPath_streamingAssets_Vad_파일명()
            => Assert.AreEqual(System.IO.Path.Combine("SA", "Vad", "silero_vad.onnx"),
                IntroFlowModel.VadModelPath("SA", "silero_vad.onnx"));
    }
}
```

- [x] **Step 3: 실패 확인** — EditMode 배치 실행. 기대: `ProjectLucia.Intro` 어셈블리가 없어 **컴파일 에러**로 실패 (`error CS` 로그 확인). asmdef만 먼저 넣었으므로 `IntroFlowModel` 미정의 에러가 정상.

- [x] **Step 4: 구현** — `Assets/Scripts/ProjectLucia/Intro/Model/IntroFlowModel.cs`

```csharp
using System.IO;

namespace ProjectLucia.Intro
{
    /// <summary>인트로 체크 단계. 순서: LoadSettings → ServerHealth → VadEnsure → Done.</summary>
    public enum IntroStep { LoadSettings, ServerHealth, VadEnsure, Done }

    /// <summary>멈춤을 유발하는 실패 종류. LoadSettings는 실패 경로가 없다(PlayerPrefs 동기 로드).</summary>
    public enum IntroFailure { None, Server, Download }

    /// <summary>인트로 흐름의 순수 로직 — 전이·문구·버튼 구성·경로/URL 조립.
    /// 문구는 승인된 목업이 단일 출처다(임의 수정 금지).</summary>
    public static class IntroFlowModel
    {
        public static IntroStep Next(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => IntroStep.ServerHealth,
            IntroStep.ServerHealth => IntroStep.VadEnsure,
            _                      => IntroStep.Done,
        };

        public static string StatusText(IntroStep step) => step switch
        {
            IntroStep.LoadSettings => "사용자 설정을 불러오고 있습니다…",
            IntroStep.ServerHealth => "서버 상태를 확인하고 있습니다…",
            IntroStep.VadEnsure    => "음성 인식에 필요한 파일을 확인하고 있습니다…",
            _                      => "시작합니다…",
        };

        public static IntroFailure FailureFor(IntroStep step) => step switch
        {
            IntroStep.ServerHealth => IntroFailure.Server,
            IntroStep.VadEnsure    => IntroFailure.Download,
            _                      => IntroFailure.None,
        };

        public static string FailureText(IntroFailure failure) => failure switch
        {
            IntroFailure.Server   => "서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
            IntroFailure.Download => "VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
            _                     => "",
        };

        public static string ContinueLabel(IntroFailure failure) =>
            failure == IntroFailure.Download ? "그래도 시작 (음성 인식 꺼짐)" : "그래도 시작";

        /// <summary>구 IntroHealthCheck/MySQLManager.CheckServerHealth와 동일 규칙의 /health URL.</summary>
        public static string HealthUrl(string ip, string port) => $"http://{ip}:{port}/health";

        /// <summary>구 MicrophoneRecord.IsExistedVadFind와 동일 규칙의 VAD 모델 전체 경로.</summary>
        public static string VadModelPath(string streamingAssetsPath, string fileName) =>
            Path.Combine(streamingAssetsPath, "Vad", fileName);
    }
}
```

- [x] **Step 5: 통과 확인** — EditMode 배치 실행. 기대: 기준선 + 16건 전부 통과.

- [x] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Intro Assets/Tests/EditMode/Intro
git commit -m "feat(client): 인트로 순수 로직 IntroFlowModel + asmdef 신설 (TDD 16건)"
```
(메타 파일 누락 주의 — Unity 배치 실행이 생성한 `.meta`들을 폴더째 add하면 함께 들어간다.)

---

### Task 2: DownloadMath 순수 함수 (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Intro/Model/DownloadMath.cs`
- Create: `Assets/Tests/EditMode/Intro/DownloadMathTests.cs`

- [x] **Step 1: 실패하는 테스트 작성** — `Assets/Tests/EditMode/Intro/DownloadMathTests.cs`

```csharp
using NUnit.Framework;
using ProjectLucia.Intro;

namespace ProjectLucia.Intro.Tests
{
    public class DownloadMathTests
    {
        // ── URL 폴백 (구 ResolveFinalUrl의 ?download=1 규칙) ──
        [Test] public void FallbackUrl_쿼리없으면_물음표로_붙인다()
            => Assert.AreEqual("http://a/f?download=1", DownloadMath.FallbackUrl("http://a/f"));

        [Test] public void FallbackUrl_쿼리있으면_앰퍼샌드로_붙인다()
            => Assert.AreEqual("http://a/f?x=1&download=1", DownloadMath.FallbackUrl("http://a/f?x=1"));

        // ── 5xx 재시도 판정 (구 DownloadRoutine의 재시도 규칙: 5xx만, 최대 2회) ──
        [Test] public void ShouldRetry_500번대_첫두번은_참()
        {
            Assert.IsTrue(DownloadMath.ShouldRetry(503, 0));
            Assert.IsTrue(DownloadMath.ShouldRetry(500, 1));
        }

        [Test] public void ShouldRetry_한계도달_거짓() => Assert.IsFalse(DownloadMath.ShouldRetry(503, 2));
        [Test] public void ShouldRetry_404는_거짓() => Assert.IsFalse(DownloadMath.ShouldRetry(404, 0));

        [Test] public void BackoffSeconds_지수백오프_1초_2초()
        {
            Assert.AreEqual(1f, DownloadMath.BackoffSeconds(0));
            Assert.AreEqual(2f, DownloadMath.BackoffSeconds(1));
        }

        // ── SHA1 판정 (대소문자 무시, 빈 값은 불일치) ──
        [Test] public void Sha1Matches_대소문자_무시() => Assert.IsTrue(DownloadMath.Sha1Matches("ABC1", "abc1"));
        [Test] public void Sha1Matches_불일치() => Assert.IsFalse(DownloadMath.Sha1Matches("abc1", "abc2"));
        [Test] public void Sha1Matches_실제값이_비면_거짓() => Assert.IsFalse(DownloadMath.Sha1Matches(null, "abc1"));

        // ── 남은 시간 추정 (구 DownloadRoutine 규칙: elapsed/progress - elapsed) ──
        [Test] public void EstimateRemaining_절반진행_경과와_동일()
            => Assert.AreEqual(10f, DownloadMath.EstimateRemainingSeconds(0.5f, 10f), 0.001f);

        [Test] public void EstimateRemaining_진행0은_0()
            => Assert.AreEqual(0f, DownloadMath.EstimateRemainingSeconds(0f, 10f), 0.001f);

        [Test] public void EstimateRemaining_음수반환_없음()
            => Assert.GreaterOrEqual(DownloadMath.EstimateRemainingSeconds(0.99f, 0.1f), 0f);

        // ── 진행 메타 문자열 (승인 목업: "47% · 8초 남음") ──
        [Test] public void ProgressMeta_형식()
            => Assert.AreEqual("47% · 8초 남음", DownloadMath.ProgressMeta(0.47f, 8.2f));
    }
}
```

- [x] **Step 2: 실패 확인** — EditMode 배치 실행. 기대: `DownloadMath` 미정의 컴파일 에러.

- [x] **Step 3: 구현** — `Assets/Scripts/ProjectLucia/Intro/Model/DownloadMath.cs`

```csharp
using System;

namespace ProjectLucia.Intro
{
    /// <summary>다운로드 표시·재시도의 순수 계산 — 구 AudioModelDownloader에 흩어져 있던 규칙을 추출.</summary>
    public static class DownloadMath
    {
        /// <summary>리다이렉트 미해석 시 최종 URL 폴백 (구 ResolveFinalUrl 규칙).</summary>
        public static string FallbackUrl(string url) =>
            url.Contains("?") ? url + "&download=1" : url + "?download=1";

        /// <summary>5xx만, 최대 2회 재시도 (구 DownloadRoutine 규칙).</summary>
        public static bool ShouldRetry(long responseCode, int attempt) =>
            attempt < 2 && responseCode >= 500 && responseCode < 600;

        /// <summary>재시도 대기: 1초, 2초 지수 백오프.</summary>
        public static float BackoffSeconds(int attempt) => (float)Math.Pow(2, attempt);

        /// <summary>SHA1 일치 판정 — 대소문자 무시, 실제값이 비면 불일치.</summary>
        public static bool Sha1Matches(string actual, string expected) =>
            !string.IsNullOrEmpty(actual) &&
            string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

        /// <summary>남은 시간 추정 (초). 진행 0이면 0.</summary>
        public static float EstimateRemainingSeconds(float progress01, float elapsedSec)
        {
            if (progress01 <= 0f) return 0f;
            float total = elapsedSec / progress01;
            return Math.Max(0f, total - elapsedSec);
        }

        /// <summary>진행 메타 문자열 — 승인 목업 형식 "47% · 8초 남음".</summary>
        public static string ProgressMeta(float progress01, float remainingSec) =>
            $"{Math.Round(progress01 * 100)}% · {Math.Round(remainingSec)}초 남음";
    }
}
```

주의: `Math.Round`는 은행가 반올림이다 — `ProgressMeta` 테스트 값(0.47→47, 8.2→8)은 이와 무관하게 통과하지만, 표시용이므로 정확한 반올림 방식은 중요하지 않다.

- [x] **Step 4: 통과 확인** — EditMode 배치 실행. 기대: 기준선 + 16 + 13 = 전부 통과.

- [x] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Intro Assets/Tests/EditMode/Intro
git commit -m "feat(client): DownloadMath 순수 함수 추출 (TDD 13건)"
```

---

### Task 3: FileDownloadService 추출 + AudioModelDownloader 얇은 래퍼화

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Server/FileDownloadService.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/AudioModelDownloader.cs` (DownloadRoutine 185-384행, ResolveFinalUrl/RedirectProbe/ProbeAndLogErrorBody 390-447행, SafeComputeSHA1/SafeDeleteFile 488-517행 → 전부 코어로 이동)

배경: 다운로드 코어(리다이렉트 해석 → 다운로드 → 5xx 재시도 → SHA1 검증)를 UI 없는 정적 서비스로 추출한다. `AudioModelDownloader.SafeComputeSHA1/SafeDeleteFile`의 외부 호출자는 0건(grep 확인됨) — 원본에서 삭제해도 안전. 순수 판정은 Task 2의 `DownloadMath`를 사용한다.

- [x] **Step 1: FileDownloadService 작성** — `Assets/Scripts/ProjectLucia/Server/FileDownloadService.cs`

```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ProjectLucia.Intro;
using ProjectLucia.Status;
using UnityEngine;
using UnityEngine.Networking;

namespace ProjectLucia.Server
{
    /// <summary>코루틴 기반 파일 다운로드 코어 — 구 AudioModelDownloader에서 추출한 공용 서비스.
    /// UI를 모른다. 호스트 MonoBehaviour가 StartCoroutine으로 실행하고,
    /// 진행은 콜백으로, 결과는 Handle로 받는다. 인트로 자동 다운로드와
    /// 메인 씬 수동 다운로드(AudioModelDownloader)가 공유한다.</summary>
    public static class FileDownloadService
    {
        public enum Phase { Preparing, Downloading, Verifying }

        /// <summary>진행 중 요청 노출(취소용)과 최종 결과를 담는 핸들.</summary>
        public sealed class Handle
        {
            public UnityWebRequest ActiveRequest;
            public bool Done;
            public bool Success;
            public string Error;
        }

        /// <summary>url을 fullPath로 내려받고 SHA1을 검증한다. 실패 시 파일은 삭제된다.
        /// onProgress: (진행률 0~1, 경과 초). 5xx는 백오프로 최대 2회 재시도.</summary>
        public static IEnumerator Download(
            string url, string fullPath, string expectedSha1,
            Action<Phase> onPhase, Action<float, float> onProgress, Handle handle)
        {
            onPhase?.Invoke(Phase.Preparing);
            EnsureDirectory(Path.GetDirectoryName(fullPath));

            string finalUrl = null;
            yield return ResolveFinalUrl(url, u => finalUrl = u);

            float startTime = Time.time;
            for (int attempt = 0; ; attempt++)
            {
                var request = UnityWebRequest.Get(finalUrl);
                request.downloadHandler = new DownloadHandlerFile(fullPath) { removeFileOnAbort = true };
                request.redirectLimit = 64;
                request.timeout = 0;
#pragma warning disable CS0618
                request.chunkedTransfer = false;
#pragma warning restore CS0618
                request.SetRequestHeader("Accept", "application/octet-stream");
                request.SetRequestHeader("Accept-Encoding", "identity");
                request.SetRequestHeader("User-Agent", "ProjectLucia/1.0");
                handle.ActiveRequest = request;

                onPhase?.Invoke(Phase.Downloading);
                var op = request.SendWebRequest();
                float lastUi = 0f;
                while (!op.isDone)
                {
                    if (Time.time - lastUi >= 0.1f)
                    {
                        onProgress?.Invoke(Mathf.Clamp01(request.downloadProgress), Time.time - startTime);
                        lastUi = Time.time;
                    }
                    yield return null;
                }

                long code = request.responseCode;
                bool netOk = request.result == UnityWebRequest.Result.Success;
                string netErr = request.error;
                handle.ActiveRequest = null;
                request.Dispose();

                if (netOk) break;

                if (DownloadMath.ShouldRetry(code, attempt))
                {
                    if (SettingData.IsDebug)
                        Debug.LogWarning($"[FileDownloadService] {code} 감지 → {DownloadMath.BackoffSeconds(attempt)}초 후 재시도");
                    yield return new WaitForSeconds(DownloadMath.BackoffSeconds(attempt));
                    continue;
                }

                SafeDeleteFile(fullPath);
                Finish(handle, false, $"다운로드 실패 (HTTP {code}, {netErr})");
                yield break;
            }

            if (!File.Exists(fullPath))
            {
                Finish(handle, false, "다운로드된 파일이 존재하지 않음");
                yield break;
            }

            onPhase?.Invoke(Phase.Verifying);
            yield return null; // SHA1 계산 전 프레임 양보 (구 코드와 동일)

            string actual = ComputeSha1(fullPath);
            if (DownloadMath.Sha1Matches(actual, expectedSha1))
            {
                onProgress?.Invoke(1f, Time.time - startTime);
                Finish(handle, true, null);
            }
            else
            {
                SafeDeleteFile(fullPath);
                Finish(handle, false, $"SHA1 불일치 (예상 {expectedSha1}, 실제 {actual})");
            }
        }

        static void Finish(Handle handle, bool success, string error)
        {
            handle.Success = success;
            handle.Error = error;
            handle.Done = true;
            if (SettingData.IsDebug)
            {
                if (success) Debug.Log("✅ 다운로드 & SHA1 검증 성공");
                else Debug.LogError($"[FileDownloadService] {error}");
            }
        }

        /// <summary>Range 프로브로 리다이렉트를 1회 해석, 실패 시 ?download=1 폴백 (구 ResolveFinalUrl 이관).</summary>
        static IEnumerator ResolveFinalUrl(string url, Action<string> onResolved)
        {
            string candidate = null;
            using (var req = UnityWebRequest.Get(url))
            {
                req.redirectLimit = 0;
                req.timeout = 30;
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Range", "bytes=0-0");
                req.SetRequestHeader("Accept", "application/octet-stream");
                req.SetRequestHeader("Accept-Encoding", "identity");
                req.SetRequestHeader("User-Agent", "ProjectLucia/1.0");
                yield return req.SendWebRequest();

                var headers = req.GetResponseHeaders();
                string location = null;
                if (headers != null) headers.TryGetValue("Location", out location);
                if (req.responseCode is >= 300 and < 400 && !string.IsNullOrEmpty(location))
                    candidate = location;
            }
            if (string.IsNullOrEmpty(candidate)) candidate = DownloadMath.FallbackUrl(url);
            if (SettingData.IsDebug) Debug.Log($"[FileDownloadService] finalUrl={candidate}");
            onResolved(candidate);
        }

        /// <summary>파일 SHA1 소문자 hex. 실패 시 null (구 SafeComputeSHA1 이관).</summary>
        public static string ComputeSha1(string path)
        {
            try
            {
                using var sha1 = SHA1.Create();
                using var stream = File.OpenRead(path);
                var hash = sha1.ComputeHash(stream);
                var sb = new StringBuilder();
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogError($"SHA1 계산 실패: {path}\n{e}");
                return null;
            }
        }

        /// <summary>예외 무시 파일 삭제 (구 SafeDeleteFile 이관).</summary>
        public static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                if (SettingData.IsDebug) Debug.LogWarning($"파일 삭제 실패: {path}\n{e}");
            }
        }

        public static void EnsureDirectory(string path)
        {
            if (!string.IsNullOrEmpty(path) && !Directory.Exists(path)) Directory.CreateDirectory(path);
        }
    }
}
```

(구 코드의 `ProbeAndLogErrorBody`(실패 본문 로깅)와 응답 헤더 전체 덤프는 디버그 편의 기능이었다 — 코어에는 넣지 않는다. 오류 메시지에 HTTP 코드·err가 남으므로 진단 가능. YAGNI.)

- [x] **Step 2: AudioModelDownloader를 코어 호출로 교체**

`AudioModelDownloader.cs`에서:
1. `DownloadRoutine`(185-384행), `RedirectProbeWithRange`(390-409행), `ResolveFinalUrl`(411-430행), `ProbeAndLogErrorBody`(432-447행), `SafeDeleteFile`(488-499행), `SafeComputeSHA1`(501-517행), `EnsureDirectory`(479-486행) **삭제**.
2. `DownloadVadSetRoutine`의 루프 본문을 코어 호출로 교체:

```csharp
        private IEnumerator DownloadVadSetRoutine(List<(string fileName, string url, string sha1)> files)
        {
            for (int i = 0; i < files.Count; i++)
            {
                var (fileName, url, sha1) = files[i];
                _currentVadFileName = fileName;
                string stepInfo = $"({i + 1}/{files.Count})";

                if (SettingData.IsDebug) Debug.Log($"[DownloadSet] Starting {i + 1}/{files.Count}: {fileName}");

                SafeActivate(_vadUI.StatusRoot, true);
                SafeSetUIButton(_vadUI, "중지");
                SafeSetProgress(_vadUI, 0f, $"0.0% {stepInfo}", "준비 중...");

                string fullPath = Path.Combine(Application.streamingAssetsPath, VadFolder, fileName);
                var handle = new FileDownloadService.Handle();

                yield return StartCoroutine(FileDownloadService.Download(
                    url, fullPath, sha1,
                    onPhase: phase =>
                    {
                        if (phase == FileDownloadService.Phase.Verifying)
                            SafeSetTime(_vadUI, "무결성 검사 중...");
                    },
                    onProgress: (progress, elapsed) =>
                    {
                        VadRequest = handle.ActiveRequest;
                        float remaining = Intro.DownloadMath.EstimateRemainingSeconds(progress, elapsed);
                        SafeSetProgress(_vadUI, progress, $"{progress * 100f:F1}% {stepInfo}", $"{remaining:F1}초 남음");
                    },
                    handle));

                VadRequest = null;
                SafeSetUIButton(_vadUI, "다운로드");

                if (!handle.Success)
                {
                    if (SettingData.IsDebug) Debug.LogError($"[DownloadSet] Failed at {fileName}: {handle.Error}");
                    SafeSetUIError(_vadUI, "실패", handle.Error != null && handle.Error.Contains("SHA1") ? "무결성 오류" : "오류 발생");
                    _vadCoroutine = null;
                    yield break;
                }

                SafeSetProgress(_vadUI, 1f, $"100% {stepInfo}", "완료 (검증됨)");
            }

            // All success
            _microphoneRecord?.CheckVadModel();
            if (vadDownloadScreen != null) vadDownloadScreen.SetActive(false);
            _vadCoroutine = null;
        }
```

3. `CancelVadDownload`/`CancelAndReset`의 `SafeDeleteFile` 호출을 `FileDownloadService.SafeDeleteFile`로 교체 (취소 동작은 유지: 요청 Abort → 코루틴 정지 → 파일 삭제 → UI 리셋). `CleanupAll`도 동일.
4. 이제 안 쓰는 using(`System.Security.Cryptography`, `System.Text`)을 제거.

- [x] **Step 3: 컴파일 확인** — `-batchmode -quit -logFile` 실행, 로그에서 `error CS` 0건.

- [x] **Step 4: 전체 EditMode 회귀** — 기준선 + 29건 전부 통과 (다운로더는 씬 결선 기반이라 기존 테스트 직접 커버는 없지만 컴파일·타 테스트 무결 확인).

- [x] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Server/FileDownloadService.cs Assets/Scripts/ProjectLucia/Server/FileDownloadService.cs.meta Assets/Scripts/ProjectLucia/Server/AudioModelDownloader.cs
git commit -m "refactor(client): 다운로드 코어를 FileDownloadService로 추출 — 인트로/메인 공유"
```

---

### Task 4: IntroView (UI 표현 MonoBehaviour)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Intro/IntroView.cs`

MonoBehaviour는 asmdef 폴더(`Model/`) 밖에 두어 Assembly-CSharp 소속으로 만든다 (TransparentApp 등 Assembly-CSharp 타입 참조 필요. 네임스페이스는 동일하게 `ProjectLucia.Intro` — C#은 어셈블리 간 네임스페이스 공유 가능).

- [x] **Step 1: IntroView 작성** — `Assets/Scripts/ProjectLucia/Intro/IntroView.cs`

```csharp
using System.Collections;
using ProjectLucia.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.Intro
{
    /// <summary>인트로 UI 표현 전담 — 로직 없음. 상태 텍스트·프로그레스 바(불확정↔확정)·
    /// 버튼 표시·페이드만 담당한다. 무엇을 언제 보여줄지는 IntroFlowController가 결정.</summary>
    public class IntroView : MonoBehaviour
    {
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private CanvasGroup rootGroup;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private RectTransform barTrack;
        [SerializeField] private RectTransform barFill;
        [SerializeField] private Image barFillImage;
        [SerializeField] private TMP_Text downloadLabel;   // 좌: "VAD 모델 내려받는 중"
        [SerializeField] private TMP_Text downloadMeta;    // 우: "47% · 8초 남음"
        [SerializeField] private GameObject buttonRow;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueButtonLabel;

        public Button RetryButton => retryButton;
        public Button ContinueButton => continueButton;

        private const float FadeDuration = 0.3f;
        private const float IndeterminateFillRatio = 0.4f;
        private const float IndeterminateCycleSec = 1.4f;

        private Coroutine _indeterminate;

        /// <summary>불확정 바 + 상태 문구. 버튼·다운로드 메타는 숨긴다.</summary>
        public void ShowLoading(string status)
        {
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            SetDownloadMetaVisible(false);
            buttonRow.SetActive(false);
            StartIndeterminate();
        }

        /// <summary>확정 바로 전환하고 다운로드 라벨 표시.</summary>
        public void ShowDownload(string label, string status)
        {
            StopIndeterminate();
            statusText.text = status;
            statusText.color = UiTheme.TextSecondary;
            barFillImage.color = UiTheme.Accent;
            downloadLabel.text = label;
            downloadMeta.text = "";
            SetDownloadMetaVisible(true);
            buttonRow.SetActive(false);
            SetFill(0f);
        }

        /// <summary>확정 바 진행률·메타 갱신 (0~1).</summary>
        public void SetDownloadProgress(float progress01, string meta)
        {
            SetFill(progress01);
            downloadMeta.text = meta;
        }

        /// <summary>실패 상태 — danger 바 + 에러 문구 + 버튼 행 표시.</summary>
        public void ShowFailure(string message, string continueLabel)
        {
            StopIndeterminate();
            SetFill(1f);
            var dim = UiTheme.Danger; dim.a = 0.55f;
            barFillImage.color = dim;
            statusText.text = message;
            statusText.color = UiTheme.Danger;
            SetDownloadMetaVisible(false);
            continueButtonLabel.text = continueLabel;
            buttonRow.SetActive(true);
        }

        public IEnumerator FadeIn()
        {
            yield return Fade(0f, 1f);
        }

        public IEnumerator FadeOut()
        {
            StopIndeterminate();
            yield return Fade(1f, 0f);
        }

        private IEnumerator Fade(float from, float to)
        {
            float t = 0f;
            rootGroup.alpha = from;
            while (t < FadeDuration)
            {
                t += Time.deltaTime;
                rootGroup.alpha = Mathf.Lerp(from, to, t / FadeDuration);
                yield return null;
            }
            rootGroup.alpha = to;
        }

        private void SetDownloadMetaVisible(bool visible)
        {
            downloadLabel.gameObject.SetActive(visible);
            downloadMeta.gameObject.SetActive(visible);
        }

        /// <summary>확정 모드: fill을 좌측 고정, 폭 = trackWidth × progress.</summary>
        private void SetFill(float progress01)
        {
            float w = barTrack.rect.width;
            barFill.anchoredPosition = new Vector2(0f, 0f);
            barFill.sizeDelta = new Vector2(w * Mathf.Clamp01(progress01), barFill.sizeDelta.y);
        }

        private void StartIndeterminate()
        {
            if (_indeterminate != null) return;
            _indeterminate = StartCoroutine(IndeterminateLoop());
        }

        private void StopIndeterminate()
        {
            if (_indeterminate == null) return;
            StopCoroutine(_indeterminate);
            _indeterminate = null;
        }

        /// <summary>불확정 모드: 40% 폭 조각이 좌→우로 흐르는 루프 (승인 목업의 slide 애니).</summary>
        private IEnumerator IndeterminateLoop()
        {
            float trackW = barTrack.rect.width;
            float fillW = trackW * IndeterminateFillRatio;
            barFill.sizeDelta = new Vector2(fillW, barFill.sizeDelta.y);
            float t = 0f;
            while (true)
            {
                t += Time.deltaTime / IndeterminateCycleSec;
                float x = Mathf.Lerp(-fillW, trackW, t % 1f);
                barFill.anchoredPosition = new Vector2(x, 0f);
                yield return null;
            }
        }
    }
}
```

- [x] **Step 2: 컴파일 확인** — `-batchmode -quit -logFile`, `error CS` 0건.

- [x] **Step 3: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Intro
git commit -m "feat(client): IntroView — 인트로 UI 표현 전담 컴포넌트"
```

---

### Task 5: IntroFlowController (오케스트레이터)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Intro/IntroFlowController.cs`

- [x] **Step 1: IntroFlowController 작성** — `Assets/Scripts/ProjectLucia/Intro/IntroFlowController.cs`

```csharp
using System.Collections;
using System.IO;
using ProjectLucia.Server;
using ProjectLucia.Status;
using ProjectLucia.Windows;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace ProjectLucia.Intro
{
    /// <summary>인트로 오케스트레이터 — 체크 단계를 순서대로 실행하는 코루틴 1개를 소유한다.
    /// 흐름: 페이드인 → 설정 로드 → 서버 /health 1회 → VAD 확보(없음/손상 시 자동 다운로드)
    /// → 페이드아웃 → MainScene. 실패 시 멈춰서 [재시도]/[그래도 시작]을 기다린다.
    /// 문구·전이는 IntroFlowModel, 다운로드는 FileDownloadService에 위임.</summary>
    public class IntroFlowController : MonoBehaviour
    {
        [Header("Wiring (베이크가 결선)")]
        [SerializeField] private IntroView view;
        [SerializeField] private TransparentApp transparentApp;

        [Header("VAD")]
        [SerializeField] private string vadFileName = "silero_vad.onnx";

        private const int HealthTimeoutSec = 3;

        private enum Decision { None, Retry, Continue }
        private Decision _decision;

        private void Awake()
        {
            // 버튼 배선은 코드에서 — 퍼시스턴트 리스너 베이크 금지 (5차 공사 원칙)
            view.RetryButton.onClick.AddListener(() => _decision = Decision.Retry);
            view.ContinueButton.onClick.AddListener(() => _decision = Decision.Continue);
        }

        private void Start()
        {
            // 구 IntroController는 Update마다 호출했다 — 창 스타일은 1회면 충분 (스모크로 실측).
            transparentApp.Toggle = false;
            transparentApp.SetWindows();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return view.FadeIn();

            var step = IntroStep.LoadSettings;
            while (step != IntroStep.Done)
            {
                view.ShowLoading(IntroFlowModel.StatusText(step));

                bool success = false;
                switch (step)
                {
                    case IntroStep.LoadSettings:
                        SaveController.GetPlayerPref();
                        success = true;
                        break;
                    case IntroStep.ServerHealth:
                        yield return CheckServerHealth(ok => success = ok);
                        break;
                    case IntroStep.VadEnsure:
                        yield return EnsureVadModel(ok => success = ok);
                        break;
                }

                if (!success)
                {
                    var failure = IntroFlowModel.FailureFor(step);
                    view.ShowFailure(IntroFlowModel.FailureText(failure), IntroFlowModel.ContinueLabel(failure));
                    _decision = Decision.None;
                    yield return new WaitUntil(() => _decision != Decision.None);
                    if (_decision == Decision.Retry) continue; // 실패한 단계부터 재개
                    // Continue: 성능 저하 상태로 진입 — 플래그는 각 단계가 이미 false로 기록함
                }

                step = IntroFlowModel.Next(step);
            }

            view.ShowLoading(IntroFlowModel.StatusText(IntroStep.Done));
            yield return view.FadeOut();
            SceneManager.LoadSceneAsync("MainScene");
        }

        /// <summary>서버 /health 1회 — 구 CheckServerHealth+IntroHealthCheck(같은 URL 중복 2회)를 통합.</summary>
        private IEnumerator CheckServerHealth(System.Action<bool> onDone)
        {
            string url = IntroFlowModel.HealthUrl(SettingData.ServerIP, SettingData.ServerPort);
            using var req = UnityWebRequest.Get(url);
            req.timeout = HealthTimeoutSec;
            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
            SettingData.IsIntroServer = ok;
            if (SettingData.IsDebug) Debug.Log($"[Intro] 서버 헬스체크: {ok} ({url})");
            onDone(ok);
        }

        /// <summary>VAD 확보 — 존재+SHA1 일치면 통과, 아니면 자동 다운로드 (손상 파일은 삭제 후).</summary>
        private IEnumerator EnsureVadModel(System.Action<bool> onDone)
        {
            string fullPath = IntroFlowModel.VadModelPath(Application.streamingAssetsPath, vadFileName);
            SettingData.VadModelPath = fullPath; // 구 IsExistedVadFind가 하던 경로 기록을 보존

            if (File.Exists(fullPath) &&
                DownloadMath.Sha1Matches(FileDownloadService.ComputeSha1(fullPath), DownloadSha1.VadExpectedSHA1))
            {
                SettingData.IsExistedVad = true;
                onDone(true);
                yield break;
            }

            FileDownloadService.SafeDeleteFile(fullPath); // 손상 파일 정리 후 재다운로드
            view.ShowDownload("VAD 모델 내려받는 중", "음성 인식에 필요한 파일을 준비하고 있습니다…");

            var handle = new FileDownloadService.Handle();
            yield return StartCoroutine(FileDownloadService.Download(
                DownloadUrl.VadUrl, fullPath, DownloadSha1.VadExpectedSHA1,
                onPhase: null,
                onProgress: (progress, elapsed) => view.SetDownloadProgress(progress,
                    DownloadMath.ProgressMeta(progress, DownloadMath.EstimateRemainingSeconds(progress, elapsed))),
                handle));

            SettingData.IsExistedVad = handle.Success;
            onDone(handle.Success);
        }
    }
}
```

- [x] **Step 2: 컴파일 확인** — `-batchmode -quit -logFile`, `error CS` 0건.

- [x] **Step 3: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Intro
git commit -m "feat(client): IntroFlowController — 체크 오케스트레이션 (헬스 1회 통합·VAD 자동 다운로드)"
```

---

### Task 6: IntroSceneBaker — 에디터 1회 베이크

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/IntroSceneBaker.cs`
- Modify (베이크 산출): `Assets/Scenes/IntroScene.unity`

베이크 방침 (5차 공사 함정 대응):
- 구식 루트는 화이트리스트(`Main Camera`, `EventSystem`) 외 **전부 삭제** — 직계 Find 금지 문제를 원천 회피 (함정 3). Canvas도 새로 만든다(구 Canvas는 비디오용 설정이 섞여 있음).
- 스프라이트는 `Assets/UI/Baked/RoundedControl.png` 영속 에셋만 참조 (함정 1 회피).
- 전부 신규 GameObject = 직접 직렬화 — 프리팹 Record 함정(2) 해당 없음.
- 폰트는 씬 삭제 **전에** 기존 TMP_Text에서 캡처, 없으면 `Assets/Fonts/Galmuri11-Bold SDF.asset` 폴백.
- self-check 실패 시 저장하지 않고 예외 — 배치 로그에서 확인 가능.

- [x] **Step 1: IntroSceneBaker 작성** — `Assets/Scripts/ProjectLucia/Editor/IntroSceneBaker.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectLucia.Intro;
using ProjectLucia.Layout;
using ProjectLucia.Windows;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.EditorTools
{
    /// <summary>IntroScene 1회 베이크 — 구식(비디오·캐릭터·Loding) 전부 삭제 후
    /// A안 미니멀 레이아웃을 새로 굽는다. "에디터 씬 = 실제 앱" (5차 공사 원칙).
    /// 버튼 onClick은 굽지 않는다 — IntroFlowController.Awake가 배선.</summary>
    public static class IntroSceneBaker
    {
        const string ScenePath = "Assets/Scenes/IntroScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string FallbackFontPath = "Assets/Fonts/Galmuri11-Bold SDF.asset";

        [MenuItem("Tools/Lucia/Bake Intro Scene")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // 0) 삭제 전에 폰트 캡처 (기존 인트로 텍스트와 동일 폰트 유지)
            var font = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => t.font).FirstOrDefault(f => f != null);
            if (font == null)
                font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            if (font == null) throw new Exception($"폰트를 찾을 수 없음 (씬 캡처 실패, 폴백 {FallbackFontPath} 없음)");

            var controlSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath);
            if (controlSprite == null) throw new Exception($"베이크 스프라이트 없음: {ControlSpritePath}");

            // 1) 구식 루트 전부 삭제 (화이트리스트 외) — 전수 탐색, 직계 Find 금지
            var keep = new HashSet<string> { "Main Camera", "EventSystem" };
            foreach (var root in scene.GetRootGameObjects())
                if (!keep.Contains(root.name))
                    UnityEngine.Object.DestroyImmediate(root);

            // 카메라 배경을 UiTheme.Background 단색으로 (비디오 잔상 방지)
            var cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = UiTheme.Background;
            }

            // 2) 새 Canvas (Overlay, 1920×1080 스케일)
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 3) IntroRoot — 전체 화면 배경 + CanvasGroup(페이드)
            var root = NewUi("IntroRoot", canvasGo.transform);
            Stretch(root);
            var rootImage = root.gameObject.AddComponent<Image>();
            rootImage.color = UiTheme.Background;
            var rootGroup = root.gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 1f; // 에디터에서 보이게. 페이드인 시작값은 IntroView.FadeIn이 설정

            // 4) 타이틀 (A안: brand-sub "PROJECT" + brand-title "LUCIA")
            var brandSub = NewText("BrandSub", root, font, "PROJECT", 26f, UiTheme.TextSecondary);
            brandSub.rectTransform.anchoredPosition = new Vector2(0f, 150f);
            brandSub.characterSpacing = 18f;
            var brandTitle = NewText("BrandTitle", root, font, "LUCIA", 64f, UiTheme.TextPrimary);
            brandTitle.fontStyle = FontStyles.Bold;
            brandTitle.rectTransform.anchoredPosition = new Vector2(0f, 92f);

            // 5) 프로그레스 바 (640×8, track+fill)
            var track = NewUi("BarTrack", root);
            track.sizeDelta = new Vector2(640f, 8f);
            track.anchoredPosition = new Vector2(0f, 0f);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = controlSprite;
            trackImage.type = Image.Type.Sliced;
            trackImage.color = UiTheme.SurfaceBorder;
            var mask = track.gameObject.AddComponent<RectMask2D>(); // 불확정 슬라이드가 밖으로 안 새게
            _ = mask;

            var fill = NewUi("BarFill", track);
            fill.anchorMin = new Vector2(0f, 0.5f);
            fill.anchorMax = new Vector2(0f, 0.5f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.sizeDelta = new Vector2(0f, 8f);
            fill.anchoredPosition = Vector2.zero;
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = controlSprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = UiTheme.Accent;

            // 6) 다운로드 메타 (바 위쪽 좌/우 — 평소 비활성)
            var dlLabel = NewText("DownloadLabel", root, font, "VAD 모델 내려받는 중", 22f, UiTheme.TextSecondary);
            dlLabel.alignment = TextAlignmentOptions.MidlineLeft;
            dlLabel.rectTransform.sizeDelta = new Vector2(640f, 30f);
            dlLabel.rectTransform.anchoredPosition = new Vector2(0f, 28f);
            dlLabel.gameObject.SetActive(false);
            var dlMeta = NewText("DownloadMeta", root, font, "", 22f, UiTheme.TextSecondary);
            dlMeta.alignment = TextAlignmentOptions.MidlineRight;
            dlMeta.rectTransform.sizeDelta = new Vector2(640f, 30f);
            dlMeta.rectTransform.anchoredPosition = new Vector2(0f, 28f);
            dlMeta.gameObject.SetActive(false);

            // 7) 상태 한 줄
            var status = NewText("StatusText", root, font, "", 28f, UiTheme.TextSecondary);
            status.rectTransform.sizeDelta = new Vector2(1200f, 40f);
            status.rectTransform.anchoredPosition = new Vector2(0f, -52f);

            // 8) 버튼 행 (평소 비활성) — [재시도(primary)] [그래도 시작(ghost)]
            var buttonRow = NewUi("ButtonRow", root);
            buttonRow.sizeDelta = new Vector2(640f, 64f);
            buttonRow.anchoredPosition = new Vector2(0f, -130f);
            var layout = buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 24f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var (retryBtn, _) = NewButton("RetryButton", buttonRow, font, controlSprite,
                "재시도", UiTheme.Accent, Color.white, withBorderOnly: false);
            var (continueBtn, continueLabel) = NewButton("ContinueButton", buttonRow, font, controlSprite,
                "그래도 시작", Color.clear, UiTheme.TextSecondary, withBorderOnly: true);
            buttonRow.gameObject.SetActive(false);

            // 9) IntroSystem — 컴포넌트 + 결선
            var system = new GameObject("IntroSystem");
            var transparent = system.AddComponent<TransparentApp>();
            var viewComp = system.AddComponent<IntroView>();
            var flow = system.AddComponent<IntroFlowController>();

            WireSerialized(viewComp, new Dictionary<string, UnityEngine.Object>
            {
                ["rootGroup"] = rootGroup,
                ["statusText"] = status,
                ["barTrack"] = track,
                ["barFill"] = fill,
                ["barFillImage"] = fillImage,
                ["downloadLabel"] = dlLabel,
                ["downloadMeta"] = dlMeta,
                ["buttonRow"] = buttonRow.gameObject,
                ["retryButton"] = retryBtn,
                ["continueButton"] = continueBtn,
                ["continueButtonLabel"] = continueLabel,
            });
            WireSerialized(flow, new Dictionary<string, UnityEngine.Object>
            {
                ["view"] = viewComp,
                ["transparentApp"] = transparent,
            });

            // 10) self-check — 실패 시 저장하지 않음
            SelfCheck(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[IntroSceneBaker] SUCCESS — IntroScene 베이크 완료");
        }

        // ── 헬퍼 ──

        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font,
            string text, float size, Color color)
        {
            var rt = NewUi(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            rt.sizeDelta = new Vector2(800f, size * 1.6f);
            return tmp;
        }

        static (Button, TMP_Text) NewButton(string name, Transform parent, TMP_FontAsset font,
            Sprite sprite, string label, Color bg, Color fg, bool withBorderOnly)
        {
            var rt = NewUi(name, parent);
            rt.sizeDelta = new Vector2(withBorderOnly ? 300f : 180f, 56f);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = withBorderOnly ? UiTheme.Surface : bg;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = NewText("Label", rt, font, label, 26f, fg);
            Stretch(text.rectTransform);
            return (button, text);
        }

        /// <summary>[SerializeField] private 필드를 SerializedObject로 결선 — 에디터 확정 직렬화.</summary>
        static void WireSerialized(Component target, Dictionary<string, UnityEngine.Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var (fieldName, value) in fields)
            {
                var prop = so.FindProperty(fieldName);
                if (prop == null) throw new Exception($"{target.GetType().Name}.{fieldName} 프로퍼티 없음");
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SelfCheck(UnityEngine.SceneManagement.Scene scene)
        {
            var errors = new List<string>();

            // 구식 잔존 확인 (전수 탐색)
            var forbidden = new[] { "Video Player", "Character", "Loding", "Dropdown" };
            foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (forbidden.Contains(t.name))
                    errors.Add($"구식 오브젝트 잔존: {t.name}");

            // 결선 null 확인
            var view = UnityEngine.Object.FindFirstObjectByType<IntroView>(FindObjectsInactive.Include);
            var flow = UnityEngine.Object.FindFirstObjectByType<IntroFlowController>(FindObjectsInactive.Include);
            if (view == null) errors.Add("IntroView 없음");
            if (flow == null) errors.Add("IntroFlowController 없음");
            foreach (var comp in new Component[] { view, flow })
            {
                if (comp == null) continue;
                var so = new SerializedObject(comp);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference &&
                        it.name != "m_Script" && it.objectReferenceValue == null)
                        errors.Add($"{comp.GetType().Name}.{it.name} 결선 누락");
            }

            if (errors.Count > 0)
                throw new Exception("[IntroSceneBaker] self-check 실패:\n" + string.Join("\n", errors));
        }
    }
}
```

- [x] **Step 2: 컴파일 확인** — `-batchmode -quit -logFile`, `error CS` 0건.

- [x] **Step 3: 베이크 실행**

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$proj  = "C:\Users\USERNAME\Documents\GitHub\ProjectLucia"
$log   = "$env:TEMP\lucia_intro_bake.log"
Start-Process -FilePath $unity -ArgumentList @('-batchmode','-quit','-projectPath',$proj,'-executeMethod','ProjectLucia.EditorTools.IntroSceneBaker.Bake','-logFile',$log) -Wait -NoNewWindow
Select-String -Path $log -Pattern 'IntroSceneBaker' 
```
기대: 로그에 `[IntroSceneBaker] SUCCESS`. 실패(예외) 시 self-check 메시지를 보고 수정 후 재실행 (베이크는 화이트리스트 외 전삭제 후 재생성이라 몇 번을 다시 돌려도 안전 — 멱등).

- [x] **Step 4: 씬 diff 검토** — `git diff --stat Assets/Scenes/IntroScene.unity`로 대량 삭제+추가 확인. `git diff` 내용에서 `VideoPlayer`·`Loding` 참조가 사라졌는지, `IntroFlowController`/`IntroView`가 들어갔는지 확인.

- [x] **Step 5: 빌드 설정 확인** — `ProjectSettings/EditorBuildSettings.asset`에 IntroScene이 0번, MainScene이 포함인지 확인 (기존 그대로일 것 — 변경 불필요 예상, 확인만).

- [x] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Editor Assets/Scenes/IntroScene.unity
git commit -m "feat(client): IntroScene 베이크 — A안 미니멀 레이아웃, 구식 오브젝트 전삭제"
```

---

### Task 7: 구식 삭제 (파일·코드·플래그)

**Files:**
- Delete: `Assets/Scripts/Intro/IntroController.cs` (+`.meta`, 폴더째)
- Delete: `Assets/Videos/intro_start.webm`, `intro_loop.webm`, `intro_end.webm` (+`.meta` — Videos 폴더가 비면 폴더째)
- Modify: `Assets/Scripts/ProjectLucia/Server/MySQLManager.cs` (CheckServerHealth 84-115행 삭제)
- Modify: `Assets/Scripts/ProjectLucia/Status/SettingData.cs` (IsIntroSql 88행 삭제)

- [x] **Step 1: 구 IntroController·영상 삭제**

```powershell
Remove-Item -Recurse -Force "Assets\Scripts\Intro"
Remove-Item -Force "Assets\Scripts\Intro.meta" -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force "Assets\Videos"
Remove-Item -Force "Assets\Videos.meta" -ErrorAction SilentlyContinue
```
(삭제 전 `Assets\Videos`에 intro_* 외 다른 파일이 없는지 `ls`로 확인 — 있으면 intro_* 3개+meta만 삭제.)

- [x] **Step 2: MySQLManager.CheckServerHealth 삭제** — 84-115행의 코루틴 전체와 관련 주석 삭제. `HealthTimeoutSec` 상수가 이 메서드 전용이면 함께 삭제. `_actionManager` 참조가 이 메서드에서만 쓰이면 필드도 삭제 (다른 사용처 grep 후 판단).

- [x] **Step 3: SettingData.IsIntroSql 삭제** — 88행 `public static bool IsIntroSql;` 삭제.

- [x] **Step 4: 잔재 grep 검증**

```powershell
# 셋 다 0건이어야 한다 (스펙·플랜 문서 제외)
Get-ChildItem Assets -Recurse -Include *.cs | Select-String -Pattern 'IsIntroSql|CheckServerHealth|IntroController\b'
Get-ChildItem Assets -Recurse -Include *.unity,*.prefab | Select-String -Pattern 'intro_start|intro_loop|intro_end'
```
`IntroController` 검색은 새 `IntroFlowController`와 헷갈리지 않게 단어 경계 확인. 씬에서 옛 GUID 참조가 나오면 Task 6 베이크가 덜 지운 것 — 베이크 수정 후 재실행.

- [x] **Step 5: 컴파일 + 전체 EditMode 회귀** — `error CS` 0건, 기준선 + 29건 전부 통과.

- [x] **Step 6: 커밋**

```bash
git add Assets/Scripts/Intro Assets/Videos Assets/Scripts/ProjectLucia/Server/MySQLManager.cs Assets/Scripts/ProjectLucia/Status/SettingData.cs
git commit -m "chore(client): 구 인트로 삭제 — IntroController·영상 3종·중복 헬스체크·IsIntroSql"
```
(삭제는 `git add <경로>`가 스테이징한다 — 상대 경로 규칙 준수.)

---

### Task 8: 최종 검증 + 수동 스모크 체크리스트

- [x] **Step 1: 전체 EditMode 최종 실행** — 기준선(173) + 신규 29건 = **202건 전부 통과** 확인 (OrtUnityEnvTest 기존 실패 1건 무시). XML 타임스탬프 확인.

- [x] **Step 2: 최종 잔재 스캔**

```powershell
Get-ChildItem Assets\Scripts -Recurse -Include *.cs | Select-String -Pattern 'VideoClip|VideoPlayer' | Where-Object { $_.Path -notmatch 'ThirdParty' }
```
기대: 0건.

- [x] **Step 3: 수동 스모크 체크리스트 기록** — 플랜 하단에 아래 항목을 미결로 남긴다 (사용자 실측 항목):
  1. 에디터 Play: 인트로 페이드인 → 상태 문구 3단계 → 페이드아웃 → MainScene 진입 (정상 경로 1~2초)
  2. 서버 끄고 Play: 3초 내 실패 화면(danger 바+재시도/그래도 시작) → 서버 켜고 [재시도] → 정상 진입
  3. `StreamingAssets/Vad/silero_vad.onnx` 삭제 후 Play: 자동 다운로드 진행률 표시 → 완료 후 진입
  4. 네트워크 차단 + VAD 없음: 다운로드 실패 화면 → [그래도 시작 (음성 인식 꺼짐)] → 메인 진입, 음성 기능 비활성 확인
  5. 실빌드: 인트로 창이 최상위·불투명·클릭 가능한지 (TransparentApp 1회 호출 검증 — 문제 시 SetWindows를 다음 프레임 1회 더)
  6. 에디터에서 IntroScene 열어 눈으로 확인: A안 레이아웃이 씬에 구워져 보이는지

- [x] **Step 4: 플랜 체크박스 갱신 + 최종 커밋**

```bash
git add docs/superpowers/plans/2026-08-14-intro-scene-rebuild.md
git commit -m "docs(client): 인트로 재구축 플랜 완료 체크"
```

- [x] **Step 5: superpowers:requesting-code-review로 구현 리뷰 요청** (스펙 대비 검증).

---

## 실행 결과 (2026-08-14 완료)

전 태스크 완료. 서브에이전트 구동 방식(태스크별 구현자 + 스펙/품질 2단 리뷰)으로 실행, 커밋 13개 (`176f90c9`~`2a293781`).

**계획 대비 실측 편차:**
- 테스트 수: 계획의 "TDD 16건"은 오기(코드 정본은 15건). 품질 리뷰 반영으로 폴스루 3건 추가 → 최종 **total=205 / passed=204** (기준선 174/173 + 신규 31), 실패 1건은 기존 서드파티 `OrtUnityEnvTest` 이슈.
- 리뷰가 잡아 수정한 주요 결함: ① 다운로드 코어 취소 규약(Handle.Cancel/Done 보장, 외부 Dispose 금지, busy 판정 Handle 기반화 — `7e097df9`/`1d0be897`/`e815806c`) ② **인트로 창 클릭 투과 소프트락**(구 Toggle=false 답습 시 실패 화면 버튼 클릭 불가 — `b1928e3d`) ③ 계속 버튼 폭 300→420px(긴 라벨 넘침 — `7a434598`).
- IntroScene.unity·구 IntroController.cs의 git 추적 상태가 예상과 달랐음(씬은 미추적→최초 추적, 구 컨트롤러는 추적→git rm). `.gitignore`의 `Icon?` 패턴이 `Assets/Icons` 전체를 무시하므로 이 리포에서 에셋 참조 grep은 `rg -uu` 필수.
- 베이크는 1회 만에 SUCCESS (함정 4종 대응 유효).
- 스펙 6절 로딩 아이콘 스프라이트: 실물은 `Assets/Icons/Images/loding0~3.png`(구 `LodingIcon()` 코루틴과 같은 오타)로 실측 확인, GUID 참조 전수 0건(`rg -uu`) → **파일 삭제 완료** (미추적이라 git 기록 없음). `Video.renderTexture` 고아 에셋도 함께 삭제.
- 최종 통합 리뷰 잔여 Minor(비차단): `SettingData.IsIntroServer`는 현재 읽는 소비자가 없는 기록용 플래그(후속 정리 후보), `FileDownloadService` finally의 Dispose 생략·취소 직후 재다운로드 이론상 경합(현 소비 경로에서는 미발생).
- 사용자 승인 디자인 변경(2026-08-14, 스모크 단계): 배경 완전 불투명 → 반투명(IntroRoot 알파 0.82, 카메라 클리어 알파 0) — 목업 비교 후 B안 선택.

**수동 스모크 체크리스트 (미결 — 사용자 실측 항목):**
1. 에디터 Play: 페이드인 → 상태 문구 → 페이드아웃 → MainScene 진입 (정상 경로 1~2초)
2. 서버 끄고 Play: 3초 내 실패 화면(danger 바) → **[재시도]/[그래도 시작] 버튼 실제 클릭** → 서버 켜고 재시도 → 정상 진입
3. `StreamingAssets/Vad/silero_vad.onnx` 삭제 후 Play: 자동 다운로드 진행률(% · 남은 시간) → 완료 후 진입
4. 네트워크 차단 + VAD 없음: **다운로드 실패 화면 강제 재현** → "그래도 시작 (음성 인식 꺼짐)" 라벨이 420px 버튼에 수납되는지 → 메인 진입 후 음성 기능 비활성 확인
5. 실빌드: 인트로 창이 최상위·불투명·**클릭 가능**한지 (Toggle=true 1회 호출 검증), 인트로(불투명)→메인(투명) 전환 경계 자연스러운지, 반투명 배경(알파 0.82)이 실빌드 레이어드 윈도우에서 바탕화면을 실제로 비추는지 (검게 뭉개지면 보고 — 카메라 알파/DWM 합성 이슈 가능)
6. 에디터에서 IntroScene 열어 확인: A안 레이아웃이 씬에 구워져 보이는지, 프로그레스 바 모서리 렌더(9-slice 보더 7px vs 바 높이 8px — 어색하면 pixelsPerUnitMultiplier 조정)

## 셀프 리뷰 결과 (계획 작성 시 확인)

- **스펙 커버리지**: 요구 8항목(영상 폐기/A안/속도/체크 3단계/서버 멈춤/VAD 자동DL/실패 문구/삭제 목록) ↔ Task 1-7 매핑 확인. 로딩 아이콘 스프라이트 파일은 Task 6 베이크가 씬 참조를 지우고, 파일 자체는 타 사용처 확인 후 삭제 항목으로 Task 7 Step 1에 포함하지 않음(참조만 제거 — 스펙 "타 사용처 확인 후" 조건부라 실측 필요 시 Task 7에서 grep으로 판단).
- **타입 일관성**: `IntroFlowModel`/`DownloadMath`/`FileDownloadService.Handle`/`IntroView` 공개 시그니처를 Task 간 대조 완료 (Task 5가 Task 1·2·3·4의 API만 사용).
- **문구 단일 출처**: 테스트(Task 1)와 뷰 호출(Task 5)의 한국어 문구가 목업과 일치.
