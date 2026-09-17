// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Observe.cs
// ServerClient의 리얼톡·알림 송신 조각 — 화면 캡처(DesktopObserver.OnScreenChanged → HandleScreenChanged)를 POST /upload/image로
// 올린 뒤 op observe(image_id·process·title·speak_level·lookup)를, 윈도우 알림(NotificationManager → SendNotificationAlert)은
// 이미지 업로드 뒤 op notification을 보낸다. 둘은 _isObservingBusy 잠금을 공유하고 90초 안전 타임아웃으로 스스로 푼다;
// 정상 해제는 Protocol 조각의 ReleaseObserveBusy(결과 프레임·선톡 chat_end). 코루틴이라 메인 스레드.
// EN: Observe/notification sender partial: uploads the screen capture (or notification image) to /upload/image, then
//     sends the observe / notification op. Both share the _isObservingBusy lock with a 90 s safety release; the normal
//     release happens when the result frame arrives (Protocol partial). Main-thread coroutines.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Settings;
using OpenMascotAI.Windows;
using S = OpenMascotAI.Settings.SettingsService;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 화면 관찰(Observer)·알림(Notification) 업로드/전송 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Observer & Notification Logic (관찰 및 알림 로직)

        /// <summary>
        /// 화면 변화 감지 시 이미지를 업로드하고 관찰 패킷을 전송하는 코루틴입니다.
        /// 활성 창 메타(process·title)는 캡처 시점 값을 그대로 싣는다 — 업로드 중 창이 바뀌어도 이미지와 짝이 맞아야 한다.
        /// </summary>
        private IEnumerator ProcessObserveRoutine(byte[] imageBytes, ScreenMeta meta)
        {
            // 방어 코드: 유저가 타이핑 중이거나, AI가 답변 중이거나, 채팅 응답 대기 중이거나, 이미 이미지 처리 중이면 스킵 (2순위)
            if (IsUserTyping || _hasActiveAnswer || _isObservingBusy || _isWaitingForChatResult)
            {
                yield break;
            }

            // [LOCK] 잠금 시작
            _isObservingBusy = true;
            if (desktopObserver.showDebugLog) DebugLog.Verbose("[Client] 화면 변화 감지 -> 이미지 업로드 시작...");

            // 1. 이미지 HTTP 업로드
            string imageId = null;
            WWWForm form = new WWWForm();
            form.AddBinaryData("file", imageBytes, "screen.jpg", "image/jpeg");

            using (UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form))
            {
                www.timeout = requestTimeout;
                var swUpload = System.Diagnostics.Stopwatch.StartNew();
                yield return www.SendWebRequest();
                ReportCaptureUpload(imageBytes, swUpload.Elapsed.TotalMilliseconds);

                if (www.result == UnityWebRequest.Result.Success)
                {
                    var json = www.downloadHandler.text;
                    var res = JsonUtility.FromJson<UploadImageResponse>(json);
                    if (res is { ok: true })
                    {
                        imageId = res.image_id;
                    }
                }
                else
                {
                    DebugLog.Verbose($"[Client] Observe Upload Fail: {www.error}");
                    _isObservingBusy = false; // 실패 시 잠금 해제
                    yield break;
                }
            }

            // 2. WS 패킷 전송 (업로드 성공 시)
            // 업로드 하는 동안 상태가 변했을 수 있으므로 다시 체크
            if (!string.IsNullOrEmpty(imageId) && !IsUserTyping && !_hasActiveAnswer && !_isWaitingForChatResult)
            {
                if (desktopObserver.showDebugLog) DebugLog.Verbose($"[Client] Sending Observe Packet ({imageId})");
                
                var pkt = new Packet<ObservePayload>
                {
                    op = "observe",
                    data = new ObservePayload
                    {
                        image_id = imageId,
                        process = meta.process ?? "",
                        title = meta.title ?? "",
                        speak_level = SpeakLevelModel.ToWire(S.Current.desktop.speakLevel),
                        lookup = S.Current.desktop.realTalkLookup,
                    }
                };
                SendJson(pkt);

                // 안전장치: 응답 누락 대비 90초 타임아웃
                // (관찰 30 + 검색 6 + 요약 8 + 발화 15 + TTS 여유 — 스펙 2026-09-08 observe-lookup §4)
                if (_observeTimeoutCo != null) StopCoroutine(_observeTimeoutCo);
                _observeTimeoutCo = StartCoroutine(ReleaseBusyFlagAfterDelay(90.0f));
            }
            else
            {
                _isObservingBusy = false;
            }
        }

        /// <summary>측정 전용 — DesktopObserver가 만든 PerfProbe.LastCapture(같은 JPG 바이트)에 업로드 시간을 채우고 한 줄 로그(PerfProbe.Log).</summary>
        static void ReportCaptureUpload(byte[] imageBytes, double uploadMs)
        {
            var s = PerfProbe.LastCapture;
            // 인플라이트 중 새 캡처가 LastCapture를 덮어쓸 수 있으므로 바이트 길이가 아니라 참조 동일성으로 짝을 맞춘다.
            if (s == null || imageBytes == null || !ReferenceEquals(s.ImageRef, imageBytes)) return;
            s.UploadMs = uploadMs;
            // 측정 모드가 꺼져 있으면(구독자 없음) 8인자 포맷 문자열을 만들 이유가 없다(A10).
            if (PerfProbe.HasListener) PerfProbe.Log(PerfProbe.RenderCapture(s));
        }

        /// <summary>
        /// 외부(NotificationManager 등)에서 알림이 발생했을 때 호출되는 메서드입니다.
        /// </summary>
        public void SendNotificationAlert(string appName, string content, string imagePath)
        {
            // 2순위: 현재 유저가 채팅 중이거나 응답을 기다리거나, 다른 말을 하고 있으면 알림은 무시합니다.
            if (IsBusyForNotification)
            {
                DebugLog.Verbose($"[알림 무시됨] 현재 루시아가 바쁩니다. ({appName}: {content})");
                return;
            }

            StartCoroutine(NotificationRoutine(appName, content, imagePath));
        }

        /// <summary>알림 전송 코루틴 — 캡처 파일이 있으면 읽고 지운 뒤 /upload/image에 올리고, 그동안 사용자가 채팅을 시작하지 않았으면
        /// op notification을 보낸다. 관찰과 같은 잠금·90초 타임아웃을 쓴다.</summary>
        private IEnumerator NotificationRoutine(string appName, string content, string imagePath)
        {
            _isObservingBusy = true; // 관찰과 락을 공유 (중복 실행 방지)
            string imageId = null;

            // 이미지가 있다면 (카카오톡 캡처 등) 업로드 먼저 수행
            if (!string.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
            {
                byte[] imageBytes = File.ReadAllBytes(imagePath);
                
                // 파일 전송 준비가 끝났으므로 원본 삭제 (용량 관리)
                try { File.Delete(imagePath); } catch { }

                WWWForm form = new WWWForm();
                form.AddBinaryData("file", imageBytes, "noti.jpg", "image/jpeg");

                using UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form);
                www.timeout = requestTimeout;
                yield return www.SendWebRequest();

                if (www.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<UploadImageResponse>(www.downloadHandler.text);
                    if (res is { ok: true })
                    {
                        imageId = res.image_id;
                    }
                }
                else
                {
                    DebugLog.Verbose($"[Client] Notification Image Upload Fail: {www.error}");
                }
            }

            // 업로드 하는 동안 유저가 채팅을 쳤는지 다시 확인
            if (IsUserTyping || _hasActiveAnswer || _isWaitingForChatResult)
            {
                _isObservingBusy = false;
                yield break;
            }

            // 알림 패킷 생성 및 전송
            var pkt = new Packet<NotificationPayload>
            {
                op = "notification", // 서버 백엔드에서 해당 op 처리 필요
                data = new NotificationPayload
                {
                    app_name = appName,
                    content = content,
                    image_id = imageId
                }
            };
            SendJson(pkt);

            // 안전장치 타임아웃 — 관찰과 락을 공유하므로 같은 90초
            // (관찰 30 + 검색 6 + 요약 8 + 발화 15 + TTS 여유 — 스펙 2026-09-08 observe-lookup §4)
            if (_observeTimeoutCo != null) StopCoroutine(_observeTimeoutCo);
            _observeTimeoutCo = StartCoroutine(ReleaseBusyFlagAfterDelay(90.0f));
        }

        /// <summary>관찰/알림 응답이 끝내 안 올 때의 안전장치 — delay 초 뒤 잠금이 아직 걸려 있으면 강제로 푼다.</summary>
        private IEnumerator ReleaseBusyFlagAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_isObservingBusy)
            {
                DebugLog.Verbose("[Client] 관찰/알림 응답 타임아웃. 락을 강제 해제합니다.");
                _isObservingBusy = false;
            }
            _observeTimeoutCo = null;
        }

        #endregion
    }
}
