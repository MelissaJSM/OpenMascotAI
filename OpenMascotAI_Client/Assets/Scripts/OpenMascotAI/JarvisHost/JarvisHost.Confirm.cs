// ──────────────────────────────────────────────────────────────────────────────
// JarvisHost/JarvisHost.Confirm.cs — JarvisHost의 확인·메인스레드 진입 조각.
// IJarvisHost.RunOnMainAsync/ConfirmAsync 구현, 입력창/음성 "응/아니" 소비(InputHandler → TryAnswerPendingConfirm),
// 확인 워치독, 숨김 창 복구, 확인 중 마이크 되살리기(Update → PumpConfirmMic).
// EN: JarvisHost partial: main-thread hop (RunOnMainAsync), confirm request bridging to JarvisConfirmPanel with a
//     watchdog, text/voice yes-no answers, and mic re-enable while a confirm is pending.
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
using OpenMascotAI.Localization;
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
    /// <summary>JarvisHost의 확인 패널·대기 부분(partial, 2026-09-17 T6) — 입력창/음성 답 소비, IJarvisHost 확인 요청(ConfirmAsync)·워치독·창 복구·확인 중 마이크 펌프.</summary>
    public sealed partial class JarvisHost
    {
        /// <summary>
        /// 입력창/음성 텍스트가 대기 중 확인의 답이면 소비하고 true. fromVoice면 고위험 그룹(powershell·전원·강제 종료)의
        /// 확인은 화자 등록이 없을 때 음성 답을 받지 않고(부록 S6) 버튼·입력으로 답하라고 안내만 한다 — 스피커 소리·옆
        /// 사람 목소리로 승인되는 것을 막는다. 타이핑 답(fromVoice=false)은 이 제한을 받지 않는다.
        /// </summary>
        public bool TryAnswerPendingConfirm(string text, bool fromVoice = false)
        {
            if (_confirm == null || !_confirm.IsOpen) return false;
            var s = Settings; if (s == null || !s.textConfirm) return false;
            if (fromVoice && !JarvisRiskPolicy.VoiceAnswerAllowed(_confirm.PendingGroup, RuntimeState.SpeakerEnrolled))
            {
                // 고위험 확인 + 화자 미등록 — 음성 답을 삼키되 실행하지 않는다(패널은 그대로 열려 있다).
                GameManager.Instance?.PanelManager?.ShowTransientStatus(Loc.T("이 작업은 버튼이나 입력으로 답해 주세요"));
                return true;
            }
            if (JarvisRiskPolicy.IsNegative(text)) { _confirm.Answer(false); return true; }
            if (JarvisRiskPolicy.IsAffirmative(text)) { _confirm.Answer(true); return true; }
            return false;
        }

        // ── IJarvisHost ──────────────────────────────────────────────────────
        /// <summary>
        /// fn을 메인스레드에서 실행한 결과 Task. 이미 메인스레드면 동기 실행(교착 방지), 아니면 Update 큐에 넣는다.
        /// 호스트가 종료 중이면 취소된 Task — 호출자는 OperationCanceledException을 각오해야 한다.
        /// </summary>
        public Task<T> RunOnMainAsync<T>(Func<T> fn)
        {
            if (_shutdown) return Task.FromCanceled<T>(new CancellationToken(true));
            // 이미 메인스레드면 곧바로 실행한다 — 큐에 넣으면 다음 Update까지 기다리게 되고,
            // 메인스레드가 결과를 블로킹 대기하는 경로에선 그대로 교착이다.
            if (Thread.CurrentThread.ManagedThreadId == _mainThreadId)
            {
                try { return Task.FromResult(fn()); } catch (Exception e) { return Task.FromException<T>(e); }
            }
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(() => { try { tcs.TrySetResult(fn()); } catch (Exception e) { tcs.TrySetException(e); } },
                 () => tcs.TrySetCanceled());
            return tcs.Task;
        }

        /// <summary>
        /// 확인 패널을 띄우고 답을 기다린다(어느 스레드에서 불러도 됨 — 패널 조작은 Post로 메인스레드에). 패널이 없거나 종료 중이면 false.
        /// 사용자 거부·시간 초과는 false(초과는 req.TimedOut), ct 취소(새 채팅)는 OperationCanceledException.
        /// </summary>
        public Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct)
        {
            if (_shutdown) return Task.FromResult(false);
            if (!_confirmAvailable)
            {
                DebugLog.Verbose("[JARVIS] 확인 패널 없음 — 위험 작업 거부");
                return Task.FromResult(false);
            }
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Post(() =>
            {
                if (_confirm == null) { tcs.TrySetResult(false); return; }
                // mascot hide로 창이 숨겨져 있으면 확인 패널도 안 보인다 — 물어보기 전에 창을 되살린다.
                EnsureWindowVisible();
                GameManager.Instance?.PanelManager?.ShowTransientStatus(req.Message);     // 다음 문장이 오면 교체되는 일시 상태 (C2)
                // 스펙 §5 — 음성으로 "응/아니"에 답할 수 있어야 한다. 단, 도구 호출 전 한마디가 아직 재생 중이면
                // 자기 목소리가 마이크로 들어가 일반 채팅으로 전송돼 이 턴을 스스로 취소한다(C3) —
                // 재생이 끝난 뒤에 되살린다(PumpConfirmMic).
                _confirmMicPending = true;
                _confirm.Show(req, yes =>
                {
                    _confirmMicPending = false;
                    _confirmMicOpen = false;
                    SuppressMicAfterConfirm();
                    tcs.TrySetResult(yes);
                });
            }, () => tcs.TrySetResult(false));
            ct.Register(() => { Post(() => _confirm?.Answer(false)); tcs.TrySetCanceled(); });
            // 워치독 — 패널이 어떤 이유로든(코루틴 중단·오브젝트 비활성) 카운트다운을 끝내지 못해도
            // 대기 시간 + 5초면 아니오로 닫는다. 도구 하나가 턴을 영원히 잡고 있으면 안 된다.
            _ = ConfirmWatchdog(tcs, req, Mathf.Max(1, req.WaitSec), ct);
            return tcs.Task;
        }

        /// <summary>
        /// 확인 창 미리보기(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획) — req를 도구 없이 띄우고 그 카드를
        /// 돌려준다(메인스레드). 답은 버린다 — 기다리는 도구가 없고, 일시 상태 글·마이크도 건드리지 않는다. 패널이 없거나 다른 확인이 떠 있으면(진짜 확인을 닫지 않게) null.
        /// </summary>
        public RectTransform ShowConfirmPreview(ConfirmRequest req)
        {
            if (!_confirmAvailable || _shutdown || _confirm == null || _confirm.IsOpen || req == null) return null;
            _confirm.Show(req, _ => { });
            return _confirm.Card;
        }

        /// <summary>미리보기로 띄운 확인 창을 닫는다(아니오 — 콜백은 비어 있다). 그사이 다른 확인으로 바뀌었으면 건드리지 않는다.</summary>
        public void HideConfirmPreview(ConfirmRequest req)
        {
            if (_confirm != null && _confirm.IsShowing(req)) _confirm.Answer(false);
        }

        /// <summary>
        /// 확인 대기 감시 — 대기 시간 + 5초가 지나도 답이 없으면 패널을 닫고 아니오로 끝낸다.
        /// 사용자가 거부한 것이 아니라 시간이 초과된 것이므로 ConfirmRequest.TimedOut을 세워
        /// 디스패처가 denied_by_user 대신 confirm_timeout으로 보고하게 한다(패널 자체 카운트다운과 같은 결론).
        /// 플래그는 tcs를 끝내기 전에 직접 세운다 — Post는 다음 Update라 디스패처가 먼저 읽을 수 있다.
        /// </summary>
        async Task ConfirmWatchdog(TaskCompletionSource<bool> tcs, ConfirmRequest req, int waitSec, CancellationToken ct)
        {
            try { await Task.Delay((waitSec + 5) * 1000, ct).ConfigureAwait(false); }
            catch (Exception) { return; }   // 취소(인터럽트)는 ct.Register가 이미 처리한다
            if (tcs.Task.IsCompleted) return;
            if (req != null) req.TimedOut = true;
            Post(() => _confirm?.AnswerTimeout());
            tcs.TrySetResult(false);
        }

        /// <summary>숨김(mascot hide) 상태면 창을 다시 보이게 한다 — 보이지 않는 확인 패널에는 답할 수 없다.</summary>
        static void EnsureWindowVisible()
        {
            try
            {
                var app = GameManager.Instance != null ? GameManager.Instance.TransparentApp : null;
                var hwnd = app != null ? app.HWnd : IntPtr.Zero;
                if (hwnd == IntPtr.Zero || Win32.IsWindowVisible(hwnd)) return;
                Win32.ShowWindow(hwnd, Win32.SW_SHOW);
                Win32.SetForegroundWindow(hwnd);
            }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 전 창 복구 실패: " + e.Message); }
        }

        /// <summary>confirm 대기 중 마이크 부활 — 스피커에서 한마디가 끝난 뒤 1회. 패널이 닫혔으면 취소.</summary>
        void PumpConfirmMic()
        {
            if (!_confirmMicPending) return;
            if (!HasPendingConfirm) { _confirmMicPending = false; _confirmMicOpen = false; return; }
            var src = GameManager.Instance != null ? GameManager.Instance.AudioSource : null;
            bool playing = src != null && src.isPlaying;
            if (playing) { _confirmMicOpen = false; return; }   // 말하는 중 — 재생 시작 시 StreamPlaybackLoop이 이미 Suppress했다(에코 방지)
            if (_confirmMicOpen) return;
            // 문장 사이 공백·재생 종료마다 다시 연다 — 도구 호출 전 한마디가 여러 문장이어도 음성 "응/아니"가 계속 통한다(리뷰 2026-09-02)
            _confirmMicOpen = true;
            ResumeMicForConfirm();
        }

        /// <summary>확인 패널이 뜬 동안만 음성 인식을 되살린다(스펙 §5 — 음성 "응/아니"). 마이크가 꺼져 있으면 무해한 no-op.</summary>
        static void ResumeMicForConfirm()
        {
            try { GameManager.Instance?.StreamingSampleMic?.ResumeListening(); }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 중 마이크 복구 실패: " + e.Message); }
        }

        /// <summary>확인이 끝나면 턴의 나머지는 원래대로 억제 상태로 되돌린다(ResponseTextEnd(true)가 최종 해제).</summary>
        static void SuppressMicAfterConfirm()
        {
            try { GameManager.Instance?.StreamingSampleMic?.SuppressListening(); }
            catch (Exception e) { DebugLog.Verbose("[JarvisHost] 확인 후 마이크 억제 실패: " + e.Message); }
        }
    }
}
