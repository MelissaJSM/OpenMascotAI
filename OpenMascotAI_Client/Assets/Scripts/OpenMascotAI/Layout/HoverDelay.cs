// ──────────────────────────────────────────────────────────────────────────────
// Layout/HoverDelay.cs
// 호버 라벨 지연 판정(C6 상태등 툴팁) — 커서가 한 항목 위에 ShowDelaySec 머물면 그 항목 번호를 내주고, 벗어나면 바로 -1.
// 라벨이 떠 있는 동안(또는 숨은 직후 잠깐) 옆 항목으로 옮기면 지연 없이 바로 바꾼다 — 등 사이 간격(6px)을 지날 때 끊기지 않게. 순수 상태기계.
// GUI/Widgets/StatusLights가 매 프레임 "커서 아래 등 번호"와 시각을 넘긴다.
// EN: Pure hover-delay state machine for the status-light tooltip: shows an index after the cursor rests on it for
//     ShowDelaySec, hides at once on leave, and switches instantly to a neighbour while (or shortly after) a label is shown.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>호버 라벨 지연 표시. 시각은 호출자가 주입한다(테스트 가능성).</summary>
    public sealed class HoverDelay
    {
        /// <summary>라벨을 띄우기 전 머무는 시간(초) — 지나가는 커서에는 띄우지 않는다.</summary>
        public const float ShowDelaySec = 0.35f;
        /// <summary>라벨이 숨은 뒤 이 시간 안에 다른 항목에 닿으면 지연 없이 띄운다(초) — 등 사이 간격을 지나는 순간.</summary>
        public const float SwitchGraceSec = 0.2f;

        int _candidate = -1;                      // 지금 커서 아래 항목(지연을 재는 대상)
        float _since;                             // _candidate 위에 올라온 시각
        int _shown = -1;                          // 지금 띄운 항목(-1 = 없음)
        float _hiddenAt = float.NegativeInfinity; // 라벨이 마지막으로 숨은 시각 — 바로 옆으로 옮길 때의 유예 기준

        /// <summary>이번 프레임에 띄울 항목 번호(-1 = 없음). hovered = 커서 아래 항목(-1 = 없음), now = 단조 증가 시각(초).</summary>
        public int Update(int hovered, float now)
        {
            if (hovered < 0)
            {
                if (_shown >= 0) _hiddenAt = now;
                _candidate = -1;
                _shown = -1;
                return -1;
            }
            if (hovered != _candidate)
            {
                _candidate = hovered;
                _since = now;
                // 라벨을 읽던 중(또는 막 숨긴 직후)에 옆 항목으로 — 다시 기다리게 하지 않는다.
                if (_shown >= 0 || now - _hiddenAt <= SwitchGraceSec)
                {
                    _shown = hovered;
                    return _shown;
                }
                _shown = -1;
            }
            if (_shown < 0 && now - _since >= ShowDelaySec) _shown = _candidate;
            return _shown;
        }
    }
}
