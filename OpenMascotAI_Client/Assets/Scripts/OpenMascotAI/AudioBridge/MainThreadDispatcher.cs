// ──────────────────────────────────────────────────────────────────────────────
// AudioBridge/MainThreadDispatcher.cs
// 다른 스레드(VoicePipelineWorker 등)에서 넘어온 Action을 큐에 쌓아 두었다가 Unity 메인 스레드의 Update에서 실행한다.
// StreamingSampleMic·UtteranceSampler가 필드로 하나씩 들고 자기 Update에서 Update()를 불러 비운다.
// EN: Minimal main-thread dispatcher — worker threads enqueue Actions, the owning MonoBehaviour drains them
//     in Update(). Owned by StreamingSampleMic and UtteranceSampler.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace OpenMascotAI.AudioBridge
{
    /// <summary>
    /// Helper class to dispatch events from main thread.
    /// Useful to pass events from other threads to Unity main thread.
    /// Task 생성·RunSynchronously 대신 Action을 직접 큐잉한다(A5, 2026-09-17) — 디스패치마다 Task 인스턴스를
    /// 할당하지 않고, 실행 중 예외도 try/catch로 로그를 남긴다(옛 경로는 RunSynchronously 예외가 조용히 삼켜졌다).
    /// </summary>
    public class MainThreadDispatcher
    {
        private readonly ConcurrentQueue<Action> _actions = new ConcurrentQueue<Action>();   // 어느 스레드에서든 Enqueue, 비우기는 Update(메인)에서만

        /// <summary>
        /// Add action to be executed on main Unity thread.
        /// </summary>
        public void Execute(Action action)
        {
            _actions.Enqueue(action);
        }

        /// <summary>
        /// Call this in Unity update to flush all pending actions.
        /// </summary>
        public void Update()
        {
            while (_actions.TryDequeue(out var action))
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
    }
}