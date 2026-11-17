// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/NotificationManager.cs
// 알림 감시 총괄(MonoBehaviour) — 설정값(0/1/2)에 따라 WindowsToastWatcher·KakaoPopupWatcher를 켜고 끄며, 매 프레임 결과를
// 걷어 ServerClient.SendNotificationAlert로 넘긴다. 우리 트레이 풍선이 되돌아온 토스트는 SelfToastFilter로 거르고, 알림 필터(허용·차단·앱별 최소 간격,
// F14 — Notifications.NotificationFilter)를 지난 것만 경로 판정(NotificationRouting)에 넘긴다: 바쁨(답변 재생·응답 대기·입력 중)·방해 금지(F13)·잠금이면
// "놓친 알림"으로 모았다가(Server.Protocol.MissedNotificationQueue, 최대 10건·카톡 그림은 마지막 한 장) 한가해지면 요약 한 번으로 보내고, 모으기를 끄면 예전처럼 버린다.
// 서버 연결이 끊기면 모아 둔 것도 버린다(미뤄 둔 선톡과 같은 규칙). 보낼 때는 ServerClient가 보내기 직전에 방해 금지를 한 번 더 본다(honorDoNotDisturb).
// 카톡 캡처는 버려질 때는 PNG로 만들기 전에 버리고, 기동 때 Captures 폴더의 1시간 넘은 캡처를 치운다(D24, CaptureRetention).
// SetMode는 SettingsBindingInstaller(알림 설정 바인딩)가 부른다.
// EN: Notification watcher coordinator: starts/stops the toast and KakaoTalk popup watchers per the setting, drains their results each
//     frame, suppresses our own tray balloons, applies the allow/block/interval filter, then sends now or — while busy, locked or in
//     do-not-disturb — collects them into one "missed notifications" summary sent once the character is idle (F14). The collected
//     notifications are dropped when the server connection is lost.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Notifications;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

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
        private bool _wasConnected;      // 지난 프레임의 서버 연결 — 끊기는 순간 모아 둔 알림을 버린다

        // 알림 필터·놓친 알림 모으기(F14)
        private readonly NotificationFilter _filter = new NotificationFilter();               // 허용·차단·앱별 최소 간격(간격 시계를 들고 있다)
        private readonly MissedNotificationQueue _missed = new MissedNotificationQueue();     // 바쁠 때 온 알림(최대 10건, 카톡 그림은 마지막 한 장)
        private readonly List<string> _obsolete = new List<string>();                          // 더 쓰지 않게 된 그림 파일(지울 것, 재사용)

        /// <summary>카톡 팝업 알림의 앱 이름·실행 파일·글 — 서버(LLM)로 보내는 알림 필드이자 필터 비교 이름(앱 이름 "카카오톡"·exe "KakaoTalk" 둘 다 걸린다).</summary>
        private const string KakaoAppName = "카카오톡";   // loc-ignore 서버(LLM)로 보내는 알림 필드
        private const string KakaoExeName = "KakaoTalk";
        private const string KakaoContent = "이미지 알림";   // loc-ignore 서버(LLM)로 보내는 알림 필드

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

        /// <summary>Windows 알림 읽기의 상태(꺼짐·준비 중·읽는 중·권한 거부·시작 실패·파일 없음) — 설정 창이 '알림 읽어 주기' 줄에 보일 수 있게 내준다(점검 2026-11-17 K-13).</summary>
        public WindowsToastWatcher.ListenerState ToastState => _toastWatcher.State;

        /// <summary>Windows 알림을 읽지 못하는 까닭과 할 일 한 줄 — 문제가 없으면 null(말풍선 안내와 같은 글, K-13).</summary>
        public string ToastProblemText => WindowsToastWatcher.ProblemText(_toastWatcher.State);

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

        /// <summary>
        /// 매 프레임 워처 결과를 걷는다 — 카톡 캡처 큐 비우기·토스트 폴링 → 자기 알림 거르기 → 알림 필터(허용·차단·앱별 최소 간격, F14) → 경로(미연결 버림 ·
        /// 바쁨·잠금·방해 금지면 모으기 또는 버림 · 아니면 바로 보냄, NotificationRouting) → 한가해지면 모아 둔 알림을 "놓친 알림 n건" 한 번으로 보낸다.
        /// 워처를 모두 끄거나 서버 연결이 끊기면 모아 둔 것도 버린다(그림 파일 정리).
        /// </summary>
        private void Update()
        {
            // 연결이 끊기면 모아 둔 알림도 버린다 — 미뤄 둔 선톡(K8 ServerClient.ResetFeaturesOnDisconnect)과 같은 규칙: 다시 붙은 뒤 묵은 알림을 몰아 말하지 않게
            // (미연결 중에 온 알림을 버리는 NotificationRouting과도 맞춘다, K9 검토).
            bool connected = serverClient != null && serverClient.IsConnected;
            if (_wasConnected && !connected && _missed.Count > 0)
            {
                DebugLog.Verbose($"[놓친 알림] 연결이 끊겨 모아 둔 {_missed.Missed}건을 버림");
                ClearMissed();
            }
            _wasConnected = connected;

            if (!_toastOn && !_kakaoOn)
            {
                if (_missed.Count > 0) ClearMissed();
                return;
            }

            // 잠금 화면(LockPanel) 중에는 알림을 캐릭터에게 바로 전달하지 않는다 — 잠긴 채로 카톡/토스트가 대화를 유발하면 잠금의 의미가 없다.
            // 워처는 계속 돌리되(큐를 비우고 토스트 상태를 갱신) 결과는 "바쁨"으로 보고 모으기 설정을 따른다(F14 — 풀린 뒤 요약 한 번, 끄면 예전처럼 버림).
            // 잠금 해제 순간 묵은 알림이 한꺼번에 쏟아지지 않고(요약 한 건), 큐가 무한히 자라지도 않는다(상한 10건·두 시간).
            bool locked = IsLocked();
            float now = Time.realtimeSinceStartup;
            var filter = FilterSettings;

            while (_kakaoWatcher.TryDequeueCapture(out var capture))
            {
                // 카톡 팝업은 글이 없다 — 서버에 보내는 "이미지 알림"은 지어낸 글이라 제목 낱말 비교에 넣지 않는다(차단어 '알림'·'이미지'가 카톡 전부를 막지 않게,
                // K9 검토). 앱 이름 "카카오톡"·exe "KakaoTalk"으로만 거른다.
                if (!PassesFilter(KakaoAppName, KakaoExeName, null, filter, now)) continue;
                var route = RouteNow(connected, locked, filter.collectWhenBusy);
                // 버려질 캡처는 인코딩·저장 전에 버린다 — 저장해 봐야 파일만 남았다(D24). 모을 캡처는 마지막 한 장만 남긴다(MissedNotificationQueue).
                if (!CaptureRetention.ShouldEncode(serverClient != null, route)) continue;
                HandleKakaoCapture(capture, route, now);
            }

            _toastResults.Clear();
            _toastWatcher.Poll(Time.unscaledDeltaTime, _toastResults);
            if (_toastResults.Count > 0)
            {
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
                    if (!PassesFilter(toast.AppName, null, toast.Content, filter, now)) continue;
                    Debug.Log($"<color=green>[일반 알림]</color> {toast.AppName}: {toast.Content}");
                    Dispatch(RouteNow(connected, locked, filter.collectWhenBusy), toast.AppName, toast.Content, null, now);
                }
            }

            FlushMissed(connected, locked, now);
        }

        /// <summary>알림 필터 설정(확정값) — 없으면 기본값(전부 허용·간격 없음·모으기 켬).</summary>
        static NotificationFilterSettings FilterSettings
            => S.Current != null && S.Current.notificationFilter != null ? S.Current.notificationFilter : DefaultFilter;
        static readonly NotificationFilterSettings DefaultFilter = new NotificationFilterSettings();

        /// <summary>허용·차단 목록과 앱별 최소 간격을 통과하는가(F14) — 막힌 알림은 로그만 남긴다. content는 제목 낱말 비교용 알림 글(없으면 null).</summary>
        private bool PassesFilter(string app, string exe, string content, NotificationFilterSettings f, float now)
        {
            var verdict = _filter.Check(app, exe, content, f.allowApps, f.blockApps, f.minIntervalSec, now);
            if (verdict == NotificationFilterVerdict.Pass) return true;
            DebugLog.Verbose($"[알림 필터] {verdict} — {app}");
            return false;
        }

        /// <summary>
        /// 지금 이 알림의 경로 — 바쁨 = 서버가 알림을 받을 수 없는 상태(입력 중·답변 재생·응답 대기·관찰 처리)이거나 미뤄 둔 선톡이 남았다(이미 받은 말이 먼저).
        /// 방해 금지(F13)·잠금도 바쁨과 같게 본다.
        /// </summary>
        private NotificationRoute RouteNow(bool connected, bool locked, bool collect)
        {
            bool busy = serverClient == null || serverClient.IsBusyForNotification || serverClient.HasDeferredSpeech;
            bool dnd = DoNotDisturbGate.Now() != DndReason.None;
            return NotificationRouting.Decide(connected, locked, dnd, busy, collect);
        }

        /// <summary>경로대로 — 바로 보내기(파일은 SendNotificationAlert가 맡아 지운다)·모으기(앞 그림 파일은 지운다)·버리기(파일을 지운다).</summary>
        private void Dispatch(NotificationRoute route, string app, string content, string imagePath, float now)
        {
            switch (route)
            {
                case NotificationRoute.SendNow:
                    serverClient.SendNotificationAlert(app, content, imagePath, honorDoNotDisturb: true);   // 그림을 올리는 동안 방해 금지가 켜지면 보내기 직전에 막는다
                    return;
                case NotificationRoute.Collect:
                    _missed.Add(app, content, imagePath, now, _obsolete);
                    DeleteObsolete();
                    DebugLog.Verbose($"[놓친 알림] 모음 {_missed.Missed}건 — {app}");
                    return;
                default:
                    DeleteQuietly(imagePath);
                    return;
            }
        }

        /// <summary>
        /// 모아 둔 알림이 있고 한가함(연결·잠금 아님·서버 한가·미뤄 둔 선톡 없음·방해 금지 아님)이 잠깐 이어지면 "놓친 알림 n건" 요약 한 건으로 보낸다
        /// (카톡 그림은 마지막 한 장만). 방해 금지 판정은 1초 묶음(Cached) — 큐가 찬 동안 매 프레임 앞 창을 조회하지 않게.
        /// </summary>
        private void FlushMissed(bool connected, bool locked, float now)
        {
            if (_missed.Count == 0 || serverClient == null) return;
            bool idle = connected && !locked && !serverClient.IsBusyForNotification && !serverClient.HasDeferredSpeech
                        && DoNotDisturbGate.Cached() == DndReason.None;
            if (!_missed.ShouldFlush(idle, now)) return;
            bool taken = _missed.TryTakeSummary(now, out var summary, _obsolete);
            DeleteObsolete();
            if (!taken) return;
            Debug.Log($"<color=green>[놓친 알림]</color> {summary.Count}건 요약 전송 (앱: {summary.AppName})");
            serverClient.SendNotificationAlert(summary.AppName, summary.Content, summary.ImagePath, honorDoNotDisturb: true);
        }

        /// <summary>모아 둔 알림을 버린다(알림 감지를 껐을 때·서버 연결이 끊겼을 때·파괴) — 그림 파일도 지운다.</summary>
        private void ClearMissed()
        {
            _missed.Clear(_obsolete);
            DeleteObsolete();
        }

        /// <summary>더 쓰지 않는 그림 파일(모으기에서 밀려난 카톡 캡처)을 지운다.</summary>
        private void DeleteObsolete()
        {
            foreach (var path in _obsolete) DeleteQuietly(path);
            _obsolete.Clear();
        }

        /// <summary>파일을 조용히 지운다(없거나 잠겨 있으면 다음 기동 정리가 맡는다).</summary>
        private static void DeleteQuietly(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { if (File.Exists(path)) File.Delete(path); } catch { /* 다음 기동 정리(CleanupStaleCaptures)가 맡는다 */ }
        }

        /// <summary>잠금 화면이 떠 있는가 — 판정 원천은 다른 게이트와 같은 LockPanel.activeSelf.</summary>
        private static bool IsLocked()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.ActionManager != null && gm.ActionManager.IsLockedPanelActive();
        }

        /// <summary>카톡 팝업 픽셀을 PNG로 저장하고 경로대로(바로 보내기·모으기) 넘긴다. 메인 스레드(Texture2D 사용).
        /// 파일은 넘겨받은 쪽(SendNotificationAlert·놓친 알림 모으기)이 맡아 지운다 — 여기서 넘기기 전에 실패하면 여기서 지운다(D24).</summary>
        private void HandleKakaoCapture(KakaoPopupWatcher.Capture capture, NotificationRoute route, float now)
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
                    Dispatch(route, KakaoAppName, KakaoContent, path, now);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"카톡 캡처 처리 실패: {e.Message}");
            }
            finally
            {
                if (!handedOff && path != null) DeleteQuietly(path);
            }
        }

        /// <summary>파괴 시 워처 정지(백그라운드 스레드·네이티브 리스너 정리), 모아 둔 알림의 그림 파일 정리.</summary>
        private void OnDestroy()
        {
            StopWatchers();
            ClearMissed();
        }
        /// <summary>종료 시 워처 정지.</summary>
        private void OnApplicationQuit() => StopWatchers();
    }
}
