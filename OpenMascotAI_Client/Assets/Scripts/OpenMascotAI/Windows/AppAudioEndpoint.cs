using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Windows
{
    /// <summary>
    /// 이 프로세스의 앱별 기본 재생 장치(Windows 설정 > 소리 > 볼륨 믹서의 앱별 "출력 장치") —
    /// 비공개 WinRT 팩토리 Windows.Media.Internal.AudioPolicyConfig(스펙 2026-09-14 sound-settings §4-3).
    /// Unity에는 출력 장치 API가 없어, OS가 우리 프로세스의 스트림을 고른 장치로 보내게 한다(EarTrumpet과 같은 방식).
    ///
    /// · IID는 Windows 10 21H2(19044)부터의 것만 쓴다 — 그 이전 빌드는 지원 종료이고, 확인할 수 없는 vtable을
    ///   부르면 엉뚱한 메서드가 불린다. 팩토리를 못 얻으면 "지원 안 됨"으로 실패한다.
    /// · RCW 대신 vtable 슬롯을 직접 부른다(IInspectable 마샬링을 IL2CPP에 기대지 않는다). 슬롯 순서가 곧 ABI —
    ///   IUnknown 3 + IInspectable 3 + 쓰지 않는 메서드 19개 뒤에 SetPersistedDefaultAudioEndpoint(25)·Get…(26).
    /// · 지정은 Windows에 exe 경로 기준으로 영속된다 — 시스템 기본은 빈 HSTRING으로 지운다.
    /// </summary>
    public static class AppAudioEndpoint
    {
        const string ClassId = "Windows.Media.Internal.AudioPolicyConfig";
        static readonly Guid FactoryIid = new Guid("ab3d4648-e242-459f-b02f-541c70306324");
        const int ERender = 0, ERoleConsole = 0, ERoleMultimedia = 1;
        const int SlotRelease = 2, SlotSetPersisted = 25, SlotGetPersisted = 26;
        const int CoENotInitialized = unchecked((int)0x800401F0);
        const int RoInitMultithreaded = 1;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetPersistedFn(IntPtr self, uint processId, int flow, int role, IntPtr deviceId);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetPersistedFn(IntPtr self, uint processId, int flow, int role, out IntPtr deviceId);

        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);
        [DllImport("combase.dll")] static extern int RoInitialize(int initType);
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, uint length, out IntPtr hstring);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

        public static int CurrentProcessId => (int)GetCurrentProcessId();

        /// <summary>이 프로세스의 재생 장치를 지정한다(콘솔·멀티미디어 역할). deviceId ""/null = 지정 해제(시스템 기본).</summary>
        public static bool TrySetForCurrentProcess(string deviceId, out string error)
        {
            IntPtr factory = IntPtr.Zero, hDevice = IntPtr.Zero;
            try
            {
                if (!TryGetFactory(out factory, out error)) return false;
                string path = OutputDeviceModel.ToEndpointPath(deviceId);
                if (path.Length > 0)
                {
                    int hrStr = WindowsCreateString(path, (uint)path.Length, out hDevice);
                    if (hrStr != 0) { error = Hr("WindowsCreateString", hrStr); return false; }
                }
                var set = Slot<SetPersistedFn>(factory, SlotSetPersisted);
                uint pid = GetCurrentProcessId();
                foreach (int role in new[] { ERoleConsole, ERoleMultimedia })
                {
                    int hr = set(factory, pid, ERender, role, hDevice);
                    if (hr != 0) { error = Hr("SetPersistedDefaultAudioEndpoint", hr); return false; }
                }
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
            finally
            {
                if (hDevice != IntPtr.Zero) WindowsDeleteString(hDevice);
                ReleaseCom(factory);
            }
        }

        /// <summary>현재 지정된 재생 장치 id(멀티미디어 역할). 지정 없음 = "".</summary>
        public static bool TryGetForCurrentProcess(out string deviceId, out string error)
        {
            deviceId = "";
            IntPtr factory = IntPtr.Zero, hDevice = IntPtr.Zero;
            try
            {
                if (!TryGetFactory(out factory, out error)) return false;
                var get = Slot<GetPersistedFn>(factory, SlotGetPersisted);
                int hr = get(factory, GetCurrentProcessId(), ERender, ERoleMultimedia, out hDevice);
                if (hr != 0) { error = Hr("GetPersistedDefaultAudioEndpoint", hr); return false; }
                if (hDevice != IntPtr.Zero)
                {
                    IntPtr raw = WindowsGetStringRawBuffer(hDevice, out uint length);
                    deviceId = OutputDeviceModel.FromEndpointPath(raw == IntPtr.Zero ? "" : Marshal.PtrToStringUni(raw, (int)length));
                }
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return false;
            }
            finally
            {
                if (hDevice != IntPtr.Zero) WindowsDeleteString(hDevice);
                ReleaseCom(factory);
            }
        }

        static bool TryGetFactory(out IntPtr factory, out string error)
        {
            factory = IntPtr.Zero;
            IntPtr hClass = IntPtr.Zero;
            try
            {
                int hr = WindowsCreateString(ClassId, (uint)ClassId.Length, out hClass);
                if (hr != 0) { error = Hr("WindowsCreateString", hr); return false; }
                var iid = FactoryIid;
                hr = RoGetActivationFactory(hClass, ref iid, out factory);
                if (hr == CoENotInitialized)
                {
                    RoInitialize(RoInitMultithreaded);   // 이 스레드에 COM이 없을 때만 — 이미 STA면 위 호출이 성공한다
                    hr = RoGetActivationFactory(hClass, ref iid, out factory);
                }
                if (hr != 0 || factory == IntPtr.Zero)
                {
                    factory = IntPtr.Zero;
                    error = Hr("RoGetActivationFactory", hr) + " — 이 Windows 빌드는 앱별 출력 장치를 지원하지 않습니다";
                    return false;
                }
                error = null;
                return true;
            }
            finally
            {
                if (hClass != IntPtr.Zero) WindowsDeleteString(hClass);
            }
        }

        static T Slot<T>(IntPtr com, int slot) where T : class
        {
            IntPtr vtable = Marshal.ReadIntPtr(com);
            IntPtr fn = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        static void ReleaseCom(IntPtr com)
        {
            if (com == IntPtr.Zero) return;
            try { Slot<ReleaseFn>(com, SlotRelease)(com); } catch { /* 해제 실패는 누수일 뿐 — 호출자를 막지 않는다 */ }
        }

        static string Hr(string what, int hr) => $"{what} 0x{hr:X8}";
    }
}
