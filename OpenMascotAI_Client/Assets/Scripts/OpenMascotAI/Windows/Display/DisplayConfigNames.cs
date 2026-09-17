// ──────────────────────────────────────────────────────────────────────────────
// Windows/Display/DisplayConfigNames.cs
// GDI 장치 이름(\\.\DISPLAY1) → 모니터 친숙 이름(EDID) 표 — QueryDisplayConfig/DisplayConfigGetDeviceInfo를 구조체 선언 없이
// 원시 버퍼 오프셋으로 읽는다. MonitorInterop.ListMonitors가 캡처 디스플레이 드롭다운 라벨용으로 부른다. 실패는 빈 표.
// EN: Maps GDI display device names to EDID friendly names via QueryDisplayConfig, reading the native structs by
//     raw offsets instead of marshalled declarations. Called by MonitorInterop.ListMonitors for capture-monitor
//     labels; every failure yields an empty map.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OpenMascotAI.Windows.Display
{
    /// <summary>
    /// GDI 장치 이름(\\.\DISPLAY1) → 모니터 친숙 이름(EDID, 예 "LG ULTRAGEAR") 표 — QueryDisplayConfig 활성 경로의
    /// source(GDI 이름)와 target(친숙 이름)을 잇는다(스펙 2026-09-13 realtalk-capture-monitor §4-3).
    /// DISPLAYCONFIG_PATH_INFO(72B)·MODE_INFO(64B, 공용체 포함)는 마샬링 선언 없이 원시 버퍼 오프셋으로 읽는다.
    /// 친숙 이름은 라벨 장식이라 모든 실패는 빈 표로 흡수한다(라벨은 "모니터"로 떨어진다).
    /// </summary>
    static class DisplayConfigNames
    {
        const uint QdcOnlyActivePaths = 0x2;   // QDC_ONLY_ACTIVE_PATHS — 지금 켜진 경로만
        const int ErrorSuccess = 0, ErrorInsufficientBuffer = 122;

        // 구조체를 마샬링 선언하지 않는 이유: MODE_INFO가 공용체를 품어 C# 선언이 장황하고, 여기서는 경로의 LUID·id 네 값만 필요하다.
        const int PathInfoSize = 72, ModeInfoSize = 64;
        // DISPLAYCONFIG_PATH_INFO: sourceInfo{LUID adapterId @0, id @8, …}(20B) + targetInfo{LUID adapterId @20, id @28, …}
        const int SourceAdapterOffset = 0, SourceIdOffset = 8, TargetAdapterOffset = 20, TargetIdOffset = 28;

        // DISPLAYCONFIG_DEVICE_INFO_HEADER{type, size, LUID adapterId, id} = 20B
        const int GetSourceName = 1, GetTargetName = 2;   // DISPLAYCONFIG_DEVICE_INFO_TYPE — source(GDI 이름)/target(친숙 이름) 요청
        const int SourceNameSize = 84;              // header + viewGdiDeviceName[32]
        const int SourceNameOffset = 20;
        const int TargetNameSize = 420;             // header + flags + outputTechnology + edid ids + connectorInstance + friendly[64] + path[128]
        const int TargetFriendlyNameOffset = 36;

        /// <summary>QueryDisplayConfig에 필요한 경로·모드 배열 크기.</summary>
        [DllImport("user32.dll")]
        static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        /// <summary>활성 디스플레이 경로(source→target) 배열을 채운다. 배열은 원시 HGlobal 버퍼.</summary>
        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, IntPtr pathArray,
            ref uint numModeInfoArrayElements, IntPtr modeInfoArray, IntPtr currentTopologyId);

        /// <summary>경로의 source/target 장치 이름 조회 — 요청 패킷(헤더+출력 버퍼)을 원시 메모리로 넘긴다.</summary>
        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(IntPtr requestPacket);

        /// <summary>GDI 장치 이름 → 친숙 이름 표(대소문자 무시). 활성 경로만, 복제 구성은 첫 target만. 어떤 실패든 빈 표.</summary>
        public static Dictionary<string, string> GdiToFriendly()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            IntPtr paths = IntPtr.Zero, modes = IntPtr.Zero;
            try
            {
                uint numPaths = 0, numModes = 0;
                int rc = ErrorInsufficientBuffer;
                // 크기 조회와 실제 조회 사이에 구성이 바뀌면 ERROR_INSUFFICIENT_BUFFER — 몇 번만 다시 시도
                for (int attempt = 0; attempt < 3 && rc == ErrorInsufficientBuffer; attempt++)
                {
                    if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out numPaths, out numModes) != ErrorSuccess) return map;
                    Free(ref paths);
                    Free(ref modes);
                    paths = Marshal.AllocHGlobal((int)Math.Max(1u, numPaths) * PathInfoSize);
                    modes = Marshal.AllocHGlobal((int)Math.Max(1u, numModes) * ModeInfoSize);
                    rc = QueryDisplayConfig(QdcOnlyActivePaths, ref numPaths, paths, ref numModes, modes, IntPtr.Zero);
                }
                if (rc != ErrorSuccess) return map;

                for (int i = 0; i < numPaths; i++)
                {
                    IntPtr path = IntPtr.Add(paths, i * PathInfoSize);
                    string gdi = QueryName(path, SourceAdapterOffset, SourceIdOffset, GetSourceName, SourceNameSize, SourceNameOffset);
                    string friendly = QueryName(path, TargetAdapterOffset, TargetIdOffset, GetTargetName, TargetNameSize, TargetFriendlyNameOffset);
                    // 복제(미러) 구성은 한 source에 target이 여럿 — 첫 이름만 쓴다
                    if (!string.IsNullOrEmpty(gdi) && !string.IsNullOrEmpty(friendly) && !map.ContainsKey(gdi))
                        map[gdi] = friendly;
                }
            }
            catch (Exception)
            {
                // 친숙 이름은 장식 — 실패하면 빈 표
            }
            finally
            {
                Free(ref paths);
                Free(ref modes);
            }
            return map;
        }

        /// <summary>경로의 adapterId·id로 DISPLAYCONFIG_*_DEVICE_NAME 요청을 채워 이름 문자열을 읽는다. 실패는 null.</summary>
        static string QueryName(IntPtr path, int adapterOffset, int idOffset, int type, int size, int nameOffset)
        {
            IntPtr req = Marshal.AllocHGlobal(size);
            try
            {
                for (int k = 0; k < size; k++) Marshal.WriteByte(req, k, 0);   // 이름 버퍼 null 종료 보장
                Marshal.WriteInt32(req, 0, type);
                Marshal.WriteInt32(req, 4, size);
                Marshal.WriteInt32(req, 8, Marshal.ReadInt32(path, adapterOffset));        // LUID.LowPart
                Marshal.WriteInt32(req, 12, Marshal.ReadInt32(path, adapterOffset + 4));   // LUID.HighPart
                Marshal.WriteInt32(req, 16, Marshal.ReadInt32(path, idOffset));
                if (DisplayConfigGetDeviceInfo(req) != ErrorSuccess) return null;
                return Marshal.PtrToStringUni(IntPtr.Add(req, nameOffset));
            }
            finally
            {
                Marshal.FreeHGlobal(req);
            }
        }

        /// <summary>HGlobal 버퍼 해제 후 Zero로(재시도 루프에서 두 번 해제되지 않게).</summary>
        static void Free(ref IntPtr p)
        {
            if (p == IntPtr.Zero) return;
            Marshal.FreeHGlobal(p);
            p = IntPtr.Zero;
        }
    }
}
