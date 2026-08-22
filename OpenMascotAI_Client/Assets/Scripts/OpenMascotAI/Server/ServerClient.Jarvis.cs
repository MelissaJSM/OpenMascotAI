using System;
using System.Collections;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using UnityEngine;
using UnityEngine.Networking;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 자비스 모드 부분(partial) — tool_request 수신 → JarvisHost → tool_result 송신. 스펙 §3·§7.1.</summary>
    public partial class ServerClient
    {
        /// <summary>관찰/알림 전달이 무시되는 상태인가 — JarvisHost.PumpAnnounce가 idle 판정에 쓴다(SendNotificationAlert의 조건과 동일).</summary>
        public bool IsBusyForNotification => !IsOpen || IsUserTyping || _hasActiveAnswer || _isWaitingForChatResult || _isObservingBusy;

        /// <summary>웹소켓이 열려 있는가 — mascot_status가 서버 연결 상태를 알릴 때 쓴다(IsOpen은 private).</summary>
        public bool IsConnected => IsOpen;

        private void OnToolRequest(ToolRequestMsg req)
        {
            if (req == null || string.IsNullOrEmpty(req.call_id)) return;
            var host = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
            if (host == null)
            {
                DebugLog.Verbose("[JARVIS] 호스트 미설치 — client_not_ready");
                SendToolResult(ToolResultPayload.Failure(req.call_id, "client_not_ready"));
                return;
            }
            if (!string.IsNullOrEmpty(req.say) && _panelManager != null) _panelManager.ResponseTextProcess(req.say, true);
            host.HandleToolRequest(req, SendToolResult);
        }

        private void OnToolRunning()
        {
            // 로딩 표정은 채팅 전송 시 이미 LoadingCharacterAction(3545)로 시작됨. 말풍선에 진행 표시만.
            if (_panelManager != null) _panelManager.ResponseTextProcess("…작업 중", true);
        }

        /// <summary>
        /// 자비스 capture_screen이 만든 JPEG을 /upload/image에 올리고 image_id를 콜백한다(실패·미연결이면 null).
        /// 관찰(Observe) 경로와 달리 바쁨 잠금(_isObservingBusy)을 쓰지 않는다 — 도구 실행은 이미 한 번에 하나다.
        /// </summary>
        public void UploadImage(byte[] jpeg, Action<string> done)
        {
            if (jpeg == null || jpeg.Length == 0) { done?.Invoke(null); return; }
            StartCoroutine(UploadImageRoutine(jpeg, done));
        }

        private IEnumerator UploadImageRoutine(byte[] jpeg, Action<string> done)
        {
            string imageId = null;
            var form = new WWWForm();
            form.AddBinaryData("file", jpeg, "jarvis.jpg", "image/jpeg");
            using (UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form))
            {
                www.timeout = requestTimeout;
                yield return www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                    if (res is { ok: true }) imageId = res.image_id;
                }
                else DebugLog.Verbose("[JARVIS] 화면 업로드 실패: " + www.error);
            }
            try { done?.Invoke(imageId); }
            catch (Exception e) { DebugLog.Verbose("[JARVIS] 업로드 콜백 실패: " + e.Message); }
        }

        private void SendToolResult(ToolResultPayload result)
        {
            if (result == null) return;
            var pkt = new Packet<ToolResultPayload> { op = "tool_result", data = result };
            SendJson(pkt);
        }
    }
}
