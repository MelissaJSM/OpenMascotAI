// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/HotkeyParser.cs
// 단축키 문자열("ctrl+shift+s") → Win32 VK 코드 배열 파서 + 위험 조합(alt+f4·win+l …) 판정. 순수 로직(EditMode 테스트 대상).
// InputTools의 send_hotkey·press_key가 부른다.
// EN: Pure parser from hotkey strings to Win32 virtual-key codes, plus the "dangerous chord" check that
//     send_hotkey uses to refuse close/lock/run shortcuts. Comparison is by sorted VK set so aliases collapse.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>단축키 문자열("ctrl+shift+s") → VK 코드 배열 파싱 + 위험 조합 판정. InputTools.send_hotkey/press_key가 사용.</summary>
    public static class HotkeyParser
    {
        /// <summary>이름 붙은 키 → VK 코드(소문자 키). 문자·숫자·F1~F24는 표가 아니라 Parse가 규칙으로 만든다.</summary>
        static readonly Dictionary<string, byte> Named = new Dictionary<string, byte>
        {
            ["ctrl"] = 0x11, ["control"] = 0x11,
            ["shift"] = 0x10,
            ["alt"] = 0x12,
            ["win"] = 0x5B, ["windows"] = 0x5B, ["cmd"] = 0x5B,
            ["enter"] = 0x0D, ["return"] = 0x0D,
            ["esc"] = 0x1B, ["escape"] = 0x1B,
            ["tab"] = 0x09,
            ["space"] = 0x20,
            ["backspace"] = 0x08,
            ["delete"] = 0x2E, ["del"] = 0x2E,
            ["insert"] = 0x2D,
            ["home"] = 0x24,
            ["end"] = 0x23,
            ["pageup"] = 0x21,
            ["pagedown"] = 0x22,
            ["up"] = 0x26,
            ["down"] = 0x28,
            ["left"] = 0x25,
            ["right"] = 0x27,
            ["printscreen"] = 0x2C,
            ["capslock"] = 0x14,
            ["volumeup"] = 0xAF,
            ["volumedown"] = 0xAE,
            ["mute"] = 0xAD,
            ["playpause"] = 0xB3,
        };

        /// <summary>닫기/잠금/실행창 등 마스코트가 직접 보내면 안 되는 조합. 표기는 사람이 읽기 좋은 쪽으로 두고, 비교는 Canonical(VK 정렬)로 한다.</summary>
        static readonly string[] DangerousCombos =
        {
            "alt+f4", "ctrl+alt+delete", "ctrl+alt+del", "win+l", "win+x", "win+r",
        };

        /// <summary>
        /// 실제로 눌리는 키(VK 코드) 기준의 위험 조합표.
        /// 문자열을 그대로 비교하면 별칭·순서로 새어 나간다 — "windows+r"·"cmd+l"·"control+alt+delete"는
        /// win+r·win+l·ctrl+alt+delete와 똑같은 키를 누르지만 표기가 다르다. Parse 결과를 정렬해 담는다.
        /// </summary>
        static readonly HashSet<string> Dangerous = BuildDangerous();

        /// <summary>DangerousCombos를 Canonical 키 집합으로 — 정적 초기화 시 한 번.</summary>
        static HashSet<string> BuildDangerous()
        {
            var set = new HashSet<string>();
            foreach (var combo in DangerousCombos)
            {
                var key = Canonical(combo);
                if (key != null) set.Add(key);   // 별칭 표기(delete/del)는 같은 키로 접힌다
            }
            return set;
        }

        /// <summary>"ctrl+shift+s" 같은 조합을 VK 코드 배열(누르는 순서)로. 모르는 토큰이 하나라도 있으면 null.</summary>
        public static byte[] Parse(string combo)
        {
            if (string.IsNullOrWhiteSpace(combo)) return null;
            var parts = combo.Split('+');
            var result = new List<byte>();
            foreach (var raw in parts)
            {
                var key = raw.Trim().ToLowerInvariant();
                if (key.Length == 0) return null;
                if (Named.TryGetValue(key, out var vk)) { result.Add(vk); continue; }
                if (key.Length >= 2 && key[0] == 'f' && int.TryParse(key.Substring(1), out var fn) && fn >= 1 && fn <= 24)
                {
                    result.Add((byte)(0x6F + fn));
                    continue;
                }
                if (key.Length == 1)
                {
                    char c = char.ToUpperInvariant(key[0]);
                    if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) { result.Add((byte)c); continue; }
                }
                return null;
            }
            return result.Count == 0 ? null : result.ToArray();
        }

        /// <summary>조합 → "눌리는 키의 집합"(정렬된 VK 코드). 별칭·순서 차이를 여기서 흡수한다. 모르는 키가 섞이면 null.</summary>
        static string Canonical(string combo)
        {
            var vks = Parse(combo);
            if (vks == null) return null;
            var sorted = (byte[])vks.Clone();
            Array.Sort(sorted);
            return string.Join(",", sorted.Select(b => b.ToString("X2")));
        }

        /// <summary>마스코트가 보내면 안 되는 조합인가(별칭·순서 무관). 파싱이 안 되는 문자열은 위험하지 않다고 본다(호출자가 unknown_hotkey로 따로 거른다).</summary>
        public static bool IsDangerous(string combo)
        {
            var key = Canonical(combo);
            return key != null && Dangerous.Contains(key);
        }
    }
}
