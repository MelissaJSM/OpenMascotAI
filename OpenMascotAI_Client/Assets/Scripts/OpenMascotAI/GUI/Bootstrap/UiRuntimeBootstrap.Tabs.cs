// ──────────────────────────────────────────────────────────────────────────────
// GUI/Bootstrap/UiRuntimeBootstrap.Tabs.cs
// UiRuntimeBootstrap의 설정창 탭 조각 — NavRail 버튼 11개(TabsEnum) onClick 배선과 탭별 위젯 배선
// (도움말 본문·'설정 초기화' 확인 카드·업데이트·소리·마이크의 스피커 카드·개발자 도구·잠금(기본 비밀번호 안내·부팅 시 잠금 스위치·비밀번호 바꾸기)·
// 서버 재부팅 확인 카드·캡처 토글·그래픽 탭 다이나믹 해상도 안내·설명서 버튼). Install()이 부른다. 2026-10 탭 재구성(스펙 2026-10-16
// character-app-ui §2-5)으로 사운드 카드는 소리·마이크(Voice) 페이지, 비밀번호 카드는 잠금 페이지, 초기화 카드는 일반(Etc) 페이지 맨 아래에 있다.
// EN: Settings-tab slice — wires the 11 NavRail buttons (TabsEnum) and the per-tab widgets (help body, reset confirm card, update,
//     speaker card, developer tools, lock incl. password change, server-reboot confirm card, capture toggle, dynamic-resolution
//     hint on the graphics tab). Called from Install().
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Characters;
using OpenMascotAI.Live2D;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Windows;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Guide;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Lock;
using OpenMascotAI.Windows.Process;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.GUI.Bootstrap
{
    /// <summary>UiRuntimeBootstrap의 설정창 탭 배선 — NavRail 11탭 전환과 탭별 위젯(도움말·설정 초기화·업데이트·스피커 카드·개발자 도구·잠금·비밀번호·서버 재부팅 확인 카드·캡처) 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// NavRail 탭 버튼 11개(= TabsEnum) 배선. 씬 실측 경로 SettingPanel/NavRail/NavButtons.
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
                buttons[i].onClick.AddListener(() => settingCtrl.OpenTab(idx));
            }

            var selection = navRail.GetComponent<NavRailSelection>();
            if (selection != null) settingCtrl.TabSelected += selection.Select;
            else Debug.LogWarning("[UiBootstrap] NavRail에 NavRailSelection 없음 — 선택 마커 동기화 생략");
        }

        /// <summary>NavRail 탭 개수 — UISettingEnums.TabsEnum과 같아야 한다.</summary>
        static readonly int TabCount = System.Enum.GetValues(typeof(UISettingEnums.TabsEnum)).Length;

        /// <summary>
        /// 트레이 → 설정창 해당 탭 (6차). revealCard가 있으면 그 카드가 보이게 스크롤한다 — 합친 탭 안의 옛 탭 자리(비밀번호 바꾸기·설정 초기화,
        /// 스펙 2026-10-16 character-app-ui §2-4). 잠금 중에는 차단(기존 가드 유지).
        /// </summary>
        static void OpenTab(SettingController sc, System.Func<bool> unlocked, UISettingEnums.TabsEnum tab, string revealCard = null)
        {
            if (!unlocked() || sc == null) return;
            sc.OpenAtTabRevealing((int)tab, revealCard);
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
        /// '설정 초기화' 카드 배선. [초기화]는 팝업 대신 **같은 탭 안의 확인 카드**를 연다 — 잠금 탭과 같은 방식이다.
        /// 되돌릴 수 없는 동작이라 확인 단계 자체는 유지한다. 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-2)으로 옛 초기화 탭의 두 카드가
        /// '일반' 탭 맨 아래 빨간 카드(SettingsLayoutSpec.ResetCardId)와 그 확인 카드(ResetConfirmCardId)가 됐다 — 이름은 페이지 전체가 아니라
        /// 그 두 카드 안에서 찾는다(일반 탭에는 다른 줄이 많다).
        ///
        /// 전에는 AlartDimmerReset 팝업을 띄웠다. 팝업 내용을 탭으로 옮길 수 없다는 제약 때문이었는데,
        /// 잠금 탭이 '옮기는 대신 카드를 새로 만드는' 방법으로 이미 우회한 것을 초기화에도 적용했다.
        /// 팝업 자체는 씬에 남는다(CharacterUiBaker가 복제 원본·외관 기준으로 쓴다).
        /// </summary>
        static void WireResetTab(RectTransform settingRt, ProgramRebooter rebooter)
        {
            var content = settingRt.Find("ContentArea/" + OpenMascotAI.Settings.SettingsLayoutSpec.ResetPage + "/Viewport/Content");
            var card = content != null ? content.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ResetCardId) : null;
            if (card == null)
            { Debug.LogWarning("[UiBootstrap] '설정 초기화' 카드 미발견(SettingsLayoutBaker 미실행?) — 버튼 배선 생략"); return; }
            var row = FindByName(card, "ResetRow");
            var btn = row != null ? row.GetComponentInChildren<Button>(true) : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] '설정 초기화' 카드 ResetRow/버튼 미발견 — 초기화 불능"); return; }
            if (rebooter == null)
            { Debug.LogError("[UiBootstrap] ProgramRebooter 미발견 — 초기화 버튼 죽음"); return; }

            var confirm = content.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ResetConfirmCardId);
            var ok = confirm != null ? FindByName(confirm, "ConfirmOk")?.GetComponent<Button>() : null;
            var cancel = confirm != null ? FindByName(confirm, "ConfirmCancel")?.GetComponent<Button>() : null;
            if (confirm == null || ok == null || cancel == null)
            {
                Debug.LogError($"[UiBootstrap] '설정 초기화' 확인 카드 결손(SettingsLayoutBaker 재실행 필요) — " +
                               $"카드 {confirm != null}, 확인 {ok != null}, 취소 {cancel != null}");
                return;   // 확인 없이 초기화되는 배선은 만들지 않는다
            }

            var confirmGo = confirm.gameObject;
            confirmGo.SetActive(false);
            // 확인 카드는 긴 일반 탭의 맨 끝이라 켜기만 하면 보이는 곳 아래에 열려 [초기화]가 아무 일도 안 하는 것처럼 보였다 — 켜고 보이게 스크롤한다
            // (서버 다시 시작 확인 카드와 같은 InlineConfirmCard.Show, C2 검토 후속 I1)
            btn.onClick.AddListener(() => InlineConfirmCard.Show(confirmGo));
            cancel.onClick.AddListener(() => confirmGo.SetActive(false));
            ok.onClick.AddListener(() =>
            {
                confirmGo.SetActive(false);
                rebooter.OnReset();   // 설정 되돌리기 + IntroScene 재시작
            });
            Debug.Log("[UiBootstrap] '설정 초기화' 카드 배선 완료 (일반 탭 맨 아래, 인라인 확인 카드)");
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
        /// 설정창 '소리·마이크' 탭의 스피커 카드(OutputCard — 옛 사운드 탭, 2026-10 탭 재구성으로 Voice 페이지 맨 위) 배선 — 출력 장치·볼륨·소리 테스트.
        /// 마이크 행은 설치기가 묶는다. 설치기 생성 뒤·첫 LoadAll 전에 부른다: 탭 바인딩이 그 LoadAll을 타야 부팅 때 저장된 볼륨·출력 장치가 적용된다.
        /// 페이지가 없거나 Bind가 실패하면(카드 결손 등) 여기서 직접 한 번 적용해 저장된 지정이 죽지 않게 한다.
        /// </summary>
        static void WireSoundTab(GameManager gm, GameObject host, RectTransform settingRt, SettingsUi.SettingsBindingInstaller bindings)
        {
            // 부팅 첫 LoadAll보다 먼저다(호출자 주석 참고) — 이 시점엔 SettingsService.Draft가 아직 없어(설정창을 아직
            // 연 적이 없다) Current에 바로 써도 안전하다. 여기서 채택한 값이 곧 이어질 LoadAll·바인딩이 읽는 값이 된다.
            OpenMascotAI.AudioBridge.SoundOutputApplier.AdoptPersistedRouteOnce();

            var page = settingRt != null ? settingRt.Find("ContentArea/Voice") : null;   // 소리·마이크(옛 음성 + 사운드)
            bool bound = false;
            if (page == null)
                Debug.LogWarning("[UiBootstrap] 소리·마이크 탭 미발견 — 스피커 카드 배선 생략");
            else
            {
                var ctrl = host.AddComponent<SettingsUi.SoundTabController>();
                bound = ctrl.Bind(page, bindings);
                if (!bound) Object.Destroy(ctrl);
                else Debug.Log("[UiBootstrap] 소리·마이크 탭 스피커 카드 배선 완료");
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

            // 기본 비밀번호 안내(R8) — 비밀번호를 바꾼 적 없는 사용자는 잠근 뒤 풀 비밀번호를 모른다
            // (기본값은 비밀번호 탭 입력칸의 안내 문구에만 있었다).
            AddDefaultPasswordHint(confirm);

            lockBtn.onClick.AddListener(() => InlineConfirmCard.Show(confirmGo));   // 켜고 보이게 스크롤(C2 검토 후속 I1 — 설정 초기화 확인 카드와 같게)
            cancelBtn.onClick.AddListener(() => confirmGo.SetActive(false));
            okBtn.onClick.AddListener(() =>
            {
                confirmGo.SetActive(false);
                // LockManagement(true)가 잠금 패널 표시·설정창 닫기·상태 저장을 모두 한다.
                if (lockCtrl != null) lockCtrl.LockManagement(true);
            });
            WireBootLockSwitch(page, lockCtrl);
            Debug.Log("[UiBootstrap] 잠금 탭 — 인라인 확인 배선 완료");
        }

        /// <summary>
        /// 잠금 탭 '부팅 시 잠금' 스위치(C16, 베이크: SettingsWordingBaker) — 예전 버튼은 라벨이 동작("부팅 잠금 해제")이라 지금 상태가 보이지 않았다.
        /// 스위치는 저장값을 보이고, 바꾸면 바로 저장한다(즉시 적용 — 설정창 확인과 무관, LockController.SetBootLock). 설정창을 열 때마다 저장값으로 다시 맞춘다.
        /// </summary>
        static void WireBootLockSwitch(Transform page, LockController lockCtrl)
        {
            var row = FindByName(page, "BootingLockSwitch");
            var toggle = row != null ? row.GetComponent<Toggle>() : null;
            if (toggle == null)
            { Debug.LogWarning("[UiBootstrap] 잠금 탭 부팅 잠금 스위치 미발견(SettingsWordingBaker 재실행 필요) — 배선 생략"); return; }
            if (lockCtrl == null) { toggle.interactable = false; return; }
            toggle.SetIsOnWithoutNotify(lockCtrl.BootLocked);
            toggle.onValueChanged.AddListener(lockCtrl.SetBootLock);
            var settings = GameManager.Instance != null ? GameManager.Instance.SettingController : null;
            if (settings != null) settings.SettingsOpened += () => { if (toggle != null) toggle.SetIsOnWithoutNotify(lockCtrl.BootLocked); };
        }

        /// <summary>잠금 확인 카드에 새로 붙이는 기본 비밀번호 안내 줄의 오브젝트 이름.</summary>
        const string DefaultPasswordHintName = "DefaultPasswordHint";

        /// <summary>
        /// 잠금 확인 카드의 안내(Notice) 바로 아래에 "비밀번호를 바꾼 적이 없다면 3545입니다." 한 줄을 붙인다(R8, 멱등).
        /// Notice를 복제해 같은 폭·높이 규칙을 따르고(카드는 VerticalLayoutGroup이라 줄이 늘면 카드도 자란다), 보조 안내라
        /// 글자는 한 단계 작게·흐리게 한다. 비밀번호 값은 LockPasswordHasher.DefaultPassword 한 곳에서 가져온다.
        /// </summary>
        static void AddDefaultPasswordHint(Transform confirmCard)
        {
            if (confirmCard.Find(DefaultPasswordHintName) != null) return;
            var notice = confirmCard.Find("Notice");
            if (notice == null)
            { Debug.LogWarning("[UiBootstrap] 잠금 확인 카드 Notice 미발견 — 기본 비밀번호 안내 생략"); return; }
            var hint = Object.Instantiate(notice.gameObject, notice.parent, false);
            hint.name = DefaultPasswordHintName;
            hint.transform.SetSiblingIndex(notice.GetSiblingIndex() + 1);
            var tmp = hint.GetComponent<TMPro.TMP_Text>();
            if (tmp == null) return;
            tmp.text = Loc.F("비밀번호를 바꾼 적이 없다면 {0}입니다.", OpenMascotAI.Settings.LockPasswordHasher.DefaultPassword);
            tmp.fontSize = OpenMascotAI.Layout.UiTheme.FontSmall;
            tmp.color = OpenMascotAI.Layout.UiTheme.TextSecondary;
        }

        /// <summary>서버 탭 '서버 재부팅' 확인 카드의 오브젝트 이름(런타임 생성).</summary>
        const string RebootConfirmName = "RebootConfirmCard";

        /// <summary>
        /// 서버 탭 '서버 재부팅' 버튼 배선(R6). 버튼은 같은 페이지의 확인 카드를 펼치기만 하고, 카드의 [다시 시작]에서만
        /// 서버에 재시작을 요청한다 — 진행 중인 대화가 끊기므로 한 번 더 묻는다.
        /// 씬에 남아 있던 영속 호출(SendRestartingToServer)은 Editor/ScenePersistentCallFix가 지웠다: 영속 호출은
        /// 런타임 AddListener로 막을 수 없어서, 남아 있으면 확인 카드와 상관없이 누르는 즉시 재시작이 나간다.
        /// 확인 카드는 '일반' 탭 '설정 초기화'의 베이크된 확인 카드(SettingsLayoutSpec.ConfirmCardSourcePath)를 복제해 같은 외관을 쓰고
        /// (InlineConfirmCard), 버튼이 든 카드 바로 아래에 둔다. 카드를 못 만들면 확인 없이 재시작하는 배선은 만들지 않고 버튼을 끈다(설정 초기화와 같은 원칙).
        /// </summary>
        static void WireServerRebootButton(RectTransform settingRt, ServerClient server)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var btnTr = page != null ? FindByName(page, "ForceResetButton") : null;
            var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 서버 탭 '서버 재부팅' 버튼(ForceResetButton) 미발견 — 배선 생략"); return; }
            if (server == null)
            { Debug.LogError("[UiBootstrap] ServerClient 미발견 — 서버 재부팅 버튼 배선 생략"); btn.interactable = false; return; }

            // ForceResetButton → ForceReset(행) → Card(서버 연결 설정) → 스크롤 목록. 이름만 찾고 구조를 가정하던 것을 확인한다(K1 검토 후속) —
            // 카드 아래에 확인 카드를 끼우려면 목록이 세로 레이아웃이어야 한다. 아니면 엉뚱한 곳에 끼우지 않고 버튼을 끈다(확인 없이 재시작하는 배선도 없다).
            var card = btnTr.parent != null ? btnTr.parent.parent : null;
            var list = card != null ? card.parent : null;
            if (!RebootCardPlacementOk(btnTr, card, list))
            {
                Debug.LogError($"[UiBootstrap] 서버 재부팅 버튼 주변 구조가 예상과 다름(ForceReset/Card/세로 목록) — 행 {btnTr.parent?.name}, 카드 {card?.name}, 목록 {list?.name}; 버튼을 끈다");
                btn.interactable = false;
                return;
            }
            var source = settingRt.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ConfirmCardSourcePath);   // 복제 원본 경로는 한 곳(새 확인 카드도 같은 원본)
            var confirm = list != null
                ? InlineConfirmCard.Create(source, list, card.GetSiblingIndex() + 1, RebootConfirmName,
                    Loc.T("서버를 다시 시작할까요? 진행 중인 대화가 끊깁니다."), Loc.T("다시 시작"), Loc.T("취소"),
                    server.SendRestartingToServer, null)
                : null;
            if (confirm == null)
            {
                Debug.LogError("[UiBootstrap] 서버 재부팅 확인 카드 구성 실패(일반 탭 ResetConfirmCard 결손 — SettingsLayoutBaker 재실행) — 버튼을 끈다");
                btn.interactable = false;
                return;
            }
            btn.onClick.AddListener(() => InlineConfirmCard.Show(confirm));
            Debug.Log("[UiBootstrap] 서버 탭 '서버 재부팅' — 확인 카드 배선 완료");
        }

        /// <summary>
        /// 서버 탭 "접속 토큰" 행(보안 S2 2단계) 배선 — 베이크된 입력칸을 설정 바인딩에 등록하고(Draft server.accessToken, 앞뒤 공백 제거 —
        /// '서버 설정 적용'·확인이 저장한다), 가림/[보기]·형식 안내 줄을 붙인다(AccessTokenRow). 행이 없으면(베이커 미실행) 경고만 남긴다.
        /// </summary>
        static void WireServerAccessToken(RectTransform settingRt, SettingsUi.SettingsBindingInstaller bindings)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Monitoring") : null;
            var row = page != null ? FindByName(page, SettingsUi.AccessTokenRow.RowName) : null;
            var input = row != null ? FindByName(row, SettingsUi.AccessTokenRow.InputName)?.GetComponent<TMPro.TMP_InputField>() : null;
            if (input == null || bindings == null)
            {
                Debug.LogWarning("[UiBootstrap] 서버 탭 접속 토큰 입력칸 미발견(ServerFeatureUiBaker 재실행 필요) — 토큰 배선 생략");
                return;
            }
            var reveal = FindByName(row, SettingsUi.AccessTokenRow.RevealName)?.GetComponent<Button>();
            var hint = row.parent != null ? row.parent.Find(SettingsUi.AccessTokenRow.HintName)?.GetComponent<TMPro.TMP_Text>() : null;
            bindings.Bindings.Add(new SettingsUi.InputWidget(input),
                () => OpenMascotAI.Settings.SettingsService.Active.server.accessToken,
                v => OpenMascotAI.Settings.SettingsService.Active.server.accessToken = OpenMascotAI.Server.Protocol.AccessTokenRules.Normalize(v));
            SettingsUi.AccessTokenRow.Attach(row, input, reveal, hint);
        }

        /// <summary>
        /// 서버 재부팅 확인 카드를 끼울 자리가 예상 구조인가 — 버튼의 부모가 ForceReset 행, 그 부모가 카드(CardHeader 자식을 가진 오브젝트 —
        /// 2026-10-07 설정 탭 재정리 뒤에는 상태 카드에서 떼어 낸 RebootCard), 카드의 부모가 VerticalLayoutGroup 목록.
        /// 카드는 목록의 형제로 끼워 넣어 레이아웃이 밀어 주는 것을 전제로 하므로, 목록이 세로 레이아웃이 아니면 겹쳐 그려진다.
        /// </summary>
        static bool RebootCardPlacementOk(Transform button, Transform card, Transform list)
        {
            if (button == null || button.parent == null || card == null || list == null) return false;
            if (button.parent.name != "ForceReset" || card.Find("CardHeader") == null) return false;
            return list.GetComponent<VerticalLayoutGroup>() != null;
        }

        /// <summary>
        /// 비밀번호 바꾸기 카드 배선 (6차 F10). 팝업의 확인 버튼(Bottom)은 프리팹 내부라 못 옮겨
        /// 탭에 '변경' 버튼을 새로 만들었다 — 그게 없어서 비밀번호를 바꿀 수 없었다. 2026-10 탭 재구성으로 카드가 잠금 탭(PasswordCard)에 있다.
        /// </summary>
        static void WirePasswordTab(RectTransform settingRt, LockController lockCtrl)
        {
            var page = settingRt.Find("ContentArea/Lock");   // 잠금 + 비밀번호
            if (page == null) { Debug.LogWarning("[UiBootstrap] 잠금 탭 미발견 — 비밀번호 바꾸기 배선 생략"); return; }
            var apply = FindByName(page, "PasswordApplyButton");
            var btn = apply != null ? apply.GetComponent<Button>() : null;
            if (btn == null)
            { Debug.LogError("[UiBootstrap] 비밀번호 '변경' 버튼 미발견 — 변경 불능"); return; }
            if (lockCtrl == null)
            { Debug.LogError("[UiBootstrap] LockController 미발견 — 비밀번호 변경 배선 실패"); return; }
            btn.onClick.AddListener(lockCtrl.LockPasswordChanger);
            Debug.Log("[UiBootstrap] 잠금 탭 비밀번호 바꾸기 — '변경' 버튼 배선 완료");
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

        /// <summary>그래픽 탭 '다이나믹 해상도' 행에 붙이는 안내 줄의 오브젝트 이름(런타임 생성).</summary>
        const string DynamicResolutionHintName = "DynamicResolutionHint";
        /// <summary>안내 줄 오른쪽 끝 = 행 오른쪽에서 스위치(여백 16 + 폭 56)와 간격 12를 뺀 자리 — 씬의 토글 행(Toggle 프리팹 인스턴스) 실측.</summary>
        const float DynamicResolutionHintRightInset = 16f + 56f + 12f;

        /// <summary>
        /// 그래픽 탭 '다이나믹 해상도' 토글 행에 "현재 그래픽 API에서는 효과가 없습니다" 안내를 붙인다(P22, 멱등).
        /// 동적 해상도는 Windows에서 DirectX 12 전용(Unity 문서)인데 이 앱은 투명 창 때문에 D3D11 고정이라, 토글이 실제로는 아무것도 바꾸지 않는다.
        /// 행은 씬에 구운 Toggle 프리팹 인스턴스(라벨 왼쪽·스위치 오른쪽)라 베이커가 없다 — 라벨 글자 끝과 스위치 사이에 오른쪽 정렬 보조 텍스트를 런타임에 둔다.
        /// 행과 함께 켜지고 꺼지며(MSAA일 때만 보이는 행), 클릭은 막지 않는다(raycastTarget 끔 — 투명 창 클릭 통과).
        /// </summary>
        static void AddDynamicResolutionHint(ToggleManager toggleManager)
        {
            var toggles = toggleManager != null ? toggleManager.Toggles : null;
            int index = (int)UISettingEnums.TogglesEnum.IsDynamicResolution;
            var toggle = toggles != null && index < toggles.Count ? toggles[index] : null;
            if (toggle == null)
            { Debug.LogWarning("[UiBootstrap] 다이나믹 해상도 토글 미발견 — 효과 없음 안내 생략"); return; }
            var row = toggle.transform as RectTransform;
            if (row == null || row.Find(DynamicResolutionHintName) != null) return;

            var label = row.Find("Text (TMP)")?.GetComponent<TMPro.TMP_Text>();
            // 안내 왼쪽 끝 = 라벨 글자가 실제로 끝나는 곳 + 12(라벨 상자는 290px라 상자 끝이 아니라 글자 끝을 쓴다 — 영어 라벨 길이도 따라간다).
            float left = 16f;
            if (label != null)
            {
                var labelRt = label.rectTransform;
                float textWidth = Mathf.Min(labelRt.rect.width, label.GetPreferredValues(label.text).x);
                left = labelRt.anchoredPosition.x - labelRt.pivot.x * labelRt.rect.width + textWidth;
            }
            left += 12f;

            var go = new GameObject(DynamicResolutionHintName, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(row, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(1f, 0.5f);
            rt.offsetMin = new Vector2(left, 0f);
            rt.offsetMax = new Vector2(-DynamicResolutionHintRightInset, 0f);
            var tmp = go.AddComponent<TMPro.TextMeshProUGUI>();
            if (label != null) { tmp.font = label.font; tmp.fontSharedMaterial = label.fontSharedMaterial; }
            tmp.text = Loc.T("현재 그래픽 API에서는 효과가 없습니다");
            tmp.fontSize = OpenMascotAI.Layout.UiTheme.FontSmall;
            tmp.color = OpenMascotAI.Layout.UiTheme.TextSecondary;
            tmp.alignment = TMPro.TextAlignmentOptions.MidlineRight;
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tmp.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
        }

        /// <summary>
        /// 가이드 팝업의 '설명서' 버튼을 인앱 뷰어(GuideViewer)로 배선 (4차 F5, R2).
        /// 구 씬 배선(OnInstructionWebSite)은 T6 베이크에서 이미 제거됐지만(씬 실측:
        /// m_PersistentCalls 빈 배열), 미래에 퍼시스턴트 리스너가 되살아나도 웹 이동이
        /// 중복 실행되지 않도록 onClick 이벤트 인스턴스째 교체하는 기존 패턴을 유지한다.
        /// 기존 URL 경로는 뷰어 하단 '웹 문서 열기' 보조 버튼으로 살린다.
        /// </summary>
        static void WireGuideButton(Transform dimmers, RectTransform canvasRect)
        {
            var guideTr = dimmers != null ? dimmers.Find("InstructionDimmer/Alert/Guide") : null;
            var guideBtn = guideTr != null ? guideTr.GetComponent<Button>() : null;
            if (guideBtn == null)
            {
                Debug.LogWarning("[UiBootstrap] 설명서 버튼(InstructionDimmer/Alert/Guide) 미발견 "
                                 + "— 인앱 뷰어 배선 생략");
                return;
            }
            var instructionCtrl = Object.FindFirstObjectByType<InstructionController>();
            System.Action openWeb = instructionCtrl != null
                ? instructionCtrl.OnInstructionWebSite : (System.Action)null;
            // 폰트는 버튼 라벨("설명서")에서 차용 — 런타임 TMP 기본 폰트에는 한글이 없다.
            var guideLabel = guideTr.GetComponentInChildren<TMPro.TMP_Text>(true);
            var guideFont = guideLabel != null ? guideLabel.font : null;
            guideBtn.onClick = new Button.ButtonClickedEvent();
            guideBtn.onClick.AddListener(() => GuideViewer.Show(canvasRect, guideFont, openWeb));
        }
    }
}
