// ──────────────────────────────────────────────────────────────────────────────
// Settings/MicDeviceModel.cs
// 마이크 장치 저장값 → 실제 장치 이름 해석과 드롭다운 옵션 생성(원문·표시 라벨) — 순수 규칙.
// AudioBridge/MicrophoneRecord·UtteranceSampler(장치 선택)·VoiceSettings(기본값)가 쓴다.
// EN: Pure rules for the microphone picker — resolving the saved label to a device name (null = system
//     default, missing flag) and building dropdown options. Shared by MicrophoneRecord and UtteranceSampler.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 마이크 장치 선택 규칙(스펙 2026-09-14 sound-settings §4-7) — 메인 마이크(MicrophoneRecord)와
    /// 화자 등록 샘플러(UtteranceSampler)가 같은 판정을 쓴다. 저장값은 드롭다운 라벨(장치 이름) 문자열이고,
    /// ""·"default"(기본값)·기본 라벨은 시스템 기본 장치(null)다. 목록에 없으면 시스템 기본 + missing.
    /// </summary>
    public static class MicDeviceModel
    {
        /// <summary>설정 기본값 "default" — VoiceSettings.micDevice 초기값.</summary>
        public const string DefaultSetting = "default";

        /// <summary>저장값 → Microphone.Start에 줄 장치 이름. ""·"default"·기본 라벨은 null(시스템 기본).
        /// 목록에 없으면 null + missing=true.</summary>
        public static string Resolve(string saved, string defaultLabel, IEnumerable<string> available, out bool missing)
        {
            missing = false;
            if (string.IsNullOrEmpty(saved) || saved == DefaultSetting || saved == defaultLabel) return null;
            if (available != null)
                foreach (var d in available)
                    if (d == saved) return saved;
            missing = true;
            return null;
        }

        /// <summary>
        /// 화면에 보일 옵션 — 0번(시스템 기본) 자리의 기본 라벨 원문만 번역 라벨(defaultDisplay)로 바꾼다(C16). 원문 목록(raw)은 저장·매칭 키라
        /// 그대로 두고 드롭다운 원문 등록부(DropdownRawOptions)에 넘긴다 — 씬에 직렬화된 "Default microphone"이 저장값이어도 화면은 번역된다.
        /// defaultDisplay가 비면 원문 라벨 그대로. raw가 null이면 빈 목록.
        /// </summary>
        public static List<string> DisplayOptions(IReadOnlyList<string> raw, string defaultLabel, string defaultDisplay)
        {
            var display = new List<string>();
            if (raw == null) return display;
            for (int i = 0; i < raw.Count; i++)
                display.Add(i == 0 && raw[i] == defaultLabel && !string.IsNullOrEmpty(defaultDisplay) ? defaultDisplay : raw[i]);
            return display;
        }

        /// <summary>[기본 라벨, 장치 이름…] — 빈 이름은 뺀다.</summary>
        public static List<string> BuildOptions(string defaultLabel, IEnumerable<string> devices)
        {
            var options = new List<string> { defaultLabel };
            if (devices != null)
                foreach (var d in devices)
                    if (!string.IsNullOrEmpty(d)) options.Add(d);
            return options;
        }
    }
}
