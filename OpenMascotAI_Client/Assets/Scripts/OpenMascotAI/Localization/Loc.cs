using System;
using System.Globalization;

namespace OpenMascotAI.Localization
{
    /// <summary>
    /// UI 문자열 조회(스펙 2026-09-15 ui-i18n §4-1). 한국어 원문이 키 — 영어가 아니거나 표에 없으면 원문을 돌려준다.
    /// 표는 LocBootstrap(Assembly-CSharp)이 Resources에서 읽어 Init에 넘긴다. 추출기(scripts/i18n)가 T·F의
    /// 문자열 리터럴 인자를 키로 모으므로 인자는 리터럴로 쓴다 — 상수로 둘 때는 선언 줄에 <c>// loc-key</c>.
    /// 표가 로드되기 전에 평가되는 static 필드 초기화에서 T를 부르지 않는다(원문으로 굳는다).
    /// </summary>
    public static class Loc
    {
        public const string Korean = "ko";
        public const string English = "en";

        static LocTable s_table = LocTable.Empty;

        public static string Language { get; private set; } = Korean;
        public static bool IsEnglish => Language == English;

        /// <summary>language가 "en"이면 tableJson을 표로 읽는다. 그 외 값은 한국어. 표를 못 읽으면 한국어로 두고 false.</summary>
        public static bool Init(string language, string tableJson)
        {
            if (language == English && LocTable.TryParse(tableJson, out var table, out _))
            {
                Language = English;
                s_table = table;
                return true;
            }
            Language = Korean;
            s_table = LocTable.Empty;
            return language != English;
        }

        /// <summary>테스트 전용 — 한국어·빈 표로 되돌린다.</summary>
        public static void ResetForTests()
        {
            Language = Korean;
            s_table = LocTable.Empty;
        }

        public static string T(string ko, string ctx = "")
        {
            if (!IsEnglish || string.IsNullOrEmpty(ko)) return ko;
            return s_table.TryGet(ko, ctx, out var en) ? en : ko;
        }

        /// <summary>번역된 템플릿에 인자를 넣는다. 번역문의 자리표시자가 깨졌으면 원문 템플릿으로, 그것도 깨졌으면 원문 템플릿 그대로(예외 없음).</summary>
        public static string F(string koFormat, params object[] args)
        {
            string tpl = T(koFormat);
            if (TryFormat(tpl, args, out var s)) return s;
            if (!ReferenceEquals(tpl, koFormat) && TryFormat(koFormat, args, out s)) return s;
            return koFormat;
        }

        public static bool HasHangul(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if (c >= '\uAC00' && c <= '\uD7A3') return true;
            return false;
        }

        static bool TryFormat(string tpl, object[] args, out string result)
        {
            try
            {
                result = string.Format(CultureInfo.InvariantCulture, tpl ?? "", args ?? Array.Empty<object>());
                return true;
            }
            catch (FormatException)
            {
                result = null;
                return false;
            }
        }
    }
}
