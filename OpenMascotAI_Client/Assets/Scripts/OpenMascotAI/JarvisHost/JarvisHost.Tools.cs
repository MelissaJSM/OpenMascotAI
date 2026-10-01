// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.Tools.cs — JarvisHost의 도구 지원 조각(IJarvisHost의 캡처·클립보드·self 구현).
// screen 도구 → CaptureScreen*Async(창 전면화 → GDI 캡처 → 축소 → JPEG → /upload/image), clipboard 도구 → ClipboardGet/Set,
// self(mascot) 도구 → MascotCommand/MascotStatus(설정·로그 창, 관찰/생각 토글, 숨김/표시, 캐릭터 전환, 종료 예약).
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

        /// <summary>메인스레드 전용 — 창/모니터/주 화면을 GDI로 찍어 축소 후 JPEG 인코딩. 실패는 null.</summary>
        static byte[] CaptureJpeg(int monitor, string windowTitle)
        {
            Texture2D shot = null, scaled = null;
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
                    shot = DesktopCapture.CaptureRegion(r.Left, r.Top, r.W, r.H);
                }
                else if (monitor >= 2)
                {
                    var mons = Win32.ListMonitors();
                    if (monitor > mons.Count) return null;
                    var b = mons[monitor - 1].Bounds;
                    shot = DesktopCapture.CaptureRegion(b.Left, b.Top, b.W, b.H);
                }
                else shot = DesktopCapture.CaptureFullPrimaryDisplay();

                if (shot == null) return null;
                var source = shot;
                if (Mathf.Max(shot.width, shot.height) > CaptureMaxSide)
                {
                    scaled = Downscale(shot, CaptureMaxSide);
                    if (scaled != null) source = scaled;
                }
                return source.EncodeToJPG(CaptureJpegQuality);
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 화면 캡처 실패: " + e.Message); return null; }
            finally
            {
                if (shot != null) Destroy(shot);
                if (scaled != null) Destroy(scaled);
            }
        }

        /// <summary>긴 변이 maxSide가 되도록 GPU에서 축소(Blit → ReadPixels). 실패하면 null(원본 그대로 쓴다).</summary>
        static Texture2D Downscale(Texture2D src, int maxSide)
        {
            float scale = (float)maxSide / Mathf.Max(src.width, src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(src.height * scale));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            Texture2D dst = null;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                dst = new Texture2D(w, h, TextureFormat.RGB24, false);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                dst.Apply();
                return dst;
            }
            catch (Exception e)
            {
                // ReadPixels·Apply가 던지면 반쯤 만든 텍스처가 남는다 — 원본으로 되돌아가기 전에 지운다.
                if (dst != null) Destroy(dst);
                DebugLog.Verbose("[JarvisHost] 캡처 축소 실패: " + e.Message);
                return null;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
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
                        if (!TryParseTab(value, out var tab)) return null;
                        gm.SettingController.OpenAtTab((int)tab);
                        return $"설정 창 '{tab}' 탭을 열었어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "open_log":
                        if (gm.LogController == null) return null;
                        return gm.LogController.OpenOrFocus()
                            ? "로그 창을 열었어요"   // loc-ignore 도구 결과(LLM 전용)
                            : "로그 창은 이미 열려 있어서 앞으로 가져왔어요";   // loc-ignore 도구 결과(LLM 전용)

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
                        var hwnd = gm.TransparentApp != null ? gm.TransparentApp.HWnd : IntPtr.Zero;
                        if (hwnd == IntPtr.Zero) return null;
                        bool hide = act == "hide";
                        Win32.ShowWindow(hwnd, hide ? Win32.SW_HIDE : Win32.SW_SHOW);
                        return hide
                            ? "잠깐 숨을게요 — '보여줘'/'나와'라고 말하거나 트레이 메뉴의 '마스코트 보이기'로 다시 부르시면 돼요"   // loc-ignore 도구 결과(LLM 전용)
                            : "다시 나왔어요";   // loc-ignore 도구 결과(LLM 전용)
                    }

                    case "set_character":
                        return SwitchCharacter(gm, value);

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
            return $"리얼톡(관찰): {(RuntimeState.IsRealTalk ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
                   $"생각 모드: {(RuntimeState.IsThink ? "켜짐" : "꺼짐")}, " +   // loc-ignore 도구 결과(LLM 전용)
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

        /// <summary>open_tab의 value를 설정 탭 enum으로(이름 대소문자 무시). 빈 값·미정의 값은 false.</summary>
        static bool TryParseTab(string value, out UISettingEnums.TabsEnum tab)
        {
            tab = default;
            var v = (value ?? "").Trim();
            if (v.Length == 0) return false;
            if (!Enum.TryParse(v, true, out tab)) return false;
            return Enum.IsDefined(typeof(UISettingEnums.TabsEnum), tab);   // 범위 밖 숫자 거부
        }

        /// <summary>id 또는 표시 이름으로 캐릭터를 찾아 전환(비동기 — 결과는 로그). 못 찾으면 후보를 알려준다.</summary>
        static string SwitchCharacter(GameManager gm, string value)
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
            host.SwitchTo(id, (ok, err) => DebugLog.Verbose(ok ? $"[JARVIS] 캐릭터 전환: {id}" : $"[JARVIS] 캐릭터 전환 실패: {err}"));
            return $"'{found.DisplayName}'(으)로 바꾸고 있어요";   // loc-ignore 도구 결과(LLM 전용)
        }
    }
}
