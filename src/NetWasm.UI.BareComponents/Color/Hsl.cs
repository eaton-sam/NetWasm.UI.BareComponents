using System;

namespace NetWasm.UI.BareComponents.Color;

/// <summary>
/// A color in HSL (hue/saturation/lightness) space: hue in degrees, saturation and
/// lightness as percents. The HSL view Kobalte's <c>hsl(...)</c> strings and its
/// saturation/lightness channels use; kept as a plain value next to
/// <see cref="ColorValue"/> rather than a second color type, so conversions always
/// meet in RGB.
/// </summary>
/// <remarks>
/// The constructor <em>normalizes</em> instead of throwing: the hue wraps modulo 360
/// into <c>0..359.999…</c> (<c>360</c> becomes <c>0</c>, <c>-30</c> becomes <c>330</c>;
/// NaN becomes <c>0</c>), and saturation/lightness clamp into <c>0..100</c> (NaN becomes
/// <c>0</c>, infinities clamp to the nearer end). <c>default(Hsl)</c> is black
/// (hue/saturation/lightness all zero).
/// </remarks>
public readonly struct Hsl : IEquatable<Hsl>
{
    /// <summary>Creates an HSL color, normalizing the hue by wrapping and clamping saturation/lightness (see the type remarks).</summary>
    /// <param name="hue">The hue in degrees (any value; wrapped into <c>0..360</c>, with <c>360</c> itself becoming <c>0</c>).</param>
    /// <param name="saturation">The saturation percent, <c>0..100</c> after clamping.</param>
    /// <param name="lightness">The lightness percent, <c>0..100</c> after clamping.</param>
    public Hsl(double hue, double saturation, double lightness)
    {
        Hue = ColorValue.NormalizeHue(hue);
        Saturation = ColorValue.ClampPercent(saturation);
        Lightness = ColorValue.ClampPercent(lightness);
    }

    /// <summary>The hue in degrees, <c>0..360</c> (never exactly <c>360</c> after normalization; <c>360</c> wraps to <c>0</c>).</summary>
    public double Hue { get; }

    /// <summary>The saturation percent, <c>0..100</c>.</summary>
    public double Saturation { get; }

    /// <summary>The lightness percent, <c>0..100</c>.</summary>
    public double Lightness { get; }

    /// <summary>
    /// This HSL color as an opaque-or-given-alpha <see cref="ColorValue"/> (the standard
    /// sector formula: chroma from lightness × saturation, the second component from the
    /// hue sector, then each component shifted by <c>lightness − chroma/2</c> and rounded
    /// to a byte).
    /// </summary>
    /// <param name="alpha">The alpha to carry over, <c>0..1</c> after clamping. <c>1</c> (opaque) by default.</param>
    /// <returns>The corresponding RGB color.</returns>
    public ColorValue ToColorValue(double alpha = 1.0)
    {
        var saturation = Saturation / 100.0;
        var lightness = Lightness / 100.0;
        var chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        var sector = Hue / 60.0;
        var second = chroma * (1 - Math.Abs(sector % 2 - 1));
        double red = 0, green = 0, blue = 0;
        if (sector < 1) { red = chroma; green = second; }
        else if (sector < 2) { red = second; green = chroma; }
        else if (sector < 3) { green = chroma; blue = second; }
        else if (sector < 4) { green = second; blue = chroma; }
        else if (sector < 5) { red = second; blue = chroma; }
        else { red = chroma; blue = second; }

        var offset = lightness - chroma / 2;
        return new ColorValue(
            ColorValue.ByteFromFraction(red + offset),
            ColorValue.ByteFromFraction(green + offset),
            ColorValue.ByteFromFraction(blue + offset),
            alpha);
    }

    /// <summary>The CSS form <c>hsl(h, s%, l%)</c> with whole-number components (rounded, ASCII digits, no culture). This is the form <see cref="ColorValue.TryParse(string?, out ColorValue)"/> reads back (without alpha).</summary>
    /// <returns>The <c>hsl(...)</c> text.</returns>
    public override string ToString() =>
        "hsl(" + ColorValue.FormatInt(ColorValue.RoundToInt(Hue)) + ", "
        + ColorValue.FormatInt(ColorValue.RoundToInt(Saturation)) + "%, "
        + ColorValue.FormatInt(ColorValue.RoundToInt(Lightness)) + "%)";

    /// <summary>Whether the two HSL colors have exactly the same hue, saturation and lightness.</summary>
    /// <param name="other">The color to compare with.</param>
    public bool Equals(Hsl other) => Hue.Equals(other.Hue) && Saturation.Equals(other.Saturation) && Lightness.Equals(other.Lightness);

    /// <summary>Whether <paramref name="obj"/> is an <see cref="Hsl"/> equal to this one.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is Hsl other && Equals(other);

    /// <summary>A hash of the hue/saturation/lightness fields.</summary>
    public override int GetHashCode() => (Hue.GetHashCode() * 31 + Saturation.GetHashCode()) * 31 + Lightness.GetHashCode();

    /// <summary>Whether the two HSL colors are exactly equal.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator ==(Hsl left, Hsl right) => left.Equals(right);

    /// <summary>Whether the two HSL colors differ.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator !=(Hsl left, Hsl right) => !left.Equals(right);
}
