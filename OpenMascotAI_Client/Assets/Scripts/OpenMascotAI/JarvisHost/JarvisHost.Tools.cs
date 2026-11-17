// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.Tools.cs — JarvisHost의 도구 지원 조각(IJarvisHost의 캡처·클립보드·self 구현).
// screen 도구 → CaptureScreen*Async(창 전면화 → GDI 캡처 → 축소 → JPEG → /upload/image), view_file → UploadImageAsync(그림 파일 그대로 /upload/image),
// clipboard 도구 → ClipboardGet/Set,
// self(mascot) 도구 → MascotCommand/MascotStatus(설정·대화 기록 창, 관찰/생각 토글, 숨김/표시, 캐릭터 전환, 종료 예약). 결과 글의 화면 이름은 지금 이름(캐릭터 앱 C7 —
// 대화 기록 창·목소리 끄기·캐릭터 보이기·탭 화면 이름 — 모델이 그대로 옮겨 말한다), 하지 않은 동작은 JarvisMascotActions.NotDone(도구가 실패 not_done으로 보고).
// EN: JarvisHost partial implementing the Unity-side host services for tools: screen capture + upload,
//     clipboard access (main thread), and mascot self-control commands including deferred quit/restart.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Capture;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.GUI;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;
using OpenMascotAI.Native;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Windows.Tray;
using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.JarvisHost
{
    /// <summary>JarvisHost의 도구 실행 지원 부분(partial, 2026-09-17 T6) — 화면 캡처(창 전면화·JPEG 인코딩·축소), 클립보드, self 카테고리(mascot 자기 제어) 도구.</summary>
    public sealed partial class JarvisHost
    {
        /// <summary>캡처 이미지 긴 변 상한 — 서버 비전 모델이 보기에 충분하고, 업로드·인코딩도 가볍다.</summary>
        const int CaptureMaxSide = 1280;
        /// <summary>JPEG 품질(0~100) — 텍스트가 읽히는 선에서 업로드 크기를 줄인다.</summary>
        const int CaptureJpegQuality = 80;

        /// <summary>IJarvisHost — 캡처 JPEG를 서버 /upload/image에 올려 image_id를 돌려준다. 캡처 실패·서버 없음·종료 중·ct 취소는 null.</summary>
        public async Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            var jpeg = await CaptureScreenJpegAsync(monitor, windowTitle, ct).ConfigureAwait(false);
            if (jpeg == null || jpeg.Length == 0 || _server == null || _shutdown) return null;
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (ct.Register(() => tcs.TrySetResult(null)))
            {
                // 업로드는 코루틴(UnityWebRequest)이라 메인스레드에서 시작해야 한다.
                Post(() =>
                {
                    try { _server.UploadImage(jpeg, id => tcs.TrySetResult(id)); }
                    catch (Exception e) { DebugLog.Verbose("[JarvisHost] 화면 업로드 시작 실패: " + e.Message); tcs.TrySetResult(null); }
                }, () => tcs.TrySetResult(null));
                return await tcs.Task.ConfigureAwait(false);
            }
        }

        /// <summary>
        /// IJarvisHost — view_file(보고서 F21)의 그림 바이트를 서버 /upload/image에 그대로 올려 image_id를 돌려준다(채팅 첨부와 같은 크기 비례 시간 상한).
        /// 빈 데이터·서버 없음·종료 중·ct 취소는 null. 업로드는 코루틴(UnityWebRequest)이라 메인스레드에서 시작한다.
        /// </summary>
        public async Task<string> UploadImageAsync(byte[] data, string fileName, string contentType, CancellationToken ct)
        {
            if (data == null || data.Length == 0 || _server == null || _shutdown) return null;
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (ct.Register(() => tcs.TrySetResult(null)))
            {
                Post(() =>
                {
                    try { _server.UploadImageFile(data, fileName, contentType, id => tcs.TrySetResult(id)); }
                    catch (Exception e) { DebugLog.Verbose("[JarvisHost] 파일 업로드 시작 실패: " + e.Message); tcs.TrySetResult(null); }   // loc-ignore 진단 로그
                }, () => tcs.TrySetResult(null));
                return await tcs.Task.ConfigureAwait(false);
            }
        }

        /// <summary>창을 앞으로 꺼낸 뒤 복원 애니메이션·리페인트가 끝나길 기다리는 시간(ms).</summary>
        const int WindowSettleMs = 300;

        /// <summary>
        /// IJarvisHost — 창(제목 일치)·모니터(2 이상)·주 화면을 JPEG 바이트로. 어느 스레드에서 불러도 되며 실제 캡처는 메인스레드로 넘긴다.
        /// 창 캡처는 먼저 그 창을 앞으로 꺼냈다가 찍은 뒤 원래 앞창을 되돌린다. 실패는 null.
        /// </summary>
        public async Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct)
        {
            IntPtr previousFront = IntPtr.Zero;
            if (!string.IsNullOrWhiteSpace(windowTitle))
            {
                // 최소화·뒤에 가린 창을 그대로 BitBlt하면 반쯤 그려진 화면이나 다른 창이 찍힌다 —
                // 복원·전면화 뒤 잠깐 기다렸다가 찍는다. 남의 창을 앞으로 꺼냈으니 찍고 나서 되돌린다.
                previousFront = await RunOnMainAsync(() => SafeForegroundWindow()).ConfigureAwait(false);
                if (!await RunOnMainAsync(() => BringWindowToFront(windowTitle)).ConfigureAwait(false)) return null;
                try { await Task.Delay(WindowSettleMs, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { RestoreForeground(previousFront); return null; }
            }
            var jpeg = await RunOnMainAsync(() => CaptureJpeg(monitor, windowTitle)).ConfigureAwait(false);
            RestoreForeground(previousFront);
            return jpeg;
        }

        /// <summary>현재 앞창 핸들(Win32 실패 시 IntPtr.Zero) — 캡처 뒤 되돌릴 대상.</summary>
        static IntPtr SafeForegroundWindow()
        {
            try { return Win32.GetForegroundWindow(); } catch (Exception) { return IntPtr.Zero; }
        }

        /// <summary>캡처 때문에 앞으로 꺼낸 창을 원래 앞창으로 되돌린다(원래 창이 없거나 사라졌으면 아무것도 안 한다).</summary>
        void RestoreForeground(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || _shutdown) return;
            Post(() =>
            {
                try { if (Win32.IsWindowVisible(hwnd)) Win32.SetForegroundWindow(hwnd); }
                catch (Exception e) { DebugLog.Verbose("[JarvisHost] 캡처 후 앞창 복구 실패: " + e.Message); }
            });
        }

        /// <summary>메인스레드 전용 — 캡처 대상 창을 복원·전면화한다. 창을 못 찾으면 false.</summary>
        static bool BringWindowToFront(string windowTitle)
        {
            try
            {
                var w = OpenMascotAI.Jarvis.Tools.WindowQuery.Match(OpenMascotAI.Jarvis.Tools.WindowQuery.Live(), windowTitle);
                if (w == null) return false;
                if (w.Minimized) Win32.ShowWindow(w.Handle, Win32.SW_RESTORE);
                Win32.SetForegroundWindow(w.Handle);
                return true;
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 캡처 대상 창 전면화 실패: " + e.Message); return false; }
        }

        /// <summary>메인스레드 전용 — 창/모니터/주 화면을 GDI로 찍어 긴 변 CaptureMaxSide 이하로 받고(DesktopCapture가 GPU 축소, P31) JPEG 인코딩. 실패는 null.</summary>
        static byte[] CaptureJpeg(int monitor, string windowTitle)
        {
            Texture2D shot = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(windowTitle))
                {
                    var w = OpenMascotAI.Jarvis.Tools.WindowQuery.Match(OpenMascotAI.Jarvis.Tools.WindowQuery.Live(), windowTitle);
                    if (w == null) return null;
                    // 복원·전면화(BringWindowToFront) 뒤라 좌표가 달라졌을 수 있다 — 지금 좌표를 다시 읽는다.
                    var r = w.Rect;
                    if (Win32.GetWindowRect(w.Handle, out var live) && live.W > 0 && live.H > 0) r = live;
                    if (r.W <= 0 || r.H <= 0) return null;
                    shot = DesktopCapture.CaptureRegion(r.Left, r.Top, r.W, r.H, CaptureMaxSide);
                }
                else if (monitor >= 2)
                {
                    var mons = Win32.ListMonitors();
                    if (monitor > mons.Count) return null;
                    var b = mons[monitor - 1].Bounds;
                    shot = DesktopCapture.CaptureRegion(b.Left, b.Top, b.W, b.H, CaptureMaxSide);
                }
                else shot = DesktopCapture.CaptureFullPrimaryDisplay(CaptureMaxSide);

                if (shot == null) return null;
                return shot.EncodeToJPG(CaptureJpegQuality);   // 축소에 실패했으면 원본 크기 그대로 인코딩한다(종전 동작)
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 화면 캡처 실패: " + e.Message); return null; }
            finally
            {
                if (shot != null) Destroy(shot);
            }
        }

        // Unity의 클립보드 API는 메인스레드 전용이다 — 클립보드 도구가 NeedsMainThread=true라 그대로 부를 수 있다.
        /// <summary>IJarvisHost — 시스템 클립보드 텍스트(메인스레드 전용). 실패·비어 있음은 빈 문자열.</summary>
        public string ClipboardGet()
        {
            try { return GUIUtility.systemCopyBuffer ?? ""; }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 클립보드 읽기 실패: " + e.Message); return ""; }
        }

        /// <summary>IJarvisHost — 시스템 클립보드에 텍스트를 쓴다(메인스레드 전용, null은 빈 문자열). 실패는 로그만.</summary>
        public void ClipboardSet(string text)
        {
            try { GUIUtility.systemCopyBuffer = text ?? ""; }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 클립보드 쓰기 실패: " + e.Message); }
        }

        // ── self 카테고리(SelfTools) — 전부 메인스레드에서 호출된다 ────────────
        /// <summary>마스코트 자기 제어. 모르는 action이면 null(도구가 NotSupported로 바꾼다).</summary>
        public string MascotCommand(string action, string value)
        {
            // 종료·재시작은 GameManager가 아니라 트레이 종료 경로를 쓴다 — 창·컨트롤러가 없어도 성립하므로 먼저 본다.
            var exitKind = JarvisShutdownSchedule.Parse(action);
            if (exitKind != JarvisShutdownKind.None) return ScheduleShutdown(exitKind);

            var gm = GameManager.Instance;
            if (gm == null) return null;
            var act = (action ?? "").Trim().ToLowerInvariant();
            try
            {
                switch (act)
                {
                    case "open_settings":
                        // 토글(OnSettings)이 아니라 열기/앞으로 — 이미 열려 있던 창을 닫고 "열었어요"라고 하던 결함(D32)
                        if (gm.SettingController == null) return null;
                        return gm.SettingController.OpenOrFocus()
                            ? "설정 창을 열었어요"   // loc-ignore 도구 결과(LLM 전용)
                            : "설정 창은 이미 열려 있어서 앞으로 가져왔어요";   // loc-ignore 도구 결과(LLM 전용)

                    case "open_tab":
                    {
                        if (gm.SettingController == null) return null;
                        // 모르는 탭 이름은 실패(not_done) — 넘긴 값과 탭 이름 목록을 돌려준다(전에는 null이라 "'open_tab'은(는) 제가 할 수 없는 동작이에요"로 보고됐다,
                        // 캐릭터 앱 C9 — C7·C8 검토 후속 M-4; 짧은 이름·영어 화면 이름은 SettingsTabNames가 받는다)
                        if (!TryParseTab(value, out var tab))
                            return JarvisMascotActions.NotDone(SettingsTabNames.NotFoundResult(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum)),
                                !SettingsViewFilter.IsTabHidden((int)UISettingEnums.TabsEnum.Debug)));
                        // 고급 전용 탭(개발자 도구)은 '고급 설정 보기'가 꺼져 있으면 열지 않는다 — 스위치를 대신 켜지 않고 켜는 곳을 알려 준다(스펙 2026-10-16 §2-4, 관리 패널 2단계와 같은 규칙).
                        // 열지 않았으니 성공이 아니다 — NotDone 표지로 돌려주면 도구가 실패(not_done)로 보고한다(캐릭터 앱 C7 — C2 검토 후속: 전에는 성공으로 적혀 모델·실행 기록이 '열었다'로 읽었다)
                        if (SettingsViewFilter.IsTabHidden((int)tab))
                            return JarvisMascotActions.NotDone("'" + SettingsLayoutSpec.TabDeveloper + "' 탭은 설정 창 메뉴 맨 아래 '" + AdvancedViewSwitch.Label   // loc-ignore 도구 결과(LLM 전용)
                                   + "'를 켜야 보이는 탭이에요 — 대신 켜지 않았어요. 사용자가 직접 켜면 열 수 있어요");   // loc-ignore 도구 결과(LLM 전용)
                        // 옛 이름(Password·Reset)은 합친 탭에서 그 카드가 보이게 스크롤한다(잠금 탭 '비밀번호 바꾸기'·일반 탭 맨 아래 '설정 초기화' — 스펙 2026-10-16 §2-4)
                        gm.SettingController.OpenAtTabRevealing((int)tab, SettingsTabNames.RevealCardOf(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum))));
                        // 결과의 탭 이름은 화면에 보이는 이름('일반' — 내부 이름 'Etc'가 아니다, 캐릭터 앱 C7) — 모델이 그대로 옮겨 말한다
                        return $"설정 창 '{SettingsTabNames.ScreenNameOf(tab.ToString())}' 탭을 열었어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "open_log":
                        if (gm.LogController == null) return null;
                        // 창 이름은 지금 이름 '대화 기록'(옛 '로그' — 스펙 2026-10-16 character-app-ui §3-3·§6, 캐릭터 앱 C7)
                        return gm.LogController.OpenOrFocus()
                            ? "대화 기록 창을 열었어요"   // loc-ignore 도구 결과(LLM 전용)
                            : "대화 기록 창은 이미 열려 있어서 앞으로 가져왔어요";   // loc-ignore 도구 결과(LLM 전용)

                    case "toggle_observe":
                    {
                        if (gm.SettingController == null) return null;
                        bool want = WantOn(value, RuntimeState.IsRealTalk);
                        if (RuntimeState.IsRealTalk != want) gm.SettingController.OnClickRealTalk();
                        // 사용자가 말로 켜고 끈 것 — 재접속 복원 대상에서 빼고 마지막 상태로 기록한다(D27)
                        gm.ServerClient?.NoteUserToggle(OpenMascotAI.Server.Protocol.RestorableFeature.RealTalk, want);
                        return "리얼톡(관찰) 모드를 " + (want ? "켰어요" : "껐어요");   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "toggle_think":
                    {
                        if (gm.ToggleManager == null) return null;
                        bool want = WantOn(value, RuntimeState.IsThink);
                        if (RuntimeState.IsThink != want) gm.ToggleManager.IsThink();
                        gm.ServerClient?.NoteUserToggle(OpenMascotAI.Server.Protocol.RestorableFeature.Think, want);   // 재접속 복원 대상에서 뺀다(D27)
                        return "생각 모드를 " + (want ? "켰어요" : "껐어요");   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "hide":
                    case "show":
                    {
                        // 트레이·우클릭 '캐릭터 보이기' 토글과 같은 경로·같은 상태(창의 실제 표시 여부) — 체크 표시가 어긋나지 않는다(C10).
                        var app = gm.TransparentApp;
                        if (app == null || app.HWnd == IntPtr.Zero) return null;
                        bool hide = act == "hide";
                        app.SetMascotVisible(!hide);
                        return hide
                            ? "잠깐 숨을게요 — '보여줘'/'나와'라고 말하거나 트레이 메뉴의 '캐릭터 보이기'를 다시 체크하면 돼요"   // loc-ignore 도구 결과(LLM 전용)
                            : "다시 나왔어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "set_character":
                        // 전환은 비동기라 도구 결과는 "바꾸고 있어요"까지만 말한다 — 그 뒤 실패하면 로그에만 남아 사용자는 바뀐 줄 알았다(점검 2026-11-17 K-16).
                        // 실패는 알림으로 따로 알린다(도구 결과는 이미 나갔다).
                        return SwitchCharacter(gm, value, name => ShowToast(AppInfo.DisplayName,
                            OpenMascotAI.Localization.Loc.F("'{0}' 캐릭터로 바꾸지 못했어요. 설정 창 캐릭터 탭에서 확인해 주세요.", name)));

                    case "move_to":
                    {
                        // 현재 표시 모니터 기준 모서리·가운데로 옮긴다(M2) — "가운데로 불러오기"와 같은 배치·저장 경로 재사용.
                        if (!MascotCorner.TryParse(value, out var ax, out var ay)) return null;   // 모르는 위치 — NotSupported로
                        var drag = gm.GetComponent<OpenMascotAI.Live2D.CharacterDragController>();
                        if (drag == null) return null;
                        drag.PlaceAtScreenAnchor(ax, ay);
                        return "캐릭터를 옮겼어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                DebugLog.Verbose($"[JarvisHost] mascot({act}) 실패: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// 종료·재시작 예약. 앱이 죽으면 도구 결과를 보고할 수 없으므로 **예약만 하고 즉시** 문장을 돌려준다 —
        /// 모델은 이 말을 받아 작별 인사를 하고, 실제 종료는 그 인사가 나간 뒤 Update(PumpShutdown)가 실행한다.
        /// 이미 예약돼 있으면 다시 예약하지 않는다(같은 턴에 두 번 부르면 종료가 앞당겨질 뿐이다).
        /// </summary>
        string ScheduleShutdown(JarvisShutdownKind kind)
        {
            var hook = kind == JarvisShutdownKind.Restart ? s_restartHook : s_quitHook;
            if (hook == null) return null;                    // 트레이 미설치 — 도구가 not_supported로 보고한다
            if (_exit.IsPending) return JarvisShutdownSchedule.AlreadyReply;
            if (!_exit.Schedule(kind, Time.unscaledTime)) return JarvisShutdownSchedule.AlreadyReply;
            return JarvisShutdownSchedule.ReplyFor(kind);
        }

        /// <summary>IJarvisHost — 관찰/생각 모드·현재 캐릭터·서버 연결·도구 수를 한 줄로(모델이 읽는 도구 결과).</summary>
        public string MascotStatus()
        {
            var gm = GameManager.Instance;
            string character = gm != null && gm.CharacterHost != null && gm.CharacterHost.Current != null
                ? gm.CharacterHost.Current.Id : "(없음)";   // loc-ignore 도구 결과(LLM 전용)
            bool connected = _server != null && _server.IsConnected;
            // TTS(목소리)는 서버 /health.tts_enabled에서 온다 — 구버전 서버라 값이 없으면 "알 수 없음"(M13).
            // 트레이 '목소리 끄기'(F10)를 켰으면 서버 설정과 무관하게 목소리가 나가지 않는다 — 모델이 "왜 소리가 없냐"에 맞게 답하도록 이유를 붙인다(그 트레이 이름으로 — 캐릭터 앱 C7).
            string tts = S.Current != null && S.Current.misc.quietMode ? "꺼짐(목소리 끄기)"   // loc-ignore 도구 결과(LLM 전용)
                : RuntimeState.ServerTtsEnabled == 1 ? "켜짐" : RuntimeState.ServerTtsEnabled == 0 ? "꺼짐" : "알 수 없음";   // loc-ignore 도구 결과(LLM 전용)
            return $"리얼톡(관찰): {(RuntimeState.IsRealTalk ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"생각 모드: {(RuntimeState.IsThink ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"목소리(TTS): {tts}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"캐릭터: {character}, 서버: {(connected ? "연결됨" : "끊김")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"도구: {Registry.Count}개";   // loc-ignore 도구 결과(LLM 전용)
        }

        /// <summary>"on"/"true"/"켜기" 등은 켜기, "off"/"false"/"끄기"는 끄기, 값이 없으면 현재 상태를 뒤집는다.</summary>
        static bool WantOn(string value, bool current)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            if (v.Length == 0) return !current;
            if (v == "on" || v == "true" || v == "1" || v == "yes" || v.StartsWith("켜")) return true;   // loc-ignore 입력 값 매칭
            if (v == "off" || v == "false" || v == "0" || v == "no" || v.StartsWith("끄") || v.StartsWith("꺼")) return false;   // loc-ignore 입력 값 매칭
            return !current;
        }

        /// <summary>
        /// open_tab의 value를 설정 탭 enum으로 — 이름(대소문자 무시)·숫자, 옛 이름 별칭(Sound→Voice·Password→Lock·Reset→Etc — 2026-10 탭 재구성 뒤)까지.
        /// -settingstab과 같은 표(Settings/SettingsTabNames, 스펙 2026-10-16 character-app-ui §2-4). 빈 값·모르는 값·범위 밖 숫자는 false.
        /// 숨은 고급 전용 탭(개발자 도구)을 열지 않는 규칙은 부르는 쪽(open_tab — SettingsViewFilter.IsTabHidden)이 본다.
        /// </summary>
        static bool TryParseTab(string value, out UISettingEnums.TabsEnum tab)
        {
            tab = default;
            if (!SettingsTabNames.TryResolve(value, Enum.GetNames(typeof(UISettingEnums.TabsEnum)), out var index)) return false;
            tab = ((UISettingEnums.TabsEnum[])Enum.GetValues(typeof(UISettingEnums.TabsEnum)))[index];   // GetNames와 같은 값 순서
            return true;
        }

        /// <summary>id 또는 표시 이름으로 캐릭터를 찾아 전환(비동기 — 결과는 로그). 못 찾으면 후보를 알려준다.</summary>
        /// <param name="onFailed">전환이 실패로 끝났을 때 부른다(인자 = 캐릭터 표시 이름) — 도구 결과가 나간 뒤라 호출자가 따로 알린다(K-16).</param>
        static string SwitchCharacter(GameManager gm, string value, Action<string> onFailed = null)
        {
            var host = gm.CharacterHost;
            if (host == null || host.Library == null) return null;
            var key = (value ?? "").Trim();
            if (key.Length == 0) return null;
            var entries = host.Library.Scan();
            OpenMascotAI.Characters.CharacterEntry found = null;
            foreach (var e in entries)
                if (string.Equals(e.Id, key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.DisplayName, key, StringComparison.OrdinalIgnoreCase)) { found = e; break; }
            if (found == null)
            {
                var names = new List<string>();
                foreach (var e in entries) names.Add(e.DisplayName);
                return $"'{key}' 캐릭터가 없어요 — 있는 캐릭터: {(names.Count > 0 ? string.Join(", ", names) : "(없음)")}";   // loc-ignore 도구 결과(LLM 전용)
            }
            var id = found.Id;
            var shown = found.DisplayName;
            host.SwitchTo(id, (ok, err) =>
            {
                DebugLog.Verbose(ok ? $"[JARVIS] 캐릭터 전환: {id}" : $"[JARVIS] 캐릭터 전환 실패: {err}");
                if (!ok) onFailed?.Invoke(shown);
            });
            return $"'{found.DisplayName}'(으)로 바꾸고 있어요";   // loc-ignore 도구 결과(LLM 전용)
        }
    }
}
