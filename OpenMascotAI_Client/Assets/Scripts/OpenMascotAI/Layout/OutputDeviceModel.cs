// ──────────────────────────────────────────────────────────────────────────────
// Layout/OutputDeviceModel.cs
// 사운드 탭 출력 장치 선택의 순수 로직 — 드롭다운 옵션·저장값 해석·앱별 지정(라우팅) 필요 판정·장치 경로 변환.
// SoundTabController(드롭다운)·AudioBridge/SoundOutputApplier(적용)·Windows/Audio/AppAudioEndpoint(경로 변환)가 쓴다.
// EN: Pure model for the output-device picker — dropdown options, saved-id resolution, whether the per-app
//     route must change, and IMMDevice id ↔ endpoint path conversion. Used by SoundTabController,
//     SoundOutputApplier and AppAudioEndpoint.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 사운드 탭 출력 장치 선택 — 순수 로직(스펙 2026-09-14 sound-settings §4-2).
    /// 저장값은 IMMDevice id("" = 시스템 기본)와 저장 시점 이름. 드롭다운 옵션은 [시스템 기본, 장치…]이고,
    /// 저장 장치가 빠져 있으면 "이름 (연결 안 됨)" 옵션을 끝에 붙여 선택을 보여 준다(설정값은 보존).
    /// 목록 기준 장치는 Resolve(빠진 장치 = missing), 앱별 지정을 바꿀지는 NeedsRoute — 빠진 장치도 지정은 저장 id로 유지한다.
    /// </summary>
    public static class OutputDeviceModel
    {
        /// <summary>드롭다운 0번 옵션 — 저장값 "".</summary>
        public const string DefaultLabel = "시스템 기본 장치";   // loc-key
        /// <summary>저장 장치가 목록에 없을 때 라벨 뒤에 붙는 꼬리표.</summary>
        public const string MissingSuffix = " (연결 안 됨)";   // loc-key
        /// <summary>이름이 비어 온 장치의 대체 이름(저장 이름으로도 쓴다).</summary>
        public const string UnknownName = "알 수 없는 장치";   // loc-key

        // 장치 인터페이스 경로 접두 — AudioPolicyConfig는 IMMDevice id 대신 이 형식을 받는다
        const string EndpointPrefix = @"\\?\SWD#MMDEVAPI#";
        const string RenderInterfaceSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";   // KSCATEGORY_AUDIO render 인터페이스

        /// <summary>열거된 출력 장치 1개 — IMMDevice id와 친숙한 이름.</summary>
        public readonly struct Device
        {
            /// <summary>IMMDevice id(대소문자 무시 비교)와 표시 이름.</summary>
            public readonly string Id, Name;

            /// <summary>값 묶음 생성.</summary>
            public Device(string id, string name)
            {
                Id = id; Name = name;
            }
        }

        /// <summary>드롭다운 옵션 — 같은 인덱스의 라벨·id·이름.</summary>
        public sealed class Options
        {
            /// <summary>드롭다운에 보일 라벨(번역·중복 번호 적용).</summary>
            public readonly List<string> Labels = new List<string>();
            /// <summary>같은 인덱스의 IMMDevice id(0번은 "").</summary>
            public readonly List<string> Ids = new List<string>();
            /// <summary>같은 인덱스의 저장용 이름(원문, 번역 안 함).</summary>
            public readonly List<string> Names = new List<string>();

            /// <summary>한 옵션을 세 목록에 같은 인덱스로 추가.</summary>
            internal void Add(string label, string id, string name)
            {
                Labels.Add(label); Ids.Add(id); Names.Add(name);
            }
        }

        /// <summary>옵션을 만든다 — [시스템 기본, 장치…(같은 이름은 " (2)" 번호), 저장 장치가 빠졌으면 "이름 (연결 안 됨)"].
        /// savedId가 ""면 빠짐 옵션은 붙지 않는다. id가 빈 장치는 건너뛴다.</summary>
        public static Options Build(IReadOnlyList<Device> devices, string savedId, string savedName)
        {
            var o = new Options();
            o.Add(Loc.T(DefaultLabel), "", "");
            bool found = string.IsNullOrEmpty(savedId);
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            if (devices != null)
                foreach (var d in devices)
                {
                    if (string.IsNullOrEmpty(d.Id)) continue;
                    string name = string.IsNullOrEmpty(d.Name) ? UnknownName : d.Name;   // 저장 이름은 원문 — 표시 라벨만 번역
                    string shown = string.IsNullOrEmpty(d.Name) ? Loc.T(UnknownName) : d.Name;
                    seen.TryGetValue(name, out int n);
                    seen[name] = ++n;
                    o.Add(n == 1 ? shown : $"{shown} ({n})", d.Id, name);
                    if (SameId(d.Id, savedId)) found = true;
                }
            if (!found)
                o.Add((string.IsNullOrEmpty(savedName) || savedName == UnknownName ? Loc.T(UnknownName) : savedName) + Loc.T(MissingSuffix), savedId, savedName ?? "");
            return o;
        }

        /// <summary>저장 id의 옵션 인덱스. ""·못 찾음·옵션 없음은 0(시스템 기본).</summary>
        public static int IndexOfId(Options options, string savedId)
        {
            if (options == null || string.IsNullOrEmpty(savedId)) return 0;
            for (int i = 1; i < options.Ids.Count; i++)
                if (SameId(options.Ids[i], savedId)) return i;
            return 0;
        }

        /// <summary>실제 적용할 장치 id("" = 시스템 기본). <paramref name="missing"/> = 저장 장치가 목록에 없음.</summary>
        public static string Resolve(IReadOnlyList<Device> devices, string savedId, out bool missing)
        {
            missing = false;
            if (string.IsNullOrEmpty(savedId)) return "";
            if (devices != null)
                foreach (var d in devices)
                    if (SameId(d.Id, savedId)) return d.Id;
            missing = true;
            return "";
        }

        /// <summary>
        /// 앱별 지정을 바꿔야 하는지와 그 대상(스펙 2026-09-14 sound-settings §4-4, 코드 리뷰 반영).
        /// 저장 장치가 목록에 있으면 목록 표기의 id, "" 이면 지정 해제(""), 목록에 없으면(분리·열거 실패) **저장 id 그대로** —
        /// 빠진 장치도 지정을 유지해야 재연결 때 Windows가 그 장치로 되돌리고, 미리보기 뒤 취소도 원래 지정으로 복원된다.
        /// 두 역할(멀티미디어·콘솔) 중 하나라도 대상과 다르면 바꾼다(부분 실패 복구).
        /// </summary>
        public static bool NeedsRoute(IReadOnlyList<Device> devices, string savedId, string currentMultimedia, string currentConsole,
            out string target, out bool missing)
        {
            target = Resolve(devices, savedId, out missing);
            if (missing) target = savedId;
            return !string.Equals(currentMultimedia ?? "", target, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(currentConsole ?? "", target, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 처음 한 번, 저장 장치가 없는데 Windows 볼륨 믹서에 이미 앱별 지정이 걸려 있으면 그걸 가져온다
        /// (SoundOutputApplier.AdoptPersistedRouteOnce, 스펙 2026-09-14 sound-settings §부칙).
        /// savedId가 이미 있으면(사용자가 사운드 탭에서 고른 적이 있음) 건드리지 않는다 — "". 두 역할 중 멀티미디어를 우선한다.
        /// </summary>
        public static string AdoptableRoute(string savedId, string multimedia, string console)
        {
            if (!string.IsNullOrEmpty(savedId)) return "";
            if (!string.IsNullOrEmpty(multimedia)) return multimedia;
            if (!string.IsNullOrEmpty(console)) return console;
            return "";
        }

        /// <summary>IMMDevice id → AudioPolicyConfig가 받는 장치 인터페이스 경로. "" → "".</summary>
        public static string ToEndpointPath(string deviceId)
            => string.IsNullOrEmpty(deviceId) ? "" : EndpointPrefix + deviceId + RenderInterfaceSuffix;

        /// <summary>장치 인터페이스 경로 → IMMDevice id. 접두·접미가 없으면 그대로 돌려준다.</summary>
        public static string FromEndpointPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string s = path.StartsWith(EndpointPrefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(EndpointPrefix.Length) : path;
            int suffix = s.IndexOf("#{", StringComparison.Ordinal);
            return suffix >= 0 ? s.Substring(0, suffix) : s;
        }

        /// <summary>id 비교(대소문자 무시). a가 비면 false.</summary>
        static bool SameId(string a, string b)
            => !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
