// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.Observe.cs
// ServerClient의 리얼톡·알림 송신 조각 — 화면 캡처(DesktopObserver.OnScreenChanged → HandleScreenChanged)를 POST /upload/image로
// 올린 뒤 op observe(image_id·process·title·speak_level·lookup)를, 윈도우 알림(NotificationManager → SendNotificationAlert)은
// 이미지 업로드 뒤 op notification을 보낸다. 둘은 _isObservingBusy 잠금을 공유하고, 거는 순간부터 도는 90초 안전 타임아웃으로 스스로 푼다
// (업로드 timeout은 최대 30초, 보내지 못하고 끝나는 경로는 예외까지 finally가 푼다 — D26). 알림용 캡처 파일은 어느 경로로 끝나든 지운다(D24).
// 정상 해제는 Protocol 조각의 ReleaseObserveBusy(결과 프레임·선톡 chat_end). 코루틴이라 메인 스레드.
// 방해 금지(F13) 중에는 관찰을 보내지 않는다. 앱 알림의 거르기·모으기(F14)는 앞단의 NotificationManager가 하고, 여기서는 그 알림·놓친 알림 요약만
// 보내기 직전에 방해 금지를 다시 본다(honorDoNotDisturb). 자비스 타이머 통보는 그대로 보낸다(사용자가 예약한 알림은 방해 금지와 무관).
// EN: Observe/notification sender partial: uploads the screen capture (or notification image) to /upload/image, then
//     sends the observe / notification op. Both share the _isObservingBusy lock with a 90 s safety release started the
//     moment the lock is taken (finally-guarded on every early exit); the normal release happens when the result frame
//     arrives (Protocol partial). Notification capture files are always deleted. Main-thread coroutines. Do-not-disturb blocks
//     observe, and app notifications are checked against it once more right before sending (Jarvis timer notices are not).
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

        /// <summary>방해 금지(F13) 중인가 — 리얼톡 관찰을 보내지 않고, 앱 알림은 보내기 직전에 한 번 더 막는다(거르기·모으기는 NotificationManager; 자비스 타이머 통보는 그대로 보낸다).</summary>
        private static bool DndBlocksBackground => OpenMascotAI.Windows.Watchers.DoNotDisturbGate.Now() != OpenMascotAI.Notifications.DndReason.None;

        /// <summary>관찰/알림 응답을 기다리는 안전 타임아웃(초) — 관찰 30 + 검색 6 + 요약 8 + 발화 15 + TTS 여유(스펙 2026-09-08 observe-lookup §4).
        /// 잠그는 순간에도 같은 길이로 시작한다(업로드는 UploadTimeoutSec ≤ 30초라 그 안에 끝나고, 보낸 뒤 다시 시작한다).</summary>
        private const float ObserveBusySafetySec = 90f;

        /// <summary>
        /// 관찰 잠금을 건다 — 거는 순간 안전 타이머를 시작해(D26) 업로드·파일 읽기 중 예외로 코루틴이 죽어도 잠금이 영구히 남지 않는다.
        /// 돌려준 세대 값으로만 ReleaseObserveBusyIfOwner가 푼다.
        /// </summary>
        private int AcquireObserveBusy()
        {
            _isObservingBusy = true;
            int gen = ++_observeLockGen;
            RestartObserveSafetyTimer();
            return gen;
        }

        /// <summary>안전 타이머를 (다시) 시작한다 — 잠글 때와 패킷을 보낸 뒤.</summary>
        private void RestartObserveSafetyTimer()
        {
            if (_observeTimeoutCo != null) StopCoroutine(_observeTimeoutCo);
            _observeTimeoutCo = StartCoroutine(ReleaseBusyFlagAfterDelay(ObserveBusySafetySec));
        }

        /// <summary>
        /// 자기가 건 잠금일 때만 푼다 — 그 사이 강제 중단·결과 프레임·안전 타이머가 이미 풀고 다른 작업이 새로 걸었으면 손대지 않는다.
        /// 패킷을 보내지 못한 경로(업로드 실패·조건 변경·예외)의 finally가 부른다.
        /// </summary>
        private void ReleaseObserveBusyIfOwner(int gen)
        {
            if (gen != _observeLockGen) return;
            ReleaseObserveBusy();
        }

        /// <summary>
        /// 화면 변화 감지 시 이미지를 업로드하고 관찰 패킷을 전송하는 코루틴입니다.
        /// 활성 창 메타(process·title)는 캡처 시점 값을 그대로 싣는다 — 업로드 중 창이 바뀌어도 이미지와 짝이 맞아야 한다.
        /// 잠금은 거는 순간 안전 타이머가 돌고, 보내지 못하고 끝나는 모든 경로(예외 포함)에서 finally가 푼다(D26).
        /// </summary>
        private IEnumerator ProcessObserveRoutine(byte[] imageBytes, ScreenMeta meta)
        {
            // 방어 코드: 유저가 타이핑 중이거나, AI가 답변 중이거나, 채팅 응답 대기 중이거나, 이미 이미지 처리 중이면 스킵 (2순위)
            // 방해 금지(F13) 중에도 보내지 않는다 — 캡처는 DesktopObserver가 이미 막지만, 찍은 직후 트레이에서 "조용히"를 켠 경우까지.
            if (IsUserTyping || _hasActiveAnswer || _isObservingBusy || _isWaitingForChatResult || DndBlocksBackground)
            {
                yield break;
            }

            // [LOCK] 잠금 시작 — 안전 타이머도 지금 시작한다
            int lockGen = AcquireObserveBusy();
            bool sent = false;   // 패킷을 보냈다 — 이제 결과 프레임(ReleaseObserveBusy)이나 안전 타이머가 푼다
            try
            {
                if (desktopObserver.showDebugLog) DebugLog.Verbose("[Client] 화면 변화 감지 -> 이미지 업로드 시작...");

                // 1. 이미지 HTTP 업로드
                string imageId = null;
                WWWForm form = new WWWForm();
                form.AddBinaryData("file", imageBytes, "screen.jpg", "image/jpeg");

                using (UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form))
                {
                    Authorize(www);   // 접속 토큰(보안 S2 2단계)
                    www.timeout = UploadTimeoutSec;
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
                        yield break;   // 실패 — finally가 잠금을 푼다
                    }
                }

                // 2. WS 패킷 전송 (업로드 성공 시)
                // 업로드 하는 동안 상태가 변했을 수 있으므로 다시 체크 — 그 사이 강제 중단 등으로 잠금이 풀렸으면(세대 변경) 보내지 않는다
                if (lockGen == _observeLockGen && !string.IsNullOrEmpty(imageId) && !IsUserTyping && !_hasActiveAnswer && !_isWaitingForChatResult
                    && !DndBlocksBackground)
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
                            tts = TtsWanted,   // 조용한 모드(F10)면 false
                        }
                    };
                    SendJson(pkt);
                    sent = true;

                    // 안전장치: 응답 누락 대비 — 보낸 시점부터 다시 90초
                    RestartObserveSafetyTimer();
                }
            }
            finally
            {
                if (!sent) ReleaseObserveBusyIfOwner(lockGen);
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
        /// imagePath는 이 알림을 위해 만든 임시 캡처 파일이다 — 이 메서드가 넘겨받아 어떤 경로로 끝나든 지운다(D24: 바쁨·미연결로
        /// 버리던 분기에서 파일이 Captures 폴더에 그대로 쌓였다). honorDoNotDisturb = 앱 알림·놓친 알림 요약(NotificationManager)이면 true —
        /// 보내기 직전에 방해 금지(F13)를 다시 본다(그림을 올리는 동안 켜졌을 수 있다). 자비스 타이머 통보는 false(사용자가 예약한 알림은 막지 않는다).
        /// </summary>
        public void SendNotificationAlert(string appName, string content, string imagePath, bool honorDoNotDisturb = false)
        {
            // 2순위: 현재 유저가 채팅 중이거나 응답을 기다리거나, 다른 말을 하고 있으면 알림은 무시합니다.
            if (IsBusyForNotification)
            {
                DebugLog.Verbose($"[알림 무시됨] 현재 캐릭터가 바쁩니다. ({appName}: {content})");
                DeleteCaptureQuietly(imagePath);
                return;
            }

            StartCoroutine(NotificationRoutine(appName, content, imagePath, honorDoNotDisturb));
        }

        /// <summary>알림용 임시 캡처 파일을 지운다(없거나 실패해도 조용히 — 남은 것은 다음 기동의 정리가 치운다).</summary>
        private static void DeleteCaptureQuietly(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath)) return;
            try { if (File.Exists(imagePath)) File.Delete(imagePath); } catch { /* 다음 기동 정리(NotificationManager)가 맡는다 */ }
        }

        /// <summary>알림 전송 코루틴 — 캡처 파일이 있으면 읽고 지운 뒤 /upload/image에 올리고, 그동안 사용자가 채팅을 시작하지 않았으면
        /// op notification을 보낸다. 관찰과 같은 잠금·안전 타이머를 쓴다 — 잠그는 순간 타이머가 돌고, 보내지 못하고 끝나는 모든 경로
        /// (파일 읽기 예외 포함)에서 finally가 잠금을 풀고 캡처 파일을 지운다(D24·D26). honorDoNotDisturb면 보내기 직전에 방해 금지를 다시 본다(관찰과 같은 규칙).</summary>
        private IEnumerator NotificationRoutine(string appName, string content, string imagePath, bool honorDoNotDisturb)
        {
            int lockGen = AcquireObserveBusy(); // 관찰과 락을 공유 (중복 실행 방지)
            bool sent = false;
            try
            {
                string imageId = null;

                // 이미지가 있다면 (카카오톡 캡처 등) 업로드 먼저 수행
                if (!string.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
                {
                    byte[] imageBytes = File.ReadAllBytes(imagePath);

                    // 파일 전송 준비가 끝났으므로 원본 삭제 (용량 관리)
                    DeleteCaptureQuietly(imagePath);

                    WWWForm form = new WWWForm();
                    form.AddBinaryData("file", imageBytes, "noti.jpg", "image/jpeg");

                    using UnityWebRequest www = UnityWebRequest.Post(uploadImageUrl, form);
                    Authorize(www);   // 접속 토큰(보안 S2 2단계)
                    www.timeout = UploadTimeoutSec;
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

                // 업로드 하는 동안 유저가 채팅을 쳤는지 다시 확인 — 그 사이 잠금이 풀렸으면(강제 중단·안전 타이머) 보내지 않는다
                if (lockGen != _observeLockGen || IsUserTyping || _hasActiveAnswer || _isWaitingForChatResult)
                    yield break;

                // 방해 금지(F13)도 보내기 직전에 다시 본다 — 그림을 올리는 동안 트레이 '조용히'를 켰거나 시간대·앞 창 조건이 시작됐을 수 있다(관찰과 같은 규칙, K9 검토).
                // 앱 알림·놓친 알림 요약만 해당하고, 자비스 타이머 통보는 막지 않는다.
                if (honorDoNotDisturb && DndBlocksBackground)
                {
                    DebugLog.Verbose($"[알림] 보내기 직전 방해 금지 — 보내지 않음 ({appName})");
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
                        image_id = imageId,
                        tts = TtsWanted   // 조용한 모드(F10)면 false
                    }
                };
                SendJson(pkt);
                sent = true;

                // 안전장치 타임아웃 — 관찰과 락을 공유하므로 같은 90초, 보낸 시점부터 다시
                RestartObserveSafetyTimer();
            }
            finally
            {
                DeleteCaptureQuietly(imagePath);   // 읽기 전에 끝난 경로(예외)에서도 파일이 남지 않게
                if (!sent) ReleaseObserveBusyIfOwner(lockGen);
            }
        }

        /// <summary>관찰/알림 응답이 끝내 안 올 때의 안전장치 — delay 초 뒤 잠금이 아직 걸려 있으면 강제로 푼다.</summary>
        private IEnumerator ReleaseBusyFlagAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            _observeTimeoutCo = null;   // 자기 자신 — 아래 해제가 이 코루틴을 멈추려 들지 않게 먼저 비운다
            if (_isObservingBusy)
            {
                DebugLog.Verbose("[Client] 관찰/알림 응답 타임아웃. 락을 강제 해제합니다.");
                ReleaseObserveBusy();
            }
        }

        #endregion
    }
}
