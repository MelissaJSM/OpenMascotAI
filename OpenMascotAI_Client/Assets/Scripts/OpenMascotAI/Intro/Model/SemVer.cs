// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/SemVer.cs
// 릴리스 태그·앱 버전의 순수 비교 값형 — UpdateFlowModel(업데이트 판정)·UpdateTabModel(탭 문구)·VersionCompat(서버 호환)이 쓴다.
// EN: Value type for parsing and comparing "v1.2.6"-style tags and versions; used by the update decision,
//     the update tab copy and client/server compatibility checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>릴리스 태그/앱 버전의 순수 비교 — "v1.2.6"·"1.2.6"·"1.2"(누락 자리 0).
    /// '-'/'+' 뒤(프리릴리스·빌드 메타)는 무시한다: latest 릴리스는 프리릴리스가 아니므로 쓰이지 않는다.</summary>
    public readonly struct SemVer : IComparable<SemVer>, IEquatable<SemVer>
    {
        /// <summary>세 자리 버전 숫자(음수 없음).</summary>
        public readonly int Major, Minor, Patch;
        /// <summary>세 자리를 그대로 담는다.</summary>
        public SemVer(int major, int minor, int patch) { Major = major; Minor = minor; Patch = patch; }

        /// <summary>"v1.2.6"·"1.2.6"·"1.2"를 읽는다(앞 v 허용, '-'/'+' 뒤 무시, 누락 자리 0). 빈 값·4자리 이상·숫자 아닌 자리는 false.</summary>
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

        /// <summary>Major → Minor → Patch 순 사전식 비교.</summary>
        public int CompareTo(SemVer o)
        {
            int c = Major.CompareTo(o.Major); if (c != 0) return c;
            c = Minor.CompareTo(o.Minor); if (c != 0) return c;
            return Patch.CompareTo(o.Patch);
        }
        /// <summary>세 자리가 모두 같은가.</summary>
        public bool Equals(SemVer o) => CompareTo(o) == 0;
        /// <summary>SemVer끼리만 같을 수 있다.</summary>
        public override bool Equals(object obj) => obj is SemVer o && Equals(o);
        /// <summary>세 자리 조합 해시.</summary>
        public override int GetHashCode() => ((Major * 397) ^ Minor) * 397 ^ Patch;
        /// <summary>"1.2.6" — 앞 v 없음(표시용 v는 UpdateFlowModel.Display가 붙인다).</summary>
        public override string ToString() => $"{Major}.{Minor}.{Patch}";
        /// <summary>a가 b보다 새 버전인가.</summary>
        public static bool operator >(SemVer a, SemVer b) => a.CompareTo(b) > 0;
        /// <summary>a가 b보다 옛 버전인가.</summary>
        public static bool operator <(SemVer a, SemVer b) => a.CompareTo(b) < 0;
    }
}
