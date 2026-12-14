using System;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Internal;

/// <summary>
/// Presence for overlay and collapsible content: the content is in the DOM only while it is
/// present, and leaving content gets to play its exit animation first (<see cref="Show.AnimateExit"/>).
/// This is the NetWasm.UI equivalent of Kobalte's <c>Presence</c>; the visual difference
/// (CSS-driven exit here) is documented in <c>PLAN.md</c>.
/// </summary>
internal static class Presence
{
    /// <summary>
    /// Shows <paramref name="content"/> while <paramref name="present"/> is true. A branch that
    /// goes away gets <c>data-state="closed"</c> and stays until its exit animation finishes;
    /// one that comes in gets <c>data-state="open"</c>.
    /// </summary>
    /// <remarks>
    /// Returns <see cref="Content"/> rather than <see cref="Node"/> because
    /// <see cref="Html.When(Func{bool}, Func{Node}, Func{Node}?)"/> returns a <see cref="Show"/>
    /// (a <see cref="Fragment"/>), which embeds in an element's content exactly like a node does.
    /// </remarks>
    /// <param name="present">Reads whether the content is present.</param>
    /// <param name="content">Builds the content shown while present.</param>
    public static Content Show(Func<bool> present, Func<Node> content) =>
        When(present, content).AnimateExit();
}
