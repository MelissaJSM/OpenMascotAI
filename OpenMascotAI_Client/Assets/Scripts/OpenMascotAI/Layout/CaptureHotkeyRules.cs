// ──────────────────────────────────────────────────────────────────────────────
// Layout/CaptureHotkeyRules.cs
// 전역 캡처 핫키(Pause/Shift+Pause)의 순수 판정 — 눌림을 캡처로 쓸지, 조용히 버릴지(잠금), 이유를 안내하고 버릴지(미연결·소형 모델),
// 안내 문구·연타 억제·핫키 등록 실패 안내. Capture/SnippingOverlay·Capture/GlobalHotkey가 쓴다. EditMode 테스트 대상.
// EN: Pure rules for the global capture hotkeys — capture, drop silently (locked) or drop with a one-line notice
//     (not connected / model cannot see images), notice throttling and the registration-failure notice.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>핫키 눌림 처리 결과.</summary>
    public enum CaptureHotkeyVerdict
    {
        /// <summary>캡처한다.</summary>
        Capture,
        /// <summary>잠금 화면 중 — 조용히 버린다(잠긴 채 찍는 우회 통로 차단, 기존 규칙).</summary>
        DropSilently,
        /// <summary>서버가 아직 준비되지 않았다 — 버리고 "연결된 뒤에" 안내.</summary>
        DropNotConnected,
        /// <summary>서버는 준비됐지만 모델이 이미지를 못 본다 — 버리고 이유 안내.</summary>
        DropUnsupportedModel,
    }

    /// <summary>
    /// 캡처 핫키 판정(스펙 2026-09-29 D28). 전에는 캡처할 수 없는 동안 눌린 플래그를 소비하지 않아, 서버가 꺼진 동안 누른 Pause가
    /// 재연결 순간 뒤늦게 선택 오버레이를 띄웠다. 이제 조건이 안 맞으면 눌림을 버리고 이유를 한 번 알려 준다(조용한 무반응 방지).
    /// </summary>
    public static class CaptureHotkeyRules
    {
        /// <summary>같은 안내를 다시 띄우기까지의 간격(초) — 연타해도 말풍선이 쌓이지 않게.</summary>
        public const float NoticeCooldownSec = 5f;

        /// <summary>
        /// 눌림 판정. locked = 잠금 화면 중, canCapture = 캡처 가능 상태(RuntimeState.CanPressedPicture — 헬스 OK·이미지 지원 모델),
        /// serverReady = 연결돼 헬스체크까지 끝났는가(안 됐으면 "연결된 뒤에", 됐는데 막혔으면 모델 탓).
        /// </summary>
        public static CaptureHotkeyVerdict Judge(bool locked, bool canCapture, bool serverReady)
        {
            if (locked) return CaptureHotkeyVerdict.DropSilently;
            if (canCapture) return CaptureHotkeyVerdict.Capture;
            return serverReady ? CaptureHotkeyVerdict.DropUnsupportedModel : CaptureHotkeyVerdict.DropNotConnected;
        }

        /// <summary>버린 이유 안내 문구(번역됨). 안내가 없는 판정은 "".</summary>
        public static string NoticeText(CaptureHotkeyVerdict verdict)
        {
            switch (verdict)
            {
                case CaptureHotkeyVerdict.DropNotConnected: return Loc.T("서버에 연결된 뒤에 캡처할 수 있어요");
                case CaptureHotkeyVerdict.DropUnsupportedModel: return Loc.T("지금 서버 모델은 이미지를 볼 수 없어서 캡처할 수 없어요");
                default: return "";
            }
        }

        /// <summary>안내를 띄워도 되는가 — 마지막 안내 뒤 NoticeCooldownSec이 지났을 때만(처음은 lastNoticeAt = -∞).</summary>
        public static bool ShouldNotice(float now, float lastNoticeAt) => now - lastNoticeAt >= NoticeCooldownSec;

        /// <summary>
        /// 핫키 등록 실패 안내(번역됨) — 어떤 키인지 적는다(Pause = 영역 캡처, Shift+Pause = 전체 화면 캡처). 실패가 없으면 "".
        /// 키 이름은 번역하지 않는다(키보드 표기 그대로).
        /// </summary>
        public static string RegisterFailedText(bool pauseFailed, bool shiftPauseFailed)
        {
            string keys = pauseFailed && shiftPauseFailed ? "Pause, Shift+Pause"
                        : pauseFailed ? "Pause"
                        : shiftPauseFailed ? "Shift+Pause"
                        : null;
            return keys == null ? "" : Loc.F("다른 프로그램이 {0} 키를 쓰고 있어 화면 캡처 단축키로 등록하지 못했어요", keys);
        }
    }
}
