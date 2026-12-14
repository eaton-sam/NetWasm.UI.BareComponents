using System;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What a <see cref="LiveAnnouncer"/> shares with its descendants: the two messages the polite
/// and assertive regions render, and <see cref="Announce"/>. Internal: library components
/// announce through the context, and app code through
/// <see cref="LiveAnnouncer.Announce(string, LivePoliteness)"/> /
/// <see cref="LiveAnnouncer.TryAnnounce(string, LivePoliteness)"/>.
/// </summary>
internal sealed class LiveAnnouncerState
{
    /// <summary>The context the <see cref="LiveAnnouncer"/> provides and its descendants read.</summary>
    public static readonly Context<LiveAnnouncerState> Context = new("NetWasm.UI.BareComponents.LiveAnnouncer");

    private IDisposable? politePending;
    private IDisposable? assertivePending;

    /// <summary>The message currently shown in the polite region (<c>""</c> while none).</summary>
    public Signal<string> PoliteMessage { get; } = new("");

    /// <summary>The message currently shown in the assertive region (<c>""</c> while none).</summary>
    public Signal<string> AssertiveMessage { get; } = new("");

    /// <summary>
    /// Announces <paramref name="message"/> in the region for <paramref name="politeness"/>.
    /// The region is cleared first and the message is set again on the next tick
    /// (<c>Html.After(1, …)</c>), so announcing the same text twice is announced twice — a
    /// plain signal write of an equal value would notify nobody, and a screen reader would
    /// not re-read an unchanged region. A pending announcement for the same region is
    /// cancelled (the newest message wins); pending timers are also disposed when the
    /// announcer's tree is torn down (<see cref="CancelPending"/>).
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte: Kobalte appends a fresh node per announcement to a global,
    /// vanilla-DOM announcer and removes it after a timeout, so several messages queue in the
    /// region. Here the region holds one message at a time (the latest), which is all a
    /// status/alert region needs, and there is no global singleton (see
    /// <see cref="LiveAnnouncer"/>). The default (<paramref name="politeness"/> omitted) is
    /// polite, whereas Kobalte's <c>announce</c> defaults to assertive. An empty (or null)
    /// message just clears the region.
    /// </remarks>
    /// <param name="message">The text to announce.</param>
    /// <param name="politeness">Which region to announce in; polite by default.</param>
    public void Announce(string message, LivePoliteness politeness = LivePoliteness.Polite)
    {
        var assertive = politeness == LivePoliteness.Assertive;
        var signal = assertive ? AssertiveMessage : PoliteMessage;

        if (assertive)
        {
            assertivePending?.Dispose();
            assertivePending = null;
        }
        else
        {
            politePending?.Dispose();
            politePending = null;
        }

        signal.Value = "";
        if (string.IsNullOrEmpty(message)) return;

        var text = message;
        var timer = After(1, () => signal.Value = text);
        if (assertive) assertivePending = timer;
        else politePending = timer;
    }

    /// <summary>Cancels any announcement still waiting for its tick (called when the announcer leaves the tree).</summary>
    public void CancelPending()
    {
        politePending?.Dispose();
        politePending = null;
        assertivePending?.Dispose();
        assertivePending = null;
    }
}
