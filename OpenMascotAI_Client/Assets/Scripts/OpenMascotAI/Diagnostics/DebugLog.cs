// ──────────────────────────────────────────────────────────────────────────────
// Diagnostics/DebugLog.cs
// 앱 전역 디버그 로그 싱크 — Verbose(탭 전용 로그)와 Unity 로그 훅이 하나의 DebugLogBuffer에 쌓고, 설정창 DebugTabController가 읽는다.
// 훅은 RuntimeInitializeOnLoadMethod(BeforeSceneLoad)로 자동 설치되므로 호출자가 초기화할 것은 없다.
// EN: Process-wide debug log sink. Verbose() and the Unity log hook (auto-installed before the first scene) feed one
//     DebugLogBuffer that the settings window's debug tab renders.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>
    /// 앱 전역 디버그 로그 싱크(디버그 탭이 읽는다).
    ///  - <see cref="Verbose"/>: 구 `if (misc.debug) Debug.Log(...)` 대체. 버퍼에만 쌓이고 Unity 콘솔·Player.log에는 가지 않는다.
    ///  - Unity 로그(Log/Warning/Error/Exception/Assert)는 BeforeSceneLoad에 설치되는 훅이 같은 버퍼로 받는다(인트로 씬 로그부터 잡힌다).
    /// </summary>
    public static class DebugLog
    {
        /// <summary>전역 링 버퍼(기본 500줄) — 디버그 탭이 Snapshot/Version으로 읽고 [지우기]로 Clear한다.</summary>
        public static readonly DebugLogBuffer Buffer = new DebugLogBuffer();
        static bool s_hooked;   // 훅 중복 설치 방지(도메인 리로드 없이 재진입해도 한 번만)

        /// <summary>탭 전용 상세 로그 — 버퍼에만 쌓이고 Unity 콘솔·Player.log에는 가지 않는다. 어느 스레드에서 불러도 된다(버퍼가 락).</summary>
        public static void Verbose(string message) => Buffer.Add(DebugLogLevel.Verbose, message, DateTime.Now);

        /// <summary>첫 씬 로드 전에 Unity 로그 훅(logMessageReceivedThreaded — 워커 스레드 로그도 받는다)을 설치한다. 한 번만.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InstallHook()
        {
            if (s_hooked) return;
            s_hooked = true;
            Application.logMessageReceivedThreaded += AddUnityLog;
        }

        /// <summary>Unity 로그 한 건을 버퍼에 넣는다(훅 콜백·테스트 공용). Exception은 스택 첫 줄을 " @ "로 덧붙인다.</summary>
        public static void AddUnityLog(string condition, string stackTrace, LogType type)
        {
            var level = type == LogType.Log ? DebugLogLevel.Log
                      : type == LogType.Warning ? DebugLogLevel.Warning
                      : DebugLogLevel.Error;
            string msg = condition ?? "";
            if (type == LogType.Exception && !string.IsNullOrEmpty(stackTrace))
            {
                int nl = stackTrace.IndexOf('\n');
                string first = (nl >= 0 ? stackTrace.Substring(0, nl) : stackTrace).Trim();
                if (first.Length > 0) msg = msg + " @ " + first;
            }
            Buffer.Add(level, msg, DateTime.Now);
        }
    }
}
