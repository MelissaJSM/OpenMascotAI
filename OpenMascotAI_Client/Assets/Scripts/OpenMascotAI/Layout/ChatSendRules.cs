// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatSendRules.cs
// 채팅 입력 전송 판정(C2·C4) — 빈 글·키보드 입력 끔·잠금·설정창 열림·서버 미연결을 우선순위대로 하나의 판정으로 접고,
// 막혔을 때의 안내 문구와 "입력창을 비울지"를 정한다. 순수. GUI/InputHandler.ProcessInput이 매 전송마다 묻는다.
// EN: Pure send gate for the chat input (C2/C4): folds empty text, keyboard-input-off, lock, open settings window and offline
//     into one verdict, with the notice to show and whether the typed text is cleared. Asked by InputHandler.ProcessInput.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>채팅 전송 판정. Send만 실제로 보낸다 — 나머지는 글을 입력창에 남긴다.</summary>
    public enum ChatSendVerdict
    {
        /// <summary>보낸다.</summary>
        Send,
        /// <summary>보낼 글이 없다(빈 Enter) — 아무 안내도 하지 않는다.</summary>
        Empty,
        /// <summary>설정의 "키보드 입력"이 꺼져 있다 — 입력창이 숨어 있어 안내할 대상이 없다(목소리 입력은 해당 없음).</summary>
        KeyboardOff,
        /// <summary>잠금 화면이 떠 있다.</summary>
        Locked,
        /// <summary>설정창이 열려 있다.</summary>
        SettingsOpen,
        /// <summary>서버에 연결돼 있지 않다.</summary>
        Offline,
    }

    /// <summary>
    /// 채팅 전송 판정 규칙. 우선순위: 빈 글 &gt; 키보드 입력 끔 &gt; 잠금 &gt; 설정창 &gt; 미연결 &gt; 보냄.
    /// 빈 글이 맨 앞인 이유 — 설정창을 연 채 빈 Enter를 눌렀을 때 "닫은 뒤에 보내 주세요"가 뜨면 소음이다.
    /// 전에는 잠금·설정창·미연결이어도 입력창을 무조건 비워 쓴 글이 사라졌다(C2).
    /// </summary>
    public static class ChatSendRules
    {
        /// <summary>판정. fromVoice = 음성 인식으로 들어온 말(키보드 입력 설정과 무관하다 — "목소리로만 대화할 때" 끄는 설정이다).</summary>
        public static ChatSendVerdict Decide(string text, bool fromVoice, bool keyboardEnabled, bool locked, bool settingsOpen, bool connected)
        {
            if (string.IsNullOrWhiteSpace(text)) return ChatSendVerdict.Empty;
            if (!fromVoice && !keyboardEnabled) return ChatSendVerdict.KeyboardOff;
            if (locked) return ChatSendVerdict.Locked;
            if (settingsOpen) return ChatSendVerdict.SettingsOpen;
            if (!connected) return ChatSendVerdict.Offline;
            return ChatSendVerdict.Send;
        }

        /// <summary>막혔을 때 띄울 안내(말풍선·잠금 화면). 안내가 필요 없는 판정은 null.</summary>
        public static string Notice(ChatSendVerdict verdict) => verdict switch
        {
            ChatSendVerdict.Offline => Loc.T("서버에 연결된 뒤에 보낼 수 있어요"),
            ChatSendVerdict.SettingsOpen => Loc.T("설정창을 닫은 뒤에 보내 주세요"),
            ChatSendVerdict.Locked => Loc.T("잠금을 푼 뒤에 보내 주세요"),
            _ => null,
        };

        /// <summary>입력창을 비우는가 — 실제로 보냈을 때만. 보내지 못한 글은 남겨 다시 보낼 수 있게 한다.</summary>
        public static bool ClearsInput(ChatSendVerdict verdict) => verdict == ChatSendVerdict.Send;
    }
}
