using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 도메인 리로드 뒤 상태가 Missing이면 설치 창을 연다(Unverified는 경고 로그만 — 재배포판으로 이미 동작 중일 수 있어 창을 강제하지 않는다).
    /// 에디터 세션당 1회(SessionState) — 그 뒤는 메뉴.
    /// 배치 모드(테스트·빌드)에서는 열지 않는다(스펙 2026-09-16 live2d-sdk-in-repo §4.1).
    /// </summary>
    [InitializeOnLoad]
    static class CubismCoreAutoPrompt
    {
        const string PromptedKey = "OpenMascotAI.CubismCore.Prompted";

        static CubismCoreAutoPrompt() => EditorApplication.delayCall += Check;

        static void Check()
        {
            if (Application.isBatchMode) return;
            if (SessionState.GetBool(PromptedKey, false)) return;
            var state = CubismCoreStatus.Probe();
            if (state == CubismCoreState.Installed) return;
            SessionState.SetBool(PromptedKey, true);
            if (state == CubismCoreState.Unverified)
            {
                Debug.LogWarning("[Live2D Core] Core dll 해시가 알려진 " + CubismSdkSpec.Version +
                    " 빌드와 다릅니다(재배포판일 수 있음) — 창을 열지 않습니다. 메뉴: OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core)");
                return;
            }
            Debug.LogWarning("[Live2D Core] Cubism Core 바이너리가 없습니다 — 설치 창을 엽니다 (메뉴: OpenMascotAI/Live2D Cubism Core 설치… (Install Cubism Core)).");
            CubismCoreSetupWindow.Open();
        }
    }
}
