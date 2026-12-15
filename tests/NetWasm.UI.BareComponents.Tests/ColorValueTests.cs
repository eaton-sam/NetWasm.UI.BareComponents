using System;
using NetWasm.UI.BareComponents.Color;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the pure <see cref="ColorValue"/> core independently of the UI: hex/functional
/// parsing in every accepted form, invalid input, HSV/HSL conversions (round-trips
/// within a byte), formatting, alpha clamping, channel access, and WCAG
/// luminance/contrast — all without any culture involvement.
/// </summary>
public class ColorValueTests
{
    private static void AssertClose(double expected, double actual, double tolerance) =>
        Assert.True(Math.Abs(expected - actual) <= tolerance, $"Expected {expected} +/- {tolerance}, got {actual}.");

    private static void AssertColorClose(ColorValue expected, ColorValue actual)
    {
        Assert.True(Math.Abs(expected.Red - actual.Red) <= 1, $"Red: expected {expected.Red}, got {actual.Red}.");
        Assert.True(Math.Abs(expected.Green - actual.Green) <= 1, $"Green: expected {expected.Green}, got {actual.Green}.");
        Assert.True(Math.Abs(expected.Blue - actual.Blue) <= 1, $"Blue: expected {expected.Blue}, got {actual.Blue}.");
        AssertClose(expected.Alpha, actual.Alpha, 1.0 / 255);
    }

    [Fact]
    public void The_constructor_stores_bytes_and_clamps_alpha()
    {
        var color = new ColorValue(255, 0, 128, 0.5);
        Assert.Equal(255, color.Red);
        Assert.Equal(0, color.Green);
        Assert.Equal(128, color.Blue);
        Assert.Equal(0.5, color.Alpha);

        Assert.Equal(0, new ColorValue(0, 0, 0, -1).Alpha);
        Assert.Equal(1, new ColorValue(0, 0, 0, 2).Alpha);
        Assert.Equal(1, new ColorValue(0, 0, 0, double.NaN).Alpha);
        Assert.Equal(0, new ColorValue(0, 0, 0, double.NegativeInfinity).Alpha);
        Assert.Equal(1, new ColorValue(0, 0, 0, double.PositiveInfinity).Alpha);
        Assert.Equal(1, new ColorValue(1, 2, 3).Alpha);

        Assert.Equal(new ColorValue(0, 0, 0, 0), default(ColorValue));
        Assert.Equal(ColorValue.Transparent, default(ColorValue));
        Assert.Equal(new ColorValue(0, 0, 0, 1), ColorValue.Black);
        Assert.Equal(new ColorValue(255, 255, 255, 1), ColorValue.White);
    }

    [Fact]
    public void Equality_and_hash_follow_the_channels()
    {
        var a = new ColorValue(51, 102, 153, 0.75);
        var same = new ColorValue(51, 102, 153, 0.75);
        Assert.True(a == same);
        Assert.False(a != same);
        Assert.True(a.Equals(same));
        Assert.True(a.Equals((object)same));
        Assert.Equal(a.GetHashCode(), same.GetHashCode());
        Assert.True(a != new ColorValue(50, 102, 153, 0.75));
        Assert.True(a != new ColorValue(51, 102, 153, 0.5));
        Assert.False(a.Equals(null));
        Assert.False(a.Equals("#336699"));
        Assert.Equal(new ColorValue(1, 2, 3, 0.25).WithAlpha(0.5), new ColorValue(1, 2, 3, 0.5));
        Assert.Equal(1, new ColorValue(1, 2, 3, 0.5).WithAlpha(9).Alpha);
    }

