// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/StatusLights.cs
// 상태등 5개(리얼톡·음성 감지·생각·서버·자비스)의 색을 매 프레임 상태 출처(RuntimeState·ServerClient·설정)에서
// 읽어 칠하는 단일 주인. 배치는 StatusDock, 색 표는 Layout/StatusLightPalette, VAD 판정은 Layout/VadLightRule(순수).
// Image 참조 5개는 StatusLightsBaker가 씬에 굽는다.
// EN: Sole writer of the five status-light colors; polls state sources in LateUpdate and repaints only
//     lights whose color changed. Placement is StatusDock's job; palette and VAD rule live in Layout.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 작업표시줄 위 상태등의 **색**을 한 곳에서 갱신한다(배치는 StatusDock).
    ///
    /// 예전에는 표시등마다 주인이 달랐다 — 리얼톡은 SettingController, 음성 감지는
    /// MicrophoneRecord, 생각 모드는 ToggleManager, 서버는 ServerClient가 각자
    /// 스프라이트를 갈아끼웠다. 상태를 바꾸는 코드마다 표시등 갱신을 잊지 않아야 했고,
    /// 모드를 하나 더 넣으려면 또 다른 주인을 찾아야 했다.
    ///
    /// 이제 아이콘은 기능마다 하나(StatusIconBaker)이고 상태는 색으로만 구분하므로
    /// (StatusLightPalette), 상태 **출처를 읽어 색을 쓰는** 일만 남는다. 그건 여기 한 곳이면
    /// 충분하고, 모드가 늘면 필드 하나와 줄 하나를 더한다.
    ///
    /// 값이 바뀐 표시등만 다시 칠한다 — 매 프레임 Image.color를 쓰면 캔버스가 다시 그려진다.
    /// </summary>
    public class StatusLights : MonoBehaviour
    {
        /// <summary>표시등 Image 5개(StatusLightsBaker가 배선). 하나라도 null이면 그 등만 건너뛴다.</summary>
        public Image RealTalk, Vad, Think, Server, Jarvis;

        StreamingSampleMic _mic;
        ServerClient _server;
        Color _lastReal, _lastVad, _lastThink, _lastServer, _lastJarvis;   // 마지막으로 칠한 색 — 같으면 대입을 건너뛴다

        /// <summary>첫 프레임 전에 상태 출처(마이크·서버 클라이언트)를 GameManager에서 찾아 둔다.</summary>
        void Start() => Rebind();

        /// <summary>상태 출처를 다시 찾는다(캐릭터 교체·재기동 등으로 참조가 바뀔 수 있다).</summary>
        public void Rebind()
        {
            var gm = GameManager.Instance;
            _mic = gm != null ? gm.StreamingSampleMic : null;
            _server = gm != null ? gm.ServerClient : null;
        }

        /// <summary>다섯 출처를 읽어 각 등의 상태를 정하고 Paint에 넘긴다 — 상태 변경 코드는 표시등을 몰라도 된다.</summary>
        void LateUpdate()
        {
            Paint(RealTalk, ref _lastReal, RS.IsRealTalk ? StatusLightState.On : StatusLightState.Off);
            Paint(Vad, ref _lastVad, VadState());
            Paint(Think, ref _lastThink, RS.IsThink ? StatusLightState.On : StatusLightState.Off);
            Paint(Server, ref _lastServer,
                _server != null && _server.IsConnected ? StatusLightState.On : StatusLightState.Off);
            Paint(Jarvis, ref _lastJarvis,
                S.Current != null && S.Current.jarvis.enabled ? StatusLightState.On : StatusLightState.Off);
        }

        /// <summary>음성 감지 — 판정은 VadLightRule(순수)이 하고 여기는 상태 출처를 읽어 넘긴다. 마이크 장치 고장(끊김·열기 실패, D30)은 꺼져 있어도 빨강.</summary>
        StatusLightState VadState()
            => VadLightRule.Decide(RS.IsExistedVad, _mic != null && _mic.IsRunning, RS.MicFault, RS.SpeakerError,
                                   RS.SpeakerRejectUntil, Time.realtimeSinceStartup);

        /// <summary>상태를 팔레트 색으로 바꿔 Image에 쓴다. 직전 색과 같으면 쓰지 않는다(캔버스 리빌드 방지).</summary>
        static void Paint(Image img, ref Color last, StatusLightState state)
        {
            if (img == null) return;
            var c = StatusLightPalette.For(state);
            if (c == last) return;   // 바뀐 것만 — 매 프레임 대입하면 캔버스가 계속 다시 그려진다
            img.color = c;
            last = c;
        }
    }
}
