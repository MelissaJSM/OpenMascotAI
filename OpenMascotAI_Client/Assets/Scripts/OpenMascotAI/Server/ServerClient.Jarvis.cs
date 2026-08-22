using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 자비스 모드 부분(partial) — tool_request 수신 → JarvisHost → tool_result 송신. 스펙 §3·§7.1.</summary>
    public partial class ServerClient
    {
        /// <summary>관찰/알림 전달이 무시되는 상태인가 — JarvisHost.PumpAnnounce가 idle 판정에 쓴다(SendNotificationAlert의 조건과 동일).</summary>
        public bool IsBusyForNotification => !IsOpen || IsUserTyping || _hasActiveAnswer || _isWaitingForChatResult || _isObservingBusy;

        private void OnToolRequest(ToolRequestMsg req)
        {
            if (req == null || string.IsNullOrEmpty(req.call_id)) return;
            var host = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
            if (!string.IsNullOrEmpty(req.say) && _panelManager != null) _panelManager.ResponseTextProcess(req.say, true);
            if (host == null)
            {
                DebugLog.Verbose("[JARVIS] 호스트 미설치 — client_not_ready");
                SendToolResult(ToolResultPayload.Failure(req.call_id, "client_not_ready"));
                return;
            }
            host.HandleToolRequest(req, SendToolResult);
        }

        private void OnToolRunning()
        {
            // 로딩 표정은 채팅 전송 시 이미 LoadingCharacterAction(3545)로 시작됨. 말풍선에 진행 표시만.
            if (_panelManager != null) _panelManager.ResponseTextProcess("…작업 중", true);
        }

        private void SendToolResult(ToolResultPayload result)
        {
            if (result == null) return;
            var pkt = new Packet<ToolResultPayload> { op = "tool_result", data = result };
            SendJson(pkt);
        }
    }
}