    [Theory]
    // Hex: short, long, alpha forms, case-insensitivity, surrounding spaces.
    [InlineData("#f00", 255, 0, 0, 1.0)]
    [InlineData("#F00", 255, 0, 0, 1.0)]
    [InlineData("#0f08", 0, 255, 0, 8 * 17 / 255.0)]
    [InlineData("#ff0000", 255, 0, 0, 1.0)]
    [InlineData("#336699", 51, 102, 153, 1.0)]
    [InlineData("#33669980", 51, 102, 153, 128 / 255.0)]
    [InlineData("  #00FF00  ", 0, 255, 0, 1.0)]
    // Functional RGB.
    [InlineData("rgb(255, 0, 0)", 255, 0, 0, 1.0)]
    [InlineData("RGB( 1 , 2 , 3 )", 1, 2, 3, 1.0)]
    [InlineData("rgba(255, 0, 0, 0.5)", 255, 0, 0, 0.5)]
    [InlineData("rgba(255, 0, 0, 50%)", 255, 0, 0, 0.5)]
    [InlineData("rgb(255, 0, 0, 0.25)", 255, 0, 0, 0.25)]
    [InlineData("rgb(100%, 0%, 50%)", 255, 0, 128, 1.0)]
    [InlineData("rgb(.5, 0, 0)", 1, 0, 0, 1.0)]
    // Functional HSL (hue wraps, deg suffix allowed, alpha percent allowed).
    [InlineData("hsl(0, 100%, 50%)", 255, 0, 0, 1.0)]
    [InlineData("hsl(120, 100%, 25%)", 0, 128, 0, 1.0)]
    [InlineData("hsl(240, 100%, 50%)", 0, 0, 255, 1.0)]
    [InlineData("hsla(0, 100%, 50%, 0.25)", 255, 0, 0, 0.25)]
    [InlineData("hsl(360, 100%, 50%)", 255, 0, 0, 1.0)]
    [InlineData("hsl(720, 100%, 50%)", 255, 0, 0, 1.0)]
    [InlineData("hsl(-120, 100%, 50%)", 0, 0, 255, 1.0)]
    [InlineData("hsl(120deg, 100%, 50%)", 0, 255, 0, 1.0)]
    [InlineData("HSL( 210 , 50% , 40% )", 51, 102, 153, 1.0)]
    public void TryParse_accepts_every_documented_form(string text, byte red, byte green, byte blue, double alpha)
    {
        Assert.True(ColorValue.TryParse(text, out var parsed), text);
        Assert.Equal(red, parsed.Red);
        Assert.Equal(green, parsed.Green);
        Assert.Equal(blue, parsed.Blue);
        AssertClose(alpha, parsed.Alpha, 1e-9);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("red")]
    [InlineData("#ff")]
    [InlineData("#fffff")]
    [InlineData("#1234567")]
    [InlineData("#gggggg")]
    [InlineData("#12g")]
    [InlineData("#")]
    [InlineData("rgb(256, 0, 0)")]
    [InlineData("rgb(-1, 0, 0)")]
    [InlineData("rgb(255, 0)")]
    [InlineData("rgb(255, 0, 0, 0.5, 1)")]
    [InlineData("rgb(255 0 0)")]
    [InlineData("rgb(255, 0, 0")]
    [InlineData("rgb(255, 0, 0) trailing")]
    [InlineData("rgb(a, b, c)")]
    [InlineData("rgb(, 0, 0)")]
    [InlineData("rgb(255,, 0)")]
    [InlineData("rgba(0, 0, 0, 1.5)")]
    [InlineData("rgba(0, 0, 0, -0.1)")]
    [InlineData("rgba(0, 0, 0, 101%)")]
    [InlineData("hsl(0, 100, 50)")]
    [InlineData("hsl(0, 101%, 50%)")]
    [InlineData("hsl(0, 100%, -1%)")]
    [InlineData("hsl(0%, 100%, 50%)")]
    [InlineData("hsl(0, 100%)")]
    [InlineData("hsl(0; 100%; 50%)")]
    [InlineData("hsla(0, 100%, 50%, 2)")]
    [InlineData("hsv(0, 100%, 50%)")]
    [InlineData("rgb(1e2, 0, 0)")]
    public void TryParse_rejects_anything_else(string? text)
    {
        Assert.False(ColorValue.TryParse(text, out var parsed), text);
        Assert.Equal(default, parsed);
    }

    [Fact]
    public void Parse_throws_format_for_bad_text_and_argument_null_for_null()
    {
        Assert.Throws<FormatException>(() => ColorValue.Parse("chartreuse"));
        Assert.Throws<FormatException>(() => ColorValue.Parse("rgb(999, 0, 0)"));
        Assert.Throws<ArgumentNullException>(() => ColorValue.Parse(null!));
        Assert.Equal(ColorValue.Black, ColorValue.Parse("#000000"));
    }

