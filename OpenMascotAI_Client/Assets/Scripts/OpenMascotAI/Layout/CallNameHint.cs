// ──────────────────────────────────────────────────────────────────────────────
// Layout/CallNameHint.cs
// 음성 탭 "호출 활성화" 토글 아래 안내 줄(C11) — 켜면 어떤 이름이 들어간 말에만 반응하는지 지금 호출명으로 보여 준다. 순수.
// 호출명은 서버 캐릭터 이름이라 접속 때마다 바뀔 수 있다 — GUI/SettingsUi/CallNameHintLine이 탭이 보일 때 다시 그린다.
// 조사는 이름 마지막 음절의 받침으로 이/가를 고른다(한글 음절이 아니면 이(가) 그대로, K6 검토).
// EN: The one-line hint under the Voice tab's "call activation" toggle (C11), showing the current call name. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>호출 활성화 안내 문구.</summary>
    public static class CallNameHint
    {
        /// <summary>호출명이 있으면 그 이름을, 없으면(아직 서버에 붙기 전) 일반 문구를 쓴다.</summary>
        public static string Text(string callName)
        {
            var name = (callName ?? "").Trim();
            if (name.Length == 0) return Loc.T("켜면 캐릭터 이름이 들어간 말에만 반응해요");
            char lastChar = name[name.Length - 1];
            if (!IsHangulSyllable(lastChar))
                return Loc.F("켜면 '{0}'이(가) 들어간 말에만 반응해요", name);   // 영문 등 — 받침을 글자로 알 수 없다
            return HasFinalConsonant(lastChar)
                ? Loc.F("켜면 '{0}'이 들어간 말에만 반응해요", name)             // 받침 있음(…타인 → 이)
                : Loc.F("켜면 '{0}'가 들어간 말에만 반응해요", name);            // 받침 없음(…요리 → 가)
        }

        /// <summary>완성형 한글 음절(가~힣)인가.</summary>
        static bool IsHangulSyllable(char c) => c >= 0xAC00 && c <= 0xD7A3;

        /// <summary>한글 음절에 받침(종성)이 있는가 — 음절 번호를 28(종성 수+1)로 나눈 나머지가 0이면 받침 없음.</summary>
        static bool HasFinalConsonant(char c) => (c - 0xAC00) % 28 != 0;
    }
}
