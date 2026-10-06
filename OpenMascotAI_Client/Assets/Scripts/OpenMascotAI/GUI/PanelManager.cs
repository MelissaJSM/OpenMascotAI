// ──────────────────────────────────────────────────────────────────────────────
// GUI/PanelManager.cs
// 씬 패널(PanelsEnum)·설정 탭 페이지(TabsEnum) 참조 보관 + 말풍선 텍스트 소유권(TextGen 토큰·일시 상태 교체)
// + 말풍선 스크롤(문장을 붙이면 맨 아래로 따라가되 위로 올려 읽는 중이면 그대로 — Layout/ScrollFollowRule, C7)
// + 턴 끝 닫기 보류(마우스가 말풍선 위에 있으면 닫지 않고 떠난 뒤 2초 — Layout/BubbleCloseGate, C7)
// + 잠금/다운로드 중 설정창 버튼 잠금. GameManager.PanelManager로 노출되며 ActionManager/ServerClient(말풍선),
// SettingController(TabUpdate·DataDownLoadLock), UiRuntimeBootstrap(CanvasRect·Panels로 창 탐색)이 쓴다.
// EN: Holds scene panel/tab references, owns the speech-bubble text (generation token + transient-status
//     replacement), keeps the bubble scrolled to the newest sentence unless the reader scrolled up, holds the bubble
//     open while the pointer is on it at turn end (C7), and locks settings-window buttons during lock screen / model
//     downloads. Reached via GameManager.PanelManager.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Downloads;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Satellite;
namespace OpenMascotAI.GUI
{
    /// <summary>
    /// UI 패널, 탭, 버튼 등의 활성화 상태와 상호작용을 관리하는 매니저 클래스입니다.
    /// 설정창, 대화창, 디버그 UI 등을 제어하며, 다운로드 중 UI 잠금 기능도 제공합니다.
    /// </summary>
    public class PanelManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>TotalCanvas RectTransform — 부트스트랩이 위성 UI·Dimmers·CapturePanel을 이 아래에서 찾는다. 결손 시 부트스트랩 중단.</summary>
        [Tooltip("설정창 캔버스의 RectTransform")]
        [SerializeField] private RectTransform canvasRect;
        /// <summary>TotalCanvas RectTransform.</summary>
        public RectTransform CanvasRect => canvasRect;

        /// <summary>PanelsEnum 인덱스 순서의 패널 루트. 미사용 슬롯은 null이므로 소비자는 IsValid류 가드 필수.</summary>
        [Tooltip("관리할 패널 리스트 (UISettingEnums.PanelsEnum 순서)")]
        [SerializeField] private List<GameObject> panels;
        /// <summary>패널 목록(PanelsEnum 인덱스).</summary>
        public List<GameObject> Panels => panels;

        /// <summary>설정창 탭 페이지 루트(TabsEnum 순서) — TabUpdate가 하나만 활성으로 유지한다.</summary>
        [Tooltip("설정창 내부의 탭 패널 리스트 (UISettingEnums.TabsEnum 순서)")]
        [SerializeField] private List<GameObject> tabs;
        /// <summary>탭 페이지 목록 — 씬 감사가 등록 상태(개수·관리 탭 존재)를 확인한다 (6차).</summary>
        public List<GameObject> Tabs => tabs;

        // 구 buttonCanvasRenderers(+ButtonCanvasRenderers)는 5차 T10에서 제거 —
        // 소비자 0건이었고 씬 10슬롯 중 5개가 이미 None이었다.

        /// <summary>말풍선 위 캐릭터 이름 라벨 — SetTalkCharacterName이 호출명(voice.callName)으로 채운다.</summary>
        [SerializeField] private TMP_Text talkCharacterName;
        

        #endregion

        #region Private Fields (비공개 필드)

        // 매니저 참조 (Awake에서 GameManager.Instance로 취득)
        private TextManager _textManager;
        private AudioModelDownloader _audioModelDownloader;
        private SettingController _settingController;
        private DropdownManager _dropdownManager;