    [Fact]
    public void Formatting_writes_hex_rgb_hsl_and_css_forms()
    {
        var red = new ColorValue(255, 0, 0, 1);
        Assert.Equal("#FF0000", red.ToHex());
        Assert.Equal("#FF0000FF", red.ToHex(includeAlpha: true));
        Assert.Equal("#FF000080", new ColorValue(255, 0, 0, 0.5).ToHex(includeAlpha: true));
        Assert.Equal("#336699", new ColorValue(51, 102, 153).ToHex());
        Assert.Equal("#000000", ColorValue.Black.ToHex());
        Assert.Equal("#00000000", ColorValue.Transparent.ToHex(includeAlpha: true));

        Assert.Equal("rgb(255, 0, 0)", red.ToRgbString());
        Assert.Equal("rgba(255, 0, 0, 0.5)", new ColorValue(255, 0, 0, 0.5).ToRgbString());
        Assert.Equal("rgba(255, 0, 0, 0.502)", new ColorValue(255, 0, 0, 128 / 255.0).ToRgbString());
        Assert.Equal("rgba(0, 0, 0, 0)", ColorValue.Transparent.ToRgbString());

        Assert.Equal("hsl(0, 100%, 50%)", red.ToHslString());
        Assert.Equal("hsla(0, 100%, 50%, 0.5)", new ColorValue(255, 0, 0, 0.5).ToHslString());
        Assert.Equal("hsl(210, 50%, 40%)", new ColorValue(51, 102, 153).ToHslString());

        Assert.Equal(red.ToRgbString(), red.ToCssString());
        Assert.Equal(red.ToCssString(), red.ToString());
    }

    [Fact]
    public void Hex_and_css_strings_round_trip()
    {
        var colors = new[]
        {
            new ColorValue(0, 0, 0, 1),
            new ColorValue(255, 255, 255, 1),
            new ColorValue(51, 102, 153, 1),
            new ColorValue(12, 34, 56, 128 / 255.0),
            new ColorValue(200, 100, 50, 0.25),
        };
        foreach (var color in colors)
        {
            AssertColorClose(color, ColorValue.Parse(color.ToHex(includeAlpha: true)));
            AssertColorClose(color, ColorValue.Parse(color.ToCssString()));
            AssertColorClose(color, ColorValue.Parse(color.ToHslString()));
            AssertColorClose(color, ColorValue.Parse(color.ToRgbString()));
        }
    }

    [Fact]
    public void Hsv_and_Hsl_accessors_match_the_reference_values()
    {
        var red = new ColorValue(255, 0, 0);
        Assert.Equal(new Hsv(0, 100, 100), red.Hsv);
        Assert.Equal(new Hsl(0, 100, 50), red.Hsl);

        var steel = new ColorValue(51, 102, 153);
        AssertClose(210, steel.Hsv.Hue, 1e-9);
        AssertClose(200.0 / 3, steel.Hsv.Saturation, 1e-9);
        AssertClose(60, steel.Hsv.Value, 1e-9);
        AssertClose(210, steel.Hsl.Hue, 1e-9);
        AssertClose(50, steel.Hsl.Saturation, 1e-9);
        AssertClose(40, steel.Hsl.Lightness, 1e-9);

        var darkGreen = new ColorValue(0, 128, 0);
        AssertClose(120, darkGreen.Hsl.Hue, 1e-9);
        AssertClose(100, darkGreen.Hsl.Saturation, 1e-9);
        AssertClose(25.098, darkGreen.Hsl.Lightness, 0.001);

        Assert.Equal(new Hsv(0, 0, 0), ColorValue.Black.Hsv);
        Assert.Equal(new Hsl(0, 0, 0), ColorValue.Black.Hsl);
        Assert.Equal(new Hsv(0, 0, 100), ColorValue.White.Hsv);
        Assert.Equal(new Hsl(0, 0, 100), ColorValue.White.Hsl);
    }

    [Fact]
    public void Hsv_and_Hsl_conversions_round_trip_within_a_byte()
    {
        var colors = new[]
        {
            new ColorValue(255, 0, 0, 1),
            new ColorValue(51, 102, 153, 0.75),
            new ColorValue(12, 200, 90, 0.4),
            new ColorValue(250, 250, 250, 1),
            new ColorValue(0, 0, 0, 0),
            new ColorValue(128, 128, 128, 0.5),
        };
        foreach (var color in colors)
        {
            AssertColorClose(color, ColorValue.FromHsv(color.Hsv, color.Alpha));
            AssertColorClose(color, ColorValue.FromHsl(color.Hsl, color.Alpha));
            AssertColorClose(color, color.Hsv.ToColorValue(color.Alpha));
            AssertColorClose(color, color.Hsl.ToColorValue(color.Alpha));
        }

        Assert.Equal(new ColorValue(255, 0, 0), new Hsv(0, 100, 100).ToColorValue());
        Assert.Equal(new ColorValue(0, 255, 0), new Hsv(120, 100, 100).ToColorValue());
        Assert.Equal(new ColorValue(0, 0, 255), new Hsl(240, 100, 50).ToColorValue());
        Assert.Equal(new ColorValue(128, 128, 128), new Hsl(0, 0, 50).ToColorValue());
        Assert.Equal(0.5, new Hsl(0, 100, 50).ToColorValue(0.5).Alpha);
    }

