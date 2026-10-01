// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ReconnectWaker.cs
// 재접속 대기 깨우개(보안 S2 2단계) — 접속 토큰 거부 뒤 길게(60초 이상) 기다리는 접속 루프를 서버 설정 적용·종료 때 바로 깨운다.
// 깨운 호출이 끝나기 전에는 기다리던 쪽이 이어 실행되지 않는다(다음 차례로 미룬다): Unity의 메인 스레드 컨텍스트는 취소를 건 자리에서
// await 뒤를 그대로 이어 실행할 수 있어, 설정 적용이 깨우자마자 같은 호출 안에서 새 접속이 시작되면 바로 뒤의 "기존 연결 닫기"가
// 그 새 시도를 끊었다(K8 검토 1).
// ServerClient.Access(대기·깨우기)와 ServerClient.Transport(ConnectLoop·ApplyServerSettingsAndReconnect)가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Wakes the reconnect loop out of its long post-rejection wait when server settings are applied or the app quits. A woken
//     waiter always resumes on a later turn of the synchronization context, never inside Wake() itself, so the caller can finish
//     closing the old connection before the loop starts a new attempt.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>재접속 대기 하나를 깨울 수 있는 지연(순수, 스레드 안전하지 않음 — 메인 스레드에서 쓴다).</summary>
    public sealed class ReconnectWaker
    {
        CancellationTokenSource _cts = new CancellationTokenSource();

        /// <summary>seconds 동안 기다린다 — Wake가 불리면 일찍 끝나되, 그 뒤는 Wake를 부른 호출이 끝난 다음 차례에 이어진다. 예외를 던지지 않는다.</summary>
        public async Task DelayAsync(float seconds)
        {
            var cts = _cts;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(0f, seconds)), cts.Token);
                return;   // 끝까지 기다렸다
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            // 깨웠다 — 취소는 Wake 안에서 이 자리까지 이어 실행될 수 있다. 여기서 한 번 양보해 나머지(새 접속 시도)를 다음 차례로 미룬다.
            await Task.Yield();
        }

        /// <summary>지금 기다리는 대기를 깨운다 — 그 뒤에 시작한 대기는 다시 끝까지 기다린다. 깨운 대기는 이 호출이 끝난 뒤에 이어진다.</summary>
        public void Wake()
        {
            var old = _cts;
            _cts = new CancellationTokenSource();
            try { old.Cancel(); } catch (Exception) { }
            try { old.Dispose(); } catch (Exception) { }
        }
    }
}
