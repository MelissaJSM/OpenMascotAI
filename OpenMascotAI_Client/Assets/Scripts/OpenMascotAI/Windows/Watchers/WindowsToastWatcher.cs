// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/WindowsToastWatcher.cs
// 윈도우 토스트(알림 센터) 감시 — 네이티브 플러그인 LuciaToastListener.dll(C++/WinRT UserNotificationListener)을 P/Invoke로
// 시작·폴링해 앱 이름·본문 목록을 돌려준다. 클라에는 WinRT 프로젝션이 없어 리스너를 네이티브로 뺐다. NotificationManager가 Start/Stop/Poll.
// EN: Windows toast watcher backed by the native LuciaToastListener.dll (C++/WinRT). The managed side only
//     starts/stops the listener and polls a record buffer once a second; NotificationManager drives it.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>토스트 한 건 — 보낸 앱 이름과 본문(제목·내용이 합쳐진 문자열).</summary>
        public struct Toast
        {
            /// <summary>알림을 띄운 앱의 표시 이름.</summary>
            public string AppName;
            /// <summary>알림 본문.</summary>
            public string Content;
        }

        private const string DllName = "LuciaToastListener";
        // 플러그인 출력 형식: 레코드는 RS(0x1E), 레코드 안의 앱 이름/본문은 US(0x1F)로 구분된 UTF-8
        private const char RecordSeparator = '\x1E';
        private const char FieldSeparator = '\x1F';

        /// <summary>리스너 시작(UserNotificationListener 권한 요청 포함, 비동기). 상태는 LTL_GetStatus로 본다.</summary>
        [DllImport(DllName)] private static extern void LTL_Start();
        /// <summary>리스너 정지.</summary>
        [DllImport(DllName)] private static extern void LTL_Stop();
        /// <summary>리스너 상태 — 1 실행 중, 2 알림 접근 권한 거부, 3 초기화 실패, 그 밖은 아직 시작 중.</summary>
        [DllImport(DllName)] private static extern int LTL_GetStatus();
        /// <summary>새 토스트 레코드를 버퍼에 채우고 바이트 수를 돌려준다(0이면 없음).</summary>
        [DllImport(DllName)] private static extern int LTL_Poll(byte[] buffer, int bufferSize);

        private readonly byte[] _buffer = new byte[65536];   // 폴링 수신 버퍼(재사용)
        private bool _running;
        private bool _statusWarned;   // 권한 거부·초기화 실패 경고 1회 가드
        private float _pollTimer;     // 1초 폴링 타이머(누적 deltaTime)

        /// <summary>리스너 시작. DLL이 없으면 경고만 남기고 비활성 상태로 둔다(카톡 감지는 별개).</summary>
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

        /// <summary>리스너 정지(실행 중이 아니면 무시).</summary>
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
