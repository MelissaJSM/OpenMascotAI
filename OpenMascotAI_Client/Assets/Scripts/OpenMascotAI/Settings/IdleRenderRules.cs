using System;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 유휴 렌더 절감의 순수 규칙 — IdleRenderController(Unity 결합부)가 프레임 제한을 얼마로 낮출지 여기서 정한다.
    ///
    /// 왜: 투명 창은 모니터 전체 크기의 서피스를 DWM이 프레임마다 합성한다(2026-09-10 투명화 검토). 마우스가 캐릭터·UI 위에 없고
    /// 창도 안 열려 있고 답변 중도 아니면 화면에 보이는 건 호흡·깜빡임·대기 모션뿐이라, 30fps로 낮춰도 티가 안 나면서
    /// GPU·DWM 합성·CPU 루프 비용이 준다.
    ///
    /// 왜 OnDemandRendering이 아닌가: 2026-09-10 실측에서 renderFrameInterval=10을 넣어도 Time.renderedFrameCount가 매 프레임
    /// 올라가고(2998/2998) CPU·GPU가 전혀 안 줄었다(BitBlt 스왑체인 빌드). 그래서 vSync 0 + targetFrameRate로 루프 자체를 낮춘다 —
    /// Update(입력·히트 테스트)도 30Hz가 되지만 마우스가 캐릭터에 닿는 프레임(≤33ms)에 즉시 원래 값으로 돌아온다.
    /// </summary>
    public static class IdleRenderRules
    {
        /// <summary>유휴 시 프레임 제한.</summary>
        public const int IdleFps = 30;

        /// <summary>현재 렌더 기준 fps. VSync면 주사율/vSyncCount, 아니면 targetFrameRate(미설정·0 이하면 주사율).</summary>
        public static double BaseFps(int vSyncCount, double refreshRate, int targetFrameRate)
        {
            if (vSyncCount > 0) return refreshRate / vSyncCount;
            return targetFrameRate > 0 ? targetFrameRate : refreshRate;
        }

        /// <summary>바쁨 = 프로그램 집중 모드(마우스가 캐릭터·UI 위/드래그/캡처 오버레이) ∪ 창 열림 ∪ 답변 진행 중.</summary>
        public static bool IsBusy(bool programFocus, bool anyPanelOpen, bool answering)
            => programFocus || anyPanelOpen || answering;

        /// <summary>낮출 가치가 있는가 — 바쁘지 않고, 기준 fps가 IdleFps보다 뚜렷이 높을 때(이미 30 이하면 손대지 않는다).</summary>
        public static bool ShouldThrottle(bool busy, double baseFps, int idleFps = IdleFps)
        {
            if (busy) return false;
            if (double.IsNaN(baseFps) || double.IsInfinity(baseFps) || baseFps <= 0) return false;
            return baseFps > idleFps + 1.0;
        }

        /// <summary>디버그 탭 표시용.</summary>
        public static string Describe(bool throttled)
            => throttled ? "렌더 " + IdleFps + "fps(유휴)" : "렌더 매 프레임";
    }
}
