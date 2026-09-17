// ──────────────────────────────────────────────────────────────────────────────
// Editor/Live2DSdk/CubismCoreBuildGuard.cs
// 플레이어 빌드 직전(IPreprocessBuildWithReport) Cubism Core dll이 없으면 BuildFailedException으로 빌드를 중단하는 가드.
// Unity 빌드 파이프라인이 자동으로 부른다(PlayerBuild.Win64·에디터 Build 메뉴 모두). 상태만 읽으므로 멱등.
// EN: Build preprocessor that fails the player build when the Cubism Core dll is missing and warns when
//     its hash is unverified; invoked automatically by the Unity build pipeline.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>Core가 없으면 빌드를 막는다 — 안 막으면 플레이어가 Live2D 모델 로드에서 DllNotFoundException으로 죽는다.</summary>
    sealed class CubismCoreBuildGuard : IPreprocessBuildWithReport
    {
        /// <summary>다른 전처리기보다 먼저 돌도록 낮은 순번.</summary>
        public int callbackOrder => -100;

        /// <summary>빌드 전 Core 상태를 판정한다 — Missing이면 예외로 빌드 실패, Unverified면 경고 후 계속.</summary>
        public void OnPreprocessBuild(BuildReport report)
        {
            var s = CubismCoreStatus.Probe();
            if (s == CubismCoreState.Missing)
                throw new BuildFailedException(
                    "[Live2D Core] Cubism Core 바이너리가 없습니다 — 메뉴 OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core) 를 먼저 실행하세요. " +
                    "/ Cubism Core is missing; run the installer menu (or CubismCoreInstaller.InstallHeadless) first.");
            if (s == CubismCoreState.Unverified)
                Debug.LogWarning($"[Live2D Core] Core dll 해시가 알려진 {CubismSdkSpec.Version} 빌드와 다릅니다(재배포판일 수 있음) — 빌드는 계속합니다.");
        }
    }
}
