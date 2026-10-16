// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatSpeakerName.cs
// 대화 기록 창 어시스턴트 행의 이름(스펙 2026-10-16 character-app-ui §5-5, 캐릭터 앱 C4a) — 서버가 준 캐릭터 이름(voice.callName)이 비었거나 기본 캐릭터 이름
// 그대로면 기본 이름을 번역해 보인다(영어 화면 "Lucia Valentine" — 관리 패널의 영어 캐릭터 이름 "Lucia"와 같은 캐릭터). 그 밖의 이름(서버에서 바꾼 이름)은
// 사용자 데이터라 그대로다. 값(voice.callName — 이름 부르기 매칭에 쓰인다)·한국어 이름·말풍선 대사는 바꾸지 않는다(공통 설계 §10). 순수 — EditMode ChatSpeakerNameTests.
// 부르는 곳: GUI/Log/LogController.Rows(어시스턴트 행).
// EN: Assistant name in the chat history window — the default character name is translated (English "Lucia Valentine"); any other
//     name given by the server is user data and shown as is. The stored value and the balloon lines stay untouched.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>대화 기록 창 어시스턴트 행 이름(순수).</summary>
    public static class ChatSpeakerName
    {
        /// <summary>
        /// 기본 캐릭터 이름 — Settings/AppSettings의 voice.callName 기본값·Settings/LegacyMigration의 기본값과 같은 글(그쪽은 저장값이라 번역하지 않는다).
        /// </summary>
        public const string DefaultCharacterName = "루시아 발렌타인";   // loc-key — 표시할 때 Loc.T(영어 "Lucia Valentine")

        /// <summary>어시스턴트 행 이름 — 비었거나(앞뒤 공백 무시) 기본 이름 그대로면 기본 이름의 번역, 아니면 받은 이름(앞뒤 공백만 뗀다).</summary>
        public static string Assistant(string callName)
        {
            var name = (callName ?? "").Trim();
            return name.Length == 0 || name == DefaultCharacterName ? Loc.T(DefaultCharacterName) : name;
        }
    }
}
