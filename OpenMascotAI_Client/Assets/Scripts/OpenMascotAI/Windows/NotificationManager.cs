using System;
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Notifications;
using OpenMascotAI.Server;
using UnityEngine;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 카카오톡 팝업·윈도우 토스트 알림을 프로세스 내부 워처로 감시한다.
    /// (구버전의 외부 OpenMascotAI_Toast.exe + UDP 방식을 대체 — 프로세스 기동/종료 지연 없음)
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

        private void Awake()
        {
            _captureDir = Path.Combine(Application.persistentDataPath, "Captures");

            if (serverClient == null)
                serverClient = FindFirstObjectByType<ServerClient>();
        }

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

            while (_kakaoWatcher.TryDequeueCapture(out var capture))
                HandleKakaoCapture(capture);

            _toastResults.Clear();
            _toastWatcher.Poll(Time.unscaledDeltaTime, _toastResults);
            foreach (var toast in _toastResults)
            {
                Debug.Log($"<color=green>[일반 알림]</color> {toast.AppName}: {toast.Content}");
                if (serverClient != null)
                    serverClient.SendNotificationAlert(toast.AppName, toast.Content, null);
            }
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
                    serverClient.SendNotificationAlert("카카오톡", "이미지 알림", path);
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
