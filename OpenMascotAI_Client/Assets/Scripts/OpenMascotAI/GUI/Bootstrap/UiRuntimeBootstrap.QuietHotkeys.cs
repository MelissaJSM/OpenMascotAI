// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.QuietHotkeys.cs
// UiRuntimeBootstrap의 클라이언트 기능 2(K9) 조각 — ① 전역 핫키 라우터(GUI/Widgets/HotkeyActionRouter: 트레이 '마이크' 액션·입력창 근접 표시·잠금 패널을
// 넘겨 묶는다)와 설정창 확인 뒤 다시 등록(SettingsCommitted → Capture.GlobalHotkey.ApplyFromSettings, 방해 금지 판정 묶음 무효화) ② 기타 탭 카드 배선:
// 방해 금지·알림 필터(QuietCardsBinder)와 단축키 행(HotkeyRowsController). Install(트레이 설치 뒤)과 InstallSettingsBindings(LoadAll 전)가 부른다.
// EN: K9 slice — installs the global hotkey router (tray mic action, input visibility, lock panel), re-registers hotkeys after the
//     settings are confirmed, and wires the Etc tab's do-not-disturb, notification-filter and shortcut cards into the settings bindings.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.GUI.Widgets;
using UnityEngine;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 전역 핫키 라우터·기타 탭 방해 금지/알림 필터/단축키 카드 배선 부분(partial, K9).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 14-4) 전역 핫키 라우터 — 트레이 설치(InstallTrayIcon)·캐릭터 우클릭 메뉴 뒤에 부른다(트레이 '마이크' 액션을 같은 경로로 쓴다). 설정창 확인 때마다 저장된 단축키로
        /// 다시 등록하고(바뀌었거나 실패가 남았을 때만), 방해 금지 판정의 1초 묶음을 버린다(상태등이 새 시간대를 바로 보이게).
        /// </summary>
        static void InstallHotkeyRouter(GameManager gm, InstallContext ctx)
        {
            var router = ctx.Host.AddComponent<HotkeyActionRouter>();
            router.Bind(gm, ctx.TrayActions != null ? ctx.TrayActions.ToggleMic : null,
                ctx.Host.GetComponent<IconVisibilityController>(), ctx.LockPanelGo);
            if (ctx.SettingCtrl != null)
            {
                ctx.SettingCtrl.SettingsCommitted += OpenMascotAI.Capture.GlobalHotkey.ApplyFromSettings;
                ctx.SettingCtrl.SettingsCommitted += OpenMascotAI.Windows.Watchers.DoNotDisturbGate.Invalidate;
            }
            else Debug.LogWarning("[UiBootstrap] SettingController 없음 — 단축키는 다음 실행부터 바뀐다");
        }

        /// <summary>
        /// 15-5) 기타 탭 K9 카드 — 방해 금지·알림 필터 입력을 설정 바인딩(Draft)에 묶고, 단축키 카드에 행을 조립한다. InstallSettingsBindings가
        /// 설치기 생성 뒤·1회 LoadAll 전에 부른다(여기 등록한 바인딩도 그 LoadAll로 저장값을 받는다). 카드가 없으면 경고만 하고 넘어간다.
        /// </summary>
        static void WireQuietHotkeyCards(RectTransform settingRt, SettingsBindingInstaller bindings)
        {
            var etc = settingRt != null ? settingRt.Find("ContentArea/Etc") : null;
            if (etc == null || bindings == null)
            {
                Debug.LogWarning("[UiBootstrap] 기타 탭 미발견 — 방해 금지·알림 필터·단축키 카드 배선 생략");
                return;
            }
            QuietCardsBinder.Wire(etc, bindings.Bindings);
            var card = FindByName(etc, HotkeyRowsController.CardName);
            if (card == null)
            {
                Debug.LogWarning("[UiBootstrap] 기타 탭 단축키 카드 미발견(QuietHotkeyUiBaker 재실행 필요) — 단축키는 저장값대로 등록만 된다");
                return;
            }
            HotkeyRowsController.Attach(card, bindings.Bindings);
        }
    }
}
