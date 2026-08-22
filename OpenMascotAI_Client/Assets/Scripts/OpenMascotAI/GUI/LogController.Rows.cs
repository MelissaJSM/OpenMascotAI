using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Server;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.GUI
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

        private void DetachCharacterHost()
        {
            if (_characterHost == null) return;
            _characterHost.CharacterChanged -= OnCharacterChangedForProfiles;
            _characterHost.EmotionImageChanged -= OnEmotionImageChangedForProfiles;
            _characterHost = null;
        }

        private void OnCharacterChangedForProfiles(LoadedCharacter _) => RefreshProfiles();
        private void OnEmotionImageChangedForProfiles(string _) => RefreshProfiles();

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

        /// <summary>
        /// 로그 아이템들을 코루틴을 통해 분산 생성합니다. (프레임 드랍 방지)
        /// </summary>
        private IEnumerator CreatePrefabsRoutine(List<LogData> logDataList)
        {
            // 4차 F4: 행은 ChatRowBuilder 코드 생성 — logData 프리팹 의존 제거
            if (chatContainer == null) yield break;

            // ID 오름차순 정렬 (과거 -> 최신)
            // 일반적인 메신저처럼 과거 대화가 위, 최신 대화가 아래에 위치하도록 함
            logDataList.Sort((a, b) => a.id.CompareTo(b.id));

            int count = 0;
            const int batchSize = 10; // 한 프레임당 생성 개수

            foreach (var log in logDataList)
            {
                CreateSingleLogItem(log);
                count++;

                if (count % batchSize == 0)
                {
                    yield return null; 
                }
            }

            // 스크롤 위치 초기화 (맨 아래로)
            if (scrollRect != null)
            {
                yield return null; 
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 0f; 
            }
            
            _createPrefabsCoroutine = null;
        }

        /// <summary>
        /// 단일 로그 아이템(대화 왕복 1건)을 생성하고 데이터를 설정합니다.
        /// [4차 F4] 구 LogData 프리팹 Instantiate → ChatRowBuilder 코드 생성으로 교체:
        /// LogEntry(LogID) 아래 사용자 행(우측 Accent)·어시스턴트 행(좌측 프로필+
        /// Surface)을 쌓는다. 우클릭 히트(GetComponentInParent&lt;LogID&gt;)·개별 삭제
        /// (Destroy(엔트리))는 구 프리팹 루트 LogID와 동일하게 동작.
        /// </summary>
        private void CreateSingleLogItem(LogData log)
        {
            if (chatContainer == null) return;
            var font = ChatFont();

            var entry = ChatRowBuilder.CreateEntry(chatContainer, log.id);

            string userName = S.Current.profile.userName == null || S.Current.profile.userName.Trim() == ""
                ? "사용자" : S.Current.profile.userName;
            string assistantName = S.Current.voice.callName == null || S.Current.voice.callName.Trim() == ""
                ? "루시아 발렌타인" : S.Current.voice.callName;

            // 사용자 행 — 이름/프로필 없음(카톡 관례: 본인 메시지는 버블+시간만)
            ChatRowBuilder.Build(entry, true, userName, log.user, log.userTime, null, font);

            // 어시스턴트 행 — 피드백/학습 반영분은 피드백 텍스트를 본문으로 (구 동작 유지)
            string assistantText = (log.isLearning || log.isFeedback) ? log.feedbackData : log.assistant;
            var slot = EmotionImageSlots.ChatSlotFor(log.emotion);
            Sprite profile = ResolveProfile(slot);

            var assistantRow = ChatRowBuilder.Build(
                entry, false, assistantName, assistantText, log.assistantTime, profile, font);
            var chatRow = assistantRow.GetComponent<ChatRow>();
            if (chatRow != null) chatRow.EmotionSlot = slot;
            if (log.isLearning || log.isFeedback)
                ChatRowBuilder.MarkFeedback(assistantRow); // 틴트+마커 (구 스프라이트 교체 대체)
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
