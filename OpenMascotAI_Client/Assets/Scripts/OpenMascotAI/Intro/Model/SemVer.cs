using System;
using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0).
    /// '-'/'+' 뒤(프리릴리스·빌드 메타)는 무시한다: latest 릴리스는 프리릴리스가 아니므로 쓰이지 않는다.</summary>
    public readonly struct SemVer : IComparable<SemVer>, IEquatable<SemVer>
    {
        public readonly int Major, Minor, Patch;
        public SemVer(int major, int minor, int patch) { Major = major; Minor = minor; Patch = patch; }

        public static bool TryParse(string text, out SemVer v)
        {
            v = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var s = text.Trim();
            if (s[0] == 'v' || s[0] == 'V') s = s.Substring(1);
            int cut = s.IndexOfAny(new[] { '-', '+' });
            if (cut >= 0) s = s.Substring(0, cut);
            if (s.Length == 0) return false;
            var parts = s.Split('.');
            if (parts.Length > 3) return false;
            var n = new int[3];
            for (int i = 0; i < parts.Length; i++)
            {
                // NumberStyles.None: 숫자만(부호·공백 거부)
                if (parts[i].Length == 0 ||
                    !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i]))
                    return false;
            }
            v = new SemVer(n[0], n[1], n[2]);
            return true;
        }

        public int CompareTo(SemVer o)
        {
            int c = Major.CompareTo(o.Major); if (c != 0) return c;
            c = Minor.CompareTo(o.Minor); if (c != 0) return c;
            return Patch.CompareTo(o.Patch);
        }
        public bool Equals(SemVer o) => CompareTo(o) == 0;
        public override bool Equals(object obj) => obj is SemVer o && Equals(o);
        public override int GetHashCode() => ((Major * 397) ^ Minor) * 397 ^ Patch;
        public override string ToString() => $"{Major}.{Minor}.{Patch}";
        public static bool operator >(SemVer a, SemVer b) => a.CompareTo(b) > 0;
        public static bool operator <(SemVer a, SemVer b) => a.CompareTo(b) < 0;
    }
}
