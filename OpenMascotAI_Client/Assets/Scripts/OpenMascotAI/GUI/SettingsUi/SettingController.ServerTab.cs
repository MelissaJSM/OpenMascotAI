// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingController.ServerTab.cs — SettingController의 서버 탭 조각(partial)
// 서버 상태 5초 폴링 시작/종료, 공인 IP 조회(api.ipify.org), '서버 적용'(Draft→Current 승격·저장·재접속 — 그 버튼은 캐릭터 앱 C5부터 숨김이라 서버 칸도
// [확인]이 저장하고 다시 연결한다(OnSettingsApply → RunCommitSideEffects); 이 경로는 씬 onClick 참조라 남는다), LLM 재시작 요청.
// 진입점: 탭 전환(.Tabs.cs)·씬 버튼 onClick·SaveController.LoadSettings(ServerSettingApply(false)).
// EN: SettingController partial for the Server tab — status polling start/stop, public-IP lookup, and the
//     'apply server settings' path (promote draft → current, save, reconnect). Entered from tab switches and scene buttons.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using TMPro;
using UnityEngine.Networking;
using OpenMascotAI.GUI;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>SettingController의 서버 탭(상태 폴링·공인 IP 조회·서버/LLM 설정 적용) 부분(partial).</summary>
    public partial class SettingController
    {
        #region Server Status Polling (서버 상태 폴링)

        /// <summary>InvokeRepeating 대상 — 서버에 모니터링(GPU 상태) 요청 1회를 보낸다. 응답은 SaveController.OnMonitoringGuiServer가 그린다.</summary>
        public void SendMonitoringRequest()
        {
            _serverClient.SendMonitoringToServer();
        }

        /// <summary>서버 탭 진입 시 5초 주기 상태 폴링 시작(멱등). 종료는 <see cref="OnStopServerStatus"/> —
        /// 시작/종료를 같은 partial에 둔다(Task 8 리뷰 M3).</summary>
        public void StartServerStatusPolling()
        {
            if (_monitoringScheduled) return;
            _monitoringScheduled = true;
            InvokeRepeating(nameof(SendMonitoringRequest), 0f, 5f);
        }

        /// <summary>상태 폴링 종료(멱등) — 다른 탭으로 전환·창 닫기·OnDestroy에서 부른다.</summary>
        public void OnStopServerStatus()
        {
            if (_monitoringScheduled)
            {
                CancelInvoke(nameof(SendMonitoringRequest));
                _monitoringScheduled = false;
                DebugLog.Verbose("모니터링 반복작업 종료");
            }
        }

        #endregion

        #region Public IP Lookup (공인 IP 조회)

        /// <summary>[내 IP] 버튼 — 공인 IP를 조회해 서버(true)/SQL(false) 입력창에 넣는다.</summary>
        public void OnClickMyIP(bool isServer)
        {
            StartCoroutine(CoFetchPublicIp(isServer));
        }

        /// <summary>공인 IP 조회 코루틴(5초 타임아웃). 성공하면 onEndEdit을 흘려 바인딩이 Draft를 갱신하게 한다(아래 주석).</summary>
        private IEnumerator CoFetchPublicIp(bool isServer)
        {
            TMP_InputField inputIP = isServer
                ? _inputHandler.Inputs[(int)UISettingEnums.InputEnum.ServerIP]
                : _inputHandler.Inputs[(int)UISettingEnums.InputEnum.SqlIP];

            inputIP.text = Loc.T("조회중..");

            using var req = UnityWebRequest.Get("https://api.ipify.org");
            req.timeout = 5; 
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                inputIP.text = Loc.T("조회실패");   // 표시만 — Draft에는 흘리지 않는다
                yield break;
            }

            var ip = req.downloadHandler.text.Trim();
            inputIP.text = ip;
            // TMP_InputField.text 대입은 onValueChanged만 발화하고 onEndEdit은 발화하지 않는데,
            // 서버 IP 바인딩(InputWidget)은 onEndEdit에만 걸려 있어 조회값이 Draft에 반영되지
            // 않았다 — 이후 '서버 적용'/'확인'이 옛 주소로 재접속·저장하는 회귀(감사 D1).
            // 사용자가 직접 입력을 마친 것과 같은 경로로 흘려 바인딩이 Active.server.ip를 갱신하게 한다.
            // (InputHandler.HandleInput은 선택 오브젝트가 입력창이 아니면 즉시 반환하므로 무해.)
            inputIP.onEndEdit.Invoke(ip);
        }

        #endregion

        #region Server Settings Apply (서버 설정 적용)

        /// <summary>구 MySQL 설정 적용 — 지금은 no-op(씬 onClick 참조 유지용).</summary>
        public void MySqlApplySettings(bool isApply)
        {
            // MySQL 직접 접근 제거(2026-08-07)로 5필드 배선 제거 —
            // 씬(버튼 onClick)에서 참조 중이므로 메서드 자체는 no-op으로 유지 (씬 정리는 사용자가 추후 에디터에서)
        }
        
        /// <summary>isApply=false: 저장값을 서버 입력창에 표시(LoadSettings 경로). true: '서버 적용' 버튼(씬 onClick — 캐릭터 앱 C5부터 그 줄은 숨김, Settings/SettingLevels)
        /// — Draft(IP·포트·접속 토큰)를 Current로 승격·저장하고 즉시 재접속한다(토큰 입력칸 표시는 바인딩 LoadAll이 맡는다). 지금 서버 칸은 [확인]이 저장한다.</summary>
        public void ServerSettingApply(bool isApply)
        {
            _inputHandler.SetserverIP(isApply);
            _inputHandler.SetserverPort(isApply);
            if (isApply)
            {
                // '서버 적용'은 즉시 확정 경로(구 동작: SetserverIP(true)가 미러+PlayerPrefs에 즉시 기록,
                // 취소와 무관하게 유지) — 입력 바인딩이 Draft(Active)에 써 둔 값을 Current로 승격·저장한
                // 뒤 재접속한다. ServerClient.BuildUrlsFromSettings는 Current.server를 읽으므로,
                // 승격을 건너뛰면 설정창이 열려 있는 동안 입력한 새 주소가 아니라 옛 주소로
                // 조용히 재접속하는 결함이 생긴다.
                // 부수효과: OnSettingsApply의 재접속 게이트(prevIp 비교)가 같은 값을 보게 되어
                // '서버 적용' 후 확인 시 이중 재접속(Task 11 리뷰 M2)도 함께 해소된다.
                var active = OpenMascotAI.Settings.SettingsService.Active;
                var cur = OpenMascotAI.Settings.SettingsService.Current;
                cur.server.ip = active.server.ip;
                cur.server.port = active.server.port;
                // 접속 토큰(보안 S2 2단계)도 같은 즉시 확정 경로 — 같은 카드의 입력칸이 Draft에 써 둔 값을 승격·저장한 뒤 재접속한다.
                cur.server.accessToken = active.server.accessToken;
                OpenMascotAI.Settings.SettingsService.Save();

                _serverClient.ApplyServerSettingsAndReconnect();
            }
        }

        /// <summary>서버에 LLM 재시작 요청을 보낸다(서버 탭 버튼).</summary>
        public void ServerLlmSettingApply()
        {
            _serverClient.SendRestartingToServer();
        }

        #endregion
    }
}
