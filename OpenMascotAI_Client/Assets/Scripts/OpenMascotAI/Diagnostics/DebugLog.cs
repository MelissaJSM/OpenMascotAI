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
        public static readonly DebugLogBuffer Buffer = new DebugLogBuffer();
        static bool s_hooked;

        public static void Verbose(string message) => Buffer.Add(DebugLogLevel.Verbose, message, DateTime.Now);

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
