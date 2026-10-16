// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingController.Tabs.cs — SettingController의 탭 전환 조각(partial)
// OnTab*(고유 부수효과가 있는 5탭)·OnTabSimple(그 외)·OpenTab(단일 진입점)·OpenAtTab(창 열고 이동)·OpenAtTabRevealing(창 열고 이동한 뒤 카드까지
// 스크롤 — 합친 탭 안의 옛 탭 자리)·OpenAtTabFocusing(창 열고 이동한 뒤 입력칸에 커서 — 시작 화면의 넘겨주기)·TabInteractable(버튼 잠금+TabSelected 발화).
// 호출처: NavRail 버튼(UiRuntimeBootstrap.Tabs)·트레이 메뉴(UiRuntimeBootstrap.Tray)·자비스 open_tab(JarvisHost.Tools)·시작 화면 넘겨받기(UiRuntimeBootstrap.Handoff).
// EN: SettingController partial for tab switching — per-tab handlers with side effects (polling, voice list),
//     OpenTab as the single entry point, OpenAtTab/OpenAtTabRevealing for tray/Jarvis, and TabInteractable which locks the active button.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
using OpenMascotAI.Diagnostics;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>SettingController의 탭 전환(탭 버튼 5종·항목별 탭·탭 버튼 상호작용) 부분(partial).</summary>
    public partial class SettingController
    {
        #region Tab Control (탭 제어)

        /// <summary>캐릭터 탭 — 서버 폴링을 멈추고 페이지 전환·확인 버튼 활성·탭 버튼 잠금.</summary>
        public void OnTabLive2D()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Live2D);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Live2D);
        }

        /// <summary>그래픽 탭 — 서버 폴링을 멈추고 페이지 전환.</summary>
        public void OnTabGrapic()
        {
            OnStopServerStatus();
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Graphic);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Graphic);
        }

        /// <summary>서버 탭 — 페이지 전환 후 5초 상태 폴링 시작. cycleStatus=true라 확인 버튼이 잠긴다(서버 탭은 '서버 적용' 버튼이 확정 경로).</summary>
        public void OnTabServer()
        {
            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Server);
            StartServerStatusPolling();

            cycleStatus = true;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Server);
        }

        /// <summary>음성 탭 — 서버 폴링을 멈추고 VAD 모델 유무에 따라 다운로드 화면/상태를 고른 뒤 페이지 전환.</summary>
        public void OnTabVoice()
        {
            OnStopServerStatus();

            // 구 GPU 매칭 게이트(로컬 전사 모델의 VRAM 검사 전제)는 서버 ASR 전환으로 삭제 —
            // 음성 탭은 항상 열리고 VAD 모델 유무만 분기한다.
            _audioModelDownloader.VoiceList.SetActive(true);
            // 말 시작·끝 감지 파일 카드는 단계 표지가 붙을 수 있는 줄(스펙 §4-5) — 단계가 숨긴 동안 덮어 켜지 않게 SetContext로(C1 검토 후속 M6)
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadScreen, !RuntimeState.IsExistedVad);
            SettingLevelTag.SetContext(_audioModelDownloader.VadDownloadStatus, RuntimeState.IsExistedVad);

            _panelManager.TabUpdate((int)UISettingEnums.TabsEnum.Voice);
            cycleStatus = false;
            OkButton(!cycleStatus);
            TabInteractable((int)UISettingEnums.TabsEnum.Voice);
        }

        /// <summary>기타 탭 — 서버 폴링을 멈추고 페이지 전환.</summary>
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
        /// 항목별 탭 전환 (6차) — 자비스/잠금/업데이트/도움말/정보/개발자 도구.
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

        /// <summary>
        /// 탭 인덱스 → OnTab* — 탭 전환의 단일 진입점(NavRail 클릭·트레이·자비스 공용).
        /// 숫자가 아니라 TabsEnum으로 분기한다 — 탭 순서는 SettingTabOrderBaker.Order가 정하고 enum 값이 따라 움직인다.
        /// 고유 부수효과(서버 탭 상태 폴링·음성 탭 목록 표시)가 있는 탭을 OnTabSimple로 열면 그 부수효과가 빠진다 —
        /// 자비스 open_tab이 그 경로라 서버 그래픽카드 카드가 "서버 연결 후 표시됩니다"에 머물렀다(2026-09-14).
        /// </summary>
        public void OpenTab(int tabIndex)
        {
            switch ((UISettingEnums.TabsEnum)tabIndex)
            {
                case UISettingEnums.TabsEnum.Live2D:  OnTabLive2D(); break;
                case UISettingEnums.TabsEnum.Graphic: OnTabGrapic(); break;
                case UISettingEnums.TabsEnum.Server:  OnTabServer(); break;
                case UISettingEnums.TabsEnum.Voice:   OnTabVoice(); break;
                case UISettingEnums.TabsEnum.Etc:     OnTabEtc(); break;
                default: OnTabSimple(tabIndex); break;
            }
        }

        /// <summary>
        /// 설정창을 열거나, 이미 열려 있으면 닫지 않고 맨 앞으로 가져오기만 한다(자비스 open_settings, D32) — 토글식 OnSettings를 그대로 부르면
        /// 열려 있던 창이 닫히는데 자비스는 "열었어요"라고 했다. 새로 열었으면 true, 원래 열려 있었으면 false.
        /// </summary>
        public bool OpenOrFocus()
        {
            if (!SettingsOpen) { OnSettings(); return true; }
            var panel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel] : null;
            var win = panel != null ? panel.GetComponent<OpenMascotAI.GUI.Window.DraggableWindow>() : null;
            if (win != null) win.BringToFront();
            return false;
        }

        /// <summary>설정창을 연 뒤 특정 탭으로 이동 (트레이·자비스 진입점 — 6차).
        /// 팝업 내용이 탭으로 옮겨가면서 트레이는 '창 열고 해당 탭 선택'으로 동작한다.
        /// 이미 열려 있으면 탭만 바꾼다(토글식 OnSettings를 그대로 쓰면 닫혀버린다).</summary>
        public void OpenAtTab(int tabIndex)
        {
            if (!SettingsOpen) OnSettings();
            OpenTab(tabIndex);
        }

        /// <summary>
        /// OpenAtTab 뒤 그 탭 페이지의 카드(cardId — 페이지 Viewport/Content의 직계 자식 이름)가 보이게 스크롤한다 — 2026-10 탭 재구성으로 옛 탭이
        /// 합친 탭의 카드가 된 자리(잠금 탭 '비밀번호 바꾸기', 일반 탭 맨 아래 '설정 초기화', 스펙 2026-10-16 character-app-ui §2-4). cardId가 비면
        /// OpenAtTab과 같다. 스크롤은 페이지 전환·레이아웃이 반영된 두 프레임 뒤(그 사이 다른 탭으로 갔으면 하지 않는다).
        /// </summary>
        public void OpenAtTabRevealing(int tabIndex, string cardId)
        {
            OpenAtTab(tabIndex);
            if (!string.IsNullOrEmpty(cardId) && isActiveAndEnabled) StartCoroutine(RevealCardSoon(tabIndex, cardId));
        }

        /// <summary>두 프레임 뒤 그 탭이 그대로면 카드를 스크롤해 보인다(Widgets.InlineConfirmCard.Reveal — 최소한만 움직인다).</summary>
        IEnumerator RevealCardSoon(int tabIndex, string cardId)
        {
            yield return null;
            yield return null;
            if (CurrentTab != tabIndex || _panelManager == null || _panelManager.Tabs == null || tabIndex >= _panelManager.Tabs.Count) yield break;
            var page = _panelManager.Tabs[tabIndex];
            var card = page != null ? page.transform.Find("Viewport/Content/" + cardId) as RectTransform : null;
            if (card != null) OpenMascotAI.GUI.Widgets.InlineConfirmCard.Reveal(card);
        }

        /// <summary>
        /// OpenAtTab 뒤 그 탭의 입력칸(field)에 커서를 둔다 — 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기]의 넘겨받기(스펙 2026-10-16 character-app-ui §8-5).
        /// 페이지 전환·레이아웃이 반영된 두 프레임 뒤 칸이 보이게 스크롤하고(최소한만) 고른 뒤 입력을 켠다(그 사이 다른 탭으로 갔거나 칸이 숨었으면 하지 않는다).
        /// field가 없으면 OpenAtTab과 같다.
        /// </summary>
        public void OpenAtTabFocusing(int tabIndex, TMPro.TMP_InputField field)
        {
            OpenAtTab(tabIndex);
            if (field != null && isActiveAndEnabled) StartCoroutine(FocusFieldSoon(tabIndex, field));
        }

        /// <summary>두 프레임 뒤 그 탭이 그대로이고 칸이 보이면 칸을 보이게 스크롤하고 커서를 둔다.</summary>
        IEnumerator FocusFieldSoon(int tabIndex, TMPro.TMP_InputField field)
        {
            yield return null;
            yield return null;
            if (CurrentTab != tabIndex || field == null || !field.gameObject.activeInHierarchy) yield break;
            OpenMascotAI.GUI.Widgets.InlineConfirmCard.Reveal(field.transform as RectTransform);
            field.Select();
            field.ActivateInputField();
        }

        /// <summary>선택된 탭 버튼만 비활성(눌린 표시)으로 두고 TabSelected를 발화한다 — 모든 탭 전환과 OnSettings 초기화가 지나는 공통 경유점.
        /// 하단 줄(확인·취소 표시·잠금 이유·미저장 표시)도 여기서 탭에 맞춘다(C3·C16).</summary>
        private void TabInteractable(int value)
        {
            CurrentTab = value;
            DebugLog.Verbose($"탭 밸류값 : {value}");
            var list = TabButtons;
            for (int i = 0, n = list.Count; i < n; i++)
            {
                list[i].interactable = i != value;
            }
            TabSelected?.Invoke(value); // NavRail 선택 마커 동기화 (W2)
            RefreshSaveStatus();        // 서버 탭 잠금 이유·저장할 것 없는 탭의 버튼 숨김
        }

        #endregion
    }
}
