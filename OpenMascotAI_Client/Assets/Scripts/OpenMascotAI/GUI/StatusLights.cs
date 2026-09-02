using OpenMascotAI.AudioBridge;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;
using RS = OpenMascotAI.Settings.RuntimeState;

namespace OpenMascotAI.GUI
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
        public Image RealTalk, Vad, Think, Server, Jarvis;

        StreamingSampleMic _mic;
        ServerClient _server;
        Color _lastReal, _lastVad, _lastThink, _lastServer, _lastJarvis;

        void Start() => Rebind();

        /// <summary>상태 출처를 다시 찾는다(캐릭터 교체·재기동 등으로 참조가 바뀔 수 있다).</summary>
        public void Rebind()
        {
            var gm = GameManager.Instance;
            _mic = gm != null ? gm.StreamingSampleMic : null;
            _server = gm != null ? gm.ServerClient : null;
        }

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

        /// <summary>음성 감지 — 모델이 없으면 오류. 동작 중일 때 화자 판정 오류는 Error, 방금 거부했으면 Rejected(1.5초).</summary>
        StatusLightState VadState()
        {
            if (!RS.IsExistedVad) return StatusLightState.Error;
            if (_mic == null || !_mic.IsRunning) return StatusLightState.Off;
            if (RS.SpeakerError) return StatusLightState.Error;
            if (RejectFlash.IsActive(RS.SpeakerRejectUntil, Time.realtimeSinceStartup)) return StatusLightState.Rejected;
            return StatusLightState.On;
        }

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
