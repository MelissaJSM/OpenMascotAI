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
        [Header("Server Reference")]
        public ServerClient serverClient;

        private readonly KakaoPopupWatcher _kakaoWatcher = new KakaoPopupWatcher();
        private readonly WindowsToastWatcher _toastWatcher = new WindowsToastWatcher();
        private readonly List<WindowsToastWatcher.Toast> _toastResults = new List<WindowsToastWatcher.Toast>();

        private string _captureDir;
        private bool _toastOn;
        private bool _kakaoOn;
        private TrayIconService _tray;
        private bool _trayWarned;

        private void Awake()
        {
            _captureDir = Path.Combine(Application.persistentDataPath, "Captures");

            if (serverClient == null)
                serverClient = FindFirstObjectByType<ServerClient>();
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

        public void StopWatchers() => SetMode(0);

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
                if (locked) continue;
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

        private void HandleKakaoCapture(KakaoPopupWatcher.Capture capture)
        {
            try
            {
                var tex = new Texture2D(capture.Width, capture.Height, TextureFormat.RGBA32, false);
                tex.LoadRawTextureData(capture.PixelsRgba);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                Destroy(tex);

                string path = Path.Combine(_captureDir, $"Kakao_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
                File.WriteAllBytes(path, png);

                Debug.Log($"<color=yellow>[카톡 캡처 감지]</color> 경로: {path}");
                if (serverClient != null)
                    serverClient.SendNotificationAlert("카카오톡", "이미지 알림", path);   // loc-ignore 서버(LLM)로 보내는 알림 필드
            }
            catch (Exception e)
            {
                Debug.LogError($"카톡 캡처 처리 실패: {e.Message}");
            }
        }

        private void OnDestroy() => StopWatchers();
        private void OnApplicationQuit() => StopWatchers();
    }
}
