using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>단축키 문자열("ctrl+shift+s") → VK 코드 배열 파싱 + 위험 조합 판정. InputTools.send_hotkey/press_key가 사용.</summary>
    public static class HotkeyParser
    {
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

        /// <summary>닫기/잠금/실행창 등 마스코트가 직접 보내면 안 되는 조합. 표기 순서는 사람이 읽기 좋은 쪽으로 두고, 비교는 Canonical(정렬)로 한다.</summary>
        static readonly string[] DangerousCombos =
        {
            "alt+f4", "ctrl+alt+delete", "ctrl+alt+del", "win+l", "win+x", "win+r",
        };

        /// <summary>모델이 "l+win"·"delete+ctrl+alt"처럼 순서를 바꿔 보내도 같은 조합으로 판정되게 — 토큰 정렬 후 비교한다.</summary>
        static readonly HashSet<string> Dangerous = new HashSet<string>(DangerousCombos.Select(Canonical));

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

        /// <summary>소문자·공백 제거 + 토큰 정렬 — 조합을 순서와 무관한 하나의 문자열로 만든다.</summary>
        static string Canonical(string combo)
            => string.Join("+", combo.Split('+').Select(s => s.Trim().ToLowerInvariant()).OrderBy(t => t, StringComparer.Ordinal));

        public static bool IsDangerous(string combo)
            => !string.IsNullOrWhiteSpace(combo) && Dangerous.Contains(Canonical(combo));
    }
}
