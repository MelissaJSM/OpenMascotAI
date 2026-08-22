using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Server
{
    /// <summary>SettingController의 탭 전환(탭 버튼 5종·항목별 탭·탭 버튼 상호작용) 부분(partial).</summary>
    public partial class SettingController
    {
        #region Tab Control (탭 제어)

        public void OnTabLive2D()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Live2D);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Live2D);
        }

        public void OnTabGrapic()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Graphic);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Graphic);
        }

        public void OnTabServer()
        {
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Server);

            if (!_monitoringScheduled)
            {
                _monitoringScheduled = true;
                InvokeRepeating(nameof(SendMonitoringRequest), 0f, 5f);
            }

            cycleStatus = true;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Server);
        }

        public void OnTabVoice()
        {
            OnStopServerStatus();

            // 구 GPU 매칭 게이트(로컬 전사 모델의 VRAM 검사 전제)는 서버 ASR 전환으로 삭제 —
            // 음성 탭은 항상 열리고 VAD 모델 유무만 분기한다.
            _audioModelDownloader.VoiceList.SetActive(true);
            _audioModelDownloader.VadDownloadScreen.SetActive(!RuntimeState.IsExistedVad);
            _audioModelDownloader.VadDownloadStatus.SetActive(RuntimeState.IsExistedVad);

            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Voice);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Voice);
        }

        public void OnTabEtc()
        {
            OnStopServerStatus();
            // RAG 관련 다운로드 화면 로직 삭제됨 (키워드 모델 상태 필드도 함께 사라졌다)

            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Etc);
            cycleStatus = false;


            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Etc);
        }

        /// <summary>
        /// 항목별 탭 전환 (6차) — 잠금/비밀번호/가이드/About/초기화.
        /// 이 탭들은 폴링·다운로드 같은 탭 고유 부수효과가 없어 OnTab* 5종을 따로 두는 대신
        /// 인덱스 하나로 처리한다(구조는 OnTabEtc와 동일: 서버 상태 폴링 중단 후 전환).
        /// </summary>
        public void OnTabSimple(int tabIndex)
        {
            OnStopServerStatus();

            _panelManager.TabUpdate(tabIndex);
            cycleStatus = false;

            OkButton(!cycleStatus);
            TabInteractable(tabIndex);
        }

        /// <summary>설정창을 연 뒤 특정 탭으로 이동 (트레이 진입점 — 6차).
        /// 팝업 내용이 탭으로 옮겨가면서 트레이는 '창 열고 해당 탭 선택'으로 동작한다.
        /// 이미 열려 있으면 탭만 바꾼다(토글식 OnSettings를 그대로 쓰면 닫혀버린다).</summary>
        public void OpenAtTab(int tabIndex)
        {
            if (!SettingsOpen) OnSettings();
            OnTabSimple(tabIndex);
        }

        private void TabInteractable(int value)
        {
            DebugLog.Verbose($"탭 밸류값 : {value}");
            var list = TabButtons;
            for (int i = 0, n = list.Count; i < n; i++)
            {
                list[i].interactable = i != value;
            }
            TabSelected?.Invoke(value); // NavRail 선택 마커 동기화 (W2)
        }

        #endregion
    }
}
