// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Jarvis.cs
// ServerClient의 자비스 모드 조각 — 수신 op tool_request(도구 실행 요청)·status(stage=tool_running 하트비트)를 받아
// JarvisHost에 넘기고, 결과를 op tool_result로 돌려보낸다. 도구 capture_screen·view_file용 POST /upload/image도 여기(UploadImage·UploadImageFile).
// Protocol 조각의 HandleIncoming이 _main 큐로 OnToolRequest/OnToolRunning을 부른다 — 메인 스레드.
// 도구가 도는 동안 스트리밍 세그먼트 대기·대기 회계 TTL을 연장하는 것도 이 조각의 몫.
// EN: Jarvis partial: receives tool_request / status(tool_running), hands tool calls to JarvisHost and sends
//     tool_result back; also uploads capture_screen JPEGs to /upload/image. Handlers run on the main thread and
//     extend the streaming wait / pending TTL while tools execute.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Localization;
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

        /// <summary>tool_request 수신 — 대기 연장 뒤 JarvisHost.HandleToolRequest에 넘긴다(결과는 SendToolResult 콜백). 호스트가 없으면
        /// client_not_ready 실패를 즉시 돌려보내 서버 턴이 매달리지 않게 한다. say가 있으면 말풍선에 먼저 띄운다. 메인 스레드.</summary>
        private void OnToolRequest(ToolRequestMsg req)
        {
            if (req == null || string.IsNullOrEmpty(req.call_id)) return;
            // 부록 S14 ① — 대기 중이거나 재생 중인 chat 턴이 있을 때만 도구 요청을 받는다(req_id가 있으면 그 턴에 대조, 없으면 구 서버로 보고
            // 대기/재생 중 턴 유무만 본다). 사용자가 말하지 않았는데(턴이 없는데) 서버 결함·다른 PC 서버가 도구를 돌리는 것을 막는다.
            if (!_ledger.AcceptsToolSignal(req.req_id))
            {
                DebugLog.Verbose("[JARVIS] 대기 중인 대화 턴이 없어 도구 요청을 거부: " + req.name);   // loc-ignore 진단 로그
                SendToolResult(ToolResultPayload.Failure(req.call_id, "no_pending_turn"));
                return;
            }
            var host = GameManager.Instance != null ? GameManager.Instance.JarvisHost : null;
            if (host == null)
            {
                DebugLog.Verbose("[JARVIS] 호스트 미설치 — client_not_ready");
                SendToolResult(ToolResultPayload.Failure(req.call_id, "client_not_ready"));
                return;
            }
            // 부록 S14 ② — 턴당 실행 수를 클라에서도 센다. 설정 한도(jarvis.maxCalls)를 넘으면 거부(서버만 세던 것을 이중 방어).
            var js = host.Settings;
            int max = js != null ? Mathf.Max(1, js.maxCalls) : 4;
            if (_ledger.CountToolCall(req.req_id) > max)
            {
                DebugLog.Verbose($"[JARVIS] 한 턴 도구 호출 한도({max}) 초과 — 거부: " + req.name);   // loc-ignore 진단 로그
                SendToolResult(ToolResultPayload.Failure(req.call_id, "too_many_calls"));
                return;
            }
            _streamWaitEpoch = Time.realtimeSinceStartup;   // 도구 실행 중 — 세그먼트 대기 연장 (게이트 스펙 §4)
            _ledger.Touch(req.req_id, Time.realtimeSinceStartup);   // 대기 회계 TTL을 해당 턴만, 상한 안에서 미룬다(부록 S14 ③)
            // say 말풍선은 자비스 허용(OFF 검사) 뒤에만 띄운다(검증 새-4) — 클라에서 자비스를 꺼 두었는데 서버가 보낸 한마디가
            // 말풍선에 뜨면 안 된다. HandleToolRequest가 OFF면 즉시 jarvis_disabled로 돌려보내므로, 여기서 설정을 먼저 본다.
            if (js != null && js.enabled && !string.IsNullOrEmpty(req.say) && _panelManager != null) _panelManager.ResponseTextProcess(req.say, true);
            host.HandleToolRequest(req, SendToolResult);
        }

        /// <summary>status(stage=tool_running) 하트비트 — 서버가 도구를 실행 중이라는 신호. 대기 연장 + 자막이 없을 때만 "…작업 중" 임시 표시. 메인 스레드.</summary>
        private void OnToolRunning(string reqId = null)
        {
            _streamWaitEpoch = Time.realtimeSinceStartup;   // 도구 실행 중 — 세그먼트 대기 연장 (게이트 스펙 §4)
            _ledger.Touch(reqId, Time.realtimeSinceStartup);   // 대기 회계 TTL을 해당 턴만, 상한 안에서 미룬다(부록 S14 ③)
            // 로딩 표정은 채팅 전송 시 이미 LoadingCharacterAction(3545)로 시작됨.
            // 세그먼트 자막이 이미 떠 있으면 유지한다(게이트 스펙 §5 "말풍선 유지") — 덮어쓰면 앞 문장이 사라진다.
            // 자막이 없을 때만 일시 상태로 표시 — 다음 문장이 오면 누적되지 않고 교체된다 (스펙 2026-09-02 §5-4, C2).
            if (_panelManager == null || _ledger.CurrentTurnId != null) return;
            _panelManager.ShowTransientStatus(Loc.T("…작업 중"));
        }

        /// <summary>
        /// 자비스 capture_screen이 만든 JPEG을 /upload/image에 올리고 image_id를 콜백한다(실패·미연결이면 null).
        /// 관찰(Observe) 경로와 달리 바쁨 잠금(_isObservingBusy)을 쓰지 않는다 — 도구 실행은 이미 한 번에 하나다.
        /// </summary>
        public void UploadImage(byte[] jpeg, Action<string> done)
            => StartUpload(jpeg, "jarvis.jpg", "image/jpeg", UploadTimeoutSec, done);   // 캡처 — 상한 30초(D26)

        /// <summary>
        /// 자비스 view_file(보고서 F21)이 고른 그림 파일 바이트를 그대로 /upload/image에 올린다 — 채팅 첨부와 같은 크기 비례 시간 상한(UploadTimeouts).
        /// fileName의 확장자(.jpg·.png·.webp)로 서버가 저장 형식을 정한다. image_id(실패·미연결이면 null)를 정확히 한 번 콜백한다.
        /// </summary>
        public void UploadImageFile(byte[] data, string fileName, string contentType, Action<string> done)
            => StartUpload(data, string.IsNullOrEmpty(fileName) ? "jarvis.jpg" : fileName, string.IsNullOrEmpty(contentType) ? "image/jpeg" : contentType,
                           AttachmentUploadTimeoutSec(data != null ? data.Length : 0), done);

        /// <summary>업로드 공통 시작 — 빈 데이터·주소 없음이면 바로 null 콜백, 아니면 코루틴.</summary>
        private void StartUpload(byte[] data, string fileName, string contentType, int timeoutSec, Action<string> done)
        {
            // 콜백을 한 번은 반드시 부른다 — 호출자(JarvisHost)가 TaskCompletionSource로 기다리고 있어서
            // 조용히 돌아가면 도구가 타임아웃까지 매달린다.
            if (data == null || data.Length == 0) { Finish(done, null, "빈 이미지"); return; }   // loc-ignore 로그 전용 사유
            if (string.IsNullOrEmpty(uploadImageUrl)) { Finish(done, null, "업로드 주소 미설정"); return; }   // loc-ignore 로그 전용 사유
            StartCoroutine(UploadImageRoutine(data, fileName, contentType, timeoutSec, done));
        }

        /// <summary>업로드 코루틴 본체 — POST /upload/image 뒤 image_id(실패면 null)를 finally에서 정확히 한 번 콜백한다.</summary>
        private IEnumerator UploadImageRoutine(byte[] data, string fileName, string contentType, int timeoutSec, Action<string> done)
        {
            string imageId = null;
            try
            {
                var form = new WWWForm();
                form.AddBinaryData("file", data, fileName, contentType);
                using (UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form))
                {
                    Authorize(www);   // 접속 토큰(보안 S2 2단계)
                    www.timeout = timeoutSec;   // 캡처는 30초(D26), 파일 첨부는 크기 비례(최대 120초) — 씬 값 600초가 그대로 쓰이지 않게
                    yield return www.SendWebRequest();
                    if (www.result == UnityWebRequest.Result.Success)
                    {
                        // 응답이 JSON이 아니면 FromJson이 던진다 — 코루틴을 죽이지 않고 실패로 본다.
                        try
                        {
                            var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                            if (res is { ok: true }) imageId = res.image_id;
                        }
                        catch (Exception e) { DebugLog.Verbose("[JARVIS] 업로드 응답 해석 실패: " + e.Message); }
                    }
                    else DebugLog.Verbose("[JARVIS] 화면 업로드 실패: " + www.error);
                }
            }
            finally
            {
                // 중간에 무엇이 터지든(코루틴 중단 포함) 콜백은 정확히 한 번.
                Finish(done, imageId, null);
            }
        }

        /// <summary>업로드 콜백을 한 번 부른다 — why가 있으면 생략 사유를 로그로 남기고, 콜백이 던져도 삼킨다(Media 조각의 제네릭 Finish와 같은 역할).</summary>
        private static void Finish(Action<string> done, string imageId, string why)
        {
            if (why != null) DebugLog.Verbose("[JARVIS] 화면 업로드 생략: " + why);
            try { done?.Invoke(imageId); }
            catch (Exception e) { DebugLog.Verbose("[JARVIS] 업로드 콜백 실패: " + e.Message); }
        }

        /// <summary>도구 실행 결과를 op tool_result로 서버에 돌려보낸다 — JarvisHost가 완료 콜백으로 부른다(어느 스레드든 SendJson이 큐잉).</summary>
        private void SendToolResult(ToolResultPayload result)
        {
            if (result == null) return;
            var pkt = new Packet<ToolResultPayload> { op = "tool_result", data = result };
            SendJson(pkt);
        }
    }
}
