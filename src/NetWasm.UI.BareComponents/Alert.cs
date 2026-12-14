using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// An alert: a brief, important message that attracts attention without interrupting
/// the user's task — a <c>&lt;div role="alert"&gt;</c>. Modeled on Kobalte's
/// <c>Alert.Root</c>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="AlertTitle"/> and <see cref="AlertDescription"/> are an extension beyond
/// Kobalte (which ships only the root today): standalone markup parts for composing
/// inside the alert, with no context — they render anywhere, and nothing wires them
/// to the root (no generated ids, no <c>aria-labelledby</c>/<c>aria-describedby</c> on
/// the root). If a consumer needs that wiring they can pass ids and attributes
/// themselves.
/// </para>
/// <para>
/// Deviation from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision) — the
/// root always renders a <c>&lt;div&gt;</c>, the title and description are
/// <c>&lt;div&gt;</c>s too (not headings, so they do not pollute the page outline).
/// </para>
/// </remarks>
public sealed class Alert : Component
{
    /// <summary>The alert's content: title, description and any other markup.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Div(
            Attr("role", "alert"),
            Part.Slot("alert"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}

/// <summary>
/// The alert's title: a <c>&lt;div&gt;</c> grouping the headline text. Standalone
/// markup — usable inside an <see cref="Alert"/> or anywhere else; an extension
/// beyond Kobalte (see <see cref="Alert"/>).
/// </summary>
public sealed class AlertTitle : Component
{
    /// <summary>The title's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Div(
            Part.Slot("alert-title"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}

/// <summary>
/// The alert's description: a <c>&lt;div&gt;</c> grouping supporting text under the
/// title. Standalone markup — usable inside an <see cref="Alert"/> or anywhere
/// else; an extension beyond Kobalte (see <see cref="Alert"/>).
/// </summary>
public sealed class AlertDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Div(
            Part.Slot("alert-description"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
}
