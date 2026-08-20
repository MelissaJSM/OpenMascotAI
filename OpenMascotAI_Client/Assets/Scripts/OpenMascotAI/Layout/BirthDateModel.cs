using System;

namespace OpenMascotAI.Layout
{
    /// <summary>년·월·일 세 값. 저장 형식은 "yyyy-MM-dd"로 서버 계약과 같다.</summary>
    public readonly struct BirthDate
    {
        public readonly int Year, Month, Day;
        public BirthDate(int year, int month, int day) { Year = year; Month = month; Day = day; }
        public override string ToString() => BirthDateModel.Format(this);
    }

    /// <summary>
    /// 생년월일 값 계산 (순수).
    ///
    /// 왜 달력이 아니라 년·월·일 선택인가: 달력은 '가까운 날짜'를 고르는 도구다. 생년월일은
    /// 수십 년 전이라 달력으로는 '이전 달' 버튼을 수백 번 눌러야 한다. 년·월·일을 각각
    /// 고르면 어느 해든 세 번에 끝난다.
    ///
    /// 윤년과 달 길이 때문에 세 값은 서로 독립이 아니다 — 1월 31일을 고른 뒤 2월로 바꾸면
    /// 31일은 없는 날이 된다. 그런 조합은 Clamp가 그 달의 마지막 날로 끌어내린다.
    /// </summary>
    public static class BirthDateModel
    {
        /// <summary>고를 수 있는 가장 오래된 해까지의 간격(년).</summary>
        public const int YearSpan = 120;

        /// <summary>저장값이 없거나 망가졌을 때 쓰는 값 — 기존 기본값과 같다.</summary>
        public const string DefaultText = "2000-01-01";

        public static int DaysInMonth(int year, int month)
        {
            if (month < 1 || month > 12) return 31;
            switch (month)
            {
                case 2: return IsLeapYear(year) ? 29 : 28;
                case 4: case 6: case 9: case 11: return 30;
                default: return 31;
            }
        }

        /// <summary>그레고리력 윤년 — 4로 나뉘되 100의 배수는 제외, 400의 배수는 다시 포함.</summary>
        public static bool IsLeapYear(int year) =>
            year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

        /// <summary>일자를 해당 월의 범위 안으로 끌어들인다.</summary>
        public static BirthDate Clamp(int year, int month, int day)
        {
            if (month < 1) month = 1;
            else if (month > 12) month = 12;
            int last = DaysInMonth(year, month);
            if (day < 1) day = 1;
            else if (day > last) day = last;
            return new BirthDate(year, month, day);
        }

        public static string Format(BirthDate d) => $"{d.Year:D4}-{d.Month:D2}-{d.Day:D2}";

        /// <summary>
        /// "yyyy-MM-dd" 파싱. 형식이 아니거나 값이 이상하면 기본값을 돌려준다 —
        /// 저장값이 망가졌다고 화면이 비어 있으면 안 된다.
        /// </summary>
        public static BirthDate Parse(string text)
        {
            var fallback = ParseStrict(DefaultText, out var def) ? def : new BirthDate(2000, 1, 1);
            return ParseStrict(text, out var parsed) ? parsed : fallback;
        }

        static bool ParseStrict(string text, out BirthDate result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Trim().Split('-');
            if (parts.Length != 3) return false;
            if (!int.TryParse(parts[0], out int y) ||
                !int.TryParse(parts[1], out int m) ||
                !int.TryParse(parts[2], out int d)) return false;
            if (y < 1 || m < 1 || m > 12 || d < 1 || d > DaysInMonth(y, m)) return false;
            result = new BirthDate(y, m, d);
            return true;
        }

        /// <summary>고를 수 있는 해 목록 — 최근 해가 앞. 대부분 최근 쪽을 고르므로 덜 굴린다.</summary>
        public static int[] YearOptions(int currentYear)
        {
            var years = new int[YearSpan + 1];
            for (int i = 0; i <= YearSpan; i++) years[i] = currentYear - i;
            return years;
        }

        /// <summary>선택값이 목록 밖이면(미래 연도 등) 가장 가까운 자리로 접는다.</summary>
        public static int YearIndex(int[] options, int year)
        {
            if (options == null || options.Length == 0) return 0;
            for (int i = 0; i < options.Length; i++) if (options[i] == year) return i;
            return year > options[0] ? 0 : options.Length - 1;
        }

        // 상자 폭은 여기서 나올 수 있는 **가장 긴** 문구에 맞춰 잡혀 있다(고정폭 글꼴이라
        // 정확히 계산된다 — 24px 기준 숫자 12px, 한글 24px):
        //   "2000년" 72px · "12월" 48px · "31일" 48px
        // 이보다 긴 문구를 넣으면 상자를 넘는다.
        public static string YearLabel(int year) => year + "년";
        public static string MonthLabel(int month) => month + "월";
        public static string DayLabel(int day) => day + "일";

        /// <summary>상자 폭 산정에 쓴 기준 문구 — 실제 문구가 이보다 길면 안 된다.</summary>
        public const string WidestYearLabel = "2000년";
        public const string WidestMonthLabel = "12월";
        public const string WidestDayLabel = "31일";
    }
}
