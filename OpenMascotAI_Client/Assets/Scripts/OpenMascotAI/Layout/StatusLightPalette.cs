// ──────────────────────────────────────────────────────────────────────────────
// Layout/StatusLightPalette.cs
// 상태등 상태(StatusLightState) → UiTheme 색 매핑 — 순수 함수. 서버 등의 "연결 중"(C6)은 주황(Warning)이고 깜빡이지 않는다.
// GUI/Widgets/StatusLights가 매 프레임 색을 묻고, Editor/StatusIconBaker·StatusLightsBaker가 씬에 굽는다.
// EN: Maps StatusLightState to UiTheme colours so one icon shape serves every state. Queried by the
//     StatusLights widget and the editor bakers.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>상태등이 나타낼 수 있는 상태.</summary>
    public enum StatusLightState
    {
        /// <summary>꺼짐·대기 — 기능이 돌고 있지 않다.</summary>
        Off = 0,
        /// <summary>켜짐·동작 중.</summary>
        On = 1,
        /// <summary>오류 — 켜려 했으나 실패(마이크 없음, 서버 끊김 등).</summary>
        Error = 2,
        /// <summary>거부 — 동작 중이지만 방금 입력을 걸렀다(등록되지 않은 목소리). 잠깐만 보인다.</summary>
        Rejected = 3,
        /// <summary>연결 중 — 서버에 처음 붙는 중이거나 붙은 뒤 준비(헬스 확인)를 기다리는 중(C6). 깜빡이지 않는 주황.</summary>
        Connecting = 4,
    }

    /// <summary>
    /// 상태등 색 — 아이콘 도형은 기능마다 하나뿐이고 상태는 색으로 구분한다.
    ///
    /// 예전에는 상태마다 512×512 PNG를 따로 두고 스프라이트를 갈아끼웠다(24개, 약 600KB).
    /// 30px로 그려지는 표시등에 과한 데다 색이 그림에 박혀 있어 테마를 바꾸면 다시 그려야 했다.
    /// 이제 도형 하나에 <see cref="UiTheme"/> 색을 얹는다 — 앱의 다른 컨트롤과 같은 방식이고,
    /// 모드가 늘어도 도형 하나만 추가하면 된다.
    /// </summary>
    public static class StatusLightPalette
    {
        /// <summary>상태 → 색. 모르는 값은 꺼짐으로 — 표시등이 사라지는 것보다 낫다.</summary>
        public static Color For(StatusLightState state)
        {
            switch (state)
            {
                case StatusLightState.On: return UiTheme.Accent;
                case StatusLightState.Error: return UiTheme.Danger;
                case StatusLightState.Rejected: return UiTheme.Warning;
                // 연결 중은 거부와 같은 주황이지만 다른 등(서버)에만 쓰여 섞이지 않는다 — 깜빡임 없이 고정 색(C6).
                case StatusLightState.Connecting: return UiTheme.Warning;
                // 꺼짐은 TextSecondary가 아니라 TrackOff다 — 액센트(#7C5CFF)가 회색 글자색보다
                // 어두워서, TextSecondary를 쓰면 "켜짐이 꺼짐보다 흐린" 거꾸로 된 표시가 된다
                // (테스트가 잡았다). 스위치와 같은 규약(꺼짐 TrackOff → 켜짐 Accent)으로 맞춘다.
                default: return UiTheme.TrackOff;
            }
        }

        /// <summary>bool 상태를 쓰는 호출부용 지름길(켜짐/꺼짐만 있는 표시등).</summary>
        public static Color For(bool on) => For(on ? StatusLightState.On : StatusLightState.Off);
    }
}
