using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// An unstyled separator between groups of content. Decorative separators are hidden from
/// assistive technology; the rest get <c>role="separator"</c> and an orientation.
/// </summary>
/// <remarks>
/// Deviations from Kobalte: Kobalte defaults to an <c>&lt;hr&gt;</c> with no role (an
/// <c>&lt;hr&gt;</c>'s implicit separator semantics need none) and only publishes
/// <c>aria-orientation</c> when vertical. Here the element is always a <c>&lt;div&gt;</c>
/// (no <c>as</c> polymorphism, library-wide v1 decision), a non-decorative separator gets
/// an explicit <c>role="separator"</c>, and <c>aria-orientation</c> is always published
/// for non-decorative separators (either <c>"horizontal"</c> or <c>"vertical"</c>).
/// </remarks>
public sealed class Separator : Component
{
    /// <summary><c>horizontal</c> (the default) or <c>vertical</c>.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>Hides the separator from assistive technology.</summary>
    public bool Decorative { get; set; }

    protected override Node Build() =>
        Div(
            Attr("role", Decorative ? "none" : "separator"),
            // role="none" drops the separator semantics but keeps the element in the
            // accessibility tree; a decorative separator must be hidden altogether.
            Attr("aria-hidden", () => Decorative ? "true" : null),
            Attr("aria-orientation", () => Decorative ? null : Orientation),
            DataState.Orientation(Orientation),
            Part.Slot("separator"),
            Splat(Attributes));
}
