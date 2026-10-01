// ──────────────────────────────────────────────────────────────────────────────
// Settings/TransparentWindowRules.cs
// 투명 창 전제(D3D11·플립 모델 OFF·DWM·WS_EX_LAYERED)의 순수 판정 — 빌드 위반 목록과 기동 자가 점검 보고.
// Editor/PlayerBuild가 BuildViolations로 빌드를 막고, Windows/Display/TransparentApp이 SelfCheck 결과를 로그에 남긴다.
// EN: Pure checks for the transparent-window preconditions — build-setting violations (PlayerBuild guard)
//     and the runtime self-check report (TransparentApp).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;
using UnityEngine.Rendering;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 투명 창(TransparentApp)이 성립하는 전제의 순수 판정 — 빌드 가드(PlayerBuild)와 기동 자가 점검(TransparentApp)이 쓴다.
    ///
    /// 전제: DwmExtendFrameIntoClientArea(-1) + WS_EX_LAYERED + 알파 0 클리어 방식은 <b>D3D11 + DXGI 플립 모델 스왑체인 OFF</b>
    /// (BitBlt 모델)에서만 창이 투명해진다. HWND 스왑체인은 플립 모델에서 알파를 무시하고, D3D12/Vulkan엔 BitBlt 선택지가 없다.
    /// 누가 Player Settings를 건드리면 검은 전체화면 창이 뜨는데 아무도 알려 주지 않으므로 빌드에서 막고 기동 시 로그로 남긴다.
    /// </summary>
    public static class TransparentWindowRules
    {
        /// <summary>WS_EX_LAYERED 확장 스타일 비트 — SelfCheck가 exStyle에서 확인한다.</summary>
        public const uint WsExLayered = 0x00080000;

        /// <summary>빌드 설정 위반 목록(비어 있으면 통과). graphicsApis = GraphicsDeviceType 정수 목록(Windows 스탠드얼론).</summary>
        public static List<string> BuildViolations(IReadOnlyList<int> graphicsApis, bool automaticApis, bool flipModelSwapchain)
        {
            var v = new List<string>();
            if (automaticApis)
                v.Add("Windows 그래픽 API가 '자동'이다 — Direct3D11 단독으로 고정해야 한다(투명 창은 D3D11 BitBlt 전제)");
            if (graphicsApis == null || graphicsApis.Count == 0)
                v.Add("Windows 그래픽 API 목록이 비어 있다 — Direct3D11 단독이어야 한다");
            else
            {
                var bad = new List<string>();
                foreach (var api in graphicsApis)
                    if (api != (int)GraphicsDeviceType.Direct3D11) bad.Add(((GraphicsDeviceType)api).ToString());
                if (bad.Count > 0)
                    v.Add("Windows 그래픽 API에 Direct3D11 외 항목이 있다: " + string.Join(", ", bad) + " — D3D11 단독이어야 한다(다른 API는 BitBlt 스왑체인이 없어 창이 불투명해진다)");
            }
            if (flipModelSwapchain)
                v.Add("'Use DXGI flip model swapchain for D3D11'이 켜져 있다 — 플립 모델은 HWND 알파를 무시해 투명 창이 깨진다. 꺼야 한다");
            return v;
        }

        /// <summary>
        /// 기동 자가 점검. deviceType = SystemInfo.graphicsDeviceType, dwmHr = DwmExtendFrameIntoClientArea 반환(HRESULT, 0 = S_OK),
        /// compositionEnabled = DwmIsCompositionEnabled, exStyle = 스타일 적용 뒤 GetWindowLong(GWL_EXSTYLE). 창 핸들은 있다고 본다.
        /// </summary>
        public static bool SelfCheck(int deviceType, int dwmHr, bool compositionEnabled, uint exStyle, out string report)
            => SelfCheck(deviceType, dwmHr, compositionEnabled, exStyle, true, out report);

        /// <summary>
        /// 기동 자가 점검 — hasWindowHandle=false면 "창 핸들 0"(메인 창을 끝내 못 찾음, D20)을 원인으로 적고, 핸들에 딸린 항목
        /// (DWM 확장 프레임·WS_EX_LAYERED)은 그 결과일 뿐이라 건너뛴다. 나머지 인자는 다른 오버로드와 같다.
        /// </summary>
        public static bool SelfCheck(int deviceType, int dwmHr, bool compositionEnabled, uint exStyle, bool hasWindowHandle, out string report)
        {
            var fails = new List<string>();
            if (!hasWindowHandle)
                fails.Add("창 핸들 0(메인 창을 찾지 못함 — 투명화·클릭 투과·트레이가 빠진다)");
            if (deviceType != (int)GraphicsDeviceType.Direct3D11)
                fails.Add("그래픽 장치가 " + ((GraphicsDeviceType)deviceType) + " (Direct3D11이어야 투명 창 성립)");
            if (hasWindowHandle && dwmHr != 0)
                fails.Add("DwmExtendFrameIntoClientArea 실패 hr=0x" + dwmHr.ToString("X8"));
            if (!compositionEnabled)
                fails.Add("DWM 합성 꺼짐(DwmIsCompositionEnabled=false)");
            if (hasWindowHandle && (exStyle & WsExLayered) == 0)
                fails.Add("WS_EX_LAYERED 미적용(exStyle=0x" + exStyle.ToString("X8") + ")");

            if (fails.Count == 0) { report = "투명 창 자가 점검 OK (D3D11 · DWM 확장 프레임 · WS_EX_LAYERED)"; return true; }
            var sb = new StringBuilder("투명 창 자가 점검 실패 — ");
            sb.Append(string.Join(" / ", fails));
            report = sb.ToString();
            return false;
        }
    }
}
