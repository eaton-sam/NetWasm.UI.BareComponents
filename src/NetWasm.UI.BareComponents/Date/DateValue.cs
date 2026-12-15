using System;

namespace NetWasm.UI.BareComponents.Date;

/// <summary>
/// A calendar date (year, month, day) in the proleptic Gregorian calendar, with no time
/// zone and no culture: parsing and formatting are ISO <c>yyyy-MM-dd</c> only, done with
/// an ASCII digit loop. Modeled on the date arithmetic in Kobalte's
/// <c>packages/core/src/calendar/date-math.ts</c>, reduced to culture-free primitives so
/// nothing here needs ICU data in the Wasm.
/// </summary>
/// <remarks>
/// <para>
/// The constructor <em>validates</em> (it does not clamp): the year must be in
/// <c>1..9999</c>, the month in <c>1..12</c> and the day in
/// <c>1..DaysInMonth(year, month)</c>, otherwise it throws
/// <see cref="ArgumentOutOfRangeException"/>. Day clamping happens only where it is part
/// of the operation's meaning: <see cref="AddMonths(int)"/> and <see cref="AddYears(int)"/>
/// clamp the day to the target month (Jan 31 + 1 month is Feb 28/29, never Mar 3), as in
/// Kobalte's date math.
/// </para>
/// <para>
/// Deviation from relying on <see cref="DateTime"/>: <c>DateTime</c> parsing/formatting
/// would pull in culture tables. <see cref="Parse(string)"/>/<see cref="TryParse(string, out DateValue)"/>
/// accept exactly ten ASCII characters (four digits, <c>-</c>, two digits, <c>-</c>, two
/// digits) and nothing else (no whitespace trimming, no other separators). The default
/// value (<c>default(DateValue)</c>, year/month/day all zero) is not a valid date; prefer
/// <see cref="DateValue?"/> for "no date". <see cref="IsValid"/> reports whether a value
/// obtained any other way (for example <c>default</c>) is a real date.
/// </para>
/// </remarks>
public readonly struct DateValue : IEquatable<DateValue>, IComparable<DateValue>
{
    /// <summary>
    /// Creates a date. Validates rather than clamps (see the type remarks): an
    /// out-of-range part throws.
    /// </summary>
    /// <param name="year">The year, <c>1..9999</c>.</param>
    /// <param name="month">The month, <c>1..12</c>.</param>
    /// <param name="day">The day of the month, <c>1..DaysInMonth(year, month)</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A part is out of range (including a day past the end of its month).</exception>
    public DateValue(int year, int month, int day)
    {
        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, "Year must be in 1..9999.");
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be in 1..12.");
        }

        var daysInMonth = DaysInMonth(year, month);
        if (day < 1 || day > daysInMonth)
        {
            throw new ArgumentOutOfRangeException(nameof(day), day, "Day must be in 1.." + daysInMonth + " for this month.");
        }

        Year = year;
        Month = month;
        Day = day;
    }

    /// <summary>The year (<c>1..9999</c>), or 0 for <c>default(DateValue)</c>.</summary>
    public int Year { get; }

    /// <summary>The month (<c>1..12</c>), or 0 for <c>default(DateValue)</c>.</summary>
    public int Month { get; }

    /// <summary>The day of the month (<c>1..31</c>), or 0 for <c>default(DateValue)</c>.</summary>
    public int Day { get; }

    /// <summary>Whether this value is a real date (false only for <c>default(DateValue)</c> and values no constructor produces).</summary>
    public bool IsValid =>
        Year >= 1 && Year <= 9999 && Month >= 1 && Month <= 12 && Day >= 1 && Day <= DaysInMonth(Year, Month);

    /// <summary>
    /// The day of the week, <c>0</c> = Sunday through <c>6</c> = Saturday, computed
    /// arithmetically with Sakamoto's algorithm over a small constant table; no lookup
    /// tables of sensitive culture data and no <see cref="DateTime"/>.
    /// </summary>
    /// <remarks>Assumes a valid date; for <c>default(DateValue)</c> the result is meaningless.</remarks>
    public int DayOfWeek
    {
        get
        {
            // Sakamoto's algorithm: Jan/Feb count as months of the previous year.
            var t = SakamotoOffsets;
            var y = Month < 3 ? Year - 1 : Year;
            return (y + y / 4 - y / 100 + y / 400 + t[Month - 1] + Day) % 7;
        }
    }

    // Sakamoto's month offsets (Mar..Feb cumulative weekday drift). A fixed arithmetic
    // table, not culture data.
    private static readonly int[] SakamotoOffsets = { 0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4 };

    /// <summary>The day of the year, <c>1..366</c>. Assumes a valid date.</summary>
    public int DayOfYear => (int)(DayNumber - new DateValue(Year, 1, 1).DayNumber) + 1;

    /// <summary>
    /// Whether <paramref name="year"/> is a leap year in the proleptic Gregorian
    /// calendar: divisible by 4, except centuries not divisible by 400.
    /// </summary>
    /// <param name="year">The year to test.</param>
    public static bool IsLeapYear(int year) => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0);

    /// <summary>The number of days in the given month (<c>28..31</c>), February following <see cref="IsLeapYear(int)"/>.</summary>
    /// <param name="year">The year (only its leapness matters).</param>
    /// <param name="month">The month, <c>1..12</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="month"/> is not in <c>1..12</c>.</exception>
    public static int DaysInMonth(int year, int month)
    {
        switch (month)
        {
            case 1:
            case 3:
            case 5:
            case 7:
            case 8:
            case 10:
            case 12:
                return 31;
            case 4:
            case 6:
            case 9:
            case 11:
                return 30;
            case 2:
                return IsLeapYear(year) ? 29 : 28;
            default:
                throw new ArgumentOutOfRangeException(nameof(month), month, "Month must be in 1..12.");
        }
    }

    /// <summary>
    /// The date <paramref name="amount"/> days after this one (negative goes backwards),
    /// rolling over month and year boundaries, computed through a serial day number
    /// (Howard Hinnant's civil-from-days algorithm); no <see cref="DateTime"/> and no
    /// loops over months.
    /// </summary>
    /// <param name="amount">The number of days to add.</param>
    /// <exception cref="ArgumentOutOfRangeException">The result leaves the supported year range <c>1..9999</c>.</exception>
    public DateValue AddDays(int amount) => FromDayNumber(DayNumber + amount);

    /// <summary>The date <paramref name="amount"/> weeks after this one; exactly <see cref="AddDays(int)"/> with <c>amount * 7</c>.</summary>
    /// <param name="amount">The number of weeks to add.</param>
    public DateValue AddWeeks(int amount) => AddDays(amount * 7);

    /// <summary>
    /// The date <paramref name="amount"/> months after this one (negative goes backwards),
    /// with the day <em>clamped</em> to the last day of the target month when the target
    /// month is shorter (Jan 31 + 1 month → Feb 28/29), matching Kobalte's date math.
    /// </summary>
    /// <param name="amount">The number of months to add.</param>
    /// <exception cref="ArgumentOutOfRangeException">The result leaves the supported year range <c>1..9999</c>.</exception>
    public DateValue AddMonths(int amount)
    {
        var total = Year * 12 + (Month - 1) + amount;
        var year = FloorDiv(total, 12);
        var month = total - year * 12 + 1;
        var day = Day;
        var limit = DaysInMonth(year, month);
        if (day > limit) day = limit;
        return new DateValue(year, month, day);
    }

    /// <summary>
    /// The date <paramref name="amount"/> years after this one, with the day clamped as in
    /// <see cref="AddMonths(int)"/> (Feb 29 + 1 year → Feb 28).
    /// </summary>
    /// <param name="amount">The number of years to add.</param>
    /// <exception cref="ArgumentOutOfRangeException">The result leaves the supported year range <c>1..9999</c>.</exception>
    public DateValue AddYears(int amount) => AddMonths(amount * 12);

    /// <summary>
    /// Parses exactly <c>yyyy-MM-dd</c> (ten ASCII characters: 4 digits, <c>-</c>, 2 digits,
    /// <c>-</c>, 2 digits) into a date. No culture, no trimming, no other separators.
    /// </summary>
    /// <param name="value">The ISO date text.</param>
    /// <returns>The parsed date.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not a valid <c>yyyy-MM-dd</c> date.</exception>
    public static DateValue Parse(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (!TryParse(value, out var result))
        {
            throw new FormatException("Expected an ISO date 'yyyy-MM-dd', got '" + value + "'.");
        }

        return result;
    }

    /// <summary>
    /// Tries to parse exactly <c>yyyy-MM-dd</c> (ten ASCII characters) into a date; any
    /// other shape or an impossible date (month 13, February 30, year 0000) fails.
    /// </summary>
    /// <param name="value">The text to parse, or <see langword="null"/>.</param>
    /// <param name="result">The parsed date, or <c>default</c> when parsing failed.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParse(string? value, out DateValue result)
    {
        result = default;
        if (value is null || value.Length != 10) return false;
        if (value[4] != '-' || value[7] != '-') return false;
        if (!TryReadDigits(value, 0, 4, out var year)) return false;
        if (!TryReadDigits(value, 5, 2, out var month)) return false;
        if (!TryReadDigits(value, 8, 2, out var day)) return false;
        if (year < 1 || month < 1 || month > 12) return false;
        if (day < 1 || day > DaysInMonth(year, month)) return false;
        result = new DateValue(year, month, day);
        return true;
    }

    /// <summary>The ISO form <c>yyyy-MM-dd</c>, formatted with an ASCII digit loop (zero-padded, no culture).</summary>
    /// <returns>The ISO date text. For <c>default(DateValue)</c> this is <c>0000-00-00</c>.</returns>
    public override string ToString()
    {
        var chars = new char[10];
        WritePadded(chars, 0, Year, 4);
        chars[4] = '-';
        WritePadded(chars, 5, Month, 2);
        chars[7] = '-';
        WritePadded(chars, 8, Day, 2);
        return new string(chars);
    }

    /// <summary>The date made of this value's year/month/day fields of <paramref name="value"/> (time of day discarded; no culture involved).</summary>
    /// <param name="value">The <see cref="DateTime"/> to take the calendar fields from.</param>
    /// <returns>The corresponding <see cref="DateValue"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/>'s year is outside <c>1..9999</c> (not possible for a <see cref="DateTime"/>).</exception>
    public static DateValue FromDateTime(DateTime value) => new(value.Year, value.Month, value.Day);

    /// <summary>
    /// This date at local midnight as a <see cref="DateTime"/>, for interop only. The
    /// conversion reads/writes fields directly (the constructor is culture-free); nothing
    /// in this library formats through <see cref="DateTime"/>.
    /// </summary>
    /// <returns>The corresponding <see cref="DateTime"/>.</returns>
    public DateTime ToDateTime() => new(Year, Month, Day);

    /// <summary>The local calendar date today (the year/month/day fields of <see cref="DateTime.Today"/>).</summary>
    public static DateValue Today => FromDateTime(DateTime.Today);

    /// <summary>Whether the two dates are the same calendar day.</summary>
    /// <param name="other">The date to compare with.</param>
    public bool Equals(DateValue other) => Year == other.Year && Month == other.Month && Day == other.Day;

    /// <summary>Whether <paramref name="obj"/> is a <see cref="DateValue"/> equal to this one.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is DateValue other && Equals(other);

    /// <summary>A hash of the year/month/day fields.</summary>
    public override int GetHashCode() => (Year << 9) ^ (Month << 5) ^ Day;

    /// <summary>Compares by year, then month, then day.</summary>
    /// <param name="other">The date to compare with.</param>
    /// <returns>Negative when this date is earlier, zero when equal, positive when later.</returns>
    public int CompareTo(DateValue other)
    {
        var byYear = Year.CompareTo(other.Year);
        if (byYear != 0) return byYear;
        var byMonth = Month.CompareTo(other.Month);
        return byMonth != 0 ? byMonth : Day.CompareTo(other.Day);
    }

    /// <summary>Whether the two dates are the same calendar day.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator ==(DateValue left, DateValue right) => left.Equals(right);

    /// <summary>Whether the two dates are different calendar days.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator !=(DateValue left, DateValue right) => !left.Equals(right);

    /// <summary>Whether <paramref name="left"/> is an earlier calendar day than <paramref name="right"/>.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator <(DateValue left, DateValue right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> is a later calendar day than <paramref name="right"/>.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator >(DateValue left, DateValue right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> is the same or an earlier calendar day than <paramref name="right"/>.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator <=(DateValue left, DateValue right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> is the same or a later calendar day than <paramref name="right"/>.</summary>
    /// <param name="left">The first date.</param>
    /// <param name="right">The second date.</param>
    public static bool operator >=(DateValue left, DateValue right) => left.CompareTo(right) >= 0;

    /// <summary>
    /// The serial day number (days since 1970-01-01) of this date, by Howard Hinnant's
    /// days-from-civil algorithm. Internal: the arithmetic backbone of <see cref="AddDays(int)"/>
    /// and <see cref="DateMath.DaysBetween(DateValue, DateValue)"/>.
    /// </summary>
    internal long DayNumber => DaysFromCivil(Year, Month, Day);

    /// <summary>Creates the date with the given serial day number (inverse of <see cref="DayNumber"/>).</summary>
    /// <param name="dayNumber">Days since 1970-01-01.</param>
    internal static DateValue FromDayNumber(long dayNumber)
    {
        CivilFromDays(dayNumber, out var year, out var month, out var day);
        return new DateValue(year, month, day);
    }

    private static long DaysFromCivil(int year, int month, int day)
    {
        var y = year - (month <= 2 ? 1 : 0);
        var era = (y >= 0 ? y : y - 399) / 400;
        var yoe = y - era * 400; // [0, 399]
        var mp = month > 2 ? month - 3 : month + 9; // Mar=0 .. Feb=11
        var doy = (153 * mp + 2) / 5 + day - 1; // [0, 365]
        var doe = yoe * 365 + yoe / 4 - yoe / 100 + doy; // [0, 146096]
        return era * 146097L + doe - 719468;
    }

    private static void CivilFromDays(long z, out int year, out int month, out int day)
    {
        z += 719468;
        var era = (z >= 0 ? z : z - 146096) / 146097;
        var doe = z - era * 146097; // [0, 146096]
        var yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365; // [0, 399]
        var y = (int)(yoe + era * 400);
        var doy = doe - (365 * yoe + yoe / 4 - yoe / 100); // [0, 365]
        var mp = (5 * doy + 2) / 153; // [0, 11]
        day = (int)(doy - (153 * mp + 2) / 5 + 1); // [1, 31]
        month = (int)(mp + (mp < 10 ? 3 : -9)); // [1, 12]
        year = y + (month <= 2 ? 1 : 0);
    }

    private static int FloorDiv(int value, int divisor)
    {
        var quotient = value / divisor;
        if (value % divisor != 0 && (value < 0) != (divisor < 0)) quotient--;
        return quotient;
    }

    private static bool TryReadDigits(string value, int start, int length, out int number)
    {
        number = 0;
        for (var i = 0; i < length; i++)
        {
            var c = value[start + i];
            if (c < '0' || c > '9') return false;
            number = number * 10 + (c - '0');
        }

        return true;
    }

    private static void WritePadded(char[] chars, int start, int value, int width)
    {
        var remaining = value;
        for (var i = start + width - 1; i >= start; i--)
        {
            chars[i] = (char)('0' + remaining % 10);
            remaining /= 10;
        }
    }
}
