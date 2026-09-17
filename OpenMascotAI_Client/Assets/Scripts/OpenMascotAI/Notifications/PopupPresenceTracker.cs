// ──────────────────────────────────────────────────────────────────────────────
// Notifications/PopupPresenceTracker.cs
// 창 핸들 집합의 "새로 나타남" 감지(순수 로직). Windows/Watchers/KakaoPopupWatcher가 스캔 스레드마다 새 인스턴스를 만들어
// 매 스캔 Update를 부르고, 반환된 새 창만 알림으로 다룬다.
// EN: Pure diff of window-handle sets across scans — reports only handles that were absent last time, treating the
//     first scan as a silent baseline. One instance per KakaoPopupWatcher scan loop.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Notifications
{
    /// <summary>
    /// 스캔마다 관찰된 창 핸들 집합을 받아, "이전 스캔에 없다가 새로 나타난" 창만 골라낸다.
    /// 첫 스캔은 기준선(baseline)으로만 삼고 아무것도 보고하지 않는다 —
    /// 워처 시작 시점에 이미 떠 있던 상주 창을 알림 팝업으로 오인하지 않기 위함.
    /// </summary>
    public class PopupPresenceTracker
    {
        /// <summary>직전 스캔에서 본 창 핸들.</summary>
        private readonly HashSet<IntPtr> _present = new HashSet<IntPtr>();
        /// <summary>첫 스캔(기준선)을 지났는가 — false인 동안은 아무것도 보고하지 않는다.</summary>
        private bool _baselined;

        /// <summary>
        /// 현재 스캔에서 관찰된 창 집합을 반영하고, 새로 나타난 창 목록을 반환한다.
        /// </summary>
        public List<IntPtr> Update(IReadOnlyCollection<IntPtr> currentWindows)
        {
            var appeared = new List<IntPtr>();

            if (_baselined)
            {
                foreach (var hwnd in currentWindows)
                    if (!_present.Contains(hwnd))
                        appeared.Add(hwnd);
            }
            else
            {
                _baselined = true;
            }

            _present.Clear();
            foreach (var hwnd in currentWindows)
                _present.Add(hwnd);

            return appeared;
        }
    }
}
