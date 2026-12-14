using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// A loading placeholder: a <c>&lt;div aria-hidden="true"&gt;</c> the consumer sizes and
/// animates with CSS. Modeled on Kobalte's <c>Skeleton.Root</c>.
/// </summary>
/// <remarks>
/// <para>
/// This library ships no styles, so — unlike Kobalte — there are no
/// <c>width</c>/<c>height</c>/<c>radius</c>/<c>circle</c> props and no inline
/// <c>style</c>: consumers size the skeleton with their own CSS (for example
/// <c>[data-slot="skeleton"] { width: 100%; height: 1em; }</c>). The state that CSS
/// reacts to is published as boolean-flag attributes, present (empty) while on and
/// absent while off, like <c>data-disabled</c>: <c>data-visible</c> from
/// <see cref="Visible"/> and <c>data-animate</c> from <see cref="Animate"/>. Hiding
/// or stopping the animation is the consumer's CSS keyed on those attributes; the
/// content itself always renders.
/// </para>
/// <para>
/// Deviation from Kobalte: Kobalte renders <c>role="group"</c> and leaves the content
/// exposed to assistive technology. Here the skeleton is <c>aria-hidden="true"</c> —
/// it is decoration standing in for content that is not there yet, and a live region
/// should not announce an empty placeholder. There is also no <c>as</c> polymorphism
/// (library-wide v1 decision).
/// </para>
/// </remarks>
public sealed class Skeleton : Component
{
    /// <summary>
    /// Whether the skeleton is visible. Published as <c>data-visible</c> (present while
    /// true, absent while false); true by default. A <see cref="Prop{T}"/> so it can be
    /// a constant or follow a signal.
    /// </summary>
    public Prop<bool> Visible { get; set; } = true;

    /// <summary>
    /// Whether the skeleton animates. Published as <c>data-animate</c> (present while
    /// true, absent while false); true by default. A <see cref="Prop{T}"/> so it can be
    /// a constant or follow a signal.
    /// </summary>
    public Prop<bool> Animate { get; set; } = true;

    /// <summary>Placeholder content (usually none, or a stand-in shape).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Div(
            Part.Slot("skeleton"),
            Attr("aria-hidden", "true"),
            Attr("data-visible", () => Visible.Value ? "" : null),
            Attr("data-animate", () => Animate.Value ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}
