using System.Collections.Generic;
using OpenMascotAI.Characters;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI
{
    /// <summary>UiRuntimeBootstrap의 설정창 탭 배선 — NavRail 14탭 전환과 탭별 위젯(가이드·초기화·업데이트·디버그·자비스·잠금·비밀번호·캡처) 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// NavRail 탭 버튼 14개(= TabsEnum) 배선. 씬 실측 경로 SettingPanel/NavRail/NavButtons.
        /// 자식 순서는 SettingTabOrderBaker.Order가 정하며 그 순서가 곧 TabsEnum 값이다.
        /// NavButtons에는 그룹 구분선도 자식으로 섞여 있으므로 **Button을 가진 자식만** 센다 —
        /// 그래야 i번째 버튼이 TabsEnum i번 탭이 된다.
        ///
        /// tabButtons 리스트 자체는 T6이 이미 직렬화했지만(씬 YAML 실측 5건),
        /// 재대입해도 동일 참조라 무해하고 "탭 버튼의 권위 있는 출처는 NavRail"이라는
        /// 계약을 코드에 남긴다 — 씬 리스트가 드리프트해도 여기서 복구된다.
        /// onClick 리스너는 직렬화되지 않으므로(씬 실측: m_PersistentCalls 전부 빈 배열)
        /// 여기서 새로 붙이는 것이 유일한 배선이다.
        ///
        /// 선택 마커 동기화는 SettingController.TabSelected 단일 경로 — 발화점이
        /// TabInteractable(OnTab* 5종 + OnSettings 초기화의 공통 경유점)이라 프로그램적
        /// 탭 전환에도 마커가 따라온다. 초기 선택(Live2D)은 NavRailSelection.OnEnable이
        /// Select(0)으로 수행하므로 여기서 별도 호출하지 않는다.
        /// </summary>
        static void WireNavRail(RectTransform settingRt, SettingController settingCtrl)
        {
            if (settingRt == null) return;
            if (settingCtrl == null)
            {
                Debug.LogError("[UiBootstrap] SettingController 미발견 — NavRail 탭 배선 생략 "
                               + "(설정창 탭 전환 불능)");
                return;
            }

            var navRail = settingRt.Find("NavRail");
            var navButtonsRoot = navRail != null ? navRail.Find("NavButtons") : null;
            if (navButtonsRoot == null)
            {
                Debug.LogError("[UiBootstrap] SettingPanel/NavRail/NavButtons 미발견 — "
                               + "탭 배선 생략 (설정창 탭 전환 불능)");
                return;
            }

            var buttons = new List<Button>(navButtonsRoot.childCount);
            for (int i = 0; i < navButtonsRoot.childCount; i++)
            {
                var btn = navButtonsRoot.GetChild(i).GetComponent<Button>();
                if (btn != null) buttons.Add(btn);
            }
            if (buttons.Count != TabCount)
            {
                Debug.LogError($"[UiBootstrap] NavRail 탭 버튼 {buttons.Count}개 (기대 {TabCount}) — "
                               + "탭 배선 생략 (인덱스 어긋남이 엉뚱한 탭을 여는 것보다 안전)");
                return;
            }

            settingCtrl.ReplaceTabButtons(buttons);
            for (int i = 0; i < buttons.Count; i++)
            {
                int idx = i; // 클로저 캡처 고정
                buttons[i].onClick.AddListener(() => InvokeTab(settingCtrl, idx));
            }

            var selection = navRail.GetComponent<NavRailSelection>();
            if (selection != null) settingCtrl.TabSelected += selection.Select;
            else Debug.LogWarning("[UiBootstrap] NavRail에 NavRailSelection 없음 — 선택 마커 동기화 생략");
        }

        /// <summary>
        /// 탭 인덱스 → SettingController.OnTab*.
        ///
        /// 숫자가 아니라 TabsEnum으로 분기한다 — 탭 순서는 SettingTabOrderBaker.Order가
        /// 정하고 enum 값이 그걸 따라 움직이므로, 여기에 숫자를 적어 두면 재배치 때마다
        /// 조용히 엉뚱한 탭을 여는 두 번째 정의가 된다.
        /// 나머지 탭은 고유 부수효과가 없어 인덱스 하나로 처리한다(6차).
        /// </summary>
        static void InvokeTab(SettingController sc, int index)
        {
            switch ((UISettingEnums.TabsEnum)index)
            {
                case UISettingEnums.TabsEnum.Live2D:  sc.OnTabLive2D(); break;
                case UISettingEnums.TabsEnum.Graphic: sc.OnTabGrapic(); break;
                case UISettingEnums.TabsEnum.Server:  sc.OnTabServer(); break;
                case UISettingEnums.TabsEnum.Voice:   sc.OnTabVoice(); break;
                case UISettingEnums.TabsEnum.Etc:     sc.OnTabEtc(); break;
                default: sc.OnTabSimple(index); break;
            }
        }

        /// <summary>NavRail 탭 개수 — UISettingEnums.TabsEnum과 같아야 한다.</summary>
        static readonly int TabCount = System.Enum.GetValues(typeof(UISettingEnums.TabsEnum)).Length;

        /// <summary>트레이 → 설정창 해당 탭 (6차). 잠금 중에는 차단(기존 가드 유지).</summary>
        static void OpenTab(SettingController sc, System.Func<bool> unlocked, UISettingEnums.TabsEnum tab)
        {
            if (!unlocked() || sc == null) return;
            sc.OpenAtTab((int)tab);
        }

        /// <summary>
        /// 가이드 탭 본문 생성 (6차). 본문은 GuideViewer가 코드로 들고 있는 정적 섹션이라
        /// 씬에 굽지 않고 런타임에 그린다(채팅 행·컨텍스트 메뉴와 같은 성격).
        /// </summary>
        static void BuildGuideTab(RectTransform settingRt)
        {
            var content = settingRt.Find("ContentArea/Guide/Viewport/Content");
            if (content == null)
            {
                Debug.LogWarning("[UiBootstrap] 가이드 탭 Content 미발견 — 본문 생성 생략");
                return;
            }
            if (content.childCount > 0) return; // 이미 생성됨(중복 기동 방어)
            var font = FindFontIn(settingRt);
            // 6차 F15: 본문을 깃북에서 받아 그린다 — 문서를 고치면 재빌드 없이 반영된다.
            // 네트워크 실패 시 캐시 → 내장 요약본으로 스스로 폴백하므로 탭이 비지 않는다.
            GuideDocument.Load((RectTransform)content, font);
            Debug.Log("[UiBootstrap] 가이드 탭 — 깃북 문서 로드 시작");
        }

        /// <summary>
        /// 초기화 탭 배선. '초기화'는 팝업 대신 **같은 탭 안의 확인 카드**(베이크: ResetTabBaker)를
        /// 연다 — 잠금 탭과 같은 방식이다. 되돌릴 수 없는 동작이라 확인 단계 자체는 유지한다.
        ///
        /// 전에는 AlartDimmerReset 팝업을 띄웠다. 팝업 내용을 탭으로 옮길 수 없다는 제약 때문이었는데,
        /// 잠금 탭이 '옮기는 대신 카드를 새로 만드는' 방법으로 이미 우회한 것을 초기화에도 적용했다.
        /// 팝업 자체는 씬에 남는다(CharacterUiBaker가 복제 원본·외관 기준으로 쓴다).
        /// </summary>
        static void WireResetTab(RectTransform settingRt, ProgramRebooter rebooter)
        {
            var page = settingRt.Find("ContentArea/Reset");
            if (page == null)
            { Debug.LogWarning("[UiBootstrap] 초기화 탭 미발견 — 버튼 배선 생략"); return; }
            Transform row = null;
            foreach (var t in page.GetComponentsInChildren<Transform>(true))
                if (t.name == "ResetRow") { row = t; break; }
            var btn = row != null ? row.GetComponentInChildren<Button>(true) : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 초기화 탭 ResetRow/버튼 미발견 — 초기화 불능"); return; }
            if (rebooter == null)
            { Debug.LogError("[UiBootstrap] ProgramRebooter 미발견 — 초기화 버튼 죽음"); return; }

            var confirm = FindByName(page, "ConfirmCard");
            var ok = FindByName(page, "ConfirmOk")?.GetComponent<Button>();
            var cancel = FindByName(page, "ConfirmCancel")?.GetComponent<Button>();
            if (confirm == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] 초기화 탭 확인 카드 결손(ResetTabBaker 재실행 필요) — " +
                               $"카드 {confirm != null}, 확인 {ok != null}, 취소 {cancel != null}");
                return;   // 확인 없이 초기화되는 배선은 만들지 않는다
            }

            var confirmGo = confirm.gameObject;
            confirmGo.SetActive(false);
            btn.onClick.AddListener(() => confirmGo.SetActive(true));
            cancel.onClick.AddListener(() => confirmGo.SetActive(false));
            ok.onClick.AddListener(() =>
            {
                confirmGo.SetActive(false);
                rebooter.OnReset();   // 설정 되돌리기 + IntroScene 재시작
            });
            Debug.Log("[UiBootstrap] 초기화 탭 배선 완료 (인라인 확인 카드)");
        }

        /// <summary>설정창 '업데이트' 탭(베이크: UpdateTabBaker) 배선 — 버전 표시·최신 확인·지금 업데이트(재시작). 토글은 SettingsBindingInstaller.</summary>
        static void WireUpdateTab(RectTransform settingRt, GameObject host, System.Action restart)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Update") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 업데이트 탭 미발견 — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.UpdateTabController>();
            ctrl.Bind(page, restart);
        }

        /// <summary>
        /// 설정창 '사운드' 탭(베이크: SoundTabBaker) 배선 — 출력 장치·볼륨·소리 테스트. 마이크 행은 설치기가 묶는다.
        /// 설치기 생성 뒤·첫 LoadAll 전에 부른다: 탭 바인딩이 그 LoadAll을 타야 부팅 때 저장된 볼륨·출력 장치가 적용된다.
        /// 탭 페이지가 없거나 Bind가 실패하면(SoundTabBaker 미실행 등) 여기서 직접 한 번 적용해 저장된 지정이 죽지 않게 한다.
        /// </summary>
        static void WireSoundTab(GameManager gm, GameObject host, RectTransform settingRt, SettingsUi.SettingsBindingInstaller bindings)
        {
            // 부팅 첫 LoadAll보다 먼저다(호출자 주석 참고) — 이 시점엔 SettingsService.Draft가 아직 없어(설정창을 아직
            // 연 적이 없다) Current에 바로 써도 안전하다. 여기서 채택한 값이 곧 이어질 LoadAll·바인딩이 읽는 값이 된다.
            OpenMascotAI.AudioBridge.SoundOutputApplier.AdoptPersistedRouteOnce();

            var page = settingRt != null ? settingRt.Find("ContentArea/Sound") : null;
            bool bound = false;
            if (page == null)
                Debug.LogWarning("[UiBootstrap] 사운드 탭 미발견(SoundTabBaker 미실행?) — 배선 생략");
            else
            {
                var ctrl = host.AddComponent<SettingsUi.SoundTabController>();
                bound = ctrl.Bind(page, bindings);
                if (!bound) Object.Destroy(ctrl);
                else Debug.Log("[UiBootstrap] 사운드 탭 배선 완료");
            }
            if (!bound)
            {
                // 탭 UI가 없어도 저장된 출력 장치·볼륨은 부팅 때 한 번은 실제로 적용해야 한다
                // (SettingsService.EnsureInitialized는 위 Install(gm)에서 이미 끝났다).
                OpenMascotAI.AudioBridge.SoundOutputApplier.ApplyVolume(OpenMascotAI.Settings.SettingsService.Current.sound.volume);
                OpenMascotAI.AudioBridge.SoundOutputApplier.ApplyDevice(OpenMascotAI.Settings.SettingsService.Current.sound.outputDeviceId);
            }
        }

        /// <summary>설정창 '디버그' 탭(베이크: DebugTabBaker) 배선 — 성능/캐릭터/윈도우·입력 값과 로그 버퍼(필터·복사·지우기). 탭 활성 중에만 갱신.</summary>
        static void WireDebugTab(RectTransform settingRt, GameObject host, CharacterHost charHost,
            CharacterScreenBoundsProvider bounds, CharacterHitService hit, CharacterScaleController scaleCtrl, TransparentApp app)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Debug") : null;
            if (page == null) { Debug.LogWarning("[UiBootstrap] 디버그 탭 미발견 — 배선 생략"); return; }
            var ctrl = host.AddComponent<SettingsUi.DebugTabController>();
            ctrl.Bind(page, charHost, bounds, hit, scaleCtrl, app);
        }

        /// <summary>
        /// 잠금 탭 배선 (6차 F10). '잠금 활성화'는 팝업 대신 **같은 탭 안의 확인 카드**를
        /// 연다(사용자 요청: 버튼 아래 빈 영역을 쓰자). 팝업(AlartDimmerLock)의 문구·버튼은
        /// 프리팹 내부라 옮길 수 없어 확인 카드는 새로 만든 것이고, 씬의 팝업 열기 배선은
        /// 에디터에서 제거했다.
        /// </summary>
        static void WireLockTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Lock");
            if (page == null) { Debug.LogWarning("[UiBootstrap] 잠금 탭 미발견 — 배선 생략"); return; }
            var confirm = FindByName(page, "ConfirmCard");
            var lockOn = FindByName(page, "LockOn");
            var ok = FindByName(page, "ConfirmOk");
            var cancel = FindByName(page, "ConfirmCancel");
            if (confirm == null || lockOn == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] 잠금 탭 구성 결손 — 확인카드 {confirm != null}, " +
                               $"잠금버튼 {lockOn != null}, 확인 {ok != null}, 취소 {cancel != null}");
                return;
            }
            var confirmGo = confirm.gameObject;
            confirmGo.SetActive(false);
            var lockBtn = lockOn.GetComponent<Button>();
            var okBtn = ok.GetComponent<Button>();
            var cancelBtn = cancel.GetComponent<Button>();
            if (lockBtn == null || okBtn == null || cancelBtn == null)
            { Debug.LogError("[UiBootstrap] 잠금 탭 버튼 컴포넌트 결손"); return; }

            lockBtn.onClick.AddListener(() => confirmGo.SetActive(true));
            cancelBtn.onClick.AddListener(() => confirmGo.SetActive(false));
            okBtn.onClick.AddListener(() =>
            {
                confirmGo.SetActive(false);
                // LockManagement(true)가 잠금 패널 표시·설정창 닫기·상태 저장을 모두 한다.
                if (lockCtrl != null) lockCtrl.LockManagement(true);
            });
            Debug.Log("[UiBootstrap] 잠금 탭 — 인라인 확인 배선 완료");
        }

        /// <summary>
        /// 비밀번호 탭 배선 (6차 F10). 팝업의 확인 버튼(Bottom)은 프리팹 내부라 못 옮겨
        /// 탭에 '변경' 버튼을 새로 만들었다 — 그게 없어서 비밀번호를 바꿀 수 없었다.
        /// </summary>
        static void WirePasswordTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Password");
            if (page == null) { Debug.LogWarning("[UiBootstrap] 비밀번호 탭 미발견 — 배선 생략"); return; }
            var apply = FindByName(page, "PasswordApplyButton");
            var btn = apply != null ? apply.GetComponent<Button>() : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 비밀번호 '변경' 버튼 미발견 — 변경 불능"); return; }
            if (lockCtrl == null)
            { Debug.LogError("[UiBootstrap] LockController 미발견 — 비밀번호 변경 배선 실패"); return; }
            btn.onClick.AddListener(lockCtrl.LockPasswordChanger);
            Debug.Log("[UiBootstrap] 비밀번호 탭 — '변경' 버튼 배선 완료");
        }

        /// <summary>
        /// 스크린샷 포함 토글 배선 (6차 F16). 씬 UnityEvent 대신 런타임 배선을 쓰는 이유는
        /// 이 토글이 6차에 코드로 만들어진 것이라 씬 저작 배선이 없기 때문이다.
        /// </summary>
        static void WireCaptureToggle(RectTransform settingRt, ToggleManager toggleManager)
        {
            var row = FindByName(settingRt, "IsCaptureVisible");
            var toggle = row != null ? row.GetComponent<Toggle>() : null;
            if (toggle == null)
            { Debug.LogWarning("[UiBootstrap] 캡처 토글(IsCaptureVisible) 미발견 — 배선 생략"); return; }
            if (toggleManager == null)
            { Debug.LogError("[UiBootstrap] ToggleManager 미발견 — 캡처 토글이 죽는다"); return; }
            toggle.onValueChanged.AddListener(_ => toggleManager.IsCaptureVisibleController(true));
            Debug.Log("[UiBootstrap] 스크린샷 포함 토글 배선 완료");
        }
    }
}