    [Fact]
    public void Hsv_and_Hsl_constructors_normalize_instead_of_throwing()
    {
        Assert.Equal(new Hsv(0, 100, 0), new Hsv(360, 150, -10));
        Assert.Equal(330, new Hsv(-30, 50, 50).Hue);
        Assert.Equal(0, new Hsv(double.NaN, double.NaN, double.NaN).Hue);
        Assert.Equal(0, new Hsv(10, double.NaN, 50).Saturation);
        Assert.Equal(100, new Hsl(0, double.PositiveInfinity, 50).Saturation);

        Assert.Equal(new Hsl(0, 100, 50), new Hsl(720, 100, 50));
        Assert.True(new Hsl(1, 2, 3) == new Hsl(1, 2, 3));
        Assert.True(new Hsl(1, 2, 3) != new Hsl(1, 2, 4));
        Assert.Equal(new Hsl(1, 2, 3).GetHashCode(), new Hsl(1, 2, 3).GetHashCode());
        Assert.False(new Hsv(1, 2, 3).Equals("hsv"));
        Assert.Equal("hsl(0, 100%, 50%)", new Hsl(0, 100, 50).ToString());
        Assert.Equal("hsv(0, 100%, 100%)", new Hsv(0, 100, 100).ToString());
    }

    [Fact]
    public void Concentrations_and_luminance_follow_wcag()
    {
        Assert.Equal(0, ColorValue.Black.Luminance);
        AssertClose(1, ColorValue.White.Luminance, 1e-12);
        AssertClose(0.2126, new ColorValue(255, 0, 0).Luminance, 1e-12);
        AssertClose(0.7152, new ColorValue(0, 255, 0).Luminance, 1e-12);
        AssertClose(0.0722, new ColorValue(0, 0, 255).Luminance, 1e-12);

        AssertClose(21, ColorValue.Black.Contrast(ColorValue.White), 1e-9);
        AssertClose(21, ColorValue.White.Contrast(ColorValue.Black), 1e-9);
        AssertClose(1, new ColorValue(51, 102, 153).Contrast(new ColorValue(51, 102, 153)), 1e-12);
        // Red on white: (1 + 0.05) / (0.2126 + 0.05).
        AssertClose(3.9985, new ColorValue(255, 0, 0).Contrast(ColorValue.White), 0.001);
        // Alpha does not change luminance.
        AssertClose(ColorValue.Black.Luminance, ColorValue.Transparent.Luminance, 1e-12);
    }

    [Fact]
    public void GetChannel_and_WithChannel_use_the_displayed_domain()
    {
        var color = new ColorValue(51, 102, 153, 0.75);
        Assert.Equal(51, color.GetChannel(ColorChannel.Red));
        Assert.Equal(102, color.GetChannel(ColorChannel.Green));
        Assert.Equal(153, color.GetChannel(ColorChannel.Blue));
        AssertClose(210, color.GetChannel(ColorChannel.Hue), 1e-9);
        AssertClose(50, color.GetChannel(ColorChannel.Saturation), 1e-9);
        AssertClose(40, color.GetChannel(ColorChannel.Lightness), 1e-9);
        AssertClose(75, color.GetChannel(ColorChannel.Alpha), 1e-9);

        Assert.Equal(new ColorValue(255, 102, 153, 0.75), color.WithChannel(ColorChannel.Red, 255));
        Assert.Equal(new ColorValue(51, 0, 153, 0.75), color.WithChannel(ColorChannel.Green, -5));
        Assert.Equal(new ColorValue(51, 102, 255, 0.75), color.WithChannel(ColorChannel.Blue, 999));
        Assert.Equal(new ColorValue(255, 0, 0, 1), new ColorValue(255, 0, 0).WithChannel(ColorChannel.Hue, 360));
        AssertClose(0, new ColorValue(255, 0, 0).WithChannel(ColorChannel.Hue, 360).GetChannel(ColorChannel.Hue), 1e-9);

        var saturated = color.WithChannel(ColorChannel.Saturation, 100);
        AssertClose(210, saturated.GetChannel(ColorChannel.Hue), 1e-9);
        AssertClose(100, saturated.GetChannel(ColorChannel.Saturation), 1e-9);
        AssertClose(40, saturated.GetChannel(ColorChannel.Lightness), 1e-9);

        Assert.Equal(0.25, color.WithChannel(ColorChannel.Alpha, 25).Alpha);
        Assert.Equal(1, color.WithChannel(ColorChannel.Alpha, 150).Alpha);
        Assert.Equal(0, color.WithChannel(ColorChannel.Alpha, -10).Alpha);
        Assert.Equal(0, color.WithChannel(ColorChannel.Red, double.NaN).Red);
    }
}
