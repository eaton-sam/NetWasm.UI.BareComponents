using System;
using NetWasm.UI.BareComponents.Date;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the pure <see cref="TimeValue"/> core: ISO parse/format (with and without
/// seconds), field validation, the 12-hour helpers, and comparison — culture-free.
/// </summary>
public class TimeValueTests
{
    [Fact]
    public void The_constructor_stores_the_parts_and_defaults_seconds()
    {
        var time = new TimeValue(9, 5);
        Assert.Equal(9, time.Hour);
        Assert.Equal(5, time.Minute);
        Assert.Equal(0, time.Second);
        Assert.Equal(new TimeValue(0, 0), default(TimeValue));
        Assert.Equal(0, default(TimeValue).TotalSeconds);
    }

    [Theory]
    [InlineData(24, 0, 0)]
    [InlineData(-1, 0, 0)]
    [InlineData(0, 60, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, 60)]
    [InlineData(0, 0, -1)]
    public void The_constructor_throws_for_out_of_range_parts(int hour, int minute, int second)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeValue(hour, minute, second));
    }

    [Fact]
    public void Parse_accepts_HH_mm_and_HH_mm_ss_and_round_trips()
    {
        Assert.Equal(new TimeValue(9, 5), TimeValue.Parse("09:05"));
        Assert.Equal(new TimeValue(9, 5, 7), TimeValue.Parse("09:05:07"));
        Assert.Equal(new TimeValue(0, 0), TimeValue.Parse("00:00"));
        Assert.Equal(new TimeValue(23, 59, 59), TimeValue.Parse("23:59:59"));
        Assert.Equal("09:05", new TimeValue(9, 5).ToString());
        Assert.Equal("09:05:07", new TimeValue(9, 5, 7).ToString());
        Assert.Equal("00:00", new TimeValue(0, 0).ToString());
        Assert.True(TimeValue.TryParse("13:45", out var parsed) && parsed == new TimeValue(13, 45));
        Assert.Equal(new TimeValue(9, 5, 0), TimeValue.Parse("09:05:00"));
        Assert.Equal("09:05", TimeValue.Parse("09:05:00").ToString());
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("12:60")]
    [InlineData("12:00:60")]
    [InlineData("9:05")]
    [InlineData("09:5")]
    [InlineData("09:05:5")]
    [InlineData("09-05")]
    [InlineData("09:05:07:11")]
    [InlineData(" 09:05")]
    [InlineData("09:05 ")]
    [InlineData("ab:cd")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_rejects_anything_but_exact_ISO(string? value)
    {
        Assert.False(TimeValue.TryParse(value, out var parsed));
        Assert.Equal(default, parsed);
    }

    [Fact]
    public void Parse_throws_format_for_bad_text_and_argument_null_for_null()
    {
        Assert.Throws<FormatException>(() => TimeValue.Parse("9am"));
        Assert.Throws<FormatException>(() => TimeValue.Parse("24:00"));
        Assert.Throws<ArgumentNullException>(() => TimeValue.Parse(null!));
    }

    [Theory]
    [InlineData(0, 12, false, "AM")]
    [InlineData(11, 11, false, "AM")]
    [InlineData(12, 12, true, "PM")]
    [InlineData(13, 1, true, "PM")]
    [InlineData(23, 11, true, "PM")]
    public void The_12_hour_helpers_map_every_part_of_the_day(int hour, int hour12, bool pm, string ampm)
    {
        var time = new TimeValue(hour, 30);
        Assert.Equal(hour12, time.Hour12);
        Assert.Equal(pm, time.IsPm);
        Assert.Equal(ampm, time.AmPm);
    }

    [Fact]
    public void From12Hour_is_the_inverse()
    {
        Assert.Equal(new TimeValue(0, 0), TimeValue.From12Hour(12, 0));
        Assert.Equal(new TimeValue(12, 0), TimeValue.From12Hour(12, 0, 0, pm: true));
        Assert.Equal(new TimeValue(13, 30), TimeValue.From12Hour(1, 30, 0, pm: true));
        Assert.Equal(new TimeValue(11, 5, 7), TimeValue.From12Hour(11, 5, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeValue.From12Hour(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeValue.From12Hour(13, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TimeValue.From12Hour(12, 60));
    }

    [Fact]
    public void To12HourString_formats_without_a_leading_zero_on_the_hour()
    {
        Assert.Equal("1:05 PM", new TimeValue(13, 5).To12HourString());
        Assert.Equal("12:00 AM", new TimeValue(0, 0).To12HourString());
        Assert.Equal("12:00 PM", new TimeValue(12, 0).To12HourString());
        Assert.Equal("9:05:07 AM", new TimeValue(9, 5, 7).To12HourString());
        Assert.Equal("11:59 PM", new TimeValue(23, 59).To12HourString());
        Assert.Equal("9:05 AM", TimeValue.Parse("09:05").To12HourString());
        // To12Hour is the alias of To12HourString.
        Assert.Equal(new TimeValue(13, 5).To12HourString(), new TimeValue(13, 5).To12Hour());
    }

    [Fact]
    public void Equality_and_comparison_follow_the_time_of_day()
    {
        var morning = new TimeValue(9, 30);
        var same = new TimeValue(9, 30, 0);
        var laterMinute = new TimeValue(9, 31);
        var laterSecond = new TimeValue(9, 30, 1);

        Assert.True(morning == same);
        Assert.False(morning != same);
        Assert.True(morning.Equals(same));
        Assert.True(morning.Equals((object)same));
        Assert.Equal(morning.GetHashCode(), same.GetHashCode());
        Assert.True(morning < laterSecond);
        Assert.True(morning < laterMinute);
        Assert.True(laterMinute > morning);
        Assert.True(morning <= same);
        Assert.True(morning >= same);
        Assert.True(morning.CompareTo(laterMinute) < 0);
        Assert.Equal(0, morning.CompareTo(same));
        Assert.False(morning.Equals(null));
        Assert.Equal(9 * 3600 + 30 * 60, morning.TotalSeconds);
    }
}
