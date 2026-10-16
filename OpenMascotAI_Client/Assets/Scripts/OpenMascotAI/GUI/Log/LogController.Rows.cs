// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Rows.cs
// LogController의 행 생성·프로필 조각 — 목록을 시간 예산(프레임당 6ms) 배치 코루틴으로 행으로 바꾸고(CreatePrefabsRoutine→CreateSingleLogItem),
// 캐릭터 호스트 이벤트로 떠 있는 어시스턴트 프로필을 갱신하며(AttachCharacterHost/RefreshProfiles), '대화만 보기' 토글
// (SetConversationOnly, 로그창 툴바)과 한글 폰트 차용(ChatFont)을 담당한다. 행 자체는 ChatRowBuilder가 만든다.
// 먼저 말 건 턴은 사용자 칸에 캡션을, 검색 중에는 일치 부분 강조를, 목록 끝에는 대화 경계선(window_start_log_id)을 둔다(C12).
// EN: Row-building partial of LogController — batched coroutine that turns LogData into ChatRowBuilder rows,
//     profile sprite refresh via CharacterHost events, the conversation-only filter toggle and font lookup.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Log
{
    /// <summary>LogController의 프로필 이미지/로그 행 생성 부분(partial).</summary>
    public partial class LogController
    {
        #region Character Emotion Images (캐릭터 감정 이미지)

        /// <summary>호스트 연결 — 캐릭터 교체·슬롯 이미지 변경 시 떠 있는 행의 프로필을 즉시 갱신한다.</summary>
        public void AttachCharacterHost(CharacterHost host)
        {
            DetachCharacterHost();
            _characterHost = host;
            if (_characterHost == null) return;
            _characterHost.CharacterChanged += OnCharacterChangedForProfiles;
            _characterHost.EmotionImageChanged += OnEmotionImageChangedForProfiles;
        }

        /// <summary>호스트 이벤트 구독 해제(멱등) — 재연결·OnDestroy에서.</summary>
        private void DetachCharacterHost()
        {
            if (_characterHost == null) return;
            _characterHost.CharacterChanged -= OnCharacterChangedForProfiles;
            _characterHost.EmotionImageChanged -= OnEmotionImageChangedForProfiles;
            _characterHost = null;
        }

        /// <summary>캐릭터 교체 이벤트 → 프로필 재대입.</summary>
        private void OnCharacterChangedForProfiles(LoadedCharacter _) => RefreshProfiles();
        /// <summary>감정 이미지 슬롯 변경 이벤트 → 프로필 재대입(어느 슬롯이든 전체를 다시 훑는다).</summary>
        private void OnEmotionImageChangedForProfiles(string _) => RefreshProfiles();

        /// <summary>슬롯 이름 → 프로필 스프라이트: 현재 캐릭터의 감정 이미지가 우선, 없으면 내장 emotionSprite 폴백(EmotionImageResolver).</summary>
        private Sprite ResolveProfile(string slot)
            => EmotionImageResolver.Resolve(_characterHost != null ? _characterHost.Current : null, emotionSprite, slot);

        /// <summary>
        /// 떠 있는 어시스턴트 행의 프로필 스프라이트를 슬롯 기준으로 다시 대입한다(로그 창이 닫혀 있으면 행이 없어 no-op).
        /// 로그 창은 열 때마다 서버에서 다시 받아 행을 새로 만들므로, 이 메서드는 "열어 둔 채 바뀐 경우"만 담당한다.
        /// </summary>
        public void RefreshProfiles()
        {
            if (chatContainer == null) return;
            foreach (var row in chatContainer.GetComponentsInChildren<ChatRow>(true))
            {
                if (row.IsUser || row.Profile == null) continue;
                var pic = row.Profile.Find("Picture")?.GetComponent<Image>();
                if (pic == null) continue;   // 생성 시 폴백조차 없던 행 — 새로 만들지 않는다
                var sprite = ResolveProfile(string.IsNullOrEmpty(row.EmotionSlot) ? EmotionImageSlots.Idle : row.EmotionSlot);
                if (sprite != null) pic.sprite = sprite;
            }
        }

        #endregion

        #region Log Item Creation (로그 아이템 생성)

        /// <summary>한 프레임에 행을 만드는 시간 상한(ms, P27) — 개수(10행) 대신 시간으로 자른다. 넘으면 배치 끝에 한 번만 레이아웃을 확정하고 다음 프레임으로.</summary>
        const double RowBuildBudgetMs = 6.0;

        /// <summary>
        /// 로그 아이템들을 코루틴을 통해 분산 생성합니다. (프레임 드랍 방지)
        /// 배치는 시간 예산(RowBuildBudgetMs)으로 자르고, 강제 레이아웃(PinScrollToBottom)은 배치 끝에 한 번 — 행 실측은 ChatRow가
        /// 기억하므로(P27) 강제 레이아웃이 기존 행을 다시 재지 않는다(구 방식: 10행마다 전 행 × TMP 실측 = 전체 O(N²)).
        /// </summary>
        private IEnumerator CreatePrefabsRoutine(List<LogData> logDataList)
        {
            // 4차 F4: 행은 ChatRowBuilder 코드 생성 — logData 프리팹 의존 제거
            if (chatContainer == null) yield break;

            // ID 오름차순 정렬 (과거 -> 최신)
            // 일반적인 메신저처럼 과거 대화가 위, 최신 대화가 아래에 위치하도록 함
            logDataList.Sort((a, b) => a.id.CompareTo(b.id));

            var batchClock = System.Diagnostics.Stopwatch.StartNew();   // 이번 프레임 배치에 쓴 시간

            // 최신부터 거꾸로 채운다(2026-09-11): 최신 행을 먼저 만들어 맨 아래에 두고, 옛 행은
            // SetAsFirstSibling으로 위에 끼워 넣으며 배치마다 바닥에 고정한다. 그래서 첫 프레임부터
            // 최신 대화가 보이고 옛 대화는 위로 조용히 쌓인다 — 위에서부터 채우고 끝에 한 번
            // 내리던 구 방식은 로그가 많을수록 옛 대화를 보다가 튀었다.
            bool conversationOnly = S.Current != null && S.Current.misc.logConversationOnly;
            for (int i = logDataList.Count - 1; i >= 0; i--)
            {
                var log = logDataList[i];
                // 시스템이 먼저 말을 건 턴(알림 감지·화면 관찰)은 '대화만 보기'에서 숨긴다.
                if (!ChatLogFilter.ShouldShow(log.user, conversationOnly)) continue;
                var entry = CreateSingleLogItem(log);
                if (entry != null) entry.SetAsFirstSibling();

                if (batchClock.Elapsed.TotalMilliseconds >= RowBuildBudgetMs)
                {
                    PinScrollToBottom();   // 배치 끝에 한 번 — 이번 프레임 렌더 전에 레이아웃을 확정하고 바닥 고정
                    yield return null;
                    batchClock.Restart();
                }
            }

            // 마지막 배치 고정 + 다음 프레임 한 번 더(늦게 확정되는 레이아웃 대비)
            PinScrollToBottom();
            yield return null;
            PinScrollToBottom();

            // 대화 경계선도 행 생성이 끝난 뒤 자리를 잡는다(같은 이유 — 도중에는 행이 계속 위로 끼어든다).
            // 선 한 줄(28px)만큼 내용이 늘어 최신 행이 바닥에서 밀려나지 않게 한 번 더 고정한다.
            PlaceWindowMarker();
            if (_windowMarker != null) PinScrollToBottom();

            // 안내는 행 생성이 끝난 뒤 맨 위에 붙인다 — 도중에 붙이면 매 행마다 도는
            // SetAsFirstSibling(위 루프)에 밀려 자리를 못 지킨다.
            ShowTruncatedNotice(_truncated);

            _createPrefabsCoroutine = null;
            FlushPendingAppends();   // 생성 중 도착한 log_added 푸시를 이어 붙인다 (LogController.Live)
        }

        /// <summary>
        /// 단일 로그 아이템(대화 왕복 1건)을 생성하고 데이터를 설정합니다.
        /// [4차 F4] 구 LogData 프리팹 Instantiate → ChatRowBuilder 코드 생성으로 교체:
        /// LogEntry(LogID) 아래 사용자 행(우측 Accent)·어시스턴트 행(좌측 프로필+
        /// Surface)을 쌓는다. 우클릭 히트(GetComponentInParent&lt;LogID&gt;)·개별 삭제
        /// (Destroy(엔트리))는 구 프리팹 루트 LogID와 동일하게 동작.
        /// </summary>
        private RectTransform CreateSingleLogItem(LogData log)
        {
            if (chatContainer == null) return null;
            var font = ChatFont();

            var entry = ChatRowBuilder.CreateEntry(chatContainer, log.id);

            string userName = OpenMascotAI.Localization.Loc.T("사용자");   // 유저 프로필 서버 이관(2026-08-27) — 사용자 행은 이름 미표시라 표시 영향 없음
            // 기본 캐릭터 이름(비었거나 기본값 그대로)이면 번역해 보인다 — 영어 화면 "Lucia Valentine"(스펙 2026-10-16 §5-5, 캐릭터 앱 C4a). 다른 이름은 그대로(사용자 데이터)
            string assistantName = OpenMascotAI.Layout.ChatSpeakerName.Assistant(S.Current.voice.callName);

            // 사용자 행 — 이름/프로필 없음(카톡 관례: 본인 메시지는 버블+시간만). 먼저 말 건 턴(알림 감지·화면 관찰)은 서버 마커 원문
            // (System:BackgroundEvent) 대신 캡션 한 줄로(C12 — 마커 상수는 서버 계약이라 그대로, 표시만 바꾼다).
            if (ChatLogFilter.IsBackgroundEvent(log.user))
                ChatRowBuilder.BuildCaption(entry, ChatLogFilter.BackgroundCaption, font);
            else
                ChatRowBuilder.Build(entry, true, userName, Display(log.user), log.userTime, null, font, log.user);

            // 어시스턴트 행
            var slot = EmotionImageSlots.ChatSlotFor(log.emotion);
            Sprite profile = ResolveProfile(slot);

            var assistantRow = ChatRowBuilder.Build(
                entry, false, assistantName, Display(log.assistant), log.assistantTime, profile, font, log.assistant);
            var chatRow = assistantRow.GetComponent<ChatRow>();
            if (chatRow != null) chatRow.EmotionSlot = slot;
            return entry;
        }

        /// <summary>검색어 강조 색(TMP mark) — 주의색(#FFB44D)을 반투명으로 깔아 글자는 그대로 읽힌다.</summary>
        const string SearchMarkColor = "#FFB44D55";

        /// <summary>말풍선에 보일 문구 — 검색 중이면 일치 부분을 강조한다(LogSearch.Highlight). 원문은 ChatRow.RawText가 따로 든다.</summary>
        private string Display(string text) => _query != null ? LogSearch.Highlight(text, _query, SearchMarkColor) : (text ?? "");

        /// <summary>대화 경계선 행(ChatRowBuilder.BuildWindowMarker). DeleteAllprefabs가 함께 지운다.</summary>
        private GameObject _windowMarker;

        /// <summary>
        /// 대화 경계선을 제자리에 둔다(C12) — 서버가 알려 준 경계(window_start_log_id) 다음 첫 행 위, 경계 뒤로 아직 대화가 없으면 맨 아래.
        /// 지금 그려진 행(‘대화만 보기’로 숨긴 행 제외) 기준이며, 검색 중에는 결과만 보이므로 그리지 않는다. 구버전 서버(경계 없음)도 그리지 않는다.
        /// </summary>
        private void PlaceWindowMarker()
        {
            if (_windowMarker != null) { Destroy(_windowMarker); _windowMarker = null; }
            if (_query != null || _windowStart == null || chatContainer == null) return;
            var ids = new List<int>();
            var entries = new List<Transform>();
            foreach (Transform child in chatContainer)
            {
                var id = child.GetComponent<LogID>();
                if (id == null) continue;
                ids.Add(id.LogIDNumber);
                entries.Add(child);
            }
            int index = LogWindowMarker.MarkerIndex(ids, _windowStart);
            if (index < 0) return;
            _windowMarker = ChatRowBuilder.BuildWindowMarker(chatContainer, LogWindowMarker.MarkerText, ChatFont());
            if (index < entries.Count) _windowMarker.transform.SetSiblingIndex(entries[index].GetSiblingIndex());
        }

        /// <summary>레이아웃을 즉시 확정하고 스크롤을 맨 아래(최신)로 고정한다.</summary>
        private void PinScrollToBottom()
        {
            if (scrollRect == null) return;
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = 0f;
        }

        /// <summary>
        /// 로그창 툴바의 '대화만 보기' 토글. 받아둔 목록으로 다시 그리므로 서버를 다시 부르지 않는다.
        /// 설정창 밖에서 켜는 값이라 Current에 직접 쓰고 즉시 저장한다
        /// (SettingsService.CarryOverExternalFields가 확인 시 Draft로 이월).
        /// </summary>
        public void SetConversationOnly(bool on)
        {
            S.EnsureInitialized();
            if (S.Current.misc.logConversationOnly == on) return;
            S.Current.misc.logConversationOnly = on;
            if (S.Draft != null) S.Draft.misc.logConversationOnly = on;   // 편집 중이면 확인 때 되돌아가지 않게
            S.Save();
            RebuildRows();
        }

        /// <summary>받아둔 목록으로 행을 다시 만든다(필터 변경용). 목록이 없으면 no-op.</summary>
        private void RebuildRows()
        {
            if (!_logsOpen || _lastLogData == null) return;
            if (_createPrefabsCoroutine != null) { StopCoroutine(_createPrefabsCoroutine); _createPrefabsCoroutine = null; }
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();   // 사라질 행을 가리키던 메뉴 정리
            DeleteAllprefabs();
            ShowEmptyHint(LogSearch.EmptyHint(IsServerConnected(), _lastLogData.Count, _query));
            if (_lastLogData.Count > 0)
                _createPrefabsCoroutine = StartCoroutine(CreatePrefabsRoutine(_lastLogData));
        }

        /// <summary>
        /// [4차 F4] 코드 생성 행·컨텍스트 메뉴용 폰트 — LOGPanel 하위 기존 TMP에서
        /// 1회 차용 후 캐시 (런타임 생성 TMP 기본 폰트에는 한글이 없다).
        /// </summary>
        private TMP_FontAsset ChatFont()
        {
            if (_chatFont != null) return _chatFont;
            var panels = _panelManager != null ? _panelManager.Panels : null;
            int idx = (int)UISettingEnums.PanelsEnum.LOGPanel;
            var panelGo = panels != null && idx < panels.Count ? panels[idx] : null;
            if (panelGo != null)
            {
                foreach (var t in panelGo.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t.font == null) continue;
                    _chatFont = t.font;
                    break;
                }
            }
            if (_chatFont == null) DebugLog.Verbose("[LogController] 폰트 참조용 TMP 미발견 — TMP 기본 폰트 사용(한글 미표시 가능)");
            return _chatFont;
        }

        #endregion
    }
}