        // 다운로드 잠금 상태 캐싱 (최적화용) — null이면 아직 한 번도 적용 안 됨
        private bool? _lastDownloadInteractableState;

        // 말풍선 텍스트 소유 토큰(스펙 2026-09-02 §5-3) — 텍스트를 쓸 때마다 증가. 시스템 안내 코루틴은
        // 자기가 쓴 토큰이 그대로일 때만 말풍선을 닫는다(그 사이 채팅 턴이 인수했으면 손대지 않음).
        private int _textGen;
        /// <summary>현재 말풍선 텍스트 세대 토큰. 표시/비우기마다 증가하며, 지연 닫기 코루틴은 자기가 받은 값과 같을 때만 닫는다.</summary>
        public int TextGen => _textGen;

        // 일시 상태 텍스트("…작업 중"·confirm 질문) 표시 중 — 다음 ResponseTextAppend가 누적하지 않고 교체한다(§5-4).
        private bool _transient;
        /// <summary>말풍선에 일시 상태 텍스트("생각 중…"·"…작업 중"·confirm 질문)가 떠 있는지 — 다음 문장이 이어 붙지 않고 덮어쓴다.</summary>
        public bool ShowingTransient => _transient;

        // 말풍선 스크롤(C7) — 본문 Content가 위쪽 고정에 세로 자동 확장이라 약 7줄을 넘으면 지금 말하는 문장이 상자 아래로 밀렸다.
        private UnityEngine.UI.ScrollRect _bubbleScroll;   // TalkingPanel/Scroll View — 처음 쓸 때 ResponseText에서 찾는다
        private Coroutine _bubblePinCo;                    // 다음 프레임 한 번 더 바닥 고정(늦게 확정되는 레이아웃 대비)
        // 턴 끝 닫기 보류(C7) — 마우스가 말풍선 위에 있으면 닫지 않는다. 다른 글이 말풍선을 인수하면(TextGen 변경) 그대로 끝난다.
        private Coroutine _holdCloseCo;

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager(실행 순서 -1000)의 Awake가 끝난 뒤 매니저 참조를 캐시한다.</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _textManager            = GameManager.Instance.TextManager;
            _audioModelDownloader   = GameManager.Instance.AudioModelDownloader;
            _settingController      = GameManager.Instance.SettingController;
            _dropdownManager        = GameManager.Instance.DropdownManager;
        }

        #endregion

        #region Panel & Tab Control (패널 및 탭 제어)

        /// <summary>
        /// 선택된 탭만 활성화하고 나머지는 비활성화합니다.
        /// </summary>
        /// <param name="selectedTab">활성화할 탭 인덱스</param>
        public void TabUpdate(int selectedTab)
        {
            if (tabs == null || tabs.Count == 0) return;
            if (selectedTab < 0 || selectedTab >= tabs.Count) return;

            for (int i = 0; i < tabs.Count; i++)
            {
                var tabGo = tabs[i];
                if (tabGo == null) continue;

                bool target = (i == selectedTab);
                if (tabGo.activeSelf != target)
                    tabGo.SetActive(target);
            }

            // 탭이 비활성인 동안 자식 SetActive가 바뀌면(부팅 중 AA 하위 패널 정렬 실측)
            // 중첩 VLG+ContentSizeFitter가 첫 활성화 프레임에 낡은 높이로 그려져 아래 행들이
            // 잘려 보인다 — 깊은 fitter부터 즉시 재계산해 정합시킨다(탭 전환 시에만 실행).
            var page = tabs[selectedTab];
            if (page != null && page.activeInHierarchy)
            {
                var fitters = page.GetComponentsInChildren<UnityEngine.UI.ContentSizeFitter>(true);
                for (int f = fitters.Length - 1; f >= 0; f--)   // 부모 우선 반환 → 역순 = 깊은 것부터
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(
                        (RectTransform)fitters[f].transform);
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(
                    (RectTransform)page.transform);
            }
        }

        /// <summary>
        /// 대화창(말풍선)에 텍스트를 표시합니다.
        /// 설정에 따라 말풍선을 띄우지 않을 수도 있습니다.
        /// </summary>
        /// <param name="responseText">표시할 텍스트</param>
        /// <param name="isTalk">어시스턴트 발화 여부 (true: 어시스턴트, false: 시스템/기타)</param>
        /// <returns>표시 후 세대 토큰. 표시하지 않았으면(설정 꺼짐·빈 문자열) 현재 토큰 그대로.</returns>
        public int ResponseTextProcess(string responseText, bool isTalk)
        {
            if (S.Current.chat.bubbleText == 0) return _textGen; // 말풍선 끄기 설정 시 무시

            if (string.IsNullOrWhiteSpace(responseText)) return _textGen;

            int talkValue = Convert.ToInt32(isTalk);
            // 설정값과 발화 타입이 일치할 때만 표시 (예: 어시스턴트만 표시 등)
            if (S.Current.chat.bubbleText != talkValue)
            {
                var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
                if (!IsValid(panels, talkingPanelIndex)) return _textGen;

                var panel = panels[talkingPanelIndex];
                if (panel != null && !panel.activeSelf)
                    panel.SetActive(true);

                int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
                if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                    _textManager.Texts[respIdx].text = responseText;
                _transient = false;
                ScrollBubbleToTop();   // 새 글(안내·레거시 전문 답)은 처음부터 읽는다
                return ++_textGen;
            }
            return _textGen;
        }

        /// <summary>
        /// 대화창(말풍선)에 문장을 누적 표시합니다 — 스트리밍 채팅 전용.
        /// 기존 텍스트가 있으면 공백으로 이어 붙입니다. (스펙 2026-08-31 §6: 자막은
        /// 해당 문장 오디오 재생 시작 시점에 추가)
        /// </summary>
        /// <param name="sentence">추가할 문장</param>
        /// <param name="isTalk">어시스턴트 발화 여부 (true: 어시스턴트, false: 시스템/기타)</param>
        public int ResponseTextAppend(string sentence, bool isTalk)
        {
            if (S.Current.chat.bubbleText == 0) return _textGen; // 말풍선 끄기 설정 시 무시

            if (string.IsNullOrWhiteSpace(sentence)) return _textGen;

            int talkValue = Convert.ToInt32(isTalk);
            if (S.Current.chat.bubbleText != talkValue)
            {
                var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
                if (!IsValid(panels, talkingPanelIndex)) return _textGen;

                var panel = panels[talkingPanelIndex];
                if (panel != null && !panel.activeSelf)
                    panel.SetActive(true);

                int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
                if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                {
                    // 붙이기 직전에 맨 아래(또는 상자보다 짧은 글)를 보고 있었으면 붙인 뒤에도 맨 아래로 따라간다 —
                    // 사용자가 위로 올려 읽는 중이면 그 자리를 지킨다(로그창 선례와 같은 규칙, C7).
                    bool follow = BubbleAtBottom();
                    // 일시 상태("…작업 중"·confirm 질문)가 떠 있었다면 누적하지 않고 교체한다 (스펙 2026-09-02 §5-4)
                    var current = _transient ? string.Empty : _textManager.Texts[respIdx].text;
                    _textManager.Texts[respIdx].text =
                        string.IsNullOrEmpty(current) ? sentence : current + " " + sentence;
                    if (follow) PinBubbleToBottom();
                }
                _transient = false;
                return ++_textGen;
            }
            return _textGen;
        }

        /// <summary>
        /// 일시 상태 텍스트를 말풍선에 표시한다("…작업 중", 자비스 confirm 질문). 어시스턴트 발화와 같은
        /// 표시 규칙(isTalk=true)을 따르되, 다음 문장(ResponseTextAppend)이 오면 누적되지 않고 교체된다.
        /// (스펙 2026-09-02 §5-4 — "…작업 중"이 답변 문장에 눌어붙던 문제)
        /// </summary>
        public int ShowTransientStatus(string text)
        {
            int before = _textGen;
            int gen = ResponseTextProcess(text, true);
            if (gen == before) return gen;         // 표시되지 않았다(설정으로 꺼짐) — 상태 표시도 없음
            _transient = true;
            return gen;
        }

        /// <summary>
        /// 말풍선 텍스트만 비운다 — 패널 표시·마이크 상태는 건드리지 않는다. 채팅 턴이 시작될 때 남아 있던
        /// 시스템 안내 문구를 지우는 용도(스펙 2026-09-02 §5-3 — 오류 문구 뒤에 첫 문장이 이어 붙던 문제).
        /// </summary>
        public void ResponseTextClear()
        {
            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                _textManager.Texts[respIdx].text = string.Empty;
            _transient = false;
            ++_textGen;
        }

        /// <summary>
        /// 말풍선만 닫고 텍스트를 비운다. 감정 카드·마이크는 건드리지 않는다
        /// (폰트 크기 견본처럼 "대화 종료가 아닌" 닫기 — 스펙 2026-09-16 표시 상태 소유권 §2.3).
        /// </summary>
        public void CloseBubble()
        {
            var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
            if (IsValid(panels, talkingPanelIndex))
            {
                var panel = panels[talkingPanelIndex];
                if (panel != null && panel.activeSelf)
                    panel.SetActive(false);
            }

            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                _textManager.Texts[respIdx].text = string.Empty;

            _transient = false;
            ++_textGen;
        }

        /// <summary>
        /// 대화 종료 — 말풍선 닫기 + (어시스턴트 발화였으면) VAD 재개 + 감정 카드 해제.
        /// 카드는 직접 숨기지 않고 EmotialController의 "띄울 슬롯"을 비운다(실제 숨김은 같은 프레임의 폴링).
        /// </summary>
        /// <param name="isTalk">어시스턴트 발화 여부</param>
        public void ResponseTextEnd(bool isTalk)
        {
            CloseBubble();
            EndTurnExtras(isTalk);
        }

        /// <summary>
        /// 답을 다 읽힌 턴의 끝 — ResponseTextEnd와 같되, 마우스가 말풍선 위에 있으면 말풍선만 닫지 않고 남긴다(C7).
        /// 마이크 재개·감정 카드 해제는 바로 한다 — 턴 자체를 붙잡으면 마우스를 말풍선 위에 둔 채로는 마이크·리얼톡이 멈춘다.
        /// 남긴 말풍선은 마우스가 떠난 뒤 2초(BubbleCloseGate)에 닫는다. 그 사이 다른 글이 말풍선을 쓰면(새 턴·안내·✕) 손대지 않는다.
        /// </summary>
        public void ResponseTextEndUnlessHovered(bool isTalk)
        {
            bool hovered = IsPointerOverBubble();
            var plan = TurnEndRule.AtEnd(hovered);
            BubbleGateDump("end", hovered);
            if (plan.CloseBubble)
            {
                ResponseTextEnd(isTalk);
                return;
            }
            // 읽는 중 — 마이크만 돌려주고 말풍선과 감정 카드는 함께 남긴다(TurnEndRule). 카드를 먼저 내리면 위성 스택이
            // 카드 높이만큼 올라가 말풍선이 커서 밑에서 빠져나가 닫기 보류가 "떠났다"로 보았다(2026-10-06 실빌드 실측).
            ResumeMicIfTalk(isTalk);
            if (_holdCloseCo != null) StopCoroutine(_holdCloseCo);
            _holdCloseCo = StartCoroutine(CloseBubbleWhenLeft(_textGen));
        }

        /// <summary>말풍선 호버 판정 근거(커서 위치·패널 모서리) — 턴 끝 판정은 Player.log에 한 줄, 보류 중 변화는 디버그 탭에만.</summary>
        private void BubbleGateDump(string tag, bool hovered)
        {
            var idx = (int)UISettingEnums.PanelsEnum.TalikngPanel;
            var panel = IsValid(panels, idx) ? panels[idx] : null;
            var rt = panel != null ? (RectTransform)panel.transform : null;
            var corners = new Vector3[4];
            if (rt != null) rt.GetWorldCorners(corners);
            string line = $"[BubbleGate] {tag} hovered={hovered} mouse={Input.mousePosition} active={(panel != null && panel.activeInHierarchy)} " +
                          $"corners=({corners[0].x:F0},{corners[0].y:F0})-({corners[2].x:F0},{corners[2].y:F0}) gen={_textGen} t={Time.unscaledTime:F2}";
            if (tag == "end") Debug.Log(line);
            else DebugLog.Verbose(line);
        }

        /// <summary>턴 끝 정리 중 말풍선 밖의 일 — (어시스턴트 발화였으면) VAD 재개 + 감정 카드 해제.</summary>
        private void EndTurnExtras(bool isTalk)
        {
            ResumeMicIfTalk(isTalk);
            ClearEmotionCardNow();
        }

        /// <summary>어시스턴트 발화였으면 VAD를 다시 듣게 한다.</summary>
        private static void ResumeMicIfTalk(bool isTalk)
        {
            if (isTalk)
                GameManager.Instance.StreamingSampleMic?.ResumeListening();
        }

        /// <summary>감정 카드를 내린다 — 컨트롤러가 있으면 "띄울 슬롯"만 비우고(실제 숨김은 같은 프레임의 폴링), 없는 씬(인트로)은 직접 끈다.</summary>
        private void ClearEmotionCardNow()
        {
            var emotial = GameManager.Instance != null ? GameManager.Instance.EmotialController : null;
            if (emotial != null) emotial.ClearEmotionCard();
            else
            {
                int thinkIdx = (int)UISettingEnums.PanelsEnum.ThinkPanel;   // 컨트롤러 없는 씬(인트로) 폴백 — 자기 panels를 가드하고 쓴다
                if (IsValid(panels, thinkIdx)) ThinkBalloonView.HideOrDeactivate(panels[thinkIdx]);
            }
        }

        /// <summary>남겨 둔 말풍선을 마우스가 떠나고 2초 뒤 감정 카드와 함께 닫는다(다시 올라오면 처음부터). gen이 바뀌면(다른 글이 인수) 둘 다 새 주인에게 맡긴다.</summary>
        private IEnumerator CloseBubbleWhenLeft(int gen)
        {
            var gate = new BubbleCloseGate();
            bool last = true;
            while (_textGen == gen)
            {
                bool hovering = IsPointerOverBubble();
                if (hovering != last) { BubbleGateDump(hovering ? "re-enter" : "leave", hovering); last = hovering; }
                if (gate.CanClose(hovering, Time.unscaledTime))
                    break;
                yield return null;
            }
            var after = TurnEndRule.AfterHold(takenOver: _textGen != gen);
            if (after.CloseBubble) { BubbleGateDump("close-after-leave", false); CloseBubble(); }
            if (after.ClearCard) ClearEmotionCardNow();
            _holdCloseCo = null;
        }

        /// <summary>마우스가 말풍선(TalkingPanel) 위에 있는가 — 커서 위치 폴링(Legacy Input은 클릭 투과 중에도 갱신된다). 말풍선이 꺼져 있으면 false.</summary>
        private bool IsPointerOverBubble()
        {
            var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
            if (!IsValid(panels, talkingPanelIndex)) return false;
            var panel = panels[talkingPanelIndex];
            if (panel == null || !panel.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)panel.transform, Input.mousePosition, null);
        }

        /// <summary>말풍선 본문 ScrollRect(TalkingPanel/Scroll View) — ResponseText의 부모 쪽에서 한 번 찾아 둔다. 없으면 null.</summary>
        private UnityEngine.UI.ScrollRect BubbleScroll()
        {
            if (_bubbleScroll != null) return _bubbleScroll;
            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager == null || !IsValid(_textManager.Texts, respIdx)) return null;
            _bubbleScroll = _textManager.Texts[respIdx].GetComponentInParent<UnityEngine.UI.ScrollRect>(true);
            return _bubbleScroll;
        }

        /// <summary>말풍선을 맨 아래(또는 아직 짧은 글)로 보고 있는가 — 따라 내려갈지의 판정(ScrollFollowRule). 스크롤이 없거나 꺼져 있으면 true.</summary>
        private bool BubbleAtBottom()
        {
            var sr = BubbleScroll();
            if (sr == null || !sr.gameObject.activeInHierarchy) return true;
            return ScrollFollowRule.IsAtBottom(sr.verticalNormalizedPosition);
        }

        /// <summary>레이아웃을 확정하고 맨 아래로 — 이번 프레임에 한 번, 늦게 확정되는 TMP 높이에 대비해 다음 프레임에 한 번 더(로그창 선례).</summary>
        private void PinBubbleToBottom()
        {
            var sr = BubbleScroll();
            if (sr == null || !sr.gameObject.activeInHierarchy) return;
            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = 0f;
            if (_bubblePinCo != null) StopCoroutine(_bubblePinCo);
            _bubblePinCo = StartCoroutine(PinBubbleNextFrame(_textGen + 1));   // 이 Append가 곧 올릴 세대
        }

        /// <summary>다음 프레임에 한 번 더 바닥 고정 — 그 사이 다른 글이 말풍선을 인수했거나 사용자가 위로 올렸으면 건드리지 않는다.</summary>
        private IEnumerator PinBubbleNextFrame(int gen)
        {
            yield return null;
            _bubblePinCo = null;
            if (_textGen != gen) yield break;
            var sr = BubbleScroll();
            if (sr == null || !sr.gameObject.activeInHierarchy) yield break;
            sr.verticalNormalizedPosition = 0f;
        }

        /// <summary>새 글을 처음부터 보이게 맨 위로 — 말풍선이 켜져 있을 때만.</summary>
        private void ScrollBubbleToTop()
        {
            var sr = BubbleScroll();
            if (sr == null || !sr.gameObject.activeInHierarchy) return;
            if (_bubblePinCo != null) { StopCoroutine(_bubblePinCo); _bubblePinCo = null; }
            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = 1f;
        }

        #endregion

        #region UI Locking (UI 잠금 제어)

        /// <summary>
        /// 설정창의 주요 버튼 상호작용을 잠그거나 해제합니다. (잠금 화면 등에서 사용)
        /// </summary>
        /// <param name="isLocked">잠금 여부</param>
        public void LockOfPanel(bool isLocked)
        {
            if (_settingController == null) return;

            SetInteractableSafe(_settingController.RightButton,       !isLocked);
            SetInteractableSafe(_settingController.CancelButton,      !isLocked);
            SetInteractableSafe(_settingController.ShutDownButton,    !isLocked);
            SetInteractableSafe(_settingController.InstructionButton, !isLocked);

            // Voice 탭은 예외적으로 잠금 해제 상태 유지 (기존 정책). 사운드 탭(마이크·출력 장치)은 예외 없음 — 스펙 2026-09-14 sound-settings §3
            if (_settingController.TabButtons != null)
            {
                for (int i = 0; i < _settingController.TabButtons.Count; i++)
                {
                    if (i == (int)UISettingEnums.TabsEnum.Voice) continue;
                    SetInteractableSafe(_settingController.TabButtons[i], !isLocked);
                }
            }

            if (_settingController.MainUiButtons != null)
            {
                // 액션 아이콘 퇴역(5차) — 참조가 비어도 정상 동작 (인덱서 대신 안전 접근자)
                SetInteractableSafe(_settingController.MainUiButton(UISettingEnums.MainUiButtonEnum.SettingButton), !isLocked);
                SetInteractableSafe(_settingController.MainUiButton(UISettingEnums.MainUiButtonEnum.LogsButton),    !isLocked);
            }
        }

        /// <summary>
        /// 모델 다운로드 진행 중 UI 상호작용을 잠그거나 해제합니다.
        /// </summary>
        /// <param name="isAudio">오디오 모델 다운로드 여부 (false면 키워드 모델)</param>
        public void DataDownLoadLock(bool isAudio)
        {
            bool audioBusy = false;
            bool keywordBusy = false;

            // 오디오 모델 다운로드 상태 확인 (VAD만 — 구 전사 모델 다운로드는 삭제됨)
            if (isAudio && _audioModelDownloader != null)
            {
                audioBusy = _audioModelDownloader.IsDownloadBusy;
            }


            bool interactable = !(audioBusy || keywordBusy);

            // 상태 변경 시에만 UI 갱신 (최적화)
            if (_lastDownloadInteractableState.HasValue && _lastDownloadInteractableState.Value == interactable)
            {
                return;
            }
            _lastDownloadInteractableState = interactable;
            

            // 전체 UI 버튼 잠금/해제 적용
            SetInteractableForAll(interactable);

            DebugLog.Verbose($"[DownloadLock] isAudio={isAudio}, audioBusy={audioBusy}, keywordBusy={keywordBusy}, interactable={interactable}");
        }

        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>
        /// 리스트 인덱스 유효성 검사
        /// </summary>
        private static bool IsValid<T>(IList<T> list, int index)
        {
            return list != null && index >= 0 && index < list.Count && list[index] != null;
        }

        /// <summary>
        /// Selectable UI 요소의 interactable 속성을 안전하게 설정합니다.
        /// </summary>
        private static void SetInteractableSafe(UnityEngine.UI.Selectable sel, bool state)
        {
            if (sel != null) sel.interactable = state;
        }

        /// <summary>
        /// 설정창 내 모든 주요 버튼의 상호작용 상태를 일괄 설정합니다.
        /// 현재 선택된 탭 버튼은 비활성화 상태를 유지합니다.
        /// </summary>
        private void SetInteractableForAll(bool state)
        {
            if (_settingController == null) return;

            SetInteractableSafe(_settingController.RightButton,       state);
            SetInteractableSafe(_settingController.CancelButton,      state);
            SetInteractableSafe(_settingController.ShutDownButton,    state);
            SetInteractableSafe(_settingController.InstructionButton, state);
            SetInteractableSafe(_settingController.LockButton,        state);

            if (_settingController.TabButtons != null)
            {
                // 현재 활성화된 탭 인덱스 찾기
                int currentTabIndex = -1;
                for (int i = 0; i < tabs.Count; i++)
                {
                    if (tabs[i].activeSelf)
                    {
                        currentTabIndex = i;
                        break;
                    }
                }

                for (int i = 0; i < _settingController.TabButtons.Count; i++)
                {
                    // 활성화(true) 시, 현재 선택된 탭 버튼은 비활성화(false) 유지 (중복 클릭 방지)
                    if (state && i == currentTabIndex)
                    {
                        SetInteractableSafe(_settingController.TabButtons[i], false);
                    }
                    else
                    {
                        SetInteractableSafe(_settingController.TabButtons[i], state);
                    }
                }
            }

            if (_settingController.MainUiButtons != null)
                foreach (var b in _settingController.MainUiButtons)
                    SetInteractableSafe(b, state);
        }

        /// <summary>말풍선 캐릭터 이름 라벨을 현재 호출명(voice.callName)으로 갱신한다 — 설정 로드·서버 접속 시 호출.</summary>
        public void SetTalkCharacterName()
        {
            talkCharacterName.text = S.Current.voice.callName;
        }
        

        #endregion
    }
}
