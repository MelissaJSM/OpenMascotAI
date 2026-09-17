// ──────────────────────────────────────────────────────────────────────────────
// GUI/EditorPlayHotkeys.cs
// 에디터 플레이 모드 전용 설정/로그 창 단축키(F9/F10). UiRuntimeBootstrap.InstallEditorHotkeys가
// GameManager GO에 AddComponent 하고 델리게이트를 SettingController/LogController로 잇는다.
// EN: Editor-only play-mode hotkeys (F9 settings, F10 logs) — the tray icon is absent in the editor,
//     so this is the only way to open those windows. Added at runtime by UiRuntimeBootstrap.
// ──────────────────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 에디터 플레이 모드 전용 진입 단축키 (5차 T8). F9 = 설정, F10 = 로그.
    ///
    /// 왜 필요한가: 5차에서 캐릭터 곁 액션 아이콘(OptionPanel)과 NavFooter가 삭제되고
    /// 트레이 메뉴가 유일한 진입점이 됐는데, TrayIconService는 `#if !UNITY_EDITOR`
    /// 게이트라 플레이 모드에서는 절대 설치되지 않는다 → 에디터에서 설정/로그 창을
    /// 여는 수단이 0이 된다. 그 공백만 메운다.
    ///
    /// 이 컴포넌트는 **씬에 저장되지 않는다** — UiRuntimeBootstrap이 런타임에
    /// AddComponent 하는 전용 클래스이며, 파일 전체가 UNITY_EDITOR 가드 안이라
    /// 플레이어 빌드에는 아예 존재하지 않는다.
    /// (NavRailSelection과 달리 직렬화 대상이 아니므로 씬 감사와도 무관하다.)
    ///
    /// 입력은 Legacy Input — 프로젝트 전반(ClickThroughController 등)이 투명 창 호환을
    /// 위해 Legacy Input을 쓰므로 동일 계열을 유지한다.
    /// </summary>
    public class EditorPlayHotkeys : MonoBehaviour
    {
        /// <summary>F9에 연결되는 설정창 열기 델리게이트(부트스트랩이 SettingController.OnSettings로 잇는다). null이면 무시.</summary>
        public System.Action OpenSettings;
        /// <summary>F10에 연결되는 로그창 열기 델리게이트(부트스트랩이 LogController.OnLogs로 잇는다). null이면 무시.</summary>
        public System.Action OpenLogs;

        /// <summary>매 프레임 F9/F10 키 다운을 Legacy Input으로 폴링해 델리게이트를 호출한다.</summary>
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9)) OpenSettings?.Invoke();
            if (Input.GetKeyDown(KeyCode.F10)) OpenLogs?.Invoke();
        }
    }
}
#endif
