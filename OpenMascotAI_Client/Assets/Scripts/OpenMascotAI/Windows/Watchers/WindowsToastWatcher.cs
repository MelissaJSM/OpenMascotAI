using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>
    /// LuciaToastListener.dll(C++/WinRT)을 P/Invoke로 감싸 윈도우 토스트 알림을 폴링하는 워처.
    /// Poll은 메인 스레드에서 매 프레임 호출하되 내부 타이머로 1초에 한 번만 실제 폴링한다.
    /// </summary>
    public class WindowsToastWatcher
    {
        public struct Toast
        {
            public string AppName;
            public string Content;
        }

        private const string DllName = "LuciaToastListener";
        private const char RecordSeparator = '\x1E';
        private const char FieldSeparator = '\x1F';

        [DllImport(DllName)] private static extern void LTL_Start();
        [DllImport(DllName)] private static extern void LTL_Stop();
        [DllImport(DllName)] private static extern int LTL_GetStatus();
        [DllImport(DllName)] private static extern int LTL_Poll(byte[] buffer, int bufferSize);

        private readonly byte[] _buffer = new byte[65536];
        private bool _running;
        private bool _statusWarned;
        private float _pollTimer;

        public void Start()
        {
            if (_running) return;
            try
            {
                LTL_Start();
                _running = true;
                _statusWarned = false;
                _pollTimer = 0f;
            }
            catch (DllNotFoundException)
            {
                Debug.LogWarning("[WindowsToastWatcher] LuciaToastListener.dll을 찾을 수 없어 토스트 감지를 비활성화합니다.");
            }
        }

        public void Stop()
        {
            if (!_running) return;
            _running = false;
            try { LTL_Stop(); } catch { }
        }

        /// <summary>새 토스트를 results에 추가한다. 메인 스레드 Update에서 매 프레임 호출.</summary>
        public void Poll(float deltaTime, List<Toast> results)
        {
            if (!_running) return;

            _pollTimer += deltaTime;
            if (_pollTimer < 1f) return;
            _pollTimer = 0f;

            int status = LTL_GetStatus();
            if (status == 2)
            {
                if (!_statusWarned)
                {
                    Debug.LogWarning("[WindowsToastWatcher] 알림 접근 권한이 거부되었습니다. " +
                        "Windows 설정 > 개인 정보 및 보안 > 알림 > '알림에 액세스할 수 있는 앱'에서 허용해 주세요. " +
                        "(카카오톡 팝업 감지는 계속 동작합니다)");
                    _statusWarned = true;
                }
                return;
            }
            if (status == 3)
            {
                if (!_statusWarned)
                {
                    Debug.LogWarning("[WindowsToastWatcher] 토스트 리스너 초기화 실패 — 토스트 감지 비활성화. (카카오톡 팝업 감지는 계속 동작합니다)");
                    _statusWarned = true;
                }
                return;
            }
            if (status != 1) return; // 아직 시작 중

            int bytes = LTL_Poll(_buffer, _buffer.Length);
            if (bytes <= 0) return;

            string payload = Encoding.UTF8.GetString(_buffer, 0, bytes);
            foreach (string record in payload.Split(RecordSeparator))
            {
                int sep = record.IndexOf(FieldSeparator);
                if (sep < 0) continue;
                results.Add(new Toast
                {
                    AppName = record.Substring(0, sep),
                    Content = record.Substring(sep + 1)
                });
            }
        }
    }
}
