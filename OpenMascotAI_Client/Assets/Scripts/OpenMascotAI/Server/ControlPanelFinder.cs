// ──────────────────────────────────────────────────────────────────────────────
// Server/ControlPanelFinder.cs
// 켜진 관리 패널 찾기·열기(스펙 2026-10-16 character-app-ui §8-4, 결정 5) — 서버 런처(OpenMascotAI_Server/openmascotai.py find_running_panel·focus_panel_window·
// open_existing_panel)의 규칙을 옮긴 서비스 하나. 시작 화면(Intro/IntroFlowController)·서버 연결 탭 상태 카드(GUI/SettingsUi/ServerStatusExtras)가 함께 쓰고,
// 캐릭터 탭 안내 줄(C4a)도 같은 것을 쓴다.
// · 찾기(Locate): 127.0.0.1의 3990~4009(검사 인자 -panelports가 있으면 그 대역)를 차례로 — 빈 포트는 바인드 시험으로 건너뛰고(서버 is_port_free와 같다 —
//   Windows는 닫힌 포트에 연결하면 거절까지 1초쯤 걸려 20개를 다 두드리면 20초다), 쓰는 포트만 GET /api/state(5초)로 관리 패널 계약(status·downloads)을 확인한다.
//   첫 관리 패널에서 멈추고 그 상태를 판정한다(Intro/Model/ControlPanelState). 마지막으로 찾은 포트를 먼저 본다(다시 확인할 때 한 번에).
// · 열기(Open): 창 제목(한·영)으로 관리 패널 창을 찾아 앞으로(최소화면 복원 — Native/Win32.Focus) → 없으면 찾기로 포트를 찾아 기본 브라우저로(Application.OpenURL —
//   IL2CPP에는 Process.Start(UseShellExecute)가 없다) → 둘 다 없으면 NotRunning. 다른 창을 띄우기 직전에 부르는 쪽이 넘긴 beforeOpen으로 우리 창의 최상위를 내린다.
// 아무것도 실행하지 않는다(관리 패널·서버를 대신 켜지 않는다 — 공통 결정 2). 읽기만 한다(GET /api/state — Origin이 없고 Host가 127.0.0.1이라 패널의 요청 방어 규칙 밖).
// 한 번에 하나만 찾는다(Busy — 겹쳐 부르면 앞의 찾기가 끝나기를 기다렸다가 다시 찾는다). 찾는 중 표시는 시한부다(포트 하나를 묻는 동안만 늘린다) — 찾던 코루틴이
// 오브젝트가 꺼지거나 씬이 바뀌어 중간에 버려져도(Unity는 그때 finally를 돌리지 않는다) 몇 초 뒤 저절로 풀린다. 코루틴이라 부르는 쪽 MonoBehaviour가
// StartCoroutine으로 돌린다. 메인스레드 전용.
// EN: Finds and opens the running control panel like the server launcher does: window title -> ports 3990-4009 (bind test skips free
//     ports, GET /api/state checks the contract) -> default browser; never launches anything. Coroutines, main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Intro;
using OpenMascotAI.Native;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenMascotAI.Server
{
    /// <summary>[관리 패널 열기]의 결과.</summary>
    public enum PanelOpenOutcome
    {
        /// <summary>관리 패널 창을 앞으로 가져왔다.</summary>
        FocusedWindow,
        /// <summary>창은 없고 포트에서 찾아 기본 브라우저로 열었다.</summary>
        OpenedBrowser,
        /// <summary>창도 포트도 없다 — 관리 패널이 꺼져 있다(아무것도 실행하지 않았다).</summary>
        NotRunning,
    }

    /// <summary>관리 패널 찾기 한 번의 결과.</summary>
    public sealed class PanelLocateResult
    {
        /// <summary>판정 — 없음·모름·멈춤·켜는 중·켜지 못함·준비됨.</summary>
        public PanelFinding Finding = PanelFinding.NotFound;
        /// <summary>찾은 관리 패널 주소("http://127.0.0.1:3990") — 못 찾았으면 null.</summary>
        public string Url;
    }

    /// <summary>켜진 관리 패널 찾기·열기(스펙 §8-4) — 코루틴 둘(Locate·Open).</summary>
    public static class ControlPanelFinder
    {
        /// <summary>찾는 중 표시를 늘릴 여유(초) — 포트 하나를 묻는 시간(ProbeTimeoutSec)에 더한다.</summary>
        const float LeaseSlackSec = 2f;

        static int s_start = -1, s_count;   // 이번 실행의 포트 대역(-panelports 또는 3990~4009)
        static int s_lastPort;              // 마지막으로 찾은 관리 패널 포트(0 = 없음)
        static float s_leaseUntil;          // 찾는 중 표시가 풀리는 시각(realtimeSinceStartup) — 버려진 찾기도 이 시각이 지나면 풀린다

        /// <summary>찾는 중인가 — 한 번에 하나(시한부 표시).</summary>
        public static bool Busy => Time.realtimeSinceStartup < s_leaseUntil;

        /// <summary>
        /// 관리 패널을 찾아 상태까지 읽는다(아무것도 실행하지 않는다). done은 끝까지 돌면 꼭 한 번 불린다 — 못 찾았으면 Finding NotFound·Url null.
        /// 겹쳐 부르면 앞의 찾기가 끝나기를(버려졌으면 표시가 풀리기를) 기다린 뒤 다시 찾는다.
        /// </summary>
        public static IEnumerator Locate(Action<PanelLocateResult> done)
        {
            while (Busy) yield return null;
            Hold();
            var result = new PanelLocateResult();
            EnsureRange();
            foreach (int port in PortOrder())
            {
                if (IsPortFree(port)) continue;   // 아무도 쓰지 않는 포트 — 묻지 않는다
                Hold();                            // 이 포트를 묻는 동안 표시를 늘린다
                bool isPanel = false;
                var status = default(PanelStatus);
                yield return ReadState(port, (ok, st) => { isPanel = ok; status = st; });
                if (!isPanel) continue;            // 남의 서버 — 계약에서 떨어진다
                s_lastPort = port;
                result.Finding = ControlPanelState.Classify(status);
                result.Url = ControlPanelState.PanelUrl(port);
                break;
            }
            s_leaseUntil = 0f;   // 끝 — 표시를 푼다
            Debug.Log(result.Url != null
                ? "[ControlPanel] 찾음 " + result.Url + " — " + result.Finding
                : "[ControlPanel] 못 찾음 — 포트 " + s_start + "~" + (s_start + s_count - 1));
            done?.Invoke(result);
        }

        /// <summary>찾는 중 표시를 지금부터 포트 하나를 묻는 시간만큼 늘린다.</summary>
        static void Hold() => s_leaseUntil = Time.realtimeSinceStartup + ControlPanelState.ProbeTimeoutSec + LeaseSlackSec;

        /// <summary>
        /// [관리 패널 열기] — 창 제목으로 관리 패널 창을 찾아 앞으로 → 없으면 포트에서 찾아 기본 브라우저로 → 둘 다 없으면 NotRunning(부르는 쪽이 "관리 패널이 꺼져 있어요"
        /// 줄을 보인다). beforeOpen = 다른 창을 띄우기 직전에 우리 창의 최상위를 내리는 일(메인 화면 GUI/Widgets/ExternalLinks.BeforeExternalWindow, 시작 화면 IntroTopmostRule).
        /// </summary>
        public static IEnumerator Open(Action beforeOpen, Action<PanelOpenOutcome> done)
        {
            var window = FindPanelWindow();
            if (window != IntPtr.Zero)
            {
                beforeOpen?.Invoke();
                Win32.Focus(window);
                Debug.Log("[ControlPanel] 관리 패널 창을 앞으로");
                done?.Invoke(PanelOpenOutcome.FocusedWindow);
                yield break;
            }
            PanelLocateResult found = null;
            yield return Locate(r => found = r);
            if (found != null && found.Url != null)
            {
                beforeOpen?.Invoke();
                Application.OpenURL(found.Url);
                Debug.Log("[ControlPanel] 창이 없어 기본 브라우저로 — " + found.Url);
                done?.Invoke(PanelOpenOutcome.OpenedBrowser);
                yield break;
            }
            Debug.Log("[ControlPanel] 관리 패널이 꺼져 있다 — 아무것도 실행하지 않는다");
            done?.Invoke(PanelOpenOutcome.NotRunning);
        }

        // ── 안쪽 ──
        /// <summary>이번 실행의 포트 대역을 정한다(-panelports가 있으면 그것 — 실빌드 확인용 가짜 패널, 없으면 3990~4009).</summary>
        static void EnsureRange()
        {
            if (s_start > 0) return;
            if (!UiDebugArgs.PanelPorts(Environment.GetCommandLineArgs(), out s_start, out s_count))
            {
                s_start = ControlPanelState.PortStart;
                s_count = ControlPanelState.PortCount;
            }
        }

        /// <summary>찾을 포트 차례 — 마지막으로 찾은 포트(대역 안일 때)를 먼저, 그다음 대역을 앞에서부터(그 포트는 한 번만).</summary>
        static IEnumerable<int> PortOrder()
        {
            bool lastInRange = s_lastPort >= s_start && s_lastPort < s_start + s_count;
            if (lastInRange) yield return s_lastPort;
            foreach (int port in ControlPanelState.Ports(s_start, s_count))
                if (!lastInRange || port != s_lastPort) yield return port;
        }

        /// <summary>
        /// 127.0.0.1:port에 바인드해 보아 비어 있는지(서버 process_utils.is_port_free와 같다 — 연결하지 않는다). 바인드가 되면 그 포트에서 듣는 것이 없다.
        /// 실패(쓰는 포트·막힌 포트)는 물어볼 후보다.
        /// </summary>
        static bool IsPortFree(int port)
        {
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>GET http://127.0.0.1:port/api/state(ProbeTimeoutSec) — 200이고 관리 패널 계약이면 (true, 상태). 아니면 (false, 0값).</summary>
        static IEnumerator ReadState(int port, Action<bool, PanelStatus> done)
        {
            UnityWebRequest req;
            try { req = UnityWebRequest.Get(ControlPanelState.StateUrl(port)); }
            catch (Exception) { done(false, default); yield break; }
            using (req)
            {
                req.timeout = ControlPanelState.ProbeTimeoutSec;
                yield return req.SendWebRequest();
                string body = null;
                bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode == 200;
                if (ok)
                {
                    try { body = req.downloadHandler != null ? req.downloadHandler.text : null; }
                    catch (Exception) { body = null; }
                }
                // TryParse를 if 조건 안에서 — 'ok = ok && TryParse(…, out var s)' 뒤에 s를 쓰면 C#이 할당을 따라가지 못한다(CS0165)
                if (ok && ControlPanelState.TryParse(body, out var status)) done(true, status);
                else done(false, default);
            }
        }

        /// <summary>창 제목(한·영 — 서버 WINDOW_TITLE·WINDOW_TITLE_EN과 글자 그대로)이 관리 패널인 창. 없으면 0.</summary>
        static IntPtr FindPanelWindow()
        {
            try
            {
                foreach (var w in Win32.ListWindows(_ => ""))
                    if (ControlPanelState.IsPanelWindowTitle(w.Title)) return w.Handle;
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[ControlPanel] 창 목록을 읽지 못함 — " + e.Message);
            }
            return IntPtr.Zero;
        }
    }
}
