using System;

namespace NetWasm.UI.BareComponents.Date;

/// <summary>
/// A wall-clock time of day (hour, minute, second) with no date, time zone or culture:
/// parsing and formatting are ISO <c>HH:mm</c> / <c>HH:mm:ss</c> only, done with an ASCII
/// digit loop. The time-of-day companion of <see cref="DateValue"/> for the date/time
/// fields (Kobalte's <c>DateField</c>/<c>TimeField</c> segment model builds on these
/// field ranges).
/// </summary>
/// <remarks>
/// <para>
/// The constructor validates: hour <c>0..23</c>, minute and second <c>0..59</c>, otherwise
/// it throws <see cref="ArgumentOutOfRangeException"/> (there is no clamping and no
/// rollover: <c>24:00</c> is invalid). Unlike <see cref="DateValue"/>,
/// <c>default(TimeValue)</c> is the valid midnight <c>00:00</c>.
/// </para>
/// <para>
/// <see cref="Parse(string)"/>/<see cref="TryParse(string, out TimeValue)"/> accept
/// exactly <c>HH:mm</c> or <c>HH:mm:ss</c> (5 or 8 ASCII characters); <see cref="ToString()"/>
/// emits <c>HH:mm</c> when the seconds are zero and <c>HH:mm:ss</c> otherwise, so a parsed
/// value always round-trips. The 12-hour helpers (<see cref="Hour12"/>, <see cref="IsPm"/>,
/// <see cref="AmPm"/>, <see cref="To12HourString()"/>) are display-only conveniences with
/// fixed English <c>AM</c>/<c>PM</c>; <see cref="From12Hour(int, int, int, bool)"/> is the
/// inverse for segment input. No <see cref="DateTime"/> formatting (and therefore no
/// culture data) is involved anywhere.
/// </para>
/// </remarks>
public readonly struct TimeValue : IEquatable<TimeValue>, IComparable<TimeValue>
{
    /// <summary>
    /// Creates a time of day.
    /// </summary>
    /// <param name="hour">The hour, <c>0..23</c>.</param>
    /// <param name="minute">The minute, <c>0..59</c>.</param>
    /// <param name="second">The second, <c>0..59</c>. Defaults to 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">A part is out of range.</exception>
    public TimeValue(int hour, int minute, int second = 0)
    {
        if (hour < 0 || hour > 23)
        {
            throw new ArgumentOutOfRangeException(nameof(hour), hour, "Hour must be in 0..23.");
        }

        if (minute < 0 || minute > 59)
        {
            throw new ArgumentOutOfRangeException(nameof(minute), minute, "Minute must be in 0..59.");
        }

        if (second < 0 || second > 59)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Second must be in 0..59.");
        }

        Hour = hour;
        Minute = minute;
        Second = second;
    }

    /// <summary>The hour, <c>0..23</c>.</summary>
    public int Hour { get; }

    /// <summary>The minute, <c>0..59</c>.</summary>
    public int Minute { get; }

    /// <summary>The second, <c>0..59</c>.</summary>
    public int Second { get; }

    /// <summary>The hour on a 12-hour clock, <c>1..12</c> (midnight and noon are both 12).</summary>
    public int Hour12 => (Hour + 11) % 12 + 1;

    /// <summary>Whether this time is in the afternoon/evening (hour <c>12..23</c>).</summary>
    public bool IsPm => Hour >= 12;

    /// <summary>The day-period label, <c>"AM"</c> before noon and <c>"PM"</c> from noon on.</summary>
    public string AmPm => IsPm ? "PM" : "AM";

    /// <summary>The seconds since midnight, <c>0..86399</c>; the comparison/equality key.</summary>
    public int TotalSeconds => Hour * 3600 + Minute * 60 + Second;

    /// <summary>
    /// Creates a time from 12-hour-clock fields (the inverse of <see cref="Hour12"/> /
    /// <see cref="IsPm"/>), for AM/PM segment input.
    /// </summary>
    /// <param name="hour12">The hour on a 12-hour clock, <c>1..12</c> (12 AM is midnight, 12 PM is noon).</param>
    /// <param name="minute">The minute, <c>0..59</c>.</param>
    /// <param name="second">The second, <c>0..59</c>. Defaults to 0.</param>
    /// <param name="pm">Whether the time is PM (afternoon).</param>
    /// <returns>The corresponding 24-hour <see cref="TimeValue"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A part is out of range.</exception>
    public static TimeValue From12Hour(int hour12, int minute, int second = 0, bool pm = false)
    {
        if (hour12 < 1 || hour12 > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(hour12), hour12, "Hour must be in 1..12 on a 12-hour clock.");
        }

        var hour = hour12 % 12 + (pm ? 12 : 0);
        return new TimeValue(hour, minute, second);
    }

    /// <summary>
    /// Parses exactly <c>HH:mm</c> or <c>HH:mm:ss</c> (5 or 8 ASCII characters) into a time.
    /// No culture, no trimming, no other separators.
    /// </summary>
    /// <param name="value">The ISO time text.</param>
    /// <returns>The parsed time.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not a valid <c>HH:mm[:ss]</c> time.</exception>
    public static TimeValue Parse(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (!TryParse(value, out var result))
        {
            throw new FormatException("Expected an ISO time 'HH:mm' or 'HH:mm:ss', got '" + value + "'.");
        }

        return result;
    }

    /// <summary>
    /// Tries to parse exactly <c>HH:mm</c> or <c>HH:mm:ss</c> into a time; any other shape
    /// or an out-of-range field (hour 24, minute 60) fails.
    /// </summary>
    /// <param name="value">The text to parse, or <see langword="null"/>.</param>
    /// <param name="result">The parsed time, or <c>default</c> (midnight) when parsing failed.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParse(string? value, out TimeValue result)
    {
        result = default;
        if (value is null) return false;
        if (value.Length != 5 && value.Length != 8) return false;
        if (value[2] != ':') return false;
        if (value.Length == 8 && value[5] != ':') return false;
        if (!TryReadDigits(value, 0, 2, out var hour)) return false;
        if (!TryReadDigits(value, 3, 2, out var minute)) return false;
        var second = 0;
        if (value.Length == 8 && !TryReadDigits(value, 6, 2, out second)) return false;
        if (hour > 23 || minute > 59 || second > 59) return false;
        result = new TimeValue(hour, minute, second);
        return true;
    }

    /// <summary>
    /// The ISO form: <c>HH:mm</c> when the seconds are zero, <c>HH:mm:ss</c> otherwise,
    /// zero-padded by an ASCII digit loop (no culture).
    /// </summary>
    /// <returns>The ISO time text.</returns>
    public override string ToString()
    {
        var chars = Second == 0 ? new char[5] : new char[8];
        WritePadded(chars, 0, Hour);
        chars[2] = ':';
        WritePadded(chars, 3, Minute);
        if (Second != 0)
        {
            chars[5] = ':';
            WritePadded(chars, 6, Second);
        }

        return new string(chars);
    }

    /// <summary>
    /// The 12-hour display form <c>h:mm AM</c> (hour without a leading zero, fixed English
    /// <c>AM</c>/<c>PM</c>), with <c>:ss</c> included when the seconds are non-zero:
    /// <c>h:mm:ss AM</c>.
    /// </summary>
    /// <returns>The display text.</returns>
    public string To12HourString()
    {
        var text = Hour12String() + ":" + TwoDigits(Minute);
        if (Second != 0) text += ":" + TwoDigits(Second);
        return text + " " + AmPm;
    }

    /// <summary>
    /// The 12-hour display form: an alias of <see cref="To12HourString()"/> (the
    /// <c>To12Hour</c>/<c>AmPm</c> helper pair kept as one string: <see cref="Hour12"/>
    /// and <see cref="AmPm"/> remain available separately for segment input).
    /// </summary>
    /// <returns>The same text as <see cref="To12HourString()"/>.</returns>
    public string To12Hour() => To12HourString();

    /// <summary>Whether the two times of day are equal.</summary>
    /// <param name="other">The time to compare with.</param>
    public bool Equals(TimeValue other) => TotalSeconds == other.TotalSeconds;

    /// <summary>Whether <paramref name="obj"/> is a <see cref="TimeValue"/> equal to this one.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is TimeValue other && Equals(other);

    /// <summary>A hash of the seconds since midnight.</summary>
    public override int GetHashCode() => TotalSeconds;

    /// <summary>Compares by time of day (seconds since midnight).</summary>
    /// <param name="other">The time to compare with.</param>
    /// <returns>Negative when this time is earlier, zero when equal, positive when later.</returns>
    public int CompareTo(TimeValue other) => TotalSeconds.CompareTo(other.TotalSeconds);

    /// <summary>Whether the two times of day are equal.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator ==(TimeValue left, TimeValue right) => left.Equals(right);

    /// <summary>Whether the two times of day differ.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator !=(TimeValue left, TimeValue right) => !left.Equals(right);

    /// <summary>Whether <paramref name="left"/> is an earlier time of day than <paramref name="right"/>.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator <(TimeValue left, TimeValue right) => left.CompareTo(right) < 0;

    /// <summary>Whether <paramref name="left"/> is a later time of day than <paramref name="right"/>.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator >(TimeValue left, TimeValue right) => left.CompareTo(right) > 0;

    /// <summary>Whether <paramref name="left"/> is the same or an earlier time of day than <paramref name="right"/>.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator <=(TimeValue left, TimeValue right) => left.CompareTo(right) <= 0;

    /// <summary>Whether <paramref name="left"/> is the same or a later time of day than <paramref name="right"/>.</summary>
    /// <param name="left">The first time.</param>
    /// <param name="right">The second time.</param>
    public static bool operator >=(TimeValue left, TimeValue right) => left.CompareTo(right) >= 0;

    private string Hour12String()
    {
        var hour = Hour12;
        return hour < 10 ? new string(new[] { (char)('0' + hour) }) : TwoDigits(hour);
    }

    private static string TwoDigits(int value) =>
        new(new[] { (char)('0' + value / 10), (char)('0' + value % 10) });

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

    private static void WritePadded(char[] chars, int start, int value)
    {
        chars[start] = (char)('0' + value / 10);
        chars[start + 1] = (char)('0' + value % 10);
    }
}
