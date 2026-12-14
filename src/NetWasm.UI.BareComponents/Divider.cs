using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// A thin line that groups content in lists and layouts, optionally with content
/// (for example the word "OR"): a <c>&lt;div role="separator"&gt;</c>. Modeled on Kobalte's
/// <c>Divider.Root</c>. This is the legacy separator — prefer the newer
/// <see cref="Separator"/> for new code; both are kept, as in Kobalte.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Orientation"/> is published as <c>data-orientation</c> always, and as
/// <c>aria-orientation="vertical"</c> only while vertical (horizontal is the implicit
/// ARIA default, so Kobalte omits it). Our <see cref="Separator"/> publishes
/// <c>aria-orientation</c> always; keep that difference in mind when swapping the two.
/// <see cref="Inset"/> is published as <c>data-inset</c> only while set (for example
/// <c>"none"</c>, <c>"context"</c>, or any caller value), so consuming CSS can shrink or
/// stretch the line based on the orientation.
/// </para>
/// <para>
/// Deviation from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision) — the
/// divider is always a <c>&lt;div&gt;</c> with <c>role="separator"</c>, never an
/// <c>&lt;hr&gt;</c> (Kobalte omits the role on an <c>&lt;hr&gt;</c>, which carries it
/// implicitly). The role can still be overridden through the caller's attributes, which
/// are splatted after the component's own.
/// </para>
/// </remarks>
public sealed class Divider : Component
{
    /// <summary><c>horizontal</c> (the default) or <c>vertical</c>. Published as <c>data-orientation</c>.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>
    /// How much the line is shrunk or stretched based on the orientation, published as
    /// <c>data-inset</c> while set (for example <c>"none"</c> or <c>"context"</c>).
    /// Null (the default) publishes no <c>data-inset</c>.
    /// </summary>
    public string? Inset { get; set; }

    /// <summary>Optional content on the line (for example <c>OR</c>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Div(
            Attr("role", "separator"),
            Attr("aria-orientation", () => Orientation == "vertical" ? "vertical" : null),
            DataState.Orientation(Orientation),
            Attr("data-inset", () => Inset),
            Part.Slot("divider"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}
