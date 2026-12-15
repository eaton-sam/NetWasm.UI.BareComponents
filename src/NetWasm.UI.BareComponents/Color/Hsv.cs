using System;

namespace NetWasm.UI.BareComponents.Color;

/// <summary>
/// A color in HSV (hue/saturation/value) space: hue in degrees, saturation and value
/// as percents. Modeled on the HSV view of Kobalte's colors (which it carries as
/// <c>hsb</c>); kept as a plain value next to <see cref="ColorValue"/> rather than a
/// second color type, so conversions always meet in RGB.
/// </summary>
/// <remarks>
/// The constructor <em>normalizes</em> instead of throwing: the hue wraps modulo 360
/// into <c>0..359.999…</c> (<c>360</c> becomes <c>0</c>, <c>-30</c> becomes <c>330</c>;
/// NaN becomes <c>0</c>), and saturation/value clamp into <c>0..100</c> (NaN becomes
/// <c>0</c>, infinities clamp to the nearer end). <c>default(Hsv)</c> is black
/// (hue/saturation/value all zero).
/// </remarks>
public readonly struct Hsv : IEquatable<Hsv>
{
    /// <summary>Creates an HSV color, normalizing the hue by wrapping and clamping saturation/value (see the type remarks).</summary>
    /// <param name="hue">The hue in degrees (any value; wrapped into <c>0..360</c>, with <c>360</c> itself becoming <c>0</c>).</param>
    /// <param name="saturation">The saturation percent, <c>0..100</c> after clamping.</param>
    /// <param name="value">The brightness/value percent, <c>0..100</c> after clamping.</param>
    public Hsv(double hue, double saturation, double value)
    {
        Hue = ColorValue.NormalizeHue(hue);
        Saturation = ColorValue.ClampPercent(saturation);
        Value = ColorValue.ClampPercent(value);
    }

    /// <summary>The hue in degrees, <c>0..360</c> (never exactly <c>360</c> after normalization; <c>360</c> wraps to <c>0</c>).</summary>
    public double Hue { get; }

    /// <summary>The saturation percent, <c>0..100</c>.</summary>
    public double Saturation { get; }

    /// <summary>The brightness/value percent, <c>0..100</c>.</summary>
    public double Value { get; }

    /// <summary>
    /// This HSV color as an opaque-or-given-alpha <see cref="ColorValue"/> (the standard
    /// sector formula: chroma from value × saturation, the second component from the hue
    /// sector, then each component shifted by <c>value − chroma</c> and rounded to a byte).
    /// </summary>
    /// <param name="alpha">The alpha to carry over, <c>0..1</c> after clamping. <c>1</c> (opaque) by default.</param>
    /// <returns>The corresponding RGB color.</returns>
    public ColorValue ToColorValue(double alpha = 1.0)
    {
        var saturation = Saturation / 100.0;
        var value = Value / 100.0;
        var chroma = value * saturation;
        var sector = Hue / 60.0;
        var second = chroma * (1 - Math.Abs(sector % 2 - 1));
        double red = 0, green = 0, blue = 0;
        if (sector < 1) { red = chroma; green = second; }
        else if (sector < 2) { red = second; green = chroma; }
        else if (sector < 3) { green = chroma; blue = second; }
        else if (sector < 4) { green = second; blue = chroma; }
        else if (sector < 5) { red = second; blue = chroma; }
        else { red = chroma; blue = second; }

        var offset = value - chroma;
        return new ColorValue(
            ColorValue.ByteFromFraction(red + offset),
            ColorValue.ByteFromFraction(green + offset),
            ColorValue.ByteFromFraction(blue + offset),
            alpha);
    }

    /// <summary>The CSS form <c>hsv(h, s%, v%)</c> with whole-number components (rounded, ASCII digits, no culture). Display only; the parser does not read it back.</summary>
    /// <returns>The <c>hsv(...)</c> text.</returns>
    public override string ToString() =>
        "hsv(" + ColorValue.FormatInt(ColorValue.RoundToInt(Hue)) + ", "
        + ColorValue.FormatInt(ColorValue.RoundToInt(Saturation)) + "%, "
        + ColorValue.FormatInt(ColorValue.RoundToInt(Value)) + "%)";

    /// <summary>Whether the two HSV colors have exactly the same hue, saturation and value.</summary>
    /// <param name="other">The color to compare with.</param>
    public bool Equals(Hsv other) => Hue.Equals(other.Hue) && Saturation.Equals(other.Saturation) && Value.Equals(other.Value);

    /// <summary>Whether <paramref name="obj"/> is an <see cref="Hsv"/> equal to this one.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is Hsv other && Equals(other);

    /// <summary>A hash of the hue/saturation/value fields.</summary>
    public override int GetHashCode() => (Hue.GetHashCode() * 31 + Saturation.GetHashCode()) * 31 + Value.GetHashCode();

    /// <summary>Whether the two HSV colors are exactly equal.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator ==(Hsv left, Hsv right) => left.Equals(right);

    /// <summary>Whether the two HSV colors differ.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator !=(Hsv left, Hsv right) => !left.Equals(right);
}
