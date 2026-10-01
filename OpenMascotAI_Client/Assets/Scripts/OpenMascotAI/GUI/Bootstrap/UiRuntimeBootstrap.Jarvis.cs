// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Jarvis.cs
// UiRuntimeBootstrap의 자비스 조각 — JarvisHost 설치(ServerClient·Dimmers 바인드, gm.JarvisHost 대입)와
// 설정창 '자비스' 탭(JarvisTabController) 조립. InstallSettingsBindings가 설치기 생성 직후·LoadAll 직전에 부른다.
// EN: Jarvis slice — installs JarvisHost on the GameManager GO and assembles the settings 'Jarvis' tab.
//     Called from InstallSettingsBindings between installer creation and the single LoadAll.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 자비스 모드 배선 — JarvisHost 설치(+확인 패널)와 설정창 '자비스' 탭 조립 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 자비스 모드 배선.
        /// 1) JarvisHost를 GameManager GO에 붙이고 ServerClient·Dimmers(확인 패널의 부모)와 묶는다 —
        ///    ServerClient는 GameManager.Instance.JarvisHost로 호스트를 찾으므로 참조 대입이 필수다.
        ///    Bind는 메인스레드 전용(확인 패널 생성·데이터 폴더 준비)이라 여기(Install)에서만 부른다.
        /// 2) 설정창 '자비스' 탭(베이크: JarvisTabBaker)의 행을 템플릿에서 조립하고 설정 바인딩에 등록한다.
        ///    호출 시점이 settingsBindings.Install 직후·LoadAll 직전이라, 여기서 추가한 바인딩도 그 1회 LoadAll을 함께 탄다.
        /// 탭이 없어도(베이크 미실행) 자비스 자체는 동작해야 하므로 경고 후 계속한다.
        /// </summary>
        static void WireJarvis(GameManager gm, GameObject host, RectTransform settingRt, Transform dimmers,
            SettingsUi.SettingsBindingInstaller bindings)
        {
            var jarvis = host.AddComponent<OpenMascotAI.JarvisHost.JarvisHost>();
            jarvis.Bind(gm.ServerClient, dimmers);
            gm.JarvisHost = jarvis;
            // 파일 색인 설정(범위·감시)은 설정창 확인 커밋을 따라간다 — 바뀐 경우에만 재기동.
            // 두 컴포넌트 모두 씬 수명이라 구독 해제는 씬 언로드가 대신한다.
            if (gm.SettingController != null)
                gm.SettingController.SettingsCommitted += jarvis.ApplyFileIndexSettings;

            var page = settingRt != null ? settingRt.Find("ContentArea/Jarvis") : null;
            if (page == null)
            {
                Debug.LogWarning("[UiBootstrap] 자비스 탭 미발견(JarvisTabBaker 미실행?) — 탭 조립 생략 (모드 자체는 트레이로 켤 수 있다)");
                return;
            }
            var ctrl = host.AddComponent<SettingsUi.JarvisTabController>();
            // 마스터 토글은 커밋 없이 즉시 저장이라 SettingsCommitted가 오지 않는다 — 켜고 끌 때 색인도 바로 따라가게(P25: 꺼지면 색인 정지).
            ctrl.Bind(page, bindings.Bindings, jarvis.ExecutionLog, onMasterChanged: jarvis.ApplyFileIndexSettings, allow: jarvis.ConfirmAllow);
            // 예약·메모 목록(F15) — 자비스 도구와 같은 저장소를 읽고 지운다(변경 알림으로 다시 그린다).
            ctrl.BindLists(jarvis.Timers, jarvis.Notes, jarvis.Routines);
            gm.JarvisTab = ctrl;   // 트레이/우클릭 토글이 마스터 한 줄만 다시 읽으려고 쓴다(RefreshMaster)
            Debug.Log("[UiBootstrap] 자비스 배선 완료 — 호스트 설치 + 설정 탭 조립");
        }
    }
}
