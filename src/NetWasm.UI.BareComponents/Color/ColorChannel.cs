namespace NetWasm.UI.BareComponents.Color;

/// <summary>
/// One editable channel of a color, as addressed by the color channel field (and later
/// the color area/slider/wheel). The numeric domain of a channel is its displayed
/// domain: red/green/blue are bytes (<c>0..255</c>), hue is degrees (<c>0..360</c>,
/// wrapping to <c>0</c>), saturation and lightness are percents (<c>0..100</c>, the HSL
/// saturation/lightness; this library has no HSV saturation channel), and alpha is a
/// percent (<c>0..100</c>, <c>100</c> being opaque).
/// </summary>
public enum ColorChannel
{
    /// <summary>The red byte channel (<c>0..255</c>).</summary>
    Red,

    /// <summary>The green byte channel (<c>0..255</c>).</summary>
    Green,

    /// <summary>The blue byte channel (<c>0..255</c>).</summary>
    Blue,

    /// <summary>The hue in degrees (<c>0..360</c>; <c>360</c> wraps to <c>0</c>).</summary>
    Hue,

    /// <summary>The HSL saturation percent (<c>0..100</c>).</summary>
    Saturation,

    /// <summary>The HSL lightness percent (<c>0..100</c>).</summary>
    Lightness,

    /// <summary>The alpha percent (<c>0..100</c>; <c>100</c> is opaque).</summary>
    Alpha,
}

/// <summary>
/// The fixed range, step and display formatting of a <see cref="ColorChannel"/> in its
/// displayed domain (see the enum remarks). Internal: the pure core's
/// <c>GetChannel</c>/<c>WithChannel</c> and the channel field both read it, so the
/// bounds live in exactly one place.
/// </summary>
internal static class ColorChannelInfo
{
    /// <summary>The channel's inclusive minimum in the displayed domain.</summary>
    /// <param name="channel">The channel.</param>
    public static double Min(ColorChannel channel) => 0;

    /// <summary>The channel's inclusive maximum in the displayed domain.</summary>
    /// <param name="channel">The channel.</param>
    public static double Max(ColorChannel channel)
    {
        switch (channel)
        {
            case ColorChannel.Red:
            case ColorChannel.Green:
            case ColorChannel.Blue:
                return 255;
            case ColorChannel.Hue:
                return 360;
            default:
                return 100;
        }
    }

    /// <summary>The channel's increment step in the displayed domain (1 for every channel: one byte, one degree, or one percent).</summary>
    /// <param name="channel">The channel.</param>
    public static double Step(ColorChannel channel) => 1;

    /// <summary>The channel's page-key step in the displayed domain (ten steps).</summary>
    /// <param name="channel">The channel.</param>
    public static double LargeStep(ColorChannel channel) => 10;

    /// <summary>The channel's lowercase <c>data-channel</c> name (<c>"red"</c>, <c>"hue"</c>, …).</summary>
    /// <param name="channel">The channel.</param>
    public static string Name(ColorChannel channel)
    {
        switch (channel)
        {
            case ColorChannel.Red: return "red";
            case ColorChannel.Green: return "green";
            case ColorChannel.Blue: return "blue";
            case ColorChannel.Hue: return "hue";
            case ColorChannel.Saturation: return "saturation";
            case ColorChannel.Lightness: return "lightness";
            default: return "alpha";
        }
    }

    /// <summary>
    /// Whether the channel is shown as a percent (<c>"50%"</c> for saturation, lightness
    /// and alpha). Hue is shown with a degree suffix (<c>"120°"</c>) instead; the RGB
    /// channels are plain integers.
    /// </summary>
    /// <param name="channel">The channel.</param>
    public static bool IsPercent(ColorChannel channel) =>
        channel == ColorChannel.Saturation || channel == ColorChannel.Lightness || channel == ColorChannel.Alpha;

    /// <summary>
    /// Formats a displayed-domain value for the channel: the value rounded to a whole
    /// unit (the step is 1 everywhere), with a <c>%</c> suffix for percent channels and
    /// a <c>°</c> suffix for hue, none for the RGB channels.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <param name="value">The displayed-domain value.</param>
    public static string Format(ColorChannel channel, double value)
    {
        var text = ColorValue.FormatInt((int)System.Math.Round(value, System.MidpointRounding.AwayFromZero));
        if (IsPercent(channel)) return text + "%";
        if (channel == ColorChannel.Hue) return text + "\u00B0";
        return text;
    }

    /// <summary>
    /// Normalizes a displayed-domain value for a commit: NaN counts as the minimum,
    /// the value is clamped to [<see cref="Min(ColorChannel)"/>, <see cref="Max(ColorChannel)"/>]
    /// and rounded to the channel's whole-unit step (hue <c>360</c> stays <c>360</c>
    /// here and wraps to <c>0</c> only when it is stored on a color (see
    /// <see cref="ColorValue.WithChannel(ColorChannel, double)"/>).
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <param name="value">The value to normalize.</param>
    public static double Normalize(ColorChannel channel, double value)
    {
        if (double.IsNaN(value)) value = Min(channel);
        if (value < Min(channel)) value = Min(channel);
        if (value > Max(channel)) value = Max(channel);
        return System.Math.Round(value, System.MidpointRounding.AwayFromZero);
    }
}
