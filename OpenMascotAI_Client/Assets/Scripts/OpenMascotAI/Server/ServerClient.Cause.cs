// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Cause.cs
// ServerClient의 연결 원인 조각(스펙 2026-10-16 character-app-ui §8-6, 캐릭터 앱 C3) — 끊겼을 때 서버 연결 탭 상태 줄과 상태등 풍선에 붙일 짧은 원인 한 줄을
// 시작 화면과 같은 순수 판정(Intro/Model/ServerCause — 이 컴퓨터인가 × 마지막 /health 결과 × 이 컴퓨터면 관리 패널 찾기 결과)으로 정한다.
// /health 결과는 접속이 실패할 때마다 Access 조각의 확인(ProbeAccessAsync — 토큰 거부를 가르던 그 요청)이 남기고(NoteProbe), 관리 패널 찾기 결과는 서버 연결 탭이
// 보이는 동안 GUI/SettingsUi/ServerStatusExtras가 넘긴다(NotePanelFinding). 웹소켓 접속 예외 대신 /health 오류 글로 가른다 — IL2CPP의 웹소켓 예외에서 세 갈래를
// 얻을 수 있는지는 확인하지 못했다(스펙 §15). 붙으면 원인을 비운다(다음에 끊기면 새로 확인한다). [서버 다시 시작] 실패의 '▸ 자세히' 원문도 여기 둔다.
// 관리 패널 찾기 결과는 서버 연결 탭이 보이는 동안만 새것이다 — 탭이 닫히면 버리고(ForgetPanelFinding), 붙어 있는 동안 늦게 온 결과는 받지 않는다. 찾지 않았으면
// 원인은 '아직 모름'(ServerCause.LocalUnchecked — 할 일을 말한다)이다(C3 검토 후속 M2 — 전에는 찾지 않아도 "서버가 꺼져 있어요"였고 결과가 낡지 않았다).
// 메인 스레드에서만 읽고 쓴다(ConnectLoop는 _main 큐로 넘긴다).
// EN: Connection-cause partial of ServerClient — keeps the last /health probe (left by the access check after each failed connect)
//     and the control-panel finding (from the Server connection tab) and turns them into the same short cause line as the start
//     screen for the status line and the status-light balloon. Cleared on connect. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Intro;
using OpenMascotAI.Server.Protocol;
using UnityEngine;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 연결 원인(상태 줄·상태등 풍선 한 줄) 부분(partial).</summary>
    public partial class ServerClient
    {
        private HealthProbe _lastProbe;          // 마지막 접속 실패 뒤 /health 확인 결과
        private bool _hasProbe;                  // _lastProbe가 지금 대상의 이번 끊김 것인가(붙거나 설정을 바꾸면 false)
        private PanelFinding _panelFinding;      // 서버 연결 탭이 찾은 관리 패널 상태(찾지 않았으면 NotSearched)
        private string _panelUrl;                // 그 주소(못 찾았으면 null)
        private string _causeLine = "";          // 지금 원인의 짧은 한 줄(없으면 "") — 상태등이 바뀌었는지 참조로 견준다
        private string _restartDetail = "";      // [서버 다시 시작] 실패의 원문(응답 코드) — 다음 연결·재시작 요청 때 비운다

        /// <summary>서버 주소가 이 컴퓨터인가(빈 값·localhost·127.x·::1·0.0.0.0 — 스펙 §8-1). 관리 패널 줄과 [관리 패널 열기]가 본다.</summary>
        public bool IsLocalServer => ServerUrls.IsLoopbackHost(ConnectedHost);

        /// <summary>지금 끊긴 원인(붙어 있거나 아직 확인 전이면 None) — 시작 화면과 같은 판정(ServerCauseModel.Decide).</summary>
        public ServerCause Cause => !_hasProbe || IsOpen ? ServerCause.None : ServerCauseModel.Decide(IsLocalServer, _lastProbe.Status, _panelFinding);

        /// <summary>상태등 풍선에 붙일 짧은 원인 한 줄(원인이 없으면 "") — 바뀔 때만 새 문자열이다.</summary>
        public string CauseLine => _causeLine;

        /// <summary>
        /// 서버 연결 탭 '▸ 자세히' 원문 — [서버 다시 시작]이 실패했으면 그 응답 코드, 끊겨 있으면 시도한 주소·결과·원문·관리 패널 찾은 결과, 그 밖은 "".
        /// </summary>
        public string StatusDetail
        {
            get
            {
                if (_restartDetail.Length > 0) return _restartDetail;
                if (!_hasProbe || IsOpen) return "";
                return ServerCauseModel.Detail(_lastProbe, _panelFinding, _panelUrl);
            }
        }

        /// <summary>
        /// 서버 연결 탭이 관리 패널을 찾았다(이 컴퓨터이고 끊겨 있을 때 5초마다 — ServerStatusExtras). 원인과 상태 줄을 다시 맞춘다.
        /// </summary>
        public void NotePanelFinding(PanelFinding finding, string url)
        {
            if (IsOpen) return;   // 붙어 있는 동안 늦게 온 결과 — 다음 끊김의 원인으로 남기지 않는다(C3 검토 후속 M2)
            if (_panelFinding == finding && _panelUrl == url) return;
            _panelFinding = finding;
            _panelUrl = url;
            RecomputeCause();
            if (!IsIntroScene()) RefreshCauseLine();
        }

        /// <summary>
        /// 서버 연결 탭이 닫혔다 — 그 탭이 찾은 관리 패널 결과를 버린다(닫혀 있는 동안은 찾지 않아 낡는다 — C3 검토 후속 M2). 원인은 '아직 모름'으로 돌아가고, 탭을 다시 열면
        /// 바로 찾는다(ServerStatusExtras.OnDisable).
        /// </summary>
        public void ForgetPanelFinding()
        {
            if (_panelFinding == PanelFinding.NotSearched && _panelUrl == null) return;
            _panelFinding = PanelFinding.NotSearched;
            _panelUrl = null;
            RecomputeCause();
            if (!IsIntroScene()) RefreshCauseLine();
        }

        /// <summary>접속 실패 뒤 /health 확인 결과를 남긴다(Access 조각 ApplyProbe — 메인 스레드).</summary>
        private void NoteProbe(HealthProbe probe)
        {
            _lastProbe = probe;
            _hasProbe = true;
            RecomputeCause();
        }

        /// <summary>붙었거나 서버 설정을 바꿨다 — 원인과 패널 찾기 결과·재시작 실패 원문을 비운다(다음에 끊기면 새로 확인한다).</summary>
        private void ForgetCause()
        {
            _hasProbe = false;
            _panelFinding = PanelFinding.NotSearched;
            _panelUrl = null;
            _restartDetail = "";
            RecomputeCause();
        }

        /// <summary>원인 한 줄을 다시 만든다 — 같으면 옛 문자열을 그대로 둔다(상태등 풍선이 참조로 바뀜을 본다).</summary>
        private void RecomputeCause()
        {
            var line = ServerCauseModel.ShortLine(Cause, ConnectedHost);
            if (line != _causeLine) _causeLine = line;
        }

        /// <summary>
        /// 끊겨 있고 접속 코드 거부가 아니면 서버 연결 탭 상태 줄을 "연결 끊김 — {원인}"으로(원인을 모르면 "연결 끊김"). 거부면 Access 조각의 거부 문구가 이긴다.
        /// </summary>
        private void RefreshCauseLine()
        {
            if (IsOpen || _accessDenied) return;
            SetServerStatusText(ServerCauseModel.DisconnectedLine(Cause, ConnectedHost), Color.red);
        }
    }
}
