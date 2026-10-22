// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Handoff.cs — 시작 화면이 넘긴 '설정 창을 열어 커서를 둘 칸'(partial)
// 시작 화면 원인 화면의 [서버 주소 바꾸기]·[접속 코드 넣기](스펙 2026-10-16 character-app-ui §8-5, 결정 6 — 캐릭터 앱 C3)는 서버 없이 시작하며
// Settings/RuntimeState.PendingSettingsHandoff에 칸을 남긴다. 메인 화면 설치(Install)가 끝나면 한 번 꺼내 비우고, 부팅 잠금 판정(GameManager.Start 끝)이 끝날 만큼
// 기다린 뒤 잠겨 있지 않으면 설정 창을 '서버 연결' 탭으로 열어 그 칸(서버 주소 IpInput / 접속 코드 AccessTokenInput)에 커서를 둔다(SettingController.OpenAtTabFocusing).
// 잠긴 채로 시작했으면 풀릴 때까지 칸을 들고 기다렸다가 연다(잠금 화면 위에는 설정 창을 띄우지 않는다 — C3 검토 후속 M10: 전에는 버렸다). 검사용 로그
// "[Handoff] <칸> shown rect=x0,y0,x1,y1"(설정 창 사각형 — 무인 캡처, -introaction address|code),
// -uitextdump면 그 페이지 글도 모은다. 메인스레드 전용.
// EN: Consumes the intro's settings hand-off once after Install: unless the app booted locked, opens the settings window on the
//     Server connection tab and focuses the server-address or access-code field, then logs the window rect for unattended checks.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 시작 화면 넘겨받기 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>부팅 잠금 판정과 첫 레이아웃을 기다리는 시간(초).</summary>
        const float HandoffDelaySec = 1f;
        /// <summary>잠금이 풀렸는지 보는 간격(초).</summary>
        const float LockPollSec = 0.5f;

        /// <summary>지금 잠겨 있는가(잠금 화면이 떠 있다 — locking.lockingOn).</summary>
        static bool IsLocked() => SettingsService.Current != null && SettingsService.Current.locking.lockingOn;

        /// <summary>넘겨받은 칸이 있으면 한 번 꺼내 비우고(다시 올린 씬에서 또 열지 않게) 잠시 뒤 설정 창을 연다 — Install 끝.</summary>
        static void InstallSettingsHandoff(GameManager gm, InstallContext ctx)
        {
            var target = RuntimeState.PendingSettingsHandoff;
            if (target == SettingsHandoff.None) return;
            RuntimeState.PendingSettingsHandoff = SettingsHandoff.None;
            if (gm == null || ctx == null || ctx.SettingCtrl == null)
            { Debug.LogWarning("[Handoff] 설정 창이 없어 넘겨받은 칸을 열지 못함 — " + target); return; }
            gm.StartCoroutine(OpenHandoffSoon(gm, ctx.SettingCtrl, ctx.SettingRt, target));
        }

        /// <summary>HandoffDelaySec 뒤(잠겨 있으면 풀린 뒤) '서버 연결' 탭의 그 칸에 커서를 두고, 창이 자리를 잡으면 사각형을 남긴다.</summary>
        static IEnumerator OpenHandoffSoon(GameManager gm, SettingController settingCtrl, RectTransform settingRt, SettingsHandoff target)
        {
            yield return new WaitForSecondsRealtime(HandoffDelaySec);
            if (settingCtrl == null) yield break;
            if (IsLocked())
            {
                Debug.Log("[Handoff] 잠긴 채로 시작 — 잠금을 풀면 연다: " + target);
                var poll = new WaitForSecondsRealtime(LockPollSec);   // 기다림 하나를 되풀이해 쓴다(0.5초마다 새로 만들지 않게 — C4a 검토 후속; 끝나면 스스로 다시 맞춰진다)
                while (IsLocked())
                {
                    yield return poll;
                    if (settingCtrl == null) yield break;
                }
            }
            var field = HandoffField(gm, settingRt, target);
            if (field == null) Debug.LogWarning("[Handoff] 넘겨받은 칸을 찾지 못함 — 탭만 연다: " + target);
            bool opening = !settingCtrl.SettingsOpen;
            settingCtrl.OpenAtTabFocusing((int)UISettingEnums.TabsEnum.Server, field);
            // 창을 막 열었으면 여는 애니메이션(UiTheme.WindowShowDuration)이 끝난 뒤에 사각형을 남긴다(-settingstab과 같은 이유)
            if (opening) yield return new WaitForSecondsRealtime(Layout.UiTheme.WindowShowDuration + 0.25f);
            yield return null;
            yield return null;
            Debug.Log($"[Handoff] {target} shown rect={ScreenRectOf(settingRt)}");
            DumpSettingsPage(settingRt);   // -uitextdump가 있을 때만
        }

        /// <summary>넘겨받은 칸 — 서버 주소는 InputHandler의 ServerIP 칸, 접속 코드는 서버 연결 페이지의 AccessTokenRow 입력칸. 못 찾으면 null.</summary>
        static TMP_InputField HandoffField(GameManager gm, RectTransform settingRt, SettingsHandoff target)
        {
            if (target == SettingsHandoff.ServerAddress)
            {
                var inputs = gm != null && gm.InputHandler != null ? gm.InputHandler.Inputs : null;
                int i = (int)UISettingEnums.InputEnum.ServerIP;
                return inputs != null && i < inputs.Count ? inputs[i] : null;
            }
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var row = page != null ? FindByName(page, AccessTokenRow.RowName) : null;
            var input = row != null ? FindByName(row, AccessTokenRow.InputName) : null;
            return input != null ? input.GetComponent<TMP_InputField>() : null;
        }
    }
}
