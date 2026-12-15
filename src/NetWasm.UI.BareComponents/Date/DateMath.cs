using System;

namespace NetWasm.UI.BareComponents.Date;

/// <summary>
/// Pure Gregorian date arithmetic over <see cref="DateValue"/>: the subset of Kobalte's
/// <c>date-math.ts</c> the calendar (and later the date/time fields) need, with the week
/// computed from an explicit first-day-of-week instead of a locale. No culture tables, no
/// <see cref="DateTime"/> formatting.
/// </summary>
/// <remarks>
/// Deviations from Kobalte's date math: there is no locale parameter (first day of week is
/// an <c>int</c>, <c>0</c> = Sunday, normalized modulo 7), no duration objects
/// (arithmetic is <see cref="DateValue.AddDays(int)"/>/<see cref="DateValue.AddMonths(int)"/>/
/// <see cref="DateValue.AddYears(int)"/> on the struct) and no time-zone concept at all;
/// a <see cref="DateValue"/> is a plain calendar day.
/// </remarks>
public static class DateMath
{
    /// <summary>Normalizes a first-day-of-week value to <c>0..6</c> (0 = Sunday), wrapping negatives and values past Saturday.</summary>
    /// <param name="firstDayOfWeek">The day of the week, any int.</param>
    /// <returns>The normalized day of the week, <c>0..6</c>.</returns>
    public static int NormalizeDayOfWeek(int firstDayOfWeek)
    {
        var normalized = firstDayOfWeek % 7;
        return normalized < 0 ? normalized + 7 : normalized;
    }

    /// <summary>The first day of <paramref name="date"/>'s month.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The same year/month with day 1.</returns>
    public static DateValue StartOfMonth(DateValue date) => new(date.Year, date.Month, 1);

    /// <summary>The last day of <paramref name="date"/>'s month.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The same year/month with the month's last day.</returns>
    public static DateValue EndOfMonth(DateValue date) =>
        new(date.Year, date.Month, DateValue.DaysInMonth(date.Year, date.Month));

    /// <summary>The first day of <paramref name="date"/>'s year.</summary>
    /// <param name="date">The date.</param>
    /// <returns>January 1 of the same year.</returns>
    public static DateValue StartOfYear(DateValue date) => new(date.Year, 1, 1);

    /// <summary>
    /// The first day of the week containing <paramref name="date"/>, where weeks start on
    /// <paramref name="firstDayOfWeek"/> (<c>0</c> = Sunday; normalized by
    /// <see cref="NormalizeDayOfWeek(int)"/>).
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="firstDayOfWeek">The week's first day.</param>
    /// <returns>The start of the containing week (the date itself when it is the first day).</returns>
    public static DateValue StartOfWeek(DateValue date, int firstDayOfWeek)
    {
        var offset = WeekdayOffset(date, firstDayOfWeek);
        return offset == 0 ? date : date.AddDays(-offset);
    }

    /// <summary>The last day of the week containing <paramref name="date"/> (its <see cref="StartOfWeek(DateValue, int)"/> plus six days).</summary>
    /// <param name="date">The date.</param>
    /// <param name="firstDayOfWeek">The week's first day.</param>
    /// <returns>The end of the containing week.</returns>
    public static DateValue EndOfWeek(DateValue date, int firstDayOfWeek) =>
        StartOfWeek(date, firstDayOfWeek).AddDays(6);

    /// <summary>
    /// The number of week rows a month grid needs: the weeks from the week containing the
    /// month's first day to the week containing its last day (<c>4..6</c>).
    /// </summary>
    /// <param name="date">Any date in the month.</param>
    /// <param name="firstDayOfWeek">The week's first day.</param>
    /// <returns>The week count, <c>4..6</c>.</returns>
    public static int WeeksInMonth(DateValue date, int firstDayOfWeek)
    {
        var first = StartOfMonth(date);
        var offset = WeekdayOffset(first, firstDayOfWeek);
        return (offset + DateValue.DaysInMonth(first.Year, first.Month) + 6) / 7;
    }

    /// <summary>Whether the two dates fall in the same month (same year and month).</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    /// <returns>Whether they share a month.</returns>
    public static bool IsSameMonth(DateValue left, DateValue right) =>
        left.Year == right.Year && left.Month == right.Month;

    /// <summary>Whether the two dates are the same calendar day (struct equality).</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    /// <returns>Whether they are the same day.</returns>
    public static bool IsSameDay(DateValue left, DateValue right) => left == right;

    /// <summary>The signed number of days from <paramref name="start"/> to <paramref name="end"/> (positive when <paramref name="end"/> is later).</summary>
    /// <param name="start">The start date.</param>
    /// <param name="end">The end date.</param>
    /// <returns><c>end - start</c> in days.</returns>
    public static int DaysBetween(DateValue start, DateValue end) => (int)(end.DayNumber - start.DayNumber);

    /// <summary>The earlier of the two dates (the first when equal).</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    /// <returns>The earlier date.</returns>
    public static DateValue Min(DateValue left, DateValue right) => left <= right ? left : right;

    /// <summary>The later of the two dates (the first when equal).</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    /// <returns>The later date.</returns>
    public static DateValue Max(DateValue left, DateValue right) => left >= right ? left : right;

    /// <summary>
    /// Clamps <paramref name="date"/> into the inclusive range
    /// [<paramref name="min"/>, <paramref name="max"/>]; a <see langword="null"/> bound
    /// leaves that side unbounded (Kobalte's <c>constrainValue</c>).
    /// </summary>
    /// <param name="date">The date to clamp.</param>
    /// <param name="min">The inclusive lower bound, or <see langword="null"/>.</param>
    /// <param name="max">The inclusive upper bound, or <see langword="null"/>.</param>
    /// <returns>The clamped date.</returns>
    public static DateValue Clamp(DateValue date, DateValue? min, DateValue? max)
    {
        var result = date;
        if (min.HasValue && result < min.Value) result = min.Value;
        if (max.HasValue && result > max.Value) result = max.Value;
        return result;
    }

    private static int WeekdayOffset(DateValue date, int firstDayOfWeek)
    {
        var offset = (date.DayOfWeek - NormalizeDayOfWeek(firstDayOfWeek)) % 7;
        return offset < 0 ? offset + 7 : offset;
    }
}
