// ──────────────────────────────────────────────────────────────────────────────
// Layout/DisplayChangeDebounce.cs
// 디스플레이 구성 변경(WM_DISPLAYCHANGE) 알림을 모았다가 마지막 알림 뒤 QuietSec이 지나면 한 번만 내보내는 순수 디바운서(D37).
// Windows/Tray/TrayIconService가 서브클래싱한 창 프로시저에서 Note를, Update에서 TakeDue를 부른다.
// EN: Pure debouncer for display-configuration change messages — collapses a burst into one firing QuietSec after the
//     last message. Fed by the tray's subclassed window procedure and polled from its Update.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>
    /// WM_DISPLAYCHANGE 디바운스(순수, 단일 스레드). 모니터를 꽂고 빼거나 해상도를 바꾸면 메시지가 짧은 사이에 여러 번 온다 —
    /// 그때마다 표시 모니터를 다시 적용하면 이동 코루틴이 서로를 끊고 갈아탄다. 마지막 메시지 뒤 QuietSec 조용하면 한 번만 알린다. 시각 단위는 초.
    /// </summary>
    public sealed class DisplayChangeDebounce
    {
        /// <summary>마지막 메시지 뒤 이만큼(초) 조용하면 내보낸다.</summary>
        public const double QuietSec = 1.0;

        bool _pending;       // 내보내지 않은 변경이 있다
        double _lastNoteAt;  // 마지막 메시지 시각

        /// <summary>내보내지 않은 변경이 있는가.</summary>
        public bool Pending => _pending;

        /// <summary>변경 메시지를 받았다 — 대기를 (다시) 시작한다.</summary>
        public void Note(double now)
        {
            _pending = true;
            _lastNoteAt = now;
        }

        /// <summary>내보낼 때가 됐으면 true를 한 번 돌려주고 대기를 비운다.</summary>
        public bool TakeDue(double now)
        {
            if (!_pending || now - _lastNoteAt < QuietSec) return false;
            _pending = false;
            return true;
        }
    }
}
