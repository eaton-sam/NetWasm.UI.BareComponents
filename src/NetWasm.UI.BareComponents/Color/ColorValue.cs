using System;

namespace NetWasm.UI.BareComponents.Color;

/// <summary>
/// An RGBA color: red/green/blue bytes plus an alpha in <c>0..1</c>. The pure color
/// core of the color components (modeled on the color values Kobalte carries from
/// <c>@solid-primitives/utils/colors</c>, reduced to culture-free primitives so nothing
/// here needs ICU data in the Wasm): HSL/HSV conversions, CSS/hex parsing and
/// formatting with an ASCII digit loop, and the WCAG relative-luminance/contrast
/// helpers.
/// </summary>
/// <remarks>
/// <para>
/// The constructor <em>clamps</em> the alpha into <c>0..1</c> (NaN counts as opaque,
/// <c>1</c>; infinities clamp to the nearer end) rather than throwing, because alpha
/// arrives from sliders and channel fields that already clamp their own domain. The
/// byte channels cannot be out of range by construction.
/// <c>default(ColorValue)</c> is fully transparent black (<c>0, 0, 0, 0</c>), <em>not</em>
/// opaque black: the <see cref="Black"/> constant is the opaque one. Prefer
/// <see cref="ColorValue?"/> for "no color yet" (the color field's empty state).
/// </para>
/// <para>
/// Parsing (<see cref="Parse(string)"/>/<see cref="TryParse(string?, out ColorValue)"/>)
/// accepts, case-insensitively and tolerating surrounding ASCII whitespace:
/// <c>#rgb</c>, <c>#rgba</c>, <c>#rrggbb</c>, <c>#rrggbbaa</c>, <c>rgb(r, g, b)</c>,
/// <c>rgba(r, g, b, a)</c>, <c>hsl(h, s%, l%)</c> and <c>hsla(h, s%, l%, a)</c> (the
/// <c>rgb</c>/<c>hsl</c> names also accept a fourth alpha component and vice versa, and
/// an alpha given as a percent is divided by 100). RGB components are numbers in
/// <c>0..255</c> (rounded to the nearest byte) or percents in <c>0..100%</c>; the hue
/// is any number (wrapped modulo 360, an optional <c>deg</c> suffix allowed); HSL
/// saturation/lightness <em>require</em> the <c>%</c> suffix and must lie in
/// <c>0..100</c>. Anything else (named colors, the space/slash CSS syntax, exponents,
/// out-of-range components) fails. No <c>Regex</c>, no culture tables, no
/// <c>double.Parse</c>.
/// </para>
/// <para>
/// Formatting is equally plain: <see cref="ToHex(bool)"/> writes uppercase hex (the
/// form Kobalte's hex strings use), <see cref="ToRgbString"/>/<see cref="ToHslString"/>
/// write whole-number components, and <see cref="ToCssString"/> is the functional
/// <c>rgb()</c>/<c>rgba()</c> form. Alpha is written with at most three decimal places
/// (<c>0.5</c>, <c>0.502</c> for a <c>0x80</c> hex alpha), so a CSS string round-trips
/// to within that precision, while the hex form round-trips exactly.
/// </para>
/// </remarks>
public readonly struct ColorValue : IEquatable<ColorValue>
{
    /// <summary>Creates a color from byte channels and an alpha clamped to <c>0..1</c> (NaN counts as opaque).</summary>
    /// <param name="red">The red byte, <c>0..255</c>.</param>
    /// <param name="green">The green byte, <c>0..255</c>.</param>
    /// <param name="blue">The blue byte, <c>0..255</c>.</param>
    /// <param name="alpha">The alpha, <c>0..1</c> after clamping (NaN counts as <c>1</c>). <c>1</c> (opaque) by default.</param>
    public ColorValue(byte red, byte green, byte blue, double alpha = 1.0)
    {
        Red = red;
        Green = green;
        Blue = blue;
        Alpha = ClampAlpha(alpha);
    }

    /// <summary>The red byte, <c>0..255</c>.</summary>
    public byte Red { get; }

    /// <summary>The green byte, <c>0..255</c>.</summary>
    public byte Green { get; }

    /// <summary>The blue byte, <c>0..255</c>.</summary>
    public byte Blue { get; }

    /// <summary>The alpha, <c>0..1</c> (<c>1</c> is opaque, <c>0</c> fully transparent).</summary>
    public double Alpha { get; }

    /// <summary>Opaque black (<c>#000000</c>).</summary>
    public static ColorValue Black => new(0, 0, 0, 1.0);

    /// <summary>Opaque white (<c>#FFFFFF</c>).</summary>
    public static ColorValue White => new(255, 255, 255, 1.0);

    /// <summary>Fully transparent black (<c>#00000000</c>); also <c>default(ColorValue)</c>.</summary>
    public static ColorValue Transparent => new(0, 0, 0, 0.0);

    /// <summary>This color in HSV space (hue/saturation/value), computed from the normalized channels.</summary>
    public Hsv Hsv => ToHsv();

    /// <summary>This color in HSL space (hue/saturation/lightness), computed from the normalized channels.</summary>
    public Hsl Hsl => ToHsl();

    /// <summary>Creates the color for an <see cref="Color.Hsv"/> value (see <see cref="Hsv.ToColorValue(double)"/>).</summary>
    /// <param name="hsv">The HSV color.</param>
    /// <param name="alpha">The alpha to carry over, <c>0..1</c> after clamping. <c>1</c> by default.</param>
    /// <returns>The corresponding RGB color.</returns>
    public static ColorValue FromHsv(Hsv hsv, double alpha = 1.0) => hsv.ToColorValue(alpha);

    /// <summary>Creates the color for an <see cref="Color.Hsl"/> value (see <see cref="Hsl.ToColorValue(double)"/>).</summary>
    /// <param name="hsl">The HSL color.</param>
    /// <param name="alpha">The alpha to carry over, <c>0..1</c> after clamping. <c>1</c> by default.</param>
    /// <returns>The corresponding RGB color.</returns>
    public static ColorValue FromHsl(Hsl hsl, double alpha = 1.0) => hsl.ToColorValue(alpha);

    /// <summary>This color with a different alpha (clamped to <c>0..1</c>, NaN counting as opaque).</summary>
    /// <param name="alpha">The new alpha.</param>
    /// <returns>The new color.</returns>
    public ColorValue WithAlpha(double alpha) => new(Red, Green, Blue, alpha);

    /// <summary>
    /// One channel of this color in its displayed domain (see <see cref="ColorChannel"/>:
    /// RGB bytes, hue degrees, HSL saturation/lightness percents, alpha percent), so a
    /// channel field can read the value it shows without knowing the conversion.
    /// </summary>
    /// <param name="channel">The channel to read.</param>
    /// <returns>The channel value in the displayed domain.</returns>
    public double GetChannel(ColorChannel channel)
    {
        switch (channel)
        {
            case ColorChannel.Red: return Red;
            case ColorChannel.Green: return Green;
            case ColorChannel.Blue: return Blue;
            case ColorChannel.Hue: return Hsl.Hue;
            case ColorChannel.Saturation: return Hsl.Saturation;
            case ColorChannel.Lightness: return Hsl.Lightness;
            default: return Alpha * 100.0;
        }
    }

    /// <summary>
    /// This color with one channel replaced by a displayed-domain value (see
    /// <see cref="GetChannel(ColorChannel)"/>): RGB values round to the nearest byte and
    /// clamp to <c>0..255</c>, hue wraps modulo 360 (<c>360</c> becomes <c>0</c>),
    /// saturation/lightness clamp to <c>0..100</c>, and alpha is a percent clamped to
    /// <c>0..100</c> then divided by 100. NaN counts as the channel minimum. HSL channel
    /// edits convert through HSL and back, so a byte can move by one on the round-trip.
    /// </summary>
    /// <param name="channel">The channel to replace.</param>
    /// <param name="value">The new value in the displayed domain.</param>
    /// <returns>The new color.</returns>
    public ColorValue WithChannel(ColorChannel channel, double value)
    {
        switch (channel)
        {
            case ColorChannel.Red:
                return new ColorValue(ClampByte(value), Green, Blue, Alpha);
            case ColorChannel.Green:
                return new ColorValue(Red, ClampByte(value), Blue, Alpha);
            case ColorChannel.Blue:
                return new ColorValue(Red, Green, ClampByte(value), Alpha);
            case ColorChannel.Hue:
                return new Hsl(value, Hsl.Saturation, Hsl.Lightness).ToColorValue(Alpha);
            case ColorChannel.Saturation:
                return new Hsl(Hsl.Hue, value, Hsl.Lightness).ToColorValue(Alpha);
            case ColorChannel.Lightness:
                return new Hsl(Hsl.Hue, Hsl.Saturation, value).ToColorValue(Alpha);
            default:
                return WithAlpha(ClampPercent(value) / 100.0);
        }
    }

    /// <summary>
    /// The WCAG relative luminance of this color (<c>0</c> for black, <c>1</c> for
    /// white): each byte channel is normalized, linearized (<c>c/12.92</c> below
    /// <c>0.03928</c>, else <c>((c+0.055)/1.055)^2.4</c>) and weighted
    /// <c>0.2126/0.7152/0.0722</c>. Alpha plays no part (WCAG contrast is defined for
    /// opaque colors).
    /// </summary>
    public double Luminance =>
        0.2126 * Linearize(Red) + 0.7152 * Linearize(Green) + 0.0722 * Linearize(Blue);

    /// <summary>
    /// The WCAG contrast ratio against <paramref name="other"/>: the lighter
    /// luminance plus <c>0.05</c>, over the darker plus <c>0.05</c> (so black against
    /// white is <c>21</c>, and a color against itself is <c>1</c>). Symmetric.
    /// </summary>
    /// <param name="other">The color to contrast with.</param>
    /// <returns>The contrast ratio, <c>1..21</c>.</returns>
    public double Contrast(ColorValue other)
    {
        var mine = Luminance;
        var theirs = other.Luminance;
        var lighter = mine > theirs ? mine : theirs;
        var darker = mine > theirs ? theirs : mine;
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>
    /// The hex form, <c>#RRGGBB</c> (uppercase digits, the form Kobalte's hex strings use),
    /// or <c>#RRGGBBAA</c> when <paramref name="includeAlpha"/> is set (the alpha byte is
    /// the alpha × 255, rounded).
    /// </summary>
    /// <param name="includeAlpha">Whether to append the alpha byte.</param>
    /// <returns>The hex text.</returns>
    public string ToHex(bool includeAlpha = false)
    {
        var chars = new char[includeAlpha ? 9 : 7];
        chars[0] = '#';
        WriteHex(chars, 1, Red);
        WriteHex(chars, 3, Green);
        WriteHex(chars, 5, Blue);
        if (includeAlpha) WriteHex(chars, 7, ByteFromFraction(Alpha));
        return new string(chars);
    }

    /// <summary>The functional RGB form: <c>rgb(r, g, b)</c> while opaque, else <c>rgba(r, g, b, a)</c> with the alpha from <see cref="FormatAlpha(double)"/>.</summary>
    /// <returns>The <c>rgb(...)</c>/<c>rgba(...)</c> text.</returns>
    public string ToRgbString()
    {
        var head = "rgb(" + FormatInt(Red) + ", " + FormatInt(Green) + ", " + FormatInt(Blue);
        return Alpha >= 1.0 ? head + ")" : "rgba(" + FormatInt(Red) + ", " + FormatInt(Green) + ", " + FormatInt(Blue) + ", " + FormatAlpha(Alpha) + ")";
    }

    /// <summary>The functional HSL form: <c>hsl(h, s%, l%)</c> while opaque, else <c>hsla(h, s%, l%, a)</c>, with whole-number components rounded (hue/saturation/lightness from <see cref="Hsl"/>).</summary>
    /// <returns>The <c>hsl(...)</c>/<c>hsla(...)</c> text.</returns>
    public string ToHslString()
    {
        var hsl = Hsl;
        var core = FormatInt(RoundToInt(hsl.Hue)) + ", " + FormatInt(RoundToInt(hsl.Saturation)) + "%, " + FormatInt(RoundToInt(hsl.Lightness)) + "%";
        return Alpha >= 1.0 ? "hsl(" + core + ")" : "hsla(" + core + ", " + FormatAlpha(Alpha) + ")";
    }

    /// <summary>The CSS string of this color: the <see cref="ToRgbString"/> form. This is what form submission and the swatch's <c>--nwui-color</c> variable carry.</summary>
    /// <returns>The CSS color text.</returns>
    public string ToCssString() => ToRgbString();

    /// <summary>The CSS string (<see cref="ToCssString()"/>).</summary>
    /// <returns>The CSS color text.</returns>
    public override string ToString() => ToCssString();

    /// <summary>
    /// Parses a color text (see the type remarks for the accepted forms).
    /// </summary>
    /// <param name="value">The color text.</param>
    /// <returns>The parsed color.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is not an accepted color form, or a component is out of range.</exception>
    public static ColorValue Parse(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (!TryParse(value, out var result))
        {
            throw new FormatException("Expected a CSS color ('#rgb', '#rrggbb', 'rgb(...)', 'rgba(...)', 'hsl(...)' or 'hsla(...)'), got '" + value + "'.");
        }

        return result;
    }

    /// <summary>
    /// Tries to parse a color text (see the type remarks for the accepted forms):
    /// hex forms need exactly 3, 4, 6 or 8 hex digits after <c>#</c>; functional forms
    /// need comma-separated components in range (HSL saturation/lightness <em>require</em>
    /// <c>%</c>). Surrounding ASCII whitespace is tolerated.
    /// </summary>
    /// <param name="value">The text to parse, or <see langword="null"/>.</param>
    /// <param name="result">The parsed color, or <c>default</c> (transparent black) when parsing failed.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParse(string? value, out ColorValue result)
    {
        result = default;
        if (value is null) return false;
        var text = TrimAscii(value);
        if (text.Length == 0) return false;
        return text[0] == '#' ? TryParseHex(text, out result) : TryParseFunctional(text, out result);
    }

    /// <summary>Whether the two colors have exactly the same bytes and alpha.</summary>
    /// <param name="other">The color to compare with.</param>
    public bool Equals(ColorValue other) =>
        Red == other.Red && Green == other.Green && Blue == other.Blue && Alpha.Equals(other.Alpha);

    /// <summary>Whether <paramref name="obj"/> is a <see cref="ColorValue"/> equal to this one.</summary>
    /// <param name="obj">The object to compare with.</param>
    public override bool Equals(object? obj) => obj is ColorValue other && Equals(other);

    /// <summary>A hash of the byte channels and alpha.</summary>
    public override int GetHashCode() => ((Red << 16) ^ (Green << 8) ^ Blue) * 31 ^ Alpha.GetHashCode();

    /// <summary>Whether the two colors are exactly equal.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator ==(ColorValue left, ColorValue right) => left.Equals(right);

    /// <summary>Whether the two colors differ.</summary>
    /// <param name="left">The first color.</param>
    /// <param name="right">The second color.</param>
    public static bool operator !=(ColorValue left, ColorValue right) => !left.Equals(right);

    /// <summary>Clamps an alpha into <c>0..1</c> (NaN counts as opaque, infinities clamp to the nearer end).</summary>
    /// <param name="alpha">The alpha to clamp.</param>
    internal static double ClampAlpha(double alpha)
    {
        if (double.IsNaN(alpha)) return 1.0;
        if (alpha < 0) return 0.0;
        if (alpha > 1) return 1.0;
        return alpha;
    }

    /// <summary>Clamps a percent into <c>0..100</c> (NaN counts as <c>0</c>, infinities clamp to the nearer end).</summary>
    /// <param name="percent">The percent to clamp.</param>
    internal static double ClampPercent(double percent)
    {
        if (double.IsNaN(percent)) return 0.0;
        if (percent < 0) return 0.0;
        if (percent > 100) return 100.0;
        return percent;
    }

    /// <summary>Wraps a hue in degrees into <c>0..360</c> (360 itself becomes 0; NaN becomes 0; infinities become 0).</summary>
    /// <param name="hue">The hue to wrap.</param>
    internal static double NormalizeHue(double hue)
    {
        if (double.IsNaN(hue) || double.IsInfinity(hue)) return 0.0;
        var wrapped = hue % 360.0;
        if (wrapped < 0) wrapped += 360.0;
        // A tiny negative residue can round back to exactly 360 after the addition.
        return wrapped >= 360.0 ? 0.0 : wrapped;
    }

    /// <summary>Rounds a <c>0..1</c> fraction (clamped first) to a byte, halves away from zero. NaN counts as 0.</summary>
    /// <param name="fraction">The fraction to convert.</param>
    internal static byte ByteFromFraction(double fraction)
    {
        if (double.IsNaN(fraction)) return 0;
        if (fraction <= 0) return 0;
        if (fraction >= 1) return 255;
        return (byte)Math.Round(fraction * 255.0, MidpointRounding.AwayFromZero);
    }

    /// <summary>Rounds a value to the nearest int, halves away from zero (NaN counts as 0).</summary>
    /// <param name="value">The value to round.</param>
    internal static int RoundToInt(double value) =>
        double.IsNaN(value) ? 0 : (int)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Formats an alpha for CSS text: clamped to <c>0..1</c>, rounded to three decimal
    /// places with trailing zeros trimmed (<c>"0"</c>, <c>"0.5"</c>, <c>"0.502"</c> for a
    /// <c>0x80</c> hex alpha, <c>"1"</c>): an ASCII digit loop, no culture tables.
    /// </summary>
    /// <param name="alpha">The alpha to format.</param>
    internal static string FormatAlpha(double alpha)
    {
        var thousandths = RoundToInt(ClampAlpha(alpha) * 1000.0);
        if (thousandths <= 0) return "0";
        if (thousandths >= 1000) return "1";
        var digits = new char[3];
        var remainder = thousandths;
        for (var i = 2; i >= 0; i--)
        {
            digits[i] = (char)('0' + remainder % 10);
            remainder /= 10;
        }

        var length = 3;
        while (length > 0 && digits[length - 1] == '0') length--;
        return "0." + new string(digits, 0, length);
    }

    /// <summary>Formats a non-negative int with an ASCII digit loop (no culture tables). Negative values keep their sign.</summary>
    /// <param name="value">The integer to format.</param>
    internal static string FormatInt(int value)
    {
        if (value == 0) return "0";
        var negative = value < 0;
        var remaining = negative ? -(long)value : value;
        var digits = new char[11];
        var at = digits.Length;
        while (remaining > 0)
        {
            digits[--at] = (char)('0' + (int)(remaining % 10));
            remaining /= 10;
        }

        if (negative) digits[--at] = '-';
        return new string(digits, at, digits.Length - at);
    }

    private Hsv ToHsv()
    {
        var red = Red / 255.0;
        var green = Green / 255.0;
        var blue = Blue / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var delta = max - min;
        var hue = Hue(red, green, blue, max, delta);
        var saturation = max == 0 ? 0 : delta / max * 100.0;
        return new Hsv(hue, saturation, max * 100.0);
    }

    private Hsl ToHsl()
    {
        var red = Red / 255.0;
        var green = Green / 255.0;
        var blue = Blue / 255.0;
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var delta = max - min;
        var lightness = (max + min) / 2;
        var saturation = delta == 0 ? 0 : delta / (1 - Math.Abs(2 * lightness - 1)) * 100.0;
        return new Hsl(Hue(red, green, blue, max, delta), saturation, lightness * 100.0);
    }

    private static double Hue(double red, double green, double blue, double max, double delta)
    {
        if (delta == 0) return 0;
        double degrees;
        if (max == red) degrees = 60 * (((green - blue) / delta) % 6);
        else if (max == green) degrees = 60 * ((blue - red) / delta + 2);
        else degrees = 60 * ((red - green) / delta + 4);
        return NormalizeHue(degrees);
    }

    private static double Linearize(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static byte ClampByte(double value)
    {
        if (double.IsNaN(value) || value <= 0) return 0;
        if (value >= 255) return 255;
        return (byte)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    private static void WriteHex(char[] chars, int at, byte value)
    {
        const string digits = "0123456789ABCDEF";
        chars[at] = digits[value >> 4];
        chars[at + 1] = digits[value & 15];
    }

    private static int HexValue(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        return -1;
    }

    private static bool TryParseHex(string text, out ColorValue result)
    {
        result = default;
        var digits = text.Length - 1;
        if (digits != 3 && digits != 4 && digits != 6 && digits != 8) return false;
        if (digits <= 4)
        {
            var r = HexValue(text[1]);
            var g = HexValue(text[2]);
            var b = HexValue(text[3]);
            if (r < 0 || g < 0 || b < 0) return false;
            var a = 1.0;
            if (digits == 4)
            {
                var alpha = HexValue(text[4]);
                if (alpha < 0) return false;
                a = alpha * 17 / 255.0;
            }

            result = new ColorValue((byte)(r * 17), (byte)(g * 17), (byte)(b * 17), a);
            return true;
        }

        if (!TryHexByte(text, 1, out var red)) return false;
        if (!TryHexByte(text, 3, out var green)) return false;
        if (!TryHexByte(text, 5, out var blue)) return false;
        byte alphaByte = 255;
        if (digits == 8 && !TryHexByte(text, 7, out alphaByte)) return false;
        result = new ColorValue(red, green, blue, alphaByte / 255.0);
        return true;
    }

    private static bool TryHexByte(string text, int at, out byte value)
    {
        var high = HexValue(text[at]);
        var low = HexValue(text[at + 1]);
        if (high < 0 || low < 0)
        {
            value = 0;
            return false;
        }

        value = (byte)(high * 16 + low);
        return true;
    }

    private static bool TryParseFunctional(string text, out ColorValue result)
    {
        result = default;
        var cursor = new Cursor(text);
        var nameStart = cursor.Index;
        while (!cursor.End && text[cursor.Index] != '(' && text[cursor.Index] > ' ')
        {
            cursor.Index++;
        }

        var nameLength = cursor.Index - nameStart;
        var isRgb = NameIs(text, nameStart, nameLength, "rgb") || NameIs(text, nameStart, nameLength, "rgba");
        var isHsl = NameIs(text, nameStart, nameLength, "hsl") || NameIs(text, nameStart, nameLength, "hsla");
        if (!isRgb && !isHsl) return false;
        cursor.SkipSpaces();
        if (!cursor.Expect('(')) return false;

        var values = new double[4];
        var percents = new bool[4];
        var count = 0;
        while (true)
        {
            if (count >= 4) return false;
            if (!cursor.TryNumber(out values[count], out percents[count])) return false;
            // The hue (first HSL component) may carry a `deg` suffix.
            if (isHsl && count == 0 && !percents[count]) cursor.TryConsumeDeg();
            count++;
            cursor.SkipSpaces();
            if (cursor.Expect(',')) continue;
            if (cursor.Expect(')')) break;
            return false;
        }

        if (!cursor.End || (count != 3 && count != 4)) return false;
        var alpha = 1.0;
        if (count == 4 && !TryAlpha(values[3], percents[3], out alpha)) return false;

        if (isRgb)
        {
            if (!TryRgbByte(values[0], percents[0], out var red)) return false;
            if (!TryRgbByte(values[1], percents[1], out var green)) return false;
            if (!TryRgbByte(values[2], percents[2], out var blue)) return false;
            result = new ColorValue(red, green, blue, alpha);
            return true;
        }

        if (percents[0]) return false;
        if (!percents[1] || !percents[2]) return false;
        if (values[1] < 0 || values[1] > 100 || values[2] < 0 || values[2] > 100) return false;
        result = new Hsl(values[0], values[1], values[2]).ToColorValue(alpha);
        return true;
    }

    private static bool TryRgbByte(double value, bool percent, out byte result)
    {
        result = 0;
        if (percent)
        {
            if (value < 0 || value > 100) return false;
            result = ByteFromFraction(value / 100.0);
            return true;
        }

        if (value < 0 || value > 255) return false;
        result = (byte)Math.Round(value, MidpointRounding.AwayFromZero);
        return true;
    }

    private static bool TryAlpha(double value, bool percent, out double alpha)
    {
        alpha = 1.0;
        if (percent)
        {
            if (value < 0 || value > 100) return false;
            alpha = value / 100.0;
            return true;
        }

        if (value < 0 || value > 1) return false;
        alpha = value;
        return true;
    }

    private static bool NameIs(string text, int start, int length, string name)
    {
        if (length != name.Length) return false;
        for (var i = 0; i < length; i++)
        {
            if (AsciiLower(text[start + i]) != name[i]) return false;
        }

        return true;
    }

    private static char AsciiLower(char c) => c >= 'A' && c <= 'Z' ? (char)(c + ('a' - 'A')) : c;

    /// <summary>Trims ASCII whitespace (characters up to space) from both ends with a plain loop; no culture tables.</summary>
    /// <param name="text">The text to trim.</param>
    internal static string TrimAscii(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && text[start] <= ' ') start++;
        while (end > start && text[end - 1] <= ' ') end--;
        if (start == 0 && end == text.Length) return text;
        return text.Substring(start, end - start);
    }

    /// <summary>A tiny forward cursor over a color string: spaces, separators and ASCII numbers, no allocations.</summary>
    private struct Cursor
    {
        private readonly string text;

        /// <summary>Creates the cursor at the start of <paramref name="text"/>.</summary>
        /// <param name="text">The (already trimmed) color text.</param>
        public Cursor(string text)
        {
            this.text = text;
            Index = 0;
        }

        /// <summary>The current offset.</summary>
        public int Index { get; set; }

        /// <summary>Whether the cursor passed the last character.</summary>
        public bool End => Index >= text.Length;

        /// <summary>Skips ASCII whitespace (characters up to space).</summary>
        public void SkipSpaces()
        {
            while (Index < text.Length && text[Index] <= ' ') Index++;
        }

        /// <summary>Consumes <paramref name="c"/> (after skipping spaces) when it is next.</summary>
        /// <param name="c">The character to consume.</param>
        public bool Expect(char c)
        {
            SkipSpaces();
            if (Index < text.Length && text[Index] == c)
            {
                Index++;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Consumes an optional <c>deg</c> suffix (any casing) directly after a hue
        /// number; anything else is left for the caller's separator check (and fails).
        /// </summary>
        public void TryConsumeDeg()
        {
            if (Index + 2 >= text.Length) return;
            if (AsciiLower(text[Index]) == 'd' && AsciiLower(text[Index + 1]) == 'e' && AsciiLower(text[Index + 2]) == 'g')
            {
                Index += 3;
            }
        }

        /// <summary>
        /// Parses an ASCII number (optional sign, digits, one optional decimal point)
        /// with an optional trailing <c>%</c>, starting after any spaces.
        /// </summary>
        /// <param name="value">The parsed value (sign applied), or 0 on failure.</param>
        /// <param name="percent">Whether a <c>%</c> suffix was consumed.</param>
        public bool TryNumber(out double value, out bool percent)
        {
            value = 0;
            percent = false;
            SkipSpaces();
            var negative = false;
            if (Index < text.Length && (text[Index] == '+' || text[Index] == '-'))
            {
                negative = text[Index] == '-';
                Index++;
            }

            var whole = 0.0;
            var any = false;
            while (Index < text.Length && text[Index] >= '0' && text[Index] <= '9')
            {
                whole = whole * 10 + (text[Index] - '0');
                Index++;
                any = true;
            }

            var fraction = 0.0;
            var scale = 1.0;
            if (Index < text.Length && text[Index] == '.')
            {
                Index++;
                while (Index < text.Length && text[Index] >= '0' && text[Index] <= '9')
                {
                    fraction = fraction * 10 + (text[Index] - '0');
                    scale *= 10;
                    Index++;
                    any = true;
                }
            }

            if (!any) return false;
            if (Index < text.Length && text[Index] == '%')
            {
                percent = true;
                Index++;
            }

            value = whole + fraction / scale;
            if (negative) value = -value;
            return true;
        }
    }
}
