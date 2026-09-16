using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>Core가 없으면 빌드를 막는다 — 안 막으면 플레이어가 Live2D 모델 로드에서 DllNotFoundException으로 죽는다.</summary>
    sealed class CubismCoreBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;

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
