using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The two live regions screen readers announce through: a polite region
/// (<c>aria-live="polite"</c>, <c>role="status"</c>) and an assertive one
/// (<c>aria-live="assertive"</c>, <c>role="alert"</c>, <c>aria-atomic="true"</c>). Descendants
/// announce into them through the shared context — library components internally, app code
/// through <see cref="Announce(string, LivePoliteness)"/> and
/// <see cref="TryAnnounce(string, LivePoliteness)"/> from inside a descendant (while building,
/// or in an event handler created while building, as with <c>Use</c>).
/// </summary>
/// <remarks>
/// <para>
/// Both regions carry a visually-hidden inline style. That is functional, not decorative:
/// the region must be invisible to sighted users but present for assistive technology, and
/// this library ships no CSS to do it with. The same functional visually-hidden inline
/// style is also used by <see cref="StatisticTrend"/> (the library's documented
/// functional inline-style exceptions); consumers can still override it through their own
/// stylesheet with specificity, but removing it makes the announcements visible text.
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte's announcer is a global, imperative singleton
/// (<c>announce(message, assertiveness)</c>) that creates its DOM node on first use, appends
/// one node per message and removes it after a timeout; there is no component to place and
/// nothing to require. Here the announcer is a scoped component: place one
/// <c>&lt;LiveAnnouncer&gt;</c> around the content that announces (an app typically places
/// exactly one near its root, and <see cref="ChildContent"/> wraps that content), and
/// descendants announce through its context. When no <c>LiveAnnouncer</c> ancestor exists,
/// <see cref="TryAnnounce(string, LivePoliteness)"/> returns <see langword="false"/> and the
/// message is dropped (no singleton is created behind the caller's back), while
/// <see cref="Announce(string, LivePoliteness)"/> throws the context error. Library
/// components that announce should either require/render their own <c>LiveAnnouncer</c> or
/// use the context with <c>TryUse</c> and no-op when it is absent. Regions hold one message
/// at a time (the latest), not Kobalte's appended queue. The default politeness is polite
/// (<see cref="Announce(string, LivePoliteness)"/> and
/// <see cref="TryAnnounce(string, LivePoliteness)"/> default to
/// <see cref="LivePoliteness.Polite"/>), whereas Kobalte's <c>announce</c> defaults to
/// assertive.
/// </para>
/// </remarks>
public sealed class LiveAnnouncer : Component
{
    // Functional, not decorative: invisible to sighted users, available to screen readers.
    // See the class remarks.
    private const string VisuallyHiddenStyle =
        "position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden; clip:rect(0,0,0,0); white-space:nowrap; border:0";

    /// <summary>The content living under this announcer (the parts that announce, plus anything else).</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Announces <paramref name="message"/> in the nearest enclosing <see cref="LiveAnnouncer"/>'s
    /// region for <paramref name="politeness"/>. Call while building a descendant, or from an
    /// event handler created while building, like <c>Use</c>.
    /// </summary>
    /// <param name="message">The text to announce.</param>
    /// <param name="politeness">Which region to announce in; polite by default.</param>
    /// <exception cref="System.InvalidOperationException">
    /// No <see cref="LiveAnnouncer"/> ancestor provided a context
    /// (<c>NetWasm.UI.BareComponents.LiveAnnouncer</c>). Use <see cref="TryAnnounce(string, LivePoliteness)"/>
    /// when the announcer is optional.
    /// </exception>
    public static void Announce(string message, LivePoliteness politeness = LivePoliteness.Polite) =>
        Use(LiveAnnouncerState.Context).Announce(message, politeness);

    /// <summary>
    /// Like <see cref="Announce(string, LivePoliteness)"/>, but returns whether an enclosing
    /// <see cref="LiveAnnouncer"/> took the message instead of throwing. When none exists the
    /// message is dropped and no announcer is created; components for which announcements are
    /// optional (a toast that also renders its own announcer when it is absent) should prefer
    /// this. Call while building a descendant, or from an event handler created while
    /// building, like <c>Use</c>.
    /// </summary>
    /// <param name="message">The text to announce.</param>
    /// <param name="politeness">Which region to announce in; polite by default.</param>
    /// <returns>True when an enclosing <see cref="LiveAnnouncer"/> exists and took the message.</returns>
    public static bool TryAnnounce(string message, LivePoliteness politeness = LivePoliteness.Polite)
    {
        if (!TryUse(LiveAnnouncerState.Context, out var state)) return false;
        state.Announce(message, politeness);
        return true;
    }

    protected override Node Build()
    {
        var state = new LiveAnnouncerState();
        Provide(LiveAnnouncerState.Context, state);
        OnCleanup(() => state.CancelPending());
        return Div(
            Part.Slot("live-announcer"),
            Splat(Attributes),
            Div(
                Part.Slot("live-announcer-polite"),
                Attr("role", "status"),
                Attr("aria-live", "polite"),
                Attr("style", VisuallyHiddenStyle),
                Text(() => state.PoliteMessage.Value)),
            Div(
                Part.Slot("live-announcer-assertive"),
                Attr("role", "alert"),
                Attr("aria-live", "assertive"),
                Attr("aria-atomic", "true"),
                Attr("style", VisuallyHiddenStyle),
                Text(() => state.AssertiveMessage.Value)),
            ChildContent is null ? Spread() : ChildContent);
    }
}
