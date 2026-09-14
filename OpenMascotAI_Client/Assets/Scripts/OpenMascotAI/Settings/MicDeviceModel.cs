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
