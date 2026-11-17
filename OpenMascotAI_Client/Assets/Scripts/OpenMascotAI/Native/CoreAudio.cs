// ──────────────────────────────────────────────────────────────────────────────
// Native/CoreAudio.cs
// Windows Core Audio COM 인터롭 — 재생 장치 목록·기본 장치 전환(비공개 IPolicyConfig)·마스터 볼륨/음소거·앱별 세션 볼륨·
// 프로세스 세션 진단. 자비스 SystemTools(볼륨 도구), SoundOutputApplier(앱별 출력 장치), SoundTabController(장치 드롭다운)가 부른다.
// COM 인터페이스는 vtable 순서 그대로 선언한다(쓰지 않는 메서드도 자리를 지켜야 한다).
// EN: Core Audio COM interop (MMDevice/EndpointVolume/AudioSession + undocumented IPolicyConfig): render device
//     list, default-device switching, master volume/mute, per-app session volume and per-process session diagnostics.
//     Used by Jarvis SystemTools, SoundOutputApplier and the sound settings tab. Interface member order is the ABI.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Native
{
    /// <summary>
    /// Windows Core Audio(MMDevice/EndpointVolume/AudioSession) COM 인터롭 — 마스터 볼륨·음소거·앱별 볼륨.
    /// 볼륨 키(keybd_event)는 단계가 2씩 뛰고 절대값을 못 정하므로 여기서 직접 다룬다.
    /// 인터페이스 vtable 순서가 곧 ABI다 — 메서드를 지우거나 순서를 바꾸면 엉뚱한 함수가 불린다(쓰지 않는 것도 자리를 남긴다).
    /// </summary>
    public static class CoreAudio
    {
        const int EDataFlowRender = 0;   // eRender
        const int EDataFlowCapture = 1;  // eCapture
        const int ERoleConsole = 0;      // eConsole
        const int ERoleCommunications = 2;   // eCommunications
        const int CLSCTX_ALL = 0x17;

        // ── COM 인터페이스 ────────────────────────────────────────────────
        /// <summary>MMDeviceEnumerator coclass — new로 만들고 IMMDeviceEnumerator로 캐스트하면 CoCreateInstance가 된다.</summary>
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorComObject { }

        /// <summary>장치 열거·기본 장치·id로 장치 찾기. 모든 메서드는 HRESULT를 그대로 돌려준다([PreserveSig]).</summary>
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint stateMask, [MarshalAs(UnmanagedType.IUnknown)] out object devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        /// <summary>재생 장치 하나 — Activate로 IAudioEndpointVolume/IAudioSessionManager2를 얻고, 속성 저장소에서 친숙 이름을 읽는다.</summary>
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(uint access, [MarshalAs(UnmanagedType.IUnknown)] out object store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }

        /// <summary>EnumAudioEndpoints 결과 컬렉션.</summary>
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index, out IMMDevice device);
        }

        /// <summary>속성 저장소 키(fmtid + pid) — 여기서는 PKEY_Device_FriendlyName만 쓴다.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY { public Guid fmtid; public uint pid; }

        /// <summary>PROPVARIANT(x64 24바이트) — 여기서는 VT_LPWSTR(31)만 읽는다.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct PROPVARIANT { public ushort vt; public ushort r1; public ushort r2; public ushort r3; public IntPtr p; public IntPtr p2; }

        /// <summary>장치 속성 저장소 — FriendlyName이 GetValue만 쓴다.</summary>
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int Commit();
        }

        /// <summary>PolicyConfigClient coclass(비공개) — IPolicyConfig를 얻는 유일한 경로. 공개 API에는 기본 장치 전환이 없다.</summary>
        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        class PolicyConfigClientComObject { }

        /// <summary>비공개 IPolicyConfig — 기본 재생 장치 전환. 앞의 10칸은 쓰지 않지만 vtable 자리를 지킨다.</summary>
        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr format);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int isDefault, out IntPtr format);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr endpointFormat, IntPtr mixFormat);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, int isDefault, out long defaultPeriod, out long minPeriod);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, ref long period);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, out int mode);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fxStore, ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fxStore, ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
        }

        /// <summary>PROPVARIANT가 가진 문자열 메모리 해제 — GetValue로 받은 값은 호출자가 반드시 지워야 샌다.</summary>
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pvar);

        // PKEY_Device_FriendlyName = {a45c254e-…}, pid 14
        static readonly Guid DevicePropertiesFmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
        const uint PidDeviceFriendlyName = 14;
        const uint DEVICE_STATE_ACTIVE = 1;
        const ushort VT_LPWSTR = 31;

        /// <summary>장치 마스터 볼륨·음소거(IMMDevice.Activate로 얻음). 스칼라(0~1) 판만 쓴다 — dB 판은 자리 유지용.</summary>
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid eventContext);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid eventContext);
            [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid eventContext);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid eventContext);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
            [PreserveSig] int GetVolumeStepInfo(out uint step, out uint stepCount);
            [PreserveSig] int VolumeStepUp(ref Guid eventContext);
            [PreserveSig] int VolumeStepDown(ref Guid eventContext);
            [PreserveSig] int QueryHardwareSupport(out uint mask);
            [PreserveSig] int GetVolumeRange(out float minDb, out float maxDb, out float incrementDb);
        }

        /// <summary>장치의 오디오 세션 관리자 — GetSessionEnumerator만 쓴다(앱별 볼륨·프로세스 세션 진단).</summary>
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(ref Guid sessionGuid, uint streamFlags, [MarshalAs(UnmanagedType.IUnknown)] out object session);
            [PreserveSig] int GetSimpleAudioVolume(ref Guid sessionGuid, uint streamFlags, [MarshalAs(UnmanagedType.IUnknown)] out object volume);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
            [PreserveSig] int RegisterSessionNotification(IntPtr notify);
            [PreserveSig] int UnregisterSessionNotification(IntPtr notify);
            [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr notify);
            [PreserveSig] int UnregisterDuckNotification(IntPtr notify);
        }

        /// <summary>장치 위 세션 목록. GetSession 결과는 IAudioSessionControl2/ISimpleAudioVolume으로 캐스트(=QueryInterface)해 쓴다.</summary>
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
        }

        /// <summary>세션 제어(2판) — 세션의 pid(GetProcessId)·상태(GetState)를 읽는다. 부모 IAudioSessionControl의 메서드가 앞에 온다.</summary>
        [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            // IAudioSessionControl
            [PreserveSig] int GetState(out int state);
            [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid eventContext);
            [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
            [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid eventContext);
            [PreserveSig] int GetGroupingParam(out Guid groupingParam);
            [PreserveSig] int SetGroupingParam(ref Guid groupingParam, ref Guid eventContext);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr notify);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notify);
            // IAudioSessionControl2
            [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetProcessId(out int pid);
            [PreserveSig] int IsSystemSoundsSession();
            [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
        }

        /// <summary>세션(앱) 볼륨·음소거 — 볼륨 믹서의 앱별 슬라이더에 해당.</summary>
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float level, ref Guid eventContext);
            [PreserveSig] int GetMasterVolume(out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid eventContext);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        // ── 공개 API ─────────────────────────────────────────────────────
        /// <summary>
        /// 이 프로세스에 앱별 출력 장치 지정이 걸려 있는지 — SoundOutputApplier가 적용·확인할 때마다 갱신한다.
        /// 지정이 걸리면 GetDefaultAudioEndpoint가 **지정된 장치**를 기본으로 돌려주므로(스펙 §7 결과) IsDefault·역할별 기본 장치 스냅샷은
        /// 시스템 기본이 아니라 캐릭터 출력 장치를 가리킨다. 자비스 출력 장치 도구는 이 값을 보고 판단을 바꾼다.
        /// (Jarvis asmdef는 Assembly-CSharp을 참조할 수 없어 값을 여기 둔다. 쓰기는 메인 스레드(SoundOutputApplier), 읽기는 자비스 도구 스레드 — bool 하나라 동기화 없이 둔다.)
        /// </summary>
        public static bool ProcessRenderRouted { get; set; }

        /// <summary>재생 장치 한 줄 — 엔드포인트 id(설정 저장값)·친숙 이름(표시용)·eConsole 기본 장치 여부.</summary>
        public sealed class RenderDevice { public string Id; public string Name; public bool IsDefault; }

        /// <summary>활성 재생 장치 목록(친숙한 이름) — 기본 장치는 IsDefault. 이름을 못 읽은 장치는 id 꼬리로 대신한다.</summary>
        public static System.Collections.Generic.List<RenderDevice> ListRenderDevices()
        {
            var result = new System.Collections.Generic.List<RenderDevice>();
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            object collObj = null; IMMDevice def = null;
            try
            {
                string defaultId = null;
                if (enumerator.GetDefaultAudioEndpoint(EDataFlowRender, ERoleConsole, out def) == 0 && def != null && def.GetId(out var did) == 0) defaultId = did;
                Check(enumerator.EnumAudioEndpoints(EDataFlowRender, DEVICE_STATE_ACTIVE, out collObj), "EnumAudioEndpoints");
                var coll = (IMMDeviceCollection)collObj;
                Check(coll.GetCount(out uint count), "GetCount");
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        if (coll.Item(i, out dev) != 0 || dev == null) continue;
                        if (dev.GetId(out var id) != 0 || string.IsNullOrEmpty(id)) continue;
                        // 이름 폴백은 사운드 탭 출력 장치 드롭다운에 보인다(저장값은 Id라 번역해도 선택이 유지된다)
                        var name = FriendlyName(dev) ?? Loc.F("장치 {0}", id.Substring(Math.Max(0, id.Length - 8)));
                        result.Add(new RenderDevice { Id = id, Name = name, IsDefault = defaultId != null && string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase) });
                    }
                    finally { Release(dev); }
                }
            }
            finally { Release(collObj); Release(def); Release(enumerator); }
            return result;
        }

        /// <summary>역할별(eConsole, eMultimedia, eCommunications) 기본 재생 장치 id — 없으면 null. 되돌리기용 스냅샷.</summary>
        public static string[] DefaultRenderDeviceIds()
        {
            var ids = new string[3];
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try
            {
                for (int role = 0; role <= 2; role++)
                {
                    IMMDevice dev = null;
                    try { if (enumerator.GetDefaultAudioEndpoint(EDataFlowRender, role, out dev) == 0 && dev != null && dev.GetId(out var id) == 0) ids[role] = id; }
                    catch { ids[role] = null; }
                    finally { Release(dev); }
                }
            }
            finally { Release(enumerator); }
            return ids;
        }

        /// <summary>기본 재생 장치를 바꾼다(콘솔·멀티미디어·통신 세 역할 모두 같은 장치). 비공개 IPolicyConfig — 실패하면 COMException.</summary>
        public static void SetDefaultRenderDevice(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("device id");
            SetDefaultRenderDeviceRoles(new[] { id, id, id });
        }

        /// <summary>역할별로 다른 장치를 되돌린다(통신은 헤드셋, 콘솔은 스피커였던 구성 보존). null 역할은 건너뛴다.</summary>
        public static void SetDefaultRenderDeviceRoles(string[] idsByRole)
        {
            if (idsByRole == null) return;
            object pcObj = new PolicyConfigClientComObject();
            try
            {
                var pc = (IPolicyConfig)pcObj;
                for (int role = 0; role < 3 && role < idsByRole.Length; role++)
                    if (!string.IsNullOrEmpty(idsByRole[role]))
                        Check(pc.SetDefaultEndpoint(idsByRole[role], role), "SetDefaultEndpoint(" + role + ")");
            }
            finally { Release(pcObj); }
        }

        /// <summary>장치 속성 저장소의 PKEY_Device_FriendlyName. 못 읽으면 null(호출자가 id 꼬리로 대신한다).</summary>
        static string FriendlyName(IMMDevice dev)
        {
            object storeObj = null;
            try
            {
                if (dev.OpenPropertyStore(0 /* STGM_READ */, out storeObj) != 0 || storeObj == null) return null;
                var store = (IPropertyStore)storeObj;
                var key = new PROPERTYKEY { fmtid = DevicePropertiesFmtid, pid = PidDeviceFriendlyName };
                if (store.GetValue(ref key, out var pv) != 0) return null;
                try { return pv.vt == VT_LPWSTR && pv.p != IntPtr.Zero ? Marshal.PtrToStringUni(pv.p) : null; }
                finally { PropVariantClear(ref pv); }
            }
            catch { return null; }
            finally { Release(storeObj); }
        }

        /// <summary>기본 재생 장치의 마스터 볼륨(0~100).</summary>
        public static int GetMasterVolume()
        {
            var vol = EndpointVolume(out var device);
            try
            {
                Check(vol.GetMasterVolumeLevelScalar(out float level), "GetMasterVolumeLevelScalar");
                return (int)Math.Round(Clamp01(level) * 100f);
            }
            finally { Release(vol); Release(device); }
        }

        /// <summary>기본 재생 장치의 음소거 상태.</summary>
        public static bool GetMute()
        {
            var vol = EndpointVolume(out var device);
            try { Check(vol.GetMute(out bool mute), "GetMute"); return mute; }
            finally { Release(vol); Release(device); }
        }

        /// <summary>기본 재생 장치의 마스터 볼륨 설정(0~100, 범위 밖은 잘라냄). 실패하면 COMException.</summary>
        public static void SetMasterVolume(int level)
        {
            var vol = EndpointVolume(out var device);
            try { var ctx = Guid.Empty; Check(vol.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(100, level)) / 100f, ref ctx), "SetMasterVolumeLevelScalar"); }
            finally { Release(vol); Release(device); }
        }

        /// <summary>기본 재생 장치 음소거 켜기/끄기. 실패하면 COMException.</summary>
        public static void SetMute(bool on)
        {
            var vol = EndpointVolume(out var device);
            try { var ctx = Guid.Empty; Check(vol.SetMute(on, ref ctx), "SetMute"); }
            finally { Release(vol); Release(device); }
        }

        /// <summary>
        /// 기본 녹음 장치(마이크)의 음소거 상태 — 기본 장치(eConsole)와 기본 통신 장치(eCommunications)가 서로 다르면 둘 다 음소거일 때만 true
        /// (회의 앱은 통신 장치를 쓴다). 녹음 장치가 없거나 읽지 못하면 COMException.
        /// </summary>
        public static bool GetCaptureMute()
        {
            bool any = false, all = true;
            ForEachDefaultCapture(vol => { Check(vol.GetMute(out bool mute), "GetMute(capture)"); any = true; all &= mute; });
            return any && all;
        }

        /// <summary>기본 녹음 장치(마이크) 음소거 켜기/끄기 — 기본 장치와 기본 통신 장치 둘 다. 녹음 장치가 없거나 실패하면 COMException.</summary>
        public static void SetCaptureMute(bool on)
        {
            ForEachDefaultCapture(vol => { var ctx = Guid.Empty; Check(vol.SetMute(on, ref ctx), "SetMute(capture)"); });
        }

        /// <summary>
        /// 기본 녹음 장치의 IAudioEndpointVolume마다 act를 부른다 — eConsole 기본 장치는 반드시(없으면 COMException), eCommunications 기본 장치는
        /// 있고 앞의 것과 다른 장치일 때만. RCW는 여기서 놓아준다.
        /// </summary>
        static void ForEachDefaultCapture(Action<IAudioEndpointVolume> act)
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try
            {
                string firstId = null;
                foreach (int role in new[] { ERoleConsole, ERoleCommunications })
                {
                    IMMDevice device = null;
                    object volObj = null;
                    try
                    {
                        int hr = enumerator.GetDefaultAudioEndpoint(EDataFlowCapture, role, out device);
                        if (role == ERoleConsole) Check(hr, "GetDefaultAudioEndpoint(capture)");
                        if (hr != 0 || device == null) continue;
                        if (device.GetId(out var id) == 0)
                        {
                            if (role != ERoleConsole && string.Equals(id, firstId, StringComparison.OrdinalIgnoreCase)) continue;   // 같은 장치 — 이미 했다
                            if (role == ERoleConsole) firstId = id;
                        }
                        var iid = typeof(IAudioEndpointVolume).GUID;
                        Check(device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out volObj), "Activate(IAudioEndpointVolume, capture)");
                        act((IAudioEndpointVolume)volObj);
                    }
                    finally { Release(volObj); Release(device); }
                }
            }
            finally { Release(enumerator); }
        }

        /// <summary>
        /// 프로세스 이름(확장자 없이)이 같은 오디오 세션의 볼륨을 바꾼다. 반환 = 바꾼 세션 수(0이면 해당 앱이 소리를 내고 있지 않은 것).
        /// 활성 재생 장치 **전부**의 세션을 본다 — 기본 장치만 보면 앱별 출력 장치로 다른 장치에 나가는 앱을 놓치고,
        /// 우리 프로세스에 지정이 걸리면 "기본 장치"부터 캐릭터 출력 장치로 가상화된다(ProcessRenderRouted).
        /// </summary>
        public static int SetAppVolume(string processName, int level, Func<int, string> pidToName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return 0;
            float scalar = Math.Max(0, Math.Min(100, level)) / 100f;
            int hits = 0;

            var devices = ListRenderDevices();   // 열거 자체가 실패하면 예외 — 호출부가 audio_failed로 알린다
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            int enumeratedDevices = 0;   // Activate(IAudioSessionManager2)+GetSessionEnumerator까지 성공한 장치 수
            try
            {
                foreach (var dev in devices)
                {
                    object mgrObj = null; IMMDevice device = null; IAudioSessionEnumerator sessions = null;
                    try
                    {
                        if (enumerator.GetDevice(dev.Id, out device) != 0 || device == null) continue;
                        var iid = typeof(IAudioSessionManager2).GUID;
                        if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) continue;
                        if (((IAudioSessionManager2)mgrObj).GetSessionEnumerator(out sessions) != 0 || sessions == null) continue;
                        if (sessions.GetCount(out int count) != 0) continue;
                        enumeratedDevices++;

                        for (int i = 0; i < count; i++)
                        {
                            object sessionObj = null;
                            try
                            {
                                if (sessions.GetSession(i, out sessionObj) != 0 || sessionObj == null) continue;
                                var ctl = sessionObj as IAudioSessionControl2;
                                if (ctl == null || ctl.GetProcessId(out int pid) != 0 || pid <= 0) continue;
                                string name;
                                try { name = pidToName?.Invoke(pid); } catch { name = null; }
                                if (string.IsNullOrEmpty(name) || !string.Equals(name, processName, StringComparison.OrdinalIgnoreCase)) continue;
                                var sav = sessionObj as ISimpleAudioVolume;   // 캐스트가 곧 QueryInterface
                                if (sav == null) continue;
                                var ctx = Guid.Empty;
                                if (sav.SetMasterVolume(scalar, ref ctx) == 0) hits++;
                            }
                            catch { /* 세션 하나가 사라졌을 뿐 — 나머지는 계속 */ }
                            finally { Release(sessionObj); }
                        }
                    }
                    catch { /* 장치 하나 실패가 나머지 장치를 막지 않게 */ }
                    finally { Release(sessions); Release(mgrObj); Release(device); }
                }
                // 장치가 하나라도 있었는데 세션 열거가 전부 실패했으면(예: 오디오 서비스 문제) 기존 판정을 되살린다 —
                // 그래야 호출부(SystemTools)가 "0곡 재생 중"이 아니라 audio_failed로 정확히 알린다(리뷰 반영, 2026-09-14).
                // 장치별 회복력(부분 실패는 계속 진행)은 그대로 유지한다.
                if (devices.Count > 0 && enumeratedDevices == 0)
                    Check(unchecked((int)0x80004005), "SetAppVolume(모든 장치의 세션 열거 실패)");   // E_FAIL
            }
            finally { Release(enumerator); }
            return hits;
        }

        /// <summary>ListProcessSessions 항목 — 세션이 올라간 장치와 세션 상태.</summary>
        public sealed class ProcessSession
        {
            /// <summary>세션이 열린 재생 장치의 엔드포인트 id.</summary>
            public string DeviceId;
            /// <summary>그 장치의 친숙 이름(ListRenderDevices와 같은 값).</summary>
            public string DeviceName;
            /// <summary>AudioSessionState — 0 Inactive, 1 Active, 2 Expired; -1 = GetState 실패.</summary>
            public int State;
            /// <summary>지금 소리가 나가는 세션인가(State == Active).</summary>
            public bool Active => State == 1;
        }

        /// <summary>
        /// pid의 오디오 세션이 올라간 재생 장치 목록 — 앱별 출력 장치가 실제로 적용됐는지 확인하는 진단용
        /// (스펙 2026-09-14 sound-settings §7). Unity는 오디오 스트림을 늘 열어 두므로 활성 세션 = 지금 소리가 나가는 장치.
        /// </summary>
        public static System.Collections.Generic.List<ProcessSession> ListProcessSessions(int pid)
        {
            var result = new System.Collections.Generic.List<ProcessSession>();
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try
            {
                foreach (var dev in ListRenderDevices())
                {
                    object mgrObj = null; IMMDevice device = null; IAudioSessionEnumerator sessions = null;
                    try
                    {
                        if (enumerator.GetDevice(dev.Id, out device) != 0 || device == null) continue;
                        var iid = typeof(IAudioSessionManager2).GUID;
                        if (device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out mgrObj) != 0 || mgrObj == null) continue;
                        if (((IAudioSessionManager2)mgrObj).GetSessionEnumerator(out sessions) != 0 || sessions == null) continue;
                        if (sessions.GetCount(out int count) != 0) continue;
                        for (int i = 0; i < count; i++)
                        {
                            object sessionObj = null;
                            try
                            {
                                if (sessions.GetSession(i, out sessionObj) != 0 || sessionObj == null) continue;
                                var ctl = sessionObj as IAudioSessionControl2;
                                if (ctl == null || ctl.GetProcessId(out int sessionPid) != 0 || sessionPid != pid) continue;
                                int state = ctl.GetState(out int st) == 0 ? st : -1;
                                result.Add(new ProcessSession { DeviceId = dev.Id, DeviceName = dev.Name, State = state });
                            }
                            catch { /* 세션 하나가 사라졌을 뿐 */ }
                            finally { Release(sessionObj); }
                        }
                    }
                    catch { /* 장치 하나 실패가 목록 전체를 막지 않게 */ }
                    finally { Release(sessions); Release(mgrObj); Release(device); }
                }
            }
            finally { Release(enumerator); }
            return result;
        }

        // ── 내부 ─────────────────────────────────────────────────────────
        /// <summary>eConsole 기본 재생 장치. 실패하면 COMException. 반환 RCW는 호출자가 Release한다.</summary>
        static IMMDevice DefaultRenderDevice()
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try
            {
                Check(enumerator.GetDefaultAudioEndpoint(EDataFlowRender, ERoleConsole, out var device), "GetDefaultAudioEndpoint");
                return device;
            }
            finally { Release(enumerator); }
        }

        /// <summary>기본 재생 장치의 IAudioEndpointVolume과 그 장치. 둘 다 호출자가 Release한다(실패 시 device는 null).</summary>
        static IAudioEndpointVolume EndpointVolume(out IMMDevice device)
        {
            device = DefaultRenderDevice();
            try
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                Check(device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out object obj), "Activate(IAudioEndpointVolume)");
                return (IAudioEndpointVolume)obj;
            }
            catch
            {
                // 여기서 던지면 호출부의 try/finally(Release(device))가 아예 시작되지 않아 RCW가 샌다 — 직접 놓아준다.
                Release(device);
                device = null;
                throw;
            }
        }

        /// <summary>0~1로 자른다(드라이버가 범위 밖 스칼라를 줄 때 대비).</summary>
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>HRESULT가 S_OK가 아니면 어느 호출인지 담아 COMException을 던진다.</summary>
        static void Check(int hr, string what)
        {
            if (hr != 0) throw new COMException($"CoreAudio.{what} failed (0x{hr:X8})", hr);
        }

        /// <summary>COM RCW 즉시 해제(null·비COM 객체는 무시). 인터롭 객체를 GC에 맡기면 오디오 서비스 핸들이 오래 남는다.</summary>
        static void Release(object o)
        {
            if (o != null && Marshal.IsComObject(o)) { try { Marshal.ReleaseComObject(o); } catch { } }
        }
    }
}
