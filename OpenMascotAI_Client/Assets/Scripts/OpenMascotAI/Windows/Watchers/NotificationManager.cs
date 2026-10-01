// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/NotificationManager.cs
// 알림 감시 총괄(MonoBehaviour) — 설정값(0/1/2)에 따라 WindowsToastWatcher·KakaoPopupWatcher를 켜고 끄며, 매 프레임 결과를
// 걷어 ServerClient.SendNotificationAlert로 넘긴다. 잠금 화면 중엔 버리고, 우리 트레이 풍선이 되돌아온 토스트는 SelfToastFilter로 거른다.
// 카톡 캡처는 서버가 바쁘거나 끊겨 있으면 PNG로 만들기 전에 버리고, 기동 때 Captures 폴더의 1시간 넘은 캡처를 치운다(D24, CaptureRetention).
// SetMode는 SettingsBindingInstaller(알림 설정 바인딩)가 부른다.
// EN: Notification watcher coordinator: starts/stops the toast and KakaoTalk popup watchers per the setting,
//     drains their results each frame and forwards them to ServerClient. Drops results while the lock panel is
//     up and suppresses our own tray balloons echoed back as toasts (SelfToastFilter).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Notifications;
using OpenMascotAI.Server;
using UnityEngine;

using OpenMascotAI.Windows.Tray;
namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>
    /// 카카오톡 팝업·윈도우 토스트 알림을 프로세스 내부 워처로 감시한다.
    /// (구버전의 외부 ProjectLucia_Toast.exe + UDP 방식을 대체 — 프로세스 기동/종료 지연 없음)
    /// 설정 값(0=끄기, 1=윈도우만, 2=윈도우+카톡)에 따라 워처를 개별 제어한다.
    /// </summary>
    public class NotificationManager : MonoBehaviour
    {
        /// <summary>알림을 보낼 서버 클라이언트. 인스펙터에 없으면 Awake가 씬에서 찾는다.</summary>
        [Header("Server Reference")]
        public ServerClient serverClient;

        private readonly KakaoPopupWatcher _kakaoWatcher = new KakaoPopupWatcher();
        private readonly WindowsToastWatcher _toastWatcher = new WindowsToastWatcher();
        private readonly List<WindowsToastWatcher.Toast> _toastResults = new List<WindowsToastWatcher.Toast>();   // 프레임마다 비워 재사용

        private string _captureDir;      // persistentDataPath/Captures — 카톡 팝업 PNG 저장 위치
        private bool _toastOn;
        private bool _kakaoOn;
        private TrayIconService _tray;   // 늦게 찾는 캐시(아래 Tray 프로퍼티 참조)
        private bool _trayWarned;        // 트레이 없음 경고 1회 가드

        /// <summary>캡처 저장 폴더 경로를 정하고 serverClient가 비어 있으면 씬에서 찾는다. 지난 실행이 남긴 오래된 캡처를 치운다(D24).</summary>
        private void Awake()
        {
            _captureDir = Path.Combine(Application.persistentDataPath, "Captures");

            if (serverClient == null)
                serverClient = FindFirstObjectByType<ServerClient>();

            CleanupStaleCaptures();
        }

        /// <summary>
        /// 기동 정리 — Captures 폴더의 우리 캡처(Kakao_*.png) 중 1시간 넘은 것을 지운다. 전에는 전송이 버려진 캡처가 그대로 쌓였다.
        /// 고르는 규칙은 Notifications.CaptureRetention(순수·테스트). 폴더가 없거나 지우지 못한 파일은 조용히 넘어간다(다음 기동에 다시 본다).
        /// </summary>
        private void CleanupStaleCaptures()
        {
            try
            {
                if (!Directory.Exists(_captureDir)) return;
                var files = new List<(string, DateTime)>();
                foreach (var path in Directory.GetFiles(_captureDir))
                {
                    try { files.Add((path, File.GetLastWriteTimeUtc(path))); }
                    catch (Exception) { /* 읽을 수 없는 항목은 건너뛴다 */ }
                }
                int removed = 0;
                foreach (var stale in CaptureRetention.SelectStale(files, DateTime.UtcNow))
                {
                    try { File.Delete(stale); removed++; }
                    catch (Exception) { /* 잠긴 파일 — 다음 기동에 다시 본다 */ }
                }
                if (removed > 0) DebugLog.Verbose($"[NotificationManager] 지난 실행이 남긴 캡처 {removed}개 정리");
            }
            catch (Exception e)
            {
                DebugLog.Verbose("[NotificationManager] 캡처 폴더 정리 실패: " + e.Message);
            }
        }

        /// <summary>
        /// 자기 알림 되먹임 필터의 대조 원장 — 트레이 서비스가 들고 있다(ShowBalloon이 기록).
        ///
        /// **Awake에서 찾으면 안 된다**: TrayIconService는 씬에 구워져 있지 않고
        /// UiRuntimeBootstrap.InstallTray가 GameManager.Start에서 AddComponent로 만든다(Tray.cs:135).
        /// 씬 컴포넌트인 이 클래스의 Awake는 그보다 먼저 돌아서 항상 null이 잡힌다(2026-08-26 실측).
        /// 그래서 토스트가 실제로 들어온 순간에 찾고, 한 번 찾으면 캐시한다.
        /// </summary>
        private TrayIconService Tray => _tray != null ? _tray : (_tray = FindFirstObjectByType<TrayIconService>());

        /// <summary>
        /// 알림 설정 값(0=끄기, 1=윈도우만, 2=윈도우+카톡)에 맞춰 워처를 개별 시작/정지한다.
        /// </summary>
        public void SetMode(int mode)
        {
            bool toast = NotificationMode.ToastEnabled(mode);
            bool kakao = NotificationMode.KakaoEnabled(mode);
            if (toast == _toastOn && kakao == _kakaoOn) return;

            if (toast) _toastWatcher.Start();
            else _toastWatcher.Stop();

            if (kakao)
            {
                if (!Directory.Exists(_captureDir)) Directory.CreateDirectory(_captureDir);
                _kakaoWatcher.Start();
            }
            else
            {
                _kakaoWatcher.Stop();
            }

            _toastOn = toast;
            _kakaoOn = kakao;
            Debug.Log($"<color=cyan>[NotificationManager]</color> 알림 감시 모드 변경: 토스트={(toast ? "켜짐" : "꺼짐")}, 카카오톡={(kakao ? "켜짐" : "꺼짐")}");
        }

        /// <summary>두 워처 모두 정지(모드 0과 같음) — 파괴·종료 시.</summary>
        public void StopWatchers() => SetMode(0);

        /// <summary>매 프레임 워처 결과를 걷는다 — 카톡 캡처 큐 비우기·토스트 폴링, 잠금 중이면 버리고 자기 알림은 거른 뒤 서버로.</summary>
        private void Update()
        {
            if (!_toastOn && !_kakaoOn) return;

            // 잠금 화면(LockPanel) 중에는 알림을 캐릭터에게 전달하지 않는다 — 잠긴 채로
            // 카톡/토스트가 대화를 유발하면 잠금의 의미가 없다. 워처는 계속 돌리되(큐를
            // 비우고 토스트 상태를 갱신) 결과만 버린다: 잠금 해제 순간 묵은 알림이 한꺼번에
            // 쏟아지는 것도, 큐가 무한히 자라는 것도 막는다.
            bool locked = IsLocked();

            while (_kakaoWatcher.TryDequeueCapture(out var capture))
            {
                // 보낼 수 없으면(잠금·서버 바쁨·미연결) 인코딩·저장 전에 버린다 — 저장해 봐야 전송이 버려져 파일만 남았다(D24).
                bool busyOrOffline = serverClient == null || serverClient.IsBusyForNotification;
                if (!CaptureRetention.ShouldEncode(serverClient != null, locked, busyOrOffline)) continue;
                HandleKakaoCapture(capture);
            }

            _toastResults.Clear();
            _toastWatcher.Poll(Time.unscaledDeltaTime, _toastResults);
            if (locked || _toastResults.Count == 0) return;

            var tray = Tray;   // 토스트가 실제로 들어온 지금 찾는다(Awake 시점에는 아직 없다)
            if (tray == null && !_trayWarned)
            {
                _trayWarned = true;
                DebugLog.Verbose("[NotificationManager] TrayIconService 없음 — 자기 알림 되먹임 필터가 동작하지 않는다");
            }
            foreach (var toast in _toastResults)
            {
                // 자비스 타이머·notify가 띄운 우리 풍선이 토스트로 되돌아온 것 — 캐릭터가 자기 알림에
                // 반응하면 같은 사건을 두 번 말하게 된다(2026-08-26 실측). 조용히 버린다.
                if (tray != null && tray.SelfToasts.ShouldSuppress(toast.Content, Time.unscaledTime))
                {
                    DebugLog.Verbose($"[자기 알림 무시] {toast.AppName}: {toast.Content}");
                    continue;
                }
                Debug.Log($"<color=green>[일반 알림]</color> {toast.AppName}: {toast.Content}");
                if (serverClient != null)
                    serverClient.SendNotificationAlert(toast.AppName, toast.Content, null);
            }
        }

        /// <summary>잠금 화면이 떠 있는가 — 판정 원천은 다른 게이트와 같은 LockPanel.activeSelf.</summary>
        private static bool IsLocked()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.ActionManager != null && gm.ActionManager.IsLockedPanelActive();
        }

        /// <summary>카톡 팝업 픽셀을 PNG로 저장하고 그 경로를 이미지 알림으로 서버에 보낸다. 메인 스레드(Texture2D 사용).
        /// 파일은 SendNotificationAlert가 넘겨받아 어떤 경로로 끝나든 지운다 — 여기서 넘기기 전에 실패하면 여기서 지운다(D24).</summary>
        private void HandleKakaoCapture(KakaoPopupWatcher.Capture capture)
        {
            string path = null;
            bool handedOff = false;
            try
            {
                var tex = new Texture2D(capture.Width, capture.Height, TextureFormat.RGBA32, false);
                tex.LoadRawTextureData(capture.PixelsRgba);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                Destroy(tex);

                if (!Directory.Exists(_captureDir)) Directory.CreateDirectory(_captureDir);
                path = Path.Combine(_captureDir, CaptureRetention.FileNameFor(DateTime.Now));
                File.WriteAllBytes(path, png);

                Debug.Log($"<color=yellow>[카톡 캡처 감지]</color> 경로: {path}");
                if (serverClient != null)
                {
                    handedOff = true;
                    serverClient.SendNotificationAlert("카카오톡", "이미지 알림", path);   // loc-ignore 서버(LLM)로 보내는 알림 필드
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"카톡 캡처 처리 실패: {e.Message}");
            }
            finally
            {
                if (!handedOff && path != null)
                {
                    try { if (File.Exists(path)) File.Delete(path); } catch { /* 다음 기동 정리가 맡는다 */ }
                }
            }
        }

        /// <summary>파괴 시 워처 정지(백그라운드 스레드·네이티브 리스너 정리).</summary>
        private void OnDestroy() => StopWatchers();
        /// <summary>종료 시 워처 정지.</summary>
        private void OnApplicationQuit() => StopWatchers();
    }
}
