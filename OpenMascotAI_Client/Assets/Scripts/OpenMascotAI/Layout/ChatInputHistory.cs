// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatInputHistory.cs
// 채팅 입력창의 ↑/↓ 직전 입력 불러오기(C13) — 보낸 글 최근 20개를 메모리에만 들고, ↑로 거슬러 오르고 ↓로 내려오며,
// 맨 아래를 지나면 불러오기 전에 쓰던 글로 돌아온다. GUI/InputHandler가 보낼 때 Push, 키를 누를 때 Older/Newer를 부른다. 순수.
// EN: In-memory history (last 20 sent messages) for Up/Down recall in the chat input; walking past the newest entry restores
//     the text that was being typed. Pushed and browsed by InputHandler. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 보낸 글 기록(파일에 남기지 않는다 — 앱을 끄면 사라진다). 탐색 중에 쓰던 글(draft)을 기억해 두었다가 ↓로 맨 아래를 지나면 돌려준다.
    /// 불러온 글을 고치기 시작하면 ResetBrowse로 탐색을 끝낸다 — 다음 ↑는 고치던 글을 새 draft로 삼아 최신부터 다시 오른다.
    /// </summary>
    public sealed class ChatInputHistory
    {
        /// <summary>기억하는 최대 개수 — 넘치면 가장 오래된 것부터 버린다.</summary>
        public const int Capacity = 20;

        readonly List<string> _sent = new List<string>();   // 오래된 → 최신
        int _index = -1;                                    // 탐색 중인 자리(-1 = 탐색 안 함)
        string _draft;                                      // 탐색을 시작할 때 입력창에 있던 글

        /// <summary>기억한 글 수.</summary>
        public int Count => _sent.Count;

        /// <summary>↑/↓로 기록을 오가는 중인가.</summary>
        public bool IsBrowsing => _index >= 0;

        /// <summary>보낸 글을 기록한다 — 빈 글·바로 앞과 같은 글은 건너뛴다. 탐색은 끝낸다.</summary>
        public void Push(string sent)
        {
            ResetBrowse();
            if (string.IsNullOrWhiteSpace(sent)) return;
            if (_sent.Count > 0 && _sent[_sent.Count - 1] == sent) return;
            _sent.Add(sent);
            if (_sent.Count > Capacity) _sent.RemoveAt(0);
        }

        /// <summary>
        /// ↑ — 한 칸 더 오래된 글. 탐색을 막 시작하면 currentText를 쓰던 글로 기억하고 최신 글을 준다. 가장 오래된 글에서는 그대로.
        /// 기록이 비었으면 null(입력창을 바꾸지 않는다).
        /// </summary>
        public string Older(string currentText)
        {
            if (_sent.Count == 0) return null;
            if (_index < 0)
            {
                _draft = currentText ?? "";
                _index = _sent.Count - 1;
            }
            else if (_index > 0)
            {
                _index--;
            }
            return _sent[_index];
        }

        /// <summary>↓ — 한 칸 더 최신 글. 최신을 지나면 탐색을 끝내고 쓰던 글을 돌려준다. 탐색 중이 아니면 null.</summary>
        public string Newer()
        {
            if (_index < 0) return null;
            if (_index < _sent.Count - 1)
            {
                _index++;
                return _sent[_index];
            }
            var draft = _draft ?? "";
            ResetBrowse();
            return draft;
        }

        /// <summary>탐색을 끝낸다(쓰던 글 기억도 버린다) — 사용자가 불러온 글을 고치기 시작했을 때·보냈을 때.</summary>
        public void ResetBrowse()
        {
            _index = -1;
            _draft = null;
        }
    }
}
