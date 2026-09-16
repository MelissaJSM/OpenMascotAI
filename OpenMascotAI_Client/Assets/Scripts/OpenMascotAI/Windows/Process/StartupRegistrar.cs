using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Settings;
using UnityEngine;

using OpenMascotAI.Windows.Tray;
namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 윈도우 시작 시 자동 실행 등록 — HKCU\Software\Microsoft\Windows\CurrentVersion\Run에
    /// 값(StartupCommand.ValueName)을 기록/삭제한다. 관리자 권한 불필요.
    ///
    /// Microsoft.Win32.Registry 대신 advapi32를 직접 부른다 — IL2CPP 실빌드에서 BCL
    /// Process가 조용히 실패한 전례(2026-08-28 자비스 실측)가 있어, 새 OS 연동 코드는
    /// P/Invoke 직행이 규칙이다(AppRelauncher·MonitorInterop과 같은 스타일).
    /// 에디터에서는 no-op — Unity.exe가 시작 프로그램으로 등록되는 사고 방지.
    /// </summary>
    public static class StartupRegistrar
    {
        const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        /// <summary>설정값 → 레지스트리 멱등 동기화. ON = 현재 exe 경로로 기록(경로 이동·업데이트
        /// 후에도 갱신), OFF = 값 삭제(없으면 무해). 실패는 경고 로그만 — 앱 동작에 영향 없음.</summary>
        public static void Sync(bool enabled)
        {
            if (Application.isEditor) return;
            try
            {
                if (enabled) SetValue(StartupCommand.Format(TrayIconService.ExecutablePath()));
                else DeleteValue();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[StartupRegistrar] 자동 시작 동기화 실패: " + e.Message);
            }
        }

        static void SetValue(string command)
        {
            if (string.IsNullOrEmpty(command))
            {
                Debug.LogWarning("[StartupRegistrar] exe 경로가 비어 있어 자동 시작 등록 생략");
                return;
            }
            int rc = RegCreateKeyEx(HkeyCurrentUser, RunKeyPath, 0, null, 0, KeySetValue,
                IntPtr.Zero, out var hKey, out _);
            if (rc != ErrorSuccess)
            {
                Debug.LogWarning($"[StartupRegistrar] Run 키 열기 실패 (코드 {rc})");
                return;
            }
            try
            {
                // cbData는 널 종료 포함 바이트 수 — 유니코드 문자열이라 (길이+1)*2.
                rc = RegSetValueEx(hKey, StartupCommand.ValueName, 0, RegSz, command,
                    (command.Length + 1) * 2);
                if (rc != ErrorSuccess)
                    Debug.LogWarning($"[StartupRegistrar] 값 기록 실패 (코드 {rc})");
                else
                    Debug.Log("[StartupRegistrar] 자동 시작 등록: " + command);
            }
            finally { RegCloseKey(hKey); }
        }

        static void DeleteValue()
        {
            int rc = RegCreateKeyEx(HkeyCurrentUser, RunKeyPath, 0, null, 0, KeySetValue,
                IntPtr.Zero, out var hKey, out _);
            if (rc != ErrorSuccess)
            {
                Debug.LogWarning($"[StartupRegistrar] Run 키 열기 실패 (코드 {rc})");
                return;
            }
            try
            {
                rc = RegDeleteValue(hKey, StartupCommand.ValueName);
                if (rc != ErrorSuccess && rc != ErrorFileNotFound)   // 값 부재는 정상(OFF 멱등)
                    Debug.LogWarning($"[StartupRegistrar] 값 삭제 실패 (코드 {rc})");
                else if (rc == ErrorSuccess)
                    Debug.Log("[StartupRegistrar] 자동 시작 해제");
            }
            finally { RegCloseKey(hKey); }
        }

        // ── advapi32 ────────────────────────────────────────────────────────────
        // HKEY_CURRENT_USER 의사 핸들 — 64비트에서는 부호 확장된 값이어야 한다.
        static readonly IntPtr HkeyCurrentUser = new IntPtr(unchecked((int)0x80000001));
        const uint KeySetValue = 0x0002;   // KEY_SET_VALUE — 값 기록·삭제에 충분
        const uint RegSz = 1;              // REG_SZ
        const int ErrorSuccess = 0, ErrorFileNotFound = 2;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegCreateKeyExW")]
        static extern int RegCreateKeyEx(IntPtr hKey, string lpSubKey, int reserved, string lpClass,
            uint dwOptions, uint samDesired, IntPtr lpSecurityAttributes,
            out IntPtr phkResult, out uint lpdwDisposition);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegSetValueExW")]
        static extern int RegSetValueEx(IntPtr hKey, string lpValueName, int reserved, uint dwType,
            string lpData, int cbData);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegDeleteValueW")]
        static extern int RegDeleteValue(IntPtr hKey, string lpValueName);

        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(IntPtr hKey);
    }
}
