// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GeneralTabLines.cs
// 설정 창 '일반' 탭의 런타임 안내 줄 둘(스펙 2026-10-16 character-app-ui §3-6·§5-1, 캐릭터 앱 C4c) — 리얼톡 카드 머리 바로 아래 첫 설명
// "화면을 보고 먼저 말을 걸어요. 켜고 끄기는 트레이 메뉴 '리얼톡'에서 해요."(공통 §5-2 — 처음 나오는 고유 기능 이름에 한 줄 설명, 머리글은 짧게 두고
// 설명은 줄로), '내 감정' 카드(고급 — 카드째 숨는다) 맨 아래 실제 동작 안내. 글은 Settings/GeneralTabModel.
// 줄은 자비스 탭 카드의 비활성 RowTemplate을 복제한 안내 줄(TemplateRowFactory.Note — 글 길이만큼 늘어난다, 소리·마이크 탭 마이크 안내 줄과 같은 꼴)이고 이름 앞붙이
// SettingLevels.RuntimeRowPrefix(베이커 순서 검사·기동 자가 점검·표지 없는 줄 찾기 밖 — 카드의 단계를 따른다). 보이고 숨기는 것은 카드의 SetActive뿐(투명 창).
// 부르는 곳: UiRuntimeBootstrap.Install(말 시작·끝 감지 파일 카드 뒤 — 멱등, 이미 있으면 그대로).
// EN: Two runtime hint lines on the General tab — the RealTalk one-line description under the card header and the note under
//     "Send emotional state" (advanced card). Cloned from the Jarvis row template; reserved runtime-row names.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'일반' 탭 안내 줄 둘 — 리얼톡 첫 설명·'내 감정' 안내.</summary>
    public static class GeneralTabLines
    {
        /// <summary>리얼톡 카드 첫 설명 줄 이름(카드 머리 바로 아래).</summary>
        public const string RealTalkIntroName = SettingLevels.RuntimeRowPrefix + "RealTalkIntro";
        /// <summary>'내 감정' 카드 안내 줄 이름(카드 맨 아래).</summary>
        public const string EmotionHintName = SettingLevels.RuntimeRowPrefix + "EmotionHint";
        /// <summary>'알림 읽어 주기' 카드 첫 설명 줄 이름(카드 머리 바로 아래 — 점검 2026-11-17 CU-16).</summary>
        public const string NotificationIntroName = SettingLevels.RuntimeRowPrefix + "NotificationIntro";
        /// <summary>캐릭터 탭 '반응' 카드의 스위치 아래 설명 줄 이름 셋(점검 2026-11-17 CU-06).</summary>
        public const string IdleMotionHintName = SettingLevels.RuntimeRowPrefix + "IdleMotionHint",
                            TouchMotionHintName = SettingLevels.RuntimeRowPrefix + "TouchMotionHint",
                            EmotionCardHintName = SettingLevels.RuntimeRowPrefix + "EmotionCardHint";

        /// <summary>일반 페이지의 두 카드에 줄을 만든다(멱등). Content·자비스 RowTemplate이 없으면 경고 한 줄로 끝낸다.</summary>
        public static void Install(RectTransform settingRt)
        {
            var content = settingRt != null ? settingRt.Find("ContentArea/Etc/Viewport/Content") : null;   // 일반(페이지 이름은 옛 Etc 그대로)
            var template = RuntimeRows.RowTemplate(settingRt);
            if (content == null || template == null)
            {
                Debug.LogWarning("[SettingsView] 일반 탭 안내 줄 생략 — Content " + (content != null) + ", 자비스 RowTemplate " + (template != null));
                return;
            }
            int made = 0;
            var realTalk = content.Find("RealTalkCard");
            if (AddLine(realTalk, template, RealTalkIntroName, GeneralTabModel.RealTalkIntro, 1)) made++;   // 카드 머리(0) 바로 아래
            var emotion = content.Find("EmotionAnalysisCard");
            if (AddLine(emotion, template, EmotionHintName, GeneralTabModel.EmotionHint, emotion != null ? emotion.childCount : 0)) made++;   // 맨 아래
            // '알림 읽어 주기' 카드 첫 설명(점검 2026-11-17 CU-16 — 기본 보기에는 고르기 한 줄뿐이었다) — 리얼톡 첫 설명과 같은 자리(머리 바로 아래)
            var notification = content.Find("NotificationFilterCard");
            if (AddLine(notification, template, NotificationIntroName, GeneralTabModel.NotificationIntro, 1)) made++;
            Debug.Log("[SettingsView] 일반 탭 안내 줄 설치 — " + made + "/3 (리얼톡 첫 설명·'내 감정' 안내·알림 읽어 주기 첫 설명)");
            InstallReactionHints(settingRt, template);
        }

        /// <summary>
        /// 캐릭터 탭 '반응' 카드의 스위치 셋(대기 모션·터치 모션·감정 카드) 바로 아래에 한 줄 설명을 단다(점검 2026-11-17 CU-06 — 스위치만 있었다, 멱등).
        /// 일반 탭 줄과 같은 안내 줄(런타임 예약 이름 — 베이커 순서 검사·기동 자가 점검 밖, 카드의 기본 단계를 따른다). 카드나 그 스위치 줄이 없으면 그 줄만 건너뛴다.
        /// </summary>
        static void InstallReactionHints(RectTransform settingRt, RectTransform template)
        {
            var card = settingRt.Find("ContentArea/Menu/Viewport/Content/ReactionCard");   // 캐릭터(페이지 이름은 옛 Menu 그대로)
            if (card == null)
            {
                Debug.LogWarning("[SettingsView] 캐릭터 탭 '반응' 카드 안내 줄 생략 — 카드 없음");
                return;
            }
            int made = 0;
            if (AddLineAfter(card, "IsIdleMotion", template, IdleMotionHintName, GeneralTabModel.IdleMotionHint)) made++;
            if (AddLineAfter(card, "IsTouchMotion", template, TouchMotionHintName, GeneralTabModel.TouchMotionHint)) made++;
            if (AddLineAfter(card, "IsThinkBalloon", template, EmotionCardHintName, GeneralTabModel.EmotionCardHint)) made++;
            Debug.Log("[SettingsView] 캐릭터 탭 '반응' 카드 안내 줄 설치 — " + made + "/3 (대기 모션·터치 모션·감정 카드)");
        }

        /// <summary>card의 rowName 줄 바로 아래에 안내 줄 하나 — 그 줄이 없으면 false(만들지 않는다).</summary>
        static bool AddLineAfter(Transform card, string rowName, RectTransform template, string name, string text)
        {
            var row = card.Find(rowName);
            return row != null && AddLine(card, template, name, text, row.GetSiblingIndex() + 1);
        }

        /// <summary>card의 index 자리에 안내 줄 하나 — 이미 있으면 그대로 true, 카드나 템플릿 라벨이 없으면 false.</summary>
        static bool AddLine(Transform card, RectTransform template, string name, string text, int index)
        {
            if (card == null) return false;
            if (card.Find(name) != null) return true;
            var label = TemplateRowFactory.Note(template, card, Loc.T(text));
            if (label == null) return false;
            var row = label.transform.parent;   // Note 줄("Note") — 라벨의 부모
            row.name = name;
            row.SetSiblingIndex(Mathf.Clamp(index, 0, card.childCount - 1));
            return true;
        }
    }
}
