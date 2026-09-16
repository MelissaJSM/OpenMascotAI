using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools.Live2DSdk
{
    /// <summary>
    /// 도메인 리로드 뒤 Core가 없으면 설치 창을 연다. 에디터 세션당 1회(SessionState) — 그 뒤는 메뉴.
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
            if (CubismCoreStatus.Probe() == CubismCoreState.Installed) return;
            SessionState.SetBool(PromptedKey, true);
            Debug.LogWarning("[Live2D Core] Cubism Core 바이너리가 없거나 미검증입니다 — 설치 창을 엽니다 (메뉴: OpenMascotAI/Live2D Cubism Core 설치…).");
            CubismCoreSetupWindow.Open();
        }
    }
}
