using System.Linq;
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class BirthDateModelTests
    {
        [Test]
        public void DaysInMonth_KnowsMonthLengths()
        {
            Assert.That(BirthDateModel.DaysInMonth(2025, 1), Is.EqualTo(31));
            Assert.That(BirthDateModel.DaysInMonth(2025, 4), Is.EqualTo(30));
            Assert.That(BirthDateModel.DaysInMonth(2025, 12), Is.EqualTo(31));
        }

        [Test]
        public void February_FollowsLeapYearRules()
        {
            Assert.That(BirthDateModel.DaysInMonth(2024, 2), Is.EqualTo(29), "4의 배수는 윤년");
            Assert.That(BirthDateModel.DaysInMonth(2025, 2), Is.EqualTo(28));
            Assert.That(BirthDateModel.DaysInMonth(1900, 2), Is.EqualTo(28), "100의 배수는 예외");
            Assert.That(BirthDateModel.DaysInMonth(2000, 2), Is.EqualTo(29), "400의 배수는 다시 윤년");
        }

        [Test]
        public void Clamp_PullsDayIntoShorterMonth()
        {
            // 1월 31일을 골라 둔 채 2월로 바꾸는, 실제로 자주 일어나는 조작.
            var d = BirthDateModel.Clamp(2025, 2, 31);
            Assert.That(d.Month, Is.EqualTo(2));
            Assert.That(d.Day, Is.EqualTo(28));
        }

        [Test]
        public void Clamp_KeepsFeb29_InLeapYear()
        {
            Assert.That(BirthDateModel.Clamp(2024, 2, 29).Day, Is.EqualTo(29));
        }

        [Test]
        public void Clamp_MovingLeapDay_ToCommonYear_BecomesFeb28()
        {
            // 2024-02-29에서 연도만 2025로 바꾸면 없는 날이 된다.
            Assert.That(BirthDateModel.Clamp(2025, 2, 29).Day, Is.EqualTo(28));
        }

        [Test]
        public void Clamp_BoundsMonthAndDay()
        {
            Assert.That(BirthDateModel.Clamp(2025, 0, 0).Month, Is.EqualTo(1));
            Assert.That(BirthDateModel.Clamp(2025, 0, 0).Day, Is.EqualTo(1));
            Assert.That(BirthDateModel.Clamp(2025, 99, 99).Month, Is.EqualTo(12));
        }

        [Test]
        public void Format_PadsToSavedShape()
        {
            Assert.That(BirthDateModel.Format(new BirthDate(2000, 1, 2)), Is.EqualTo("2000-01-02"));
        }

        [Test]
        public void Parse_RoundTripsFormat()
        {
            var d = BirthDateModel.Parse("1993-07-05");
            Assert.That((d.Year, d.Month, d.Day), Is.EqualTo((1993, 7, 5)));
            Assert.That(BirthDateModel.Format(d), Is.EqualTo("1993-07-05"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Result Data ...")]   // 옛 달력 에셋이 남기던 자리표시자
        [TestCase("1993/07/05")]
        [TestCase("1993-13-01")]        // 13월
        [TestCase("2025-02-30")]        // 없는 날
        [TestCase("abc-de-fg")]
        public void Parse_BadInput_FallsBackToDefault(string bad)
        {
            Assert.That(BirthDateModel.Format(BirthDateModel.Parse(bad)),
                Is.EqualTo(BirthDateModel.DefaultText));
        }

        [Test]
        public void YearOptions_StartAtCurrentYear_AndGoBack()
        {
            var years = BirthDateModel.YearOptions(2026);
            Assert.That(years.First(), Is.EqualTo(2026), "최근 해가 앞 — 대부분 최근 쪽을 고른다");
            Assert.That(years.Last(), Is.EqualTo(2026 - BirthDateModel.YearSpan));
            Assert.That(years.Length, Is.EqualTo(BirthDateModel.YearSpan + 1));
            Assert.That(years.Distinct().Count(), Is.EqualTo(years.Length), "중복 없음");
        }

        [Test]
        public void YearIndex_FindsSelection()
        {
            var years = BirthDateModel.YearOptions(2026);
            Assert.That(years[BirthDateModel.YearIndex(years, 1993)], Is.EqualTo(1993));
        }

        [Test]
        public void YearIndex_OutOfRange_FoldsToNearestEnd()
        {
            var years = BirthDateModel.YearOptions(2026);
            Assert.That(BirthDateModel.YearIndex(years, 3000), Is.EqualTo(0), "미래 연도는 가장 최근으로");
            Assert.That(BirthDateModel.YearIndex(years, 1500), Is.EqualTo(years.Length - 1));
        }

        [Test]
        public void Labels_CarryUnits()
        {
            Assert.That(BirthDateModel.YearLabel(1993), Is.EqualTo("1993년"));
            Assert.That(BirthDateModel.MonthLabel(7), Is.EqualTo("7월"));
            Assert.That(BirthDateModel.DayLabel(5), Is.EqualTo("5일"));
        }

        [Test]
        public void NoLabel_IsWiderThanTheBoxWasSizedFor()
        {
            // 상자 폭은 기준 문구에 맞춰 잡혀 있다. 여기서 새어 나가면 글자가 잘린다.
            // 고정폭 글꼴이라 글자 수 비교로 폭 비교가 된다(한글 2칸, 숫자 1칸).
            int Cells(string s)
            {
                int n = 0;
                foreach (var c in s) n += c > 0x7F ? 2 : 1;
                return n;
            }
            for (int y = 1900; y <= 2100; y++)
                Assert.That(Cells(BirthDateModel.YearLabel(y)),
                    Is.LessThanOrEqualTo(Cells(BirthDateModel.WidestYearLabel)), $"{y}년");
            for (int m = 1; m <= 12; m++)
                Assert.That(Cells(BirthDateModel.MonthLabel(m)),
                    Is.LessThanOrEqualTo(Cells(BirthDateModel.WidestMonthLabel)));
            for (int d = 1; d <= 31; d++)
                Assert.That(Cells(BirthDateModel.DayLabel(d)),
                    Is.LessThanOrEqualTo(Cells(BirthDateModel.WidestDayLabel)));
        }
    }
}
