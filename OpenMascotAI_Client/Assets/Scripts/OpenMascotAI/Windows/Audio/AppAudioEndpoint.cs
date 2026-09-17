// ──────────────────────────────────────────────────────────────────────────────
// Windows/Audio/AppAudioEndpoint.cs
// 이 프로세스의 앱별 기본 재생 장치를 비공개 WinRT AudioPolicyConfig의 vtable을 직접 불러 읽고/쓴다(볼륨 믹서의 "출력 장치").
// SoundOutputApplier(ApplyDevice·AdoptPersistedRouteOnce)와 SoundTabController가 부른다. 장치 id 변환은 OutputDeviceModel.
// EN: Per-process default render endpoint get/set through the undocumented AudioPolicyConfig WinRT factory,
//     calling vtable slots directly (no RCW, IL2CPP-safe). Used by SoundOutputApplier and the Sound tab.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Windows.Audio
{
    /// <summary>
    /// 이 프로세스의 앱별 기본 재생 장치(Windows 설정 > 소리 > 볼륨 믹서의 앱별 "출력 장치") —
    /// 비공개 WinRT 팩토리 Windows.Media.Internal.AudioPolicyConfig(스펙 2026-09-14 sound-settings §4-3).
    /// Unity에는 출력 장치 API가 없어, OS가 우리 프로세스의 스트림을 고른 장치로 보내게 한다(EarTrumpet과 같은 방식).
    ///
    /// · IID `ab3d4648-…`는 Windows 11(22000+) 계열에서 쓰는 변형이다(EarTrumpet 21H2 변형). Windows 10(19041~19045)은
    ///   옛 IID일 가능성이 높아 "지원 안 됨"으로 실패할 수 있다 — 이 PC에서 검증할 수 없는 옛 vtable은 부르지 않는다.
    /// · RCW 대신 vtable 슬롯을 직접 부른다(IInspectable 마샬링을 IL2CPP에 기대지 않는다). 슬롯 순서가 곧 ABI —
    ///   IUnknown 3 + IInspectable 3 + 쓰지 않는 메서드 19개 뒤에 SetPersistedDefaultAudioEndpoint(25)·Get…(26).
    /// · 지정은 Windows에 exe 경로 기준으로 영속된다 — 시스템 기본은 빈 HSTRING으로 지운다.
    /// </summary>
    public static class AppAudioEndpoint
    {
        const string ClassId = "Windows.Media.Internal.AudioPolicyConfig";   // RoGetActivationFactory에 줄 activatable class id
        static readonly Guid FactoryIid = new Guid("ab3d4648-e242-459f-b02f-541c70306324");   // Windows 11 계열 IAudioPolicyConfigFactory 변형
        const int ERender = 0, ERoleConsole = 0, ERoleMultimedia = 1;   // EDataFlow / ERole 열거값(mmdeviceapi.h)
        const int SlotRelease = 2, SlotSetPersisted = 25, SlotGetPersisted = 26;   // vtable 슬롯 번호(클래스 주석의 ABI 순서)
        const int ENoInterface = unchecked((int)0x80004002);    // E_NOINTERFACE — 이 IID를 모르는 Windows
        const int RegDbEClassNotReg = unchecked((int)0x80040154);   // REGDB_E_CLASSNOTREG — 클래스 자체가 없는 Windows

        /// <summary>"이 Windows 빌드는 지원 안 함" 오류 문구의 접미사 — SoundOutputApplier가 이 부분 문자열로 미지원/일시 실패를 가른다.
        /// 상수 하나를 양쪽이 같이 봐서 "지원하지 않습니다" 리터럴이 두 파일에 따로 박히지 않게 한다(코드 리뷰 2026-09-14).</summary>
        public const string UnsupportedSuffix = " — 이 Windows 빌드는 앱별 출력 장치를 지원하지 않습니다";   // loc-ignore 미지원 판정용 부분 문자열(로그 전용, 화면은 SoundOutputApplier 문구)

        static IntPtr s_mtaCookie;        // CoIncrementMTAUsage 쿠키 — 프로세스 수명 동안 일부러 놓지 않는다
        static bool s_mtaFailLogged;      // MTA 확보 실패 로그를 한 번만 남기기 위한 플래그

        /// <summary>IUnknown::Release(슬롯 2) 시그니처.</summary>
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        /// <summary>SetPersistedDefaultAudioEndpoint(슬롯 25): (pid, EDataFlow, ERole, HSTRING deviceId) → HRESULT.</summary>
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int SetPersistedFn(IntPtr self, uint processId, int flow, int role, IntPtr deviceId);
        /// <summary>GetPersistedDefaultAudioEndpoint(슬롯 26): (pid, EDataFlow, ERole) → HSTRING deviceId(호출자가 지운다).</summary>
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetPersistedFn(IntPtr self, uint processId, int flow, int role, out IntPtr deviceId);

        /// <summary>WinRT 활성화 팩토리를 IID로 얻는다(combase).</summary>
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);
        /// <summary>.NET 문자열 → HSTRING(반드시 WindowsDeleteString으로 해제).</summary>
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, uint length, out IntPtr hstring);
        /// <summary>HSTRING 해제.</summary>
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        /// <summary>HSTRING의 UTF-16 버퍼 포인터와 길이 — 복사 없이 읽는다.</summary>
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);
        /// <summary>현재 프로세스 id — 앱별 지정은 pid 단위로 묻는다.</summary>
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        /// <summary>암시적 MTA 사용 카운트를 올린다 — 스레드 아파트를 바꾸지 않고 COM 호출을 가능하게.</summary>
        [DllImport("ole32.dll")] static extern int CoIncrementMTAUsage(out IntPtr cookie);

        /// <summary>현재 프로세스 id — 사운드 탭이 CoreAudio.ListProcessSessions(우리 세션 찾기)에 넘긴다.</summary>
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
                    if (hrStr < 0) { error = Hr("WindowsCreateString", hrStr); return false; }
                }
                var set = Slot<SetPersistedFn>(factory, SlotSetPersisted);
                uint pid = GetCurrentProcessId();
                foreach (int role in new[] { ERoleMultimedia, ERoleConsole })
                {
                    int hr = set(factory, pid, ERender, role, hDevice);
                    if (hr < 0) { error = Hr($"SetPersistedDefaultAudioEndpoint(role {role})", hr); return false; }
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

        /// <summary>
        /// 현재 지정된 재생 장치 id — 멀티미디어·콘솔 두 역할을 각각 읽는다(Set이 한 역할만 성공한 부분 지정을 알아채려고).
        /// 지정 없음 = "". 실패하면 두 값 모두 "".
        /// </summary>
        public static bool TryGetForCurrentProcess(out string multimedia, out string console, out string error)
        {
            multimedia = ""; console = "";
            IntPtr factory = IntPtr.Zero;
            try
            {
                if (!TryGetFactory(out factory, out error)) return false;
                var get = Slot<GetPersistedFn>(factory, SlotGetPersisted);
                uint pid = GetCurrentProcessId();
                if (!TryGetRole(get, factory, pid, ERoleMultimedia, out string mm, out error)) return false;
                if (!TryGetRole(get, factory, pid, ERoleConsole, out string con, out error)) return false;
                multimedia = mm; console = con;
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
                ReleaseCom(factory);
            }
        }

        /// <summary>한 역할의 지정 장치 id. 돌려받은 HSTRING은 역할마다 바로 지운다.</summary>
        static bool TryGetRole(GetPersistedFn get, IntPtr factory, uint pid, int role, out string deviceId, out string error)
        {
            deviceId = "";
            IntPtr hDevice = IntPtr.Zero;
            try
            {
                int hr = get(factory, pid, ERender, role, out hDevice);
                if (hr < 0) { error = Hr($"GetPersistedDefaultAudioEndpoint(role {role})", hr); return false; }
                if (hDevice != IntPtr.Zero)
                {
                    IntPtr raw = WindowsGetStringRawBuffer(hDevice, out uint length);
                    deviceId = OutputDeviceModel.FromEndpointPath(raw == IntPtr.Zero ? "" : Marshal.PtrToStringUni(raw, (int)length));
                }
                error = null;
                return true;
            }
            finally
            {
                if (hDevice != IntPtr.Zero) WindowsDeleteString(hDevice);
            }
        }

        /// <summary>AudioPolicyConfig 팩토리 포인터를 얻는다(호출자가 ReleaseCom). 미지원 Windows면 error에 UnsupportedSuffix를 붙여 실패.</summary>
        static bool TryGetFactory(out IntPtr factory, out string error)
        {
            factory = IntPtr.Zero;
            IntPtr hClass = IntPtr.Zero;
            try
            {
                // 스레드 아파트를 바꾸지 않고 암시적 MTA만 보장 — 코드 리뷰 2026-09-14.
                // 쿠키는 일부러 CoDecrementMTAUsage로 놓지 않는다 — 프로세스 수명 동안 MTA를 유지하는 게 목적이다.
                if (s_mtaCookie == IntPtr.Zero)
                {
                    try
                    {
                        int hrMta = CoIncrementMTAUsage(out s_mtaCookie);
                        if (hrMta < 0 && !s_mtaFailLogged)
                        {
                            s_mtaFailLogged = true;
                            DebugLog.Verbose($"[Sound] CoIncrementMTAUsage 실패 0x{hrMta:X8} — 그대로 팩토리를 시도한다");
                        }
                    }
                    catch { /* 실패해도 계속 시도 */ }
                }
                int hr = WindowsCreateString(ClassId, (uint)ClassId.Length, out hClass);
                if (hr < 0) { error = Hr("WindowsCreateString", hr); return false; }
                var iid = FactoryIid;
                hr = RoGetActivationFactory(hClass, ref iid, out factory);
                if (hr < 0 || factory == IntPtr.Zero)
                {
                    factory = IntPtr.Zero;
                    error = Hr("RoGetActivationFactory", hr);
                    if (hr == ENoInterface || hr == RegDbEClassNotReg)
                        error += UnsupportedSuffix;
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

        /// <summary>COM 객체의 vtable에서 slot번째 함수 포인터를 꺼내 델리게이트로 만든다 — RCW 없이 ABI 순서로 직접 부른다.</summary>
        static T Slot<T>(IntPtr com, int slot) where T : Delegate
        {
            IntPtr vtable = Marshal.ReadIntPtr(com);
            IntPtr fn = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        /// <summary>IUnknown::Release를 vtable로 부른다. null은 무시.</summary>
        static void ReleaseCom(IntPtr com)
        {
            if (com == IntPtr.Zero) return;
            try { Slot<ReleaseFn>(com, SlotRelease)(com); } catch { /* 해제 실패는 누수일 뿐 — 호출자를 막지 않는다 */ }
        }

        /// <summary>오류 문구 "호출명 0xHRESULT".</summary>
        static string Hr(string what, int hr) => $"{what} 0x{hr:X8}";
    }
}
