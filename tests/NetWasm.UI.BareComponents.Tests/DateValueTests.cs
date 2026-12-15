using System;
using NetWasm.UI.BareComponents.Date;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the pure <see cref="DateValue"/> core independently of the UI: ISO
/// parse/format round-trips, leap years, month lengths, arithmetic day-of-week,
/// day/month/year addition with month-end clamping, invalid input, and comparison —
/// all without any culture involvement.
/// </summary>
public class DateValueTests
{
    [Fact]
    public void The_constructor_stores_the_parts_and_rejects_impossible_dates()
    {
        var date = new DateValue(2024, 2, 29);
        Assert.Equal(2024, date.Year);
        Assert.Equal(2, date.Month);
        Assert.Equal(29, date.Day);
        Assert.True(date.IsValid);
        Assert.False(default(DateValue).IsValid);
    }

    [Theory]
    [InlineData(2024, 13, 1)]
    [InlineData(2024, 0, 1)]
    [InlineData(2024, 1, 0)]
    [InlineData(2024, 1, 32)]
    [InlineData(2024, 2, 30)]
    [InlineData(2023, 2, 29)]
    [InlineData(2024, 4, 31)]
    [InlineData(0, 1, 1)]
    [InlineData(10000, 1, 1)]
    [InlineData(-1, 6, 15)]
    public void The_constructor_throws_for_out_of_range_parts(int year, int month, int day)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DateValue(year, month, day));
    }

    [Theory]
    [InlineData(2024, true)]
    [InlineData(2023, false)]
    [InlineData(1900, false)]
    [InlineData(2000, true)]
    [InlineData(2100, false)]
    [InlineData(2028, true)]
    public void Leap_years_follow_the_gregorian_rule(int year, bool expected)
    {
        Assert.Equal(expected, DateValue.IsLeapYear(year));
    }

    [Theory]
    [InlineData(2024, 1, 31)]
    [InlineData(2024, 2, 29)]
    [InlineData(2023, 2, 28)]
    [InlineData(2024, 4, 30)]
    [InlineData(2024, 12, 31)]
    public void DaysInMonth_matches_the_calendar(int year, int month, int expected)
    {
        Assert.Equal(expected, DateValue.DaysInMonth(year, month));
    }

    [Fact]
    public void DaysInMonth_throws_for_a_bad_month()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DateValue.DaysInMonth(2024, 13));
        Assert.Throws<ArgumentOutOfRangeException>(() => DateValue.DaysInMonth(2024, 0));
    }

    [Theory]
    // 2024-01-15 was a Monday; 2023-01-01 a Sunday; 2000-01-01 a Saturday; 2024-02-29 a Thursday.
    [InlineData(2024, 1, 15, 1)]
    [InlineData(2023, 1, 1, 0)]
    [InlineData(2000, 1, 1, 6)]
    [InlineData(2024, 2, 29, 4)]
    [InlineData(2024, 12, 25, 3)]
    public void DayOfWeek_is_computed_arithmetically(int year, int month, int day, int expected)
    {
        Assert.Equal(expected, new DateValue(year, month, day).DayOfWeek);
    }

    [Fact]
    public void AddDays_rolls_over_months_and_years_in_both_directions()
    {
        Assert.Equal(new DateValue(2024, 2, 1), new DateValue(2024, 1, 31).AddDays(1));
        Assert.Equal(new DateValue(2025, 1, 1), new DateValue(2024, 12, 31).AddDays(1));
        Assert.Equal(new DateValue(2024, 2, 29), new DateValue(2024, 3, 1).AddDays(-1));
        Assert.Equal(new DateValue(2023, 2, 28), new DateValue(2023, 3, 1).AddDays(-1));
        Assert.Equal(new DateValue(2024, 12, 31), new DateValue(2024, 1, 1).AddDays(365));
        Assert.Equal(new DateValue(2025, 1, 1), new DateValue(2024, 1, 1).AddDays(366));
        Assert.Equal(new DateValue(2024, 1, 15), new DateValue(2024, 1, 15).AddDays(0));
        Assert.Equal(new DateValue(2024, 1, 22), new DateValue(2024, 1, 15).AddWeeks(1));
        Assert.Equal(7, DateMath.DaysBetween(new DateValue(2024, 1, 15), new DateValue(2024, 1, 22)));
        Assert.Equal(-7, DateMath.DaysBetween(new DateValue(2024, 1, 22), new DateValue(2024, 1, 15)));
        Assert.Equal(366, DateMath.DaysBetween(new DateValue(2024, 1, 1), new DateValue(2025, 1, 1)));
    }

    [Fact]
    public void AddMonths_clamps_the_day_to_the_target_month()
    {
        Assert.Equal(new DateValue(2024, 2, 29), new DateValue(2024, 1, 31).AddMonths(1));
        Assert.Equal(new DateValue(2023, 2, 28), new DateValue(2023, 1, 31).AddMonths(1));
        Assert.Equal(new DateValue(2024, 2, 29), new DateValue(2024, 3, 31).AddMonths(-1));
        Assert.Equal(new DateValue(2025, 2, 28), new DateValue(2024, 2, 29).AddMonths(12));
        Assert.Equal(new DateValue(2023, 12, 15), new DateValue(2024, 1, 15).AddMonths(-1));
        Assert.Equal(new DateValue(2025, 1, 15), new DateValue(2024, 12, 15).AddMonths(1));
        Assert.Equal(new DateValue(2024, 6, 15), new DateValue(2024, 1, 15).AddMonths(5));
    }

    [Fact]
    public void AddYears_clamps_leap_day()
    {
        Assert.Equal(new DateValue(2025, 2, 28), new DateValue(2024, 2, 29).AddYears(1));
        Assert.Equal(new DateValue(2028, 2, 29), new DateValue(2024, 2, 29).AddYears(4));
        Assert.Equal(new DateValue(2023, 1, 15), new DateValue(2024, 1, 15).AddYears(-1));
    }

    [Fact]
    public void Parse_and_ToString_round_trip_ISO()
    {
        Assert.Equal(new DateValue(2024, 1, 15), DateValue.Parse("2024-01-15"));
        Assert.Equal("2024-01-15", new DateValue(2024, 1, 15).ToString());
        Assert.Equal("0005-03-07", new DateValue(5, 3, 7).ToString());
        Assert.Equal(new DateValue(5, 3, 7), DateValue.Parse("0005-03-07"));
        Assert.Equal("9999-12-31", new DateValue(9999, 12, 31).ToString());
        Assert.True(DateValue.TryParse("2024-02-29", out var parsed));
        Assert.Equal(new DateValue(2024, 2, 29), parsed);
    }

    [Theory]
    [InlineData("2024-13-01")]
    [InlineData("2024-00-01")]
    [InlineData("2024-01-00")]
    [InlineData("2024-01-32")]
    [InlineData("2024-02-30")]
    [InlineData("2023-02-29")]
    [InlineData("0000-01-01")]
    [InlineData("2024/01/15")]
    [InlineData("2024-1-15")]
    [InlineData("2024-01-5")]
    [InlineData("24-01-15")]
    [InlineData(" 2024-01-15")]
    [InlineData("2024-01-15 ")]
    [InlineData("2024-01-15T00:00")]
    [InlineData("abcd-ef-gh")]
    [InlineData("2024-01-1x")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_rejects_anything_but_exact_ISO(string? value)
    {
        Assert.False(DateValue.TryParse(value, out var parsed));
        Assert.Equal(default, parsed);
    }

    [Fact]
    public void Parse_throws_format_for_bad_text_and_argument_null_for_null()
    {
        Assert.Throws<FormatException>(() => DateValue.Parse("15/01/2024"));
        Assert.Throws<FormatException>(() => DateValue.Parse("2024-02-30"));
        Assert.Throws<ArgumentNullException>(() => DateValue.Parse(null!));
    }

    [Fact]
    public void Equality_and_comparison_follow_the_calendar_order()
    {
        var a = new DateValue(2024, 1, 15);
        var same = new DateValue(2024, 1, 15);
        var laterDay = new DateValue(2024, 1, 16);
        var laterMonth = new DateValue(2024, 2, 1);
        var laterYear = new DateValue(2025, 1, 1);

        Assert.True(a == same);
        Assert.False(a != same);
        Assert.True(a.Equals(same));
        Assert.True(a.Equals((object)same));
        Assert.Equal(a.GetHashCode(), same.GetHashCode());
        Assert.True(a != laterDay);
        Assert.True(a < laterDay);
        Assert.True(a < laterMonth);
        Assert.True(a < laterYear);
        Assert.True(laterDay > a);
        Assert.True(a <= same);
        Assert.True(a >= same);
        Assert.True(a.CompareTo(laterDay) < 0);
        Assert.Equal(0, a.CompareTo(same));
        Assert.True(laterYear.CompareTo(a) > 0);
        Assert.False(a.Equals(null));
        Assert.False(a.Equals("2024-01-15"));
    }

    [Fact]
    public void DateTime_conversion_uses_fields_only()
    {
        Assert.Equal(new DateValue(2024, 1, 15), DateValue.FromDateTime(new DateTime(2024, 1, 15, 13, 45, 30)));
        Assert.Equal(new DateTime(2024, 1, 15), new DateValue(2024, 1, 15).ToDateTime());
        Assert.Equal(DateValue.FromDateTime(DateTime.Today), DateValue.Today);
    }

    [Fact]
    public void DateMath_week_and_month_helpers()
    {
        var monday = new DateValue(2024, 1, 15);
        Assert.Equal(new DateValue(2024, 1, 14), DateMath.StartOfWeek(monday, 0));
        Assert.Equal(new DateValue(2024, 1, 15), DateMath.StartOfWeek(monday, 1));
        Assert.Equal(new DateValue(2024, 1, 20), DateMath.EndOfWeek(monday, 0));
        Assert.Equal(new DateValue(2024, 1, 15), DateMath.StartOfWeek(DateMath.StartOfWeek(monday, 0), 0).AddDays(1));

        Assert.Equal(new DateValue(2024, 1, 1), DateMath.StartOfMonth(monday));
        Assert.Equal(new DateValue(2024, 1, 31), DateMath.EndOfMonth(monday));
        Assert.Equal(new DateValue(2024, 1, 1), DateMath.StartOfYear(monday));

        // January 2024 starts on a Monday: 5 Sunday-weeks. February 2026 starts on a
        // Sunday and has 28 days: exactly 4 weeks.
        Assert.Equal(5, DateMath.WeeksInMonth(new DateValue(2024, 1, 10), 0));
        Assert.Equal(4, DateMath.WeeksInMonth(new DateValue(2026, 2, 10), 0));
        Assert.Equal(5, DateMath.WeeksInMonth(new DateValue(2024, 1, 10), 1));

        Assert.True(DateMath.IsSameMonth(new DateValue(2024, 1, 1), new DateValue(2024, 1, 31)));
        Assert.False(DateMath.IsSameMonth(new DateValue(2024, 1, 31), new DateValue(2024, 2, 1)));
        Assert.True(DateMath.IsSameDay(monday, new DateValue(2024, 1, 15)));

        Assert.Equal(new DateValue(2024, 1, 10), DateMath.Clamp(new DateValue(2024, 1, 5), new DateValue(2024, 1, 10), new DateValue(2024, 1, 20)));
        Assert.Equal(new DateValue(2024, 1, 20), DateMath.Clamp(new DateValue(2024, 1, 25), new DateValue(2024, 1, 10), new DateValue(2024, 1, 20)));
        Assert.Equal(monday, DateMath.Clamp(monday, null, null));
        Assert.Equal(new DateValue(2024, 1, 10), DateMath.Min(new DateValue(2024, 1, 10), monday));
        Assert.Equal(monday, DateMath.Max(new DateValue(2024, 1, 10), monday));

        Assert.Equal(0, DateMath.NormalizeDayOfWeek(7));
        Assert.Equal(6, DateMath.NormalizeDayOfWeek(-1));
        Assert.Equal(1, DateMath.NormalizeDayOfWeek(8));
    }
}
