using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// A small status badge: a <c>&lt;span role="status"&gt;</c> that announces its content
/// politely. Modeled on Kobalte's <c>Badge.Root</c>.
/// </summary>
/// <remarks>
/// Deviation from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision) — the badge
/// always renders a <c>&lt;span&gt;</c>. There is no <c>Status</c> or variant prop: color and
/// layout are the consumer's CSS, targeted through <c>data-slot="badge"</c> and the caller's
/// own attributes.
/// </remarks>
public sealed class Badge : Component
{
    /// <summary>
    /// An accessible text description of the badge, used when the badge's content is not
    /// text (for example an icon). Published as <c>aria-label</c> unless the caller passes
    /// their own <c>aria-label</c> attribute, which wins through the splat. Null (the
    /// default) publishes no <c>aria-label</c>.
    /// </summary>
    public string? TextValue { get; set; }

    /// <summary>The badge's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Span(
            Attr("role", "status"),
            Part.Slot("badge"),
            Attr("aria-label", () => TextValue),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}
