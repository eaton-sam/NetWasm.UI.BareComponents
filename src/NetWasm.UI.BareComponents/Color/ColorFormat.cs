namespace NetWasm.UI.BareComponents.Color;

/// <summary>
/// A text format a color can be displayed in (for example the normalized text a
/// <c>ColorField</c> shows after a commit). Parsing accepts every format regardless of
/// this choice; it only picks the display form.
/// </summary>
public enum ColorFormat
{
    /// <summary>Hex form: <c>#RRGGBB</c>, or <c>#RRGGBBAA</c> while the alpha is below 1.</summary>
    Hex,

    /// <summary><c>rgb(r, g, b)</c> form (<c>rgba(...)</c> while the alpha is below 1).</summary>
    Rgb,

    /// <summary><c>hsl(h, s%, l%)</c> form (<c>hsla(...)</c> while the alpha is below 1).</summary>
    Hsl,
}
