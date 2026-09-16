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

        public void OnClickMyIP(bool isServer)
        {
            StartCoroutine(CoFetchPublicIp(isServer));
        }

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

        public void MySqlApplySettings(bool isApply)
        {
            // MySQL 직접 접근 제거(2026-08-07)로 5필드 배선 제거 —
            // 씬(버튼 onClick)에서 참조 중이므로 메서드 자체는 no-op으로 유지 (씬 정리는 사용자가 추후 에디터에서)
        }
        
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
                OpenMascotAI.Settings.SettingsService.Save();

                _serverClient.ApplyServerSettingsAndReconnect();
            }
        }

        public void ServerLlmSettingApply()
        {
            _serverClient.SendRestartingToServer();
        }

        #endregion
    }
}
