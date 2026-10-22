// ──────────────────────────────────────────────────────────────────────────────
// Layout/CaptureHotkeyRules.cs
// 전역 캡처 핫키(기본 Pause/Shift+Pause — 설정에서 바꿀 수 있다, F8/C9)와 트레이 '화면 캡처'의 순수 판정 — 눌림을 캡처로 쓸지, 조용히 버릴지(잠금),
// 이유를 안내하고 버릴지(미연결·소형 모델), 안내 문구·연타 억제·핫키 등록 실패 안내(다섯 동작 공통). Capture/SnippingOverlay·Capture/GlobalHotkey가 쓴다.
// EditMode 테스트 대상.
// EN: Pure rules for the global capture hotkeys (and the tray "Screen capture" item) — capture, drop silently (locked) or drop with a
//     one-line notice (not connected / model cannot see images), notice throttling and the registration-failure notice for all hotkeys.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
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

        /// <summary>RegisterHotKey 실패 코드 ERROR_HOTKEY_ALREADY_REGISTERED — 윈도우나 다른 프로그램이 같은 조합을 먼저 등록했다(Settings.HotkeyRules와 같은 값).</summary>
        public const int ErrorHotkeyAlreadyRegistered = 1409;

        /// <summary>
        /// 핫키 등록 실패 안내(번역됨) — 등록하지 못한 조합(키 표기 "Shift+Pause"는 번역하지 않는다)과 실패 코드를 받아 바꾸는 곳을 알려 준다. 실패가 없으면 "".
        /// 이미 등록된 조합(1409)만 "Windows나 다른 프로그램이 쓰고 있어"라고 하고, 다른 코드는 코드를 적은 일반 문장으로 쓴다(둘 다 있으면 두 줄, 같은 코드는 한 번).
        /// 전역 핫키를 고를 수 있게 되면서(보고서 F8/C9) 캡처 키 둘만이 아니라 다섯 동작 모두가 대상이다. 바꾸는 곳은 설정 '일반' 탭(옛 기타 탭 — 캐릭터 앱 C4c, 스펙 2026-10-16 §5-2).
        /// </summary>
        public static string RegisterFailedText(IReadOnlyList<(string combo, int error)> failures)
        {
            if (failures == null || failures.Count == 0) return "";
            var inUse = new List<string>();
            var other = new List<string>();
            var codes = new List<int>();
            foreach (var (combo, error) in failures)
            {
                if (error == ErrorHotkeyAlreadyRegistered) { inUse.Add(combo); continue; }
                other.Add(combo);
                if (!codes.Contains(error)) codes.Add(error);
            }
            string inUseText = inUse.Count == 0 ? null
                : Loc.F("Windows나 다른 프로그램이 {0} 키를 쓰고 있어 단축키로 등록하지 못했어요 — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요", string.Join(", ", inUse));
            string otherText = other.Count == 0 ? null
                : Loc.F("{0} 키를 단축키로 등록하지 못했어요 (오류 {1}) — 설정 '일반' 탭의 '단축키'에서 바꿀 수 있어요", string.Join(", ", other), string.Join(", ", codes));
            if (inUseText == null) return otherText;
            return otherText == null ? inUseText : inUseText + "\n" + otherText;
        }
    }
}
