using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// A span that presents one color (modeled on Kobalte's <c>ColorSwatch.Root</c>): it
/// publishes the color as <c>data-color</c> (hex) and, while the color is translucent,
/// <c>data-alpha</c>, plus the two CSS custom properties a design system styles a
/// swatch from: <c>--nwui-color</c> (the CSS string) and <c>--nwui-color-alpha</c>,
/// through a functional inline style, exactly like the slider's position variables. No
/// visual property beyond those custom properties is set (in particular no
/// <c>background-color</c>), so the swatch's look stays entirely the consumer's CSS;
/// <c>data-checkerboard=""</c> (while <see cref="Checkerboard"/>) is the hint to draw
/// a transparency checkerboard behind a translucent fill.
/// </summary>
/// <remarks>
/// <para>
/// With no <see cref="Color"/> the swatch publishes no <c>data-color</c>/<c>data-alpha</c>
/// and the custom properties read as transparent (<c>--nwui-color:transparent</c>,
/// <c>--nwui-color-alpha:0</c>), matching Kobalte's transparent fallback instead of
/// warning. The color is a <see cref="Prop{T}"/> (like <see cref="Progress.Value"/>),
/// so a signal-driven <see cref="Color"/> updates the published state reactively; a
/// plain value works too through the implicit conversion.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the
/// swatch is always a <c>&lt;span&gt;</c>; the accessible name is the color's CSS string
/// (<c>"Transparent"</c> while the alpha is 0 or no color is given) instead of Kobalte's
/// Intl color name (<c>"vibrant Red"</c>), because there is no Intl/color-name data here;
/// the swatch publishes <c>role="img"</c> with that default <c>aria-label</c>, and a caller
/// <c>aria-label</c> attribute still wins over it (for example <c>aria-label="Brand red"</c>),
/// as does surrounding text naming the color; no
/// <c>background-color</c>/<c>forced-color-adjust</c> inline style; only the custom
/// properties above, and inside a <see cref="ColorSwatchPickerItem"/> a swatch with no
/// <see cref="Color"/> of its own inherits the item's color (Kobalte's nested-swatch
/// pattern: an explicit <see cref="Color"/> always wins). Caller attributes are splatted
/// after the component's own, so a caller <c>style</c> joins the custom properties
/// instead of replacing them.
/// </para>
/// </remarks>
public sealed class ColorSwatch : Component
{
    /// <summary>
    /// The presented color, or null for no color (transparent). A <see cref="Prop{T}"/>
    /// so it can be a constant or follow a signal from the parent.
    /// </summary>
    public Prop<ColorValue?> Color { get; set; }

    /// <summary>
    /// Whether the swatch hints at a transparency checkerboard. Publishes
    /// <c>data-checkerboard=""</c> while true (the drawing itself is consumer CSS, for
    /// example a conic-gradient behind <c>var(--nwui-color)</c>). A <see cref="Prop{T}"/>
    /// so it can follow a signal.
    /// </summary>
    public Prop<bool> Checkerboard { get; set; } = false;

    /// <summary>The swatch's content (usually none, or a visually-hidden name for the color).</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>The <c>data-color</c> value for a color: hex with the alpha byte while translucent, without it while opaque.</summary>
    /// <param name="color">The color.</param>
    internal static string DataColor(ColorValue color) =>
        color.Alpha < 1.0 ? color.ToHex(includeAlpha: true) : color.ToHex();

    /// <summary>The functional inline style: <c>--nwui-color</c> and <c>--nwui-color-alpha</c> for a color, the transparent defaults for none.</summary>
    /// <param name="color">The color, or null.</param>
    internal static string StyleText(ColorValue? color) =>
        color.HasValue
            ? "--nwui-color:" + color.Value.ToCssString() + ";--nwui-color-alpha:" + ColorValue.FormatAlpha(color.Value.Alpha)
            : "--nwui-color:transparent;--nwui-color-alpha:0";

    protected override Node Build()
    {
        var colorProp = Color;
        var checkerboardProp = Checkerboard;
        // A swatch nested in a swatch-picker item with no color of its own inherits the
        // item's color (Kobalte's pattern); an explicit Color always wins.
        var hasItem = ColorSwatchPickerItemState.Context.TryUse(out var itemState);
        ColorValue? Effective() => colorProp.Value ?? (hasItem ? itemState!.Color : null);
        return Span(
            Part.Slot("color-swatch"),
            Attr("role", "img"),
            Attr("aria-label", () =>
            {
                var effective = Effective();
                return effective.HasValue && effective.Value.Alpha != 0.0 ? effective.Value.ToCssString() : "Transparent";
            }),
            Attr("data-color", () =>
            {
                var effective = Effective();
                return effective.HasValue ? DataColor(effective.Value) : null;
            }),
            Attr("data-alpha", () =>
            {
                var effective = Effective();
                return effective.HasValue && effective.Value.Alpha < 1.0 ? ColorValue.FormatAlpha(effective.Value.Alpha) : null;
            }),
            Attr("data-checkerboard", () => checkerboardProp.Value ? "" : null),
            Splat(new Content[]
            {
                Style(() => StyleText(Effective())),
                Splat(Attributes),
            }),
            ChildContent is null ? Spread() : ChildContent);
    }
}
